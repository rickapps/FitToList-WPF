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

    public override string ToString() => Name;
}
