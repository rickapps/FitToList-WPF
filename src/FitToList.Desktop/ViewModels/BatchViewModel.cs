using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FitToList.Core.Batch;
using FitToList.Core.Files;
using FitToList.Core.Settings;
using FitToList.Desktop.Services;

namespace FitToList.Desktop.ViewModels;

public enum BatchStage
{
    Setup,
    Running,
    Finished,
}

/// <summary>
/// The "Resize All Pictures" dialog (the legacy app's "Process All Images"): asks how, shows progress,
/// then lists what couldn't be saved.
/// </summary>
public partial class BatchViewModel : ObservableObject
{
    private readonly IReadOnlyList<string> _files;
    private readonly BatchProcessor _processor;
    private readonly IDialogService _dialogs;
    private readonly CancellationTokenSource _stop = new();
    private int _matches;

    public BatchViewModel(
        AppSettings settings,
        string sourceFolder,
        IReadOnlyList<string> files,
        BatchProcessor processor,
        OutputFolderResolver folders,
        IDialogService dialogs)
    {
        Settings = settings;
        _files = files;
        _processor = processor;
        _dialogs = dialogs;

        var name = FolderText.Name(sourceFolder);
        Intro = files.Count == 1
            ? $"Saves a smaller copy of the picture in {name}, suitable for use with email or the web. "
                + "It keeps its shape, and your original will not be changed. The copy goes in the folder you choose below."
            : $"Saves smaller copies of all {files.Count} pictures in {name}, suitable for use with email or the web. "
                + "Pictures keep their shape, and your originals will not be changed. The copies go in the folder you choose below.";
        SaveIn = new OutputFolderViewModel(settings, sourceFolder, folders, dialogs);
        SaveIn.Changed += (_, _) => FolderChanged();
        _matches = CountMatches();
    }

