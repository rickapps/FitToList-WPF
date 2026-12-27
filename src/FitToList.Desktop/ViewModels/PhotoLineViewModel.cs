using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitToList.Core.Files;
using FitToList.Core.History;
using FitToList.Core.Imaging;
using FitToList.Desktop.Services;

namespace FitToList.Desktop.ViewModels;

/// <summary>
/// The line above the photo: what the original is, what the copy will be and why. Once a photo is saved,
/// and until its edits are changed, it shows the saved copy instead.
/// </summary>
public partial class PhotoLineViewModel(IImageProcessor processor, SavedCopiesStore copies, IDialogService dialogs)
    : ObservableObject
{
    /// <summary>How long to wait after an edit, so that dragging the crop doesn't start an estimate at every step.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(300);

    /// <summary>One estimate at a time: one under way can't be stopped at once, and big photos take a lot of memory.</summary>
    private readonly SemaphoreSlim _estimating = new(1);

    private CancellationTokenSource? _update;
    private SavedCopy? _saved;
    private string? _copyPath;

    /// <summary>False while no photo is showing.</summary>
    [ObservableProperty]
    private bool _isVisible;

    /// <summary>The photo can't be opened; <see cref="Name"/> and <see cref="Reason"/> say so.</summary>
    [ObservableProperty]
    private bool _isError;

    [ObservableProperty]
    private string? _name;

    /// <summary>E.g. "Original: 4032 × 3024 · 3.1 MB".</summary>
    [ObservableProperty]
    private string? _original;

    /// <summary>E.g. "Your copy: 800 × 600 · about 110 KB".</summary>
    [ObservableProperty]
    private string? _copy;

    /// <summary>The line below: why the copy is that size, or where it was saved.</summary>
    [ObservableProperty]
    private string? _reason;

    [ObservableProperty]
    private string? _warning;

    [ObservableProperty]
    private UploadSpeed _upload;

    /// <summary>Showing a copy that has been saved, with links to it instead of Change.</summary>
    [ObservableProperty]
    private bool _isSaved;

    public void Clear()
    {
        _update?.Cancel();
        IsVisible = false;
    }

    /// <param name="hint">What to do about it, or empty.</param>
    public void ShowCannotOpen(PhotoItem photo, string hint)
    {
        _update?.Cancel();
        Name = $"{photo.Name} can't be opened";
        Reason = (File.Exists(photo.FullPath)
            ? "It may be damaged, or it may not be a photo. "
            : "It is no longer in this folder. ") + hint;
        IsError = true;
        IsVisible = true;
    }

    /// <summary>Starts showing a photo, or looks again for its saved copy. Follow with <see cref="Update"/>.</summary>
    public void SetPhoto(PhotoItem photo, int width, int height)
    {
        _saved = copies.Find(photo.FullPath);
        Name = photo.Name;
        Original = $"Original: {width} × {height}"
            + (FileStamp.Of(photo.FullPath) is { } file ? $" · {CopyDescription.FileSize(file.Length)}" : "");
        IsError = false;
        IsVisible = true;
    }

    /// <summary>Shows what saving would give now.</summary>
    /// <param name="request">As for saving; its destination only needs the right extension.</param>
    /// <param name="describe">The wording, given the estimate and whether that failed.</param>
    public async void Update(PhotoEdits edits, ProcessRequest request, Func<CopyEstimate?, bool, CopyDescription> describe)
    {
        _update?.Cancel();
        var update = _update = new CancellationTokenSource();

        // Resize all saves the photo without edits.
        if (_saved is { } saved && edits == (saved.Edits ?? PhotoEdits.None) && await ReadCopyAsync(saved) is { } copy)
        {
            if (!update.IsCancellationRequested)
            {
                _copyPath = saved.CopyPath;
                Copy = $"{CopyDescription.CopySize(copy.Width, copy.Height)} · {CopyDescription.FileSize(copy.Length)}";
                Reason = $"Saved as {Path.GetFileName(saved.CopyPath)} in {FolderText.Name(Path.GetDirectoryName(saved.CopyPath)!)}";
                Warning = null;
                Upload = CopyDescription.SpeedOf(copy.Length);
                IsSaved = true;
            }

            return;
        }

        if (update.IsCancellationRequested)
        {
            return;
        }

        IsSaved = false;
        Show(describe(null, false));
        try
        {
            // Most waits are cut short by the next edit, so that isn't an exception: they would fill the debugger's output.
            await Task.Delay(Pause, update.Token).ConfigureAwait(
                ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
            if (update.IsCancellationRequested)
            {
                return;
            }

            await _estimating.WaitAsync(update.Token);
            CopyEstimate estimate;
            try
            {
                estimate = await processor.EstimateAsync(request, update.Token);
            }
            finally
            {
                _estimating.Release();
            }

            if (!update.IsCancellationRequested)
            {
                Show(describe(estimate, false));
            }
        }
        catch (OperationCanceledException)
        {
            // A newer update took its place.
        }
        catch (Exception)
        {
            // Saving will report what is wrong; here just leave the file size out.
            if (!update.IsCancellationRequested)
            {
                Show(describe(null, true));
            }
        }
    }

    private void Show(CopyDescription description)
    {
        Copy = description.Size;
        Reason = description.Reason;
        Warning = description.Warning;
        Upload = description.Upload;
    }

    /// <summary>Null if the copy is gone or can't be read.</summary>
    private Task<(int Width, int Height, long Length)?> ReadCopyAsync(SavedCopy saved) => Task.Run(async () =>
    {
        try
        {
            if (saved.CopyPath is { } path && FileStamp.Of(path) is { } file)
            {
                var (width, height) = await processor.ReadSizeAsync(path);
                return (width, height, file.Length);
            }
        }
        catch (Exception)
        {
            // Not a readable picture any more.
        }

        return ((int, int, long)?)null;
    });

    [RelayCommand]
    private void ViewCopy() => dialogs.OpenPicture(_copyPath!);

    [RelayCommand]
    private void ShowInFolder() => dialogs.ShowInFolder(_copyPath!);
}
