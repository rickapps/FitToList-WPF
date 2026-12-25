using System.Globalization;
using FitToList.Core.Files;
using FitToList.Core.Settings;

namespace FitToList.Core.Imaging;

public enum UploadSpeed
{
    /// <summary>Not known yet, or nothing worth saying.</summary>
    Unknown,
    Quick,
    Slow,
}

/// <summary>What the line above the photo says about the copy that would be saved.</summary>
/// <param name="Size">E.g. "Your copy: 800 × 600 · about 110 KB".</param>
/// <param name="Reason">Why it is that size.</param>
/// <param name="Warning">Something the user may not expect, or null.</param>
public sealed record CopyDescription(string Size, string Reason, string? Warning, UploadSpeed Upload)
{
    /// <summary>eBay, for one, asks for at least this many pixels on the longest side.</summary>
    public const int SmallestForListing = 500;

    private const long QuickUpTo = 1024 * 1024;
    private const long SlowFrom = 3 * 1024 * 1024;

    /// <param name="width">Width of the picture after turning and cropping, before it is made smaller.</param>
    /// <param name="height">See <paramref name="width"/>.</param>
    /// <param name="estimate">Null while it is being worked out.</param>
    /// <param name="failed">The file size couldn't be worked out, so leave it out.</param>
    public static CopyDescription Describe(
        string originalName,
        int width,
        int height,
        PicturePurpose purpose,
        int maxWidth,
        int maxHeight,
        CopyEstimate? estimate,
        bool failed = false)
    {
        bool fullSize = purpose.KeepsFullSize();
        var (copyWidth, copyHeight) = fullSize
            ? (width, height)
            : ResizeCalculator.FitWithin(width, height, maxWidth, maxHeight);

        var size = CopySize(copyWidth, copyHeight) + estimate switch
        {
            { CopiedUnchanged: true } => $" · {FileSize(estimate.Length)}",
            not null => $" · about {FileSize(estimate.Length)}",
            null when failed => "",
            null => " · working out size…",
        };

        // The maximum size applies whichever way up the picture is, so show it the same way up.
        var (longest, shortest) = (Math.Max(maxWidth, maxHeight), Math.Min(maxWidth, maxHeight));
        var limit = width >= height ? $"{longest} × {shortest}" : $"{shortest} × {longest}";

        var reason = (estimate?.CopiedUnchanged == true, fullSize) switch
        {
            (true, true) => "Full size, best quality: exactly the same as the original",
            (true, false) => "Already fits: the copy will be exactly the same as the original",
            (false, true) => "Full size, best quality: not made smaller",
            _ when (copyWidth, copyHeight) != (width, height) =>
                $"Made smaller to fit {limit} for {(purpose == PicturePurpose.Email ? "email" : "the web")}",
            _ => $"Already fits within {limit}, so it is kept at this size",
        };

        if (!string.Equals(
                Path.GetExtension(PhotoFolder.OutputFileName(originalName)),
                Path.GetExtension(originalName),
                StringComparison.OrdinalIgnoreCase))
        {
            reason += " · Saved as JPEG, which every website accepts";
        }

        var warnings = new List<string>();
        if (estimate?.LosesAnimation == true)
        {
            warnings.Add("Only the first frame of this animation will be kept.");
        }

        // Not when it is the maximum size that makes it small: that was the user's choice.
        if (Math.Max(width, height) < SmallestForListing)
        {
            warnings.Add($"This is small. Some sites ask for at least {SmallestForListing} pixels on the longest side.");
        }

        return new CopyDescription(
            size,
            reason,
            warnings.Count == 0 ? null : string.Join(" ", warnings),
            estimate is null ? UploadSpeed.Unknown : SpeedOf(estimate.Length));
    }

    public static string CopySize(int width, int height) => $"Your copy: {width} × {height}";

    public static UploadSpeed SpeedOf(long length) => length switch
    {
        <= QuickUpTo => UploadSpeed.Quick,
        >= SlowFrom => UploadSpeed.Slow,
        _ => UploadSpeed.Unknown,
    };

    /// <summary>E.g. "110 KB" or "3.1 MB".</summary>
    public static string FileSize(long length)
    {
        long kilobytes = Math.Max(1, (long)Math.Round(length / 1024.0));
        return kilobytes < 1024
            ? $"{kilobytes} KB"
            : string.Create(CultureInfo.CurrentCulture, $"{length / (1024.0 * 1024.0):0.0} MB");
    }
}
