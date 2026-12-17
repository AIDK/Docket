using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Docket.Desktop.Converters;

/// <summary>View-only: turns an icon resource key (see Themes/Icons.xaml) into its geometry.</summary>
public sealed class ResourceKeyToGeometryConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string key ? Application.Current?.TryFindResource(key) as Geometry : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
