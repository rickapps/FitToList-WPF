namespace FitToList.Core.Files;

/// <summary>Finds the photos in a folder (replaces the old CDirectory FindFirst/FindNext wrapper).</summary>
public static class PhotoFolder
{
    public static IReadOnlySet<string> SupportedExtensions { get; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic", ".heif",
        };

    /// <summary>Formats Magick.NET can read but not write; copies of these are saved as JPEG.</summary>
    private static readonly HashSet<string> ReadOnlyExtensions = new(StringComparer.OrdinalIgnoreCase) { ".heic", ".heif" };

    public static bool IsSupported(string path) => SupportedExtensions.Contains(Path.GetExtension(path));

    /// <summary>Full paths of the supported photos in <paramref name="folder"/>, sorted by file name.</summary>
    public static IReadOnlyList<string> EnumerateImages(string folder) =>
        Directory.EnumerateFiles(Path.GetFullPath(folder))
            .Where(IsSupported)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>
    /// File name for the processed copy of <paramref name="sourcePath"/>: the same name, except that
    /// formats we can't write (HEIC/HEIF from iPhones) become .jpg, which listing sites accept anyway.
    /// </summary>
    public static string OutputFileName(string sourcePath)
    {
        var name = Path.GetFileName(sourcePath);
        return ReadOnlyExtensions.Contains(Path.GetExtension(name)) ? Path.ChangeExtension(name, ".jpg") : name;
    }
}