    /// <summary>The settings to remember: a changed maximum size, and the other choices once started.</summary>
    public AppSettings Settings { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSetup))]
    [NotifyPropertyChangedFor(nameof(IsRunning))]
    [NotifyPropertyChangedFor(nameof(IsFinished))]
    private BatchStage _stage;

    public bool IsSetup => Stage == BatchStage.Setup;

    public bool IsRunning => Stage == BatchStage.Running;

    public bool IsFinished => Stage == BatchStage.Finished;

    // ---- Before starting ----

    /// <summary>What it does, as in the legacy app. There is no choice of quality: a batch always reduces.</summary>
    public string Intro { get; }

    public string MaxSize =>
        $"{SizeText.Size(Settings.MaxWidth, Settings.MaxHeight, Settings.Units)} {Settings.Units.ToString().ToLowerInvariant()}";

    public string SizeNote =>
        ("Larger pictures are reduced to fit. Smaller ones stay the same size. "
         + SizeText.SwapNote(Settings.MaxWidth, Settings.MaxHeight, Settings.Units)).TrimEnd();

    [RelayCommand]
    private void ChangeSize()
    {
        var editor = new SettingsViewModel(Settings, sizeOnly: true);
        if (_dialogs.EditSettings(editor))
        {
            Settings = editor.ToSettings();
            OnPropertyChanged(nameof(MaxSize));
            OnPropertyChanged(nameof(SizeNote));
        }
    }

    public OutputFolderViewModel SaveIn { get; }

    public IReadOnlyList<Choice<ExistingPicture>> ExistingOptions { get; } =
    [
        new(ExistingPicture.KeepBoth, "Keep both, and number the new one"),
        new(ExistingPicture.Replace, "Replace the one that's there"),
        new(ExistingPicture.Skip, "Skip it"),
    ];

    [ObservableProperty]
    private ExistingPicture _existing = ExistingPicture.KeepBoth;

    /// <summary>Whether to ask about matching names. In the originals' folder there is no choice: copies are numbered.</summary>
    public bool AsksAboutExisting => _matches > 0 && !SaveIn.IsSourceFolder;

    public string? MatchNote => SaveIn.IsSourceFolder
        ? "Your originals are in this folder, so the copies will get numbered names."
        : _matches switch
        {
            0 => null,
            1 => "1 of these pictures has the same name as one in that folder.",
            _ => $"{_matches} of these pictures have the same names as ones in that folder.",
        };

    private void FolderChanged()
    {
        _matches = CountMatches();
        OnPropertyChanged(nameof(AsksAboutExisting));
        OnPropertyChanged(nameof(MatchNote));
        OnPropertyChanged(nameof(Error));
        StartCommand.NotifyCanExecuteChanged();
    }

    private int CountMatches()
    {
        try
        {
            if (SaveIn.Folder is not { } folder || !Directory.Exists(folder))
            {
                return 0;
            }

            var names = Directory.EnumerateFiles(folder)
                .Select(path => Path.GetFileName(path))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            return _files.Count(file => names.Contains(PhotoFolder.OutputFileName(file)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0; // a folder that can't be read is reported when Start tries it out
        }
    }

    public string? Error => SaveIn.Error;

    private bool CanStart() => Error is null;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        // Find out now, not after working through the whole batch.
        if (!SaveIn.CheckUsable())
        {
            return;
        }

        var folder = SaveIn.Folder!;
        Settings = SaveIn.ApplyTo(Settings);
        Stage = BatchStage.Running;

        var progress = new Progress<BatchProgress>(p =>
        {
            if (IsRunning)
            {
                ProgressText = $"Saving picture {p.Number} of {p.Total}";
                Finished = p.Number - 1;
                CurrentName = Path.GetFileName(p.CurrentFile);
            }
        });

        var result = await _processor.RunAsync(
            _files, folder, Settings.MaxWidth, Settings.MaxHeight, Existing, progress, _stop.Token);
        ShowResult(result, folder);
    }

    // ---- While it runs ----

    [ObservableProperty]
    private string _progressText = "Starting…";

    public int Total => _files.Count;

    /// <summary>Pictures dealt with so far, for the progress bar.</summary>
    [ObservableProperty]
    private int _finished;

    [ObservableProperty]
    private string? _currentName;

    [ObservableProperty]
    private string _stopNote = "If you stop, the pictures already saved are kept.";

    private bool CanStop() => !_stop.IsCancellationRequested;

    /// <summary>Stops once the current picture is done.</summary>
    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop()
    {
        _stop.Cancel();
        StopNote = "Stopping after this picture…";
        StopCommand.NotifyCanExecuteChanged();
    }

    // ---- When it finishes ----

    /// <summary>E.g. "Finished: 22 pictures saved"; also used for the main window's status bar.</summary>
    [ObservableProperty]
    private string? _resultText;

    /// <summary>Why it stopped early, what was skipped and where the pictures are.</summary>
    [ObservableProperty]
    private string? _resultNote;

    [ObservableProperty]
    private string? _failuresText;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFailures))]
    private IReadOnlyList<FailedPicture> _failures = [];

    public bool HasFailures => Failures.Count > 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ShowPicturesCommand))]
    private string? _savedFolder;

    private bool CanShowPictures() => SavedFolder is not null;

    [RelayCommand(CanExecute = nameof(CanShowPictures))]
    private void ShowPictures() => _dialogs.ShowFolder(SavedFolder!);

    private void ShowResult(BatchResult result, string folder)
    {
        ResultText = result.End == BatchEnd.Completed
            ? $"Finished: {Pictures(result.Saved)} saved"
            : $"Stopped: {result.Saved} of {Pictures(result.Total)} saved";

        var notes = new List<string>();
        if (result.End == BatchEnd.FolderUnusable)
        {
            notes.Add("The folder can no longer be used.");
        }
        else if (result.End == BatchEnd.DiskFull)
        {
            notes.Add("The disk is full.");
        }

        if (result.Skipped > 0)
        {
            notes.Add($"{Pictures(result.Skipped)} skipped, already in that folder.");
        }

        if (result.Saved > 0 && result.End != BatchEnd.FolderUnusable)
        {
            notes.Add($"Saved in {folder}");
            SavedFolder = folder;
        }

        ResultNote = string.Join("\n", notes);
        Failures = result.Failures.Select(f => new FailedPicture(Path.GetFileName(f.File), f.Reason)).ToList();
        FailuresText = $"{Pictures(Failures.Count)} could not be saved";
        Stage = BatchStage.Finished;
    }

    private static string Pictures(int count) => count == 1 ? "1 picture" : $"{count} pictures";
}

/// <summary>A row in the list of pictures that couldn't be saved.</summary>
public sealed record FailedPicture(string Name, string Reason)
{
    /// <summary>Read by screen readers and UI Automation.</summary>
    public override string ToString() => $"{Name}: {Reason}";
}
