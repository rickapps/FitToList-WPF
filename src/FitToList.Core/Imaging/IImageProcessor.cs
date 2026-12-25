namespace FitToList.Core.Imaging;

/// <param name="SourcePath">Original photo; never modified.</param>
/// <param name="DestinationPath">Where to write the result; the format follows its extension.</param>
/// <param name="Operations">Edits to apply, in order, before resizing.</param>
/// <param name="MaxWidth">Fit within this size (orientation-agnostic); null to keep the size.</param>
/// <param name="MaxHeight">See <paramref name="MaxWidth"/>.</param>
/// <param name="Quality">JPEG quality, 1–100.</param>
/// <param name="RecompressIfSmaller">
/// For a JPEG that needs no edits or resizing: re-save it at <paramref name="Quality"/> if that makes the
/// file noticeably smaller. Otherwise (or when false) the original bytes are copied.
/// </param>
public sealed record ProcessRequest(
    string SourcePath,
    string DestinationPath,
    IReadOnlyList<ImageOperation> Operations,
    int? MaxWidth,
    int? MaxHeight,
    int Quality = 85,
    bool RecompressIfSmaller = false);

/// <param name="CopiedUnchanged">True when no edit or resize was needed and the original bytes were copied.</param>
public sealed record ProcessResult(int Width, int Height, bool CopiedUnchanged);

/// <summary>What saving would produce.</summary>
/// <param name="Length">File size in bytes.</param>
/// <param name="LosesAnimation">The photo is an animation, and only its first frame would be saved.</param>
public sealed record CopyEstimate(int Width, int Height, long Length, bool CopiedUnchanged, bool LosesAnimation);

public interface IImageProcessor
{
    /// <summary>
    /// Works out what <see cref="ProcessAsync"/> would save, without writing anything. This does the same
    /// work as saving, so it takes about as long. Only the extension of the destination matters.
    /// </summary>
    Task<CopyEstimate> EstimateAsync(ProcessRequest request, CancellationToken cancellationToken = default);

    /// <summary>The size of a saved picture as shown. Only the start of the file is read.</summary>
    Task<(int Width, int Height)> ReadSizeAsync(string path);

    Task<ProcessResult> ProcessAsync(ProcessRequest request, CancellationToken cancellationToken = default);
}
