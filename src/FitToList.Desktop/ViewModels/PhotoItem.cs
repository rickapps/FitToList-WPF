using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;

namespace FitToList.Desktop.ViewModels;

/// <summary>One photo in the photo list.</summary>
public sealed partial class PhotoItem(string fullPath) : ObservableObject
{
    public string FullPath { get; } = fullPath;

    public string Name => Path.GetFileName(FullPath);

    /// <summary>A copy has been saved and is still there.</summary>
    [ObservableProperty]
    private bool _isDone;

    /// <summary>Found to be damaged, or not a photo, so it can never be done. False until that has been tried.</summary>
    public bool CannotOpen { get; set; }

    public override string ToString() => Name;
}
