// Converters/MultiBindingDebugConverter.cs
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Data;

namespace MediaEditWPF.Converters;

public class MultiBindingDebugConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        // Format the values into a readable string
        // UnsetValue indicates a failed binding
        var stringValues = values.Select(v => (v == DependencyProperty.UnsetValue || v == null) ? "FAIL" : v.ToString());
        return string.Join(" | ", stringValues);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}