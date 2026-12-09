namespace FitToList.Core.Settings;

/// <summary>
/// The JPEG quality levels offered in Settings. Users pick a level by name rather than a number;
/// the lowest still looks fine on a phone or in an email, so there is no way to choose an unusable setting.
/// </summary>
public static class JpegQualityLevels
{
    /// <summary>Small files for email and text messages.</summary>
    public const int Smallest = 60;

    public const int Smaller = 75;

    /// <summary>The default: good for most listings.</summary>
    public const int Balanced = 85;

    public const int Best = 95;

    public static IReadOnlyList<int> All { get; } = [Smallest, Smaller, Balanced, Best];

    /// <summary>The level closest to <paramref name="quality"/> (for settings saved as any number); ties go to the higher level.</summary>
    public static int Nearest(int quality) =>
        All.OrderBy(level => Math.Abs(level - quality)).ThenByDescending(level => level).First();
}
