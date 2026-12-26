using System.Windows;
using System.Windows.Controls;
using FitToList.Desktop.ViewModels;

namespace FitToList.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        Activated += (_, _) => _viewModel.LookForNewPhotos();
    }

    // Previous, Next and saving can move to a photo that is scrolled out of sight.
    private void OnPhotoSelected(object sender, SelectionChangedEventArgs e)
    {
        var list = (ListBox)sender;
        if (list.SelectedItem is { } photo)
        {
            list.ScrollIntoView(photo);
        }
    }

    // Drag a folder or a photo onto the window to open it (as in the legacy app).
    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths)
        {
            _viewModel.OpenPath(paths[0]);
        }
    }
}
