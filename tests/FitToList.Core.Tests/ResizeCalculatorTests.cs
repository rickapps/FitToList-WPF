using FitToList.Core.Imaging;

namespace FitToList.Core.Tests;

public class ResizeCalculatorTests
{
    [Theory]
    [InlineData(4000, 3000, 800, 600, 800, 600)]   // landscape, same aspect
    [InlineData(3000, 4000, 800, 600, 600, 800)]   // portrait uses the box turned sideways
    [InlineData(3000, 4000, 600, 800, 600, 800)]   // box orientation doesn't matter
    [InlineData(4000, 1000, 800, 600, 800, 200)]   // wide panorama limited by width
    [InlineData(1000, 1000, 800, 600, 600, 600)]   // square limited by the short side
    [InlineData(400, 300, 800, 600, 400, 300)]     // already small: unchanged
    public void FitWithin_FitsWithoutDistortion(
        int width, int height, int maxWidth, int maxHeight, int expectedWidth, int expectedHeight)
    {
        var result = ResizeCalculator.FitWithin(width, height, maxWidth, maxHeight);

        Assert.Equal((expectedWidth, expectedHeight), result);
    }

    [Fact]
    public void FitWithin_EnlargesOnlyWhenAllowed()
    {
        var result = ResizeCalculator.FitWithin(400, 300, 800, 600, allowEnlarge: true);

        Assert.Equal((800, 600), result);
    }

    [Fact]
    public void FitWithin_NeverReturnsZero()
    {
        var result = ResizeCalculator.FitWithin(10000, 1, 100, 100);

        Assert.Equal((100, 1), result);
    }

    [Fact]
    public void FitWithin_RejectsInvalidSizes()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ResizeCalculator.FitWithin(0, 100, 800, 600));
    }
}
