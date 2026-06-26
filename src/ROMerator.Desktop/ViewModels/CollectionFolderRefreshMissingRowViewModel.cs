using CommunityToolkit.Mvvm.ComponentModel;
using ROMerator.Core.RomCollections;

namespace ROMerator.Desktop.ViewModels;

public partial class CollectionFolderRefreshMissingRowViewModel : ObservableObject
{
    public required long MappingId { get; init; }

    public required string RelativeFolderPath { get; init; }

    public required string PlatformName { get; init; }

    [ObservableProperty]
    private FolderSyncReplacementOption? _selectedReplacement;

    public List<FolderSyncReplacementOption> ReplacementOptions { get; private set; } = [];

    partial void OnSelectedReplacementChanged(FolderSyncReplacementOption? value) =>
        SelectionChanged?.Invoke(this);

    public Action<CollectionFolderRefreshMissingRowViewModel>? SelectionChanged { get; init; }

    public CollectionFolderSyncPairing? ToPairing()
    {
        if (SelectedReplacement?.Kind != FolderSyncReplacementKind.Rename
            || string.IsNullOrWhiteSpace(SelectedReplacement.NewFolderName))
        {
            return null;
        }

        return new CollectionFolderSyncPairing(MappingId, SelectedReplacement.NewFolderName);
    }

    public bool HasResolvedAction =>
        SelectedReplacement?.Kind is FolderSyncReplacementKind.Remove
            or FolderSyncReplacementKind.Rename;

    internal void SetReplacementOptions(IReadOnlyList<FolderSyncReplacementOption> options)
    {
        ReplacementOptions = options.ToList();
        OnPropertyChanged(nameof(ReplacementOptions));

        if (SelectedReplacement is not null
            && !ReplacementOptions.Any(option => OptionsEqual(option, SelectedReplacement)))
        {
            SelectedReplacement = FolderSyncReplacementOption.CreatePrompt();
        }
    }

    private static bool OptionsEqual(FolderSyncReplacementOption left, FolderSyncReplacementOption right) =>
        left.Kind == right.Kind
        && string.Equals(left.NewFolderName, right.NewFolderName, StringComparison.OrdinalIgnoreCase);
}
