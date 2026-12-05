using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FitToList.Desktop.Services;

/// <summary>
/// Loads a photo for on-screen preview without locking the file, and applies EXIF orientation
/// (WPF doesn't) so the preview matches what MagickImageProcessor will save.
/// </summary>
public static class PreviewLoader
{
    // TODO: fall back to Magick.NET for formats WIC can't decode (HEIC without the
    // Windows HEIF extension installed, some WebP/AVIF files).
    public static BitmapSource Load(string path)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad; // decode now, then release the file
        bitmap.UriSource = new Uri(path);
        bitmap.EndInit();
        bitmap.Freeze();

        var oriented = ApplyOrientation(bitmap, ReadOrientation(path));
        return At96Dpi(oriented);
    }

    /// <summary>
    /// Turns the stored pixels upright for an EXIF orientation tag, as Magick.NET's AutoOrient does:
    /// rotate clockwise by the angle, then mirror left-right if needed.
    /// </summary>
    private static BitmapSource ApplyOrientation(BitmapSource bitmap, ushort orientation)
    {
        (int angle, bool mirror) = orientation switch
        {
            2 => (0, true),
            3 => (180, false),
            4 => (180, true),  // upside-down mirror image = rotate 180 + mirror
            5 => (90, true),   // transpose
            6 => (90, false),
            7 => (270, true),  // transverse
            8 => (270, false),
            _ => (0, false),
        };

        if (angle == 0 && !mirror)
        {
            return bitmap;
        }

        var transform = new TransformGroup();
        transform.Children.Add(new RotateTransform(angle));
        if (mirror)
        {
            transform.Children.Add(new ScaleTransform(-1, 1));
        }

        var oriented = new TransformedBitmap(bitmap, transform);
        oriented.Freeze();
        return oriented;
    }

    /// <summary>
    /// WPF sizes an image by its DPI tag, so a 400 dpi scan would be drawn at a quarter of its pixel
    /// size. Re-tag it as 96 dpi so the preview is sized by pixels like any other photo.
    /// </summary>
    private static BitmapSource At96Dpi(BitmapSource source)
    {
        if (Math.Abs(source.DpiX - 96) < 0.5 && Math.Abs(source.DpiY - 96) < 0.5)
        {
            return source;
        }

        int stride = (source.PixelWidth * source.Format.BitsPerPixel + 7) / 8;
        var pixels = new byte[stride * source.PixelHeight];
        source.CopyPixels(pixels, stride, 0);

        var result = BitmapSource.Create(
            source.PixelWidth, source.PixelHeight, 96, 96, source.Format, source.Palette, pixels, stride);
        result.Freeze();
        return result;
    }

    private static ushort ReadOrientation(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var frame = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            return frame.Metadata is BitmapMetadata metadata
                   && metadata.GetQuery("System.Photo.Orientation") is ushort orientation
                ? orientation
                : (ushort)1;
        }
        catch (Exception)
        {
            return 1; // no or unreadable metadata: treat as upright
        }
    }
}
