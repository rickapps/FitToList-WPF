using System.Text.Json.Serialization;
using FitToList.Core.Imaging;

namespace FitToList.Core.History;

/// <summary>A file's size and date, to tell whether it has changed since.</summary>
public sealed record FileStamp(long Length, DateTime ModifiedUtc)
{
    // Memory cards and some network drives only keep dates to the nearest 2 seconds.
    private static readonly TimeSpan DatePrecision = TimeSpan.FromSeconds(2);

    /// <summary>Null if the file is missing or can't be reached.</summary>
    public static FileStamp? Of(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? new FileStamp(file.Length, file.LastWriteTimeUtc) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public bool Matches(string path) =>
        Of(path) is { } now && now.Length == Length && (now.ModifiedUtc - ModifiedUtc).Duration() <= DatePrecision;
}

/// <summary>What is remembered about a photo that has been saved: its latest copy and the edits used.</summary>
/// <param name="CopyPath">Null once another photo's copy has replaced this one.</param>
/// <param name="Edits">Null for a batch, where nobody chose any.</param>
public sealed record SavedCopy(
    string OriginalPath,
    FileStamp OriginalStamp,
    string? CopyPath,
    FileStamp CopyStamp,
    DateTime SavedUtc,
    PhotoEdits? Edits)
{
    /// <summary>Whether the copy is still where it was saved (even if edited in another program since).</summary>
    [JsonIgnore]
    public bool HasCopy => CopyPath is not null && File.Exists(CopyPath);
}
