using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitToList.Core.Files;
using FitToList.Core.Settings;
using FitToList.Desktop.Services;

namespace FitToList.Desktop.ViewModels;

/// <summary>The choices in the "Save in" list.</summary>
public enum SaveLocation
{
    Desktop,
    ProcessedSubfolder,

    /// <summary>The folder the user picked last time, listed by its path.</summary>
    LastChosen,

    /// <summary>Shows the folder box and Browse button.</summary>
    Choose,
}

/// <summary>The "Save in" part of the save and batch dialogs (shown by OutputFolderPicker).</summary>
public partial class OutputFolderViewModel : ObservableObject
{
    private readonly AppSettings _original;
    private readonly string _sourceFolder;
    private readonly OutputFolderResolver _folders;
    private readonly IDialogService _dialogs;
    private string? _unusableFolder;

    /// <param name="sourceFolder">The folder of the originals.</param>
    public OutputFolderViewModel(
        AppSettings settings, string sourceFolder, OutputFolderResolver folders, IDialogService dialogs)
    {
        _original = settings;
        _sourceFolder = sourceFolder;
        _folders = folders;
        _dialogs = dialogs;

        bool hasLastChosen = !string.IsNullOrWhiteSpace(settings.CustomOutputFolder);
        var choices = new List<Choice<SaveLocation>>
        {
            new(SaveLocation.Desktop, "\"FitToList Photos\" folder on the desktop"),
            new(SaveLocation.ProcessedSubfolder, "\"Processed\" folder inside the photos' folder"),
        };
        if (hasLastChosen)
        {
            choices.Add(new(SaveLocation.LastChosen, settings.CustomOutputFolder!));
        }

        choices.Add(new(SaveLocation.Choose, "A folder I choose"));
        Choices = choices;

        _location = settings.OutputFolderKind switch
        {
            OutputFolderKind.ProcessedSubfolder => SaveLocation.ProcessedSubfolder,
            OutputFolderKind.Custom when hasLastChosen => SaveLocation.LastChosen,
            _ => SaveLocation.Desktop,
        };

        // A new folder is probably near the last one, so start from there rather than an empty box.
        _chosenFolder = hasLastChosen ? settings.CustomOutputFolder! : folders.Preferred(settings, sourceFolder);
    }

    public IReadOnlyList<Choice<SaveLocation>> Choices { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChoosingFolder))]
    private SaveLocation _location;

    public bool IsChoosingFolder => Location == SaveLocation.Choose;

    [ObservableProperty]
    private string _chosenFolder;

    partial void OnLocationChanged(SaveLocation value) => Changed?.Invoke(this, EventArgs.Empty);

    partial void OnChosenFolderChanged(string value) => Changed?.Invoke(this, EventArgs.Empty);

    /// <summary>The folder, or the error about it, has changed.</summary>
    public event EventHandler? Changed;

    /// <summary>The folder to save in, or null while the folder box doesn't hold a full path.</summary>
    public string? Folder
    {
        get
        {
            if (IsChoosingFolder && string.IsNullOrWhiteSpace(ChosenFolder))
            {
                return null;
            }

            var folder = _folders.Preferred(ApplyTo(_original), _sourceFolder);
            return Path.IsPathFullyQualified(folder) ? folder : null;
        }
    }

    /// <summary>Whether this is the folder the originals are in.</summary>
    public bool IsSourceFolder => Folder is { } folder && OutputFileNames.IsSameFolder(folder, _sourceFolder);

    /// <summary>Why this folder can't be used, or null.</summary>
    public string? Error => Folder switch
    {
        null => "Choose a folder to save in.",
        var folder when folder == _unusableFolder => "Pictures can't be saved in that folder. Choose another one.",
        _ => null,
    };

    /// <summary>
    /// Creates the folder if needed and tries it out. If it can't be used, <see cref="Error"/> says so
    /// until another folder is chosen.
    /// </summary>
    public bool CheckUsable()
    {
        if (Folder is not { } folder)
        {
            return false;
        }

        if (_folders.CanSaveTo(folder))
        {
            return true;
        }

        _unusableFolder = folder;
        Changed?.Invoke(this, EventArgs.Empty);
        return false;
    }

    [RelayCommand]
    private void Browse()
    {
        if (_dialogs.PickFolder(ChosenFolder, "Choose a folder for saved pictures") is { } folder)
        {
            ChosenFolder = folder;
        }
    }

    /// <summary><paramref name="settings"/> with this choice of folder.</summary>
    public AppSettings ApplyTo(AppSettings settings) => Location switch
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
