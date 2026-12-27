using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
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
        PhotoLine = new PhotoLineViewModel(processor, copies, dialogs);
    }

    public ObservableCollection<PhotoItem> Photos { get; } = [];

    /// <summary>The line above the photo.</summary>
    public PhotoLineViewModel PhotoLine { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FolderName))]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    [NotifyPropertyChangedFor(nameof(HasFolder))]
    [NotifyPropertyChangedFor(nameof(HasNoFolder))]
    private string? _currentFolder;

    public string? FolderName => CurrentFolder is { } folder ? FolderText.Name(folder) : null;

    public string WindowTitle => FolderName is { } name ? $"Fit To List — {name}" : "Fit To List";

    /// <summary>E.g. "462 photos · 12 copies saved"; null while no folder is open.</summary>
    [ObservableProperty]
    private string? _photoCounts;

    /// <summary>E.g. "Photo 4 of 462"; null when there is no photo.</summary>
    public string? PositionText => CurrentPhoto is null ? null : $"Photo {CurrentIndex + 1} of {Photos.Count}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OutputFolderText))]
    [NotifyCanExecuteChangedFor(nameof(ChangeOutputFolderCommand))]
    private string? _outputFolder;

    /// <summary>E.g. "Desktop › FitToList Photos".</summary>
    public string? OutputFolderText => OutputFolder is { } folder ? FolderText.NameWithParent(folder) : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionText))]
    [NotifyPropertyChangedFor(nameof(Message))]
    [NotifyPropertyChangedFor(nameof(IsTipVisible))]
    [NotifyCanExecuteChangedFor(nameof(NextCommand))]
    [NotifyCanExecuteChangedFor(nameof(PreviousCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveOptionsCommand))]
    [NotifyCanExecuteChangedFor(nameof(ChangeCopyCommand))]
    private PhotoItem? _currentPhoto;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CropLabel))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveOptionsCommand))]
    [NotifyCanExecuteChangedFor(nameof(ChangeCopyCommand))]
    [NotifyCanExecuteChangedFor(nameof(RotateLeftCommand))]
    [NotifyCanExecuteChangedFor(nameof(RotateRightCommand))]
    [NotifyCanExecuteChangedFor(nameof(MirrorCommand))]
    [NotifyCanExecuteChangedFor(nameof(FlipCommand))]
    [NotifyCanExecuteChangedFor(nameof(StartOverCommand))]
    private ImageSource? _previewImage;

    // ---- Pending edits for the current photo, previewed via LayoutTransform ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CropLabel))]
    [NotifyCanExecuteChangedFor(nameof(StartOverCommand))]
    private double _rotationDegrees;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewScaleX))]
    [NotifyCanExecuteChangedFor(nameof(StartOverCommand))]
    private bool _isMirrored;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewScaleY))]
    [NotifyCanExecuteChangedFor(nameof(StartOverCommand))]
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
    [NotifyPropertyChangedFor(nameof(CropLabel))]
    [NotifyCanExecuteChangedFor(nameof(ClearCropCommand))]
    [NotifyCanExecuteChangedFor(nameof(StartOverCommand))]
    private Rect _cropSelection = Rect.Empty;

    /// <summary>Shown on the crop frame: its size in pixels of the full photo. Null for no crop.</summary>
    public string? CropLabel
    {
        get
        {
            if (CropArea() is null)
            {
                return null;
            }

            var (width, height) = EditedPixelSize();
            return $"Keeping {width} × {height} px";
        }
    }

    /// <summary>Pixel size of the picture after turning and cropping, before it is made smaller.</summary>
    private (int Width, int Height) EditedPixelSize()
    {
        var (width, height) = DisplayedPixelSize();
        if (CropArea() is not { } area)
        {
            return (width, height);
        }

        var pixels = area.ToPixels(width, height);
        return (pixels.Width, pixels.Height);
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
    [NotifyCanExecuteChangedFor(nameof(ChangeCopyCommand))]
    [NotifyCanExecuteChangedFor(nameof(BatchResizeCommand))]
    private bool _isBusy;

    // ---- The tip above the photo ----

    /// <summary>Shown with every photo until the user clicks "Got it".</summary>
    public bool IsTipVisible => _settings.ShowTip && CurrentPhoto is not null;

    [RelayCommand]
    private void DismissTip()
    {
        _settings = _settings with { ShowTip = false };
        _settingsStore.Save(_settings);
        OnPropertyChanged(nameof(IsTipVisible));
    }

    // ---- When there is no photo to show ----

    public bool HasFolder => CurrentFolder is not null;

    /// <summary>Shows the first-start screen instead of the photo list and photo.</summary>
    public bool HasNoFolder => !HasFolder;

    /// <summary>On the first-start screen: why the last folder wasn't opened, or null.</summary>
    [ObservableProperty]
    private string? _welcomeNotice;

    /// <summary>On the first-start screen: where copies will go and how big they will be.</summary>
    public string WelcomeCopiesText
    {
        get
        {
            var folder = _settings.OutputFolderKind == OutputFolderKind.ProcessedSubfolder
                ? $"a {OutputFolderResolver.ProcessedSubfolderName} folder inside your photos' folder"
                : FolderText.NameWithParent(_outputResolver.Preferred(_settings, sourceFolder: ""));
            var size = _settings.Purpose switch
            {
                PicturePurpose.Email => "sized for email",
                PicturePurpose.Best => "at full size",
                _ => "sized for the web",
            };
            return $"Copies go to {folder}, {size}.";
        }
    }

    /// <summary>Shown in place of the photo when a folder is open but no photo is; otherwise null.</summary>
    public PhotoAreaMessage? Message => (CurrentPhoto, CurrentFolder) switch
    {
        (not null, _) or (_, null) => null,
        _ when Photos.Count == 0 => new(
            $"There are no photos in {FolderName}",
            "Fit To List opens JPEG, HEIC (iPhone), PNG, WebP, TIFF, GIF and BMP photos.",
            "Open photos…",
            OpenFolderCommand),
        _ when AllDone() => new(
            "All done",
            $"Every photo in {FolderName} has a saved copy{ExceptText()}. To change one, click it in the list.",
            "Open another folder…",
            OpenFolderCommand),
        _ => ToDo().ToList() switch
        {
            [] => new("No photo is showing", "Click one in the list to open it.", "Open another folder…", OpenFolderCommand),
            [var photo] => new(
                "1 photo still to do",
                $"{photo.Name} doesn't have a saved copy yet.{NotCountedText()}",
                "Go to this photo",
                GoToFirstToDoCommand),
            var photos => new(
                $"{photos.Count} photos still to do",
                $"They have an empty circle beside them in the list.{NotCountedText()}",
                "Go to the first one",
                GoToFirstToDoCommand),
        },
    };

    /// <summary>The photos without a copy, leaving out any found to be damaged.</summary>
    private IEnumerable<PhotoItem> ToDo() => Photos.Where(p => !p.IsDone && !p.CannotOpen);

    /// <summary>Damaged photos have an empty circle too, so say why the number doesn't match the circles.</summary>
    private string NotCountedText()
    {
        var bad = Photos.Where(p => !p.IsDone && p.CannotOpen).ToList();
        return bad.Count switch
        {
            0 => "",
            1 => $" {bad[0].Name} isn't counted, because it can't be opened.",
            _ => $" {bad.Count} others aren't counted, because they can't be opened.",
        };
    }

    [RelayCommand]
    private void GoToFirstToDo() => CurrentPhoto = ToDo().FirstOrDefault() ?? CurrentPhoto;

    /// <summary>Whether every photo that can be opened has a copy.</summary>
    private bool AllDone() => Photos.Any(p => p.IsDone) && Photos.All(p => p.IsDone || p.CannotOpen);

    private string ExceptText()
    {
        var bad = Photos.Where(p => !p.IsDone).ToList();
        return bad.Count switch
        {
            0 => "",
            1 => $", except {bad[0].Name}, which can't be opened",
            _ => $", except {bad.Count} that can't be opened",
        };
    }

    /// <summary>Shows <see cref="Message"/> in place of the photo: all done, or how many are still to do.</summary>
    private void ShowMessage()
    {
        CurrentPhoto = null;
        OnPropertyChanged(nameof(Message));
    }

    // ---- Opening photos ----

    [RelayCommand]
    private void OpenFolder()
    {
        var start = CurrentFolder ?? _settings.SourceFolder
            ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (_dialogs.PickFolder(start) is { } folder)
        {
            LoadFolder(folder);
        }
    }

    /// <summary>Reopens the folder from the last run. If it can't be, the first-start screen says why.</summary>
    public void OpenLastFolder()
    {
        if (_settings.SourceFolder is not { } folder)
        {
            return; // first run
        }

        if (!Directory.Exists(folder))
        {
            WelcomeNotice = $"Couldn't find {FolderText.Name(folder)}. It may be on a drive that isn't plugged in.";
        }
        else if (!TryLoadFolder(folder))
        {
            WelcomeNotice = $"Couldn't open {FolderText.Name(folder)}. You may not have permission to see what's in it.";
        }
    }

    /// <summary>
    /// Looks again in a folder that had no photos, e.g. after the user has copied some in from the camera.
    /// Called when the window comes to the front.
    /// </summary>
    public void LookForNewPhotos()
    {
        if (CurrentFolder is { } folder && Photos.Count == 0)
        {
            TryLoadFolder(folder);
        }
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
            LoadFolder(Path.GetDirectoryName(fullPath)!, showAllDone: false);
            CurrentPhoto = Photos.FirstOrDefault(
                p => string.Equals(p.FullPath, fullPath, StringComparison.OrdinalIgnoreCase)) ?? CurrentPhoto;
        }
    }

    /// <param name="showAllDone">False when a particular photo was asked for.</param>
    private void LoadFolder(string folder, bool showAllDone = true)
    {
        if (!TryLoadFolder(folder, showAllDone))
        {
            _dialogs.ShowError(
                "Could not open the folder", $"{folder}\n\nYou may not have permission to see what's in it.");
        }
    }

    /// <returns>False if the folder can't be read; then whatever was open stays open.</returns>
    private bool TryLoadFolder(string folder, bool showAllDone = true)
    {
        folder = Path.GetFullPath(folder); // remembered for next time, so it can't stay relative
        IReadOnlyList<string> paths;
        try
        {
            paths = PhotoFolder.EnumerateImages(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        Photos.Clear();
        foreach (var path in paths)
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

        CurrentPhoto = Photos.FirstOrDefault();
        OnPropertyChanged(nameof(Message));
        RefreshDone(showAllDone);
        return true;
    }

    partial void OnCurrentPhotoChanged(PhotoItem? value)
    {
        ShowEditsFor(value);
        PreviewImage = null;
        if (value is null)
        {
            PhotoLine.Clear();
            return;
        }

        try
        {
            PreviewImage = PreviewLoader.Load(value.FullPath);
            value.CannotOpen = false;
        }
        catch (Exception)
        {
            value.CannotOpen = true;
            PhotoLine.ShowCannotOpen(value, CanGoNext() ? "Click Next to skip it." : "");
            return;
        }

        ShowPhotoLine();
    }

    /// <summary>Shows the photo in the line above it, looking again for a saved copy.</summary>
    private void ShowPhotoLine()
    {
        if (CurrentPhoto is { } photo && PreviewImage is System.Windows.Media.Imaging.BitmapSource bitmap)
        {
            PhotoLine.SetPhoto(photo, bitmap.PixelWidth, bitmap.PixelHeight);
            _linePhoto = photo;
            UpdatePhotoLine();
        }
    }

    /// <summary>The photo in the line; while another is being opened, changes to the edits aren't for this one.</summary>
    private PhotoItem? _linePhoto;

    private void UpdatePhotoLine()
    {
        if (CurrentPhoto is not { } photo || photo != _linePhoto || PreviewImage is null)
        {
            return;
        }

        var edits = CurrentEdits();
        var settings = _settings;
        var (width, height) = EditedPixelSize();
        PhotoLine.Update(
            edits,
            CopyRequest(photo, PhotoFolder.OutputFileName(photo.FullPath), edits),
            (estimate, failed) => CopyDescription.Describe(
                photo.Name, width, height, settings.Purpose, settings.MaxWidth, settings.MaxHeight, estimate, failed));
    }

    partial void OnRotationDegreesChanged(double value) => UpdatePhotoLine();

    partial void OnIsMirroredChanged(bool value) => UpdatePhotoLine();

    partial void OnIsFlippedChanged(bool value) => UpdatePhotoLine();

    partial void OnCropSelectionChanged(Rect value) => UpdatePhotoLine();

    private int _doneRefresh;

    /// <summary>
    /// Updates the Done icons and the counts. Looking for the copies is done in the background, as they may be
    /// on a slow or unplugged drive.
    /// </summary>
    /// <param name="showAllDone">If every photo turns out to be done, say so in place of the photo.</param>
    private async void RefreshDone(bool showAllDone = false)
    {
        int refresh = ++_doneRefresh;
        var showing = CurrentPhoto;
        var photos = Photos.ToList();
        PhotoCounts = CountText(photos.Count(p => p.IsDone));

        var (done, cannotOpen) = await Task.Run(() =>
        {
            var isDone = photos.Select(p => _copies.Find(p.FullPath)?.HasCopy == true).ToList();
            var rest = photos.Where((_, i) => !isDone[i]);

            // If only damaged photos are left, the folder is done.
            return (isDone, showAllDone && isDone.Contains(true) ? DamagedBeforeFirstGood(rest) : []);
        });
        if (refresh != _doneRefresh)
        {
            return; // a newer one is on its way
        }

        for (int i = 0; i < photos.Count; i++)
        {
            photos[i].IsDone = done[i];
        }

        foreach (var photo in cannotOpen)
        {
            photo.CannotOpen = true;
        }

        PhotoCounts = CountText(done.Count(d => d));
        OnPropertyChanged(nameof(Message)); // it may be showing how many are still to do

        // Unless the user has picked another photo in the meantime.
        if (showAllDone && AllDone() && CurrentPhoto == showing)
        {
            ShowMessage();
        }
    }

    /// <summary>Stops at the first photo that opens, so it is quick unless many are damaged.</summary>
    private static List<PhotoItem> DamagedBeforeFirstGood(IEnumerable<PhotoItem> photos) =>
        photos.TakeWhile(p => !CanOpen(p)).ToList();

    private static bool CanOpen(PhotoItem photo)
    {
        try
        {
            PreviewLoader.Load(photo.FullPath);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private string CountText(int copies)
    {
        var photos = Photos.Count == 1 ? "1 photo" : $"{Photos.Count} photos";
        return copies switch
        {
            0 => photos,
            1 => $"{photos} · 1 copy saved",
            _ => $"{photos} · {copies} copies saved",
        };
    }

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

    // ---- Navigation ----

    private int CurrentIndex => CurrentPhoto is null ? -1 : Photos.IndexOf(CurrentPhoto);

    private bool CanGoNext() => CurrentIndex >= 0 && CurrentIndex < Photos.Count - 1;

    private bool CanGoPrevious() => CurrentIndex > 0;

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void Next() => CurrentPhoto = Photos[CurrentIndex + 1];

    [RelayCommand(CanExecute = nameof(CanGoPrevious))]
    private void Previous() => CurrentPhoto = Photos[CurrentIndex - 1];

    // ---- Edits ----

    private bool CanEdit() => PreviewImage is not null;

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void RotateLeft() => RotationDegrees = (RotationDegrees + 270) % 360;

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void RotateRight() => RotationDegrees = (RotationDegrees + 90) % 360;

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void Mirror() => IsMirrored = !IsMirrored;

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void Flip() => IsFlipped = !IsFlipped;

    private bool CanStartOver() =>
        CanEdit() && (RotationDegrees != 0 || IsMirrored || IsFlipped || !CropSelection.IsEmpty);

    /// <summary>Undoes everything done to this photo, the crop included.</summary>
    [RelayCommand(CanExecute = nameof(CanStartOver))]
    private void StartOver()
    {
        ResetEdits();
        CropSelection = Rect.Empty;
    }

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
        var request = CopyRequest(photo, destination, edits);
        var originalStamp = FileStamp.Of(photo.FullPath);
        IsBusy = true;
        try
        {
            await _processor.ProcessAsync(request);
            _copies.Add(photo.FullPath, originalStamp, destination, edits);
            _copies.Save();
            photo.IsDone = true;
            RefreshDone();
            ShowSavedMessage($"Saved as {Path.GetFileName(destination)}");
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
        if (_settings.GoToNextPicture && CurrentPhoto == photo)
        {
            await GoToNextToDoAsync();
        }
        else
        {
            ShowPhotoLine(); // the copy now exists, or the quality may have been changed
        }
    }

    /// <summary>
    /// After a save, goes to the next photo without a copy. If there are none further down the list, says that
    /// everything is done or how many were skipped.
    /// </summary>
    private async Task GoToNextToDoAsync()
    {
        if (NextToDo() is { } next)
        {
            CurrentPhoto = next;
            if (!next.CannotOpen)
            {
                return;
            }
        }

        // At the end of the list, or at a damaged photo that may be the last. Damaged photos aren't still to do,
        // so find out about the ones not looked at yet: those further down first, then any skipped earlier.
        var showing = CurrentPhoto;
        var unknown = ToDo().OrderBy(p => Photos.IndexOf(p) < CurrentIndex).ToList();
        foreach (var photo in await Task.Run(() => DamagedBeforeFirstGood(unknown)))
        {
            photo.CannotOpen = true;
        }

        // Unless the user has picked another photo in the meantime.
        if (CurrentPhoto == showing && NextToDo() is null)
        {
            ShowMessage();
        }
    }

    private PhotoItem? NextToDo() => ToDo().FirstOrDefault(p => Photos.IndexOf(p) > CurrentIndex);

    private ProcessRequest CopyRequest(PhotoItem photo, string destination, PhotoEdits edits)
    {
        bool fullSize = _settings.Purpose.KeepsFullSize();
        return new ProcessRequest(
            photo.FullPath,
            destination,
            edits.ToOperations(),
            fullSize ? null : _settings.MaxWidth,
            fullSize ? null : _settings.MaxHeight,
            _settings.Purpose.JpegQuality(),
            _settings.Purpose.AllowsRecompression());
    }

    /// <summary>Shows the save dialog and remembers its choices.</summary>
    /// <returns>Where to save, or null if cancelled.</returns>
    private string? AskHowToSave(PhotoItem photo)
    {
        var (width, height) = EditedPixelSize();
        var dialog = new SaveViewModel(
            _settings,
            photo.FullPath,
            _copies.FindReplaceableCopy(photo.FullPath),
            width,
            height,
            CropArea() is not null,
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
        await Task.Delay(TimeSpan.FromSeconds(4), timer.Token).ConfigureAwait(
            ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        if (!timer.IsCancellationRequested) // otherwise a newer message took its place
        {
            SavedMessage = null;
        }
    }

    private bool CanRunBatch() => Photos.Count > 0 && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRunBatch))]
    private void BatchResize()
    {
        var batch = new BatchViewModel(
            _settings, CurrentFolder!, Photos.Select(p => p.FullPath).ToList(), _batchProcessor, _outputResolver, _dialogs);
        _dialogs.RunBatch(batch);

        RefreshDone(showAllDone: true);
        _settings = batch.Settings;
        _settingsStore.Save(_settings);

        // "Without asking again" was for the folder chosen then, so ask again if the batch changed it.
        var folder = PreferredOutputFolder();
        if (folder != OutputFolder)
        {
            OutputFolder = folder;
            _saveWithoutAsking = false;
        }

        ShowPhotoLine();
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
        OnPropertyChanged(nameof(WelcomeCopiesText));
        UpdatePhotoLine();
    }

    private bool CanChangeCopy() => CanSave();

    /// <summary>The Change link above the photo: the maximum size, or for Best quality (which has none) the save options.</summary>
    [RelayCommand(CanExecute = nameof(CanChangeCopy))]
    private Task ChangeCopyAsync()
    {
        if (_settings.Purpose.KeepsFullSize())
        {
            return SaveOptionsAsync();
        }

        OpenSettings();
        return Task.CompletedTask;
    }

    private bool HasOutputFolder() => OutputFolder is not null;

    /// <summary>The Change link beside "Copies go to".</summary>
    [RelayCommand(CanExecute = nameof(HasOutputFolder))]
    private void ChangeOutputFolder()
    {
        if (_dialogs.PickFolder(OutputFolder, "Choose a folder for saved copies") is not { } folder)
        {
            return;
        }

        if (!_outputResolver.CanSaveTo(folder))
        {
            _dialogs.ShowError("Choose another folder", $"Pictures can't be saved in this folder:\n\n{folder}");
            return;
        }

        _settings = _settings with { OutputFolderKind = OutputFolderKind.Custom, CustomOutputFolder = folder };
        _settingsStore.Save(_settings);
        OutputFolder = PreferredOutputFolder();
    }

    /// <summary>The folder saves will go to, for display; doesn't create it.</summary>
    private string? PreferredOutputFolder() =>
        CurrentFolder is null ? null : _outputResolver.Preferred(_settings, CurrentFolder);
}

/// <summary>Shown in place of the photo.</summary>
/// <param name="Button">Text of the button.</param>
/// <param name="Command">What the button does.</param>
public sealed record PhotoAreaMessage(string Title, string Detail, string Button, ICommand Command);
