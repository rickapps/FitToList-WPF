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

        var (result, output) = await SaveAsync(source, ImageQuality.Websites);

        Assert.False(result.CopiedUnchanged);
        Assert.True(new FileInfo(output).Length <= new FileInfo(source).Length * 0.9);
    }

    [Fact]
    public async Task SmallPhoto_AlreadyAtThatQuality_IsCopiedExactly()
    {
        var source = WritePhoto("a.jpg", ImageQuality.Websites.JpegQuality());

        var (result, output) = await SaveAsync(source, ImageQuality.Websites);

        Assert.True(result.CopiedUnchanged);
        Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(output));
    }

    [Fact]
    public async Task SmallPhoto_FineDetails_IsCopiedExactly()
    {
        var source = WritePhoto("a.jpg", quality: 100);

        var (_, output) = await SaveAsync(source, ImageQuality.FineDetails);

        Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(output));
    }

    [Fact]
    public async Task CopiedPhoto_ReportsItsSizeAsShown()
    {
        var source = WritePhoto("a.jpg", quality: 80, Orientation.RightTop);

        var (result, _) = await SaveAsync(source, ImageQuality.FineDetails);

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

    private async Task<(ProcessResult, string Output)> SaveAsync(string source, ImageQuality imageQuality)
    {
        var output = Path.Combine(_folder, "out", "copy.jpg");
        var result = await _processor.ProcessAsync(new ProcessRequest(
            source, output, [], 800, 600, imageQuality.JpegQuality(), imageQuality.AllowsRecompression()));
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
