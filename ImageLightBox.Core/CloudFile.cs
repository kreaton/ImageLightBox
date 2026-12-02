namespace ImageLightBox.Core;

/// <summary>
/// Files kept by iCloud, OneDrive, Dropbox, Google Drive and other cloud providers can be
/// placeholders: listed here, but with their content still in the cloud. Opening one downloads
/// it, so nothing reads such a file until the user asks for it.
/// </summary>
public static class CloudFile
{
    // FILE_ATTRIBUTE_RECALL_ON_OPEN and FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS, which .NET has no names for.
    private const FileAttributes RecallOnOpen = (FileAttributes)0x0004_0000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x0040_0000;

    private const FileAttributes NotHere = RecallOnOpen | RecallOnDataAccess | FileAttributes.Offline;

    public static bool IsCloudOnly(FileAttributes attributes) => (attributes & NotHere) != 0;

    /// <summary>Reads only the attributes, which never downloads anything. A file that is gone isn't in the cloud either.</summary>
    public static bool IsCloudOnly(string path)
    {
        try
        {
            return IsCloudOnly(File.GetAttributes(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Gets the content onto this PC, by reading it through once as any program would.</summary>
    public static void Download(string path, CancellationToken cancellation = default)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 1, FileOptions.SequentialScan);
        var buffer = new byte[1024 * 1024];
        while (stream.Read(buffer, 0, buffer.Length) > 0)
            cancellation.ThrowIfCancellationRequested();
    }
}
