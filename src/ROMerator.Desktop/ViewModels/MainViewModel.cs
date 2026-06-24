using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ROMerator.Core.Platforms;
using ROMerator.Core.ScanLocations;
using ROMerator.Data;
using ROMerator.Data.Enums;
using ROMerator.Desktop.Services;

namespace ROMerator.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly PlatformService _platformService;
    private readonly ScanLocationService _scanLocationService;
    private readonly IFolderPicker _folderPicker;
    private bool _suppressSlugUpdate;
    private bool _suppressScanLocationUpdate;

    public MainViewModel(
        PlatformService platformService,
        ScanLocationService scanLocationService,
        IFolderPicker folderPicker)
    {
        _platformService = platformService;
        _scanLocationService = scanLocationService;
        _folderPicker = folderPicker;
    }

    public ObservableCollection<PlatformListItemViewModel> Platforms { get; } = [];

    public ObservableCollection<ScanLocationViewModel> ScanLocations { get; } = [];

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

    public bool CanManageScanLocations => IsEditing && EditorId != 0;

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
        OnPropertyChanged(nameof(CanManageScanLocations));
        SavePlatformCommand.NotifyCanExecuteChanged();
        DeletePlatformCommand.NotifyCanExecuteChanged();
        BrowseCuratedPathCommand.NotifyCanExecuteChanged();
        BrowseArchivePathCommand.NotifyCanExecuteChanged();
        AddScanLocationCommand.NotifyCanExecuteChanged();
        RemoveScanLocationCommand.NotifyCanExecuteChanged();
    }

    partial void OnEditorIdChanged(long value)
    {
        OnPropertyChanged(nameof(CanManageScanLocations));
        AddScanLocationCommand.NotifyCanExecuteChanged();
        RemoveScanLocationCommand.NotifyCanExecuteChanged();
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
            OnPropertyChanged(nameof(CanManageScanLocations));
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
            StatusMessage = $"Removed scan folder from '{EditorName}'";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Remove Scan Folder", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool CanRemoveScanLocation() => CanManageScanLocations && SelectedScanLocation is not null;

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
        StatusMessage = $"Editing '{platform.Name}'";
    }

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
    }
}
