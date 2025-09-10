using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace MediaEditWPF.Converters;

[ValueConversion(typeof(bool), typeof(Visibility))]
public class BooleanToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool boolValue = (value is bool b) ? b : false;
        if (parameter is string s && s.Equals("inverse", StringComparison.OrdinalIgnoreCase))
        {
            boolValue = !boolValue;
        }
        return boolValue ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}