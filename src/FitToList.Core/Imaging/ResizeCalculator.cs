namespace FitToList.Core.Imaging;

/// <summary>
/// The "no more squashed images" rule: fit a photo inside a maximum size without distorting it,
/// whichever way the photo is oriented. A limit of 800 × 600 lets a portrait photo be 600 × 800.
/// </summary>
public static class ResizeCalculator
{
    public static (int Width, int Height) FitWithin(
        int width, int height, int maxWidth, int maxHeight, bool allowEnlarge = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxHeight);

        int boxLong = Math.Max(maxWidth, maxHeight);
        int boxShort = Math.Min(maxWidth, maxHeight);
        bool landscape = width >= height;
        int limitWidth = landscape ? boxLong : boxShort;
        int limitHeight = landscape ? boxShort : boxLong;

        double scale = Math.Min((double)limitWidth / width, (double)limitHeight / height);
        if (scale >= 1 && !allowEnlarge)
        {
            return (width, height);
        }

        return (
            Math.Max(1, (int)Math.Round(width * scale)),
            Math.Max(1, (int)Math.Round(height * scale)));
    }
}
