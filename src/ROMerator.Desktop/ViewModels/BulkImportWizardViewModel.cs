using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomCollections;
using ROMerator.Core.ScanLocations;
using ROMerator.Desktop.Services;

namespace ROMerator.Desktop.ViewModels;

public partial class BulkImportWizardViewModel : ObservableObject
{
    private readonly RomCollectionImportService _importService;
    private readonly PlatformService _platformService;
    private readonly IFolderPicker _folderPicker;

    public BulkImportWizardViewModel(
        RomCollectionImportService importService,
        PlatformService platformService,
        IFolderPicker folderPicker)
    {
        _importService = importService;
        _platformService = platformService;
        _folderPicker = folderPicker;
        BuildPlatformOptions();
    }

    public ObservableCollection<BulkImportRowViewModel> Rows { get; } = [];

    public ObservableCollection<PlatformPickerItem> PlatformOptions { get; } = [];

    public RomCollectionImportResult? Result { get; private set; }

    [ObservableProperty]
    private string _rootPath = string.Empty;

    [ObservableProperty]
    private string _collectionName = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _summaryText = "Browse to a folder containing platform subfolders.";

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [RelayCommand]
    private void BrowseRootFolder()
    {
        var selected = _folderPicker.PickFolder(string.IsNullOrWhiteSpace(RootPath) ? null : RootPath);
        if (selected is null)
        {
            return;
        }

        RootPath = selected;
        if (string.IsNullOrWhiteSpace(CollectionName))
        {
            CollectionName = Path.GetFileName(selected.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        }

        LoadPreview();
    }

    [RelayCommand(CanExecute = nameof(CanImport))]
    private void Import(Window window)
    {
        try
        {
            var requests = Rows
                .Where(row => row.IsIncluded && row.SelectedPlatform?.PlatformId is not null)
                .Select(row => new ScanFolderImportRequestItem
                {
                    FolderPath = row.FolderPath,
                    PlatformId = row.SelectedPlatform!.PlatformId
                })
                .ToList();

            var name = string.IsNullOrWhiteSpace(CollectionName)
                ? Path.GetFileName(RootPath)
                : CollectionName.Trim();

            Result = _importService.Apply(name, RootPath, requests, Description);
            StatusMessage = BuildResultMessage(Result);
            window.DialogResult = true;
            window.Close();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Import Collection", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    private void Cancel(Window window)
    {
        window.DialogResult = false;
        window.Close();
    }

    private bool CanImport() =>
        !string.IsNullOrWhiteSpace(RootPath)
        && Rows.Any(row => row.IsIncluded && row.SelectedPlatform?.PlatformId is not null);

    private void LoadPreview()
    {
        Rows.Clear();
        StatusMessage = string.Empty;

        try
        {
            var previewItems = _importService.BuildPreview(RootPath);
            foreach (var item in previewItems)
            {
                var selectedPlatform = item.SuggestedPlatformId is null
                    ? PlatformOptions.First(option => option.PlatformId is null)
                    : PlatformOptions.FirstOrDefault(option => option.PlatformId == item.SuggestedPlatformId)
                      ?? PlatformOptions.First(option => option.PlatformId is null);

                Rows.Add(new BulkImportRowViewModel
                {
                    FolderName = item.FolderName,
                    FolderPath = item.FolderPath,
                    IsIncluded = item.SuggestImport,
                    SelectedPlatform = selectedPlatform,
                    WasAutoMatched = item.SuggestedPlatformId is not null,
                    MatchStatus = BuildMatchStatus(item),
                    Changed = OnRowChanged
                });
            }

            UpdateSummary();
        }
        catch (Exception ex)
        {
            SummaryText = "Could not read the selected folder.";
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Import Collection", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void BuildPlatformOptions()
    {
        PlatformOptions.Clear();
        PlatformOptions.Add(PlatformPickerItem.CreateNone());

        foreach (var platform in _platformService.GetAllPlatforms())
        {
            PlatformOptions.Add(new PlatformPickerItem
            {
                PlatformId = platform.Id,
                DisplayName = $"{platform.Name} ({platform.Slug})"
            });
        }
    }

    private void UpdateSummary()
    {
        var mappedCount = Rows.Count(row => row.IsIncluded && row.SelectedPlatform?.PlatformId is not null);
        SummaryText = Rows.Count == 0
            ? "No subfolders were found in the selected directory."
            : $"{mappedCount} of {Rows.Count} folder(s) will be imported. Review mappings before continuing.";
        ImportCommand.NotifyCanExecuteChanged();
    }

    partial void OnRootPathChanged(string value) => ImportCommand.NotifyCanExecuteChanged();

    partial void OnCollectionNameChanged(string value) => ImportCommand.NotifyCanExecuteChanged();

    internal void OnRowChanged()
    {
        UpdateSummary();
    }

    private static string BuildMatchStatus(ScanFolderImportPreviewItem item)
    {
        if (item.SuggestedPlatformId is null)
        {
            return "Unmatched";
        }

        var status = $"Auto-matched ({item.MatchReason})";
        if (item.IsPlaceholderFolder)
        {
            status += $" — skipped: {item.PlaceholderReason}";
        }

        return status;
    }

    private static string BuildResultMessage(RomCollectionImportResult result)
    {
        var message = $"Added {result.AddedCount} platform folder(s) to the collection.";
        if (result.SkippedDuplicateCount > 0)
        {
            message += $" Skipped {result.SkippedDuplicateCount} duplicate(s).";
        }

        return message;
    }
}
