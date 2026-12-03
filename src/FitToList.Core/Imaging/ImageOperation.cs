namespace FitToList.Core.Imaging;

/// <summary>A rectangle in image pixels (after EXIF auto-orientation).</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height);

/// <summary>One edit step. Steps are applied in list order.</summary>
public abstract record ImageOperation;

public sealed record CropOperation(PixelRect Area) : ImageOperation;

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
