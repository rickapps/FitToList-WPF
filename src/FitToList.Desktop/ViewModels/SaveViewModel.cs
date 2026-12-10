using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitToList.Core.Files;
using FitToList.Core.Imaging;
using FitToList.Core.Settings;
using FitToList.Desktop.Services;

namespace FitToList.Desktop.ViewModels;

/// <summary>The choices in the save dialog's "Save in" list.</summary>
public enum SaveLocation
{
    Desktop,
    ProcessedSubfolder,

    /// <summary>The folder the user picked last time, listed by its path.</summary>
    LastChosen,

    /// <summary>Shows the folder box and Browse button.</summary>
    Choose,
}

/// <summary>
/// The dialog shown before a picture is saved (the legacy app's "Save Picture" / "Save Cropped Area"):
/// what it is for, its name, where it goes and whether to move on afterwards.
/// </summary>
public partial class SaveViewModel : ObservableObject
{
    private readonly AppSettings _original;
    private readonly string _sourceFolder;
    private readonly string _defaultName;
    private readonly int _width;
    private readonly int _height;
    private readonly OutputFolderResolver _folders;
    private readonly IDialogService _dialogs;
    private string _suggestedName;
    private string? _unusableFolder;

    /// <param name="width">Width of the picture to be saved, after rotation and cropping but before reducing.</param>
    /// <param name="height">See <paramref name="width"/>.</param>
    /// <param name="useForFolder">Whether "use these settings for the rest of this folder" is already on.</param>
    public SaveViewModel(
        AppSettings settings,
        string sourcePath,
        int width,
        int height,
        bool isCropped,
        bool useForFolder,
        OutputFolderResolver folders,
        IDialogService dialogs)
    {
        _original = settings;
        _sourceFolder = Path.GetDirectoryName(sourcePath)!;
        _defaultName = PhotoFolder.OutputFileName(sourcePath);
        _width = width;
        _height = height;
        _folders = folders;
        _dialogs = dialogs;

        Title = isCropped ? "Save Cropped Picture" : "Save Picture";
        _purpose = settings.Purpose;
        _goToNextPicture = settings.GoToNextPicture;
        _useForFolder = useForFolder;

        bool hasLastChosen = !string.IsNullOrWhiteSpace(settings.CustomOutputFolder);
        var locations = new List<Choice<SaveLocation>>
        {
            new(SaveLocation.Desktop, "\"FitToList Photos\" folder on the desktop"),
            new(SaveLocation.ProcessedSubfolder, "\"Processed\" folder inside the photos' folder"),
        };
        if (hasLastChosen)
        {
            locations.Add(new(SaveLocation.LastChosen, settings.CustomOutputFolder!));
        }

        locations.Add(new(SaveLocation.Choose, "A folder I choose"));
        LocationChoices = locations;

        _location = settings.OutputFolderKind switch
        {
            OutputFolderKind.ProcessedSubfolder => SaveLocation.ProcessedSubfolder,
            OutputFolderKind.Custom when hasLastChosen => SaveLocation.LastChosen,
            _ => SaveLocation.Desktop,
        };

        // A new folder is probably near the last one, so start from there rather than an empty box.
        _chosenFolder = hasLastChosen ? settings.CustomOutputFolder! : folders.Preferred(settings, _sourceFolder);

        _suggestedName = SuggestName();
        _name = _suggestedName;
    }

    public string Title { get; }

    public IReadOnlyList<Choice<PicturePurpose>> PurposeOptions => PurposeChoices.All;

