using FitToList.Core.Batch;
using FitToList.Core.Files;
using FitToList.Core.History;
using FitToList.Core.Imaging;
using FitToList.Core.Settings;
using ImageMagick;

namespace FitToList.Core.Tests;

public sealed class BatchProcessorTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"fittolist-{Guid.NewGuid():N}");
    private readonly string _source;
    private readonly string _output;
    private readonly SavedCopiesStore _copies;

    public BatchProcessorTests()
    {
        _source = Directory.CreateDirectory(Path.Combine(_folder, "source")).FullName;
        _output = Directory.CreateDirectory(Path.Combine(_folder, "out")).FullName;
        _copies = new SavedCopiesStore(Path.Combine(_folder, "saved-copies.json"));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(ExistingPicture.KeepBoth)]
    [InlineData(ExistingPicture.Replace)]
    [InlineData(ExistingPicture.Skip)]
    public async Task IntoTheOriginalsFolder_KeepsEveryOriginal(ExistingPicture existing)
    {
        var a = WritePhoto("a.jpg");
        var unlisted = WritePhoto("a (2).jpg"); // added since the folder was opened
        var before = (File.ReadAllBytes(a), File.ReadAllBytes(unlisted));

        var result = await RunAsync([a], existing, _source);

        Assert.Equal((1, 0), (result.Saved, result.Skipped));
        Assert.Equal(before.Item1, File.ReadAllBytes(a));
        Assert.Equal(before.Item2, File.ReadAllBytes(unlisted));
        Assert.True(File.Exists(Path.Combine(_source, "a (3).jpg")));
    }

    [Fact]
    public async Task KeepBoth_NumbersTheNewOne()
    {
        var existing = WriteExisting("a.jpg");

        await RunAsync([WritePhoto("a.jpg")], ExistingPicture.KeepBoth);

        Assert.Equal("old", File.ReadAllText(existing));
        Assert.Equal(["a (2).jpg", "a.jpg"], OutputNames());
    }

    [Fact]
    public async Task Replace_ReplacesTheExistingOne()
    {
        var existing = WriteExisting("a.jpg");

        await RunAsync([WritePhoto("a.jpg")], ExistingPicture.Replace);

        Assert.Equal(["a.jpg"], OutputNames());
        Assert.True(new FileInfo(existing).Length > 100);
    }

    [Fact]
    public async Task Skip_LeavesTheExistingOne()
    {
        var existing = WriteExisting("a.jpg");

        var result = await RunAsync([WritePhoto("a.jpg"), WritePhoto("b.jpg")], ExistingPicture.Skip);

        Assert.Equal((1, 1), (result.Saved, result.Skipped));
        Assert.Equal("old", File.ReadAllText(existing));
        Assert.Equal(["a.jpg", "b.jpg"], OutputNames());
    }

    [Fact]
    public async Task SameNameTwiceInOneRun_KeepsBoth_EvenWhenReplacing()
    {
        Directory.CreateDirectory(Path.Combine(_source, "other"));
        string[] files = [WritePhoto("a.jpg"), WritePhoto(Path.Combine("other", "a.jpg"))];

        await RunAsync(files, ExistingPicture.Replace);
        await RunAsync(files, ExistingPicture.Replace);

        Assert.Equal(["a (2).jpg", "a.jpg"], OutputNames());
    }

    [Fact]
    public async Task SavedPictures_AreRecorded_ButNotFailedOnes()
    {
        var bad = Path.Combine(_source, "bad.jpg");
        File.WriteAllText(bad, "not a picture");
        var good = WritePhoto("a.jpg");

        await RunAsync([bad, good]);

        var reopened = new SavedCopiesStore(_copies.FilePath);
        Assert.Null(reopened.Find(bad));
        Assert.Equal(Path.Combine(_output, "a.jpg"), reopened.Find(good)!.CopyPath);
        Assert.Null(reopened.Find(good)!.Edits);
    }

    [Theory]
    [InlineData(ExistingPicture.KeepBoth, true)]
    [InlineData(ExistingPicture.Replace, false)]
    public async Task CopyMadeByHand_StaysOnRecordUnlessReplaced(ExistingPicture existing, bool staysOnRecord)
    {
        var photo = WritePhoto("a.jpg");
        var byHand = WriteExisting("a.jpg");
        var edits = new PhotoEdits(true, false, 0, 0, null);
        _copies.Add(photo, FileStamp.Of(photo), byHand, edits);

        await RunAsync([photo], existing);

        Assert.Equal(byHand, _copies.Find(photo)!.CopyPath);
        Assert.Equal(staysOnRecord ? edits : null, _copies.Find(photo)!.Edits);
    }

    [Fact]
    public async Task DamagedPhoto_IsListedAndTheRestAreSaved()
    {
        var bad = Path.Combine(_source, "bad.jpg");
        File.WriteAllText(bad, "not a picture");

        var result = await RunAsync([bad, Path.Combine(_source, "gone.jpg"), WritePhoto("b.jpg")]);

        Assert.Equal((1, BatchEnd.Completed), (result.Saved, result.End));
        Assert.Equal(
            ["The file is damaged or is not a picture.", "The file is no longer there."],
            result.Failures.Select(f => f.Reason));
        Assert.Equal(["b.jpg"], Directory.EnumerateFiles(_output).Select(Path.GetFileName)); // nothing half-written
    }

    [Fact]
    public async Task Stop_FinishesTheCurrentPicture()
    {
        using var stop = new CancellationTokenSource();
        string[] files = [WritePhoto("a.jpg"), WritePhoto("b.jpg"), WritePhoto("c.jpg")];

        var result = await RunAsync(files, progress: new Report(p =>
        {
            if (p.Number == 2)
            {
                stop.Cancel();
            }
        }), stop: stop.Token);

        Assert.Equal((2, 3, BatchEnd.Stopped), (result.Saved, result.Total, result.End));
    }

    [Fact]
    public async Task FolderLostPartway_StopsAtOnce()
    {
        var processor = new FailingProcessor(new DirectoryNotFoundException());
        var batch = new BatchProcessor(processor, new OutputFolderResolver(canWrite: _ => false), _copies);

        var result = await batch.RunAsync(["a.jpg", "b.jpg"], _output, 60, 60, PicturePurpose.Web);

        Assert.Equal(BatchEnd.FolderUnusable, result.End);
        Assert.Equal(1, processor.Calls);
        Assert.Empty(result.Failures);
    }

    [Fact]
    public async Task DiskFull_StopsAtOnce()
    {
        var processor = new FailingProcessor(new IOException("full", unchecked((int)0x80070070)));
        var batch = new BatchProcessor(processor, new OutputFolderResolver(canWrite: _ => true), _copies);

        var result = await batch.RunAsync(["a.jpg", "b.jpg"], _output, 60, 60, PicturePurpose.Web);

        Assert.Equal(BatchEnd.DiskFull, result.End);
        Assert.Equal(1, processor.Calls);
    }

    private Task<BatchResult> RunAsync(
        IEnumerable<string> files,
        ExistingPicture existing = ExistingPicture.KeepBoth,
        string? output = null,
        IProgress<BatchProgress>? progress = null,
        CancellationToken stop = default) =>
        new BatchProcessor(new MagickImageProcessor(), new OutputFolderResolver(), _copies)
            .RunAsync(files, output ?? _output, 60, 60, PicturePurpose.Web, existing, progress, stop);

    private IEnumerable<string?> OutputNames() => PhotoFolder.EnumerateImages(_output).Select(Path.GetFileName);

    private string WritePhoto(string name)
    {
        using var image = new MagickImage("plasma:red-blue", new MagickReadSettings { Width = 120, Height = 90 });
        var path = Path.Combine(_source, name);
        image.Write(path);
        return path;
    }

    private string WriteExisting(string name)
    {
        var path = Path.Combine(_output, name);
        File.WriteAllText(path, "old");
        return path;
    }

    /// <summary>Unlike <see cref="Progress{T}"/>, calls back at once on the same thread.</summary>
    private sealed class Report(Action<BatchProgress> action) : IProgress<BatchProgress>
    {
        void IProgress<BatchProgress>.Report(BatchProgress value) => action(value);
    }

    private sealed class FailingProcessor(Exception error) : IImageProcessor
    {
        public int Calls { get; private set; }

        public Task<ProcessResult> ProcessAsync(ProcessRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromException<ProcessResult>(error);
        }

        public Task<CopyEstimate> EstimateAsync(ProcessRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<(int Width, int Height)> ReadSizeAsync(string path) => throw new NotSupportedException();
    }
}
