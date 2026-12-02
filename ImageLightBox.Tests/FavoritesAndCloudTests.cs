using ImageLightBox.Core;

namespace ImageLightBox.Tests;

public sealed class FavoritesTests
{
    [Fact]
    public void Toggle_adds_then_removes_ignoring_case_and_trailing_separator()
    {
        var favorites = new List<string>();

        Assert.True(Favorites.Toggle(favorites, @"C:\Photos\2024\"));
        Assert.Equal([@"C:\Photos\2024"], favorites);
        Assert.True(Favorites.Contains(favorites, @"c:\photos\2024"));

        Assert.False(Favorites.Toggle(favorites, @"c:\PHOTOS\2024"));
        Assert.Empty(favorites);
    }

    [Fact]
    public void Contains_is_false_for_no_folder()
    {
        Assert.False(Favorites.Contains([@"C:\Photos"], null));
        Assert.False(Favorites.Contains([@"C:\Photos"], " "));
    }

    [Fact]
    public void Remove_reports_whether_it_was_there()
    {
        var favorites = new List<string> { @"C:\A", @"C:\B" };

        Assert.True(Favorites.Remove(favorites, @"C:\b\"));
        Assert.False(Favorites.Remove(favorites, @"C:\B"));
        Assert.Equal([@"C:\A"], favorites);
    }

    [Fact]
    public void List_sorts_by_name_and_marks_what_is_missing()
    {
        var list = Favorites.List([@"D:\Zebra", @"C:\x\apple", @"E:\"], path => !path.StartsWith(@"D:"));

        Assert.Equal(["apple", @"E:\", "Zebra"], list.Select(f => f.Name));
        Assert.False(list.Single(f => f.Name == "Zebra").IsAvailable);
        Assert.True(list.Single(f => f.Name == "apple").IsAvailable);
    }
}

public sealed class CloudFileTests
{
    [Theory]
    [InlineData(FileAttributes.Normal, false)]
    [InlineData(FileAttributes.Archive | FileAttributes.ReadOnly, false)]
    [InlineData(FileAttributes.Offline, true)]
    [InlineData((FileAttributes)0x0040_0000 | FileAttributes.Archive, true)] // Recall on data access: OneDrive, iCloud
    [InlineData((FileAttributes)0x0004_0000, true)]                           // Recall on open
    [InlineData(FileAttributes.ReparsePoint | FileAttributes.Archive, false)] // A cloud file that is on this PC
    public void Is_cloud_only_by_attributes(FileAttributes attributes, bool expected) =>
        Assert.Equal(expected, CloudFile.IsCloudOnly(attributes));

    [Fact]
    public void A_local_or_missing_file_is_not_in_the_cloud()
    {
        using var folder = new TempFolder();
        var path = folder.Add("a.jpg");

        Assert.False(CloudFile.IsCloudOnly(path));
        Assert.False(CloudFile.IsCloudOnly(Path.Combine(folder.Root, "gone.jpg")));
    }

    [Fact]
    public void Download_reads_a_local_file_without_harm()
    {
        using var folder = new TempFolder();
        var path = folder.Add("a.jpg", new byte[3_000_000]);

        CloudFile.Download(path);

        Assert.Equal(3_000_000, new FileInfo(path).Length);
    }

    [Theory]
    [InlineData("a.jpg", true)]
    [InlineData("a.MP4", true)]
    [InlineData("a.mov", true)]
    [InlineData("a.mp3", false)]
    [InlineData("a.txt", false)]
    public void Has_picture(string path, bool expected) => Assert.Equal(expected, FileKinds.HasPicture(path));
}
