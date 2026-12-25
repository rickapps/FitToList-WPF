using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitToList.Core.Batch;
using FitToList.Core.Files;
using FitToList.Core.History;
using FitToList.Core.Imaging;
using FitToList.Core.Settings;
using FitToList.Desktop.Services;

namespace FitToList.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly SettingsStore _settingsStore;
    private readonly IImageProcessor _processor;
    private readonly OutputFolderResolver _outputResolver;
    private readonly BatchProcessor _batchProcessor;
    private readonly SavedCopiesStore _copies;
    private readonly IDialogService _dialogs;
    private AppSettings _settings;

    public MainViewModel(
        SettingsStore settingsStore,
        IImageProcessor processor,
        OutputFolderResolver outputResolver,
        BatchProcessor batchProcessor,
        SavedCopiesStore copies,
        IDialogService dialogs)
    {
        _settingsStore = settingsStore;
        _processor = processor;
        _outputResolver = outputResolver;
        _batchProcessor = batchProcessor;
        _copies = copies;
        _dialogs = dialogs;
        _settings = settingsStore.Load();
    }

    public ObservableCollection<PhotoItem> Photos { get; } = [];

    [ObservableProperty]
    private string? _currentFolder;

    [ObservableProperty]
    private string? _outputFolder;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextCommand))]
    [NotifyCanExecuteChangedFor(nameof(PreviousCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveOptionsCommand))]
    private PhotoItem? _currentPhoto;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CropSizeText))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveOptionsCommand))]
    private ImageSource? _previewImage;

    // ---- Pending edits for the current photo, previewed via LayoutTransform ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CropSizeText))]
    private double _rotationDegrees;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewScaleX))]
    private bool _isMirrored;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewScaleY))]
    private bool _isFlipped;

    public double PreviewScaleX => IsMirrored ? -1 : 1;

    public double PreviewScaleY => IsFlipped ? -1 : 1;

    /// <summary>
    /// The crop rectangle as fractions (0–1) of the picture as shown, i.e. after the pending flips and
    /// rotation; Rect.Empty for none. Unlike the other edits it is kept when moving to the next photo,
    /// so a run of similar photos can be cropped alike (as in the original app). A photo saved before
    /// shows its own crop instead.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CropSizeText))]
    [NotifyCanExecuteChangedFor(nameof(ClearCropCommand))]
    private Rect _cropSelection = Rect.Empty;

    /// <summary>Size of the crop in pixels of the full photo, for the status bar.</summary>
    public string CropSizeText
    {
        get
        {
            if (CropArea() is not { } area)
            {
                return "No crop";
            }

            var (width, height) = DisplayedPixelSize();
            var pixels = area.ToPixels(width, height);
            return $"Crop: {pixels.Width} × {pixels.Height}";
        }
    }

    private RelativeRect? CropArea() => CropSelection.IsEmpty || PreviewImage is null
        ? null
        : new RelativeRect(CropSelection.X, CropSelection.Y, CropSelection.Width, CropSelection.Height);

    /// <summary>Pixel size of the picture as shown: the upright photo, turned by the pending rotation.</summary>
    private (int Width, int Height) DisplayedPixelSize()
    {
        if (PreviewImage is not System.Windows.Media.Imaging.BitmapSource bitmap)
        {
            return (0, 0);
        }

        return RotationDegrees % 180 == 0
            ? (bitmap.PixelWidth, bitmap.PixelHeight)
            : (bitmap.PixelHeight, bitmap.PixelWidth);
    }

    private bool HasCrop() => !CropSelection.IsEmpty;

    [RelayCommand(CanExecute = nameof(HasCrop))]
    private void ClearCrop() => CropSelection = Rect.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveOptionsCommand))]
    [NotifyCanExecuteChangedFor(nameof(BatchResizeCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusText = "Open a folder of photos, or drag a photo onto this window.";

    // ---- Opening photos ----

    [RelayCommand]
    private void OpenFolder()
    {
        if (_dialogs.PickFolder(CurrentFolder ?? _settings.SourceFolder) is { } folder)
        {
            LoadFolder(folder);
        }
    }

    /// <summary>
    /// Reopens the folder from the last run. If it is gone, unreadable or has no photos, nothing is
    /// opened and the welcome message stays.
    /// </summary>
    public void OpenLastFolder()
    {
        var folder = _settings.SourceFolder;
        try
        {
            if (!Directory.Exists(folder) || PhotoFolder.EnumerateImages(folder).Count == 0)
            {
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        LoadFolder(folder);
    }

    /// <summary>Opens a folder, or a photo's folder with that photo selected.</summary>
    public void OpenPath(string path)
    {
        if (Directory.Exists(path))
        {
            LoadFolder(path);
        }
        else if (File.Exists(path))
        {
            var fullPath = Path.GetFullPath(path);
            LoadFolder(Path.GetDirectoryName(fullPath)!);
            CurrentPhoto = Photos.FirstOrDefault(
                p => string.Equals(p.FullPath, fullPath, StringComparison.OrdinalIgnoreCase)) ?? CurrentPhoto;
        }
    }

    private void LoadFolder(string folder)
    {
        folder = Path.GetFullPath(folder); // remembered for next time, so it can't stay relative
        Photos.Clear();
        foreach (var path in PhotoFolder.EnumerateImages(folder))
        {
            Photos.Add(new PhotoItem(path));
        }

        if (CurrentFolder is null || !OutputFileNames.IsSameFolder(CurrentFolder, folder))
        {
            _saveWithoutAsking = false;
        }

        CurrentFolder = folder;
        BatchResizeCommand.NotifyCanExecuteChanged();
        _settings = _settings with { SourceFolder = folder };
        _settingsStore.Save(_settings);
        OutputFolder = PreferredOutputFolder();

        _showingLoadError = false;
        StatusText = FolderSummary();
        CurrentPhoto = Photos.FirstOrDefault(); // replaces the summary if this photo can't be opened
    }

    partial void OnCurrentPhotoChanged(PhotoItem? value)
    {
        ShowEditsFor(value);
        PreviewImage = null;
        if (value is null)
        {
            return;
        }

        try
        {
            PreviewImage = PreviewLoader.Load(value.FullPath);

            // Don't leave the previous photo's load error showing. Other messages (e.g. "Saved ...")
            // are kept, since saving moves to the next photo right after setting them.
            if (_showingLoadError)
            {
                StatusText = FolderSummary();
                _showingLoadError = false;
            }
        }
        catch (Exception ex)
        {
            StatusText = $"Could not open {value.Name}: {ex.Message}";
            _showingLoadError = true;
        }
    }

    private bool _showingLoadError;

    /// <summary>The crop to use for photos that don't have their own.</summary>
    private Rect _carriedCrop = Rect.Empty;

    /// <summary>The crop the current photo was saved with (Rect.Empty for none), or null if it wasn't saved by hand.</summary>
    private Rect? _restoredCrop;

    /// <summary>Brings back the edits a photo was last saved with; otherwise starts afresh, keeping the crop.</summary>
    private void ShowEditsFor(PhotoItem? photo)
    {
        // Just looking at a photo saved before shouldn't change the crop used for the others.
        if (CropSelection != _restoredCrop)
        {
            _carriedCrop = CropSelection;
        }

        var edits = photo is null ? null : _copies.Find(photo.FullPath)?.Edits;
        if (edits is null)
        {
            ResetEdits();
            _restoredCrop = null;
            CropSelection = _carriedCrop;
            return;
        }

        IsMirrored = edits.IsMirrored;
        IsFlipped = edits.IsFlipped;
        RotationDegrees = edits.TurnDegrees + edits.StraightenDegrees;
        var crop = edits.Crop is { } c ? new Rect(c.X, c.Y, c.Width, c.Height) : Rect.Empty;
        _restoredCrop = crop;
        CropSelection = crop;
    }

    private string FolderSummary() => Photos.Count == 0
        ? $"No supported photos in {CurrentFolder}"
        : $"{Photos.Count} photos in {CurrentFolder}";

    // ---- Navigation ----

    private int CurrentIndex => CurrentPhoto is null ? -1 : Photos.IndexOf(CurrentPhoto);

    private bool CanGoNext() => CurrentIndex >= 0 && CurrentIndex < Photos.Count - 1;

    private bool CanGoPrevious() => CurrentIndex > 0;

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void Next() => CurrentPhoto = Photos[CurrentIndex + 1];

    [RelayCommand(CanExecute = nameof(CanGoPrevious))]
    private void Previous() => CurrentPhoto = Photos[CurrentIndex - 1];

    // ---- Edits ----

    [RelayCommand]
    private void RotateLeft() => RotationDegrees = (RotationDegrees + 270) % 360;

    [RelayCommand]
    private void RotateRight() => RotationDegrees = (RotationDegrees + 90) % 360;

    [RelayCommand]
    private void Mirror() => IsMirrored = !IsMirrored;

    [RelayCommand]
    private void Flip() => IsFlipped = !IsFlipped;

    [RelayCommand]
    private void ResetEdits()
    {
        RotationDegrees = 0;
        IsMirrored = false;
        IsFlipped = false;
    }

    /// <summary>The pending edits. <see cref="PhotoEdits.ToOperations"/> puts them in the preview's order.</summary>
    private PhotoEdits CurrentEdits() =>
        new(IsMirrored, IsFlipped, (int)RotationDegrees, StraightenDegrees: 0, CropArea());

    // ---- Saving ----

    // No preview means the photo failed to load, so saving it would only fail too.
    private bool CanSave() => CurrentPhoto is not null && PreviewImage is not null && !IsBusy;

    /// <summary>
    /// Whether the user asked to save the rest of this folder without the dialog. Lasts until another
    /// folder is opened; "Save options…" shows the dialog regardless.
    /// </summary>
    private bool _saveWithoutAsking;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private Task SaveAsync() => SaveCurrentAsync(ask: !_saveWithoutAsking);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private Task SaveOptionsAsync() => SaveCurrentAsync(ask: true);

    private async Task SaveCurrentAsync(bool ask)
    {
        var photo = CurrentPhoto!;
        if ((ask ? AskHowToSave(photo) : PathWithoutAsking(photo)) is not { } destination)
        {
            return;
        }

        var edits = CurrentEdits();
        bool fullSize = _settings.Purpose.KeepsFullSize();
        var request = new ProcessRequest(
            photo.FullPath,
            destination,
            edits.ToOperations(),
            fullSize ? null : _settings.MaxWidth,
            fullSize ? null : _settings.MaxHeight,
            _settings.Purpose.JpegQuality(),
            _settings.Purpose.AllowsRecompression());

        string saved;
        var originalStamp = FileStamp.Of(photo.FullPath);
        IsBusy = true;
        try
        {
            var result = await _processor.ProcessAsync(request);
            _copies.Add(photo.FullPath, originalStamp, destination, edits);
            _copies.Save();
            var name = Path.GetFileName(destination);
            saved = $"Saved {name} ({result.Width} × {result.Height}) to {Path.GetDirectoryName(destination)}";
            StatusText = saved;
            ShowSavedMessage($"Saved as {name}");
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("Could not save picture", $"{photo.Name}\n\n{ex.Message}");
            return;
        }
        finally
        {
            IsBusy = false;
        }

        // Don't skip a photo if the user already moved on during the save.
        if (_settings.GoToNextPicture && CurrentPhoto == photo && CanGoNext())
        {
            Next();

            // Keep the confirmation visible if the next photo can't be opened.
            if (_showingLoadError)
            {
                StatusText = $"{saved}. {StatusText}";
            }
        }
    }

    /// <summary>Shows the save dialog and remembers its choices.</summary>
    /// <returns>Where to save, or null if cancelled.</returns>
    private string? AskHowToSave(PhotoItem photo)
    {
        var (width, height) = DisplayedPixelSize();
        var crop = CropArea();
        if (crop is { } area)
        {
            var pixels = area.ToPixels(width, height);
            (width, height) = (pixels.Width, pixels.Height);
        }

        var dialog = new SaveViewModel(
            _settings,
            photo.FullPath,
            _copies.FindReplaceableCopy(photo.FullPath),
            width,
            height,
            crop is not null,
            _saveWithoutAsking,
            _outputResolver,
            _dialogs);
        if (!_dialogs.EditSave(dialog))
        {
            return null;
        }

        _settings = dialog.ToSettings();
        _settingsStore.Save(_settings);
        _saveWithoutAsking = dialog.UseForFolder;
        OutputFolder = PreferredOutputFolder();
        return dialog.DestinationPath;
    }

    /// <summary>
    /// Where to save without asking: over the photo's earlier copy if it is in the same folder,
    /// otherwise the photo's own name, numbered if it is taken.
    /// </summary>
    private string PathWithoutAsking(PhotoItem photo)
    {
        var folder = _outputResolver.Preferred(_settings, Path.GetDirectoryName(photo.FullPath)!);
        return _copies.FindReplaceableCopy(photo.FullPath) is { } earlier
            && OutputFileNames.IsSameFolder(Path.GetDirectoryName(earlier)!, folder)
                ? earlier
                : Path.Combine(folder, OutputFileNames.FirstFree(folder, PhotoFolder.OutputFileName(photo.FullPath)));
    }

    /// <summary>
    /// "Saved as ..." shown over the picture for a few seconds, since with no dialog and the same
    /// picture still showing it could look as if nothing happened. Null when there is none.
    /// </summary>
    [ObservableProperty]
    private string? _savedMessage;

    private CancellationTokenSource? _savedMessageTimer;

    private async void ShowSavedMessage(string message)
    {
        _savedMessageTimer?.Cancel();
        var timer = _savedMessageTimer = new CancellationTokenSource();
        SavedMessage = message;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4), timer.Token);
            SavedMessage = null;
        }
        catch (OperationCanceledException)
        {
            // A newer message took its place.
        }
    }

    private bool CanRunBatch() => Photos.Count > 0 && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRunBatch))]
    private void BatchResize()
    {
        var batch = new BatchViewModel(
            _settings, CurrentFolder!, Photos.Select(p => p.FullPath).ToList(), _batchProcessor, _outputResolver, _dialogs);
        _dialogs.RunBatch(batch);

        _settings = batch.Settings;
        _settingsStore.Save(_settings);

        // "Without asking again" was for the folder chosen then, so ask again if the batch changed it.
        var folder = PreferredOutputFolder();
        if (folder != OutputFolder)
        {
            OutputFolder = folder;
            _saveWithoutAsking = false;
        }

        if (batch.ResultText is { } result)
        {
            StatusText = result;
        }
    }

    // ---- Settings ----

    [RelayCommand]
    private void OpenSettings()
    {
        var editor = new SettingsViewModel(_settings);
        if (!_dialogs.EditSettings(editor))
        {
            return;
        }

        _settings = editor.ToSettings();
        _settingsStore.Save(_settings);
    }

    /// <summary>The folder saves will go to, for display; doesn't create it.</summary>
    private string? PreferredOutputFolder() =>
        CurrentFolder is null ? null : _outputResolver.Preferred(_settings, CurrentFolder);
}
