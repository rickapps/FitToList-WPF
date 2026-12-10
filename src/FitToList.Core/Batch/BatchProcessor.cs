using FitToList.Core.Files;
using FitToList.Core.Imaging;
using FitToList.Core.Settings;

namespace FitToList.Core.Batch;

public sealed record BatchProgress(int Completed, int Total, string CurrentFile);

public sealed record BatchFailure(string File, string Error);

public sealed record BatchResult(int Succeeded, IReadOnlyList<BatchFailure> Failures);

/// <summary>
/// Resizes a whole folder unattended (replaces CBulkProcess). Always reduces to the maximum size; the
/// purpose only sets the quality. Originals are never changed: a copy that would land on a file in
/// their folder, or on another copy from the same run, gets a numbered name instead.
/// </summary>
public sealed class BatchProcessor(IImageProcessor processor)
{
    public async Task<BatchResult> RunAsync(
        IEnumerable<string> files,
        string outputFolder,
        int maxWidth,
        int maxHeight,
        PicturePurpose purpose,
        IProgress<BatchProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var list = files.ToList();
        var failures = new List<BatchFailure>();
        var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int completed = 0;

        foreach (var file in list)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // TODO: setting to convert WebP, PNG etc. to .jpg too, for sites that only accept JPEG.
            bool intoOriginals = OutputFileNames.IsSameFolder(outputFolder, Path.GetDirectoryName(Path.GetFullPath(file))!);
            var name = OutputFileNames.FirstFree(
                outputFolder,
                PhotoFolder.OutputFileName(file),
                path => written.Contains(path) || (intoOriginals && File.Exists(path)));
            var destination = Path.Combine(outputFolder, name);
            written.Add(destination);

            var request = new ProcessRequest(
                file,
                destination,
                Operations: [],
                maxWidth,
                maxHeight,
                purpose.JpegQuality(),
                purpose.AllowsRecompression());

            try
            {
                await processor.ProcessAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // One bad file shouldn't stop the batch; report it at the end.
                failures.Add(new BatchFailure(file, ex.Message));
            }

            completed++;
            progress?.Report(new BatchProgress(completed, list.Count, file));
        }

        return new BatchResult(list.Count - failures.Count, failures);
    }
}
