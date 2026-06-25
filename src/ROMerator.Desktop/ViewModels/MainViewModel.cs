using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ROMerator.Core.Collection;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomSets;
using ROMerator.Core.Scanning;
using ROMerator.Core.ScanLocations;
using ROMerator.Data;
using ROMerator.Data.Enums;
using ROMerator.Desktop.Services;

namespace ROMerator.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly PlatformService _platformService;
    private readonly ScanLocationService _scanLocationService;
    private readonly IScanService _scanService;
    private readonly CollectionService _collectionService;
    private readonly RomSetManagementService _romSetManagementService;
    private readonly IFolderPicker _folderPicker;
    private readonly IBulkImportWizardLauncher _bulkImportWizardLauncher;
    private bool _suppressSlugUpdate;
    private bool _suppressScanLocationUpdate;
    private CancellationTokenSource? _scanCancellation;

    public MainViewModel(
        PlatformService platformService,
        ScanLocationService scanLocationService,
        IScanService scanService,
        CollectionService collectionService,
        RomSetManagementService romSetManagementService,
        IFolderPicker folderPicker,
        IBulkImportWizardLauncher bulkImportWizardLauncher)
    {
        _platformService = platformService;
        _scanLocationService = scanLocationService;
        _scanService = scanService;
        _collectionService = collectionService;
        _romSetManagementService = romSetManagementService;
        _folderPicker = folderPicker;
        _bulkImportWizardLauncher = bulkImportWizardLauncher;
    }

    public ObservableCollection<PlatformListItemViewModel> Platforms { get; } = [];

    public ObservableCollection<ScanLocationViewModel> ScanLocations { get; } = [];

    public ObservableCollection<CollectionEntryViewModel> CollectionEntries { get; } = [];

    public ObservableCollection<CollectionSetMemberViewModel> CollectionSetMembers { get; } = [];

    private IReadOnlyList<long> _selectedCollectionFileIds = [];

    public IReadOnlyList<ScanLocationTierHint> TierHintOptions { get; } =
    [
        ScanLocationTierHint.Neutral,
        ScanLocationTierHint.CuratedSource
    ];

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    private string _databasePath = string.Empty;

    [ObservableProperty]
    private PlatformListItemViewModel? _selectedPlatform;

    [ObservableProperty]
    private ScanLocationViewModel? _selectedScanLocation;

    [ObservableProperty]
    private bool _isEditing;

    [ObservableProperty]
    private long _editorId;

    [ObservableProperty]
    private string _editorName = string.Empty;

    [ObservableProperty]
    private string _editorSlug = string.Empty;

    [ObservableProperty]
    private string _editorCuratedPath = string.Empty;

    [ObservableProperty]
    private string _editorArchivePath = string.Empty;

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
    private string _collectionSearchText = string.Empty;

    [ObservableProperty]
    private bool _collectionDuplicatesOnly;

    [ObservableProperty]
    private bool _collectionIncludeMissing;

    [ObservableProperty]
    private int _selectedPlatformTabIndex;

    [ObservableProperty]
    private CollectionEntryViewModel? _selectedCollectionEntry;

    [ObservableProperty]
    private CollectionSetMemberViewModel? _selectedCollectionSetMember;

    [ObservableProperty]
    private string _collectionSetDetailText = string.Empty;

    public bool HasSelectedRomSet => SelectedCollectionEntry?.RomSetId is not null;

    public bool CanGroupSelectedFiles => EditorId != 0 && _selectedCollectionFileIds.Count >= 2;

    public bool CanEditSelectedRomSet => SelectedCollectionEntry?.RomSetId is not null
        && SelectedCollectionEntry.SetType == RomSetType.Folder;

    public bool CanManageScanLocations => IsEditing && EditorId != 0 && !IsScanning;

    public bool CanScanPlatform => IsEditing && EditorId != 0 && !IsScanning && ScanLocations.Count > 0;

    public void SetDatabasePath(string path)
    {
        DatabasePath = path;
    }

    public void LoadPlatforms()
    {
        Platforms.Clear();

        foreach (var platform in _platformService.GetAllPlatforms())
        {
            Platforms.Add(new PlatformListItemViewModel
            {
                Id = platform.Id,
                Name = platform.Name
            });
        }

        StatusMessage = $"{Platforms.Count} platform(s) loaded";
    }

    partial void OnSelectedPlatformChanged(PlatformListItemViewModel? value)
    {
        if (value is null)
        {
            return;
        }

        LoadPlatformIntoEditor(value.Id);
    }

    partial void OnEditorNameChanged(string value)
    {
        if (!_suppressSlugUpdate && EditorId == 0)
        {
            EditorSlug = _platformService.GenerateUniqueSlug(SlugHelper.FromName(value));
        }

        SavePlatformCommand.NotifyCanExecuteChanged();
        DeletePlatformCommand.NotifyCanExecuteChanged();
    }

    partial void OnEditorSlugChanged(string value)
    {
        SavePlatformCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsEditingChanged(bool value)
    {
        NotifyScanCommandStates();
        SavePlatformCommand.NotifyCanExecuteChanged();
        DeletePlatformCommand.NotifyCanExecuteChanged();
        BrowseCuratedPathCommand.NotifyCanExecuteChanged();
        BrowseArchivePathCommand.NotifyCanExecuteChanged();
        AddScanLocationCommand.NotifyCanExecuteChanged();
        RemoveScanLocationCommand.NotifyCanExecuteChanged();
    }

    partial void OnEditorIdChanged(long value)
    {
        NotifyScanCommandStates();
        AddScanLocationCommand.NotifyCanExecuteChanged();
        RemoveScanLocationCommand.NotifyCanExecuteChanged();
        RefreshCollectionCommand.NotifyCanExecuteChanged();
    }

    partial void OnCollectionSearchTextChanged(string value) => RefreshCollection();

    partial void OnCollectionDuplicatesOnlyChanged(bool value) => RefreshCollection();

    partial void OnCollectionIncludeMissingChanged(bool value) => RefreshCollection();

    partial void OnIsScanningChanged(bool value)
    {
        NotifyScanCommandStates();
    }

    [RelayCommand]
    private void OpenBulkImportWizard()
    {
        var result = _bulkImportWizardLauncher.Launch(Application.Current.MainWindow);
        if (result is null)
        {
            return;
        }

        if (EditorId != 0)
        {
            LoadScanLocations(EditorId);
            NotifyScanCommandStates();
        }

        StatusMessage = $"Added {result.AddedCount} scan folder(s) across platforms.";
        if (result.SkippedDuplicateCount > 0)
        {
            StatusMessage += $" Skipped {result.SkippedDuplicateCount} duplicate(s).";
        }
    }

    [RelayCommand]
    private void AddPlatform()
    {
        SelectedPlatform = null;
        IsEditing = true;
        EditorId = 0;
        _suppressSlugUpdate = false;
        EditorName = string.Empty;
        EditorSlug = string.Empty;
        EditorCuratedPath = string.Empty;
        EditorArchivePath = string.Empty;
        ClearScanLocations();
        StatusMessage = "Enter details for the new platform";
    }

    [RelayCommand(CanExecute = nameof(CanSavePlatform))]
    private void SavePlatform()
    {
        try
        {
            if (EditorId == 0)
            {
                var created = _platformService.CreatePlatform(EditorName, EditorSlug);
                EditorId = created.Id;
                _platformService.UpdatePlatform(
                    EditorId,
                    EditorName,
                    EditorSlug,
                    EditorCuratedPath,
                    EditorArchivePath);
                StatusMessage = $"Created platform '{created.Name}'";
            }
            else
            {
                _platformService.UpdatePlatform(
                    EditorId,
                    EditorName,
                    EditorSlug,
                    EditorCuratedPath,
                    EditorArchivePath);
                StatusMessage = $"Saved platform '{EditorName}'";
            }

            RefreshPlatformList(selectId: EditorId);
            IsEditing = true;
            NotifyScanCommandStates();
            AddScanLocationCommand.NotifyCanExecuteChanged();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Save Platform", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool CanSavePlatform() =>
        IsEditing && !string.IsNullOrWhiteSpace(EditorName) && !string.IsNullOrWhiteSpace(EditorSlug);

    [RelayCommand(CanExecute = nameof(CanDeletePlatform))]
    private void DeletePlatform()
    {
        if (EditorId == 0)
        {
            ClearEditor();
            StatusMessage = "Cancelled new platform";
            return;
        }

        var confirm = MessageBox.Show(
            $"Delete platform '{EditorName}'?",
            "Delete Platform",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _platformService.DeletePlatform(EditorId);
            RefreshPlatformList();
            ClearEditor();
            StatusMessage = "Platform deleted";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Delete Platform", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool CanDeletePlatform() => IsEditing && EditorId != 0;

    [RelayCommand(CanExecute = nameof(CanManageScanLocations))]
    private void AddScanLocation()
    {
        var selected = _folderPicker.PickFolder(null);
        if (selected is null)
        {
            return;
        }

        try
        {
            var created = _scanLocationService.AddScanLocation(EditorId, selected);
            ScanLocations.Add(CreateScanLocationViewModel(created));
            NotifyScanCommandStates();
            StatusMessage = $"Added scan folder for '{EditorName}'";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Add Scan Folder", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand(CanExecute = nameof(CanRemoveScanLocation))]
    private void RemoveScanLocation()
    {
        if (SelectedScanLocation is null)
        {
            return;
        }

        var confirm = MessageBox.Show(
            $"Remove scan folder '{SelectedScanLocation.Path}'?",
            "Remove Scan Folder",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _scanLocationService.DeleteScanLocation(SelectedScanLocation.Id);
            ScanLocations.Remove(SelectedScanLocation);
            SelectedScanLocation = null;
            NotifyScanCommandStates();
            StatusMessage = $"Removed scan folder from '{EditorName}'";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Remove Scan Folder", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool CanRemoveScanLocation() => CanManageScanLocations && SelectedScanLocation is not null;

    [RelayCommand(CanExecute = nameof(CanScanPlatform))]
    private async Task ScanPlatformAsync()
    {
        _scanCancellation = new CancellationTokenSource();
        IsScanning = true;
        IsScanIndeterminate = true;
        ScanProgressValue = 0;
        ScanStatusText = "Starting scan...";

        try
        {
            var progress = new Progress<ScanProgress>(UpdateScanProgress);
            var result = await _scanService.ScanPlatformAsync(EditorId, progress, _scanCancellation.Token);

            StatusMessage =
                $"Scan complete for '{EditorName}': {result.FilesAdded} added, {result.FilesUpdated} updated, " +
                $"{result.FilesUnchanged} unchanged, {result.ArchiveEntriesFound} archive entries, " +
                $"{result.RomSetsGrouped} ROM sets, {result.FilesMarkedMissing} missing, {result.Errors} errors";
            ScanStatusText = StatusMessage;
            RefreshCollection();
            SelectedPlatformTabIndex = 1;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = $"Scan cancelled for '{EditorName}'";
            ScanStatusText = StatusMessage;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            ScanStatusText = ex.Message;
            MessageBox.Show(ex.Message, "Scan Platform", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            IsScanning = false;
            IsScanIndeterminate = true;
            _scanCancellation?.Dispose();
            _scanCancellation = null;
        }
    }

    [RelayCommand(CanExecute = nameof(IsScanning))]
    private void CancelScan()
    {
        _scanCancellation?.Cancel();
        ScanStatusText = "Cancelling scan...";
    }

    private void UpdateScanProgress(ScanProgress progress)
    {
        ScanStatusText = progress.Phase switch
        {
            ScanPhase.Starting => "Starting scan...",
            ScanPhase.ScanningLocation => $"Scanning {progress.ScanLocationPath}",
            ScanPhase.Hashing => progress.CurrentPath ?? "Hashing files...",
            ScanPhase.GroupingSets => "Grouping CUE/BIN and CUE/ISO sets...",
            ScanPhase.Completed => "Finalizing scan...",
            _ => "Scanning..."
        };

        if (progress.FilesProcessed > 0)
        {
            IsScanIndeterminate = false;
            ScanProgressValue = progress.FilesProcessed;
        }
    }

    private void NotifyScanCommandStates()
    {
        OnPropertyChanged(nameof(CanManageScanLocations));
        OnPropertyChanged(nameof(CanScanPlatform));
        ScanPlatformCommand.NotifyCanExecuteChanged();
        CancelScanCommand.NotifyCanExecuteChanged();
        AddScanLocationCommand.NotifyCanExecuteChanged();
        RemoveScanLocationCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedScanLocationChanged(ScanLocationViewModel? value)
    {
        RemoveScanLocationCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanBrowseFolders))]
    private void BrowseCuratedPath()
    {
        var selected = _folderPicker.PickFolder(string.IsNullOrWhiteSpace(EditorCuratedPath) ? null : EditorCuratedPath);
        if (selected is not null)
        {
            EditorCuratedPath = selected;
        }
    }

    [RelayCommand(CanExecute = nameof(CanBrowseFolders))]
    private void BrowseArchivePath()
    {
        var selected = _folderPicker.PickFolder(string.IsNullOrWhiteSpace(EditorArchivePath) ? null : EditorArchivePath);
        if (selected is not null)
        {
            EditorArchivePath = selected;
        }
    }

    private bool CanBrowseFolders() => IsEditing;

    private void LoadPlatformIntoEditor(long platformId)
    {
        var platform = _platformService.GetPlatform(platformId);
        if (platform is null)
        {
            return;
        }

        _suppressSlugUpdate = true;
        IsEditing = true;
        EditorId = platform.Id;
        EditorName = platform.Name;
        EditorSlug = platform.Slug;
        EditorCuratedPath = platform.CuratedMasterPath ?? string.Empty;
        EditorArchivePath = platform.ArchiveMasterPath ?? string.Empty;
        _suppressSlugUpdate = false;
        LoadScanLocations(platformId);
        RefreshCollection();
        NotifyScanCommandStates();
        StatusMessage = $"Editing '{platform.Name}'";
    }

    [RelayCommand(CanExecute = nameof(CanRefreshCollection))]
    private void RefreshCollection()
    {
        CollectionEntries.Clear();
        CollectionSetMembers.Clear();
        CollectionSetDetailText = string.Empty;
        SelectedCollectionEntry = null;
        SelectedCollectionSetMember = null;
        _selectedCollectionFileIds = [];

        if (EditorId == 0)
        {
            CollectionSummaryText = string.Empty;
            return;
        }

        var entries = _collectionService.GetPlatformCollection(
            EditorId,
            includeMissing: CollectionIncludeMissing,
            searchText: CollectionSearchText,
            duplicatesOnly: CollectionDuplicatesOnly);

        foreach (var entry in entries)
        {
            CollectionEntries.Add(CollectionEntryViewModel.FromEntry(entry));
        }

        var summary = _collectionService.Summarize(entries);
        CollectionSummaryText =
            $"{summary.TotalCount} ROM(s) shown | {summary.HashDuplicateCount} hash duplicate(s) | " +
            $"{summary.SimilarFilenameDuplicateCount} similar title(s)";
    }

    private bool CanRefreshCollection() => EditorId != 0;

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

        foreach (var member in _collectionService.GetSetMembers(setId))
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

    partial void OnSelectedCollectionSetMemberChanged(CollectionSetMemberViewModel? value)
    {
        RemoveMemberFromSetCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanGroupSelectedFiles))]
    private void GroupSelectedFiles()
    {
        try
        {
            _romSetManagementService.CreateManualFolderSet(EditorId, _selectedCollectionFileIds);
            RefreshCollection();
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

        var result = MessageBox.Show(
            "Dissolve this group and show each file separately?",
            "Dissolve Group",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _romSetManagementService.DissolveSet(setId);
            RefreshCollection();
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
            RefreshCollection();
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
            RefreshCollection();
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

    private void LoadScanLocations(long platformId)
    {
        _suppressScanLocationUpdate = true;
        ScanLocations.Clear();

        foreach (var location in _scanLocationService.GetScanLocations(platformId))
        {
            ScanLocations.Add(CreateScanLocationViewModel(location));
        }

        SelectedScanLocation = null;
        _suppressScanLocationUpdate = false;
        NotifyScanCommandStates();
    }

    private void ClearScanLocations()
    {
        _suppressScanLocationUpdate = true;
        ScanLocations.Clear();
        SelectedScanLocation = null;
        _suppressScanLocationUpdate = false;
    }

    private ScanLocationViewModel CreateScanLocationViewModel(ROMerator.Data.Entities.ScanLocation location)
    {
        var viewModel = new ScanLocationViewModel(OnScanLocationChanged)
        {
            Id = location.Id,
            PlatformId = location.PlatformId,
            Path = location.Path,
            Priority = location.Priority,
            IsEnabled = location.Enabled,
            TierHint = location.TierHint
        };

        return viewModel;
    }

    private void OnScanLocationChanged(ScanLocationViewModel viewModel)
    {
        if (_suppressScanLocationUpdate)
        {
            return;
        }

        try
        {
            _scanLocationService.UpdateScanLocation(
                viewModel.Id,
                viewModel.Priority,
                viewModel.IsEnabled,
                viewModel.TierHint);
            StatusMessage = $"Updated scan folder for '{EditorName}'";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Update Scan Folder", MessageBoxButton.OK, MessageBoxImage.Warning);
            LoadScanLocations(EditorId);
        }
    }

    private void RefreshPlatformList(long? selectId = null)
    {
        Platforms.Clear();
        foreach (var platform in _platformService.GetAllPlatforms())
        {
            Platforms.Add(new PlatformListItemViewModel
            {
                Id = platform.Id,
                Name = platform.Name
            });
        }

        if (selectId is not null)
        {
            SelectedPlatform = Platforms.FirstOrDefault(platform => platform.Id == selectId.Value);
        }
    }

    private void ClearEditor()
    {
        IsEditing = false;
        EditorId = 0;
        EditorName = string.Empty;
        EditorSlug = string.Empty;
        EditorCuratedPath = string.Empty;
        EditorArchivePath = string.Empty;
        ClearScanLocations();
        CollectionEntries.Clear();
        CollectionSetMembers.Clear();
        CollectionSetDetailText = string.Empty;
        SelectedCollectionEntry = null;
        SelectedCollectionSetMember = null;
        _selectedCollectionFileIds = [];
        CollectionSummaryText = string.Empty;
    }
}
