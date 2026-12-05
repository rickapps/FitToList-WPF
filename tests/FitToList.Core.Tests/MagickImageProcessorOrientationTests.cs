using FitToList.Core.Imaging;
using ImageMagick;

namespace FitToList.Core.Tests;

/// <summary>
/// Photos stored sideways (or mirrored) with an EXIF orientation tag must be saved upright,
/// and edits must apply to the upright picture the user saw in the preview.
/// </summary>
public sealed class MagickImageProcessorOrientationTests : IDisposable
{
    // The upright test picture: 80×40, one solid colour per quadrant so any turn or mirror shows.
    private const int Width = 80, Height = 40;
    private static readonly MagickColor TopLeft = MagickColors.Red;
    private static readonly MagickColor TopRight = MagickColors.Lime;
    private static readonly MagickColor BottomLeft = MagickColors.Blue;
    private static readonly MagickColor BottomRight = MagickColors.White;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"fittolist-{Guid.NewGuid():N}");
    private readonly MagickImageProcessor _processor = new();

    public MagickImageProcessorOrientationTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public async Task Process_AppliesExifOrientation(int tag)
    {
        var source = WriteStoredPhoto((Orientation)tag);

        var (result, output) = await ProcessAsync(source);

        Assert.Equal((Width, Height), (result.Width, result.Height));
        // No tag left behind that would make a viewer rotate it a second time.
        Assert.True(output.Orientation is Orientation.TopLeft or Orientation.Undefined, $"tag {output.Orientation}");
        AssertQuadrants(output, TopLeft, TopRight, BottomLeft, BottomRight);
    }

    [Fact]
    public async Task Process_FlipsTheUprightPicture()
    {
        var source = WriteStoredPhoto(Orientation.RightTop);

        var (_, output) = await ProcessAsync(source, new FlipHorizontalOperation());

        AssertQuadrants(output, TopRight, TopLeft, BottomRight, BottomLeft);
    }

    [Fact]
    public async Task Process_CropsInUprightCoordinates()
    {
        var source = WriteStoredPhoto(Orientation.RightTop);

        var (result, output) = await ProcessAsync(
            source, new CropOperation(new PixelRect(Width / 2, 0, Width / 2, Height / 2)));

        Assert.Equal((Width / 2, Height / 2), (result.Width, result.Height));
        AssertQuadrants(output, TopRight, TopRight, TopRight, TopRight);
    }

    [Fact]
    public async Task Process_RelativeCropAfterRotation_CropsThePictureAsShown()
    {
        // Upright 80×40, turned clockwise to 40×80: blue | red on top, white | lime below.
        var source = WriteStoredPhoto(Orientation.RightTop);

        var (result, output) = await ProcessAsync(
            source, new RotateOperation(90), new RelativeCropOperation(new RelativeRect(0, 0, 1, 0.5)));

        Assert.Equal((Height, Width / 2), (result.Width, result.Height));
        AssertQuadrants(output, BottomLeft, TopLeft, BottomLeft, TopLeft);
    }

    /// <summary>
    /// Writes the upright picture the way a camera would: pixels transformed, plus the tag that undoes it.
    /// </summary>
    private string WriteStoredPhoto(Orientation tag)
    {
        using var image = new MagickImage(MagickColors.Black, Width, Height);
        new ImageMagick.Drawing.Drawables()
            .FillColor(TopLeft).Rectangle(0, 0, Width / 2 - 1, Height / 2 - 1)
            .FillColor(TopRight).Rectangle(Width / 2, 0, Width - 1, Height / 2 - 1)
            .FillColor(BottomLeft).Rectangle(0, Height / 2, Width / 2 - 1, Height - 1)
            .FillColor(BottomRight).Rectangle(Width / 2, Height / 2, Width - 1, Height - 1)
            .Draw(image);

        switch (tag)
        {
            case Orientation.TopRight: image.Flop(); break;
            case Orientation.BottomRight: image.Rotate(180); break;
            case Orientation.BottomLeft: image.Flip(); break;
            case Orientation.LeftTop: image.Transpose(); break;
            case Orientation.RightTop: image.Rotate(270); break;
            case Orientation.RightBottom: image.Transverse(); break;
            case Orientation.LeftBottom: image.Rotate(90); break;
        }

        var exif = new ExifProfile();
        exif.SetValue(ExifTag.Orientation, (ushort)tag);
        image.SetProfile(exif);
        image.Orientation = tag;
        image.Quality = 100;

        var path = Path.Combine(_folder, $"stored-{(int)tag}.jpg");
        image.Write(path);
        return path;
    }

    private async Task<(ProcessResult Result, MagickImage Output)> ProcessAsync(
        string source, params ImageOperation[] operations)
    {
        // PNG output: lossless to inspect, and a different format so the processor can't just copy the file.
        var destination = Path.Combine(_folder, $"out-{Guid.NewGuid():N}.png");
        var result = await _processor.ProcessAsync(
            new ProcessRequest(source, destination, operations, MaxWidth: null, MaxHeight: null));

        return (result, new MagickImage(destination));
    }

    /// <summary>Checks the colour at the centre of each quadrant (JPEG blurs the edges).</summary>
    private static void AssertQuadrants(
        MagickImage image, MagickColor topLeft, MagickColor topRight, MagickColor bottomLeft, MagickColor bottomRight)
    {
        using (image)
        {
            int w = (int)image.Width, h = (int)image.Height;
            using var pixels = image.GetPixels();

            AssertColor(topLeft, pixels.GetPixel(w / 4, h / 4).ToColor()!, "top-left");
            AssertColor(topRight, pixels.GetPixel(w * 3 / 4, h / 4).ToColor()!, "top-right");
            AssertColor(bottomLeft, pixels.GetPixel(w / 4, h * 3 / 4).ToColor()!, "bottom-left");
            AssertColor(bottomRight, pixels.GetPixel(w * 3 / 4, h * 3 / 4).ToColor()!, "bottom-right");
        }
    }

    private static void AssertColor(MagickColor expected, IMagickColor<byte> actual, string where)
    {
        const int tolerance = 40;
        bool close = Math.Abs(expected.R - actual.R) <= tolerance
            && Math.Abs(expected.G - actual.G) <= tolerance
            && Math.Abs(expected.B - actual.B) <= tolerance;

        Assert.True(close, $"{where}: expected {expected}, got {actual}");
    }
}
