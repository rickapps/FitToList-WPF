namespace FitToList.Desktop.ViewModels;

/// <summary>One photo in the file list.</summary>
public sealed record PhotoItem(string FullPath)
{
    public string Name => System.IO.Path.GetFileName(FullPath);

    // TODO: IsProcessed (observable) to show the legacy app's "already reduced" status icons.
}
