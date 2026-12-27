using FitToList.Core.Imaging;
using FitToList.Core.Settings;
using ImageMagick;

namespace FitToList.Core.Tests;

/// <summary>What is promised above the photo must be what is saved.</summary>
public sealed class EstimateTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"fittolist-{Guid.NewGuid():N}");
    private readonly MagickImageProcessor _processor = new();

    public EstimateTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("a.jpg", 100, ImageQuality.Websites, false)] // made smaller
    [InlineData("a.jpg", 100, ImageQuality.FineDetails, false)] // copied exactly
    [InlineData("a.jpg", 100, ImageQuality.FineDetails, true)]
    [InlineData("small.jpg", 100, ImageQuality.Websites, false)] // re-saved smaller
    [InlineData("small.jpg", 85, ImageQuality.Websites, false)] // copied exactly
    [InlineData("small.png", 100, ImageQuality.Websites, true)]
    public async Task MatchesWhatIsSaved(string name, int quality, ImageQuality imageQuality, bool edited)
    {
        var source = Path.Combine(_folder, name);
        uint size = name.StartsWith("small") ? 60u : 200u;
        using (var image = new MagickImage("plasma:red-blue", new MagickReadSettings { Width = size, Height = size / 2 }))
        {
            image.Quality = (uint)quality;
            image.Write(source);
        }

        var output = Path.Combine(_folder, "out", "copy" + Path.GetExtension(name));
        int? limit = imageQuality.KeepsFullSize() ? null : 100;
        var request = new ProcessRequest(
            source, output, edited ? [new RotateOperation(90)] : [], limit, limit,
            imageQuality.JpegQuality(), imageQuality.AllowsRecompression());

        var estimate = await _processor.EstimateAsync(request);
        Assert.False(Directory.Exists(Path.Combine(_folder, "out"))); // nothing written
        var saved = await _processor.ProcessAsync(request);

        Assert.Equal((saved.Width, saved.Height, saved.CopiedUnchanged), (estimate.Width, estimate.Height, estimate.CopiedUnchanged));
        Assert.Equal((saved.Width, saved.Height), await _processor.ReadSizeAsync(output));

        // PNG files hold the time they were made, so allow a few bytes.
        Assert.InRange(new FileInfo(output).Length, estimate.Length - 20, estimate.Length + 20);
    }

    [Fact]
    public async Task EditedAnimation_LosesFrames_UneditedDoesNot()
    {
        var source = Path.Combine(_folder, "a.gif");
        using (var frames = new MagickImageCollection())
        {
            frames.Add(new MagickImage(MagickColors.Red, 50, 50));
            frames.Add(new MagickImage(MagickColors.Blue, 50, 50));
            frames.Write(source);
        }

        ProcessRequest Request(params ImageOperation[] edits) => new(source, "a.gif", edits, 100, 100);

        Assert.False((await _processor.EstimateAsync(Request())).LosesAnimation);
        Assert.True((await _processor.EstimateAsync(Request(new RotateOperation(90)))).LosesAnimation);
    }
}
