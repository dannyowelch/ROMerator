using System.Windows;
using ROMerator.Core.ScanLocations;
using ROMerator.Desktop.ViewModels;

namespace ROMerator.Desktop.Services;

public interface IBulkImportWizardLauncher
{
    BulkScanFolderImportResult? Launch(Window owner);
}
