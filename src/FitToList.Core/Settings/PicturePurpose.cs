namespace FitToList.Core.Settings;

/// <summary>
/// What a saved picture is for. Users choose this instead of a quality number; it decides both the
/// JPEG quality and whether the picture is reduced to the maximum size.
/// </summary>
public enum PicturePurpose
{
    /// <summary>Emails and text messages: reduced, smaller files.</summary>
    Email,

    /// <summary>Listing sites and other web pages: reduced. The default.</summary>
    Web,

    /// <summary>Best quality, to show fine detail: kept at full size.</summary>
    Best,
}

public static class PicturePurposeExtensions
{
    public static int JpegQuality(this PicturePurpose purpose) => purpose switch
    {
        PicturePurpose.Email => 75,
        PicturePurpose.Best => 95,
        _ => 85,
    };

    public static bool KeepsFullSize(this PicturePurpose purpose) => purpose == PicturePurpose.Best;

    /// <summary>
    /// Whether a JPEG that needs no edits or resizing may be re-saved to make the file smaller.
    /// Never for <see cref="PicturePurpose.Best"/>, where an exact copy is always better.
    /// </summary>
    public static bool AllowsRecompression(this PicturePurpose purpose) => purpose != PicturePurpose.Best;
}
