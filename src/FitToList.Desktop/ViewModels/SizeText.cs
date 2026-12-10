using System.Globalization;
using FitToList.Core.Settings;
using FitToList.Core.Units;

namespace FitToList.Desktop.ViewModels;

/// <summary>Wording for the maximum size, shared by the Settings and batch dialogs.</summary>
public static class SizeText
{
    /// <summary>A length in the chosen units, e.g. "8.3".</summary>
    public static string Number(int pixels, MeasurementUnit units) =>
        UnitConverter.ToDisplay(pixels, units).ToString("0.#", CultureInfo.CurrentCulture);

    /// <summary>E.g. "800 × 600".</summary>
    public static string Size(int width, int height, MeasurementUnit units) =>
        $"{Number(width, units)} × {Number(height, units)}";

    /// <summary>Explains that the maximum size also applies turned on its side; empty for a square.</summary>
    public static string SwapNote(int width, int height, MeasurementUnit units) =>
        width == height
            ? ""
            : $"For {(width > height ? "upright" : "wide")} pictures, width and height are swapped: {Size(height, width, units)}.";
}
