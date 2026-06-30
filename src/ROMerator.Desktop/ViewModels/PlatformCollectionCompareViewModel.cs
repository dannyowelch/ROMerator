using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ROMerator.Core.Collection;
using ROMerator.Core.RomCollections;
using ROMerator.Desktop.Collections;
using ROMerator.Desktop.Services;

namespace ROMerator.Desktop.ViewModels;

public partial class PlatformCollectionCompareViewModel : ObservableObject
{
    private readonly CollectionCompareService _compareService;
    private readonly RomCollectionService _collectionService;
    private int _refreshGeneration;

    public PlatformCollectionCompareViewModel(
        CollectionCompareService compareService,
        RomCollectionService collectionService,
        long platformId,
        string platformName,
        long? defaultLeftCollectionId,
        IReadOnlyList<long> defaultRightCollectionIds)
    {
        _compareService = compareService;
        _collectionService = collectionService;
        PlatformId = platformId;
        PlatformName = platformName;

        BuildCollectionOptions(defaultLeftCollectionId, defaultRightCollectionIds);
        _ = RefreshAsync();
    }

    public long PlatformId { get; }

    public string PlatformName { get; }

    public ObservableCollection<CollectionPickerItem> LeftCollectionOptions { get; } = [];

    public BulkObservableCollection<CompareCollectionItemViewModel> RightCollectionItems { get; } = [];

    public BulkObservableCollection<CompareEntryViewModel> LeftEntries { get; } = [];

    public BulkObservableCollection<CompareEntryViewModel> RightEntries { get; } = [];

    [ObservableProperty]
    private CollectionPickerItem? _selectedLeftCollection;

    [ObservableProperty]
    private bool _hideContainerMatches;

    [ObservableProperty]
    private bool _hideInnerMatches;

    [ObservableProperty]
    private bool _hideNameAndSizeMatches;

    [ObservableProperty]
    private bool _hideMatchesOnRightOnly;

    [ObservableProperty]
    private bool _includeMissing;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _summaryText = string.Empty;

    [ObservableProperty]
    private bool _isLoading;

    public string LeftPanelTitle =>
        SelectedLeftCollection is null
            ? "Left collection"
            : $"Left: {SelectedLeftCollection.DisplayName}";

    public string RightPanelTitle
    {
        get
        {
            var selectedCount = RightCollectionItems.Count(item => item.IsSelected);
            return selectedCount switch
            {
                0 => "Right collections",
                1 => $"Right: {RightCollectionItems.First(item => item.IsSelected).DisplayName}",
                _ => $"Right: {selectedCount} collections"
            };
        }
    }

    partial void OnSelectedLeftCollectionChanged(CollectionPickerItem? value)
    {
        OnPropertyChanged(nameof(LeftPanelTitle));
        if (value?.CollectionId is long leftCollectionId)
        {
            foreach (var item in RightCollectionItems.Where(item => item.CollectionId == leftCollectionId))
            {
                item.IsSelected = false;
            }
        }

        _ = RefreshAsync();
    }

    partial void OnHideContainerMatchesChanged(bool value) => _ = RefreshAsync();

    partial void OnHideInnerMatchesChanged(bool value) => _ = RefreshAsync();

    partial void OnHideNameAndSizeMatchesChanged(bool value) => _ = RefreshAsync();

    partial void OnHideMatchesOnRightOnlyChanged(bool value) => _ = RefreshAsync();

    partial void OnIncludeMissingChanged(bool value) => _ = RefreshAsync();

    partial void OnSearchTextChanged(string value) => _ = RefreshAsync();

    [RelayCommand]
    private void Refresh(Window window) => _ = RefreshAsync();

    [RelayCommand]
    private void Close(Window window)
    {
        window.Close();
    }

    public void NotifyRightCollectionSelectionChanged()
    {
        OnPropertyChanged(nameof(RightPanelTitle));
        _ = RefreshAsync();
    }

