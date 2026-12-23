using System.Collections;

namespace ImageLightBox.Core;

/// <summary>
/// The files being shown, in the order they're shown, with all that is known about each: its date,
/// what the checks found, and whether it is selected. Everything follows the files when they are
/// sorted, renamed or removed. Paths are compared as Windows does, ignoring case. Not thread safe.
/// </summary>
public sealed class FileList : IReadOnlyList<string>
{
    private static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;

    private readonly List<string> _files = [];
    private readonly Dictionary<string, int> _scanIndex = new(PathComparer);
    private readonly Dictionary<string, DateTime> _modified = new(PathComparer);
    private readonly Dictionary<string, FileCheck> _checks = new(PathComparer);
    private readonly DuplicateIndex _duplicates = new();
    private readonly HashSet<string> _marked = new(PathComparer);
    private Dictionary<string, DateTime> _orderDates = new(PathComparer);
    private string? _anchor; // Where a Shift+click range starts.
    private string _root = "";
    private int _nextScanIndex;
    private int _selected = -1;

    // Worked out when asked for, and again after the files have changed.
    private Dictionary<string, int>? _indexOf;
    private Cells? _cells;

    private sealed record Cells(List<FileGroup> Groups, List<int> Slots, int[] SlotOf);

    public int Count => _files.Count;

    public string this[int index] => _files[index];

    public IEnumerator<string> GetEnumerator() => _files.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Where the file is, or -1.</summary>
    public int IndexOf(string path)
    {
        if (_indexOf is null)
        {
            _indexOf = new(_files.Count, PathComparer);
            for (var i = 0; i < _files.Count; i++)
                _indexOf[_files[i]] = i;
        }
        return _indexOf.GetValueOrDefault(path, -1);
    }

    public bool Contains(string path) => IndexOf(path) >= 0;

    // ---- Filling, renaming and removing ----

    /// <summary>Starts over for a new scan. The grouping and the sort stay.</summary>
    /// <param name="root">The folder to be scanned, which folder titles are relative to.</param>
    public void Clear(string root)
    {
        _root = root;
        _files.Clear();
        _scanIndex.Clear();
        _nextScanIndex = 0;
        _modified.Clear();
        _orderDates.Clear();
        _checks.Clear();
        _duplicates.Clear();
        _marked.Clear();
        _anchor = null;
        _selected = -1;
        Changed();
    }

    /// <summary>Adds files as the scan finds them, each put in its place if the order asks for that.</summary>
    public void Add(IEnumerable<(string Path, DateTime Modified)> files)
    {
        foreach (var (path, modified) in files)
        {
            _scanIndex[path] = _nextScanIndex++;
            _modified[path] = modified;
            _files.Add(path);
        }
        Changed();
        if (OrderNeedsSorting)
            Reorder();
    }

    /// <summary>The file keeps its place and everything known about it. False if it isn't in the list.</summary>
    public bool Rename(string from, string to)
    {
        if (!Contains(from))
            return false;

        // The new name was free on disk, so a file still listed under it is gone.
        if (!PathComparer.Equals(from, to) && Contains(to))
            Remove([to]);

        var at = IndexOf(from);
        _files[at] = to;
        _indexOf!.Remove(from);
        _indexOf[to] = at;
        Rekey(_scanIndex, from, to);
        Rekey(_modified, from, to);
        Rekey(_orderDates, from, to);
        if (_checks.Remove(from, out var check))
            _checks[to] = check with { Path = to };
        _duplicates.Rename(from, to);
        if (_marked.Remove(from))
            _marked.Add(to);
        if (PathComparer.Equals(_anchor, from))
            _anchor = to;
        _cells = null;
        return true;
    }

    private static void Rekey<T>(Dictionary<string, T> values, string from, string to)
    {
        if (values.Remove(from, out var value))
            values[to] = value;
    }

    /// <summary>
    /// Takes files out of the list, with everything known about them. The selected file stays
    /// selected; if it was one of them, the next file moves into its place and is selected, or else
    /// the last one. Returns where the first of them was, or -1 if none was in the list.
    /// </summary>
    public int Remove(IEnumerable<string> paths)
    {
        var leaving = paths.Where(Contains).ToHashSet(PathComparer);
        if (leaving.Count == 0)
            return -1;

        // In one pass, as taking them out one by one is slow with many files.
        var (first, kept, selected) = (-1, 0, _selected);
        for (var i = 0; i < _files.Count; i++)
        {
            if (!leaving.Contains(_files[i]))
            {
                _files[kept++] = _files[i];
                continue;
            }
            if (first < 0)
                first = i;
            if (i < _selected)
                selected--;
        }
        _files.RemoveRange(kept, _files.Count - kept);
        _selected = Math.Min(selected, _files.Count - 1);

        foreach (var path in leaving)
        {
            _scanIndex.Remove(path);
            _modified.Remove(path);
            _orderDates.Remove(path);
            _checks.Remove(path);
            _duplicates.Remove(path);
        }
        _marked.ExceptWith(leaving);
        if (_anchor is not null && leaving.Contains(_anchor))
            _anchor = null;
        Changed();
        return first;
    }

    private void Changed()
    {
        _indexOf = null;
        _cells = null;
    }

    // ---- Order: the grouping, and the sort within each group ----

    public GroupBy GroupBy { get; private set; }

    public SortOrder Sort { get; private set; }

