using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using ImageLightBox.Core;
using Velopack;
using Velopack.Sources;

namespace ImageLightBox.Wpf;

/// <summary>Version, credits and links, and the check for updates that installs right away.</summary>
public partial class AboutCard : UserControl
{
    private const string BuyMeACoffeeUrl = "https://www.buymeacoffee.com/phejndorf";
    private const string UpdateTitle = "Check for updates";

    private UpdateManager? _updateManager;

    public AboutCard() => InitializeComponent();

    public event Action? Closed;

    /// <summary>A link couldn't be opened. Gets the text for the status bar.</summary>
    public event Action<string>? Failed;

    /// <summary>An update is about to end the process and start the new version.</summary>
    public event Action? Restarting;

    public void Open()
    {
        // Set by hand, as a plain Image would take the first, 16 px frame and blur it.
        AppIcon.Source ??= BitmapDecoder
            .Create(new Uri("pack://application:,,,/ImageLightBox;component/app.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad)
            .Frames.MaxBy(f => f.PixelWidth);
        VersionText.Text = $"Version {typeof(AboutCard).Assembly.GetName().Version?.ToString(3)}";
        Visibility = Visibility.Visible;
        Dispatcher.BeginInvoke(() => CloseButton.Focus(), DispatcherPriority.Input);
    }

    public void Close()
    {
        Visibility = Visibility.Collapsed;
        Closed?.Invoke();
    }

    /// <summary>Keys go here first while the card is open. F1 toggles it.</summary>
    public void HandleKey(KeyEventArgs e)
    {
        if (e.Key is not (Key.Escape or Key.F1))
            return;
        Close();
        e.Handled = true;
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnOutsideClick(object sender, MouseButtonEventArgs e) => Close();

    // A click on the card itself must not reach the dimmed area behind it.
    private void OnCardClick(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private async void OnCheckForUpdates(object sender, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        try
        {
            _updateManager ??= new UpdateManager(new GithubSource(Program.RepoUrl, accessToken: null, prerelease: false));
            if (!_updateManager.IsInstalled)
            {
                Tell("Updates are only available in the installed app.");
                return;
            }

            var newVersion = await _updateManager.CheckForUpdatesAsync();
            if (newVersion is null)
            {
                Tell("You have the latest version.");
                return;
            }

            if (Tell($"Version {newVersion.TargetFullRelease.Version} is available. Download and install it now?",
                    MessageBoxImage.Question, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            await _updateManager.DownloadUpdatesAsync(newVersion);
            Restarting?.Invoke();
            _updateManager.ApplyUpdatesAndRestart(newVersion);
        }
        catch (Exception ex)
        {
            Tell($"Update failed: {ex.Message}", MessageBoxImage.Error);
        }
        finally
        {
            UpdateButton.IsEnabled = true;
        }
    }

    private MessageBoxResult Tell(string text, MessageBoxImage image = MessageBoxImage.Information, MessageBoxButton buttons = MessageBoxButton.OK) =>
        MessageBox.Show(Window.GetWindow(this)!, text, UpdateTitle, buttons, image);

    private void OnBuyMeACoffee(object sender, RoutedEventArgs e) => OpenLink(BuyMeACoffeeUrl);

    private void OnCreditLink(object sender, RequestNavigateEventArgs e)
    {
        OpenLink(e.Uri.AbsoluteUri);
        e.Handled = true;
    }

    private void OpenLink(string url)
    {
        try
        {
            FileActions.OpenWithDefaultApp(url);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Failed?.Invoke($"Can't open {url}: {ex.Message}");
        }
    }
}
