using CommunityToolkit.Mvvm.ComponentModel;

namespace ROMerator.Desktop.ViewModels;

public partial class BulkImportRowViewModel : ObservableObject
{
    public required string FolderName { get; init; }

    public required string FolderPath { get; init; }

    [ObservableProperty]
    private bool _isIncluded;

    [ObservableProperty]
    private PlatformPickerItem? _selectedPlatform;

    [ObservableProperty]
    private string _matchStatus = string.Empty;

    public Action? Changed { get; init; }

    public bool WasAutoMatched { get; init; }

    partial void OnIsIncludedChanged(bool value) => Changed?.Invoke();

    partial void OnSelectedPlatformChanged(PlatformPickerItem? value)
    {
        if (!WasAutoMatched && value?.PlatformId is not null && !IsIncluded)
        {
            IsIncluded = true;
        }

        Changed?.Invoke();
    }
}
