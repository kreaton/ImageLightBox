using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ImageLightBox.Core;

namespace ImageLightBox.Wpf;

/// <summary>Shows one file over the whole monitor the main window is on. The main window decides which.</summary>
public partial class FullScreenWindow : Window
{
    private readonly Func<Key, bool, bool> _handleKey;
    private readonly Action _sizeChanged;
    private readonly FileDrag _drag = new();
    private readonly DispatcherTimer _noteTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };

    internal string? ImagePath { get; private set; }
    internal int DecodeSize { get; private set; }

    /// <param name="handleKey">Handles a key the main window's way. Gets the key and whether it is a repeat.</param>
    /// <param name="sizeChanged">The right decode size is known once the window has been maximized.</param>
    internal FullScreenWindow(Window owner, Func<Key, bool, bool> handleKey, Action sizeChanged)
    {
        InitializeComponent();
        Owner = owner;
        _handleKey = handleKey;
        _sizeChanged = sizeChanged;
        _noteTimer.Tick += (_, _) =>
        {
            _noteTimer.Stop();
            NoteBorder.Visibility = Visibility.Collapsed;
        };
        DecodeSize = GridLayout.DecodeSize(Math.Max(SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight)
            * VisualTreeHelper.GetDpi(owner).DpiScaleX);
    }

    /// <param name="cloudOnly">Still in the cloud: the main window is downloading it, and shows it when it's here.</param>
    internal void ShowImage(string path, BitmapSource? image, bool failed, string caption, bool cloudOnly)
    {
        ImagePath = path;
        CaptionText.Text = caption;
        IconGlyph.Text = FileIcon.Glyph(path, cloudOnly);
        IconLabel.Text = cloudOnly ? "Downloading from the cloud..." : FileIcon.Label(path);
        IconName.Text = Path.GetFileName(path);
        IconHint.Text = FileIcon.IsVideo(path) ? "Press Enter or double-click to play" : "";
        SetImage(image, failed || cloudOnly || !FileKinds.HasPicture(path));
    }

    internal void SetImage(BitmapSource? image, bool failed)
    {
        Picture.Source = image;
        IconPanel.Visibility = failed && image is null ? Visibility.Visible : Visibility.Collapsed;
    }

    internal bool HasImage => Picture.Source is not null;

    /// <summary>A short note at the top, which goes away by itself.</summary>
    internal void ShowNote(string text)
    {
        NoteText.Text = text;
        NoteBorder.Visibility = Visibility.Visible;
        _noteTimer.Stop();
        _noteTimer.Start();
    }

    private void OnDragPress(object sender, MouseButtonEventArgs e) => _drag.Press(ImagePath, e, this);

    private void OnDragMove(object sender, MouseEventArgs e) => _drag.Move((DependencyObject)sender, e, this);

    private void OnDragRelease(object sender, MouseButtonEventArgs e) => _drag.Cancel();

    // Maximized only now: this way it maximizes on the owner's monitor.
    private void OnLoaded(object sender, RoutedEventArgs e) => WindowState = WindowState.Maximized;

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var size = GridLayout.DecodeSize(Math.Max(ActualWidth, ActualHeight) * VisualTreeHelper.GetDpi(this).DpiScaleX);
        if (WindowState == WindowState.Maximized && size != DecodeSize)
        {
            DecodeSize = size;
            _sizeChanged();
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // On a video, Enter plays it, which the main window does.
        if (e.Key == Key.Escape || (e.Key is Key.Enter or Key.F11 && !IsOnVideo))
        {
            if (!e.IsRepeat)
                Close();
            e.Handled = true;
            return;
        }
        e.Handled = _handleKey(e.Key, e.IsRepeat);
    }

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (IsOnVideo)
            _handleKey(Key.Enter, false);
        else
            Close();
    }

    private bool IsOnVideo => ImagePath is not null && FileIcon.IsVideo(ImagePath);
}
