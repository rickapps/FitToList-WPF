namespace FitToList.Core.Imaging;

/// <param name="SourcePath">Original photo; never modified.</param>
/// <param name="DestinationPath">Where to write the result; the format follows its extension.</param>
/// <param name="Operations">Edits to apply, in order, before resizing.</param>
/// <param name="MaxWidth">Fit within this size (orientation-agnostic); null to keep the size.</param>
/// <param name="MaxHeight">See <paramref name="MaxWidth"/>.</param>
/// <param name="Quality">JPEG quality, 1–100.</param>
public sealed record ProcessRequest(
    string SourcePath,
    string DestinationPath,
    IReadOnlyList<ImageOperation> Operations,
    int? MaxWidth,
    int? MaxHeight,
    int Quality = 85);

/// <param name="CopiedUnchanged">True when no edit or resize was needed and the original bytes were copied.</param>
public sealed record ProcessResult(int Width, int Height, bool CopiedUnchanged);

public interface IImageProcessor
{
    Task<ProcessResult> ProcessAsync(ProcessRequest request, CancellationToken cancellationToken = default);
}
