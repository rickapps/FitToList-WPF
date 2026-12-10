using FitToList.Core.Batch;
using FitToList.Core.Files;
using FitToList.Core.Imaging;
using FitToList.Core.Settings;
using ImageMagick;

namespace FitToList.Core.Tests;

/// <summary>When a photo is copied or re-saved, and that originals are never replaced.</summary>
public sealed class SavingTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"fittolist-{Guid.NewGuid():N}");
    private readonly MagickImageProcessor _processor = new();

    public SavingTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task SmallPhoto_HighQuality_IsResavedSmaller()
    {
        var source = WritePhoto("a.jpg", quality: 100);

        var (result, output) = await SaveAsync(source, PicturePurpose.Email);

        Assert.False(result.CopiedUnchanged);
        Assert.True(new FileInfo(output).Length <= new FileInfo(source).Length * 0.9);
    }

    [Fact]
    public async Task SmallPhoto_AlreadyAtThatQuality_IsCopiedExactly()
    {
        var source = WritePhoto("a.jpg", PicturePurpose.Email.JpegQuality());

        var (result, output) = await SaveAsync(source, PicturePurpose.Email);

        Assert.True(result.CopiedUnchanged);
        Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(output));
    }

    [Fact]
    public async Task SmallPhoto_BestQuality_IsCopiedExactly()
    {
        var source = WritePhoto("a.jpg", quality: 100);

        var (_, output) = await SaveAsync(source, PicturePurpose.Best);

        Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(output));
    }

    [Fact]
    public async Task CopiedPhoto_ReportsItsSizeAsShown()
    {
        var source = WritePhoto("a.jpg", quality: 80, Orientation.RightTop);

        var (result, _) = await SaveAsync(source, PicturePurpose.Best);

        Assert.Equal((90, 120), (result.Width, result.Height));
    }

    [Fact]
    public async Task SavingOverTheOriginal_IsRefused()
    {
        var source = WritePhoto("a.jpg", quality: 100);
        var before = File.ReadAllBytes(source);

        await Assert.ThrowsAsync<IOException>(() => _processor.ProcessAsync(
            new ProcessRequest(source, source, [new RotateOperation(90)], null, null)));

        Assert.Equal(before, File.ReadAllBytes(source));
    }

    [Fact]
    public async Task Batch_IntoTheOriginalsFolder_KeepsEveryOriginal()
    {
        var a = WritePhoto("a.jpg", quality: 100);
        var unlisted = WritePhoto("a (2).jpg", quality: 100); // added since the folder was opened
        var before = (File.ReadAllBytes(a), File.ReadAllBytes(unlisted));

        var result = await RunBatchAsync([a], _folder);

        Assert.Empty(result.Failures);
        Assert.Equal(before.Item1, File.ReadAllBytes(a));
        Assert.Equal(before.Item2, File.ReadAllBytes(unlisted));
        Assert.True(File.Exists(Path.Combine(_folder, "a (3).jpg")));
    }

    [Fact]
    public async Task Batch_SameNameTwice_KeepsBothCopies_AndReplacesThemNextTime()
    {
        var other = Directory.CreateDirectory(Path.Combine(_folder, "other")).FullName;
        var output = Directory.CreateDirectory(Path.Combine(_folder, "out")).FullName;
        string[] files = [WritePhoto("a.jpg", 100), WritePhoto(Path.Combine(other, "a.jpg"), 100)];

        await RunBatchAsync(files, output);
        await RunBatchAsync(files, output);

        Assert.Equal(["a (2).jpg", "a.jpg"], PhotoFolder.EnumerateImages(output).Select(Path.GetFileName));
    }

    private Task<BatchResult> RunBatchAsync(IEnumerable<string> files, string output) =>
        new BatchProcessor(_processor).RunAsync(files, output, 60, 60, PicturePurpose.Web);

    private async Task<(ProcessResult, string Output)> SaveAsync(string source, PicturePurpose purpose)
    {
        var output = Path.Combine(_folder, "out", "copy.jpg");
        var result = await _processor.ProcessAsync(new ProcessRequest(
            source, output, [], 800, 600, purpose.JpegQuality(), purpose.AllowsRecompression()));
        return (result, output);
    }

    private string WritePhoto(string name, int quality, Orientation orientation = Orientation.TopLeft)
    {
        using var image = new MagickImage("plasma:red-blue", new MagickReadSettings { Width = 120, Height = 90 });
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.Orientation, (ushort)orientation);
        image.SetProfile(exif);
        image.Orientation = orientation;
        image.Quality = (uint)quality;
        var path = Path.Combine(_folder, name);
        image.Write(path);
        return path;
    }
}
