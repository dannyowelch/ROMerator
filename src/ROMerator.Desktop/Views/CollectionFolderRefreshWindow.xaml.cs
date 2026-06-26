using System.Windows;
using ROMerator.Desktop.ViewModels;

namespace ROMerator.Desktop.Views;

public partial class CollectionFolderRefreshWindow : Window
{
    public CollectionFolderRefreshWindow(CollectionFolderRefreshViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
