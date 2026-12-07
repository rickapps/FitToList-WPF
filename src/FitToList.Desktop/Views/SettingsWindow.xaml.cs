using System.Windows;
using FitToList.Desktop.ViewModels;

namespace FitToList.Desktop.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.Accepted += (_, _) => DialogResult = true;
    }
}
