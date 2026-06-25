using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ROMerator.Desktop.ViewModels;

namespace ROMerator.Desktop.Converters;

public sealed class PlatformScanStatusToBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not PlatformScanStatus status)
        {
            return Brushes.Transparent;
        }

        var mode = parameter as string ?? "Indicator";
        var resourceKey = mode switch
        {
            "Row" => status switch
            {
                PlatformScanStatus.Scanning => "Brush.ScanRowScanning",
                PlatformScanStatus.Completed => "Brush.ScanRowComplete",
                PlatformScanStatus.Failed => "Brush.ScanRowFailed",
                PlatformScanStatus.Cancelled => "Brush.ScanRowCancelled",
                PlatformScanStatus.Skipped => "Brush.ScanRowSkipped",
                _ => null
            },
            _ => status switch
            {
                PlatformScanStatus.Scanning => "Brush.ScanActive",
                PlatformScanStatus.Completed => "Brush.ScanComplete",
                PlatformScanStatus.Failed => "Brush.ScanFailed",
                PlatformScanStatus.Cancelled => "Brush.ScanCancelled",
                PlatformScanStatus.Skipped => "Brush.ScanSkipped",
                _ => "Brush.Muted"
            }
        };

        if (resourceKey is not null
            && Application.Current.TryFindResource(resourceKey) is Brush brush)
        {
            return brush;
        }

        return Brushes.Transparent;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
