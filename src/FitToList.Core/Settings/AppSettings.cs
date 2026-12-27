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
    /// <summary>Last folder of originals the user opened (old key: Source); null until one has been.</summary>
    public string? SourceFolder { get; init; }

    /// <summary>Old key: Folder.</summary>
    public OutputFolderKind OutputFolderKind { get; init; } = OutputFolderKind.Desktop;

    /// <summary>
    /// The last folder the user picked (old key: Target). Used when <see cref="OutputFolderKind"/> is
    /// Custom, and remembered otherwise so the save dialog can offer it again.
    /// </summary>
    public string? CustomOutputFolder { get; init; }

    /// <summary>What the last saved picture was for; decides its quality and whether it is reduced (old key: Resize).</summary>
    public PicturePurpose Purpose { get; init; } = PicturePurpose.Web;

    /// <summary>What the last batch was for. Never Best: a batch always reduces.</summary>
    public PicturePurpose BatchPurpose { get; init; } = PicturePurpose.Web;

    /// <summary>Move to the next photo after saving.</summary>
    public bool GoToNextPicture { get; init; } = true;

    /// <summary>Show the tip above the photo; false once the user has clicked "Got it".</summary>
    public bool ShowTip { get; init; } = true;

    /// <summary>Smallest maximum width or height the settings allow, in pixels.</summary>
    public const int MinSizeLimit = 16;

    /// <summary>Largest maximum width or height the settings allow, in pixels.</summary>
    public const int MaxSizeLimit = 20000;

    /// <summary>Maximum size in pixels. Orientation-agnostic: 800 × 600 also allows 600 × 800.</summary>
    public int MaxWidth { get; init; } = 800;

    public int MaxHeight { get; init; } = 600;

    /// <summary>Units shown in the UI; sizes are always stored in pixels (old key: Units).</summary>
    public MeasurementUnit Units { get; init; } = MeasurementUnit.Pixels;
}
