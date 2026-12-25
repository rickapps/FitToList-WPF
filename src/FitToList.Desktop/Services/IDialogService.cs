namespace FitToList.Desktop.Services;

/// <summary>Keeps view models free of UI calls so they stay testable.</summary>
public interface IDialogService
{
    /// <summary>Asks for a folder, starting in the parent of <paramref name="currentFolder"/>.</summary>
    /// <returns>The chosen folder, or null if cancelled.</returns>
    string? PickFolder(string? currentFolder, string title = "Choose a folder of photos");

    /// <summary>Shows the Settings dialog for <paramref name="settings"/>.</summary>
    /// <returns>True if the user pressed OK.</returns>
    bool EditSettings(ViewModels.SettingsViewModel settings);

    /// <summary>Shows the dialog that asks how to save a picture.</summary>
    /// <returns>True if the user pressed Save.</returns>
    bool EditSave(ViewModels.SaveViewModel save);

    /// <summary>Shows the batch dialog, which also runs the batch; returns when it is closed.</summary>
    void RunBatch(ViewModels.BatchViewModel batch);

    /// <summary>Opens a folder in File Explorer.</summary>
    void ShowFolder(string folder);

    /// <summary>Opens a picture in the user's usual photo viewer.</summary>
    void OpenPicture(string path);

    /// <summary>Opens a file's folder in File Explorer, with the file selected.</summary>
    void ShowInFolder(string path);

    bool Confirm(string title, string message);

    void ShowInfo(string title, string message);

    void ShowError(string title, string message);
}
