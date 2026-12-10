namespace FitToList.Core.Settings;

/// <summary>
/// The JPEG quality levels offered in Settings. Users pick a level by name rather than a number;
/// the lowest still looks fine on a phone or in an email, so there is no way to choose an unusable setting.
/// </summary>
public static class JpegQualityLevels
{
    /// <summary>Smaller files for emails and text messages.</summary>
    public const int Email = 75;

    /// <summary>The default: for listing sites and other web pages.</summary>
    public const int Web = 85;

    /// <summary>Larger files that keep fine detail.</summary>
    public const int Best = 95;

    public static IReadOnlyList<int> All { get; } = [Email, Web, Best];

    /// <summary>The level closest to <paramref name="quality"/> (for settings saved as any number); ties go to the higher level.</summary>
    public static int Nearest(int quality) =>
        All.OrderBy(level => Math.Abs(level - quality)).ThenByDescending(level => level).First();
}
