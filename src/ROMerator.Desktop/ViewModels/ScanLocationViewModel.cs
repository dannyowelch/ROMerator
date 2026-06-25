using CommunityToolkit.Mvvm.ComponentModel;
using ROMerator.Data.Enums;

namespace ROMerator.Desktop.ViewModels;

public partial class ScanLocationViewModel : ObservableObject
{
    private readonly Action<ScanLocationViewModel> _onChanged;

    public ScanLocationViewModel(Action<ScanLocationViewModel> onChanged)
    {
        _onChanged = onChanged;
    }

    public long Id { get; init; }

    public long PlatformId { get; init; }

    [ObservableProperty]
    private string _path = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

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

    partial void OnPriorityChanged(int value) => _onChanged(this);

    partial void OnDescriptionChanged(string value) => _onChanged(this);

    partial void OnIsEnabledChanged(bool value) => _onChanged(this);

    partial void OnTierHintChanged(ScanLocationTierHint value)
    {
        OnPropertyChanged(nameof(TierHintDisplay));
        _onChanged(this);
    }
}