    /// <summary>Whether the order can change as the scan adds files.</summary>
    public bool OrderNeedsSorting => GroupBy == GroupBy.Month || Sort != SortOrder.Name;

    public void SetOrder(GroupBy groupBy, SortOrder sort)
    {
        (GroupBy, Sort) = (groupBy, sort);
        Reorder();
    }

    /// <summary>
    /// Puts the files in order by the dates known now, keeping the selected one selected. The dates
    /// are kept as they were grouped by, so that a date read later can't split a month in two.
    /// </summary>
    public void Reorder()
    {
        var selected = SelectedPath;
        var scanOrder = _files.OrderBy(f => _scanIndex.GetValueOrDefault(f, int.MaxValue)).ToList();
        var ordered = Grouping.Order(scanOrder, GroupBy, Sort, DateOf, ModifiedOf);

        _orderDates = new(PathComparer);
        if (GroupBy == GroupBy.Month)
            foreach (var path in ordered)
                _orderDates[path] = DateOf(path);

        _files.Clear();
        _files.AddRange(ordered);
        Changed();
        _selected = selected is null ? -1 : IndexOf(selected);
    }

    /// <summary>The file's modified date, as read by the scan or by a check since: what the thumbnails show and the sort goes by.</summary>
    public DateTime ModifiedOf(string path) => _modified.GetValueOrDefault(path, DateTime.MinValue);

    /// <summary>
    /// The date a file is grouped by: when it was taken if the checks have read that, or else
    /// when it was last modified.
    /// </summary>
    private DateTime DateOf(string path) => CheckOf(path)?.Taken is { } taken ? taken.LocalDateTime : ModifiedOf(path);

    // ---- The cells of the grid: the files, with a header before each group ----

    public IReadOnlyList<FileGroup> Groups => CurrentCells.Groups;

    /// <summary>See <see cref="Grouping.Slots"/>: a file's index, or the complement of a group's.</summary>
    public IReadOnlyList<int> Slots => CurrentCells.Slots;

    public int SlotOf(int index) => CurrentCells.SlotOf[index];

    private Cells CurrentCells
    {
        get
        {
            if (_cells is not null)
                return _cells;

            var groups = Grouping.Groups(_files, GroupBy, f => _orderDates.TryGetValue(f, out var date) ? date : DateOf(f), _root);
            var slots = Grouping.Slots(groups, _files.Count);
            var slotOf = new int[_files.Count];
            for (var s = 0; s < slots.Count; s++)
                if (slots[s] >= 0)
                    slotOf[slots[s]] = s;
            return _cells = new Cells(groups, slots, slotOf);
        }
    }

    // ---- The selected file, and the multi-selection ----

    /// <summary>The index of the selected file, or -1. It follows the file when the list changes.</summary>
    public int Selected
    {
        get => _selected;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, -1);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value, _files.Count);
            _selected = value;
        }
    }

    public string? SelectedPath => _selected >= 0 ? _files[_selected] : null;

    public int MarkedCount => _marked.Count;

    public bool IsMarked(string path) => _marked.Contains(path);

    /// <summary>The files of the multi-selection, in the order they're shown.</summary>
    public List<string> MarkedPaths() => _files.Where(_marked.Contains).ToList();

    public void Mark(int index) => _marked.Add(_files[index]);

    public void ToggleMark(int index)
    {
        if (!_marked.Remove(_files[index]))
            _marked.Add(_files[index]);
    }

    public void MarkAll() => _marked.UnionWith(_files);

    public void ClearMarks() => _marked.Clear();

    /// <summary>The next range starts from this file.</summary>
    public void SetAnchor(int index) => _anchor = _files[index];

    /// <summary>
    /// Marks from the anchor to this file, both included. If the anchor has left the list, or there is
    /// none, it starts from the selected file, or else the first.
    /// </summary>
    /// <param name="add">Keep what is already marked.</param>
    public void MarkRangeTo(int index, bool add)
    {
        var from = _anchor is null ? -1 : IndexOf(_anchor);
        if (from < 0)
            from = Math.Max(_selected, 0);
        if (!add)
            _marked.Clear();
        for (var i = Math.Min(from, index); i <= Math.Max(from, index); i++)
            _marked.Add(_files[i]);
    }

    // ---- What the checks found ----

    public IReadOnlyCollection<FileCheck> Checks => _checks.Values;

    public FileCheck? CheckOf(string path) => _checks.GetValueOrDefault(path);

    /// <summary>
    /// Keeps what a check found. False, and nothing kept, if the file has left the list or changed
    /// its name while the check ran. The next sort goes by the date the check read.
    /// </summary>
    public bool AddCheck(FileCheck check)
    {
        var index = IndexOf(check.Path);
        if (index < 0)
            return false;

        var path = _files[index];
        _checks[path] = check with { Path = path };
        _modified[path] = check.ModifiedUtc.ToLocalTime();
        return true;
    }

    /// <summary>Files with the same content. Those that have left the list since are left out.</summary>
    public void AddDuplicates(IEnumerable<string> group) => _duplicates.Add(group.Where(Contains));

    /// <summary>How many files have at least one twin.</summary>
    public int DuplicateCount => _duplicates.Count;

    public bool IsDuplicate(string path) => _duplicates.IsDuplicate(path);

    public IReadOnlyList<string> DuplicatesOf(string path) => _duplicates.OthersOf(path);
}
