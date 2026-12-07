namespace FitToList.Desktop.Services;

/// <summary>Keeps view models free of UI calls so they stay testable.</summary>
public interface IDialogService
{
    /// <returns>The chosen folder, or null if cancelled.</returns>
    string? PickFolder(string? initialFolder, string title = "Choose a folder of photos");

    /// <summary>Shows the Settings dialog for <paramref name="settings"/>.</summary>
    /// <returns>True if the user pressed OK.</returns>
    bool EditSettings(ViewModels.SettingsViewModel settings);

    bool Confirm(string title, string message);

    void ShowInfo(string title, string message);

    void ShowError(string title, string message);
}
