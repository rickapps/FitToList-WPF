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

        int angle = ReadOrientation(path) switch
        {
            3 => 180,
            6 => 90,
            8 => 270,
            _ => 0, // TODO: mirrored orientations 2, 4, 5, 7 (rare)
        };

        if (angle == 0)
        {
            return bitmap;
        }

        var rotated = new TransformedBitmap(bitmap, new RotateTransform(angle));
        rotated.Freeze();
        return rotated;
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
