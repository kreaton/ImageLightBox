namespace ImageLightBox.Core;

/// <summary>Reads files without getting in the way: other programs, and this one, can still rename or delete a file that is open.</summary>
public static class SharedFile
{
    public static FileStream OpenRead(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
}
