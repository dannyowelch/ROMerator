using System.Windows;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomCollections;
using ROMerator.Desktop.ViewModels;
using ROMerator.Desktop.Views;

namespace ROMerator.Desktop.Services;

public sealed class PlatformPrimaryCollectionsEditorLauncher : IPlatformPrimaryCollectionsEditorLauncher
{
    private readonly PlatformService _platformService;
    private readonly RomCollectionService _collectionService;

    public PlatformPrimaryCollectionsEditorLauncher(
        PlatformService platformService,
        RomCollectionService collectionService)
    {
        _platformService = platformService;
        _collectionService = collectionService;
    }

    public bool Launch(Window owner)
    {
        var viewModel = new PlatformPrimaryCollectionsViewModel(_platformService, _collectionService);
        var window = new PlatformPrimaryCollectionsWindow(viewModel)
        {
            Owner = owner
        };

        return window.ShowDialog() == true && viewModel.Saved;
    }
}
