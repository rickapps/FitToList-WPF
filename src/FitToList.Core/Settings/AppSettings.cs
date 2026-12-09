namespace FitToList.Core.Settings;

/// <summary>Where processed photos are written.</summary>
public enum OutputFolderKind
{
    /// <summary>A "FitToList Photos" folder on the desktop.</summary>
    Desktop,

    /// <summary>A "Processed" folder inside the folder that holds the originals.</summary>
    ProcessedSubfolder,

    /// <summary>A folder the user picked.</summary>
    Custom,
}

public enum MeasurementUnit
{
    Pixels,
    Inches,
    Centimeters,
}

/// <summary>User settings, remembered between runs (replaces the old registry "Settings" keys).</summary>
public sealed record AppSettings
{
    /// <summary>Last folder of originals the user opened (old key: Source).</summary>
    public string SourceFolder { get; init; } =
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

    /// <summary>Old key: Folder.</summary>
    public OutputFolderKind OutputFolderKind { get; init; } = OutputFolderKind.Desktop;

    /// <summary>Used when <see cref="OutputFolderKind"/> is Custom (old key: Target).</summary>
    public string? CustomOutputFolder { get; init; }

    /// <summary>Reduce photos larger than the maximum size (old key: Resize).</summary>
    public bool ReduceImages { get; init; } = true;

    /// <summary>Smallest maximum width or height the settings allow, in pixels.</summary>
    public const int MinSizeLimit = 16;

    /// <summary>Largest maximum width or height the settings allow, in pixels.</summary>
    public const int MaxSizeLimit = 20000;

    /// <summary>Maximum size in pixels. Orientation-agnostic: 800 × 600 also allows 600 × 800.</summary>
    public int MaxWidth { get; init; } = 800;

    public int MaxHeight { get; init; } = 600;

    /// <summary>Units shown in the UI; sizes are always stored in pixels (old key: Units).</summary>
    public MeasurementUnit Units { get; init; } = MeasurementUnit.Pixels;

    /// <summary>JPEG quality, 1–100; Settings offers only the <see cref="JpegQualityLevels"/>.</summary>
    public int JpegQuality { get; init; } = JpegQualityLevels.Balanced;
}
