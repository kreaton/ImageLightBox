using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ImageLightBox.Wpf;

/// <summary>
/// An image as the clipboard wants it, so that it pastes into Paint, Photoshop, Office and the like,
/// and as the file into File Explorer.
/// </summary>
internal sealed class ImageClipboard
{
    private readonly string _path;
    private readonly BitmapSource _bitmap;
    private readonly MemoryStream _png;

    private ImageClipboard(string path, BitmapSource bitmap, MemoryStream png)
    {
        _path = path;
        _bitmap = bitmap;
        _png = png;
    }

    /// <summary>
    /// Decodes the file at full size, the right way up, and encodes it. Slow for a big photo, so
    /// off the UI thread. Throws when the file can't be read or decoded.
    /// </summary>
    public static ImageClipboard Read(string path)
    {
        var image = ImageDecoder.Decode(path, int.MaxValue);

        // PNG keeps transparency, for the programs that read it from the clipboard.
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        var png = new MemoryStream();
        encoder.Save(png);
        png.Position = 0;

        return new ImageClipboard(path, Opaque(image), png);
    }

    /// <summary>On the UI thread, as the clipboard must be.</summary>
    public DataObject ToDataObject()
    {
        var data = new DataObject();
        data.SetImage(_bitmap);
        data.SetData("PNG", _png);
        data.SetFileDropList([_path]);
        // Pasting in File Explorer copies the file rather than moving it.
        data.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes((int)DragDropEffects.Copy)));
        return data;
    }

    /// <summary>
    /// The plain clipboard bitmap has no transparency, and see-through parts turn black in most
    /// programs. On white they look as they do in a viewer.
    /// </summary>
    private static BitmapSource Opaque(BitmapSource image)
    {
        if (!HasAlpha(image))
            return image;

        var bgra = image.Format == PixelFormats.Bgra32 ? image : new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        var (width, height) = (bgra.PixelWidth, bgra.PixelHeight);
        var stride = width * 4;
        var pixels = new byte[stride * height];
        bgra.CopyPixels(pixels, stride, 0);

        for (var i = 0; i < pixels.Length; i += 4)
        {
            int alpha = pixels[i + 3];
            if (alpha == 255)
                continue;
            for (var c = 0; c < 3; c++)
                pixels[i + c] = (byte)((pixels[i + c] * alpha + 255 * (255 - alpha) + 127) / 255);
            pixels[i + 3] = 255;
        }

        var result = BitmapSource.Create(width, height, image.DpiX, image.DpiY, PixelFormats.Bgr32, null, pixels, stride);
        result.Freeze();
        return result;
    }

    private static bool HasAlpha(BitmapSource image)
    {
        var format = image.Format;
        if (format == PixelFormats.Bgra32 || format == PixelFormats.Pbgra32
            || format == PixelFormats.Rgba64 || format == PixelFormats.Prgba64
            || format == PixelFormats.Rgba128Float || format == PixelFormats.Prgba128Float)
            return true;
        // A GIF or 8-bit PNG keeps its transparency in the palette.
        return image.Palette?.Colors.Any(c => c.A < 255) == true;
    }
}
