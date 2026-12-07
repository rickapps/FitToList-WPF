using FitToList.Core.Settings;

namespace FitToList.Core.Units;

/// <summary>Converts between the units shown in the UI and pixels.</summary>
public static class UnitConverter
{
    public const double CentimetersPerInch = 2.54;

    public static double ToPixels(double value, MeasurementUnit unit, double dpi = 96) => unit switch
    {
        MeasurementUnit.Pixels => value,
        MeasurementUnit.Inches => value * dpi,
        MeasurementUnit.Centimeters => value / CentimetersPerInch * dpi,
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, null),
    };

    public static double FromPixels(double pixels, MeasurementUnit unit, double dpi = 96) => unit switch
    {
        MeasurementUnit.Pixels => pixels,
        MeasurementUnit.Inches => pixels / dpi,
        MeasurementUnit.Centimeters => pixels / dpi * CentimetersPerInch,
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, null),
    };

    /// <summary>A size in whole pixels, rounded to the nearest pixel.</summary>
    public static int ToWholePixels(double value, MeasurementUnit unit, double dpi = 96) =>
        (int)Math.Round(ToPixels(value, unit, dpi), MidpointRounding.AwayFromZero);

    /// <summary>A pixel size as shown in the UI: whole pixels, or inches/centimeters to one decimal place.</summary>
    public static double ToDisplay(int pixels, MeasurementUnit unit, double dpi = 96) =>
        unit == MeasurementUnit.Pixels
            ? pixels
            : Math.Round(FromPixels(pixels, unit, dpi), 1, MidpointRounding.AwayFromZero);
}
