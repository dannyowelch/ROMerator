using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ROMerator.Core.RomCollections;

namespace ROMerator.Desktop.ViewModels;

public partial class CollectionFolderRefreshViewModel : ObservableObject
{
    private readonly CollectionFolderSyncService _syncService;
    private readonly long _collectionId;
    private readonly string _rootPath;
    private readonly CollectionFolderSyncPreview _preview;

    public CollectionFolderRefreshViewModel(
        CollectionFolderSyncService syncService,
        long collectionId,
        string rootPath,
        CollectionFolderSyncPreview preview)
    {
        _syncService = syncService;
        _collectionId = collectionId;
        _rootPath = rootPath;
        _preview = preview;

        foreach (var missing in preview.MissingMappings)
        {
            MissingRows.Add(new CollectionFolderRefreshMissingRowViewModel
            {
                MappingId = missing.MappingId,
                RelativeFolderPath = missing.RelativeFolderPath,
                PlatformName = missing.PlatformName,
                SelectedReplacement = FolderSyncReplacementOption.CreatePrompt(),
                SelectionChanged = OnMissingRowSelectionChanged
            });
        }

        foreach (var folder in preview.NewFolders)
        {
            NewFolders.Add(new CollectionFolderRefreshNewRowViewModel
            {
                FolderName = folder.FolderName,
                FolderPath = folder.FolderPath
            });
        }

        RefreshReplacementOptions();
        UpdateSummary();
    }

    public ObservableCollection<CollectionFolderRefreshMissingRowViewModel> MissingRows { get; } = [];

    public ObservableCollection<CollectionFolderRefreshNewRowViewModel> NewFolders { get; } = [];

    public bool HasMissingRows => MissingRows.Count > 0;

    public bool HasNewFolders => NewFolders.Count > 0;

    [ObservableProperty]
    private string _summaryText = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public CollectionFolderSyncResult? Result { get; private set; }

    [RelayCommand(CanExecute = nameof(CanApply))]
    private void Apply(Window window)
    {
        try
        {
            var pairings = MissingRows
                .Select(row => row.ToPairing())
                .Where(pairing => pairing is not null)
                .Cast<CollectionFolderSyncPairing>()
                .ToList();

            Result = _syncService.Commit(_collectionId, _rootPath, _preview, pairings);
            window.DialogResult = true;
            window.Close();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Apply Folder Changes", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    private void Cancel(Window window)
    {
        window.DialogResult = false;
        window.Close();
    }

    private bool CanApply() =>
        MissingRows.Count == 0 || MissingRows.All(row => row.HasResolvedAction);

    private void OnMissingRowSelectionChanged(CollectionFolderRefreshMissingRowViewModel row)
    {
        RefreshReplacementOptions();
        UpdateSummary();
        ApplyCommand.NotifyCanExecuteChanged();
    }

    private void RefreshReplacementOptions()
    {
        foreach (var row in MissingRows)
        {
            var claimedByOthers = MissingRows
                .Where(other => other.MappingId != row.MappingId)
                .Select(other => other.SelectedReplacement)
                .Where(option => option?.Kind == FolderSyncReplacementKind.Rename)
                .Select(option => option!.NewFolderName!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var options = new List<FolderSyncReplacementOption>
            {
                FolderSyncReplacementOption.CreatePrompt(),
                FolderSyncReplacementOption.CreateRemove()
            };

            foreach (var folder in _preview.NewFolders)
            {
                if (!claimedByOthers.Contains(folder.FolderName))
                {
                    options.Add(FolderSyncReplacementOption.CreateRename(folder.FolderName));
                }
            }

            row.SetReplacementOptions(options);
        }

        var claimedNewFolders = MissingRows
            .Select(row => row.SelectedReplacement)
            .Where(option => option?.Kind == FolderSyncReplacementKind.Rename)
            .Select(option => option!.NewFolderName!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        UpdateNewFolderStatuses(claimedNewFolders);
    }

    private void UpdateNewFolderStatuses(IReadOnlySet<string> claimedNewFolders)
    {
        var renameTargets = MissingRows
            .Select(row => row.ToPairing())
            .Where(pairing => pairing is not null)
            .ToDictionary(
                pairing => pairing!.NewFolderName,
                pairing => MissingRows.First(row => row.MappingId == pairing!.MissingMappingId).RelativeFolderPath,
                StringComparer.OrdinalIgnoreCase);

        foreach (var folder in NewFolders)
        {
            if (renameTargets.TryGetValue(folder.FolderName, out var mappedFrom))
            {
                folder.AfterApplyDisplay = $"Rename \"{mappedFrom}\" to this folder";
            }
            else
            {
                folder.AfterApplyDisplay = "Add as unmapped folder";
            }
        }
    }

    private void UpdateSummary()
    {
        if (_preview.MissingMappings.Count == 0 && _preview.NewFolders.Count == 0)
        {
            SummaryText = "No folder changes were detected.";
            return;
        }

        var parts = new List<string>();
        if (_preview.UnchangedCount > 0)
        {
            parts.Add($"{_preview.UnchangedCount} unchanged");
        }

        if (_preview.MissingMappings.Count > 0)
        {
            parts.Add($"{_preview.MissingMappings.Count} missing mapped folder(s)");
        }

        if (_preview.NewFolders.Count > 0)
        {
            parts.Add($"{_preview.NewFolders.Count} new folder(s) on disk");
        }

        SummaryText =
            "Review the changes below. For each missing mapped folder, choose whether it was renamed to a new " +
            "folder or removed from the collection. Unpaired new folders will appear as unmapped after applying." +
            (parts.Count == 0 ? string.Empty : $" ({string.Join(", ", parts)})");
    }
}

public partial class CollectionFolderRefreshNewRowViewModel : ObservableObject
{
    public required string FolderName { get; init; }

    public required string FolderPath { get; init; }

    [ObservableProperty]
    private string _afterApplyDisplay = "Add as unmapped folder";
}
