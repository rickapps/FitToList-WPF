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
/// what it is for, its name, where it goes and whether to move on afterwards.
/// </summary>
public partial class SaveViewModel : ObservableObject
{
    private readonly AppSettings _original;
    private readonly string _defaultName;
    private readonly int _width;
    private readonly int _height;
    private readonly IDialogService _dialogs;
    private string _suggestedName;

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
        _defaultName = PhotoFolder.OutputFileName(sourcePath);
        _width = width;
        _height = height;
        _dialogs = dialogs;

        Title = isCropped ? "Save Cropped Picture" : "Save Picture";
        _purpose = settings.Purpose;
        _goToNextPicture = settings.GoToNextPicture;
        _useForFolder = useForFolder;

        SaveIn = new OutputFolderViewModel(settings, Path.GetDirectoryName(sourcePath)!, folders, dialogs);
        SaveIn.Changed += (_, _) => FolderChanged();

        _suggestedName = SuggestName();
        _name = _suggestedName;
    }

    public string Title { get; }

    public IReadOnlyList<Choice<PicturePurpose>> PurposeOptions => PurposeChoices.All;

    public OutputFolderViewModel SaveIn { get; }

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

    private string SuggestName() =>
        SaveIn.Folder is { } folder ? OutputFileNames.FirstFree(folder, _defaultName) : _defaultName;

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

            // Anything already in the originals' folder may be an original, so never offer to replace it.
            return SaveIn.IsSourceFolder && File.Exists(Path.Combine(SaveIn.Folder!, name))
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
                $"There is already a picture named {Path.GetFileName(path)} in this folder.\n\nIf you continue, it will be replaced."))
        {
            return;
        }

        Accepted?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Accepted;

    /// <summary>The settings to remember for the next save.</summary>
    public AppSettings ToSettings() =>
        SaveIn.ApplyTo(_original) with { Purpose = Purpose, GoToNextPicture = GoToNextPicture };
}
