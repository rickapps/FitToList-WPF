using FitToList.Core.Settings;

namespace FitToList.Core.Tests;

public class JpegQualityLevelsTests
{
    [Theory]
    [InlineData(1, JpegQualityLevels.Smallest)]
    [InlineData(60, JpegQualityLevels.Smallest)]
    [InlineData(70, JpegQualityLevels.Smaller)]
    [InlineData(80, JpegQualityLevels.Balanced)] // halfway: the higher level
    [InlineData(85, JpegQualityLevels.Balanced)]
    [InlineData(92, JpegQualityLevels.Best)]
    [InlineData(100, JpegQualityLevels.Best)]
    public void Nearest_RoundsToAnOfferedLevel(int quality, int expected) =>
        Assert.Equal(expected, JpegQualityLevels.Nearest(quality));

    [Fact]
    public void Default_IsOneOfTheLevels() =>
        Assert.Contains(new AppSettings().JpegQuality, JpegQualityLevels.All);
}
