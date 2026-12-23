using ImageLightBox.Core;

namespace ImageLightBox.Tests;

public sealed class FileListTests
{
    private static readonly DateTime Day = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Local);

    private static string P(string name) => @"C:\Photos\" + name;

    /// <summary>Files dated one day apart, in the order given.</summary>
    private static FileList ListOf(params string[] names)
    {
        var list = new FileList();
        list.Clear(@"C:\Photos");
        list.Add(names.Select((n, i) => (P(n), Day.AddDays(i))));
        return list;
    }

    private static string Names(IEnumerable<string> paths) => string.Join(" ", paths.Select(p => Path.GetFileName(p)));

    private static FileCheck Check(string name, DateTime? modified = null, DateTimeOffset? taken = null) =>
        new(P(name), 100, (modified ?? Day).ToUniversalTime(), ContentType.Jpeg, taken);

    // ---- Order ----

    [Fact]
    public void Selection_and_range_start_follow_their_files_when_sorted()
    {
        var list = ListOf("a", "b", "c", "d", "e");
        list.Selected = 1;
        list.SetAnchor(1);

        list.SetOrder(GroupBy.None, SortOrder.DateDescending);

        Assert.Equal("e d c b a", Names(list));
        Assert.Equal(P("b"), list.SelectedPath);
        list.MarkRangeTo(4, add: false);
        Assert.Equal("b a", Names(list.MarkedPaths()));
    }

    [Fact]
    public void Files_the_scan_adds_later_go_in_their_place()
    {
        var list = ListOf("b", "c");
        list.SetOrder(GroupBy.None, SortOrder.DateAscending);
        list.Selected = 0;

        list.Add([(P("a"), Day.AddDays(-1))]);

        Assert.Equal("a b c", Names(list));
        Assert.Equal(1, list.Selected);
    }

    [Fact]
    public void Sorting_by_name_again_gives_the_scan_order_back()
    {
        var list = ListOf("a", "b", "c", "d");
        list.SetOrder(GroupBy.None, SortOrder.DateDescending);
        list.Remove([P("b")]);
        list.Add([(P("e"), Day)]);

        list.SetOrder(GroupBy.None, SortOrder.Name);

        Assert.Equal("a c d e", Names(list));
    }

    [Fact]
    public void A_date_taken_moves_a_file_to_its_month_only_when_reordered()
    {
        var list = ListOf("a", "b");
        list.SetOrder(GroupBy.Month, SortOrder.Name);
        list.AddCheck(Check("a", taken: new DateTimeOffset(new DateTime(2020, 1, 15))));
        Assert.Single(list.Groups);

        list.Reorder();

        Assert.Equal("b a", Names(list));
        Assert.Equal(2, list.Groups.Count);
    }

    [Fact]
    public void Slots_put_a_header_before_each_group_and_follow_a_removal()
    {
        var list = ListOf(@"x\a", @"x\b", @"y\c");
        list.SetOrder(GroupBy.Folder, SortOrder.Name);
        Assert.Equal([~0, 0, 1, ~1, 2], list.Slots);
        Assert.Equal(4, list.SlotOf(2));

        list.Remove([P(@"x\a"), P(@"x\b")]);

        Assert.Equal([~0, 0], list.Slots);
        Assert.Equal("y", Assert.Single(list.Groups).Title);
    }

    // ---- Removing ----

    [Theory]
    [InlineData("c", "a", "c", 0)]     // One before it goes: it stays selected.
    [InlineData("c", "e", "c", 4)]     // One after it.
    [InlineData("c", "c", "d", 2)]     // Itself: the next one takes its place.
    [InlineData("c", "a c d", "e", 0)] // With files around it.
    [InlineData("e", "e", "d", 4)]     // At the end: the last one left.
    [InlineData("c", "a b c d e", null, 0)]
    public void Selection_after_removing(string selected, string removed, string? expected, int first)
    {
        var list = ListOf("a", "b", "c", "d", "e");
        list.Selected = list.IndexOf(P(selected));

        Assert.Equal(first, list.Remove(removed.Split(' ').Select(P)));

        Assert.Equal(expected is null ? null : P(expected), list.SelectedPath);
    }

    [Fact]
    public void Removing_what_is_not_there_changes_nothing()
    {
        var list = ListOf("a", "b");
        list.Selected = 1;

        Assert.Equal(-1, list.Remove([P("x")]));

        Assert.Equal("a b", Names(list));
        Assert.Equal(1, list.Selected);
    }

    [Fact]
    public void Nothing_selected_stays_so_after_removing()
    {
        var list = ListOf("a", "b");
        list.Remove([P("a")]);
        Assert.Equal(-1, list.Selected);
    }

    [Fact]
    public void Removing_forgets_marks_checks_and_twins()
    {
        var list = ListOf("a", "b", "c");
        list.MarkAll();
        list.AddCheck(Check("a"));
        list.AddDuplicates([P("a"), P("b")]);

        list.Remove([P("a")]);

        Assert.Equal("b c", Names(list.MarkedPaths()));
        Assert.Empty(list.Checks);
        Assert.False(list.IsDuplicate(P("b")));
    }

    [Fact]
    public void A_range_starts_from_the_selected_file_when_its_start_is_gone()
    {
        var list = ListOf("a", "b", "c", "d");
        list.SetAnchor(0);
        list.Selected = 2;
        list.Remove([P("a")]);

        list.MarkRangeTo(2, add: false);

        Assert.Equal("c d", Names(list.MarkedPaths()));
    }

    // ---- Renaming ----

    [Fact]
    public void A_renamed_file_keeps_its_place_and_all_that_is_known_about_it()
    {
        var list = ListOf("a", "b", "c");
        list.SetOrder(GroupBy.None, SortOrder.DateAscending);
        list.Selected = 1;
        list.Mark(1);
        list.SetAnchor(1);
        list.AddCheck(Check("b"));
        list.AddDuplicates([P("b"), P("c")]);

        Assert.True(list.Rename(P("b"), P("z")));
        list.Reorder();

        Assert.Equal("a z c", Names(list));
        Assert.Equal(P("z"), list.SelectedPath);
        Assert.Equal(P("z"), list.CheckOf(P("z"))?.Path);
        Assert.Null(list.CheckOf(P("b")));
        Assert.Equal([P("z")], list.DuplicatesOf(P("c")));
        Assert.Equal("z", Names(list.MarkedPaths()));
        list.MarkRangeTo(2, add: false);
        Assert.Equal("z c", Names(list.MarkedPaths()));
    }

    [Fact]
    public void After_a_change_of_case_alone_checks_still_count()
    {
        var list = ListOf("a.jpg", "b.jpg");
        list.Rename(P("a.jpg"), P("A.JPG"));

        // From a check that began under the old name.
        Assert.True(list.AddCheck(Check("a.jpg")));

        Assert.Equal("A.JPG b.jpg", Names(list));
        Assert.Equal(P("A.JPG"), Assert.Single(list.Checks).Path);
    }

    [Fact]
    public void After_renaming_there_and_back_checks_still_count()
    {
        var list = ListOf("a", "b");
        list.Rename(P("a"), P("z"));
        Assert.False(list.AddCheck(Check("a")));
        list.Rename(P("z"), P("a"));
        Assert.True(list.AddCheck(Check("a")));
    }

    [Fact]
    public void A_new_name_replaces_a_listed_file_that_is_gone_from_disk()
    {
        var list = ListOf("a", "b", "c");
        list.Selected = 2;

        list.Rename(P("c"), P("a"));

        Assert.Equal("b a", Names(list));
        Assert.Equal(P("a"), list.SelectedPath);
    }

    [Fact]
    public void Renaming_a_file_that_left_the_list_does_nothing()
    {
        var list = ListOf("a");
        Assert.False(list.Rename(P("x"), P("y")));
        Assert.Equal("a", Names(list));
    }

    // ---- Checks ----

    [Fact]
    public void A_check_on_a_file_that_left_is_dropped()
    {
        var list = ListOf("a", "b");
        list.Remove([P("a")]);

        Assert.False(list.AddCheck(Check("a")));
        list.AddDuplicates([P("a"), P("b")]);

        Assert.Empty(list.Checks);
        Assert.Equal(0, list.DuplicateCount);
    }

    [Fact]
    public void A_date_a_check_read_counts_in_the_next_sort()
    {
        var list = ListOf("a", "b");
        list.AddCheck(Check("a", modified: Day.AddDays(9)));
        list.SetOrder(GroupBy.None, SortOrder.DateAscending);
        Assert.Equal("b a", Names(list));
    }

    // ---- Selecting ----

    [Fact]
    public void A_range_replaces_the_marks_or_adds_to_them()
    {
        var list = ListOf("a", "b", "c", "d");
        list.Mark(0);
        list.SetAnchor(3);

        list.MarkRangeTo(2, add: true);
        Assert.Equal("a c d", Names(list.MarkedPaths()));

        list.MarkRangeTo(2, add: false);
        Assert.Equal("c d", Names(list.MarkedPaths()));
    }

    [Fact]
    public void A_new_scan_starts_empty_but_keeps_the_order()
    {
        var list = ListOf("a", "b");
        list.SetOrder(GroupBy.None, SortOrder.DateDescending);
        list.Selected = 1;
        list.MarkAll();

        list.Clear(@"C:\Other");
        list.Add([(P("c"), Day), (P("d"), Day.AddDays(1))]);

        Assert.Equal("d c", Names(list));
        Assert.Equal(-1, list.Selected);
        Assert.Equal(0, list.MarkedCount);
    }

    [Fact]
    public void Selecting_outside_the_list_is_refused()
    {
        var list = ListOf("a");
        Assert.Throws<ArgumentOutOfRangeException>(() => list.Selected = 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => list.Selected = -2);
    }
}
