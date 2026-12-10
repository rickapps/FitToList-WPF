using System.IO;
using System.Windows;
using FitToList.Desktop.ViewModels;

namespace FitToList.Desktop.Views;

public partial class SaveWindow : Window
{
    public SaveWindow(SaveViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.Accepted += (_, _) => DialogResult = true;

        // Ready to type a new name (keeping the extension), or just press Enter to save.
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.Select(0, Path.GetFileNameWithoutExtension(NameBox.Text).Length);
        };
    }
}
