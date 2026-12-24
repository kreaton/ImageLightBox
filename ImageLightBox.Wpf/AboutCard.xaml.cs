using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using ImageLightBox.Core;

namespace ImageLightBox.Wpf;

/// <summary>Version, credits and links, and the check for updates.</summary>
public partial class AboutCard : UserControl
{
    private const string BuyMeACoffeeUrl = "https://www.buymeacoffee.com/phejndorf";
    private const string UpdateTitle = "Check for updates";

    public AboutCard() => InitializeComponent();

    public event Action? Closed;

    /// <summary>A link couldn't be opened. Gets the text for the status bar.</summary>
    public event Action<string>? Failed;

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
        if (!Updater.IsAvailable)
        {
            Tell("Updates are only available in the installed app.");
            return;
        }

        UpdateButton.IsEnabled = false;
        try
        {
            if (await Updater.DownloadLatestAsync() is not { } update)
            {
                Tell("You have the latest version.");
                return;
            }

            if (Updater.IsAnotherCopyRunning())
            {
                Tell($"Version {update.Version} is ready. It installs when you close all open copies of the app.");
                return;
            }

            if (Tell($"Version {update.Version} is ready. Do you want to restart the app and install it now?\n\nIf you choose No, it installs when you close the app.",
                    MessageBoxImage.Question, MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                Updater.CloseAndInstall(Window.GetWindow(this)!);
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
