using FitToList.Core.Settings;

namespace FitToList.Core.Files;

/// <summary>
/// Works out the folder for processed photos from the settings, and checks that it can be used
/// (originals may be on a CD or a read-only memory card).
/// </summary>
public sealed class OutputFolderResolver
{
    public const string DefaultFolderName = "FitToList Photos";
    public const string ProcessedSubfolderName = "Processed";

    private readonly Func<string, bool> _canWrite;
    private readonly string _desktop;

    /// <param name="canWrite">Writability check; injectable for tests.</param>
    /// <param name="desktopFolder">Defaults to the user's desktop.</param>
    public OutputFolderResolver(Func<string, bool>? canWrite = null, string? desktopFolder = null)
    {
        _canWrite = canWrite ?? EnsureWritable;
        _desktop = desktopFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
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
