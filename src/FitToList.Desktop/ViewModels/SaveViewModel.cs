using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitToList.Core.Files;
using FitToList.Core.Imaging;
using FitToList.Core.Settings;
using FitToList.Desktop.Services;

namespace FitToList.Desktop.ViewModels;

/// <summary>
/// The dialog shown before a picture is saved (the legacy app's "Save Picture" / "Save Cropped Area"):
/// its name, where it goes and whether to move on afterwards.
/// </summary>
public partial class SaveViewModel : ObservableObject
{
    private readonly string _defaultName;
    private readonly string? _earlierCopy;
    private readonly int _width;
    private readonly int _height;
    private readonly IDialogService _dialogs;
    private string _suggestedName;

    /// <param name="earlierCopy">This photo's earlier copy, if it may be replaced; its name is then suggested.</param>
    /// <param name="width">Width of the picture to be saved, after rotation and cropping but before reducing.</param>
    /// <param name="height">See <paramref name="width"/>.</param>
    /// <param name="useForFolder">Whether "use these settings for the rest of this folder" is already on.</param>
    public SaveViewModel(
        AppSettings settings,
        string sourcePath,
        string? earlierCopy,
        int width,
        int height,
        bool isCropped,
        bool useForFolder,
        OutputFolderResolver folders,
        IDialogService dialogs)
    {
        Settings = settings;
        _defaultName = PhotoFolder.OutputFileName(sourcePath);
        _earlierCopy = earlierCopy;
        _width = width;
        _height = height;
        _dialogs = dialogs;

        Title = isCropped ? "Save Cropped Picture" : "Save Picture";
        _goToNextPicture = settings.GoToNextPicture;
        _useForFolder = useForFolder;

        SaveIn = new OutputFolderViewModel(settings, Path.GetDirectoryName(sourcePath)!, folders, dialogs);
        SaveIn.Changed += (_, _) => FolderChanged();

        _suggestedName = SuggestName();
        _name = _suggestedName;
    }

    public string Title { get; }

    /// <summary>Includes changes made with the Change link, which are kept even if the save is cancelled.</summary>
    public AppSettings Settings { get; private set; }

    public OutputFolderViewModel SaveIn { get; }

    [RelayCommand]
    private void ChangeSettings()
    {
        var editor = new SettingsViewModel(Settings);
        if (_dialogs.EditSettings(editor))
        {
            Settings = editor.ToSettings();
            OnPropertyChanged(nameof(QualityNote));
        }
    }

    /// <summary>What the picture is optimized for, and what will happen to its size.</summary>
    public string QualityNote => Settings.ImageQuality.KeepsFullSize()
        ? $"Optimized to show fine details. {SizeNote}"
        : $"Optimized for websites and email. {SizeNote}";

    private string SizeNote
    {
        get
        {
            if (Settings.ImageQuality.KeepsFullSize())
            {
                return $"Will be kept at full size, {_width} × {_height}.";
            }

            var (width, height) = ResizeCalculator.FitWithin(_width, _height, Settings.MaxWidth, Settings.MaxHeight);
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

    /// <summary>That an earlier copy will be replaced, or why the suggested name isn't simply the original's; or null.</summary>
    public string? NameNote => ReplacesEarlierCopy
        ? "This replaces the copy you saved earlier. To keep both, enter a different name."
        : Name == _suggestedName && _suggestedName != _defaultName
        ? $"There is already a picture named {_defaultName} in this folder, so this one gets a new name."
        : null;

    [ObservableProperty]
    private bool _goToNextPicture;

    [ObservableProperty]
    private bool _useForFolder;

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
        OnPropertyChanged(nameof(Error));
        SaveCommand.NotifyCanExecuteChanged();
    }

    private string SuggestName() => SaveIn.Folder switch
    {
        null => _defaultName,
        var folder when IsEarlierCopyIn(folder) => Path.GetFileName(_earlierCopy!),
        var folder => OutputFileNames.FirstFree(folder, _defaultName),
    };

    private bool IsEarlierCopyIn(string folder) =>
        _earlierCopy is not null && OutputFileNames.IsSameFolder(Path.GetDirectoryName(_earlierCopy)!, folder);

    /// <summary>Whether the folder and name are those of this photo's earlier copy.</summary>
    private bool ReplacesEarlierCopy =>
        SaveIn.Folder is { } folder
        && IsEarlierCopyIn(folder)
        && string.Equals(
            OutputFileNames.Complete(Name, _defaultName),
            Path.GetFileName(_earlierCopy),
            StringComparison.OrdinalIgnoreCase);

    /// <summary>Where the picture will be saved; only meaningful once the dialog is accepted.</summary>
    public string DestinationPath => Path.Combine(SaveIn.Folder!, OutputFileNames.Complete(Name, _defaultName)!);

    /// <summary>Why the picture can't be saved yet, or null if it can.</summary>
    public string? Error
    {
        get
        {
            if (SaveIn.Error is { } folderError)
            {
                return folderError;
            }

            if (string.IsNullOrWhiteSpace(Name))
            {
                return "Enter a name for the picture.";
            }

            if (OutputFileNames.Complete(Name, _defaultName) is not { } name)
            {
                return "That name can't be used. Names can't contain \\ / : * ? \" < > or |";
            }

            // Anything else already in the originals' folder may be an original, so never offer to replace it.
            return !ReplacesEarlierCopy && SaveIn.IsSourceFolder && File.Exists(Path.Combine(SaveIn.Folder!, name))
                ? "Your original photos are in this folder, and there is already a picture with that name. Enter another name."
                : null;
        }
    }

    private bool CanSave() => Error is null;

    /// <summary>Closes the dialog with Save; the view handles <see cref="Accepted"/>.</summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        if (!SaveIn.CheckUsable())
        {
            return;
        }

        var path = DestinationPath;
        if (File.Exists(path) && !_dialogs.Confirm(
                "Replace picture?",
                ReplacesEarlierCopy
                    ? $"You already saved a copy of this photo as {Path.GetFileName(path)}.\n\nIf you continue, it will be replaced. Your original is not changed."
                    : $"There is already a picture named {Path.GetFileName(path)} in this folder.\n\nIf you continue, it will be replaced."))
        {
            return;
        }

        Accepted?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Accepted;

    /// <summary>The settings to remember for the next save.</summary>
    public AppSettings ToSettings() =>
        SaveIn.ApplyTo(Settings) with { GoToNextPicture = GoToNextPicture };
}
