using System.Globalization;

namespace ImageLightBox.Core;

public enum GroupBy
{
    None,
    Folder,
    Month,
}

/// <summary>A run of files in the ordered list that share a folder or a month. <see cref="Start"/> is an index into that list.</summary>
public sealed record FileGroup(string Title, int Start, int Count);

/// <summary>
/// Puts the files in the order a grouping needs, and marks where each group starts. On the page a
/// group's header takes the place of one thumbnail, so the grid keeps paging as before.
/// </summary>
public static class Grouping
{
    // Like the scanner: IMG_9 comes before IMG_10.
    private static readonly StringComparer NameOrder =
        StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.NumericOrdering | CompareOptions.IgnoreCase);

    /// <summary>
    /// By folder the scan order already keeps a folder's files together, so it stays. By month the
    /// newest month comes first, and within a month the newest file.
    /// </summary>
    public static List<string> Order(IReadOnlyList<string> files, GroupBy by, Func<string, DateTime> date)
    {
        if (by != GroupBy.Month)
            return [.. files];

        return files
            .Select(path => (Path: path, Date: date(path)))
            .OrderByDescending(f => f.Date)
            .ThenBy(f => f.Path, NameOrder)
            .Select(f => f.Path)
            .ToList();
    }

    /// <param name="ordered">Files in the order <see cref="Order"/> gave.</param>
    /// <param name="root">The scanned folder, which folder titles are relative to.</param>
    public static List<FileGroup> Groups(IReadOnlyList<string> ordered, GroupBy by, Func<string, DateTime> date, string root, CultureInfo? culture = null)
    {
        var groups = new List<FileGroup>();
        if (by == GroupBy.None || ordered.Count == 0)
            return groups;

        culture ??= CultureInfo.CurrentCulture;
        string Key(string path) => by == GroupBy.Folder
            ? Path.GetDirectoryName(path) ?? ""
            : date(path).ToString("yyyy-MM", CultureInfo.InvariantCulture);

        var start = 0;
        var key = Key(ordered[0]);
        for (var i = 1; i <= ordered.Count; i++)
        {
            var next = i < ordered.Count ? Key(ordered[i]) : null;
            if (next is not null && string.Equals(next, key, StringComparison.OrdinalIgnoreCase))
                continue;

            var first = ordered[start];
            var title = by == GroupBy.Folder ? FolderTitle(Path.GetDirectoryName(first) ?? "", root) : MonthTitle(date(first), culture);
            groups.Add(new FileGroup(title, start, i - start));
            start = i;
            if (next is not null)
                key = next;
        }
        return groups;
    }

    /// <summary>
    /// The cells of the grid in order: a file's index, or for a group header the bitwise complement
    /// of the group's index, which is negative.
    /// </summary>
    public static List<int> Slots(IReadOnlyList<FileGroup> groups, int fileCount)
    {
        var slots = new List<int>(fileCount + groups.Count);
        if (groups.Count == 0)
        {
            for (var i = 0; i < fileCount; i++)
                slots.Add(i);
            return slots;
        }

        for (var g = 0; g < groups.Count; g++)
        {
            slots.Add(~g);
            for (var i = groups[g].Start; i < groups[g].Start + groups[g].Count; i++)
                slots.Add(i);
        }
        return slots;
    }

    public static string MonthTitle(DateTime date, CultureInfo culture)
    {
        var title = date.ToString("MMMM yyyy", culture);
        return title.Length == 0 ? title : char.ToUpper(title[0], culture) + title[1..];
    }

    /// <summary>The folder relative to the scanned one, which itself goes by its own name.</summary>
    public static string FolderTitle(string folder, string root)
    {
        var relative = Path.GetRelativePath(root, folder);
        if (relative == ".")
            return Path.GetFileName(Path.TrimEndingDirectorySeparator(root)) is { Length: > 0 } name ? name : root;
        return relative;
    }
}
