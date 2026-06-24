using System.Windows;
using ROMerator.Data;
using ROMerator.Desktop.ViewModels;

namespace ROMerator.Desktop;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        var viewModel = new MainViewModel();
        DataContext = viewModel;

        var databasePath = DatabasePaths.GetDefaultDatabasePath();
        viewModel.SetDatabasePath(databasePath);
    }
}
