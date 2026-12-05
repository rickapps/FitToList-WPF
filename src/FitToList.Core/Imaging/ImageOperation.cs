namespace FitToList.Core.Imaging;

/// <summary>A rectangle in image pixels (after EXIF auto-orientation).</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height);

/// <summary>
/// A rectangle as fractions (0–1) of a picture's width and height, so it can be drawn on a scaled
/// preview and still mean the same area of the full-size photo.
/// </summary>
public readonly record struct RelativeRect(double X, double Y, double Width, double Height)
{
    /// <summary>The same area in pixels of a <paramref name="width"/> × <paramref name="height"/> picture,
    /// rounded to whole pixels, kept inside the picture and at least 1 × 1.</summary>
    public PixelRect ToPixels(int width, int height)
    {
        int left = Scale(X, width);
        int top = Scale(Y, height);
        int right = Math.Max(Scale(X + Width, width), left + 1);
        int bottom = Math.Max(Scale(Y + Height, height), top + 1);

        left = Math.Min(left, width - 1);
        top = Math.Min(top, height - 1);
        right = Math.Min(right, width);
        bottom = Math.Min(bottom, height);
        return new PixelRect(left, top, right - left, bottom - top);
    }

    private static int Scale(double fraction, int size) =>
        (int)Math.Round(Math.Clamp(fraction, 0, 1) * size, MidpointRounding.AwayFromZero);
}

/// <summary>One edit step. Steps are applied in list order.</summary>
public abstract record ImageOperation;

/// <summary>Crop to an area in pixels of the picture as it is at this step.</summary>
public sealed record CropOperation(PixelRect Area) : ImageOperation;

/// <summary>
/// Crop to an area given as fractions of the picture as it is at this step (e.g. after rotation),
/// which is how the crop rectangle drawn on the preview is stored.
/// </summary>
public sealed record RelativeCropOperation(RelativeRect Area) : ImageOperation;

/// <summary>Clockwise rotation in degrees; any angle (fine-rotate) is allowed.</summary>
public sealed record RotateOperation(double Degrees) : ImageOperation;

/// <summary>Mirror image (left ↔ right).</summary>
public sealed record FlipHorizontalOperation : ImageOperation
{
}

/// <summary>Upside down (top ↔ bottom).</summary>
public sealed record FlipVerticalOperation : ImageOperation
{
}