    private void BuildCollectionOptions(long? defaultLeftCollectionId, IReadOnlyList<long> defaultRightCollectionIds)
    {
        var collectionIds = _compareService.GetCollectionIdsWithContent(PlatformId, includeMissing: true);
        var collections = collectionIds
            .Select(id => _collectionService.GetCollection(id))
            .Where(collection => collection is not null)
            .Select(collection => collection!)
            .OrderBy(collection => collection.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        LeftCollectionOptions.Clear();
        foreach (var collection in collections)
        {
            LeftCollectionOptions.Add(new CollectionPickerItem
            {
                CollectionId = collection.Id,
                DisplayName = collection.Name
            });
        }

        var defaultRightSet = defaultRightCollectionIds.ToHashSet();
        var rightItems = collections
            .Select(collection => new CompareCollectionItemViewModel
            {
                CollectionId = collection.Id,
                DisplayName = collection.Name,
                IsSelected = defaultRightSet.Contains(collection.Id)
            })
            .ToList();

        RightCollectionItems.ReplaceAll(rightItems);

        SelectedLeftCollection = defaultLeftCollectionId is long leftId
            ? LeftCollectionOptions.FirstOrDefault(item => item.CollectionId == leftId)
            ?? LeftCollectionOptions.FirstOrDefault()
            : LeftCollectionOptions.FirstOrDefault();

        if (SelectedLeftCollection is not null && !defaultRightSet.Any())
        {
            foreach (var item in RightCollectionItems.Where(item => item.CollectionId != SelectedLeftCollection.CollectionId))
            {
                item.IsSelected = true;
            }
        }
    }

    private async Task RefreshAsync()
    {
        var generation = ++_refreshGeneration;

        if (SelectedLeftCollection?.CollectionId is not long leftCollectionId)
        {
            LeftEntries.Clear();
            RightEntries.Clear();
            SummaryText = "Select a left collection to compare.";
            return;
        }

        var rightCollectionIds = RightCollectionItems
            .Where(item => item.IsSelected && item.CollectionId != leftCollectionId)
            .Select(item => item.CollectionId)
            .ToList();

        await UiThread.RunAsync(() =>
        {
            if (generation != _refreshGeneration)
            {
                return;
            }

            IsLoading = true;
            SummaryText = "Loading comparison...";
        });

        CollectionCompareResult? result = null;

        try
        {
            var options = new CollectionCompareOptions
            {
                HideContainerMatches = HideContainerMatches,
                HideInnerMatches = HideInnerMatches,
                HideNameAndSizeMatches = HideNameAndSizeMatches,
                HideMatchesOnRightOnly = HideMatchesOnRightOnly,
                IncludeMissing = IncludeMissing,
                SearchText = SearchText
            };

            result = await Task.Run(() =>
                _compareService.Compare(PlatformId, leftCollectionId, rightCollectionIds, options));
        }
        catch (Exception ex)
        {
            await UiThread.RunAsync(() =>
            {
                if (generation != _refreshGeneration)
                {
                    return;
                }

                IsLoading = false;
                SummaryText = string.Empty;
                MessageBox.Show(ex.Message, "Compare Collections", MessageBoxButton.OK, MessageBoxImage.Warning);
            });
            return;
        }

        await UiThread.RunAsync(() =>
        {
            if (generation != _refreshGeneration)
            {
                return;
            }

            LeftEntries.ReplaceAll(result!.LeftEntries.Select(CompareEntryViewModel.FromComparedEntry));
            RightEntries.ReplaceAll(result.RightEntries.Select(CompareEntryViewModel.FromComparedEntry));
            SummaryText = BuildSummaryText(result, rightCollectionIds.Count);
            IsLoading = false;
            OnPropertyChanged(nameof(RightPanelTitle));
        });
    }

    private static string BuildSummaryText(CollectionCompareResult result, int rightCollectionCount)
    {
        if (rightCollectionCount == 0)
        {
            return $"Left: {result.LeftTotalCount} item(s). Select one or more right collections.";
        }

        return
            $"Left: {result.LeftEntries.Count} shown ({result.LeftHiddenCount} hidden of {result.LeftTotalCount}) | " +
            $"Right: {result.RightEntries.Count} shown ({result.RightHiddenCount} hidden of {result.RightTotalCount})";
    }
}
