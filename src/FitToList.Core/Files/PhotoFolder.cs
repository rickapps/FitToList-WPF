namespace FitToList.Core.Files;

/// <summary>Finds the photos in a folder (replaces the old CDirectory FindFirst/FindNext wrapper).</summary>
public static class PhotoFolder
{
    public static IReadOnlySet<string> SupportedExtensions { get; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic", ".heif",
        };

    public static bool IsSupported(string path) => SupportedExtensions.Contains(Path.GetExtension(path));

    /// <summary>Full paths of the supported photos in <paramref name="folder"/>, sorted by file name.</summary>
    public static IReadOnlyList<string> EnumerateImages(string folder) =>
        Directory.EnumerateFiles(Path.GetFullPath(folder))
            .Where(IsSupported)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
}
