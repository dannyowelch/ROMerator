using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ROMerator.Core.Platforms;
using ROMerator.Data;
using ROMerator.Desktop.Services;

namespace ROMerator.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly PlatformService _platformService;
    private readonly IFolderPicker _folderPicker;
    private bool _suppressSlugUpdate;

    public MainViewModel(PlatformService platformService, IFolderPicker folderPicker)
    {
        _platformService = platformService;
        _folderPicker = folderPicker;
    }

    public ObservableCollection<PlatformListItemViewModel> Platforms { get; } = [];

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    private string _databasePath = string.Empty;

    [ObservableProperty]
    private PlatformListItemViewModel? _selectedPlatform;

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
        SavePlatformCommand.NotifyCanExecuteChanged();
        DeletePlatformCommand.NotifyCanExecuteChanged();
        BrowseCuratedPathCommand.NotifyCanExecuteChanged();
        BrowseArchivePathCommand.NotifyCanExecuteChanged();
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
        StatusMessage = $"Editing '{platform.Name}'";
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
    }
}
