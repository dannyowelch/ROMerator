using ROMerator.Desktop.ViewModels;

namespace ROMerator.Desktop.Views;

public partial class PlatformPrimaryCollectionsWindow
{
    public PlatformPrimaryCollectionsWindow(PlatformPrimaryCollectionsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
