using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ImageLightBox.Core;
using Microsoft.Win32;

namespace ImageLightBox.Wpf;

public partial class MainWindow : Window
{
    private const int WheelNotch = 120;

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly ThumbnailLoader _loader;
    // The files with their order, selection and check results. The grid's cells are its slots: the
    // files, with a header before each group when grouping. Pages count slots, selection counts files.
    private readonly FileList _files = new();
    private readonly ObservableCollection<object> _tiles = [];
    private bool _checksDone;
    private int _cloudOnly; // Files the checks left alone, as reading them would download them.

    // Files being downloaded from the cloud, so that each is fetched once.
    private readonly HashSet<string> _downloading = new(StringComparer.OrdinalIgnoreCase);

    private UniformGrid? _panel;
    private FullScreenWindow? _fullScreen;
    private int _fullScreenShown = -1; // the index full screen last showed, for which way the transition goes
    private MapWindow? _map;
    private MapLocation? _location;
    private CancellationTokenSource? _scan;
    private GridSize _grid = new(2, 2);
    private int _decodeSize = 512;
    private int _page;
    private int _exifRequest;
    private int _wheelDelta;
    private bool _acting;
    private readonly FileDrag _drag;

    public MainWindow()
    {
        InitializeComponent();

        _drag = new FileDrag(paths => _ = ForgetMovedOutAsync(paths));
        _loader = new ThumbnailLoader(Dispatcher);
        _loader.Loaded += OnImageLoaded;
        ThumbList.ItemsSource = _tiles;

        ConfirmDeleteBox.IsChecked = _settings.ConfirmDelete;
        ConfirmMoveBox.IsChecked = _settings.ConfirmMove;
        ImagesOnlyBox.IsChecked = _settings.ImagesOnly;
        SubfoldersBox.IsChecked = _settings.IncludeSubfolders;
        UpdateScreenText();
        SourceBox.Text = _settings.SourceFolder ?? "";
        SizeBox.SelectedItem = SizeBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => TagOf(i) == _settings.ThumbnailSize) ?? SizeBox.Items[0];
        GroupBox.SelectedItem = GroupBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == _settings.GroupBy.ToString()) ?? GroupBox.Items[0];
        SortBox.SelectedItem = SortBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == _settings.Sort.ToString()) ?? SortBox.Items[0];
        UpdateFavoriteStar();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (Directory.Exists(_settings.SourceFolder))
            _ = ScanAsync();
        else
            SourceBox.Focus();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _scan?.Cancel();
        _settings.Save();
        _map?.CloseForGood();
    }

    /// <summary>The index of the selected file, or -1.</summary>
    private int Selected => _files.Selected;

    private static int TagOf(ComboBoxItem item) => int.Parse((string)item.Tag);

    // ---- Scanning ----

    private async Task ScanAsync()
    {
        var root = TypedFolder;
        if (!Directory.Exists(root))
        {
            SetStatus($"Folder not found: {root}");
            return;
        }

        _scan?.Cancel();
        var scan = _scan = new CancellationTokenSource();

        _settings.SourceFolder = root;
        UpdateFavoriteStar();
        _files.Clear(root);
        _checksDone = false;
        _cloudOnly = 0;
        UpdateCheckSummary("");
        _page = 0;
        Select(-1);
        ShowPage();
        ThumbHost.Focus();
        SetStatus("Scanning...");
        var imagesOnly = _settings.ImagesOnly;
        var includeSubfolders = _settings.IncludeSubfolders;
        var noun = imagesOnly ? "images" : "files";

        try
        {
            await Task.Run(() =>
            {
                var batch = new List<(string, DateTime)>();
                var sinceFlush = Stopwatch.StartNew();
                foreach (var file in FileScanner.Enumerate(root, scan.Token, includeSubfolders))
                {
                    if (imagesOnly && !FileKinds.IsImage(file))
                        continue;
                    batch.Add((file, ReadModified(file)));
                    if (batch.Count >= 500 || sinceFlush.ElapsedMilliseconds >= 100)
                    {
                        AddBatch(batch, scan, noun);
                        sinceFlush.Restart();
                    }
                }
                AddBatch(batch, scan, noun);
            }, scan.Token);
        }
        catch (OperationCanceledException)
        {
            return; // A newer scan owns the list now.
        }

        SetStatus(_files.Count == 0 ? $"No {noun} in {root}" : $"Found {_files.Count:N0} {noun} in {root}");
        RequestImages();
        await CheckFilesAsync(scan);
    }

    /// <summary>Metadata only, which never downloads a file that is in the cloud.</summary>
    private static DateTime ReadModified(string path)
    {
        try
        {
            return File.GetLastWriteTime(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return DateTime.MinValue;
        }
    }

    // ---- Grouping: none, by folder, by year and month ----

    private void OnGroupSelected(object sender, SelectionChangedEventArgs e)
    {
        if (GroupBox.SelectedItem is not ComboBoxItem { Tag: string tag } || !Enum.TryParse<GroupBy>(tag, out var by))
            return;
        _settings.GroupBy = by;
        if (by != _files.GroupBy)
            ApplyOrder(by, _files.Sort);
    }

    // ---- Sorting: by name, or by file date either way, within each group ----

    private void OnSortSelected(object sender, SelectionChangedEventArgs e)
    {
        if (SortBox.SelectedItem is not ComboBoxItem { Tag: string tag } || !Enum.TryParse<SortOrder>(tag, out var sort))
            return;
        _settings.Sort = sort;
        if (sort != _files.Sort)
            ApplyOrder(_files.GroupBy, sort);
    }

    /// <summary>Puts the files in the new order and shows the page the selected one is on, or the first.</summary>
    private void ApplyOrder(GroupBy groupBy, SortOrder sort)
    {
        _files.SetOrder(groupBy, sort);
        _page = Selected >= 0 ? PageOfFile(Selected) : 0;
        ShowPage();
        if (IsLoaded)
            ThumbHost.Focus();
    }

    private int PageOfFile(int file) => GridLayout.PageOf(_files.SlotOf(file), _grid.Count);

    private int PageCount => GridLayout.PageCount(_files.Slots.Count, _grid.Count);

    /// <summary>The files on a page, leaving out the group headers. In order, and next to each other.</summary>
    private IEnumerable<int> FilesOnPage(int page)
    {
        var slots = _files.Slots;
        var start = page * _grid.Count;
        for (var s = Math.Max(start, 0); s < Math.Min(start + _grid.Count, slots.Count); s++)
            if (slots[s] >= 0)
                yield return slots[s];
    }

    // ---- Copy link ----

    private void OnCopyLink(object sender, RoutedEventArgs e) => CopyLink();

    /// <summary>The full path, which pastes as a link in mail, chat and documents, and into any Open box.</summary>
    private void CopyLink()
    {
        if (_files.SelectedPath is not { } path)
            return;
        try
        {
            Clipboard.SetText(path);
            SetStatus($"Copied the link to {Path.GetFileName(path)}");
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            SetStatus($"Can't copy the link: {ex.Message}"); // Another program has the clipboard open.
        }
    }

    // ---- Copy image ----

    private void OnCopyImage(object sender, RoutedEventArgs e) => _ = CopyImageAsync();

    /// <summary>
    /// The picture itself, at full size, to paste into an image editor, and the file as well, which
    /// pastes in File Explorer as a copy.
    /// </summary>
    private async Task CopyImageAsync()
    {
        if (_files.SelectedPath is not { } path)
            return;
        var name = Path.GetFileName(path);
        if (!FileKinds.IsImage(path))
        {
            Notify($"{name} isn't a picture, so it can't be copied as an image");
            return;
        }

        Notify($"Copying {name}...");
        ImageClipboard content;
        try
        {
            // Off the UI thread: a big photo or a HEIC takes a moment, and one in the cloud downloads.
            content = await Task.Run(() => ImageClipboard.Read(path));
        }
        catch (Exception ex)
        {
            Notify(File.Exists(path) ? $"Can't copy {name} as an image: {ex.Message}" : $"{name} is gone: something else moved or deleted it");
            return;
        }

        try
        {
            Clipboard.SetDataObject(content.ToDataObject(), copy: true);
            Notify($"Copied {name} as an image");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Notify("Can't copy the image: another program has the clipboard open. Try again in a moment.");
        }
    }

    /// <summary>The status bar, and a note in full screen, where the status bar can't be seen.</summary>
    private void Notify(string text)
    {
        SetStatus(text);
        _fullScreen?.ShowNote(text);
    }

    // ---- Checks: duplicates, wrong extensions, file dates ----

    /// <summary>
    /// Looks inside every file once the scan is done: its real format and its EXIF date, then
    /// which files are identical. Tags appear on the thumbnails as results come in.
    /// </summary>
    private async Task CheckFilesAsync(CancellationTokenSource scan)
    {
        var files = _files.ToArray();
        if (files.Length == 0)
            return;

        var found = new System.Collections.Concurrent.ConcurrentQueue<FileCheck>();
        var done = 0;
        var cloudOnly = 0;
        void Flush()
        {
            if (scan != _scan)
                return;
            var touchedSelected = false;
            while (found.TryDequeue(out var check))
            {
                if (_files.AddCheck(check))
                    touchedSelected |= string.Equals(_files.SelectedPath, check.Path, StringComparison.OrdinalIgnoreCase);
            }
            RefreshTileChecks();
            UpdateCheckSummary($"Checking files... {done:N0} of {files.Length:N0}");
            if (touchedSelected)
                _ = LoadExifAsync(Selected);
        }

        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) => Flush();
        timer.Start();
        try
        {
            // Two at a time, so the thumbnails still get the disk.
            await Task.Run(() => Parallel.ForEach(files,
                new ParallelOptions { MaxDegreeOfParallelism = 2, CancellationToken = scan.Token },
                path =>
                {
                    try
                    {
                        if (CloudFile.IsCloudOnly(path))
                            Interlocked.Increment(ref cloudOnly);
                        else
                            found.Enqueue(FileChecker.Check(path));
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // Gone or locked: nothing to say about it.
                    }
                    Interlocked.Increment(ref done);
                }), scan.Token);
            timer.Stop();
            Flush();
            _cloudOnly = cloudOnly;

            UpdateCheckSummary("Looking for duplicates...");
            var sizes = _files.Checks.Select(c => (c.Path, c.Length)).ToList();
            var groups = await Task.Run(() => DuplicateFinder.Find(sizes, scan.Token), scan.Token);
            if (scan != _scan)
                return;

            foreach (var group in groups)
                _files.AddDuplicates(group);
            _checksDone = true;

            // Now that the dates taken are known, by month goes by those.
            if (_files.GroupBy == GroupBy.Month)
            {
                _files.Reorder();
                _page = Selected >= 0 ? PageOfFile(Selected) : _page;
                ShowPage();
            }
            RefreshTileChecks();
            UpdateCheckSummary();
            if (_files.SelectedPath is { } selected && _files.IsDuplicate(selected))
                _ = LoadExifAsync(Selected);
        }
        catch (OperationCanceledException)
        {
            // A newer scan owns the list now.
        }
        finally
        {
            timer.Stop();
        }
    }

    private void RefreshTileChecks()
    {
        foreach (var tile in _tiles.OfType<Tile>())
            ApplyChecks(tile);
    }

    private void ApplyChecks(Tile tile)
    {
        var others = _files.DuplicatesOf(tile.Path);
        tile.DuplicateTip = others.Count == 0
            ? null
            : "Duplicate: exactly the same content as\n" + string.Join("\n", others.Take(8)) + (others.Count > 8 ? $"\n...and {others.Count - 8} more" : "");

        var check = _files.CheckOf(tile.Path);
        if (check?.WrongExtension is { } actual)
        {
            tile.ExtensionTip = $"Wrong extension: this is really a {actual.Name} file.\nIts name should end in {actual.PreferredExtension}.";
            tile.FixExtensionLabel = $"Rename to {check.FixedName}";
        }
        else
        {
            tile.ExtensionTip = null;
            tile.FixExtensionLabel = "Fix the extension";
        }

        tile.SetFileDate(_files.ModifiedOf(tile.Path));

        tile.DateTip = check is { DateDiffers: true, Taken: { } taken }
            ? $"The file date differs from the date taken.\nTaken: {taken.LocalDateTime:g}\nFile modified: {check.ModifiedUtc.ToLocalTime():g}"
            : null;
    }

    /// <summary>The selected file's problems, shown first in the side pane.</summary>
    private IEnumerable<ExifEntry> ProblemEntries(string path)
    {
        const string section = "Problems";
        foreach (var other in _files.DuplicatesOf(path))
            yield return new(section, "Duplicate of", other);
        if (_files.CheckOf(path) is not { } check)
            yield break;
        if (check.WrongExtension is { } actual)
            yield return new(section, "Wrong extension", $"Really a {actual.Name} file, so it should be named {check.FixedName}");
        if (check is { DateDiffers: true, Taken: { } taken })
            yield return new(section, "File date differs from date taken",
                $"Taken {taken.LocalDateTime:g}, file modified {check.ModifiedUtc.ToLocalTime():g}");
    }

    /// <summary>Progress while checking, the totals after.</summary>
    private void UpdateCheckSummary(string? progress = null)
    {
        var dates = _files.Checks.Count(c => c.DateDiffers);
        var extensions = _files.Checks.Count(c => c.WrongExtension is not null);
        SyncDatesButton.IsEnabled = dates > 0;
        SyncDatesText.Text = dates > 0 ? $"Update all dates ({dates:N0})" : "Update all dates";
        FixExtensionsButton.IsEnabled = extensions > 0;
        FixExtensionsText.Text = extensions > 0 ? $"Update all extensions ({extensions:N0})" : "Update all extensions";

        if (progress is not null || !_checksDone)
        {
            CheckText.Text = progress ?? CheckText.Text;
            return;
        }

        var parts = new List<string>();
        if (_files.DuplicateCount > 0)
            parts.Add(_files.DuplicateCount == 1 ? "1 duplicate (D)" : $"{_files.DuplicateCount:N0} duplicates (D)");
        if (extensions > 0)
            parts.Add(extensions == 1 ? "1 wrong extension (E)" : $"{extensions:N0} wrong extensions (E)");
        if (dates > 0)
            parts.Add(dates == 1 ? "1 date differs (T)" : $"{dates:N0} dates differ (T)");
        var text = parts.Count == 0 ? "No duplicates or other problems" : string.Join("  ·  ", parts);
        if (_cloudOnly > 0)
            text += $"  ·  {_cloudOnly:N0} in the cloud, not checked";
        CheckText.Text = text;
    }

    private void OnSyncDate(object sender, RoutedEventArgs e) => SyncDate();

    private void SyncDate()
    {
        if (_files.SelectedPath is { } path && _files.CheckOf(path) is { DateDiffers: true })
            _ = SyncDatesAsync([path]);
    }

    private void OnSyncAllDates(object sender, RoutedEventArgs e)
    {
        var paths = _files.Checks.Where(c => c.DateDiffers).Select(c => c.Path).ToList();
        if (paths.Count == 0)
            return;
        var files = paths.Count == 1 ? "1 file" : $"{paths.Count:N0} files";
        if (Confirm($"Set the created and modified dates of {files} to the date taken in their EXIF?\n\nThe old dates aren't kept anywhere.", "Update all dates"))
            _ = SyncDatesAsync(paths);
    }

    private void OnFixAllExtensions(object sender, RoutedEventArgs e) => _ = FixAllExtensionsAsync();

    /// <summary>
    /// Renames every file tagged E in place, as X does for one. A name already taken is left
    /// alone and reported, as nothing is ever overwritten.
    /// </summary>
    private async Task FixAllExtensionsAsync()
    {
        if (_acting)
            return;
        var names = _files.Checks.Where(c => c.FixedName is not null).ToDictionary(c => c.Path, c => c.FixedName!);
        if (names.Count == 0)
            return;

        var list = Lines(names.Select(n => $"{Path.GetFileName(n.Key)}  →  {n.Value}").ToList());
        if (!Confirm($"Rename {FilesText(names.Count)} to the extension that fits their content?\n\n{list}", "Update all extensions"))
            return;

        await RunBatchAsync([.. names.Keys], "Renaming", path => (From: path, To: FileActions.Rename(path, names[path])), renamed =>
        {
            // Renamed in place, so every file keeps its position and the selection stays put.
            foreach (var (from, to) in renamed)
            {
                _files.Rename(from, to);
                _loader.Forget(from);
            }
            UpdateCheckSummary();
            ShowPage();
            if (Selected >= 0)
                Select(Selected);
            return $"Fixed the extension of {FilesText(renamed.Count)}";
        });
    }

    /// <summary>Sets each file's dates to when it was taken, then looks at it again so the tag goes.</summary>
    private async Task SyncDatesAsync(IReadOnlyList<string> paths)
    {
        if (_acting)
            return;

        var taken = new Dictionary<string, DateTimeOffset>();
        foreach (var path in paths)
            if (_files.CheckOf(path)?.Taken is { } date)
                taken[path] = date;
        if (taken.Count == 0)
            return;

        await RunBatchAsync([.. taken.Keys], "Updating date", path =>
        {
            FileChecker.SyncDate(path, taken[path]);
            return FileChecker.Check(path);
        }, updated =>
        {
            foreach (var check in updated)
                _files.AddCheck(check);
            RefreshTileChecks();
            UpdateCheckSummary();
            if (Selected >= 0)
                _ = LoadExifAsync(Selected);
            return taken.Count == 1 && updated.Count == 1
                ? $"Set the date of {Path.GetFileName(updated[0].Path)} to {taken.Values.First().LocalDateTime:g}, when it was taken"
                : $"Synced the dates of {FilesText(updated.Count)}";
        });
    }

    private void OnKeepThis(object sender, RoutedEventArgs e) => _ = KeepThisAsync();

    /// <summary>
    /// Sends every other copy of the selected file to the Recycle Bin, wherever they are, and
    /// keeps this one selected. Always asks, as the copies are mostly not on screen.
    /// </summary>
    private async Task KeepThisAsync()
    {
        if (_files.SelectedPath is not { } keep || _acting)
            return;

        var others = _files.DuplicatesOf(keep);
        if (others.Count == 0)
            return;

        var copies = others.Count == 1 ? "its duplicate" : $"its {others.Count} duplicates";
        if (!Confirm($"Keep \"{Path.GetFileName(keep)}\" and move {copies} to the Recycle Bin?\n\n{Lines(others)}", "Delete duplicates"))
            return;

        // With their folders, as copies often share a name.
        await RunBatchAsync(others, "Deleting", Recycle, deleted =>
        {
            // The kept file moves up if copies before it go.
            Forget(deleted);
            ShowSelected();
            if (deleted.Count == 0)
                return $"Kept {Path.GetFileName(keep)}";
            return $"Kept {Path.GetFileName(keep)} and deleted {(deleted.Count == 1 ? "1 duplicate" : $"{deleted.Count:N0} duplicates")} (in the Recycle Bin)";
        }, nameOf: path => path);
    }

    private void OnFixExtension(object sender, RoutedEventArgs e) => FixExtension();

    private void FixExtension()
    {
        if (_files.SelectedPath is { } path && _files.CheckOf(path)?.FixedName is { } name)
            _ = RenameToAsync(path, name);
    }

    private void AddBatch(List<(string Path, DateTime Modified)> batch, CancellationTokenSource scan, string noun)
    {
        var files = batch.ToArray();
        batch.Clear();
        Dispatcher.Invoke(() =>
        {
            if (scan != _scan)
                return;

            _files.Add(files);

            // Sorted by date or month, a new file can go anywhere, so the first page changes while the scan runs.
            if (_files.OrderNeedsSorting || _tiles.Count < _grid.Count)
                ShowPage();
            else
                UpdatePager();
            if (_files.Count > 0)
                SetStatus($"Scanning... {_files.Count:N0} {noun} so far");
        });
    }

    // ---- The page of thumbnails ----

    private void OnThumbPanelLoaded(object sender, RoutedEventArgs e)
    {
        _panel = (UniformGrid)sender;
        _panel.Columns = _grid.Columns;
        _panel.Rows = _grid.Rows;
    }

    private void OnThumbHostSizeChanged(object sender, SizeChangedEventArgs e) => UpdateGrid();

    private void OnSizeSelected(object sender, SelectionChangedEventArgs e)
    {
        if (SizeBox.SelectedItem is not ComboBoxItem item)
            return;
        _settings.ThumbnailSize = TagOf(item);
        UpdateGrid();
        if (IsLoaded)
            ThumbHost.Focus();
    }

    /// <summary>Works out what fits, and keeps the selected or else the first file on screen if that changed.</summary>
    private void UpdateGrid()
    {
        var (width, height) = (ThumbHost.ActualWidth, ThumbHost.ActualHeight);
        if (width <= 0 || height <= 0)
            return;

        var grid = GridLayout.Fit(width, height, _settings.ThumbnailSize);
        var decodeSize = GridLayout.DecodeSize(
            Math.Max(width / grid.Columns, height / grid.Rows) * VisualTreeHelper.GetDpi(this).DpiScaleX);
        if (grid == _grid && decodeSize == _decodeSize)
            return;

        var anchor = Selected >= 0 ? _files.SlotOf(Selected) : _page * _grid.Count;
        _grid = grid;
        _decodeSize = decodeSize;
        _page = GridLayout.PageOf(anchor, grid.Count);
        if (_panel is not null)
        {
            _panel.Columns = grid.Columns;
            _panel.Rows = grid.Rows;
        }
        ShowPage();
    }

    private void ShowPage()
    {
        var pageSize = _grid.Count;
        var slots = _files.Slots;
        _page = Math.Clamp(_page, 0, PageCount - 1);

        _tiles.Clear();
        var start = _page * pageSize;
        for (var s = start; s < Math.Min(start + pageSize, slots.Count); s++)
        {
            if (slots[s] < 0)
            {
                var group = _files.Groups[~slots[s]];
                var folder = _files.GroupBy == GroupBy.Folder ? Path.GetDirectoryName(_files[group.Start]) : null;
                _tiles.Add(new GroupHeader(group.Title, group.Count, _files.GroupBy, folder));
                continue;
            }

            var i = slots[s];
            var image = _loader.GetBest(_files[i], _decodeSize, out var failed);
            var tile = new Tile(i, _files[i], CloudFile.IsCloudOnly(_files[i])) { Image = image, Failed = failed, IsSelected = i == Selected, IsMarked = _files.IsMarked(_files[i]), HasLocation = i == Selected && _location is not null };
            ApplyChecks(tile);
            _tiles.Add(tile);
        }

        UpdatePager();
        RequestImages();
    }

    private void UpdatePager()
    {
        var pages = PageCount;
        var onPage = FilesOnPage(_page).ToList();
        var range = onPage.Count == 0 ? "" : $"{onPage[0] + 1:N0}–{onPage[^1] + 1:N0} of {_files.Count:N0}  ·  ";

        var marked = _files.MarkedCount == 0 ? "" : $"  ·  {_files.MarkedCount:N0} selected";
        PageText.Text = _files.Count == 0 ? "" : $"{range}Page {_page + 1:N0} of {pages:N0}{marked}";
        PageUpButton.IsEnabled = _page > 0;
        PageDownButton.IsEnabled = _page < pages - 1;

        EmptyHint.Visibility = _files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_files.Count == 0 && _settings.SourceFolder is not null && _scan is not null)
            EmptyHint.Text = "No files to show.";
    }

    /// <summary>What's on screen first, then the neighbours so that the next flip is instant.</summary>
    private void RequestImages()
    {
        if (_fullScreen is { } fullScreen)
        {
            var requests = new[] { Selected, Selected + 1, Selected - 1, Selected + 2 }
                .Where(i => i >= 0 && i < _files.Count && FileKinds.HasPicture(_files[i]))
                .Select(i => new ImageRequest(_files[i], fullScreen.DecodeSize));
            _loader.Request(requests);
            return;
        }

        var pages = new[] { _page, _page + 1, _page - 1, _page + 2 };
        _loader.Request(pages
            .SelectMany(FilesOnPage)
            .Where(i => FileKinds.HasPicture(_files[i]))
            .Select(i => new ImageRequest(_files[i], _decodeSize)));
    }

    private void OnImageLoaded(ImageRequest request, BitmapSource? image)
    {
        if (_fullScreen is { } fullScreen && fullScreen.ImagePath == request.Path
            && (request.Size == fullScreen.DecodeSize || !fullScreen.HasImage))
            fullScreen.SetImage(image, failed: image is null);

        foreach (var tile in _tiles.OfType<Tile>())
        {
            if (tile.Path != request.Path)
                continue;
            if (request.Size == _decodeSize || tile.Image is null)
            {
                tile.Image = image ?? tile.Image;
                tile.Failed = image is null && request.Size == _decodeSize;
            }
            break;
        }
    }

    // ---- Paging and selecting ----

    /// <summary>Paging away deselects, so that a key never acts on a file that isn't on screen.</summary>
    private void GoToPage(int page)
    {
        page = Math.Clamp(page, 0, PageCount - 1);
        if (page == _page)
            return;
        _page = page;
        Select(-1);
        ShowPage();
    }

    private void Select(int index)
    {
        _files.Selected = index;

        if (index >= 0 && PageOfFile(index) != _page)
        {
            _page = PageOfFile(index);
            ShowPage();
        }
        else
        {
            foreach (var tile in _tiles.OfType<Tile>())
                tile.IsSelected = tile.Index == index;
        }

        _ = LoadExifAsync(index);

        if (_fullScreen is not null && index >= 0)
            ShowInFullScreen();
    }

    private async Task LoadExifAsync(int index)
    {
        var request = ++_exifRequest;
        SetLocation(null);
        if (index < 0)
        {
            ExifList.ItemsSource = null;
            ExifHint.Visibility = Visibility.Visible;
            return;
        }

        var path = _files[index];
        var details = await Task.Run(() => ExifReader.ReadDetails(path));
        if (request != _exifRequest)
            return; // The selection moved on while reading.

        var view = new ListCollectionView(ProblemEntries(path).Concat(details.Entries).ToList());
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ExifEntry.Section)));
        ExifList.ItemsSource = view;
        ExifHint.Visibility = Visibility.Collapsed;
        ExifScroll.ScrollToTop();

        SetLocation(details.Location);

        // A closed map is only hidden. It must not keep sending locations.
        if (_map is { IsVisible: true })
            _map.ShowLocation(details.Location, Path.GetFileName(path));
    }

    private void SetLocation(MapLocation? location)
    {
        _location = location;
        foreach (var tile in _tiles.OfType<Tile>())
            tile.HasLocation = tile.Index == Selected && location is not null;
    }

    private void OnTileLeftDown(object sender, MouseButtonEventArgs e)
    {
        ThumbHost.Focus();
        var tile = (Tile)((FrameworkElement)sender).DataContext;
        var modifiers = Keyboard.Modifiers;

        if (modifiers == ModifierKeys.Shift)
        {
            // Either a Shift+click or the start of a move. The range is selected only when the button
            // comes up without a drag, or else dragging one file would take the whole range along.
            _drag.Press(_files.IsMarked(tile.Path) ? _files.MarkedPaths() : [tile.Path], e, this);
            return;
        }
        if (modifiers.HasFlag(ModifierKeys.Shift))
        {
            SelectRangeTo(tile.Index, add: modifiers.HasFlag(ModifierKeys.Control));
            return;
        }
        if (modifiers.HasFlag(ModifierKeys.Control))
        {
            // Ctrl+click adds to or takes from the selection, starting with the file already selected.
            if (_files.MarkedCount == 0 && Selected >= 0 && Selected != tile.Index)
                _files.Mark(Selected);
            ToggleMark(tile.Index);
            _files.SetAnchor(tile.Index);
            Select(tile.Index);
            return;
        }

        // A plain click on one of several selected files keeps them, so that they can be dragged out together.
        if (!_files.IsMarked(tile.Path))
            ClearMarks();
        _files.SetAnchor(tile.Index);
        Select(tile.Index);
        _drag.Press(_files.MarkedCount > 0 ? _files.MarkedPaths() : [tile.Path], e, this);
        if (e.ClickCount == 2)
            OpenFullScreen();
    }

    /// <summary>Shift+click selects the range from the last click; with Ctrl it adds to what's selected.</summary>
    private void SelectRangeTo(int index, bool add)
    {
        _files.MarkRangeTo(index, add);
        Select(index);
        UpdateMarks();
    }

    // Dragging a thumbnail out drops the file itself, which copies it, or with Shift moves it.
    private void OnTileMouseMove(object sender, MouseEventArgs e) => _drag.Move((DependencyObject)sender, e, this);

    // A click on one of several selected files that didn't become a drag selects just that one,
    // and a Shift+click that didn't selects the range.
    private void OnTileLeftUp(object sender, MouseButtonEventArgs e)
    {
        var wasPressed = _drag.IsPressed;
        _drag.Cancel();
        if (wasPressed && _drag.IsMove)
        {
            if (((FrameworkElement)sender).DataContext is Tile clicked)
                SelectRangeTo(clicked.Index, add: false);
            return;
        }
        if (wasPressed && Keyboard.Modifiers == ModifierKeys.None && _files.MarkedCount > 0
            && ((FrameworkElement)sender).DataContext is Tile tile && _files.IsMarked(tile.Path))
            ClearMarks();
    }

    // Before the context menu opens, whose commands then apply to this image, or to all
    // selected files when it is one of them.
    private void OnTileRightDown(object sender, MouseButtonEventArgs e)
    {
        ThumbHost.Focus();
        var tile = (Tile)((FrameworkElement)sender).DataContext;
        if (!_files.IsMarked(tile.Path))
            ClearMarks();
        _files.SetAnchor(tile.Index);
        Select(tile.Index);
    }

    /// <summary>Delete, move and copy say how many files they are about to act on.</summary>
    private void OnTileMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (((FrameworkElement)sender).ContextMenu is not { } menu)
            return;
        var count = ActionTargets().Count;
        var files = count > 1 ? $" {count:N0} files" : "";
        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            item.Header = item.Tag switch
            {
                "Delete" => $"Delete{files}",
                "Move" => $"Move{files} to...",
                "Copy" => $"Copy{files} to...",
                _ => item.Header,
            };
        }
    }

    // ---- Multi-selection ----

    /// <summary>
    /// What delete, move and copy act on: the multi-selection, or else the selected file.
    /// Full screen always acts on the file it shows.
    /// </summary>
    private List<string> ActionTargets() =>
        _fullScreen is null && _files.MarkedCount > 0 ? _files.MarkedPaths()
        : Selected >= 0 ? [_files[Selected]]
        : [];

    private void ToggleMark(int index)
    {
        _files.ToggleMark(index);
        UpdateMarks();
    }

    /// <summary>Space: like a Ctrl+click on the selected file.</summary>
    private void ToggleSelected()
    {
        if (Selected < 0)
            return;
        ToggleMark(Selected);
        _files.SetAnchor(Selected);
    }

    private void MarkAll()
    {
        _files.MarkAll();
        UpdateMarks();
        SetStatus($"Selected all {_files.Count:N0} files: Delete, M or C acts on all of them, Esc unselects");
    }

    private void ClearMarks()
    {
        if (_files.MarkedCount == 0)
            return;
        _files.ClearMarks();
        UpdateMarks();
    }

    private void UpdateMarks()
    {
        foreach (var tile in _tiles.OfType<Tile>())
            tile.IsMarked = _files.IsMarked(tile.Path);
        UpdatePager();
    }

    private void OnThumbWheel(object sender, MouseWheelEventArgs e)
    {
        // Precision touchpads send many small deltas for what is one notch on a mouse.
        _wheelDelta += e.Delta;
        if (Math.Abs(_wheelDelta) >= WheelNotch)
        {
            GoToPage(_page + (_wheelDelta > 0 ? -1 : 1));
            _wheelDelta = 0;
        }
        e.Handled = true;
    }

    private void OnPageUp(object sender, RoutedEventArgs e) => GoToPage(_page - 1);

    private void OnPageDown(object sender, RoutedEventArgs e) => GoToPage(_page + 1);

    // ---- Keyboard ----

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // No shortcuts underneath a card.
        if (AboutPanel.IsVisible)
        {
            AboutPanel.HandleKey(e);
            return;
        }
        if (FavoritesPanel.IsVisible)
        {
            FavoritesPanel.HandleKey(e);
            return;
        }
        if (e.Key == Key.F1 && Keyboard.Modifiers == ModifierKeys.None)
        {
            OnAbout(this, e);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.D && Keyboard.Modifiers == ModifierKeys.Control)
        {
            OpenFavorites();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.System && e.SystemKey == Key.Up && Keyboard.Modifiers == ModifierKeys.Alt)
        {
            if (!e.IsRepeat)
                GoUpOneLevel();
            e.Handled = true;
            return;
        }

        // Typing in the source box or choosing a size keeps its keys.
        if (Keyboard.FocusedElement is TextBox or ComboBox or ComboBoxItem)
            return;
        e.Handled = HandleKey(e.Key, e.IsRepeat);
    }

    private bool HandleKey(Key key, bool isRepeat)
    {
        if (key == Key.C && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (!isRepeat)
                CopyLink();
            return true;
        }
        if (key == Key.C && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            if (!isRepeat)
                _ = CopyImageAsync();
            return true;
        }
        if (key == Key.A && Keyboard.Modifiers == ModifierKeys.Control && _fullScreen is null)
        {
            if (!isRepeat)
                MarkAll();
            return true;
        }
        if (Keyboard.Modifiers != ModifierKeys.None)
            return false;

        // Holding a key down must not run through a whole folder of files.
        if (key is Key.Delete or Key.M or Key.C or Key.L or Key.F2 or Key.Enter or Key.F11
            or Key.K or Key.X or Key.T or Key.O or Key.E or Key.G)
        {
            if (!isRepeat)
                _ = RunKeyCommand(key);
            return true;
        }

        if (_fullScreen is not null)
        {
            switch (key)
            {
                case Key.Left or Key.Up or Key.PageUp: Step(-1); return true;
                case Key.Right or Key.Down or Key.PageDown: Step(1); return true;
                case Key.Home: SelectIfAny(0); return true;
                case Key.End: SelectIfAny(_files.Count - 1); return true;
                default: return false;
            }
        }

        switch (key)
        {
            case Key.PageUp: GoToPage(_page - 1); return true;
            case Key.PageDown: GoToPage(_page + 1); return true;
            case Key.Home: GoToPage(0); return true;
            case Key.End: GoToPage(int.MaxValue); return true;
            case Key.Left: Step(-1); return true;
            case Key.Right: Step(1); return true;
            case Key.Up: Step(-_grid.Columns); return true;
            case Key.Down: Step(_grid.Columns); return true;
            case Key.Space when !isRepeat: ToggleSelected(); return true;
            case Key.Space: return true;
            case Key.Escape when _files.MarkedCount > 0: ClearMarks(); return true;
            case Key.Escape: Select(-1); return true;
            default: return false;
        }
    }

    private async Task RunKeyCommand(Key key)
    {
        switch (key)
        {
            case Key.Delete: await DeleteAsync(); break;
            case Key.M: await MoveAsync(); break;
            case Key.C: await CopyAsync(); break;
            case Key.L: ShowMap(); break;
            case Key.F2: await RenameAsync(); break;
            case Key.K: await KeepThisAsync(); break;
            case Key.X: FixExtension(); break;
            case Key.T: SyncDate(); break;
            case Key.O: OpenWithDefault(); break;
            case Key.E: ShowInExplorer(); break;
            case Key.G: DownloadSelected(); break;
            default: OpenFullScreen(); break;
        }
    }

    private void Step(int delta)
    {
        if (_files.Count == 0)
            return;
        if (Selected < 0)
        {
            if (FilesOnPage(_page).Select(i => (int?)i).FirstOrDefault() is { } first)
                Select(first);
            return;
        }

        // Steps go by cells, so up and down keep the column past a group header. A header
        // can't be selected: the step goes on past it, or stays put at the very start.
        var slots = _files.Slots;
        var direction = delta < 0 ? -1 : 1;
        var target = Math.Clamp(_files.SlotOf(Selected) + delta, 0, slots.Count - 1);
        while (target >= 0 && target < slots.Count && slots[target] < 0)
            target += direction;
        if (target >= 0 && target < slots.Count)
            Select(slots[target]);
    }

    private void SelectIfAny(int index)
    {
        if (_files.Count > 0)
            Select(index);
    }

    // ---- Source folder ----

    private void OnOpen(object sender, RoutedEventArgs e) => _ = ScanAsync();

    private void OnSourceKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            _ = ScanAsync();
    }

    /// <summary>What the source box says, without the quotes that Copy as path in File Explorer puts around it.</summary>
    private string TypedFolder => SourceBox.Text.Trim().Trim('"');

    private void OpenFolder(string folder)
    {
        SourceBox.Text = folder;
        _ = ScanAsync();
    }

    // The folder above the one in the source box, or null at the top of a drive.
    private string? ParentFolder()
    {
        var path = TypedFolder;
        if (path.Length == 0)
            return null;
        try
        {
            return Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private void OnSourceTextChanged(object sender, TextChangedEventArgs e) =>
        UpButton.IsEnabled = ParentFolder() is { } parent && Directory.Exists(parent);

    private void OnUpOneLevel(object sender, RoutedEventArgs e) => GoUpOneLevel();

    private void GoUpOneLevel()
    {
        if (ParentFolder() is { } parent && Directory.Exists(parent))
            OpenFolder(parent);
    }

    // A folder's group header opens that folder.
    private void OnHeaderClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: GroupHeader { Folder: { } folder } } && Directory.Exists(folder))
        {
            e.Handled = true;
            OpenFolder(folder);
        }
    }

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Choose the source folder" };
        if (Directory.Exists(TypedFolder))
            dialog.InitialDirectory = TypedFolder;
        if (dialog.ShowDialog(this) == true)
            OpenFolder(dialog.FolderName);
    }

    // ---- Drag and drop a folder ----

    // A dropped folder becomes the source; a dropped file opens the folder it is in.
    private static string? DroppedFolder(DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } paths)
            return null;
        var path = paths[0];
        if (Directory.Exists(path))
            return path;
        return File.Exists(path) ? Path.GetDirectoryName(path) : null;
    }

    // A file dragged out of the app and back in again is left alone: it would only rescan its folder.
    private void OnPreviewDragOver(object sender, DragEventArgs e)
    {
        e.Effects = !FileDrag.IsActive && DroppedFolder(e) is not null ? DragDropEffects.Link : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnPreviewDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (FileDrag.IsActive || DroppedFolder(e) is not { } folder)
            return;
        Activate();
        OpenFolder(folder);
    }

    // ---- Actions on the selected image ----

    private void OnConfirmChanged(object sender, RoutedEventArgs e)
    {
        _settings.ConfirmDelete = ConfirmDeleteBox.IsChecked == true;
        _settings.ConfirmMove = ConfirmMoveBox.IsChecked == true;
    }

    private void OnImagesOnlyChanged(object sender, RoutedEventArgs e)
    {
        _settings.ImagesOnly = ImagesOnlyBox.IsChecked == true;
        RescanIfOpen();
    }

    private void OnSubfoldersChanged(object sender, RoutedEventArgs e)
    {
        _settings.IncludeSubfolders = SubfoldersBox.IsChecked == true;
        RescanIfOpen();
    }

    private void RescanIfOpen()
    {
        if (_settings.SourceFolder is not null && Directory.Exists(TypedFolder))
            _ = ScanAsync();
    }

    private void OnDelete(object sender, RoutedEventArgs e) => _ = DeleteAsync();

    private void OnMove(object sender, RoutedEventArgs e) => _ = MoveAsync();

    private void OnCopy(object sender, RoutedEventArgs e) => _ = CopyAsync();

    private void OnRename(object sender, RoutedEventArgs e) => _ = RenameAsync();

    private void OnFullScreen(object sender, RoutedEventArgs e) => OpenFullScreen();

    private void OnMap(object sender, RoutedEventArgs e) => ShowMap();

    private void OnOpenWithDefault(object sender, RoutedEventArgs e) => OpenWithDefault();

    private void OpenWithDefault()
    {
        if (Selected >= 0)
            OpenExternally(_files[Selected], FileActions.OpenWithDefaultApp, "in its default program");
    }

    private void OnShowInExplorer(object sender, RoutedEventArgs e) => ShowInExplorer();

    private void ShowInExplorer()
    {
        if (Selected >= 0)
            OpenExternally(_files[Selected], FileActions.ShowInExplorer, "in File Explorer");
    }

    private Window ActiveOwner => _fullScreen ?? (Window)this;

    private async Task DeleteAsync()
    {
        if (HasMarkedTargets)
        {
            await DeleteManyAsync(_files.MarkedPaths());
            return;
        }
        if (_files.SelectedPath is not { } path || _acting)
            return;

        var name = Path.GetFileName(path);
        if (_settings.ConfirmDelete && !Confirm($"Move \"{name}\" to the Recycle Bin?", "Delete file"))
            return;

        await ActAsync(path, () =>
        {
            FileActions.Recycle(path);
            return $"Deleted {name} (it's in the Recycle Bin)";
        }, removesFile: true);
    }

    private async Task MoveAsync()
    {
        if (HasMarkedTargets)
        {
            await MoveManyAsync(_files.MarkedPaths());
            return;
        }
        if (_files.SelectedPath is not { } path || _acting)
            return;

        var name = Path.GetFileName(path);
        if (PickTarget(path, $"Move {name} to") is not var (folder, newName))
            return;
        if (FileActions.IsInFolder(path, folder))
        {
            // A new name in its own folder is a rename, and the file stays in the list.
            if (string.Equals(newName, name, StringComparison.OrdinalIgnoreCase))
                SetStatus($"{name} already is in {folder}");
            else if (FileActions.NameProblem(path, newName) is { } problem)
                SetStatus(problem);
            else
                await RenameToAsync(path, newName);
            return;
        }
        if (_settings.ConfirmMove && !Confirm($"Move \"{name}\" to {Path.Combine(folder, newName)}?", "Move file"))
            return;

        await ActAsync(path, () => $"Moved {name} to {FileActions.Move(path, folder, newName)}", removesFile: true);
    }

    private async Task CopyAsync()
    {
        if (HasMarkedTargets)
        {
            await CopyManyAsync(_files.MarkedPaths());
            return;
        }
        if (_files.SelectedPath is not { } path || _acting)
            return;

        var name = Path.GetFileName(path);
        if (PickTarget(path, $"Copy {name} to") is not var (folder, newName))
            return;

        await ActAsync(path, () => $"Copied {name} to {FileActions.Copy(path, folder, newName)}", removesFile: false);
    }

    /// <summary>Renames in place: the file keeps its position in the list and stays selected.</summary>
    private async Task RenameAsync()
    {
        if (_files.SelectedPath is not { } path || _acting)
            return;

        var dialog = new RenameWindow(ActiveOwner, path);
        if (dialog.ShowDialog() != true)
            return;
        await RenameToAsync(path, dialog.NewName);
    }

    /// <summary>By path, as a scan can put the files in another order while a dialog is open or the rename runs.</summary>
    private async Task RenameToAsync(string path, string newName)
    {
        if (newName == Path.GetFileName(path) || _acting)
            return;

        _acting = true;
        try
        {
            var renamed = await Task.Run(() => FileActions.Rename(path, newName));
            _files.Rename(path, renamed);
            _loader.Forget(path);
            UpdateCheckSummary();
            ShowPage();
            if (_files.SelectedPath == renamed)
                Select(Selected);
            SetStatus($"Renamed {Path.GetFileName(path)} to {newName}");
        }
        catch (FileNotFoundException)
        {
            RemoveFromList([path]);
            SetStatus($"{Path.GetFileName(path)} is gone: something else moved or deleted it");
        }
        catch (Exception ex)
        {
            SetStatus($"Failed: {ex.Message}");
            MessageBox.Show(ActiveOwner, ex.Message, Path.GetFileName(path), MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _acting = false;
        }
    }

    // ---- Actions on many files: delete, move and copy the multi-selection, and fix what the checks found ----

    private bool HasMarkedTargets => _fullScreen is null && _files.MarkedCount > 0;

    private static string FilesText(int count) => count == 1 ? "1 file" : $"{count:N0} files";

    private static string NameList(IReadOnlyList<string> paths) => Lines(paths.Select(p => Path.GetFileName(p)).ToList());

    private static string Lines(IReadOnlyList<string> lines) =>
        string.Join("\n", lines.Take(15)) + (lines.Count > 15 ? $"\n...and {lines.Count - 15:N0} more" : "");

    /// <summary>Always asks, whatever Confirm delete says: the files are mostly not all on screen.</summary>
    private async Task DeleteManyAsync(List<string> paths)
    {
        if (_acting || paths.Count == 0)
            return;
        if (!Confirm($"Move {FilesText(paths.Count)} to the Recycle Bin?\n\n{NameList(paths)}", "Delete files"))
            return;

        await RunBatchAsync(paths, "Deleting", Recycle, deleted =>
        {
            RemoveAndSelectNext(deleted);
            return $"Deleted {FilesText(deleted.Count)} (in the Recycle Bin)";
        });
    }

    private async Task MoveManyAsync(List<string> paths)
    {
        if (_acting || paths.Count == 0 || PickFolder($"Move {FilesText(paths.Count)} to") is not { } folder)
            return;

        // Those already in that folder stay where they are, and in the list.
        var already = paths.Count(p => FileActions.IsInFolder(p, folder));
        paths = paths.Where(p => !FileActions.IsInFolder(p, folder)).ToList();
        var alreadyText = already == 0 ? "" : $", {FilesText(already)} already there";
        if (paths.Count == 0)
        {
            SetStatus($"All {FilesText(already)} already are in {folder}");
            return;
        }
        if (_settings.ConfirmMove && !Confirm($"Move {FilesText(paths.Count)} to {folder}?\n\n{NameList(paths)}", "Move files"))
            return;

        await RunBatchAsync(paths, "Moving", path =>
        {
            FileActions.Move(path, folder);
            return path;
        }, moved =>
        {
            RemoveAndSelectNext(moved);
            return $"Moved {FilesText(moved.Count)} to {folder}{alreadyText}";
        });
    }

    /// <summary>The files stay selected, so that they can be copied somewhere else too, or then deleted.</summary>
    private async Task CopyManyAsync(List<string> paths)
    {
        if (_acting || paths.Count == 0 || PickFolder($"Copy {FilesText(paths.Count)} to") is not { } folder)
            return;

        await RunBatchAsync(paths, "Copying", path => FileActions.Copy(path, folder),
            copies => $"Copied {FilesText(copies.Count)} to {folder}");
    }

    /// <summary>
    /// After files were dragged out with Shift: takes each off the list once it has left its folder.
    /// File Explorer moves them in its own time, which between drives can be long, and may be cancelled
    /// or refused; a file that stays put stays in the list.
    /// </summary>
    private async Task ForgetMovedOutAsync(IReadOnlyList<string> paths)
    {
        var waiting = paths.ToList();
        var moved = 0;
        var giveUp = DateTime.UtcNow.AddMinutes(30);
        while (waiting.Count > 0 && DateTime.UtcNow < giveUp)
        {
            // With the folder gone too, it's more likely an unplugged drive than a move.
            var left = await Task.Run(() => waiting
                .Where(p => !File.Exists(p) && Directory.Exists(Path.GetDirectoryName(p)))
                .ToList());
            if (left.Count > 0)
            {
                waiting.RemoveAll(left.Contains);
                moved += left.Count;
                RemoveFromList(left);
                SetStatus(paths.Count == 1
                    ? $"Moved {Path.GetFileName(paths[0])} out"
                    : $"Moved {moved:N0} of {FilesText(paths.Count)} out");
            }
            if (waiting.Count > 0)
                await Task.Delay(300);
        }
    }

    /// <summary>
    /// Takes files that have gone off the list and the screen. The selected file stays selected; if it
    /// was one of them, the next file moves into its place and gets selected, ready for the next decision.
    /// </summary>
    private void RemoveFromList(IReadOnlyCollection<string> paths)
    {
        var selected = _files.SelectedPath;
        if (Forget(paths) < 0)
            return; // Another folder was opened meanwhile.

        if (_files.SelectedPath == selected)
            ShowPage();
        else
            ShowSelected();
    }

    /// <summary>Takes files out of the list, and their pictures out of memory. Returns where the first of them was, or -1.</summary>
    private int Forget(IReadOnlyCollection<string> paths)
    {
        foreach (var path in paths)
            _loader.Forget(path);
        var first = _files.Remove(paths);
        UpdateCheckSummary();
        return first;
    }

    /// <summary>Goes to the selected file after files have left the list. With none left, full screen has nothing to show.</summary>
    private void ShowSelected()
    {
        if (Selected >= 0)
            _page = PageOfFile(Selected);
        else if (_files.Count == 0)
            _fullScreen?.Close();
        ShowPage();
        Select(Selected);
    }

    private string? PickFolder(string title)
    {
        var dialog = new OpenFolderDialog { Title = title };
        var initial = _settings.LastTargetFolder ?? _settings.SourceFolder;
        if (Directory.Exists(initial))
            dialog.InitialDirectory = initial;
        if (dialog.ShowDialog(ActiveOwner) != true)
            return null;

        _settings.LastTargetFolder = dialog.FolderName;
        return dialog.FolderName;
    }

    /// <summary>
    /// Runs the action on each file in turn, off the UI thread, then says how it went. A file that
    /// fails stays in the list, and one that is gone leaves it. Check <see cref="_acting"/> before
    /// asking the user anything.
    /// </summary>
    /// <param name="doing">For the progress, as in "Deleting 3 of 10...".</param>
    /// <param name="finish">Gets what the action returned for each file it was done on, updates the list and the screen, and returns the status text.</param>
    /// <param name="nameOf">How a file that failed is named. By its file name, unless told otherwise.</param>
    private async Task RunBatchAsync<T>(IReadOnlyList<string> paths, string doing, Func<string, T> action,
        Func<IReadOnlyList<T>, string> finish, Func<string, string?>? nameOf = null)
    {
        nameOf ??= Path.GetFileName;
        _acting = true;
        try
        {
            var progress = new Progress<int>(n => SetStatus($"{doing} {n:N0} of {paths.Count:N0}..."));
            var (done, gone, failures) = await Task.Run(() => Batch.Run(paths, action, progress));

            var status = finish(done);
            if (gone.Count > 0)
            {
                RemoveFromList(gone);
                status += $", {FilesText(gone.Count)} gone (something else moved or deleted them)";
            }
            if (failures.Count > 0)
                status += $", {failures.Count:N0} failed";
            SetStatus(status);

            if (failures.Count > 0)
                MessageBox.Show(ActiveOwner, Lines(failures.Select(f => $"{nameOf(f.Path)}: {f.Reason}").ToList()),
                    $"{FilesText(failures.Count)} failed", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _acting = false;
        }
    }

    private static string Recycle(string path)
    {
        FileActions.Recycle(path);
        return path;
    }

    /// <summary>
    /// After several files were deleted or moved. Like after a single one, the next file moves into
    /// the place of the first that went, and is selected.
    /// </summary>
    private void RemoveAndSelectNext(IReadOnlyCollection<string> paths)
    {
        if (Forget(paths) is var first && first < 0)
            return;
        _files.Selected = Math.Min(first, _files.Count - 1);
        ShowSelected();
    }

    private bool Confirm(string message, string title) =>
        MessageBox.Show(ActiveOwner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes) == MessageBoxResult.Yes;

    /// <summary>
    /// Where to move or copy a file to, with its name filled in so that it can be changed on the way.
    /// A name that is taken isn't overwritten: the file becomes "name (1).jpg", as always.
    /// </summary>
    private (string Folder, string FileName)? PickTarget(string path, string title)
    {
        var extension = Path.GetExtension(path);
        var dialog = new SaveFileDialog
        {
            Title = title,
            FileName = Path.GetFileName(path),
            // A name typed without an extension keeps the file's own.
            DefaultExt = extension,
            AddExtension = extension.Length > 0,
            Filter = "All files (*.*)|*.*",
            OverwritePrompt = false,
        };
        var initial = _settings.LastTargetFolder ?? _settings.SourceFolder;
        if (Directory.Exists(initial))
            dialog.InitialDirectory = initial;
        if (dialog.ShowDialog(ActiveOwner) != true)
            return null;

        var folder = Path.GetDirectoryName(dialog.FileName)!;
        _settings.LastTargetFolder = folder;
        return (folder, Path.GetFileName(dialog.FileName));
    }

    private async Task ActAsync(string path, Func<string> action, bool removesFile)
    {
        _acting = true;
        try
        {
            var status = await Task.Run(action);
            if (removesFile)
                RemoveFromList([path]);
            SetStatus(status);
        }
        catch (FileNotFoundException)
        {
            RemoveFromList([path]);
            SetStatus($"{Path.GetFileName(path)} is gone: something else moved or deleted it");
        }
        catch (Exception ex)
        {
            SetStatus($"Failed: {ex.Message}");
            MessageBox.Show(ActiveOwner, ex.Message, Path.GetFileName(path), MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _acting = false;
        }
    }

    private void PlayVideo(string path) => OpenExternally(path, FileActions.OpenWithDefaultApp, "in its default player");

    private void OpenExternally(string path, Action<string> open, string where)
    {
        var name = Path.GetFileName(path);
        try
        {
            open(path);
            SetStatus($"Opened {name} {where}");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or FileNotFoundException or InvalidOperationException)
        {
            SetStatus($"Can't open {name}: {ex.Message}");
        }
    }

    // ---- The cards over the window: About and favorites ----

    private void OnAbout(object sender, RoutedEventArgs e)
    {
        MainLayer.IsEnabled = false;
        AboutPanel.Open();
    }

    private void OnFavorites(object sender, RoutedEventArgs e) => OpenFavorites();

    private void OpenFavorites()
    {
        MainLayer.IsEnabled = false;
        FavoritesPanel.Open(_settings.FavoriteFolders, _settings.SourceFolder);
    }

    private void OnCardClosed()
    {
        MainLayer.IsEnabled = true;
        ThumbHost.Focus();
    }

    // The restart after an update ends the process without raising Closing, which is where settings are saved.
    private void OnRestarting() => _settings.Save();

    private void OnFavoriteRemoved()
    {
        _settings.Save();
        UpdateFavoriteStar();
    }

    // ---- Map ----

    /// <summary>Nothing leaves this PC until here: the map window sends the location to OpenStreetMap.</summary>
    private void ShowMap()
    {
        if (Selected < 0 || _location is null)
            return;

        // Owned by this window even from full screen, as closing its owner would end it.
        if (_map is null)
        {
            _map = new MapWindow { Owner = this };
            _map.Closed += (_, _) => _map = null;
        }

        // Full screen is a sibling, and would cover it after a click.
        _map.Topmost = _fullScreen is not null;
        _map.Show();
        _map.ShowLocation(_location, Path.GetFileName(_files[Selected]));
    }

    // ---- Full screen ----

    /// <summary>A menu of the monitors attached now. The choice is remembered, and a monitor that is gone means this window's.</summary>
    private void OnChooseScreen(object sender, RoutedEventArgs e)
    {
        ScreenMenu.Items.Clear();
        var chosen = Monitors.Find(_settings.FullScreenMonitor);
        AddScreenItem("The screen this window is on", null, chosen is null);
        ScreenMenu.Items.Add(new Separator());
        var monitors = Monitors.All();
        for (var i = 0; i < monitors.Count; i++)
            AddScreenItem(ScreenLabel(monitors[i], i), monitors[i].DeviceName, chosen?.DeviceName == monitors[i].DeviceName);

        // How full screen changes files; V steps through them there.
        ScreenMenu.Items.Add(new Separator());
        ScreenMenu.Items.Add(new MenuItem { Header = "Transition (V in full screen)", IsEnabled = false });
        foreach (var kind in Enum.GetValues<FullScreenTransition>())
        {
            var item = new MenuItem { Header = FullScreenWindow.TransitionLabel(kind), IsCheckable = true, IsChecked = kind == _settings.FullScreenTransition };
            item.Click += (_, _) =>
            {
                _settings.FullScreenTransition = kind;
                _settings.Save();
            };
            ScreenMenu.Items.Add(item);
        }
        ScreenMenu.Items.Add(new Separator());
        var sound = new MenuItem { Header = "Projector click sound", IsCheckable = true, IsChecked = _settings.ProjectorSound };
        sound.Click += (_, _) =>
        {
            _settings.ProjectorSound = sound.IsChecked;
            _settings.Save();
            if (sound.IsChecked)
                ProjectorSound.Play(); // so you hear what you turned on
        };
        ScreenMenu.Items.Add(sound);
        ScreenMenu.PlacementTarget = ScreenButton;
        ScreenMenu.IsOpen = true;
    }

    private void AddScreenItem(string header, string? deviceName, bool isChecked)
    {
        var item = new MenuItem { Header = header, IsCheckable = true, IsChecked = isChecked };
        item.Click += (_, _) =>
        {
            _settings.FullScreenMonitor = deviceName;
            _settings.Save();
            UpdateScreenText();
        };
        ScreenMenu.Items.Add(item);
    }

    private static string ScreenLabel(DisplayMonitor monitor, int index) =>
        $"Screen {index + 1}{(monitor.IsPrimary ? " (main)" : "")}  ·  {monitor.Bounds.Width} × {monitor.Bounds.Height}";

    private void UpdateScreenText()
    {
        var monitors = Monitors.All();
        var index = monitors.ToList().FindIndex(m => string.Equals(m.DeviceName, _settings.FullScreenMonitor, StringComparison.OrdinalIgnoreCase));
        ScreenText.Text = index < 0 ? "Full screen: this screen" : $"Full screen: screen {index + 1}";
    }

    private void OpenFullScreen()
    {
        if (Selected >= 0 && FileIcon.IsVideo(_files[Selected]))
        {
            PlayVideo(_files[Selected]);
            return;
        }
        if (Selected < 0 || _fullScreen is not null)
            return;

        _fullScreenShown = -1;
        _fullScreen = new FullScreenWindow(this, HandleKey, ShowInFullScreen, Monitors.Find(_settings.FullScreenMonitor),
            _settings.FullScreenTransition, transition =>
            {
                _settings.FullScreenTransition = transition;
                _settings.Save();
            }, paths => _ = ForgetMovedOutAsync(paths))
        {
            ProjectorSoundOn = _settings.ProjectorSound,
        };
        _fullScreen.Closed += (_, _) =>
        {
            _fullScreen = null;
            if (_map is not null)
                _map.Topmost = false;
            Activate();
            ThumbHost.Focus();
            RequestImages();
        };
        ShowInFullScreen();
        _fullScreen.Show();
    }

    private void ShowInFullScreen()
    {
        if (_fullScreen is not { } fullScreen || Selected < 0)
            return;

        var path = _files[Selected];
        var image = _loader.GetBest(path, fullScreen.DecodeSize, out var failed);
        var cloudOnly = CloudFile.IsCloudOnly(path) && FileKinds.IsImage(path);
        var date = Tile.FormatDate(_files.ModifiedOf(path));
        var caption = date.Length == 0 ? Path.GetFileName(path) : $"{Path.GetFileName(path)}  ·  {date}";
        // Back is from the left, on from the right; the same place again (after a delete) counts as on.
        var step = _fullScreenShown >= 0 && Selected < _fullScreenShown ? -1 : 1;
        _fullScreenShown = Selected;
        fullScreen.ShowImage(path, image, failed, $"{caption}  ·  {Selected + 1:N0} of {_files.Count:N0}", cloudOnly, step);
        RequestImages();

        // Looking at it full screen is asking for it, unlike paging past it in the grid.
        if (cloudOnly)
            _ = DownloadAsync(path);
    }

    private void SetStatus(string text) => StatusText.Text = text;

    // ---- Files in the cloud ----

    private void OnDownload(object sender, RoutedEventArgs e) => DownloadSelected();

    private void DownloadSelected()
    {
        if (_files.SelectedPath is not { } path)
            return;
        if (CloudFile.IsCloudOnly(path))
            _ = DownloadAsync(path);
        else
            SetStatus($"{Path.GetFileName(path)} is already on this PC");
    }

    /// <summary>
    /// Gets one file from iCloud, OneDrive or another cloud provider, then shows and checks it like
    /// any other. Only ever on request: nothing else reads a file that is still in the cloud.
    /// </summary>
    private async Task DownloadAsync(string path)
    {
        if (!_downloading.Add(path))
            return;
        var name = Path.GetFileName(path);
        var scan = _scan;
        SetStatus($"Downloading {name}...");
        try
        {
            var check = await Task.Run(() =>
            {
                CloudFile.Download(path);
                try
                {
                    return FileChecker.Check(path);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    return null;
                }
            });
            SetStatus($"Downloaded {name}");

            _loader.Forget(path);
            if (scan != _scan || !_files.Contains(path))
                return; // Another folder is open now, or the file has left the list.

            if (check is not null && _files.AddCheck(check) && _cloudOnly > 0)
                _cloudOnly--;
            UpdateCheckSummary();
            ShowPage();
            if (_files.SelectedPath == path)
            {
                _ = LoadExifAsync(Selected);
                ShowInFullScreen();
            }
        }
        catch (FileNotFoundException)
        {
            RemoveFromList([path]);
            SetStatus($"{name} is gone: something else moved or deleted it");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus($"Can't download {name}: {ex.Message}");
        }
        finally
        {
            _downloading.Remove(path);
        }
    }

    // ---- The favorite star ----

    private static readonly Brush FavoriteYellow = Frozen(new SolidColorBrush(Color.FromRgb(0xF5, 0xC5, 0x18)));

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    /// <summary>Outline star: the open folder can be added. Filled yellow star: it is a favorite.</summary>
    private void UpdateFavoriteStar()
    {
        var folder = _settings.SourceFolder;
        var isFavorite = Favorites.Contains(_settings.FavoriteFolders, folder);
        FavoriteStar.IsEnabled = !string.IsNullOrWhiteSpace(folder);
        FavoriteStar.Content = isFavorite ? "" : "";
        FavoriteStar.Foreground = isFavorite ? FavoriteYellow : (Brush)FindResource("TextSecondary");
        FavoriteStar.ToolTip = isFavorite
            ? "The open folder is a favorite. Click to remove it from your favorites."
            : "Add the open folder to your favorites";
    }

    private void OnToggleFavorite(object sender, RoutedEventArgs e)
    {
        if (_settings.SourceFolder is not { } folder)
            return;
        var added = Favorites.Toggle(_settings.FavoriteFolders, folder);
        _settings.Save();
        UpdateFavoriteStar();
        SetStatus(added ? $"Added {Favorites.Name(folder)} to your favorites" : $"Removed {Favorites.Name(folder)} from your favorites");
        ThumbHost.Focus();
    }
}
