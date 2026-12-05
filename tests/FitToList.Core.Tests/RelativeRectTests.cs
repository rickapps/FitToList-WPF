using FitToList.Core.Imaging;

namespace FitToList.Core.Tests;

public sealed class RelativeRectTests
{
    [Fact]
    public void ToPixels_ScalesToThePicture()
    {
        Assert.Equal(new PixelRect(100, 50, 400, 150), new RelativeRect(0.1, 0.1, 0.4, 0.3).ToPixels(1000, 500));
    }

    [Fact]
    public void ToPixels_WholePicture()
    {
        Assert.Equal(new PixelRect(0, 0, 4032, 3024), new RelativeRect(0, 0, 1, 1).ToPixels(4032, 3024));
    }

    [Fact]
    public void ToPixels_RoundsEdgesNotSizes_SoAdjacentAreasDoNotOverlap()
    {
        // Edges at 1/3 and 2/3 of 100 px land on 33 and 67.
        Assert.Equal(new PixelRect(33, 0, 34, 10), new RelativeRect(1.0 / 3, 0, 1.0 / 3, 1).ToPixels(100, 10));
    }

    [Fact]
    public void ToPixels_KeepsTheAreaInsideThePicture()
    {
        Assert.Equal(new PixelRect(80, 0, 20, 10), new RelativeRect(0.8, -0.5, 0.6, 2).ToPixels(100, 10));
    }

    [Fact]
    public void ToPixels_IsAtLeastOnePixel()
    {
        Assert.Equal(new PixelRect(99, 9, 1, 1), new RelativeRect(1, 1, 0, 0).ToPixels(100, 10));
    }
}
