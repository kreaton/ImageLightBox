using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace ImageLightBox.Wpf;

/// <summary>
/// The thumbnail Windows itself shows in File Explorer. That covers every video format Windows
/// can play, and, from its thumbnail cache only, files that are still in the cloud.
/// </summary>
internal static class ShellThumbnail
{
    private const int ThumbnailOnly = 0x08; // SIIGBF_THUMBNAILONLY: never the file type's icon instead.
    private const int InCacheOnly = 0x10;   // SIIGBF_INCACHEONLY: never make one, which would read the file.

    /// <param name="cacheOnly">Only what Windows already has, so that a file in the cloud stays there.</param>
    /// <returns>Null when there is none.</returns>
    public static BitmapSource? Get(string path, int size, bool cacheOnly)
    {
        var iid = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var factory) < 0 || factory is null)
            return null;
        try
        {
            var flags = ThumbnailOnly | (cacheOnly ? InCacheOnly : 0);
            if (factory.GetImage(new NativeSize { Width = size, Height = size }, flags, out var bitmap) < 0 || bitmap == IntPtr.Zero)
                return null;
            try
            {
                var image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            finally
            {
                DeleteObject(bitmap);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize
    {
        public int Width;
        public int Height;
    }

    [ComImport]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(NativeSize size, int flags, out IntPtr bitmap);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(
        string path, IntPtr bindContext, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);
}
