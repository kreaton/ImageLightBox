using System.Globalization;
using ImageLightBox.Core;

namespace ImageLightBox.Tests;

public sealed class GroupingTests
{
    private const string Root = @"C:\Photos";
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-GB");

    private static readonly Dictionary<string, DateTime> Dates = new()
    {
        [@"C:\Photos\a.jpg"] = new(2024, 3, 5),
        [@"C:\Photos\b.jpg"] = new(2024, 3, 20),
        [@"C:\Photos\2023\c.jpg"] = new(2023, 12, 1),
        [@"C:\Photos\2023\d.jpg"] = new(2024, 3, 1),
        [@"C:\Photos\2023\Summer\e.jpg"] = new(2023, 7, 4),
    };

    private static readonly string[] ScanOrder = [.. Dates.Keys];

    private static DateTime DateOf(string path) => Dates[path];

    private static List<string> Order(GroupBy by, SortOrder sort) => Grouping.Order(ScanOrder, by, sort, DateOf, DateOf);

    [Fact]
    public void None_keeps_the_order_and_has_no_headers()
    {
        var ordered = Order(GroupBy.None, SortOrder.Name);

        Assert.Equal(ScanOrder, ordered);
        Assert.Empty(Grouping.Groups(ordered, GroupBy.None, DateOf, Root));
        Assert.Equal([0, 1, 2, 3, 4], Grouping.Slots([], ordered.Count));
    }

    [Fact]
    public void None_by_date_sorts_the_whole_list()
    {
        Assert.Equal(
            [@"C:\Photos\2023\Summer\e.jpg", @"C:\Photos\2023\c.jpg", @"C:\Photos\2023\d.jpg", @"C:\Photos\a.jpg", @"C:\Photos\b.jpg"],
            Order(GroupBy.None, SortOrder.DateAscending));
        Assert.Equal(
            [@"C:\Photos\b.jpg", @"C:\Photos\a.jpg", @"C:\Photos\2023\d.jpg", @"C:\Photos\2023\c.jpg", @"C:\Photos\2023\Summer\e.jpg"],
            Order(GroupBy.None, SortOrder.DateDescending));
    }

    [Fact]
    public void Folder_by_date_sorts_within_each_folder_and_keeps_the_folders_in_order()
    {
        var ordered = Order(GroupBy.Folder, SortOrder.DateDescending);

        Assert.Equal(
            [@"C:\Photos\b.jpg", @"C:\Photos\a.jpg", @"C:\Photos\2023\d.jpg", @"C:\Photos\2023\c.jpg", @"C:\Photos\2023\Summer\e.jpg"],
            ordered);
        Assert.Equal(
            [new FileGroup("Photos", 0, 2), new FileGroup("2023", 2, 2), new FileGroup(@"2023\Summer", 4, 1)],
            Grouping.Groups(ordered, GroupBy.Folder, DateOf, Root));
    }

    [Fact]
    public void Month_oldest_first_puts_the_oldest_month_and_file_first()
    {
        var ordered = Order(GroupBy.Month, SortOrder.DateAscending);

        Assert.Equal(
            [@"C:\Photos\2023\Summer\e.jpg", @"C:\Photos\2023\c.jpg", @"C:\Photos\2023\d.jpg", @"C:\Photos\a.jpg", @"C:\Photos\b.jpg"],
            ordered);
        Assert.Equal(
            [new FileGroup("July 2023", 0, 1), new FileGroup("December 2023", 1, 1), new FileGroup("March 2024", 2, 3)],
            Grouping.Groups(ordered, GroupBy.Month, DateOf, Root, English));
    }

    [Fact]
    public void Month_by_name_keeps_the_scan_order_within_a_month()
    {
        Assert.Equal(
            [@"C:\Photos\a.jpg", @"C:\Photos\b.jpg", @"C:\Photos\2023\d.jpg", @"C:\Photos\2023\c.jpg", @"C:\Photos\2023\Summer\e.jpg"],
            Order(GroupBy.Month, SortOrder.Name));
    }

    [Fact]
    public void Files_with_the_same_date_keep_the_scan_order()
    {
        string[] files = [@"C:\x\1.jpg", @"C:\x\2.jpg", @"C:\x\3.jpg"];
        var same = new DateTime(2024, 1, 1);

        Assert.Equal(files, Grouping.Order(files, GroupBy.None, SortOrder.DateDescending, _ => same, _ => same));
    }

    [Fact]
    public void Folder_groups_runs_of_the_scan_order()
    {
        var ordered = Order(GroupBy.Folder, SortOrder.Name);
        var groups = Grouping.Groups(ordered, GroupBy.Folder, DateOf, Root);

        Assert.Equal(ScanOrder, ordered);
        Assert.Equal(
            [new FileGroup("Photos", 0, 2), new FileGroup("2023", 2, 2), new FileGroup(@"2023\Summer", 4, 1)],
            groups);
        Assert.Equal([~0, 0, 1, ~1, 2, 3, ~2, 4], Grouping.Slots(groups, ordered.Count));
    }

    [Fact]
    public void Month_puts_the_newest_first_and_groups_by_month()
    {
        var ordered = Order(GroupBy.Month, SortOrder.DateDescending);
        var groups = Grouping.Groups(ordered, GroupBy.Month, DateOf, Root, English);

        Assert.Equal(
            [@"C:\Photos\b.jpg", @"C:\Photos\a.jpg", @"C:\Photos\2023\d.jpg", @"C:\Photos\2023\c.jpg", @"C:\Photos\2023\Summer\e.jpg"],
            ordered);
        Assert.Equal(
            [new FileGroup("March 2024", 0, 3), new FileGroup("December 2023", 3, 1), new FileGroup("July 2023", 4, 1)],
            groups);
    }

    [Fact]
    public void Month_titles_follow_the_culture_with_a_capital()
    {
        Assert.Equal("Marts 2024", Grouping.MonthTitle(new DateTime(2024, 3, 1), CultureInfo.GetCultureInfo("da-DK")));
    }

    [Fact]
    public void Folder_title_of_a_drive_root_is_the_root()
    {
        Assert.Equal(@"D:\", Grouping.FolderTitle(@"D:\", @"D:\"));
        Assert.Equal("Trip", Grouping.FolderTitle(@"D:\Trip", @"D:\"));
    }

    [Fact]
    public void No_files_no_groups()
    {
        Assert.Empty(Grouping.Groups([], GroupBy.Month, DateOf, Root));
        Assert.Empty(Grouping.Slots([], 0));
    }
}
