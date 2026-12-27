using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using FitToList.Desktop.ViewModels;

namespace FitToList.Desktop.Views;

public partial class MainWindow : Window
{
    /// <summary>On screens up to this wide (in effective pixels, so after scaling) the window opens maximised.</summary>
    private const double SmallScreenWidth = 1366;

    /// <summary>The photo list gives up some of its width to leave this much for the photo.</summary>
    private const double PhotoAreaWidth = 740;

    private readonly MainViewModel _viewModel;

    /// <summary>The width of the photo list when there is room for it: the user's choice, if they have dragged its edge.</summary>
    private double _listWidth;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        _listWidth = ListColumn.Width.Value;
        if (SystemParameters.PrimaryScreenWidth <= SmallScreenWidth)
        {
            WindowState = WindowState.Maximized;
        }

        Activated += (_, _) => _viewModel.LookForNewPhotos();
    }

    private void OnFolderViewSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged)
        {
            ListColumn.Width = new GridLength(
                Math.Max(ListColumn.MinWidth, Math.Min(_listWidth, e.NewSize.Width - PhotoAreaWidth)));
        }
    }

    private void OnListResized(object sender, DragCompletedEventArgs e) => _listWidth = ListColumn.ActualWidth;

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
