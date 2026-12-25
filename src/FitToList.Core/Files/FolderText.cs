namespace FitToList.Core.Files;

/// <summary>Short names for folders, for people who don't think in paths.</summary>
public static class FolderText
{
    /// <summary>The folder's own name, or e.g. "E:\" for a whole drive.</summary>
    public static string Name(string folder) =>
        Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)) is { Length: > 0 } name ? name : folder;

    /// <summary>The folder and the one it is in, e.g. "Pictures › FitToList Photos".</summary>
    public static string NameWithParent(string folder) =>
        Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(folder)) is { Length: > 0 } parent
            ? $"{Name(parent)} › {Name(folder)}"
            : Name(folder);
}
