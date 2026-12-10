using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitToList.Core.Settings;
using FitToList.Core.Units;

namespace FitToList.Desktop.ViewModels;

/// <summary>
/// The Settings dialog: the maximum size and the units it is shown in. (Where pictures are saved and what
/// they are for is asked by the save dialog.) Sizes are kept in pixels; the text boxes show them in the
/// chosen units, so switching units back and forth doesn't change the size by rounding.
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly AppSettings _original;
    private int _widthPixels;
    private int _heightPixels;
    private bool _updatingText;

    public SettingsViewModel(AppSettings settings)
    {
        _original = settings;
        _widthPixels = settings.MaxWidth;
        _heightPixels = settings.MaxHeight;
        _units = settings.Units;
        RefreshSizeText();
    }

    public IReadOnlyList<Choice<MeasurementUnit>> UnitChoices { get; } =
    [
        new(MeasurementUnit.Pixels, "pixels"),
        new(MeasurementUnit.Inches, "inches"),
        new(MeasurementUnit.Centimeters, "centimeters"),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeNote))]
    private MeasurementUnit _units;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error))]
    [NotifyPropertyChangedFor(nameof(SizeNote))]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    private string _maxWidthText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error))]
    [NotifyPropertyChangedFor(nameof(SizeNote))]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    private string _maxHeightText = "";

    public string SizeNote
    {
        get
        {
            var swap = Error is null ? SizeText.SwapNote(_widthPixels, _heightPixels, Units) : "";
            return Units == MeasurementUnit.Pixels
                ? swap
                : (swap + "\nInches and centimeters are converted at 96 pixels per inch, the usual size on screen.").TrimStart();
        }
    }

    /// <summary>Why the settings can't be accepted yet, or null if they can.</summary>
    public string? Error
    {
        get
        {
            if (_widthPixels == 0 || _heightPixels == 0)
            {
                return "Enter the maximum width and height as numbers.";
            }

            if (OutOfRange(_widthPixels) || OutOfRange(_heightPixels))
            {
                var min = UnitConverter.ToDisplay(AppSettings.MinSizeLimit, Units);
                var max = UnitConverter.ToDisplay(AppSettings.MaxSizeLimit, Units);
                return $"The maximum width and height must be between {min:0.#} and {max:0.#} {Units.ToString().ToLowerInvariant()}.";
            }

            return null;
        }
    }

    private static bool OutOfRange(int pixels) =>
        pixels is < AppSettings.MinSizeLimit or > AppSettings.MaxSizeLimit;

    partial void OnUnitsChanged(MeasurementUnit value) => RefreshSizeText();

    partial void OnMaxWidthTextChanged(string value)
    {
        if (!_updatingText)
        {
            _widthPixels = ParsePixels(value);
        }
    }

    partial void OnMaxHeightTextChanged(string value)
    {
        if (!_updatingText)
        {
            _heightPixels = ParsePixels(value);
        }
    }

    /// <returns>The size in pixels, or 0 if the text isn't a positive number.</returns>
    private int ParsePixels(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value) && value > 0
            ? UnitConverter.ToWholePixels(value, Units)
            : 0;

    private void RefreshSizeText()
    {
        _updatingText = true;
        try
        {
            MaxWidthText = FormatSize(_widthPixels);
            MaxHeightText = FormatSize(_heightPixels);
        }
        finally
        {
            _updatingText = false;
        }
    }

    private string FormatSize(int pixels) => pixels == 0
        ? ""
        : SizeText.Number(pixels, Units);

    [RelayCommand]
    private void RestoreDefaults()
    {
        var defaults = new AppSettings();
        _widthPixels = defaults.MaxWidth;
        _heightPixels = defaults.MaxHeight;
        Units = defaults.Units;
        RefreshSizeText();
    }

    private bool CanAccept() => Error is null;

    /// <summary>Closes the dialog with OK; the view handles <see cref="Accepted"/>.</summary>
    [RelayCommand(CanExecute = nameof(CanAccept))]
    private void Accept() => Accepted?.Invoke(this, EventArgs.Empty);

    public event EventHandler? Accepted;

    /// <summary>The settings as edited.</summary>
    public AppSettings ToSettings() => _original with
    {
        MaxWidth = _widthPixels,
        MaxHeight = _heightPixels,
        Units = Units,
    };
}
