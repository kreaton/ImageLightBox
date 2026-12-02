using System.IO;
using System.Windows.Media.Imaging;
using Windows.Media.Editing;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace ImageLightBox.Wpf;

/// <summary>
/// A frame from a video, decoded by Windows itself, for when the shell has no thumbnail: iCloud
/// for one refuses thumbnails of the videos in its folder, also once they're on this PC. Works
/// for every format Windows can play, HEVC included when its extension is installed.
/// </summary>
internal static class VideoFrame
{
    /// <returns>Null when Windows can't decode the video.</returns>
    public static BitmapSource? Get(string path, int maxSide)
    {
        try
        {
            return GetAsync(path, maxSide).GetAwaiter().GetResult();
        }
        catch (Exception)
        {
            return null; // Any codec or format error means no picture.
        }
    }

    private static async Task<BitmapSource?> GetAsync(string path, int maxSide)
    {
        var file = await StorageFile.GetFileFromPathAsync(path);
        var clip = await MediaClip.CreateFromFileAsync(file);
        var video = clip.GetVideoEncodingProperties();
        if (video.Width == 0 || video.Height == 0)
            return null;

        var scale = Math.Min(1.0, (double)maxSide / Math.Max(video.Width, video.Height));
        var composition = new MediaComposition();
        composition.Clips.Add(clip);

        // A second in, past the black first frame many videos start with.
        var at = TimeSpan.FromTicks(Math.Min(TimeSpan.FromSeconds(1).Ticks, clip.OriginalDuration.Ticks / 2));
        using var frame = await composition.GetThumbnailAsync(at,
            (int)Math.Max(1, video.Width * scale), (int)Math.Max(1, video.Height * scale), VideoFramePrecision.NearestKeyFrame);
        using var stream = frame.AsStream();

        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
