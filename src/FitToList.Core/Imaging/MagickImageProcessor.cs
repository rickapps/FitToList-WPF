using ImageMagick;

namespace FitToList.Core.Imaging;

/// <summary><see cref="IImageProcessor"/> backed by Magick.NET (replaces FreeImage).</summary>
public sealed class MagickImageProcessor : IImageProcessor
{
    public Task<ProcessResult> ProcessAsync(ProcessRequest request, CancellationToken cancellationToken = default) =>
        Task.Run(() => Process(request, cancellationToken), cancellationToken);

    public Task<CopyEstimate> EstimateAsync(ProcessRequest request, CancellationToken cancellationToken = default) =>
        Task.Run(() => Estimate(request, cancellationToken), cancellationToken);

    public Task<(int Width, int Height)> ReadSizeAsync(string path) =>
        Task.Run(() => SizeAsShown(new MagickImageInfo(path)));

    private static CopyEstimate Estimate(ProcessRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var copy = Render(request, cancellationToken);
        return new CopyEstimate(
            copy.Width,
            copy.Height,
            copy.Bytes?.Length ?? new FileInfo(request.SourcePath).Length,
            CopiedUnchanged: copy.Bytes is null,
            LosesAnimation: copy.Bytes is not null && IsAnimation(request.SourcePath));
    }

    private static bool IsAnimation(string path) =>
        FormatOf(path) is ".gif" or ".webp" && MagickImageInfo.ReadCollection(path).Skip(1).Any();

    private static ProcessResult Process(ProcessRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The last line of defence for "originals are never modified"; callers choose another name first.
        if (string.Equals(
                Path.GetFullPath(request.SourcePath),
                Path.GetFullPath(request.DestinationPath),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException("The copy can't have the same name and folder as the original photo.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(request.DestinationPath))!);

        var copy = Render(request, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        WriteSafely(request.DestinationPath, path =>
        {
            if (copy.Bytes is not null)
            {
                File.WriteAllBytes(path, copy.Bytes);
                return;
            }

            File.Copy(request.SourcePath, path);
            File.SetAttributes(path, FileAttributes.Normal); // originals from a CD are read-only
        });

        return new ProcessResult(copy.Width, copy.Height, CopiedUnchanged: copy.Bytes is null);
    }

    /// <param name="Bytes">The new file, or null if the original should be copied as it is.</param>
    private readonly record struct RenderedCopy(int Width, int Height, byte[]? Bytes);

    /// <summary>Makes the copy in memory. Shared by saving and estimating, so that they always agree.</summary>
    private static RenderedCopy Render(ProcessRequest request, CancellationToken cancellationToken)
    {
        if (request.Operations.Count == 0 && TryKeepSize(request) is { } kept)
        {
            return kept;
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
        var format = MagickFormatInfo.Create(request.DestinationPath)?.Format
            ?? throw new NotSupportedException($"Can't save as {Path.GetExtension(request.DestinationPath)}");
        return new RenderedCopy((int)image.Width, (int)image.Height, image.ToByteArray(format));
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
    private static RenderedCopy? TryKeepSize(ProcessRequest request)
    {
        // Only a same-format copy is "unchanged"; e.g. .heic → .jpg must be converted.
        var format = FormatOf(request.SourcePath);
        if (format != FormatOf(request.DestinationPath))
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

        (width, height) = SizeAsShown(info);
        return new RenderedCopy(
            width, height, request.RecompressIfSmaller && format == ".jpg" ? TryRecompress(request) : null);
    }

    /// <summary>Photos tagged as turned a quarter are stored with the sides swapped.</summary>
    private static (int Width, int Height) SizeAsShown(MagickImageInfo info) =>
        info.Orientation is Orientation.LeftTop or Orientation.RightTop
            or Orientation.RightBottom or Orientation.LeftBottom
                ? ((int)info.Height, (int)info.Width)
                : ((int)info.Width, (int)info.Height);

    /// <summary>Re-saving a JPEG always loses a little detail, so it must save at least this much of the file size.</summary>
    private const double WorthwhileSaving = 0.10;

    /// <returns>The smaller file, or null if it isn't worth it.</returns>
    private static byte[]? TryRecompress(ProcessRequest request)
    {
        using var image = new MagickImage(request.SourcePath);
        image.AutoOrient();
        image.Quality = (uint)Math.Clamp(request.Quality, 1, 100);
        var bytes = image.ToByteArray(MagickFormat.Jpeg);

        return bytes.Length > new FileInfo(request.SourcePath).Length * (1 - WorthwhileSaving) ? null : bytes;
    }

    /// <summary>
    /// Writes to a temporary name first, so a save that fails partway (e.g. the disk is full) leaves
    /// neither half a picture nor a damaged copy of the one it was replacing.
    /// </summary>
    private static void WriteSafely(string destination, Action<string> write)
    {
        var temporary = Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(destination))!, $".fittolist-{Guid.NewGuid():N}.tmp");
        try
        {
            write(temporary);
            File.Move(temporary, destination, overwrite: true);
        }
        catch
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The original error is the one worth reporting.
            }

            throw;
        }
    }

    /// <summary>The extension in lower case, with the two spellings of JPEG and TIFF treated alike.</summary>
    private static string FormatOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpeg" => ".jpg",
        ".tiff" => ".tif",
        var extension => extension,
    };
}
