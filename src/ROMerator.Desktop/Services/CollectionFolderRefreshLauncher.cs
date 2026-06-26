using System.Windows;
using ROMerator.Core.RomCollections;
using ROMerator.Desktop.ViewModels;
using ROMerator.Desktop.Views;

namespace ROMerator.Desktop.Services;

public sealed class CollectionFolderRefreshLauncher : ICollectionFolderRefreshLauncher
{
    private readonly CollectionFolderSyncService _syncService;

    public CollectionFolderRefreshLauncher(CollectionFolderSyncService syncService)
    {
        _syncService = syncService;
    }

    public CollectionFolderSyncResult? Launch(
        Window owner,
        long collectionId,
        string rootPath,
        CollectionFolderSyncPreview preview)
    {
        var viewModel = new CollectionFolderRefreshViewModel(_syncService, collectionId, rootPath, preview);
        var window = new CollectionFolderRefreshWindow(viewModel)
        {
            Owner = owner
        };

        return window.ShowDialog() == true ? viewModel.Result : null;
    }
}
