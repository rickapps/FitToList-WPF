using FitToList.Core.Files;
using FitToList.Core.Imaging;

namespace FitToList.Core.Batch;

public sealed record BatchProgress(int Completed, int Total, string CurrentFile);

public sealed record BatchFailure(string File, string Error);

public sealed record BatchResult(int Succeeded, IReadOnlyList<BatchFailure> Failures);

/// <summary>Resizes a whole folder unattended (replaces CBulkProcess). Originals are never changed.</summary>
public sealed class BatchProcessor(IImageProcessor processor)
{
    public async Task<BatchResult> RunAsync(
        IEnumerable<string> files,
        string outputFolder,
        int maxWidth,
        int maxHeight,
        int quality,
        IProgress<BatchProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var list = files.ToList();
        var failures = new List<BatchFailure>();
        int completed = 0;

        foreach (var file in list)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // TODO: setting to convert WebP, PNG etc. to .jpg too, for sites that only accept JPEG.
            var request = new ProcessRequest(
                file,
                Path.Combine(outputFolder, PhotoFolder.OutputFileName(file)),
                Operations: [],
                maxWidth,
                maxHeight,
                quality);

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
