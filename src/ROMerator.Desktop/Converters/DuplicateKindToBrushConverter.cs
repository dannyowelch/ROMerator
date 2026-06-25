using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ROMerator.Core.Collection;

namespace ROMerator.Desktop.Converters;

public sealed class DuplicateKindToBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not DuplicateKind duplicateKind || duplicateKind == DuplicateKind.None)
        {
            return Brushes.Transparent;
        }

        var resourceKey = duplicateKind switch
        {
            DuplicateKind.Hash => "Brush.DuplicateHash",
            DuplicateKind.SimilarFilename => "Brush.DuplicateNameSize",
            _ => null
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
