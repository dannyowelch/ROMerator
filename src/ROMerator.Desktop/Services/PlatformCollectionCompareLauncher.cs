using System.Windows;
using ROMerator.Core.Collection;
using ROMerator.Core.RomCollections;
using ROMerator.Desktop.ViewModels;
using ROMerator.Desktop.Views;

namespace ROMerator.Desktop.Services;

public interface IPlatformCollectionCompareLauncher
{
    void Launch(
        Window owner,
        long platformId,
        string platformName,
        long? defaultLeftCollectionId,
        IReadOnlyList<long> defaultRightCollectionIds);
}

public sealed class PlatformCollectionCompareLauncher : IPlatformCollectionCompareLauncher
{
    private readonly CollectionCompareService _compareService;
    private readonly RomCollectionService _collectionService;

    public PlatformCollectionCompareLauncher(
        CollectionCompareService compareService,
        RomCollectionService collectionService)
    {
        _compareService = compareService;
        _collectionService = collectionService;
    }

    public void Launch(
        Window owner,
        long platformId,
        string platformName,
        long? defaultLeftCollectionId,
        IReadOnlyList<long> defaultRightCollectionIds)
    {
        var viewModel = new PlatformCollectionCompareViewModel(
            _compareService,
            _collectionService,
            platformId,
            platformName,
            defaultLeftCollectionId,
            defaultRightCollectionIds);

        var window = new PlatformCollectionCompareWindow(viewModel)
        {
            Owner = owner
        };

        window.Show();
    }
}
