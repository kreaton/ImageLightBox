using System.Globalization;

namespace ImageLightBox.Core;

public enum GroupBy
{
    None,
    Folder,
    Month,
}

/// <summary>The order of the files within a group, or in the whole list when not grouping.</summary>
public enum SortOrder
{
    /// <summary>As the scan found them: by name like Explorer, one folder at a time.</summary>
    Name,
    /// <summary>By file date, oldest first.</summary>
    DateAscending,
    /// <summary>By file date, newest first.</summary>
    DateDescending,
}

/// <summary>A run of files in the ordered list that share a folder or a month. <see cref="Start"/> is an index into that list.</summary>
public sealed record FileGroup(string Title, int Start, int Count);

/// <summary>
/// Puts the files in the order a grouping needs, and marks where each group starts. On the page a
/// group's header takes the place of one thumbnail, so the grid keeps paging as before.
/// </summary>
public static class Grouping
{
    private sealed record Item(string Path, int Index, DateTime Date, string Month, string Folder);

    /// <summary>
    /// Puts the files in order: first by group, then within each group by <paramref name="sort"/>.
    /// Folders keep the order the scan found them in. Months go newest first, unless the sort is
    /// oldest first. Files that tie keep the order they came in.
    /// </summary>
    /// <param name="files">In scan order, which is the Name order.</param>
    /// <param name="groupDate">The date a file's month is taken from.</param>
    /// <param name="fileDate">The date the files are sorted by.</param>
    public static List<string> Order(IReadOnlyList<string> files, GroupBy by, SortOrder sort,
        Func<string, DateTime> groupDate, Func<string, DateTime> fileDate)
    {
        var items = files
            .Select((path, i) => new Item(
                path, i,
                sort == SortOrder.Name ? default : fileDate(path),
                by == GroupBy.Month ? groupDate(path).ToString("yyyy-MM", CultureInfo.InvariantCulture) : "",
                by == GroupBy.Folder ? Path.GetDirectoryName(path) ?? "" : ""))
            .ToList();

        IOrderedEnumerable<Item> ordered;
        switch (by)
        {
            case GroupBy.Folder:
                var firstSeen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in items)
                    firstSeen.TryAdd(item.Folder, item.Index);
                ordered = items.OrderBy(f => firstSeen[f.Folder]);
                break;
            case GroupBy.Month:
                ordered = sort == SortOrder.DateAscending
                    ? items.OrderBy(f => f.Month, StringComparer.Ordinal)
                    : items.OrderByDescending(f => f.Month, StringComparer.Ordinal);
                break;
            default:
                ordered = items.OrderBy(_ => 0);
                break;
        }

        ordered = sort switch
        {
            SortOrder.DateAscending => ordered.ThenBy(f => f.Date),
            SortOrder.DateDescending => ordered.ThenByDescending(f => f.Date),
            _ => ordered,
        };
        return ordered.ThenBy(f => f.Index).Select(f => f.Path).ToList();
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
