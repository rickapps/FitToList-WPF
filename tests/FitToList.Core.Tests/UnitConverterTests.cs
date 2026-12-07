using FitToList.Core.Settings;
using FitToList.Core.Units;

namespace FitToList.Core.Tests;

public class UnitConverterTests
{
    [Theory]
    [InlineData(800, MeasurementUnit.Pixels, 800)]
    [InlineData(960, MeasurementUnit.Inches, 10)]
    [InlineData(800, MeasurementUnit.Inches, 8.3)]
    [InlineData(800, MeasurementUnit.Centimeters, 21.2)]
    public void ToDisplay_RoundsInchesAndCentimetersToOneDecimal(int pixels, MeasurementUnit unit, double expected) =>
        Assert.Equal(expected, UnitConverter.ToDisplay(pixels, unit));

    [Theory]
    [InlineData(800, MeasurementUnit.Pixels, 800)]
    [InlineData(8.3, MeasurementUnit.Inches, 797)]
    [InlineData(2.54, MeasurementUnit.Centimeters, 96)]
    [InlineData(799.5, MeasurementUnit.Pixels, 800)]
    public void ToWholePixels_RoundsToNearestPixel(double value, MeasurementUnit unit, int expected) =>
        Assert.Equal(expected, UnitConverter.ToWholePixels(value, unit));

    [Fact]
    public void ToDisplay_UsesGivenDpi() =>
        Assert.Equal(2.0, UnitConverter.ToDisplay(600, MeasurementUnit.Inches, dpi: 300));
}
