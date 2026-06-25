using System.Windows;
using ROMerator.Core.RomCollections;

namespace ROMerator.Desktop.Services;

public interface IBulkImportWizardLauncher
{
    RomCollectionImportResult? Launch(Window owner);
}
