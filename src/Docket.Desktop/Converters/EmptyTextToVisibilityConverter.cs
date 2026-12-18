using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Docket.Desktop.Converters;

/// <summary>View-only: visible when the text is empty (used for the grey hint inside a search box).</summary>
public sealed class EmptyTextToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => string.IsNullOrEmpty(value as string) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
