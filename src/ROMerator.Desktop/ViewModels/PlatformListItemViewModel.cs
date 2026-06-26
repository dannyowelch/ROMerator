using CommunityToolkit.Mvvm.ComponentModel;

namespace ROMerator.Desktop.ViewModels;

public partial class PlatformListItemViewModel : ObservableObject
{
    public const long SeparatorId = -1;

    public required long Id { get; init; }

    public required string Name { get; init; }

    public bool IsSeparator { get; init; }

    [ObservableProperty]
    private PlatformScanStatus _scanStatus;

    public string StatusGlyph => ScanStatus switch
    {
        PlatformScanStatus.Scanning => "◉",
        PlatformScanStatus.Completed => "✓",
        PlatformScanStatus.Skipped => "−",
        PlatformScanStatus.Failed => "✕",
        PlatformScanStatus.Cancelled => "⊘",
        _ => string.Empty
    };

    partial void OnScanStatusChanged(PlatformScanStatus value)
    {
        OnPropertyChanged(nameof(StatusGlyph));
        OnPropertyChanged(nameof(StatusToolTip));
    }

    public string StatusToolTip => ScanStatus switch
    {
        PlatformScanStatus.Scanning => "Scanning…",
        PlatformScanStatus.Completed => "Scan complete",
        PlatformScanStatus.Skipped => "Skipped (no enabled scan folders)",
        PlatformScanStatus.Failed => "Scan failed",
        PlatformScanStatus.Cancelled => "Scan cancelled",
        _ => string.Empty
    };
}
