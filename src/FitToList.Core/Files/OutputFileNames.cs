namespace FitToList.Core.Files;

/// <summary>Rules for naming processed copies, so that a save never lands on another picture by accident.</summary>
public static class OutputFileNames
{
    // Windows' rules, listed here because Path.GetInvalidFileNameChars depends on the OS.
    private const string InvalidChars = "\\/:*?\"<>|";

    /// <summary>
    /// The file name for what the user typed: adds the extension of <paramref name="defaultName"/> if
    /// there is none we can save as. Null if it can't be a file name.
    /// </summary>
    public static string? Complete(string typed, string defaultName)
    {
        var name = typed.Trim().TrimEnd('.', ' ');
        if (name.Length == 0 || name.Any(c => c < ' ' || InvalidChars.Contains(c)))
        {
            return null;
        }

        name = PhotoFolder.IsSupported(name)
            ? PhotoFolder.OutputFileName(name)
            : name + Path.GetExtension(defaultName);

        return string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(name)) ? null : name;
    }

    /// <summary><paramref name="name"/>, or "name (2)", "name (3)" and so on if it is taken in <paramref name="folder"/>.</summary>
    /// <param name="isTaken">Given a full path; defaults to whether a file exists there.</param>
    public static string FirstFree(string folder, string name, Func<string, bool>? isTaken = null)
    {
        isTaken ??= File.Exists;
        var stem = Path.GetFileNameWithoutExtension(name);
        var extension = Path.GetExtension(name);

        var candidate = name;
        for (int number = 2; isTaken(Path.Combine(folder, candidate)); number++)
        {
            candidate = $"{stem} ({number}){extension}";
        }

        return candidate;
    }

    public static bool IsSameFolder(string a, string b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
}
