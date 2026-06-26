using CommunityToolkit.Mvvm.ComponentModel;

namespace ROMerator.Desktop.ViewModels;

public partial class CollectionUnmappedFolderViewModel : ObservableObject
{
    public required string FolderName { get; init; }

    public required string FolderPath { get; init; }

    [ObservableProperty]
    private PlatformPickerItem? _selectedPlatform;

    [ObservableProperty]
    private string _matchStatus = string.Empty;

    public Action<CollectionUnmappedFolderViewModel>? Changed { get; init; }

    partial void OnSelectedPlatformChanged(PlatformPickerItem? value) => Changed?.Invoke(this);
}
