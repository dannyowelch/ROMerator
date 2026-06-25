using System.Windows;
using ROMerator.Desktop.ViewModels;

namespace ROMerator.Desktop.Views;

public partial class BulkImportWizardWindow : Window
{
    public BulkImportWizardWindow(BulkImportWizardViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
