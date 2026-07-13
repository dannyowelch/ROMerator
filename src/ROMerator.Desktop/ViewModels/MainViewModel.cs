using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ROMerator.Core.Collection;
using ROMerator.Core.Options;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomCollections;
using ROMerator.Core.RomSets;
using ROMerator.Core.ScanLocations;
using ROMerator.Core.Scanning;
using ROMerator.Core.Statistics;
using ROMerator.Data;
using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Desktop.Collections;
using ROMerator.Desktop.Services;
using ROMerator.Desktop.Views;

namespace ROMerator.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly PlatformService _platformService;
    private readonly RomCollectionService _collectionService;
    private readonly RomCollectionImportService _importService;
    private readonly CollectionFolderSyncService _folderSyncService;
    private readonly ICollectionFolderRefreshLauncher _folderRefreshLauncher;
    private readonly IScanService _scanService;
    private readonly PlatformLibraryService _libraryService;
    private readonly RomSetManagementService _romSetManagementService;
    private readonly GlobalOptionsService _globalOptionsService;
    private readonly CollectionStatisticsService _statisticsService;
    private readonly IFolderPicker _folderPicker;
    private readonly IBulkImportWizardLauncher _bulkImportWizardLauncher;
    private readonly IPlatformPrimaryCollectionsEditorLauncher _platformPrimaryCollectionsEditorLauncher;
    private readonly IPlatformCollectionCompareLauncher _platformCollectionCompareLauncher;
    private bool _suppressSlugUpdate;
    private bool _suppressFolderUpdate;
    private bool _suppressCollectionPrimaryPlatformUpdate;
    private CancellationTokenSource? _scanCancellation;
    private bool _isScanAllActive;
    private int _activeScanCount;
    private long? _currentScanningPlatformId;
    private long? _currentScanningCollectionId;
    private readonly Dictionary<long, EntityScanProgress> _collectionScanProgress = new();
    private readonly Dictionary<long, EntityScanProgress> _platformScanProgress = new();
    private CancellationTokenSource? _libraryLoadCancellation;
    private IReadOnlyList<PlatformLibraryEntry>? _libraryCache;
    private bool _libraryShowPlatformColumn;
    private int _libraryLoadGeneration;
    private int _libraryFilterGeneration;
    private int _collectionFolderMappingGeneration;
    private readonly Dictionary<long, CollectionLibraryCache> _collectionLibraryCaches = new();
    private readonly UiThrottler _collectionScanProgressThrottler = new(TimeSpan.FromMilliseconds(200));
    private readonly UiThrottler _platformScanProgressThrottler = new(TimeSpan.FromMilliseconds(200));

    private sealed record CollectionLibraryCache(
        IReadOnlyList<PlatformLibraryEntry> Entries,
        bool IncludeMissing);

    private sealed record EntityScanProgress(string StatusText, bool IsIndeterminate, double ProgressValue);

    private sealed record CollectionFolderMappingSnapshot(
        IReadOnlyList<MappedFolderSnapshot> MappedFolders,
        IReadOnlyList<UnmappedFolderSnapshot> UnmappedFolders,
        string? ErrorMessage);

    private sealed record MappedFolderSnapshot(
        long Id,
        long CollectionId,
        long PlatformId,
        string PlatformName,
        string RelativeFolderPath,
        int Priority,
        bool Enabled,
        ScanLocationTierHint TierHint);

    private sealed record UnmappedFolderSnapshot(
        string FolderName,
        string FolderPath,
        long? SuggestedPlatformId,
        string MatchStatus);

    public MainViewModel(
        PlatformService platformService,
        RomCollectionService collectionService,
        RomCollectionImportService importService,
        CollectionFolderSyncService folderSyncService,
        ICollectionFolderRefreshLauncher folderRefreshLauncher,
        IScanService scanService,
        PlatformLibraryService libraryService,
        RomSetManagementService romSetManagementService,
        GlobalOptionsService globalOptionsService,
        CollectionStatisticsService statisticsService,
        IFolderPicker folderPicker,
        IBulkImportWizardLauncher bulkImportWizardLauncher,
        IPlatformPrimaryCollectionsEditorLauncher platformPrimaryCollectionsEditorLauncher,
        IPlatformCollectionCompareLauncher platformCollectionCompareLauncher)
    {
        _platformService = platformService;
        _collectionService = collectionService;
        _importService = importService;
        _folderSyncService = folderSyncService;
        _folderRefreshLauncher = folderRefreshLauncher;
        _scanService = scanService;
        _libraryService = libraryService;
        _romSetManagementService = romSetManagementService;
        _globalOptionsService = globalOptionsService;
        _statisticsService = statisticsService;
        _folderPicker = folderPicker;
        _bulkImportWizardLauncher = bulkImportWizardLauncher;
        _platformPrimaryCollectionsEditorLauncher = platformPrimaryCollectionsEditorLauncher;
        _platformCollectionCompareLauncher = platformCollectionCompareLauncher;
    }

    public ObservableCollection<RomCollectionListItemViewModel> RomCollections { get; } = [];

    public ObservableCollection<PlatformListItemViewModel> Platforms { get; } = [];

    public BulkObservableCollection<CollectionPlatformFolderViewModel> CollectionPlatformFolders { get; } = [];

    public BulkObservableCollection<CollectionUnmappedFolderViewModel> CollectionUnmappedFolders { get; } = [];

    public BulkObservableCollection<CollectionPlatformPrimaryRowViewModel> CollectionPrimaryPlatformRows { get; } = [];

    public ObservableCollection<PlatformPickerItem> CollectionPlatformOptions { get; } = [];

    public ObservableCollection<PlatformPickerItem> CollectionMappedPlatformOptions { get; } = [];

    public ObservableCollection<CollectionPickerItem> PlatformEditorCollectionOptions { get; } = [];

    public BulkObservableCollection<CollectionEntryViewModel> CollectionEntries { get; } = [];

    public ObservableCollection<CollectionSetMemberViewModel> CollectionSetMembers { get; } = [];

    public ObservableCollection<string> PlatformEditorScanExtensions { get; } = [];

    private IReadOnlyList<long> _selectedCollectionFileIds = [];

    [ObservableProperty]
    private SidebarSection _sidebarSection = SidebarSection.Collections;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    private string _databasePath = string.Empty;

    [ObservableProperty]
    private RomCollectionListItemViewModel? _selectedRomCollection;

    [ObservableProperty]
    private PlatformListItemViewModel? _selectedPlatform;

    [ObservableProperty]
    private CollectionPlatformFolderViewModel? _selectedCollectionPlatformFolder;

    [ObservableProperty]
    private bool _isPlatformEditing;

    [ObservableProperty]
    private bool _isCollectionEditing;

    [ObservableProperty]
    private long _platformEditorId;

    [ObservableProperty]
    private string _platformEditorName = string.Empty;

    [ObservableProperty]
    private string _platformEditorSlug = string.Empty;

    [ObservableProperty]
    private CollectionPickerItem? _platformEditorPrimaryCuratedCollection;

    [ObservableProperty]
    private CollectionPickerItem? _platformEditorPrimaryArchiveCollection;

    [ObservableProperty]
    private PlatformLibraryScope _platformLibraryScope = PlatformLibraryScope.All;

    [ObservableProperty]
    private PrimaryCollectionTier _platformLibraryUniqueExcludeTier = PrimaryCollectionTier.Curated;

    [ObservableProperty]
    private string? _selectedScanExtension;

    [ObservableProperty]
    private string _newScanExtensionText = string.Empty;

    [ObservableProperty]
    private string _platformCollectionsSummary = string.Empty;

    [ObservableProperty]
    private long _collectionEditorId;

    [ObservableProperty]
    private string _collectionEditorName = string.Empty;

    [ObservableProperty]
    private string _collectionEditorRootPath = string.Empty;

    [ObservableProperty]
    private string _collectionEditorDescription = string.Empty;

    [ObservableProperty]
    private bool _collectionEditorEnabled = true;

    [ObservableProperty]
    private string _collectionFolderMappingSummary = string.Empty;

    [ObservableProperty]
    private bool _hasCollectionUnmappedFolders;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private bool _isScanIndeterminate = true;

    [ObservableProperty]
    private double _scanProgressValue;

    [ObservableProperty]
    private string _scanStatusText = string.Empty;

    [ObservableProperty]
    private string _collectionSummaryText = string.Empty;

    [ObservableProperty]
    private bool _isLibraryLoading;

    [ObservableProperty]
    private string _collectionSearchText = string.Empty;

    [ObservableProperty]
    private bool _collectionDuplicatesOnly;

    [ObservableProperty]
    private bool _collectionUniqueOnly;

    [ObservableProperty]
    private bool _collectionIncludeMissing;

    [ObservableProperty]
    private int _selectedDetailTabIndex;

    [ObservableProperty]
    private CollectionEntryViewModel? _selectedCollectionEntry;

    [ObservableProperty]
    private CollectionSetMemberViewModel? _selectedCollectionSetMember;

    [ObservableProperty]
    private string _collectionSetDetailText = string.Empty;

    [ObservableProperty]
    private string _librarySourceColumnHeader = "Collection";

    public bool IsEditing => IsPlatformEditing || IsCollectionEditing;

    public bool IsCollectionsSidebar => SidebarSection == SidebarSection.Collections;

    public bool IsPlatformsSidebar => SidebarSection == SidebarSection.Platforms;

    public bool IsPlatformLibraryScopeAll => PlatformLibraryScope == PlatformLibraryScope.All;

    public bool IsPlatformLibraryScopePrimaryCurated =>
        PlatformLibraryScope == PlatformLibraryScope.PrimaryCurated;

    public bool IsPlatformLibraryScopePrimaryArchive =>
        PlatformLibraryScope == PlatformLibraryScope.PrimaryArchive;

    public bool IsPlatformLibraryScopeUniqueNotInPrimary =>
        PlatformLibraryScope == PlatformLibraryScope.UniqueNotInPrimary;

    public bool CanShowPlatformLibraryScopeControls => IsPlatformEditing && PlatformEditorId != 0;

    public bool CanShowPrimaryCuratedLibrary =>
        CanShowPlatformLibraryScopeControls && PlatformEditorPrimaryCuratedCollection?.CollectionId is not null;

    public bool CanShowPrimaryArchiveLibrary =>
        CanShowPlatformLibraryScopeControls && PlatformEditorPrimaryArchiveCollection?.CollectionId is not null;

    public bool CanShowUniquePlatformLibrary =>
        CanShowPlatformLibraryScopeControls && ResolveUniqueExcludeCollectionId() is not null;

    public string PrimaryCuratedLibraryButtonText =>
        PlatformEditorPrimaryCuratedCollection?.CollectionId is null
            ? "Primary Curated Collection"
            : PlatformEditorPrimaryCuratedCollection.DisplayName;

    public string PrimaryArchiveLibraryButtonText =>
        PlatformEditorPrimaryArchiveCollection?.CollectionId is null
            ? "Primary Archive Collection"
            : PlatformEditorPrimaryArchiveCollection.DisplayName;

    public string UniquePlatformLibraryButtonText
    {
        get
        {
            var excludeCollection = ResolveUniqueExcludeCollectionPickerItem();
            if (excludeCollection?.CollectionId is null)
            {
                return "Unique (not in primary collection)";
            }

            return $"Unique (not in {excludeCollection.DisplayName})";
        }
    }

    public bool HasSelectedRomSet => SelectedCollectionEntry?.RomSetId is not null;

    public bool CanGroupSelectedFiles =>
        ResolveGroupingPlatformId() is not null && _selectedCollectionFileIds.Count >= 2;

    public bool CanEditSelectedRomSet => SelectedCollectionEntry?.RomSetId is not null
        && SelectedCollectionEntry.SetType == RomSetType.Folder;

    public bool CanScanCollection => IsCollectionEditing && CollectionEditorId != 0 && !IsScanning
        && CollectionPlatformFolders.Count > 0;

    public bool CanScanPlatform => IsPlatformEditing && PlatformEditorId != 0 && !IsScanning
        && HasScannablePlatformFolders(PlatformEditorId);

    public bool CanScanAllCollections => !IsScanning && RomCollections.Any(collection => HasScannableCollection(collection.Id));

    public bool CanClickScanAllCollectionsButton => _isScanAllActive || CanScanAllCollections;

    public string ScanAllCollectionsButtonText => _isScanAllActive ? "Cancel Scan" : "Scan All Collections";

    public bool IsCollectionEditorScanActive =>
        IsCollectionEditing
        && CollectionEditorId != 0
        && GetCollectionListItem(CollectionEditorId)?.ScanStatus == PlatformScanStatus.Scanning;

    public string CollectionEditorScanStatusText =>
        _collectionScanProgress.TryGetValue(CollectionEditorId, out var progress) ? progress.StatusText : string.Empty;

    public double CollectionEditorScanProgressValue =>
        _collectionScanProgress.TryGetValue(CollectionEditorId, out var progress) ? progress.ProgressValue : 0;

    public bool IsCollectionEditorScanIndeterminate =>
        !_collectionScanProgress.TryGetValue(CollectionEditorId, out var progress) || progress.IsIndeterminate;

    public bool IsPlatformEditorScanActive =>
        IsPlatformEditing
        && PlatformEditorId != 0
        && GetPlatformListItem(PlatformEditorId)?.ScanStatus == PlatformScanStatus.Scanning;

    public string PlatformEditorScanStatusText =>
        _platformScanProgress.TryGetValue(PlatformEditorId, out var progress) ? progress.StatusText : string.Empty;

    public double PlatformEditorScanProgressValue =>
        _platformScanProgress.TryGetValue(PlatformEditorId, out var progress) ? progress.ProgressValue : 0;

    public bool IsPlatformEditorScanIndeterminate =>
        !_platformScanProgress.TryGetValue(PlatformEditorId, out var progress) || progress.IsIndeterminate;

    public string FooterStatusText
    {
        get
        {
            var activeScanTexts = RomCollections
                .Where(collection => collection.ScanStatus == PlatformScanStatus.Scanning)
                .Select(collection => FormatEntityScanFooterText(collection.Name, collection.Id, _collectionScanProgress))
                .Concat(Platforms
                    .Where(platform => !platform.IsSeparator && platform.ScanStatus == PlatformScanStatus.Scanning)
                    .Select(platform => FormatEntityScanFooterText(platform.Name, platform.Id, _platformScanProgress)))
                .Where(text => !string.IsNullOrWhiteSpace(text))
                .ToList();

            if (activeScanTexts.Count > 0)
            {
                return string.Join(" | ", activeScanTexts);
            }

            return IsScanning && !string.IsNullOrWhiteSpace(ScanStatusText)
                ? ScanStatusText
                : StatusMessage;
        }
    }

    public void SetDatabasePath(string path) => DatabasePath = path;

    public void LoadRomCollections() => ReloadRomCollections();

    private void ReloadRomCollections(long? selectId = null)
    {
        var scanStatuses = RomCollections.ToDictionary(collection => collection.Id, collection => collection.ScanStatus);

        RomCollections.Clear();
        foreach (var collection in _collectionService.GetAllCollections())
        {
            var scanStatus = scanStatuses.GetValueOrDefault(collection.Id, PlatformScanStatus.None);
            if (scanStatus == PlatformScanStatus.None && _collectionScanProgress.ContainsKey(collection.Id))
            {
                scanStatus = PlatformScanStatus.Scanning;
            }

            RomCollections.Add(new RomCollectionListItemViewModel
            {
                Id = collection.Id,
                Name = collection.Name,
                ScanStatus = scanStatus
            });
        }

        if (selectId is not null)
        {
            SelectedRomCollection = RomCollections.FirstOrDefault(collection => collection.Id == selectId.Value);
        }

        RefreshPlatformEditorCollectionOptions();
        SyncPlatformEditorCollectionSelections();

        NotifyScanCommandStates();
        NotifyCollectionEditorScanState();
        OnPropertyChanged(nameof(FooterStatusText));
    }

    public void LoadPlatforms()
    {
        PopulatePlatformList();
        StatusMessage = $"{Platforms.Count(platform => !platform.IsSeparator)} platform(s), {RomCollections.Count} collection(s) loaded";
        NotifyScanCommandStates();
    }

    partial void OnIsPlatformEditingChanged(bool value)
    {
        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(CanShowPlatformLibraryScopeControls));
        NotifyPlatformLibraryScopeState();
        NotifyScanCommandStates();
        OpenCollectionCompareCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsCollectionEditingChanged(bool value)
    {
        OnPropertyChanged(nameof(IsEditing));
        NotifyScanCommandStates();
    }

    partial void OnSidebarSectionChanged(SidebarSection value)
    {
        OnPropertyChanged(nameof(IsCollectionsSidebar));
        OnPropertyChanged(nameof(IsPlatformsSidebar));
    }

    [RelayCommand]
    private void ShowCollectionsSidebar()
    {
        SidebarSection = SidebarSection.Collections;
        SelectedPlatform = null;
        IsPlatformEditing = false;
    }

    [RelayCommand]
    private void ShowPlatformsSidebar()
    {
        SidebarSection = SidebarSection.Platforms;
        SelectedRomCollection = null;
        IsCollectionEditing = false;
    }

    partial void OnSelectedRomCollectionChanged(RomCollectionListItemViewModel? value)
    {
        if (value is null)
        {
            return;
        }

        SelectedPlatform = null;
        IsPlatformEditing = false;
        LoadCollectionIntoEditor(value.Id);
        NotifyCollectionEditorScanState();
    }

    partial void OnSelectedPlatformChanged(PlatformListItemViewModel? value)
    {
        if (value is null || value.IsSeparator)
        {
            if (value?.IsSeparator == true)
            {
                var separatorIndex = Platforms.IndexOf(value);
                SelectedPlatform = Platforms
                    .Take(separatorIndex)
                    .LastOrDefault(platform => !platform.IsSeparator);
            }

            return;
        }

        SelectedRomCollection = null;
        IsCollectionEditing = false;
        LoadPlatformIntoEditor(value.Id);
        NotifyPlatformEditorScanState();
    }

    partial void OnPlatformEditorNameChanged(string value)
    {
        if (!_suppressSlugUpdate && PlatformEditorId == 0)
        {
            PlatformEditorSlug = _platformService.GenerateUniqueSlug(SlugHelper.FromName(value));
        }

        SavePlatformCommand.NotifyCanExecuteChanged();
        DeletePlatformCommand.NotifyCanExecuteChanged();
    }

    partial void OnPlatformEditorSlugChanged(string value)
    {
        SavePlatformCommand.NotifyCanExecuteChanged();
        if (PlatformEditorId == 0 && !string.IsNullOrWhiteSpace(value))
        {
            LoadCatalogScanExtensions(value.Trim());
        }
    }

    partial void OnSelectedScanExtensionChanged(string? value)
    {
        RemoveScanExtensionCommand.NotifyCanExecuteChanged();
        if (!string.IsNullOrEmpty(value))
        {
            NewScanExtensionText = value;
        }
    }

    partial void OnCollectionSearchTextChanged(string value) => ApplyLibraryFilters();

    partial void OnCollectionDuplicatesOnlyChanged(bool value)
    {
        if (value && CollectionUniqueOnly)
        {
            CollectionUniqueOnly = false;
            return;
        }

        ApplyLibraryFilters();
    }

    partial void OnCollectionUniqueOnlyChanged(bool value)
    {
        if (value && CollectionDuplicatesOnly)
        {
            CollectionDuplicatesOnly = false;
            return;
        }

        ApplyLibraryFilters();
    }

    partial void OnCollectionIncludeMissingChanged(bool value) => RefreshLibrary();

    partial void OnIsScanningChanged(bool value)
    {
        NotifyScanCommandStates();
        OnPropertyChanged(nameof(FooterStatusText));
    }

    partial void OnStatusMessageChanged(string value) => OnPropertyChanged(nameof(FooterStatusText));

    partial void OnScanStatusTextChanged(string value) => OnPropertyChanged(nameof(FooterStatusText));

    partial void OnCollectionEditorIdChanged(long value) => NotifyCollectionEditorScanState();

    partial void OnCollectionEditorRootPathChanged(string value)
    {
        RefreshCollectionFoldersCommand.NotifyCanExecuteChanged();
        if (IsCollectionEditing && CollectionEditorId != 0)
        {
            ScheduleCollectionFolderMappingsLoad(CollectionEditorId);
        }
    }

    [RelayCommand]
    private void OpenBulkImportWizard()
    {
        var result = _bulkImportWizardLauncher.Launch(Application.Current.MainWindow);
        if (result is null)
        {
            return;
        }

        LoadRomCollections();
        var imported = RomCollections.FirstOrDefault(collection => collection.Id == result.CollectionId);
        if (imported is not null)
        {
            SidebarSection = SidebarSection.Collections;
            SelectedRomCollection = imported;
        }

        StatusMessage = $"Imported collection with {result.AddedCount} platform folder(s). Starting background scan...";
        if (result.SkippedDuplicateCount > 0)
        {
            StatusMessage += $" Skipped {result.SkippedDuplicateCount} duplicate(s).";
        }

        _ = StartBackgroundCollectionScanAsync(result.CollectionId);
    }

    [RelayCommand]
    private void OpenGlobalOptions()
    {
        var viewModel = new GlobalOptionsViewModel(
            _globalOptionsService,
            _platformPrimaryCollectionsEditorLauncher,
            RefreshPlatformPrimaryCollectionState);
        var window = new GlobalOptionsWindow(viewModel)
        {
            Owner = Application.Current.MainWindow
        };

        if (window.ShowDialog() == true)
        {
            StatusMessage = "Global options saved.";
        }
    }

    [RelayCommand]
    private void OpenStatistics()
    {
        var viewModel = new StatisticsViewModel(_statisticsService);
        var window = new StatisticsWindow(viewModel)
        {
            Owner = Application.Current.MainWindow
        };

        window.Show();
    }

    [RelayCommand(CanExecute = nameof(CanOpenCollectionCompare))]
    private void OpenCollectionCompare()
    {
        if (PlatformEditorId == 0)
        {
            return;
        }

        var defaultLeftCollectionId = PlatformEditorPrimaryCuratedCollection?.CollectionId
            ?? PlatformEditorPrimaryArchiveCollection?.CollectionId;

        _platformCollectionCompareLauncher.Launch(
            Application.Current.MainWindow,
            PlatformEditorId,
            PlatformEditorName,
            defaultLeftCollectionId,
            []);
    }

    private bool CanOpenCollectionCompare() => IsPlatformEditing && PlatformEditorId != 0;

    [RelayCommand]
    private void AddPlatform()
    {
        SidebarSection = SidebarSection.Platforms;
        SelectedRomCollection = null;
        IsCollectionEditing = false;
        SelectedPlatform = null;
        IsPlatformEditing = true;
        PlatformEditorId = 0;
        _suppressSlugUpdate = false;
        PlatformEditorName = string.Empty;
        PlatformEditorSlug = string.Empty;
        RefreshPlatformEditorCollectionOptions();
        PlatformEditorPrimaryCuratedCollection = CollectionPickerItem.CreateNone();
        PlatformEditorPrimaryArchiveCollection = CollectionPickerItem.CreateNone();
        PlatformLibraryScope = PlatformLibraryScope.All;
        PlatformLibraryUniqueExcludeTier = PrimaryCollectionTier.Curated;
        PlatformCollectionsSummary = string.Empty;
        LoadCatalogScanExtensions(string.Empty);
        ClearLibrary();
        StatusMessage = "Enter details for the new platform";
    }

    [RelayCommand]
    private void AddScanExtension()
    {
        var normalized = SkipHashExtensionsParser.NormalizeExtension(NewScanExtensionText);
        if (string.IsNullOrEmpty(normalized))
        {
            MessageBox.Show(
                "Enter a valid extension without a dot.",
                "Scan Extensions",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (PlatformEditorScanExtensions.Any(extension =>
                extension.Equals(normalized, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(
                $".{normalized} is already in the scan extension list.",
                "Scan Extensions",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        PlatformEditorScanExtensions.Add(normalized);
        NewScanExtensionText = string.Empty;
        SelectedScanExtension = null;
    }

    [RelayCommand(CanExecute = nameof(CanRemoveScanExtension))]
    private void RemoveScanExtension()
    {
        if (string.IsNullOrEmpty(SelectedScanExtension))
        {
            return;
        }

        PlatformEditorScanExtensions.Remove(SelectedScanExtension);
        SelectedScanExtension = null;
        NewScanExtensionText = string.Empty;
    }

    private bool CanRemoveScanExtension() => !string.IsNullOrEmpty(SelectedScanExtension);

    [RelayCommand]
    private void ResetScanExtensions()
    {
        if (PlatformEditorId != 0)
        {
            var platform = _platformService.GetPlatform(PlatformEditorId);
            if (platform is not null)
            {
                LoadCatalogScanExtensions(platform.Slug, ResolveSystemInfoPaths(platform));
                return;
            }
        }

        LoadCatalogScanExtensions(PlatformEditorSlug);
    }

    [RelayCommand(CanExecute = nameof(CanSavePlatform))]
    private void SavePlatform()
    {
        try
        {
            var scanExtensions = PlatformEditorScanExtensions.ToList();
            if (scanExtensions.Count == 0)
            {
                MessageBox.Show(
                    "Add at least one scan extension.",
                    "Scan Extensions",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            if (PlatformEditorId == 0)
            {
                var created = _platformService.CreatePlatform(PlatformEditorName, PlatformEditorSlug);
                PlatformEditorId = created.Id;
                _platformService.UpdatePlatform(
                    PlatformEditorId,
                    PlatformEditorName,
                    PlatformEditorSlug,
                    PlatformEditorPrimaryCuratedCollection?.CollectionId,
                    PlatformEditorPrimaryArchiveCollection?.CollectionId,
                    scanExtensions);
                StatusMessage = $"Created platform '{created.Name}'";
            }
            else
            {
                _platformService.UpdatePlatform(
                    PlatformEditorId,
                    PlatformEditorName,
                    PlatformEditorSlug,
                    PlatformEditorPrimaryCuratedCollection?.CollectionId,
                    PlatformEditorPrimaryArchiveCollection?.CollectionId,
                    scanExtensions);
                StatusMessage = $"Saved platform '{PlatformEditorName}'";
            }

            RefreshPlatformList(selectId: PlatformEditorId);
            SyncPlatformEditorCollectionSelections();
            IsPlatformEditing = true;
            NotifyScanCommandStates();
            NotifyPlatformLibraryScopeState();

            if (IsCollectionEditing && CollectionEditorId != 0)
            {
                LoadCollectionPrimaryPlatformRows();
            }
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Save Platform", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool CanSavePlatform() =>
        IsPlatformEditing && !string.IsNullOrWhiteSpace(PlatformEditorName) && !string.IsNullOrWhiteSpace(PlatformEditorSlug);

    [RelayCommand(CanExecute = nameof(CanDeletePlatform))]
    private void DeletePlatform()
    {
        if (PlatformEditorId == 0)
        {
            ClearPlatformEditor();
            StatusMessage = "Cancelled new platform";
            return;
        }

        var mappedFolders = _collectionService.GetFoldersForPlatform(PlatformEditorId);
        var libraryEntries = _libraryService.GetPlatformLibrary(PlatformEditorId);
        var confirmationMessage = BuildPlatformDeletionMessage(
            PlatformEditorName,
            mappedFolders.Count,
            libraryEntries.Count);

        if (MessageBox.Show(
                confirmationMessage,
                "Delete Platform",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _platformService.DeletePlatform(PlatformEditorId);
            RefreshPlatformList();
            ClearPlatformEditor();
            StatusMessage = "Platform deleted";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Delete Platform", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool CanDeletePlatform() => IsPlatformEditing && PlatformEditorId != 0;

    [RelayCommand(CanExecute = nameof(CanSaveCollection))]
    private void SaveCollection()
    {
        try
        {
            if (CollectionEditorId == 0)
            {
                StatusMessage = "Collections are created via Import Collection.";
                return;
            }

            _collectionService.UpdateCollection(
                CollectionEditorId,
                CollectionEditorName,
                CollectionEditorRootPath,
                CollectionEditorDescription,
                CollectionEditorEnabled);

            RefreshCollectionList(selectId: CollectionEditorId);
            ScheduleCollectionFolderMappingsLoad(CollectionEditorId);
            StatusMessage = $"Saved collection '{CollectionEditorName}'";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Save Collection", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool CanSaveCollection() => IsCollectionEditing && CollectionEditorId != 0
        && !string.IsNullOrWhiteSpace(CollectionEditorName)
        && !string.IsNullOrWhiteSpace(CollectionEditorRootPath);

    [RelayCommand(CanExecute = nameof(CanDeleteCollection))]
    private void DeleteCollection()
    {
        if (CollectionEditorId == 0)
        {
            return;
        }

        if (MessageBox.Show(
                $"Delete collection '{CollectionEditorName}' and all scanned ROMs within it?",
                "Delete Collection",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _collectionService.DeleteCollection(CollectionEditorId);
            RefreshCollectionList();
            ClearCollectionEditor();
            StatusMessage = "Collection deleted";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Delete Collection", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool CanDeleteCollection() => IsCollectionEditing && CollectionEditorId != 0;

    [RelayCommand(CanExecute = nameof(CanBrowseCollectionRoot))]
    private void BrowseCollectionRootPath()
    {
        var selected = _folderPicker.PickFolder(
            string.IsNullOrWhiteSpace(CollectionEditorRootPath) ? null : CollectionEditorRootPath);
        if (selected is not null)
        {
            CollectionEditorRootPath = selected;
        }
    }

    private bool CanBrowseCollectionRoot() => IsCollectionEditing && CollectionEditorId != 0;

    [RelayCommand(CanExecute = nameof(CanRefreshCollectionFolders))]
    private void RefreshCollectionFolders()
    {
        try
        {
            var preview = _folderSyncService.BuildPreview(CollectionEditorId, CollectionEditorRootPath);
            if (preview.MissingMappings.Count == 0 && preview.NewFolders.Count == 0)
            {
                ScheduleCollectionFolderMappingsLoad(CollectionEditorId);
                StatusMessage = "Folder list is up to date.";
                return;
            }

            var result = _folderRefreshLauncher.Launch(
                Application.Current.MainWindow,
                CollectionEditorId,
                CollectionEditorRootPath,
                preview);
            if (result is null)
            {
                StatusMessage = "Folder refresh cancelled.";
                return;
            }

            ScheduleCollectionFolderMappingsLoad(CollectionEditorId);
            StatusMessage = BuildCollectionFolderSyncMessage(result);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Refresh Folders", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool CanRefreshCollectionFolders() =>
        IsCollectionEditing
        && CollectionEditorId != 0
        && !string.IsNullOrWhiteSpace(CollectionEditorRootPath)
        && Directory.Exists(CollectionEditorRootPath);

    [RelayCommand(CanExecute = nameof(CanScanCollection))]
    private async Task ScanCollectionAsync()
    {
        await RunCollectionScanAsync(CollectionEditorId, CollectionEditorName);
    }

    [RelayCommand(CanExecute = nameof(CanScanPlatform))]
    private async Task ScanPlatformAsync()
    {
        await RunPlatformScanAsync(PlatformEditorId, PlatformEditorName);
    }

    [RelayCommand(CanExecute = nameof(CanClickScanAllCollectionsButton), AllowConcurrentExecutions = true)]
    private async Task ScanAllCollectionsAsync()
    {
        if (_isScanAllActive)
        {
            CancelScan();
            return;
        }

        var targets = RomCollections
            .Where(collection => HasScannableCollection(collection.Id))
            .ToList();

        if (targets.Count == 0)
        {
            MessageBox.Show(
                "No collections have enabled platform folders configured.",
                "Scan All Collections",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        _scanCancellation = new CancellationTokenSource();
        _isScanAllActive = true;
        IsScanning = true;
        IsScanIndeterminate = true;
        ScanProgressValue = 0;
        ResetAllCollectionScanStatuses();
        ResetAllPlatformScanStatuses();

        var completedCount = 0;
        var failedCount = 0;

        try
        {
            for (var index = 0; index < targets.Count; index++)
            {
                _scanCancellation.Token.ThrowIfCancellationRequested();
                var collection = targets[index];
                _currentScanningCollectionId = collection.Id;
                SetCollectionScanStatus(collection.Id, PlatformScanStatus.Scanning);
                ScanStatusText = $"Scanning {collection.Name} ({index + 1}/{targets.Count})...";

                try
                {
                    var result = await ExecuteCollectionScanAsync(collection.Id, collection.Name, _scanCancellation.Token);
                    if (result is not null)
                    {
                        SetCollectionScanStatus(collection.Id, PlatformScanStatus.Completed);
                        completedCount++;
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    SetCollectionScanStatus(collection.Id, PlatformScanStatus.Failed);
                    failedCount++;
                    ScanStatusText = $"Scan failed for '{collection.Name}': {ex.Message}";
                }
            }

            foreach (var collection in RomCollections.Where(collection => !HasScannableCollection(collection.Id)))
            {
                SetCollectionScanStatus(collection.Id, PlatformScanStatus.Skipped);
            }

            StatusMessage = $"Scan all complete: {completedCount} succeeded, {failedCount} failed";
            ScanStatusText = StatusMessage;
            RefreshLibraryIfEditing();
        }
        catch (OperationCanceledException)
        {
            if (_currentScanningCollectionId is long collectionId)
            {
                var current = GetCollectionListItem(collectionId);
                if (current?.ScanStatus == PlatformScanStatus.Scanning)
                {
                    SetCollectionScanStatus(collectionId, PlatformScanStatus.Cancelled);
                }
            }

            StatusMessage = "Scan all cancelled";
            ScanStatusText = StatusMessage;
        }
        finally
        {
            _collectionScanProgress.Clear();
            _platformScanProgress.Clear();
            _activeScanCount = 0;
            _isScanAllActive = false;
            IsScanning = false;
            IsScanIndeterminate = true;
            _scanCancellation?.Dispose();
            _scanCancellation = null;
            _currentScanningCollectionId = null;
            NotifyCollectionEditorScanState();
            NotifyPlatformEditorScanState();
            NotifyScanCommandStates();
            RefreshPlatformList();
            OnPropertyChanged(nameof(FooterStatusText));
        }
    }

    private async Task StartBackgroundCollectionScanAsync(long collectionId)
    {
        var collection = GetCollectionListItem(collectionId);
        if (collection is null)
        {
            return;
        }

        await RunCollectionScanAsync(collectionId, collection.Name);
    }

    private async Task RunCollectionScanAsync(long collectionId, string collectionName)
    {
        var scanCancellation = new CancellationTokenSource();
        _scanCancellation = scanCancellation;
        BeginScanSession();
        IsScanIndeterminate = true;
        ScanProgressValue = 0;
        UpdateCollectionScanProgress(collectionId, CreateStartingScanProgress());
        ScanStatusText = "Starting scan...";
        SetCollectionScanStatus(collectionId, PlatformScanStatus.Scanning);
        _currentScanningCollectionId = collectionId;

        try
        {
            var result = await ExecuteCollectionScanAsync(collectionId, collectionName, scanCancellation.Token);
            if (result is not null)
            {
                SetCollectionScanStatus(collectionId, PlatformScanStatus.Completed);
                StatusMessage = FormatScanResultMessage(collectionName, result);
                ScanStatusText = StatusMessage;
                RefreshLibrary();
                RefreshPlatformList();
                if (CollectionEditorId == collectionId)
                {
                    SelectedDetailTabIndex = 0;
                }
            }
        }
        catch (OperationCanceledException)
        {
            SetCollectionScanStatus(collectionId, PlatformScanStatus.Cancelled);
            StatusMessage = $"Scan cancelled for '{collectionName}'";
            ScanStatusText = StatusMessage;
        }
        catch (Exception ex)
        {
            SetCollectionScanStatus(collectionId, PlatformScanStatus.Failed);
            StatusMessage = ex.Message;
            ScanStatusText = ex.Message;
            MessageBox.Show(ex.Message, "Scan Collection", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _collectionScanProgress.Remove(collectionId);
            NotifyCollectionEditorScanState();
            EndScanSession(scanCancellation);
        }
    }

    private async Task RunPlatformScanAsync(long platformId, string platformName)
    {
        var scanCancellation = new CancellationTokenSource();
        _scanCancellation = scanCancellation;
        BeginScanSession();
        IsScanIndeterminate = true;
        ScanProgressValue = 0;
        UpdatePlatformScanProgress(platformId, CreateStartingScanProgress());
        ScanStatusText = "Starting scan...";
        SetPlatformScanStatus(platformId, PlatformScanStatus.Scanning);
        _currentScanningPlatformId = platformId;

        try
        {
            var result = await ExecutePlatformScanAsync(platformId, platformName, scanCancellation.Token);
            if (result is not null)
            {
                SetPlatformScanStatus(platformId, PlatformScanStatus.Completed);
                StatusMessage = FormatScanResultMessage(platformName, result);
                ScanStatusText = StatusMessage;
                RefreshLibrary();
                RefreshPlatformList(selectId: platformId);
                if (PlatformEditorId == platformId)
                {
                    SelectedDetailTabIndex = 0;
                }
            }
        }
        catch (OperationCanceledException)
        {
            SetPlatformScanStatus(platformId, PlatformScanStatus.Cancelled);
            StatusMessage = $"Scan cancelled for '{platformName}'";
            ScanStatusText = StatusMessage;
        }
        catch (Exception ex)
        {
            SetPlatformScanStatus(platformId, PlatformScanStatus.Failed);
            StatusMessage = ex.Message;
            ScanStatusText = ex.Message;
            MessageBox.Show(ex.Message, "Scan Platform", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _platformScanProgress.Remove(platformId);
            NotifyPlatformEditorScanState();
            EndScanSession(scanCancellation);
        }
    }

    private async Task<ScanResult?> ExecuteCollectionScanAsync(
        long collectionId,
        string collectionName,
        CancellationToken cancellationToken)
    {
        var progress = new BackgroundProgress<ScanProgress>(
            update => _collectionScanProgressThrottler.Post(
                () => UpdateCollectionScanProgress(collectionId, update)));
        return await _scanService.ScanCollectionAsync(collectionId, progress, cancellationToken);
    }

    private async Task<ScanResult?> ExecutePlatformScanAsync(
        long platformId,
        string platformName,
        CancellationToken cancellationToken)
    {
        var progress = new BackgroundProgress<ScanProgress>(
            update => _platformScanProgressThrottler.Post(
                () => UpdatePlatformScanProgress(platformId, update)));
        return await _scanService.ScanPlatformAsync(platformId, progress, cancellationToken);
    }

    private void BeginScanSession()
    {
        _isScanAllActive = false;
        _activeScanCount++;
        IsScanning = true;
    }

    private void EndScanSession(CancellationTokenSource scanCancellation)
    {
        if (ReferenceEquals(_scanCancellation, scanCancellation))
        {
            _scanCancellation = null;
        }

        scanCancellation.Dispose();
        _activeScanCount = Math.Max(0, _activeScanCount - 1);
        if (_activeScanCount > 0)
        {
            NotifyScanCommandStates();
            OnPropertyChanged(nameof(FooterStatusText));
            return;
        }

        IsScanning = false;
        IsScanIndeterminate = true;
        _currentScanningPlatformId = null;
        _currentScanningCollectionId = null;
        NotifyScanCommandStates();
        OnPropertyChanged(nameof(FooterStatusText));
    }

    private static string FormatScanResultMessage(string label, ScanResult result) =>
        $"Scan complete for '{label}': {result.FilesAdded} added, {result.FilesUpdated} updated, " +
        $"{result.FilesUnchanged} unchanged, {result.ArchiveEntriesFound} archive entries, " +
        $"{result.RomSetsGrouped} ROM sets, {result.FilesMarkedMissing} missing, " +
        $"{result.LocationsSkippedOffline} offline location(s) skipped, {result.Errors} errors";

    [RelayCommand(CanExecute = nameof(IsScanning))]
    private void CancelScan()
    {
        _scanCancellation?.Cancel();
        ScanStatusText = "Cancelling scan...";
    }

    private void UpdateCollectionScanProgress(long collectionId, ScanProgress progress)
    {
        var entityProgress = CreateEntityScanProgress(progress);
        _collectionScanProgress[collectionId] = entityProgress;
        UpdateGlobalScanProgress(entityProgress);

        if (_isScanAllActive && _currentScanningCollectionId == collectionId)
        {
            var name = GetCollectionListItem(collectionId)?.Name;
            ScanStatusText = !string.IsNullOrWhiteSpace(name)
                ? $"{name}: {entityProgress.StatusText}"
                : entityProgress.StatusText;
        }

        if (CollectionEditorId == collectionId)
        {
            NotifyCollectionEditorScanState();
        }

        OnPropertyChanged(nameof(FooterStatusText));
    }

    private void UpdatePlatformScanProgress(long platformId, ScanProgress progress)
    {
        var entityProgress = CreateEntityScanProgress(progress);
        _platformScanProgress[platformId] = entityProgress;
        UpdateGlobalScanProgress(entityProgress);

        if (_isScanAllActive && _currentScanningPlatformId == platformId)
        {
            var name = GetPlatformListItem(platformId)?.Name;
            ScanStatusText = !string.IsNullOrWhiteSpace(name)
                ? $"{name}: {entityProgress.StatusText}"
                : entityProgress.StatusText;
        }

        if (PlatformEditorId == platformId)
        {
            NotifyPlatformEditorScanState();
        }

        OnPropertyChanged(nameof(FooterStatusText));
    }

    private void UpdateGlobalScanProgress(EntityScanProgress progress)
    {
        IsScanIndeterminate = progress.IsIndeterminate;
        ScanProgressValue = progress.ProgressValue;
    }

    private static ScanProgress CreateStartingScanProgress() =>
        new() { Phase = ScanPhase.Starting };

    private static EntityScanProgress CreateEntityScanProgress(ScanProgress progress)
    {
        var phaseText = FormatScanPhaseText(progress);
        var isIndeterminate = progress.FilesProcessed <= 0;
        var progressValue = progress.FilesProcessed > 0 ? progress.FilesProcessed : 0;
        return new EntityScanProgress(phaseText, isIndeterminate, progressValue);
    }

    private static string FormatScanPhaseText(ScanProgress progress) =>
        progress.Phase switch
        {
            ScanPhase.Starting => "Starting scan...",
            ScanPhase.ScanningLocation => $"Scanning {progress.ScanLocationPath}",
            ScanPhase.LocationUnavailable => $"Skipped offline location: {progress.ScanLocationPath}",
            ScanPhase.Hashing => progress.CurrentPath ?? "Hashing files...",
            ScanPhase.GroupingSets => "Grouping ROM sets...",
            ScanPhase.Completed => "Finalizing scan...",
            _ => "Scanning..."
        };

    private static string FormatEntityScanFooterText(
        string entityName,
        long entityId,
        IReadOnlyDictionary<long, EntityScanProgress> progressById) =>
        progressById.TryGetValue(entityId, out var progress)
            ? $"{entityName}: {progress.StatusText}"
            : $"{entityName}: Scanning...";

    private void NotifyCollectionEditorScanState()
    {
        OnPropertyChanged(nameof(IsCollectionEditorScanActive));
        OnPropertyChanged(nameof(CollectionEditorScanStatusText));
        OnPropertyChanged(nameof(CollectionEditorScanProgressValue));
        OnPropertyChanged(nameof(IsCollectionEditorScanIndeterminate));
    }

    private void NotifyPlatformEditorScanState()
    {
        OnPropertyChanged(nameof(IsPlatformEditorScanActive));
        OnPropertyChanged(nameof(PlatformEditorScanStatusText));
        OnPropertyChanged(nameof(PlatformEditorScanProgressValue));
        OnPropertyChanged(nameof(IsPlatformEditorScanIndeterminate));
    }

    private void NotifyScanCommandStates()
    {
        OnPropertyChanged(nameof(CanScanCollection));
        OnPropertyChanged(nameof(CanScanPlatform));
        OnPropertyChanged(nameof(CanScanAllCollections));
        OnPropertyChanged(nameof(CanClickScanAllCollectionsButton));
        OnPropertyChanged(nameof(ScanAllCollectionsButtonText));
        ScanCollectionCommand.NotifyCanExecuteChanged();
        ScanPlatformCommand.NotifyCanExecuteChanged();
        ScanAllCollectionsCommand.NotifyCanExecuteChanged();
        CancelScanCommand.NotifyCanExecuteChanged();
        SaveCollectionCommand.NotifyCanExecuteChanged();
        DeleteCollectionCommand.NotifyCanExecuteChanged();
        BrowseCollectionRootPathCommand.NotifyCanExecuteChanged();
        RefreshCollectionFoldersCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanShowPlatformLibraryScopeControls))]
    private void ShowAllPlatformLibrary()
    {
        SetPlatformLibraryScope(PlatformLibraryScope.All);
    }

    [RelayCommand(CanExecute = nameof(CanShowPrimaryCuratedLibrary))]
    private void ShowPrimaryCuratedPlatformLibrary()
    {
        PlatformLibraryUniqueExcludeTier = PrimaryCollectionTier.Curated;
        SetPlatformLibraryScope(PlatformLibraryScope.PrimaryCurated);
    }

    [RelayCommand(CanExecute = nameof(CanShowPrimaryArchiveLibrary))]
    private void ShowPrimaryArchivePlatformLibrary()
    {
        PlatformLibraryUniqueExcludeTier = PrimaryCollectionTier.Archive;
        SetPlatformLibraryScope(PlatformLibraryScope.PrimaryArchive);
    }

    [RelayCommand(CanExecute = nameof(CanShowUniquePlatformLibrary))]
    private void ShowUniquePlatformLibrary()
    {
        SetPlatformLibraryScope(PlatformLibraryScope.UniqueNotInPrimary);
    }

    private void SetPlatformLibraryScope(PlatformLibraryScope scope)
    {
        PlatformLibraryScope = scope;
        NotifyPlatformLibraryScopeState();
        RefreshLibrary();
    }

    partial void OnPlatformEditorPrimaryCuratedCollectionChanged(CollectionPickerItem? value)
    {
        NotifyPlatformLibraryScopeState();
        if (IsPlatformEditing && PlatformEditorId != 0)
        {
            RefreshLibrary();
        }
    }

    partial void OnPlatformEditorPrimaryArchiveCollectionChanged(CollectionPickerItem? value)
    {
        NotifyPlatformLibraryScopeState();
        if (IsPlatformEditing && PlatformEditorId != 0)
        {
            RefreshLibrary();
        }
    }

    partial void OnPlatformLibraryScopeChanged(PlatformLibraryScope value) =>
        NotifyPlatformLibraryScopeState();

    partial void OnPlatformLibraryUniqueExcludeTierChanged(PrimaryCollectionTier value) =>
        NotifyPlatformLibraryScopeState();

    private void NotifyPlatformLibraryScopeState()
    {
        OnPropertyChanged(nameof(IsPlatformLibraryScopeAll));
        OnPropertyChanged(nameof(IsPlatformLibraryScopePrimaryCurated));
        OnPropertyChanged(nameof(IsPlatformLibraryScopePrimaryArchive));
        OnPropertyChanged(nameof(IsPlatformLibraryScopeUniqueNotInPrimary));
        OnPropertyChanged(nameof(CanShowPlatformLibraryScopeControls));
        OnPropertyChanged(nameof(CanShowPrimaryCuratedLibrary));
        OnPropertyChanged(nameof(CanShowPrimaryArchiveLibrary));
        OnPropertyChanged(nameof(CanShowUniquePlatformLibrary));
        OnPropertyChanged(nameof(PrimaryCuratedLibraryButtonText));
        OnPropertyChanged(nameof(PrimaryArchiveLibraryButtonText));
        OnPropertyChanged(nameof(UniquePlatformLibraryButtonText));
        ShowAllPlatformLibraryCommand.NotifyCanExecuteChanged();
        ShowPrimaryCuratedPlatformLibraryCommand.NotifyCanExecuteChanged();
        ShowPrimaryArchivePlatformLibraryCommand.NotifyCanExecuteChanged();
        ShowUniquePlatformLibraryCommand.NotifyCanExecuteChanged();
    }

    private void LoadPlatformIntoEditor(long platformId)
    {
        var platform = _platformService.GetPlatform(platformId);
        if (platform is null)
        {
            return;
        }

        _suppressSlugUpdate = true;
        IsPlatformEditing = true;
        PlatformEditorId = platform.Id;
        PlatformEditorName = platform.Name;
        PlatformEditorSlug = platform.Slug;
        RefreshPlatformEditorCollectionOptions();
        PlatformEditorPrimaryCuratedCollection =
            FindCollectionPickerItem(platform.PrimaryCuratedCollectionId) ?? CollectionPickerItem.CreateNone();
        PlatformEditorPrimaryArchiveCollection =
            FindCollectionPickerItem(platform.PrimaryArchiveCollectionId) ?? CollectionPickerItem.CreateNone();
        PlatformLibraryScope = PlatformLibraryScope.All;
        PlatformLibraryUniqueExcludeTier = PrimaryCollectionTier.Curated;
        LoadPlatformScanExtensions(platform);
        _suppressSlugUpdate = false;

        PlatformCollectionsSummary = string.Empty;

        LibrarySourceColumnHeader = "Collection";
        SelectedDetailTabIndex = 0;
        NotifyPlatformLibraryScopeState();
        RefreshLibrary();
        NotifyScanCommandStates();
        OpenCollectionCompareCommand.NotifyCanExecuteChanged();
        StatusMessage = $"Editing platform '{platform.Name}'";
        SchedulePlatformCollectionsSummaryLoad(platformId);
    }

    private void LoadCollectionIntoEditor(long collectionId)
    {
        var collection = _collectionService.GetCollection(collectionId);
        if (collection is null)
        {
            return;
        }

        IsCollectionEditing = true;
        CollectionEditorId = collection.Id;
        CollectionEditorName = collection.Name;
        CollectionEditorRootPath = collection.RootPath;
        CollectionEditorDescription = collection.Description;
        CollectionEditorEnabled = collection.Enabled;
        CollectionFolderMappingSummary = "Loading folders...";

        LibrarySourceColumnHeader = "Platform";
        SelectedDetailTabIndex = 0;
        RefreshLibrary();
        NotifyScanCommandStates();
        StatusMessage = $"Editing collection '{collection.Name}'";
        ScheduleCollectionFolderMappingsLoad(collectionId);
        LoadCollectionPrimaryPlatformRows();
    }

    private void LoadCollectionPrimaryPlatformRows()
    {
        CollectionPrimaryPlatformRows.Clear();
        if (CollectionEditorId == 0)
        {
            return;
        }

        var collectionId = CollectionEditorId;
        _suppressCollectionPrimaryPlatformUpdate = true;
        foreach (var platform in _platformService.GetAllPlatforms())
        {
            var row = new CollectionPlatformPrimaryRowViewModel
            {
                PlatformId = platform.Id,
                PlatformName = platform.Name,
                IsPrimaryCurated = platform.PrimaryCuratedCollectionId == collectionId,
                IsPrimaryArchive = platform.PrimaryArchiveCollectionId == collectionId
            };
            row.Changed = () => OnCollectionPrimaryPlatformRowChanged(row);
            CollectionPrimaryPlatformRows.Add(row);
        }

        _suppressCollectionPrimaryPlatformUpdate = false;
    }

    private void OnCollectionPrimaryPlatformRowChanged(CollectionPlatformPrimaryRowViewModel row)
    {
        if (_suppressCollectionPrimaryPlatformUpdate || CollectionEditorId == 0)
        {
            return;
        }

        var platform = _platformService.GetPlatform(row.PlatformId);
        if (platform is null)
        {
            return;
        }

        var collectionId = CollectionEditorId;
        var curatedId = row.IsPrimaryCurated
            ? collectionId
            : platform.PrimaryCuratedCollectionId == collectionId ? null : platform.PrimaryCuratedCollectionId;
        var archiveId = row.IsPrimaryArchive
            ? collectionId
            : platform.PrimaryArchiveCollectionId == collectionId ? null : platform.PrimaryArchiveCollectionId;

        try
        {
            _platformService.SetPrimaryCollections(row.PlatformId, curatedId, archiveId);

            if (IsPlatformEditing && PlatformEditorId == row.PlatformId)
            {
                SyncPlatformEditorCollectionSelections();
                NotifyPlatformLibraryScopeState();
            }
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Primary Collections", MessageBoxButton.OK, MessageBoxImage.Warning);
            LoadCollectionPrimaryPlatformRows();
        }
    }

    private void RefreshPlatformPrimaryCollectionState()
    {
        RefreshPlatformEditorCollectionOptions();
        SyncPlatformEditorCollectionSelections();
        NotifyPlatformLibraryScopeState();

        if (IsCollectionEditing && CollectionEditorId != 0)
        {
            LoadCollectionPrimaryPlatformRows();
        }

        if (IsPlatformEditing && PlatformEditorId != 0)
        {
            RefreshLibrary();
        }
    }

    private void SchedulePlatformCollectionsSummaryLoad(long platformId)
    {
        _ = UiThread.RunAsync(() =>
        {
            if (PlatformEditorId != platformId || !IsPlatformEditing)
            {
                return;
            }

            var collectionNames = _collectionService.GetFoldersForPlatform(platformId)
                .Select(folder => _collectionService.GetCollection(folder.CollectionId)?.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct()
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (PlatformEditorId != platformId || !IsPlatformEditing)
            {
                return;
            }

            PlatformCollectionsSummary = collectionNames.Count == 0
                ? "This platform is not mapped in any collection yet. Use Import Collection to add one."
                : string.Join(", ", collectionNames);
        }, DispatcherPriority.Background);
    }

    private void ScheduleCollectionFolderMappingsLoad(long collectionId)
    {
        _ = LoadCollectionFolderMappingsAsync(collectionId);
    }

    private async Task LoadCollectionFolderMappingsAsync(long collectionId)
    {
        var generation = ++_collectionFolderMappingGeneration;
        var rootPath = CollectionEditorRootPath;

        CollectionFolderMappingSnapshot snapshot;
        try
        {
            snapshot = await Task.Run(() => BuildCollectionFolderMappingSnapshot(collectionId, rootPath));
        }
        catch (Exception ex)
        {
            await UiThread.RunAsync(() =>
            {
                if (generation != _collectionFolderMappingGeneration
                    || CollectionEditorId != collectionId
                    || !IsCollectionEditing)
                {
                    return;
                }

                CollectionFolderMappingSummary = "Failed to load folders.";
                StatusMessage = ex.Message;
            });
            return;
        }

        await UiThread.RunAsync(() =>
        {
            if (generation != _collectionFolderMappingGeneration
                || CollectionEditorId != collectionId
                || !IsCollectionEditing)
            {
                return;
            }

            ApplyCollectionFolderMappingSnapshot(snapshot);
        });
    }

    private CollectionFolderMappingSnapshot BuildCollectionFolderMappingSnapshot(long collectionId, string rootPath)
    {
        var platforms = _platformService.GetAllPlatforms();
        var platformNames = platforms.ToDictionary(platform => platform.Id, platform => platform.Name);

        var mappedFolders = _collectionService.GetPlatformFolders(collectionId)
            .Select(folder => new MappedFolderSnapshot(
                folder.Id,
                folder.CollectionId,
                folder.PlatformId,
                platformNames.GetValueOrDefault(folder.PlatformId, $"Platform {folder.PlatformId}"),
                folder.RelativeFolderPath,
                folder.Priority,
                folder.Enabled,
                folder.TierHint))
            .ToList();

        var unmappedFolders = new List<UnmappedFolderSnapshot>();
        string? errorMessage = null;

        if (!string.IsNullOrWhiteSpace(rootPath) && Directory.Exists(rootPath))
        {
            _collectionService.ReconcileUnmappedFoldersFromDisk(collectionId, rootPath);

            var storedUnmappedPaths = _collectionService.GetUnmappedFolders(collectionId)
                .Select(folder => folder.RelativeFolderPath)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var mappedRelativePaths = mappedFolders
                .Select(folder => folder.RelativeFolderPath)
                .ToList();

            try
            {
                unmappedFolders = _importService
                    .BuildUnmappedFolderPreview(rootPath, mappedRelativePaths)
                    .Where(item => storedUnmappedPaths.Contains(item.FolderName))
                    .Select(item => new UnmappedFolderSnapshot(
                        item.FolderName,
                        item.FolderPath,
                        item.SuggestedPlatformId,
                        BuildUnmappedFolderMatchStatus(item)))
                    .ToList();
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
            }
        }

        return new CollectionFolderMappingSnapshot(mappedFolders, unmappedFolders, errorMessage);
    }

    private void ApplyCollectionFolderMappingSnapshot(CollectionFolderMappingSnapshot snapshot)
    {
        BuildCollectionPlatformOptions();

        var mappedPlatformOptionsById = CollectionMappedPlatformOptions
            .Where(option => option.PlatformId is not null)
            .ToDictionary(option => option.PlatformId!.Value);
        var platformOptionsById = CollectionPlatformOptions
            .Where(option => option.PlatformId is not null)
            .ToDictionary(option => option.PlatformId!.Value);
        var unassignedPlatform = CollectionPlatformOptions.First(option => option.PlatformId is null);

        _suppressFolderUpdate = true;
        var mappedViewModels = snapshot.MappedFolders
            .Select(folder => new CollectionPlatformFolderViewModel(
                OnCollectionPlatformFolderChanged,
                OnMappedFolderPlatformChanged)
            {
                Id = folder.Id,
                CollectionId = folder.CollectionId,
                PlatformId = folder.PlatformId,
                PlatformName = folder.PlatformName,
                SelectedPlatform = mappedPlatformOptionsById.GetValueOrDefault(folder.PlatformId),
                RelativeFolderPath = folder.RelativeFolderPath,
                Priority = folder.Priority,
                IsEnabled = folder.Enabled,
                TierHint = folder.TierHint
            })
            .ToList();
        CollectionPlatformFolders.ReplaceAll(mappedViewModels);

        var unmappedViewModels = snapshot.UnmappedFolders
            .Select(folder =>
            {
                PlatformPickerItem selectedPlatform;
                if (folder.SuggestedPlatformId is long suggestedPlatformId
                    && platformOptionsById.TryGetValue(suggestedPlatformId, out var matchedPlatform))
                {
                    selectedPlatform = matchedPlatform;
                }
                else
                {
                    selectedPlatform = unassignedPlatform;
                }

                return new CollectionUnmappedFolderViewModel
                {
                    FolderName = folder.FolderName,
                    FolderPath = folder.FolderPath,
                    SelectedPlatform = selectedPlatform,
                    MatchStatus = folder.MatchStatus,
                    Changed = OnUnmappedFolderPlatformChanged
                };
            })
            .ToList();
        CollectionUnmappedFolders.ReplaceAll(unmappedViewModels);

        SelectedCollectionPlatformFolder = null;
        HasCollectionUnmappedFolders = unmappedViewModels.Count > 0;
        _suppressFolderUpdate = false;

        if (!string.IsNullOrEmpty(snapshot.ErrorMessage))
        {
            StatusMessage = snapshot.ErrorMessage;
        }

        UpdateCollectionFolderMappingSummary();
        NotifyScanCommandStates();
    }

    [RelayCommand(CanExecute = nameof(CanRefreshLibrary))]
    private void RefreshLibrary()
    {
        _ = RefreshLibraryAsync();
    }

    private async Task RefreshLibraryAsync()
    {
        _libraryLoadCancellation?.Cancel();
        _libraryLoadCancellation?.Dispose();
        var loadCancellation = new CancellationTokenSource();
        _libraryLoadCancellation = loadCancellation;
        var token = loadCancellation.Token;
        var loadGeneration = ++_libraryLoadGeneration;

        await UiThread.RunAsync(() =>
        {
            if (loadGeneration != _libraryLoadGeneration)
            {
                return;
            }

            ClearLibrarySelectionState();
            IsLibraryLoading = true;
            CollectionSummaryText = "Loading items...";
        });

        try
        {
            var request = await UiThread.RunAsync(CaptureLibraryLoadRequest);

            IReadOnlyList<PlatformLibraryEntry>? loadedEntries = null;
            var showPlatformColumn = request.ShowPlatformColumn;

            if (request.PlatformId is long platformId)
            {
                loadedEntries = await Task.Run(
                    () => _libraryService.LoadPlatformLibrary(
                        platformId,
                        request.IncludeMissing,
                        request.PlatformLibraryScope,
                        request.PrimaryCuratedCollectionId,
                        request.PrimaryArchiveCollectionId,
                        request.PlatformLibraryUniqueExcludeTier),
                    token);
            }
            else if (request.CollectionId is long collectionId)
            {
                if (request.UseCachedCollectionLibrary
                    && _collectionLibraryCaches.TryGetValue(collectionId, out var cached))
                {
                    loadedEntries = cached.Entries;
                }
                else
                {
                    loadedEntries = await Task.Run(
                        () => _libraryService.LoadCollectionLibrary(collectionId, request.IncludeMissing),
                        token);
                    if (loadedEntries is not null)
                    {
                        _collectionLibraryCaches[collectionId] = new CollectionLibraryCache(
                            loadedEntries,
                            request.IncludeMissing);
                    }
                }
            }

            if (token.IsCancellationRequested || loadGeneration != _libraryLoadGeneration)
            {
                return;
            }

            if (loadedEntries is null)
            {
                await UiThread.RunAsync(() =>
                {
                    if (loadGeneration != _libraryLoadGeneration)
                    {
                        return;
                    }

                    _libraryCache = null;
                    IsLibraryLoading = false;
                    CollectionSummaryText = string.Empty;
                });
                return;
            }

            _libraryCache = loadedEntries;
            _libraryShowPlatformColumn = showPlatformColumn;
            await ApplyLibraryFiltersAsync(loadGeneration);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            await UiThread.RunAsync(() =>
            {
                if (loadGeneration != _libraryLoadGeneration)
                {
                    return;
                }

                _libraryCache = null;
                IsLibraryLoading = false;
                CollectionSummaryText = string.Empty;
                StatusMessage = ex.Message;
                MessageBox.Show(ex.Message, "Load Library", MessageBoxButton.OK, MessageBoxImage.Warning);
            });
        }
    }

    private LibraryLoadRequest CaptureLibraryLoadRequest()
    {
        if (IsPlatformEditing && PlatformEditorId != 0)
        {
            return new LibraryLoadRequest(
                PlatformId: PlatformEditorId,
                CollectionId: null,
                IncludeMissing: CollectionIncludeMissing,
                ShowPlatformColumn: true,
                UseCachedCollectionLibrary: false,
                PlatformLibraryScope: PlatformLibraryScope,
                PlatformLibraryUniqueExcludeTier: PlatformLibraryUniqueExcludeTier,
                PrimaryCuratedCollectionId: PlatformEditorPrimaryCuratedCollection?.CollectionId,
                PrimaryArchiveCollectionId: PlatformEditorPrimaryArchiveCollection?.CollectionId);
        }

        if (IsCollectionEditing && CollectionEditorId != 0)
        {
            var collectionId = CollectionEditorId;
            var includeMissing = CollectionIncludeMissing;
            var useCache = !IsCollectionScanning(collectionId)
                && _collectionLibraryCaches.TryGetValue(collectionId, out var cached)
                && cached.IncludeMissing == includeMissing;

            return new LibraryLoadRequest(
                PlatformId: null,
                CollectionId: collectionId,
                IncludeMissing: includeMissing,
                ShowPlatformColumn: false,
                UseCachedCollectionLibrary: useCache,
                PlatformLibraryScope: PlatformLibraryScope.All,
                PlatformLibraryUniqueExcludeTier: PrimaryCollectionTier.Curated,
                PrimaryCuratedCollectionId: null,
                PrimaryArchiveCollectionId: null);
        }

        return new LibraryLoadRequest(
            null,
            null,
            false,
            false,
            false,
            PlatformLibraryScope.All,
            PrimaryCollectionTier.Curated,
            null,
            null);
    }

    private bool IsCollectionScanning(long collectionId) =>
        GetCollectionListItem(collectionId)?.ScanStatus == PlatformScanStatus.Scanning;

    private sealed record LibraryLoadRequest(
        long? PlatformId,
        long? CollectionId,
        bool IncludeMissing,
        bool ShowPlatformColumn,
        bool UseCachedCollectionLibrary,
        PlatformLibraryScope PlatformLibraryScope,
        PrimaryCollectionTier PlatformLibraryUniqueExcludeTier,
        long? PrimaryCuratedCollectionId,
        long? PrimaryArchiveCollectionId);

    private void ApplyLibraryFilters()
    {
        _ = ApplyLibraryFiltersAsync(_libraryLoadGeneration);
    }

    private async Task ApplyLibraryFiltersAsync(int loadGeneration)
    {
        if (_libraryCache is null)
        {
            return;
        }

        var filterGeneration = ++_libraryFilterGeneration;
        var filterRequest = await UiThread.RunAsync(CaptureLibraryFilterRequest);

        var prepared = await Task.Run(() =>
        {
            var filtered = _libraryService.FilterLibrary(
                filterRequest.Cache,
                filterRequest.SearchText,
                filterRequest.DuplicatesOnly,
                filterRequest.UniqueOnly);
            var summary = _libraryService.Summarize(filtered);
            var viewModels = filtered
                .Select(entry => CollectionEntryViewModel.FromEntry(entry, filterRequest.ShowPlatformColumn))
                .ToList();
            return (summary, viewModels);
        });

        if (filterGeneration != _libraryFilterGeneration || loadGeneration != _libraryLoadGeneration)
        {
            return;
        }

        await UiThread.RunAsync(() =>
        {
            if (filterGeneration != _libraryFilterGeneration || loadGeneration != _libraryLoadGeneration)
            {
                return;
            }

            ClearLibrarySelectionState();
            CollectionEntries.ReplaceAll(prepared.viewModels);
            IsLibraryLoading = false;
            CollectionSummaryText =
                $"{prepared.summary.TotalCount} ROM(s) shown | {prepared.summary.ContainerHashDuplicateCount} container duplicate(s) | " +
                $"{prepared.summary.InnerHashDuplicateCount} content duplicate(s) | " +
                $"{prepared.summary.SimilarFilenameDuplicateCount} similar title(s)";
        });
    }

    private LibraryFilterRequest CaptureLibraryFilterRequest()
    {
        return new LibraryFilterRequest(
            _libraryCache!,
            CollectionSearchText,
            CollectionDuplicatesOnly,
            CollectionUniqueOnly,
            _libraryShowPlatformColumn);
    }

    private sealed record LibraryFilterRequest(
        IReadOnlyList<PlatformLibraryEntry> Cache,
        string SearchText,
        bool DuplicatesOnly,
        bool UniqueOnly,
        bool ShowPlatformColumn);

    private void ClearLibrarySelectionState()
    {
        CollectionEntries.Clear();
        CollectionSetMembers.Clear();
        CollectionSetDetailText = string.Empty;
        SelectedCollectionEntry = null;
        SelectedCollectionSetMember = null;
        _selectedCollectionFileIds = [];
    }

    private bool CanRefreshLibrary() => IsPlatformEditing || IsCollectionEditing;

    private void RefreshLibraryIfEditing()
    {
        if (IsPlatformEditing || IsCollectionEditing)
        {
            RefreshLibrary();
        }
    }

    public void UpdateCollectionSelection(
        CollectionEntryViewModel? primarySelection,
        IReadOnlyList<long> selectedFileIds)
    {
        SelectedCollectionEntry = primarySelection;
        _selectedCollectionFileIds = selectedFileIds;
        SelectedCollectionSetMember = null;
        CollectionSetMembers.Clear();
        CollectionSetDetailText = string.Empty;

        OnPropertyChanged(nameof(CanGroupSelectedFiles));
        OnPropertyChanged(nameof(HasSelectedRomSet));
        OnPropertyChanged(nameof(CanEditSelectedRomSet));
        GroupSelectedFilesCommand.NotifyCanExecuteChanged();
        DissolveSelectedSetCommand.NotifyCanExecuteChanged();
        RemoveMemberFromSetCommand.NotifyCanExecuteChanged();
        LockSelectedSetCommand.NotifyCanExecuteChanged();

        if (primarySelection?.RomSetId is not long setId)
        {
            return;
        }

        foreach (var member in _libraryService.GetSetMembers(setId))
        {
            CollectionSetMembers.Add(new CollectionSetMemberViewModel
            {
                FileId = member.FileId,
                Filename = member.Filename,
                AbsolutePath = member.AbsolutePath,
                Role = member.Role
            });
        }

        var sourceLabel = primarySelection.RomSetSource == RomSetSource.Manual ? "Manual" : "Auto";
        CollectionSetDetailText = $"{primarySelection.GameTitle} — {CollectionSetMembers.Count} file(s) ({sourceLabel} group)";
    }

    partial void OnSelectedCollectionSetMemberChanged(CollectionSetMemberViewModel? value) =>
        RemoveMemberFromSetCommand.NotifyCanExecuteChanged();

    [RelayCommand(CanExecute = nameof(CanGroupSelectedFiles))]
    private void GroupSelectedFiles()
    {
        var platformId = ResolveGroupingPlatformId();
        if (platformId is null)
        {
            return;
        }

        try
        {
            _romSetManagementService.CreateManualFolderSet(platformId.Value, _selectedCollectionFileIds);
            RefreshLibrary();
            StatusMessage = $"Grouped {_selectedCollectionFileIds.Count} file(s) into a folder set.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Group Files", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand(CanExecute = nameof(CanEditSelectedRomSet))]
    private void DissolveSelectedSet()
    {
        if (SelectedCollectionEntry?.RomSetId is not long setId)
        {
            return;
        }

        if (MessageBox.Show(
                "Dissolve this group and show each file separately?",
                "Dissolve Group",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _romSetManagementService.DissolveSet(setId);
            RefreshLibrary();
            StatusMessage = "Group dissolved.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Dissolve Group", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand(CanExecute = nameof(CanRemoveSelectedMember))]
    private void RemoveMemberFromSet()
    {
        if (SelectedCollectionEntry?.RomSetId is not long setId
            || SelectedCollectionSetMember is null)
        {
            return;
        }

        try
        {
            _romSetManagementService.RemoveFileFromSet(setId, SelectedCollectionSetMember.FileId);
            RefreshLibrary();
            StatusMessage = $"Removed '{SelectedCollectionSetMember.Filename}' from the group.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Remove From Group", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool CanRemoveSelectedMember() =>
        CanEditSelectedRomSet && SelectedCollectionSetMember is not null;

    [RelayCommand(CanExecute = nameof(CanLockSelectedSet))]
    private void LockSelectedSet()
    {
        if (SelectedCollectionEntry?.RomSetId is not long setId)
        {
            return;
        }

        try
        {
            _romSetManagementService.ConvertSetToManual(setId);
            RefreshLibrary();
            StatusMessage = "Group locked as manual and will persist across scans.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Lock Group", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool CanLockSelectedSet() =>
        SelectedCollectionEntry?.RomSetId is not null
        && SelectedCollectionEntry.SetType == RomSetType.Folder
        && SelectedCollectionEntry.RomSetSource != RomSetSource.Manual;

    private long? ResolveGroupingPlatformId()
    {
        if (IsPlatformEditing && PlatformEditorId != 0)
        {
            return PlatformEditorId;
        }

        if (!IsCollectionEditing || CollectionEditorId == 0 || _selectedCollectionFileIds.Count == 0)
        {
            return null;
        }

        var platformIds = CollectionEntries
            .Where(entry => _selectedCollectionFileIds.Contains(entry.FileId))
            .Select(entry => entry.PlatformId)
            .Distinct()
            .ToList();

        return platformIds.Count == 1 ? platformIds[0] : null;
    }

    private void BuildCollectionPlatformOptions()
    {
        CollectionPlatformOptions.Clear();
        CollectionMappedPlatformOptions.Clear();
        CollectionPlatformOptions.Add(PlatformPickerItem.CreateUnassigned());

        foreach (var platform in _platformService.GetAllPlatforms())
        {
            var item = new PlatformPickerItem
            {
                PlatformId = platform.Id,
                DisplayName = $"{platform.Name} ({platform.Slug})"
            };
            CollectionPlatformOptions.Add(item);
            CollectionMappedPlatformOptions.Add(item);
        }
    }

    private void UpdateCollectionFolderMappingSummary()
    {
        if (CollectionUnmappedFolders.Count == 0)
        {
            CollectionFolderMappingSummary = CollectionPlatformFolders.Count == 0
                ? "No platform folders are mapped yet."
                : $"{CollectionPlatformFolders.Count} mapped folder(s).";
            return;
        }

        CollectionFolderMappingSummary =
            $"{CollectionPlatformFolders.Count} mapped, {CollectionUnmappedFolders.Count} unmapped folder(s). " +
            "Assign a platform to unmapped folders below to include them in scans.";
    }

    private void OnUnmappedFolderPlatformChanged(CollectionUnmappedFolderViewModel row)
    {
        if (_suppressFolderUpdate || row.SelectedPlatform?.PlatformId is null)
        {
            return;
        }

        try
        {
            _collectionService.AddPlatformFolder(
                CollectionEditorId,
                row.SelectedPlatform.PlatformId.Value,
                row.FolderName);
            StatusMessage = $"Mapped '{row.FolderName}' to a platform in '{CollectionEditorName}'";
            ScheduleCollectionFolderMappingsLoad(CollectionEditorId);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Map Platform Folder", MessageBoxButton.OK, MessageBoxImage.Warning);
            ScheduleCollectionFolderMappingsLoad(CollectionEditorId);
        }
    }

    private static string BuildCollectionFolderSyncMessage(CollectionFolderSyncResult result)
    {
        var parts = new List<string>();
        if (result.RenamedCount > 0)
        {
            parts.Add($"{result.RenamedCount} renamed");
        }

        if (result.RemovedCount > 0)
        {
            parts.Add($"{result.RemovedCount} removed");
        }

        if (result.AddedUnmappedCount > 0)
        {
            parts.Add($"{result.AddedUnmappedCount} new unmapped");
        }

        return parts.Count == 0
            ? "Folder list is up to date."
            : $"Refreshed folder list: {string.Join(", ", parts)}.";
    }

    private static string BuildUnmappedFolderMatchStatus(ScanFolderImportPreviewItem item)
    {
        if (item.SuggestedPlatformId is null)
        {
            return "Unmatched";
        }

        var status = $"Suggested ({item.MatchReason})";
        if (item.IsPlaceholderFolder)
        {
            status += $" — placeholder: {item.PlaceholderReason}";
        }

        return status;
    }

    private void LoadCollectionPlatformFolders(long collectionId)
    {
        ScheduleCollectionFolderMappingsLoad(collectionId);
    }

    private void OnCollectionPlatformFolderChanged(CollectionPlatformFolderViewModel viewModel)
    {
        if (_suppressFolderUpdate)
        {
            return;
        }

        try
        {
            _collectionService.UpdatePlatformFolder(
                viewModel.Id,
                viewModel.Priority,
                viewModel.IsEnabled,
                viewModel.TierHint);
            StatusMessage = $"Updated platform folder for '{CollectionEditorName}'";
            NotifyScanCommandStates();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Update Platform Folder", MessageBoxButton.OK, MessageBoxImage.Warning);
            LoadCollectionPlatformFolders(CollectionEditorId);
        }
    }

    private void OnMappedFolderPlatformChanged(CollectionPlatformFolderViewModel viewModel)
    {
        if (_suppressFolderUpdate || viewModel.SelectedPlatform?.PlatformId is null)
        {
            return;
        }

        if (viewModel.SelectedPlatform.PlatformId == viewModel.PlatformId)
        {
            return;
        }

        try
        {
            _collectionService.ReassignPlatformFolder(
                viewModel.Id,
                viewModel.SelectedPlatform.PlatformId.Value);
            StatusMessage =
                $"Reassigned '{viewModel.RelativeFolderPath}' to {viewModel.SelectedPlatform.DisplayName} in '{CollectionEditorName}'";
            ScheduleCollectionFolderMappingsLoad(CollectionEditorId);
            RefreshPlatformList();
            NotifyScanCommandStates();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Reassign Platform Folder", MessageBoxButton.OK, MessageBoxImage.Warning);
            ScheduleCollectionFolderMappingsLoad(CollectionEditorId);
        }
    }

    private static string BuildPlatformDeletionMessage(
        string platformName,
        int mappedFolderCount,
        int libraryEntryCount)
    {
        var lines = new List<string>
        {
            $"Delete platform '{platformName}'?",
            string.Empty,
            "This will permanently remove:"
        };

        if (mappedFolderCount > 0)
        {
            lines.Add($"• {mappedFolderCount} collection folder mapping(s)");
        }

        if (libraryEntryCount > 0)
        {
            lines.Add($"• {libraryEntryCount} scanned library entr{(libraryEntryCount == 1 ? "y" : "ies")}");
        }

        lines.Add("• Associated ROM sets, duplicate groups, and DAT data");
        lines.Add(string.Empty);
        lines.Add("This action cannot be undone.");

        return string.Join(Environment.NewLine, lines);
    }

    private void RefreshPlatformList(long? selectId = null)
    {
        PopulatePlatformList(selectId);
        NotifyScanCommandStates();
    }

    private void PopulatePlatformList(long? selectId = null)
    {
        var previousSelectionId = selectId ?? SelectedPlatform?.Id;
        var scanStatuses = Platforms
            .Where(platform => !platform.IsSeparator)
            .ToDictionary(platform => platform.Id, platform => platform.ScanStatus);
        var platformsWithContent = _libraryService.GetPlatformIdsWithLibraryContent();
        var allPlatforms = _platformService.GetAllPlatforms();

        var withContent = allPlatforms
            .Where(platform => platformsWithContent.Contains(platform.Id))
            .OrderBy(platform => platform.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var withoutContent = allPlatforms
            .Where(platform => !platformsWithContent.Contains(platform.Id))
            .OrderBy(platform => platform.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Platforms.Clear();

        foreach (var platform in withContent)
        {
            Platforms.Add(CreatePlatformListItem(
                platform.Id,
                platform.Name,
                scanStatuses.GetValueOrDefault(platform.Id)));
        }

        if (withContent.Count > 0 && withoutContent.Count > 0)
        {
            Platforms.Add(CreatePlatformSeparator());
        }

        foreach (var platform in withoutContent)
        {
            Platforms.Add(CreatePlatformListItem(
                platform.Id,
                platform.Name,
                scanStatuses.GetValueOrDefault(platform.Id)));
        }

        if (previousSelectionId is not null)
        {
            SelectedPlatform = Platforms.FirstOrDefault(platform => platform.Id == previousSelectionId.Value);
        }
    }

    private void RefreshCollectionList(long? selectId = null) => ReloadRomCollections(selectId);

    private static PlatformListItemViewModel CreatePlatformListItem(
        long id,
        string name,
        PlatformScanStatus scanStatus = PlatformScanStatus.None) =>
        new() { Id = id, Name = name, ScanStatus = scanStatus };

    private static PlatformListItemViewModel CreatePlatformSeparator() =>
        new() { Id = SeparatorId, Name = string.Empty, IsSeparator = true };

    private const long SeparatorId = PlatformListItemViewModel.SeparatorId;

    private PlatformListItemViewModel? GetPlatformListItem(long platformId) =>
        Platforms.FirstOrDefault(platform => !platform.IsSeparator && platform.Id == platformId);

    private RomCollectionListItemViewModel? GetCollectionListItem(long collectionId) =>
        RomCollections.FirstOrDefault(collection => collection.Id == collectionId);

    private void SetPlatformScanStatus(long platformId, PlatformScanStatus status)
    {
        var platform = GetPlatformListItem(platformId);
        if (platform is not null)
        {
            platform.ScanStatus = status;
        }

        if (PlatformEditorId == platformId)
        {
            NotifyPlatformEditorScanState();
        }

        OnPropertyChanged(nameof(FooterStatusText));
    }

    private void SetCollectionScanStatus(long collectionId, PlatformScanStatus status)
    {
        if (status == PlatformScanStatus.Scanning)
        {
            _collectionLibraryCaches.Remove(collectionId);
        }

        var collection = GetCollectionListItem(collectionId);
        if (collection is not null)
        {
            collection.ScanStatus = status;
        }

        if (CollectionEditorId == collectionId)
        {
            NotifyCollectionEditorScanState();
        }

        OnPropertyChanged(nameof(FooterStatusText));
    }

    private void ResetAllPlatformScanStatuses()
    {
        foreach (var platform in Platforms.Where(platform => !platform.IsSeparator))
        {
            platform.ScanStatus = PlatformScanStatus.None;
        }
    }

    private void ResetAllCollectionScanStatuses()
    {
        foreach (var collection in RomCollections)
        {
            collection.ScanStatus = PlatformScanStatus.None;
        }
    }

    private bool HasScannableCollection(long collectionId) =>
        _collectionService.GetPlatformFolders(collectionId).Any(folder => folder.Enabled);

    private bool HasScannablePlatformFolders(long platformId) =>
        _collectionService.GetEnabledFoldersForPlatform(platformId).Count > 0;

    private void ClearPlatformEditor()
    {
        IsPlatformEditing = false;
        PlatformEditorId = 0;
        PlatformEditorName = string.Empty;
        PlatformEditorSlug = string.Empty;
        PlatformEditorPrimaryCuratedCollection = CollectionPickerItem.CreateNone();
        PlatformEditorPrimaryArchiveCollection = CollectionPickerItem.CreateNone();
        PlatformLibraryScope = PlatformLibraryScope.All;
        PlatformLibraryUniqueExcludeTier = PrimaryCollectionTier.Curated;
        PlatformCollectionsSummary = string.Empty;
        PlatformEditorScanExtensions.Clear();
        SelectedScanExtension = null;
        NewScanExtensionText = string.Empty;
        ClearLibrary();
    }

    private void LoadPlatformScanExtensions(Platform platform)
    {
        PlatformEditorScanExtensions.Clear();
        foreach (var extension in PlatformSettingsService.GetEffectiveScanExtensions(
                     platform,
                     ResolveSystemInfoPaths(platform)))
        {
            PlatformEditorScanExtensions.Add(extension);
        }

        SelectedScanExtension = null;
        NewScanExtensionText = string.Empty;
    }

    private void LoadCatalogScanExtensions(
        string platformSlug,
        IReadOnlyList<string>? systemInfoFilePaths = null)
    {
        PlatformEditorScanExtensions.Clear();
        foreach (var extension in PlatformSettingsService.GetDefaultScanExtensions(
                     platformSlug,
                     systemInfoFilePaths))
        {
            PlatformEditorScanExtensions.Add(extension);
        }

        SelectedScanExtension = null;
        NewScanExtensionText = string.Empty;
    }

    private IReadOnlyList<string>? ResolveSystemInfoPaths(Platform platform)
    {
        if (!_globalOptionsService.GetOptions().UseSystemInfoScanExtensions)
        {
            return null;
        }

        var paths = new List<string>();
        foreach (var folder in _collectionService.GetFoldersForPlatform(platform.Id))
        {
            var collection = _collectionService.GetCollection(folder.CollectionId);
            if (collection is null)
            {
                continue;
            }

            var folderPath = _collectionService.ResolvePlatformFolderAbsolutePath(collection, folder);
            var systemInfoPath = Path.Combine(folderPath, "systeminfo.txt");
            if (File.Exists(systemInfoPath))
            {
                paths.Add(systemInfoPath);
            }
        }

        return paths.Count > 0 ? paths : null;
    }

    private void ClearCollectionEditor()
    {
        IsCollectionEditing = false;
        CollectionEditorId = 0;
        CollectionEditorName = string.Empty;
        CollectionEditorRootPath = string.Empty;
        CollectionEditorDescription = string.Empty;
        CollectionEditorEnabled = true;
        CollectionPlatformFolders.Clear();
        CollectionUnmappedFolders.Clear();
        CollectionPrimaryPlatformRows.Clear();
        CollectionPlatformOptions.Clear();
        CollectionFolderMappingSummary = string.Empty;
        HasCollectionUnmappedFolders = false;
        ClearLibrary();
    }

    private void ClearLibrary()
    {
        _libraryLoadCancellation?.Cancel();
        _libraryLoadCancellation?.Dispose();
        _libraryLoadCancellation = null;
        _libraryCache = null;
        ++_libraryLoadGeneration;
        ClearLibrarySelectionState();
        IsLibraryLoading = false;
        CollectionSummaryText = string.Empty;
    }

    private void RefreshPlatformEditorCollectionOptions()
    {
        PlatformEditorCollectionOptions.Clear();
        PlatformEditorCollectionOptions.Add(CollectionPickerItem.CreateNone());
        foreach (var collection in RomCollections.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
        {
            PlatformEditorCollectionOptions.Add(new CollectionPickerItem
            {
                CollectionId = collection.Id,
                DisplayName = collection.Name
            });
        }
    }

    private void SyncPlatformEditorCollectionSelections()
    {
        if (PlatformEditorId == 0)
        {
            return;
        }

        var platform = _platformService.GetPlatform(PlatformEditorId);
        if (platform is null)
        {
            return;
        }

        PlatformEditorPrimaryCuratedCollection =
            FindCollectionPickerItem(platform.PrimaryCuratedCollectionId) ?? CollectionPickerItem.CreateNone();
        PlatformEditorPrimaryArchiveCollection =
            FindCollectionPickerItem(platform.PrimaryArchiveCollectionId) ?? CollectionPickerItem.CreateNone();
        NotifyPlatformLibraryScopeState();
    }

    private CollectionPickerItem? FindCollectionPickerItem(long? collectionId)
    {
        if (collectionId is null)
        {
            return null;
        }

        return PlatformEditorCollectionOptions.FirstOrDefault(item => item.CollectionId == collectionId);
    }

    private long? ResolveUniqueExcludeCollectionId() =>
        PlatformLibraryUniqueExcludeTier == PrimaryCollectionTier.Curated
            ? PlatformEditorPrimaryCuratedCollection?.CollectionId
            : PlatformEditorPrimaryArchiveCollection?.CollectionId;

    private CollectionPickerItem? ResolveUniqueExcludeCollectionPickerItem() =>
        PlatformLibraryUniqueExcludeTier == PrimaryCollectionTier.Curated
            ? PlatformEditorPrimaryCuratedCollection
            : PlatformEditorPrimaryArchiveCollection;
}
