using System.Windows;
using ROMerator.Core.Platforms;
using ROMerator.Core.ScanLocations;
using ROMerator.Desktop.ViewModels;
using ROMerator.Desktop.Views;

namespace ROMerator.Desktop.Services;

public sealed class BulkImportWizardLauncher : IBulkImportWizardLauncher
{
    private readonly BulkScanFolderImportService _importService;
    private readonly PlatformService _platformService;
    private readonly IFolderPicker _folderPicker;

    public BulkImportWizardLauncher(
        BulkScanFolderImportService importService,
        PlatformService platformService,
        IFolderPicker folderPicker)
    {
        _importService = importService;
        _platformService = platformService;
        _folderPicker = folderPicker;
    }

    public BulkScanFolderImportResult? Launch(Window owner)
    {
        var viewModel = new BulkImportWizardViewModel(_importService, _platformService, _folderPicker);
        var window = new BulkImportWizardWindow(viewModel)
        {
            Owner = owner
        };

        return window.ShowDialog() == true ? viewModel.Result : null;
    }
}
