using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using FitToList.Desktop.ViewModels;
using FitToList.Desktop.Views;
using Microsoft.Win32;

namespace FitToList.Desktop.Services;

public sealed class DialogService : IDialogService
{
    /// <summary>The window in use: a message from within a dialog must belong to that dialog.</summary>
    private static Window? Owner =>
        Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;

    public string? PickFolder(string? currentFolder, string title = "Choose a folder of photos")
    {
        var dialog = new OpenFolderDialog { Title = title };
        if (!string.IsNullOrWhiteSpace(currentFolder))
        {
            // Start in the parent, where the current folder and its neighbours are listed.
            // A drive root has no parent, so start in the root itself.
            var current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(currentFolder));
            var start = Path.GetDirectoryName(current) ?? current;
            if (Directory.Exists(start))
            {
                dialog.InitialDirectory = start;
            }
        }

        return dialog.ShowDialog(Owner) == true ? dialog.FolderName : null;
    }

    public bool EditSettings(SettingsViewModel settings) => ShowModal(new SettingsWindow(settings));

    public bool EditSave(SaveViewModel save) => ShowModal(new SaveWindow(save));

    public void RunBatch(BatchViewModel batch) => ShowModal(new BatchWindow(batch));

    public void ShowFolder(string folder) => Start(new ProcessStartInfo(folder) { UseShellExecute = true }, folder);

    public void OpenPicture(string path) => Start(new ProcessStartInfo(path) { UseShellExecute = true }, path);

    public void ShowInFolder(string path)
    {
        // Explorer would open some other folder without saying why.
        if (!File.Exists(path))
        {
            ShowError("Could not find the picture", $"{path}\n\nIt may have been moved, renamed or deleted.");
            return;
        }

        Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\""), path);
    }

    private void Start(ProcessStartInfo start, string path)
    {
        try
        {
            Process.Start(start)?.Dispose();
        }
        catch (Win32Exception ex)
        {
            ShowError("Could not open it", $"{path}\n\n{ex.Message}");
        }
    }

    private static bool ShowModal(Window window)
    {
        if (Owner is { IsVisible: true } owner)
        {
            window.Owner = owner;
        }

        return window.ShowDialog() == true;
    }

    public bool Confirm(string title, string message) =>
        Show(message, title, MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK;

    public void ShowInfo(string title, string message) =>
        Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowError(string title, string message) =>
        Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);

    private static MessageBoxResult Show(string message, string title, MessageBoxButton buttons, MessageBoxImage icon) =>
        Owner is { } owner
            ? MessageBox.Show(owner, message, title, buttons, icon)
            : MessageBox.Show(message, title, buttons, icon);
}
