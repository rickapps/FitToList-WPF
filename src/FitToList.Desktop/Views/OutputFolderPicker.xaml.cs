using System.Windows.Controls;

namespace FitToList.Desktop.Views;

/// <summary>The "Save in" list shared by the save and batch dialogs; its DataContext is an OutputFolderViewModel.</summary>
public partial class OutputFolderPicker : UserControl
{
    public OutputFolderPicker() => InitializeComponent();
}