    public IReadOnlyList<Choice<SaveLocation>> LocationChoices { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeNote))]
    private PicturePurpose _purpose;

    /// <summary>What will happen to the picture's size.</summary>
    public string SizeNote
    {
        get
        {
            if (Purpose.KeepsFullSize())
            {
                return $"Will be kept at full size, {_width} × {_height}.";
            }

            var (width, height) = ResizeCalculator.FitWithin(_width, _height, _original.MaxWidth, _original.MaxHeight);
            return (width, height) == (_width, _height)
                ? $"Already small enough. Will stay at {_width} × {_height}."
                : $"Will be reduced from {_width} × {_height} to {width} × {height}.";
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameNote))]
    [NotifyPropertyChangedFor(nameof(Error))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _name;

    /// <summary>Why the suggested name isn't simply the original's, or null.</summary>
    public string? NameNote => Name == _suggestedName && _suggestedName != _defaultName
        ? $"There is already a picture named {_defaultName} in this folder, so this one gets a new name."
        : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChoosingFolder))]
    private SaveLocation _location;

    public bool IsChoosingFolder => Location == SaveLocation.Choose;

    [ObservableProperty]
    private string _chosenFolder;

    [ObservableProperty]
    private bool _goToNextPicture;

    [ObservableProperty]
    private bool _useForFolder;

    partial void OnLocationChanged(SaveLocation value) => FolderChanged();

    partial void OnChosenFolderChanged(string value) => FolderChanged();

    private void FolderChanged()
    {
        // Which names are free depends on the folder. Leave a name the user typed alone.
        bool wasSuggested = Name == _suggestedName;
        _suggestedName = SuggestName();
        if (wasSuggested)
        {
            Name = _suggestedName;
        }

        OnPropertyChanged(nameof(NameNote));
        RefreshError();
    }

    private void RefreshError()
    {
        OnPropertyChanged(nameof(Error));
        SaveCommand.NotifyCanExecuteChanged();
    }

    private string SuggestName() =>
        OutputFolder is { } folder ? OutputFileNames.FirstFree(folder, _defaultName) : _defaultName;

    /// <summary>The folder to save in, or null while the folder box doesn't hold a full path.</summary>
    private string? OutputFolder
    {
        get
        {
            var folder = _folders.Preferred(ToSettings(), _sourceFolder);
            return Path.IsPathFullyQualified(folder) ? folder : null;
        }
    }

    /// <summary>Where the picture will be saved; only meaningful once the dialog is accepted.</summary>
    public string DestinationPath => Path.Combine(OutputFolder!, OutputFileNames.Complete(Name, _defaultName)!);

    /// <summary>Why the picture can't be saved yet, or null if it can.</summary>
    public string? Error
    {
        get
        {
            if ((IsChoosingFolder && string.IsNullOrWhiteSpace(ChosenFolder)) || OutputFolder is not { } folder)
            {
                return "Choose a folder to save the picture in.";
            }

            if (folder == _unusableFolder)
            {
                return "Pictures can't be saved in that folder. Choose another one.";
            }

            if (string.IsNullOrWhiteSpace(Name))
            {
                return "Enter a name for the picture.";
            }

            if (OutputFileNames.Complete(Name, _defaultName) is not { } name)
            {
                return "That name can't be used. Names can't contain \\ / : * ? \" < > or |";
            }

            // Anything already in the originals' folder may be an original, so never offer to replace it.
            return OutputFileNames.IsSameFolder(folder, _sourceFolder) && File.Exists(Path.Combine(folder, name))
                ? "Your original photos are in this folder, and there is already a picture with that name. Enter another name."
                : null;
        }
    }

    [RelayCommand]
    private void Browse()
    {
        if (_dialogs.PickFolder(ChosenFolder, "Choose a folder for saved pictures") is { } folder)
        {
            ChosenFolder = folder;
        }
    }

    private bool CanSave() => Error is null;

    /// <summary>Closes the dialog with Save; the view handles <see cref="Accepted"/>.</summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        var folder = OutputFolder!;
        if (!_folders.CanSaveTo(folder))
        {
            _unusableFolder = folder;
            RefreshError();
            return;
        }

        var path = DestinationPath;
        if (File.Exists(path) && !_dialogs.Confirm(
                "Replace picture?",
                $"There is already a picture named {Path.GetFileName(path)} in this folder.\n\nIf you continue, it will be replaced."))
        {
            return;
        }

        Accepted?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Accepted;

    /// <summary>The settings to remember for the next save.</summary>
    public AppSettings ToSettings()
    {
        var settings = _original with { Purpose = Purpose, GoToNextPicture = GoToNextPicture };
        return Location switch
        {
            SaveLocation.ProcessedSubfolder => settings with { OutputFolderKind = OutputFolderKind.ProcessedSubfolder },
            SaveLocation.LastChosen => settings with { OutputFolderKind = OutputFolderKind.Custom },
            SaveLocation.Choose => settings with
            {
                OutputFolderKind = OutputFolderKind.Custom,
                CustomOutputFolder = ChosenFolder.Trim(),
            },
            _ => settings with { OutputFolderKind = OutputFolderKind.Desktop },
        };
    }
}
