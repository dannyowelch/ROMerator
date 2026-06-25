using CommunityToolkit.Mvvm.ComponentModel;

namespace ROMerator.Desktop.ViewModels;

public partial class RomCollectionListItemViewModel : ObservableObject
{
    public required long Id { get; init; }

    public required string Name { get; init; }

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
        PlatformScanStatus.Skipped => "Skipped (no enabled platform folders)",
        PlatformScanStatus.Failed => "Scan failed",
        PlatformScanStatus.Cancelled => "Scan cancelled",
        _ => string.Empty
    };
}
