using System.IO;
using System.Windows;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ImageLightBox.Core;

namespace ImageLightBox.Wpf;

/// <summary>Shows one file over a whole monitor: the chosen one, or else the one the main window is on. The main window decides which file.</summary>
public partial class FullScreenWindow : Window
{
    private readonly Func<Key, bool, bool> _handleKey;
    private readonly Action _sizeChanged;
    private readonly Action<FullScreenTransition> _transitionChanged;
    private readonly FileDrag _drag;
    private readonly DispatcherTimer _noteTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };

    internal string? ImagePath { get; private set; }
    internal int DecodeSize { get; private set; }

    /// <param name="handleKey">Handles a key the main window's way. Gets the key and whether it is a repeat.</param>
    /// <param name="sizeChanged">The right decode size is known once the window has been maximized.</param>
    /// <param name="monitor">The monitor to fill, or null for the owner's.</param>
    /// <param name="transitionChanged">V chose another transition, to be remembered.</param>
    /// <param name="movedOut">The file was dragged out with Shift, to be moved.</param>
    internal FullScreenWindow(Window owner, Func<Key, bool, bool> handleKey, Action sizeChanged, DisplayMonitor? monitor,
        FullScreenTransition transition, Action<FullScreenTransition> transitionChanged, Action<IReadOnlyList<string>> movedOut)
    {
        InitializeComponent();
        _drag = new FileDrag(movedOut);
        Transition = transition;
        _transitionChanged = transitionChanged;
        Owner = owner;
        if (monitor is not null)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            SourceInitialized += (_, _) => MoveToMonitor(monitor);
        }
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
    /// <param name="step">Which way the file is from the last one: +1 on, -1 back. The Slide transition comes in from that side.</param>
    internal void ShowImage(string path, BitmapSource? image, bool failed, string caption, bool cloudOnly, int step = 1)
    {
        CaptionText.Text = caption;
        failed = failed || cloudOnly || !FileKinds.HasPicture(path);
        if (path == ImagePath)
        {
            // The same file again, such as a sharper decode: no transition.
            _pendingCloudOnly = cloudOnly;
            if (!_changing)
                PutIcon(path, cloudOnly);
            SetImage(image, failed);
            return;
        }

        var first = ImagePath is null;
        ImagePath = path;
        (_pendingImage, _pendingFailed, _pendingCloudOnly) = (image, failed, cloudOnly);
        _ = ChangeAsync(first ? FullScreenTransition.Cut : Transition, step < 0 ? -1 : 1);
    }

    /// <summary>The picture of the file being shown, as soon as it has been decoded.</summary>
    internal void SetImage(BitmapSource? image, bool failed)
    {
        if (_changing)
        {
            // The last file is still on its way out: this one goes in when it's gone.
            (_pendingImage, _pendingFailed) = (image, failed);
            return;
        }
        Picture.Source = image;
        IconPanel.Visibility = failed && image is null ? Visibility.Visible : Visibility.Collapsed;
    }

    internal bool HasImage => _changing ? _pendingImage is not null : Picture.Source is not null;

    // ---- Transitions, as in Image Projector ----

    internal FullScreenTransition Transition { get; private set; }

    /// <summary>The slide changer's clack with the Slide projector transition.</summary>
    internal bool ProjectorSoundOn { get; init; } = true;

    public static string TransitionLabel(FullScreenTransition kind) => kind switch
    {
        FullScreenTransition.Cut => "Cut",
        FullScreenTransition.Fade => "Fade out and in",
        FullScreenTransition.Slide => "Slide",
        _ => "Slide projector",
    };

    private static int DurationMs(FullScreenTransition kind) => kind switch
    {
        FullScreenTransition.Fade => 600,
        FullScreenTransition.Slide => 380,
        _ => 900,
    };

    private BitmapSource? _pendingImage;
    private bool _pendingFailed, _pendingCloudOnly;
    private int _generation;
    // _changing: the next file is waiting to go in. _animating: a transition is running at all.
    private bool _changing, _animating;

    /// <summary>
    /// Changes to the pending file. A change that comes while another is running, as when an arrow key
    /// is held down, cuts straight to it, so paging fast stays fast.
    /// </summary>
    private async Task ChangeAsync(FullScreenTransition kind, int direction)
    {
        var generation = ++_generation;
        var interrupted = _animating;
        StopTransition();
        if (kind == FullScreenTransition.Cut || interrupted)
        {
            Put();
            return;
        }

        bool Superseded() => generation != _generation;
        var ms = DurationMs(kind);
        _animating = _changing = true;
        try
        {
            switch (kind)
            {
                case FullScreenTransition.Fade:
                    await Animate(Carrier, OpacityProperty, 1, 0, ms * 0.45, new SineEase { EasingMode = EasingMode.EaseIn });
                    if (Superseded()) return;
                    await Task.Delay(TimeSpan.FromMilliseconds(ms * 0.1));
                    if (Superseded()) return;
                    Put();
                    await Animate(Carrier, OpacityProperty, 0, 1, ms * 0.45, new SineEase { EasingMode = EasingMode.EaseOut });
                    break;

                case FullScreenTransition.Slide:
                {
                    // The last picture is pushed out the far side as the next one comes in.
                    var width = ActualWidth;
                    Outgoing.Source = Picture.Source;
                    OutgoingRotation.Angle = Rotation.Angle;
                    Outgoing.Visibility = Visibility.Visible;
                    Put();
                    var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                    var outgoing = Animate(OutgoingShift, TranslateTransform.XProperty, 0, -direction * width, ms, ease);
                    await Animate(Shift, TranslateTransform.XProperty, direction * width, 0, ms, ease);
                    await outgoing;
                    if (Superseded()) return;
                    Outgoing.Source = null;
                    Outgoing.Visibility = Visibility.Collapsed;
                    break;
                }

                case FullScreenTransition.Projector:
                {
                    // The changer pulls the slide out to the left, and for a moment the lamp shines through the empty gate...
                    if (ProjectorSoundOn)
                        ProjectorSound.Play();
                    var width = ActualWidth + 40;
                    var glowIn = Animate(LampGlow, OpacityProperty, 0, 0.32, ms * 0.4, null);
                    await Animate(Shift, TranslateTransform.XProperty, 0, -width, ms * 0.4, new QuadraticEase { EasingMode = EasingMode.EaseIn });
                    await glowIn;
                    if (Superseded()) return;
                    Carrier.Visibility = Visibility.Hidden;
                    await Task.Delay(TimeSpan.FromMilliseconds(ms * 0.08));
                    if (Superseded()) return;

                    // ...and pushes the next one in from the same side, where it lands against the stop with a jolt.
                    Put();
                    var glowOut = Animate(LampGlow, OpacityProperty, LampGlow.Opacity, 0, ms * 0.45, null);
                    await Animate(Shift, TranslateTransform.XProperty, -width, 0, ms * 0.45, new CubicEase { EasingMode = EasingMode.EaseOut });
                    await glowOut;
                    if (Superseded()) return;
                    await Jolt();
                    break;
                }
            }
        }
        finally
        {
            if (!Superseded())
                _animating = _changing = false;
        }
    }

    /// <summary>Puts the pending file in the gate.</summary>
    private void Put()
    {
        _changing = false;
        Carrier.Visibility = Visibility.Visible;
        Rotation.Angle = 0;
        if (ImagePath is { } path)
            PutIcon(path, _pendingCloudOnly);
        SetImage(_pendingImage, _pendingFailed);
        _pendingImage = null;
    }

    private void PutIcon(string path, bool cloudOnly)
    {
        IconGlyph.Text = FileIcon.Glyph(path, cloudOnly);
        IconLabel.Text = cloudOnly ? "Downloading from the cloud..." : FileIcon.Label(path);
        IconName.Text = Path.GetFileName(path);
        IconHint.Text = FileIcon.IsVideo(path) ? "Press Enter or double-click to play" : "";
    }

    /// <summary>Ends any transition where it stands, with everything back in place.</summary>
    private void StopTransition()
    {
        _animating = _changing = false;
        Carrier.BeginAnimation(OpacityProperty, null);
        Carrier.Opacity = 1;
        Carrier.Visibility = Visibility.Visible;
        Shift.BeginAnimation(TranslateTransform.XProperty, null);
        Shift.BeginAnimation(TranslateTransform.YProperty, null);
        Shift.X = Shift.Y = 0;
        LampGlow.BeginAnimation(OpacityProperty, null);
        LampGlow.Opacity = 0;
        OutgoingShift.BeginAnimation(TranslateTransform.XProperty, null);
        OutgoingShift.X = 0;
        Outgoing.Source = null;
        Outgoing.Visibility = Visibility.Collapsed;
    }

    private Task Jolt()
    {
        var tcs = new TaskCompletionSource();
        var shake = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(140) };
        shake.KeyFrames.Add(new LinearDoubleKeyFrame(4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(30))));
        shake.KeyFrames.Add(new LinearDoubleKeyFrame(-2, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));
        shake.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(105))));
        shake.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
        shake.Completed += (_, _) => tcs.TrySetResult();
        Shift.BeginAnimation(TranslateTransform.YProperty, shake);
        return tcs.Task;
    }

    private static Task Animate(IAnimatable target, DependencyProperty property, double from, double to, double ms, IEasingFunction? ease)
    {
        var tcs = new TaskCompletionSource();
        var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(Math.Max(1, ms))) { EasingFunction = ease };
        animation.Completed += (_, _) => tcs.TrySetResult();
        target.BeginAnimation(property, animation);
        return tcs.Task;
    }

    /// <summary>V steps through the transitions.</summary>
    private void NextTransition()
    {
        var all = Enum.GetValues<FullScreenTransition>();
        Transition = all[(Array.IndexOf(all, Transition) + 1) % all.Length];
        _transitionChanged(Transition);
        ShowNote($"Transition: {TransitionLabel(Transition)}");
    }

    /// <summary>R turns the picture a quarter clockwise. Only on screen, until the next file: the file itself isn't touched.</summary>
    private void Rotate()
    {
        // While the last file is on its way out, there is nothing to turn yet.
        if (!_changing && Picture.Source is not null)
            Rotation.Angle = (Rotation.Angle + 90) % 360;
    }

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

    // Maximized only now: this way it maximizes on the monitor it was placed on, the owner's unless one was chosen.
    private void OnLoaded(object sender, RoutedEventArgs e) => WindowState = WindowState.Maximized;

    /// <summary>Placed in physical pixels, as the monitors may not share the DPI.</summary>
    private void MoveToMonitor(DisplayMonitor monitor)
    {
        var b = monitor.Bounds;
        SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, b.X + b.Width / 4, b.Y + b.Height / 4, b.Width / 2, b.Height / 2,
            SwpNoZOrder | SwpNoActivate);
    }

    private const uint SwpNoZOrder = 0x0004, SwpNoActivate = 0x0010;

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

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
        if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (!e.IsRepeat)
                NextTransition();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.R && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (!e.IsRepeat)
                Rotate();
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
