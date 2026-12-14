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
    private string[] _paths = [];

    /// <summary>True while a file is being dragged out, so that the app's own drop target leaves it alone.</summary>
    public static bool IsActive { get; private set; }

    /// <summary>On the left button going down. A double-click is never the start of a drag.</summary>
    public void Press(string? path, MouseButtonEventArgs e, IInputElement relativeTo) =>
        Press(path is null ? [] : [path], e, relativeTo);

    /// <summary>Several files dragged out together, as from a multi-selection.</summary>
    public void Press(IReadOnlyList<string> paths, MouseButtonEventArgs e, IInputElement relativeTo)
    {
        _paths = [.. paths];
        _start = _paths.Length > 0 && e.ClickCount == 1 ? e.GetPosition(relativeTo) : null;
    }

    /// <summary>The button went down and no drag has started (yet).</summary>
    public bool IsPressed => _start is not null;

    public void Cancel() => _start = null;

    public void Move(DependencyObject source, MouseEventArgs e, IInputElement relativeTo)
    {
        if (_start is not { } start || _paths.Length == 0)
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
        var paths = _paths.Where(File.Exists).ToArray();
        if (paths.Length == 0)
            return; // Something else moved or deleted them.

        // Copy only: a move would take the file away from under the app.
        var data = new DataObject(DataFormats.FileDrop, paths);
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
