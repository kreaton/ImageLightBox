using System.IO;
using System.Windows;
using System.Windows.Input;

namespace ImageLightBox.Wpf;

/// <summary>
/// Drags a file out of the app the way File Explorer does, so that dropping it on a folder, the
/// desktop or another program copies it there. A press, then a move past the system's drag
/// distance with the button still down, starts it; a plain click stays a click.
/// </summary>
internal sealed class FileDrag
{
    private Point? _start;
    private string? _path;

    /// <summary>True while a file is being dragged out, so that the app's own drop target leaves it alone.</summary>
    public static bool IsActive { get; private set; }

    /// <summary>On the left button going down. A double-click is never the start of a drag.</summary>
    public void Press(string? path, MouseButtonEventArgs e, IInputElement relativeTo)
    {
        _path = path;
        _start = path is not null && e.ClickCount == 1 ? e.GetPosition(relativeTo) : null;
    }

    public void Cancel() => _start = null;

    public void Move(DependencyObject source, MouseEventArgs e, IInputElement relativeTo)
    {
        if (_start is not { } start || _path is not { } path)
            return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _start = null;
            return;
        }

        var delta = e.GetPosition(relativeTo) - start;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        _start = null;
        if (!File.Exists(path))
            return; // Something else moved or deleted it.

        // Copy only: a move would take the file away from under the app.
        var data = new DataObject(DataFormats.FileDrop, new[] { path });
        IsActive = true;
        try
        {
            DragDrop.DoDragDrop(source, data, DragDropEffects.Copy);
        }
        finally
        {
            IsActive = false;
        }
    }
}
