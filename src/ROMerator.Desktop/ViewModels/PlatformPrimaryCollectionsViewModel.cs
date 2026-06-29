using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomCollections;

namespace ROMerator.Desktop.ViewModels;

public partial class PlatformPrimaryCollectionsViewModel : ObservableObject
{
    private readonly PlatformService _platformService;

    public PlatformPrimaryCollectionsViewModel(
        PlatformService platformService,
        RomCollectionService collectionService)
    {
        _platformService = platformService;
        BuildCollectionOptions(collectionService);

        foreach (var platform in platformService.GetAllPlatforms())
        {
            Rows.Add(new PlatformPrimaryCollectionRowViewModel
            {
                PlatformId = platform.Id,
                PlatformName = platform.Name,
                SelectedCuratedCollection = FindCollectionPickerItem(platform.PrimaryCuratedCollectionId),
                SelectedArchiveCollection = FindCollectionPickerItem(platform.PrimaryArchiveCollectionId)
            });
        }
    }

    public ObservableCollection<PlatformPrimaryCollectionRowViewModel> Rows { get; } = [];

    public ObservableCollection<CollectionPickerItem> CollectionOptions { get; } = [];

    public bool Saved { get; private set; }

    [RelayCommand]
    private void Save(Window window)
    {
        try
        {
            foreach (var row in Rows)
            {
                _platformService.SetPrimaryCollections(
                    row.PlatformId,
                    row.SelectedCuratedCollection?.CollectionId,
                    row.SelectedArchiveCollection?.CollectionId);
            }

            Saved = true;
            window.DialogResult = true;
            window.Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Platform Primary Collections", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    private void Cancel(Window window)
    {
        window.DialogResult = false;
        window.Close();
    }

    private void BuildCollectionOptions(RomCollectionService collectionService)
    {
        CollectionOptions.Clear();
        CollectionOptions.Add(CollectionPickerItem.CreateNone());

        foreach (var collection in collectionService.GetAllCollections())
        {
            CollectionOptions.Add(new CollectionPickerItem
            {
                CollectionId = collection.Id,
                DisplayName = collection.Name
            });
        }
    }

    private CollectionPickerItem? FindCollectionPickerItem(long? collectionId)
    {
        if (collectionId is null)
        {
            return CollectionOptions.FirstOrDefault(item => item.CollectionId is null);
        }

        return CollectionOptions.FirstOrDefault(item => item.CollectionId == collectionId)
            ?? CollectionOptions.FirstOrDefault(item => item.CollectionId is null);
    }
}
