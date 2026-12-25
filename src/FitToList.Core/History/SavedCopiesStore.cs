using System.Text.Json;
using FitToList.Core.Files;
using FitToList.Core.Imaging;

namespace FitToList.Core.History;

/// <summary>
/// Remembers which copy was saved from each original, and with which edits, as JSON next to the settings.
/// Losing this only loses the Done marks, so problems with the file never stop a picture being saved.
/// </summary>
public sealed class SavedCopiesStore
{
    /// <summary>Raise this when the meaning of an entry changes, and convert older files in <see cref="Read"/>.</summary>
    private const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly Lock _lock = new();

    /// <summary>Not in the file yet. Kept apart so that saving can add them to what another window has written.</summary>
    private readonly List<SavedCopy> _unsaved = [];

    private Dictionary<string, SavedCopy>? _copies;

    public SavedCopiesStore()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FitToList",
            "saved-copies.json"))
    {
    }

    public SavedCopiesStore(string filePath) => FilePath = filePath;

    public string FilePath { get; }

    /// <summary>What is remembered about a photo, or null if it was never saved or has changed since.</summary>
    public SavedCopy? Find(string originalPath)
    {
        lock (_lock)
        {
            return Copies().GetValueOrDefault(Path.GetFullPath(originalPath)) is { } copy
                && copy.OriginalStamp.Matches(copy.OriginalPath)
                    ? copy
                    : null;
        }
    }

    /// <summary>
    /// The photo's earlier copy, if a new one may replace it: only a file we wrote that nobody has
    /// changed since, and that hasn't itself been used as an original.
    /// </summary>
    public string? FindReplaceableCopy(string originalPath)
    {
        lock (_lock)
        {
            return Find(originalPath) is { CopyPath: { } path } copy
                && copy.CopyStamp.Matches(path)
                && !Copies().ContainsKey(path)
                    ? path
                    : null;
        }
    }

    /// <summary>Remembers a copy just written. Call <see cref="Save"/> afterwards.</summary>
    /// <param name="originalStamp">Taken before the photo was read, in case it changed during the save.</param>
    /// <param name="edits">Null for a batch.</param>
    public void Add(string originalPath, FileStamp? originalStamp, string copyPath, PhotoEdits? edits)
    {
        originalPath = Path.GetFullPath(originalPath);
        copyPath = Path.GetFullPath(copyPath);
        if (originalStamp is null || FileStamp.Of(copyPath) is not { } copyStamp)
        {
            return;
        }

        var copy = new SavedCopy(originalPath, originalStamp, copyPath, copyStamp, DateTime.UtcNow, edits);
        lock (_lock)
        {
            Apply(Copies(), copy);
            _unsaved.Add(copy);
        }
    }

    /// <summary>Writes new entries to the file. If that fails they are tried again next time.</summary>
    public bool Save()
    {
        lock (_lock)
        {
            if (_unsaved.Count == 0)
            {
                return true;
            }

            var temporary = $"{FilePath}.{Guid.NewGuid():N}.tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

                // Read it again: another Fit To List window may have added to it.
                var copies = Read();
                foreach (var copy in _unsaved)
                {
                    Apply(copies, copy);
                }

                var content = new FileContent(CurrentVersion, [.. copies.Values]);
                File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(content, JsonOptions));
                File.Move(temporary, FilePath, overwrite: true);
                _copies = copies;
                _unsaved.Clear();
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                TryDelete(temporary);
                return false;
            }
        }
    }

    private static void Apply(Dictionary<string, SavedCopy> copies, SavedCopy copy)
    {
        // If this was written over another photo's copy, that photo no longer has one.
        var replaced = copies.Values
            .Where(c => string.Equals(c.CopyPath, copy.CopyPath, StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var other in replaced)
        {
            copies[other.OriginalPath] = other with { CopyPath = null };
        }

        copies[copy.OriginalPath] = copy;
    }

    private Dictionary<string, SavedCopy> Copies()
    {
        if (_copies is null)
        {
            try
            {
                _copies = Read();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Can't be read just now. Save reads it again, and won't write over it if that fails too.
                _copies = NewDictionary();
            }
        }

        return _copies;
    }

    /// <summary>Reads the file; one that is damaged, or from a newer version, is set aside under another name.</summary>
    private Dictionary<string, SavedCopy> Read()
    {
        var copies = NewDictionary();
        if (!File.Exists(FilePath))
        {
            return copies;
        }

        try
        {
            var content = JsonSerializer.Deserialize<FileContent>(File.ReadAllBytes(FilePath), JsonOptions);
            if (content is { Version: CurrentVersion })
            {
                foreach (var copy in content.Copies)
                {
                    copies[copy.OriginalPath] = copy;
                }

                return copies;
            }
        }
        catch (JsonException)
        {
            // Damaged: set aside below.
        }

        var folder = Path.GetDirectoryName(Path.GetFullPath(FilePath))!;
        var name = Path.GetFileNameWithoutExtension(FilePath) + "-damaged" + Path.GetExtension(FilePath);
        File.Move(FilePath, Path.Combine(folder, OutputFileNames.FirstFree(folder, name)));
        return copies;
    }

    private static Dictionary<string, SavedCopy> NewDictionary() => new(StringComparer.OrdinalIgnoreCase);

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Only a leftover temporary file.
        }
    }

    private sealed record FileContent(int Version, IReadOnlyList<SavedCopy> Copies);
}
