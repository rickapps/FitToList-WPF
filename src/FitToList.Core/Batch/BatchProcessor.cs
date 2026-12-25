using FitToList.Core.Files;
using FitToList.Core.History;
using FitToList.Core.Imaging;
using FitToList.Core.Settings;
using ImageMagick;

namespace FitToList.Core.Batch;

/// <summary>What to do when a picture with the same name is already in the output folder.</summary>
public enum ExistingPicture
{
    /// <summary>Give the new one a number.</summary>
    KeepBoth,
    Replace,
    Skip,
}

/// <summary>Why a batch ended.</summary>
public enum BatchEnd
{
    Completed,

    /// <summary>The user stopped it.</summary>
    Stopped,

    /// <summary>The output folder stopped working partway, e.g. a USB drive was unplugged.</summary>
    FolderUnusable,
    DiskFull,
}

/// <summary>Reported just before each picture is processed.</summary>
/// <param name="Number">1 for the first picture.</param>
public sealed record BatchProgress(int Number, int Total, string CurrentFile);

/// <param name="Reason">Plain-language reason, to show to the user.</param>
public sealed record BatchFailure(string File, string Reason);

public sealed record BatchResult(
    int Saved, int Skipped, int Total, IReadOnlyList<BatchFailure> Failures, BatchEnd End);

/// <summary>
/// Resizes a whole folder unattended (replaces CBulkProcess). Always reduces to the maximum size; the
/// purpose only sets the quality. Originals are never changed: in their own folder every copy gets a
/// free name, whatever <see cref="ExistingPicture"/> says.
/// </summary>
public sealed class BatchProcessor(
    IImageProcessor processor, OutputFolderResolver folders, SavedCopiesStore copies)
{
    /// <summary>How often the record of copies is written, so that little is lost if the app is closed partway.</summary>
    private const int SaveRecordEvery = 25;

    /// <param name="stop">Stops after the current picture; pictures already saved are kept.</param>
    public async Task<BatchResult> RunAsync(
        IEnumerable<string> files,
        string outputFolder,
        int maxWidth,
        int maxHeight,
        PicturePurpose purpose,
        ExistingPicture existing = ExistingPicture.KeepBoth,
        IProgress<BatchProgress>? progress = null,
        CancellationToken stop = default)
    {
        try
        {
            return await RunCoreAsync(
                files, outputFolder, maxWidth, maxHeight, purpose, existing, progress, stop).ConfigureAwait(false);
        }
        finally
        {
            copies.Save();
        }
    }

    private async Task<BatchResult> RunCoreAsync(
        IEnumerable<string> files,
        string outputFolder,
        int maxWidth,
        int maxHeight,
        PicturePurpose purpose,
        ExistingPicture existing,
        IProgress<BatchProgress>? progress,
        CancellationToken stop)
    {
        var list = files.ToList();
        var failures = new List<BatchFailure>();
        var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int skipped = 0;

        BatchResult Result(BatchEnd end) => new(written.Count, skipped, list.Count, failures, end);

        for (int i = 0; i < list.Count; i++)
        {
            if (stop.IsCancellationRequested)
            {
                return Result(BatchEnd.Stopped);
            }

            var file = list[i];
            progress?.Report(new BatchProgress(i + 1, list.Count, file));

            bool keepExisting = existing == ExistingPicture.KeepBoth
                || OutputFileNames.IsSameFolder(outputFolder, Path.GetDirectoryName(Path.GetFullPath(file))!);

            // Two photos can give the same name (a.heic and a.jpg), so never reuse one from this run.
            var destination = Path.Combine(outputFolder, OutputFileNames.FirstFree(
                outputFolder,
                PhotoFolder.OutputFileName(file),
                path => written.Contains(path) || (keepExisting && File.Exists(path))));

            if (existing == ExistingPicture.Skip && File.Exists(destination))
            {
                skipped++;
                continue;
            }

            // TODO: setting to convert WebP, PNG etc. to .jpg too, for sites that only accept JPEG.
            var request = new ProcessRequest(
                file,
                destination,
                Operations: [],
                maxWidth,
                maxHeight,
                purpose.JpegQuality(),
                purpose.AllowsRecompression());

            var originalStamp = FileStamp.Of(file);
            try
            {
                await processor.ProcessAsync(request, CancellationToken.None).ConfigureAwait(false);
                written.Add(destination);
                Record(file, originalStamp, destination);
                if (written.Count % SaveRecordEvery == 0)
                {
                    copies.Save();
                }
            }
            catch (Exception ex) when (IsDiskFull(ex))
            {
                return Result(BatchEnd.DiskFull);
            }
            catch (Exception ex)
            {
                // If the folder has gone, every other picture would fail too.
                if (!folders.CanSaveTo(outputFolder))
                {
                    return Result(BatchEnd.FolderUnusable);
                }

                // One bad file shouldn't stop the batch; report it at the end.
                failures.Add(new BatchFailure(file, Describe(file, ex)));
            }
        }

        return Result(BatchEnd.Completed);
    }

    private void Record(string file, FileStamp? originalStamp, string destination)
    {
        // A copy the user made by hand matters more than this one, so keep it and its edits on record.
        if (copies.Find(file) is { Edits: not null, HasCopy: true } byHand
            && !string.Equals(byHand.CopyPath, Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        copies.Add(file, originalStamp, destination, edits: null);
    }

    // ERROR_HANDLE_DISK_FULL and ERROR_DISK_FULL
    private static bool IsDiskFull(Exception ex) =>
        ex is IOException && ex.HResult is unchecked((int)0x80070027) or unchecked((int)0x80070070);

    private static string Describe(string file, Exception ex) => ex switch
    {
        _ when !File.Exists(file) => "The file is no longer there.",
        MagickBlobErrorException or UnauthorizedAccessException => "The file could not be opened.",
        MagickException => "The file is damaged or is not a picture.",
        _ => ex.Message,
    };
}
