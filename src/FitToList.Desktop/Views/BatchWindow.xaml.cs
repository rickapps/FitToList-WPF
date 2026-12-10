using System.ComponentModel;
using System.Windows;
using FitToList.Desktop.ViewModels;

namespace FitToList.Desktop.Views;

public partial class BatchWindow : Window
{
    private readonly BatchViewModel _viewModel;

    public BatchWindow(BatchViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        Loaded += (_, _) => StartButton.Focus();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    /// <summary>Closing the window while it runs means Stop; the results are then shown as usual.</summary>
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_viewModel.IsRunning)
        {
            e.Cancel = true;
            if (_viewModel.StopCommand.CanExecute(null))
            {
                _viewModel.StopCommand.Execute(null);
            }
        }
    }
}
