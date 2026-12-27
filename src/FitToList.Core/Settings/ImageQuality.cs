namespace FitToList.Core.Settings;

/// <summary>
/// What copies are optimized for. Users choose this instead of a quality number; it decides both the
/// JPEG quality and whether the picture is reduced to the maximum size.
/// </summary>
public enum ImageQuality
{
    /// <summary>Websites and email: reduced, smaller files. The default, and always used by a batch.</summary>
    Websites,

    /// <summary>To show fine details: kept at full size.</summary>
    FineDetails,
}

public static class ImageQualityExtensions
{
    public static int JpegQuality(this ImageQuality quality) => quality == ImageQuality.FineDetails ? 95 : 85;

    public static bool KeepsFullSize(this ImageQuality quality) => quality == ImageQuality.FineDetails;

    /// <summary>
    /// Whether a JPEG that needs no edits or resizing may be re-saved to make the file smaller.
    /// Never for <see cref="ImageQuality.FineDetails"/>, where an exact copy is always better.
    /// </summary>
    public static bool AllowsRecompression(this ImageQuality quality) => quality != ImageQuality.FineDetails;
}
