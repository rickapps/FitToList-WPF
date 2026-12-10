using FitToList.Core.Settings;

namespace FitToList.Core.Files;

/// <summary>
/// Chooses the folder for processed photos, following the legacy app's rules: use the user's
/// choice if it is writable (originals may be on a CD or a read-only memory card), otherwise
/// fall back to "FitToList Photos" on the desktop, then in My Pictures.
/// </summary>
public sealed class OutputFolderResolver
{
    public const string DefaultFolderName = "FitToList Photos";
    public const string ProcessedSubfolderName = "Processed";

    private readonly Func<string, bool> _canWrite;
    private readonly string _desktop;
    private readonly string _pictures;

    /// <param name="canWrite">Writability check; injectable for tests.</param>
    /// <param name="desktopFolder">Defaults to the user's desktop.</param>
    /// <param name="picturesFolder">Defaults to the user's Pictures folder.</param>
    public OutputFolderResolver(
        Func<string, bool>? canWrite = null,
        string? desktopFolder = null,
        string? picturesFolder = null)
    {
        _canWrite = canWrite ?? EnsureWritable;
        _desktop = desktopFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        _pictures = picturesFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
    }

    /// <summary>The folder the settings ask for, without creating it or checking that it can be used.</summary>
    public string Preferred(AppSettings settings, string sourceFolder) => settings.OutputFolderKind switch
    {
        OutputFolderKind.ProcessedSubfolder => Path.Combine(sourceFolder, ProcessedSubfolderName),
        OutputFolderKind.Custom when !string.IsNullOrWhiteSpace(settings.CustomOutputFolder) => settings.CustomOutputFolder,
        _ => Path.Combine(_desktop, DefaultFolderName),
    };

    /// <summary>Creates the folder if needed; false if photos can't be saved there.</summary>
    public bool CanSaveTo(string folder) => _canWrite(folder);

    /// <summary>The preferred folder if it can be used, otherwise a fallback.</summary>
    public string Resolve(AppSettings settings, string sourceFolder)
    {
        string[] candidates =
        [
            Preferred(settings, sourceFolder),
            Path.Combine(_desktop, DefaultFolderName),
            Path.Combine(_pictures, DefaultFolderName),
        ];

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (_canWrite(candidate))
            {
                return candidate;
            }
        }

        throw new IOException("Could not find a writable folder for processed photos.");
    }

    /// <summary>Creates the folder if needed and proves we can write a file into it.</summary>
    private static bool EnsureWritable(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var probe = Path.Combine(folder, $".fittolist-{Guid.NewGuid():N}.tmp");
            using (File.Create(probe, 1, FileOptions.DeleteOnClose))
            {
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
