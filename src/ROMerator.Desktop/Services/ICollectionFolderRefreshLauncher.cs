using System.Windows;
using ROMerator.Core.RomCollections;

namespace ROMerator.Desktop.Services;

public interface ICollectionFolderRefreshLauncher
{
    CollectionFolderSyncResult? Launch(
        Window owner,
        long collectionId,
        string rootPath,
        CollectionFolderSyncPreview preview);
}
