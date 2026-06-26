using CommunityToolkit.Mvvm.ComponentModel;
using ROMerator.Data.Enums;

namespace ROMerator.Desktop.ViewModels;

public partial class CollectionPlatformFolderViewModel : ObservableObject
{
    private readonly Action<CollectionPlatformFolderViewModel> _onChanged;
    private readonly Action<CollectionPlatformFolderViewModel> _onPlatformChanged;

    public CollectionPlatformFolderViewModel(
        Action<CollectionPlatformFolderViewModel> onChanged,
        Action<CollectionPlatformFolderViewModel> onPlatformChanged)
    {
        _onChanged = onChanged;
        _onPlatformChanged = onPlatformChanged;
    }

    public long Id { get; set; }

    public long CollectionId { get; set; }

    public long PlatformId { get; set; }

    public required string PlatformName { get; set; }

    [ObservableProperty]
    private PlatformPickerItem? _selectedPlatform;

    [ObservableProperty]
    private string _relativeFolderPath = string.Empty;

    [ObservableProperty]
    private int _priority;

    [ObservableProperty]
    private bool _isEnabled = true;

    [ObservableProperty]
    private ScanLocationTierHint _tierHint = ScanLocationTierHint.Neutral;

    public string TierHintDisplay => TierHint switch
    {
        ScanLocationTierHint.CuratedSource => "Curated source",
        _ => "Neutral"
    };

    partial void OnSelectedPlatformChanged(PlatformPickerItem? value) => _onPlatformChanged(this);

    partial void OnPriorityChanged(int value) => _onChanged(this);

    partial void OnIsEnabledChanged(bool value) => _onChanged(this);

    partial void OnTierHintChanged(ScanLocationTierHint value)
    {
        OnPropertyChanged(nameof(TierHintDisplay));
        _onChanged(this);
    }
}
