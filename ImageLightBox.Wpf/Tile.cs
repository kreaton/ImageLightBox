using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;
using ImageLightBox.Core;

namespace ImageLightBox.Wpf;

/// <summary>What stands in for a file with no picture: a Segoe Fluent Icons glyph and a short label.</summary>
internal static class FileIcon
{
    public const string CloudGlyph = "";

    public static string Glyph(string path, bool cloudOnly = false) => cloudOnly ? CloudGlyph : FileKinds.Of(path) switch
    {
        FileKind.Image => "",
        FileKind.Video => "",
        FileKind.Audio => "",
        _ => "",
    };

    public static bool IsVideo(string path) => FileKinds.Of(path) == FileKind.Video;

    /// <summary>The main action on a file: videos go to their player, and the rest full screen.</summary>
    public static string OpenLabel(string path) => IsVideo(path) ? "Play" : "Full screen";

    public static string OpenGlyph(string path) => IsVideo(path) ? "" : "";

    public static string Label(string path, bool cloudOnly = false)
    {
        if (cloudOnly)
            return "In the cloud";
        if (FileKinds.HasPicture(path))
            return "Can't be shown";
        var extension = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
        return extension.Length == 0 ? "File" : extension;
    }
}

/// <summary>
/// Where a folder or month starts on the page. It takes one cell of the grid, and can't be selected.
/// A folder's header carries the folder, and a click opens it as the source.
/// </summary>
internal sealed class GroupHeader(string title, int count, GroupBy by, string? folder = null)
{
    public string Title { get; } = title;
    public string? Folder { get; } = folder;
    public bool CanOpen => Folder is not null;
    public string ToolTip => Folder is null ? Title : $"Open {Folder}";
    public string Detail { get; } = count == 1 ? "1 file" : $"{count:N0} files";
    public string Glyph { get; } = by == GroupBy.Folder ? "" : "";
}

/// <summary>Picks the template for a cell: a file, or a group header.</summary>
internal sealed class TileTemplateSelector : System.Windows.Controls.DataTemplateSelector
{
    public System.Windows.DataTemplate? File { get; set; }
    public System.Windows.DataTemplate? Header { get; set; }

    public override System.Windows.DataTemplate? SelectTemplate(object item, System.Windows.DependencyObject container) =>
        item is GroupHeader ? Header : File;
}

/// <summary>One file on the current page.</summary>
internal sealed class Tile(int index, string path, bool isCloudOnly) : INotifyPropertyChanged
{
    public int Index { get; } = index;
    public string Path { get; } = path;
    public string FileName { get; } = System.IO.Path.GetFileName(path);
    public string IconGlyph { get; } = FileIcon.Glyph(path, isCloudOnly);
    public string IconLabel { get; } = FileIcon.Label(path, isCloudOnly);
    public string OpenLabel { get; } = FileIcon.OpenLabel(path);
    public string OpenGlyph { get; } = FileIcon.OpenGlyph(path);

    /// <summary>Its content is still in the cloud, so the picture is only what Windows had cached, if anything.</summary>
    public bool IsCloudOnly { get; } = isCloudOnly;

    public bool IsVideo { get; } = FileIcon.IsVideo(path);
    public bool IsImage { get; } = FileKinds.IsImage(path);

    /// <summary>Instead of a picture: for a file that has none, or whose picture can't be had.</summary>
    public bool ShowIcon => !FileKinds.HasPicture(Path) || Failed;

    public BitmapSource? Image
    {
        get;
        set { field = value; Changed(); }
    }

    /// <summary>When the file was last modified, as yyyy-MM-dd HH:mm local time; empty if it can't be read.</summary>
    public string FileDate
    {
        get;
        set { field = value; Changed(); }
    } = "";

    public void SetFileDate(DateTime local) => FileDate = FormatDate(local);

    public static string FormatDate(DateTime local) =>
        local == DateTime.MinValue ? "" : local.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);

    public bool IsSelected
    {
        get;
        set { field = value; Changed(); }
    }

    /// <summary>Part of the multi-selection (Ctrl+click, Shift+click, Space, Ctrl+A) that delete, move and copy act on.</summary>
    public bool IsMarked
    {
        get;
        set { field = value; Changed(); }
    }

    public bool HasLocation
    {
        get;
        set { field = value; Changed(); }
    }

    public bool Failed
    {
        get;
        set { field = value; Changed(); Changed(nameof(ShowIcon)); }
    }

    // What the checks found, as the tooltips of the round tags. Null means no tag.

    public string? DuplicateTip
    {
        get;
        set { field = value; Changed(); Changed(nameof(IsDuplicate)); }
    }

    public bool IsDuplicate => DuplicateTip is not null;

    public string? ExtensionTip
    {
        get;
        set { field = value; Changed(); Changed(nameof(HasWrongExtension)); }
    }

    public bool HasWrongExtension => ExtensionTip is not null;

    public string FixExtensionLabel
    {
        get;
        set { field = value; Changed(); }
    } = "Fix the extension";

    public string? DateTip
    {
        get;
        set { field = value; Changed(); Changed(nameof(DateDiffers)); }
    }

    public bool DateDiffers => DateTip is not null;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Changed([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
