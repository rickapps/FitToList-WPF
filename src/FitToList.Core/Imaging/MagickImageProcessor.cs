using ImageMagick;

namespace FitToList.Core.Imaging;

/// <summary><see cref="IImageProcessor"/> backed by Magick.NET (replaces FreeImage).</summary>
public sealed class MagickImageProcessor : IImageProcessor
{
    public Task<ProcessResult> ProcessAsync(ProcessRequest request, CancellationToken cancellationToken = default) =>
        Task.Run(() => Process(request, cancellationToken), cancellationToken);

    private static ProcessResult Process(ProcessRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(request.DestinationPath))!);

        if (request.Operations.Count == 0 && TryCopyUnchanged(request) is { } copied)
        {
            return copied;
        }

        using var image = new MagickImage(request.SourcePath);

        // Phone cameras often store photos sideways plus an EXIF "rotate me" flag.
        // Apply it so the pixels match what the user saw in the preview.
        image.AutoOrient();

        foreach (var operation in request.Operations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Apply(image, operation);
        }

        if (request.MaxWidth is int maxWidth && request.MaxHeight is int maxHeight)
        {
            var (width, height) = ResizeCalculator.FitWithin(
                (int)image.Width, (int)image.Height, maxWidth, maxHeight);

            if (width != (int)image.Width || height != (int)image.Height)
            {
                image.Resize(new MagickGeometry((uint)width, (uint)height) { IgnoreAspectRatio = true });
            }
        }

        image.Quality = (uint)Math.Clamp(request.Quality, 1, 100);
        cancellationToken.ThrowIfCancellationRequested();
        image.Write(request.DestinationPath);

        return new ProcessResult((int)image.Width, (int)image.Height, CopiedUnchanged: false);
    }

    private static void Apply(MagickImage image, ImageOperation operation)
    {
        switch (operation)
        {
            case CropOperation crop:
                Crop(image, crop.Area);
                break;

            case RelativeCropOperation crop:
                Crop(image, crop.Area.ToPixels((int)image.Width, (int)image.Height));
                break;

            case RotateOperation rotate:
                // TODO: for fine rotation, offer to crop away the white corners afterwards.
                image.BackgroundColor = MagickColors.White;
                image.Rotate(rotate.Degrees);
                break;

            case FlipHorizontalOperation:
                image.Flop();
                break;

            case FlipVerticalOperation:
                image.Flip();
                break;

            default:
                throw new NotSupportedException($"Unknown image operation: {operation.GetType().Name}");
        }
    }

    private static void Crop(MagickImage image, PixelRect area)
    {
        // ImageMagick crops relative to the virtual canvas, which a rotation can offset;
        // drop it first so the area is relative to the visible picture.
        image.ResetPage();
        image.Crop(new MagickGeometry(area.X, area.Y, (uint)area.Width, (uint)area.Height));
        image.ResetPage();
    }

    /// <summary>
    /// If the photo is already small enough, copy the original bytes instead of re-encoding it,
    /// which would lose quality for no benefit. Only the header is read, so this is fast.
    /// </summary>
    private static ProcessResult? TryCopyUnchanged(ProcessRequest request)
    {
        // Only a same-format copy is "unchanged"; e.g. .heic → .jpg must be converted.
        if (!string.Equals(
                Path.GetExtension(request.SourcePath),
                Path.GetExtension(request.DestinationPath),
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var info = new MagickImageInfo(request.SourcePath);
        int width = (int)info.Width;
        int height = (int)info.Height;

        if (request.MaxWidth is int maxWidth && request.MaxHeight is int maxHeight)
        {
            // FitWithin ignores orientation, so the stored (pre-EXIF-rotation) size gives the same answer.
            var fitted = ResizeCalculator.FitWithin(width, height, maxWidth, maxHeight);
            if (fitted != (width, height))
            {
                return null;
            }
        }

        File.Copy(request.SourcePath, request.DestinationPath, overwrite: true);
        return new ProcessResult(width, height, CopiedUnchanged: true);
    }
}
