using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitToList.Core.Settings;
using FitToList.Core.Units;
using FitToList.Desktop.Services;

namespace FitToList.Desktop.ViewModels;

/// <summary>
/// The Settings dialog (the legacy app's "Processing Details"): where copies are saved, the maximum
/// size, the units it is shown in, and JPEG quality. Sizes are kept in pixels; the text boxes show
/// them in the chosen units, so switching units back and forth doesn't change the size by rounding.
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly AppSettings _original;
    private readonly IDialogService _dialogs;
    private int _widthPixels;
    private int _heightPixels;
    private bool _updatingText;

    public SettingsViewModel(AppSettings settings, IDialogService dialogs)
    {
        _original = settings;
        _dialogs = dialogs;
        _widthPixels = settings.MaxWidth;
        _heightPixels = settings.MaxHeight;
        _outputFolderKind = settings.OutputFolderKind;
        _customOutputFolder = settings.CustomOutputFolder;
        _reduceImages = settings.ReduceImages;
        _jpegQuality = JpegQualityLevels.Nearest(settings.JpegQuality);
        _units = settings.Units;
        RefreshSizeText();
    }

    public IReadOnlyList<Choice<OutputFolderKind>> OutputFolderChoices { get; } =
    [
        new(OutputFolderKind.Desktop, "\"FitToList Photos\" folder on the desktop"),
        new(OutputFolderKind.ProcessedSubfolder, "\"Processed\" folder inside the photos' folder"),
        new(OutputFolderKind.Custom, "A folder I choose"),
    ];

    public IReadOnlyList<Choice<int>> JpegQualityChoices { get; } =
    [
        new(JpegQualityLevels.Smallest, "Smallest files: for email and text messages"),
        new(JpegQualityLevels.Smaller, "Smaller files"),
        new(JpegQualityLevels.Balanced, "Balanced: suits most listings"),
        new(JpegQualityLevels.Best, "Best quality: larger files"),
    ];

    public IReadOnlyList<Choice<MeasurementUnit>> UnitChoices { get; } =
    [
        new(MeasurementUnit.Pixels, "pixels"),
        new(MeasurementUnit.Inches, "inches"),
        new(MeasurementUnit.Centimeters, "centimeters"),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomFolder))]
    [NotifyPropertyChangedFor(nameof(ShowFallbackNote))]
    [NotifyPropertyChangedFor(nameof(Error))]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    private OutputFolderKind _outputFolderKind;

    public bool IsCustomFolder => OutputFolderKind == OutputFolderKind.Custom;

    /// <summary>
    /// Whether to explain the fallback to the desktop folder for a folder that can't be written to.
    /// Not needed when the desktop folder is already the choice.
    /// </summary>
    public bool ShowFallbackNote => OutputFolderKind != OutputFolderKind.Desktop;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error))]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    private string? _customOutputFolder;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error))]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    private bool _reduceImages;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeNote))]
    private MeasurementUnit _units;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error))]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    private string _maxWidthText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error))]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    private string _maxHeightText = "";

    [ObservableProperty]
    private int _jpegQuality;

    public string SizeNote => Units == MeasurementUnit.Pixels
        ? SizeNoteBase
        : SizeNoteBase + "\nInches and centimeters are converted at 96 pixels per inch, the usual size on screen.";

    private const string SizeNoteBase = "Either way round: 800 × 600 also allows a 600 × 800 portrait photo.";

    /// <summary>Why the settings can't be accepted yet, or null if they can.</summary>
    public string? Error
    {
        get
        {
            if (IsCustomFolder && string.IsNullOrWhiteSpace(CustomOutputFolder))
            {
                return "Choose a folder for the processed photos.";
            }

            if (!ReduceImages)
            {
                return null;
            }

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
        : UnitConverter.ToDisplay(pixels, Units).ToString("0.#", CultureInfo.CurrentCulture);

    [RelayCommand]
    private void Browse()
    {
        if (_dialogs.PickFolder(CustomOutputFolder, "Choose a folder for processed photos") is { } folder)
        {
            CustomOutputFolder = folder;
            OutputFolderKind = OutputFolderKind.Custom;
        }
    }

    [RelayCommand]
    private void RestoreDefaults()
    {
        var defaults = new AppSettings();
        OutputFolderKind = defaults.OutputFolderKind;
        ReduceImages = defaults.ReduceImages;
        JpegQuality = defaults.JpegQuality;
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

    /// <summary>The settings as edited. A size left invalid while reducing is off keeps its old value.</summary>
    public AppSettings ToSettings() => _original with
    {
        OutputFolderKind = OutputFolderKind,
        CustomOutputFolder = string.IsNullOrWhiteSpace(CustomOutputFolder) ? null : CustomOutputFolder,
        ReduceImages = ReduceImages,
        MaxWidth = OutOfRange(_widthPixels) ? _original.MaxWidth : _widthPixels,
        MaxHeight = OutOfRange(_heightPixels) ? _original.MaxHeight : _heightPixels,
        Units = Units,
        JpegQuality = JpegQuality,
    };
}

/// <summary>An option for a ComboBox: the value and the text shown for it.</summary>
public sealed record Choice<T>(T Value, string Text)
{
    /// <summary>Read by screen readers and UI Automation.</summary>
    public override string ToString() => Text;
}
