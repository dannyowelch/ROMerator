using System.Windows;
using System.Windows.Controls;
using ROMerator.Desktop.ViewModels;

namespace ROMerator.Desktop.Views;

public partial class PlatformCollectionCompareWindow
{
    public PlatformCollectionCompareWindow(PlatformCollectionCompareViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void RightCollectionCheckBox_OnChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is PlatformCollectionCompareViewModel viewModel)
        {
            viewModel.NotifyRightCollectionSelectionChanged();
        }
    }
}
