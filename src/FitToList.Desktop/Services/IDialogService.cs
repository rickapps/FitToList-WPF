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

    bool Confirm(string title, string message);

    void ShowInfo(string title, string message);

    void ShowError(string title, string message);
}
