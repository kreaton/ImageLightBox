namespace ImageLightBox.Core;

/// <summary>A row in the favorites card. <paramref name="IsAvailable"/> is false when the folder is gone or its drive is not connected.</summary>
public sealed record FavoriteFolder(string Path, string Name, bool IsAvailable);

/// <summary>Favorite source folders, stored as full paths without a trailing separator, in the order they were added.</summary>
public static class Favorites
{
    public static string Normalize(string path)
    {
        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim().Trim('"')));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return path;
        }
    }

    public static int IndexOf(IReadOnlyList<string> favorites, string path)
    {
        var folder = Normalize(path);
        for (var i = 0; i < favorites.Count; i++)
            if (string.Equals(Normalize(favorites[i]), folder, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    public static bool Contains(IReadOnlyList<string> favorites, string? path) =>
        !string.IsNullOrWhiteSpace(path) && IndexOf(favorites, path) >= 0;

    /// <summary>Adds the folder, or removes it if it already is a favorite. Returns whether it is one now.</summary>
    public static bool Toggle(List<string> favorites, string path)
    {
        if (Remove(favorites, path))
            return false;
        favorites.Add(Normalize(path));
        return true;
    }

    public static bool Remove(List<string> favorites, string path)
    {
        var index = IndexOf(favorites, path);
        if (index < 0)
            return false;
        favorites.RemoveAt(index);
        return true;
    }

    /// <summary>Sorted by name, each marked with whether it can be opened right now.</summary>
    public static IReadOnlyList<FavoriteFolder> List(IEnumerable<string> favorites, Func<string, bool> exists) =>
        favorites
            .Select(f => new FavoriteFolder(f, Name(f), exists(f)))
            .OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(f => f.Path, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public static string Name(string path)
    {
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        return string.IsNullOrEmpty(name) ? path : name; // A drive root such as D:\
    }
}
