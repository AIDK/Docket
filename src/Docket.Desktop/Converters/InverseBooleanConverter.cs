using System.Globalization;
using System.Windows.Data;

namespace Docket.Desktop.Converters;

/// <summary>Two-way "not": lets the Monday radio button share the Friday boolean.</summary>
public sealed class InverseBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b ? !b : Binding.DoNothing;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b ? !b : Binding.DoNothing;
}
