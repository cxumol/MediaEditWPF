using System;
using System.Globalization;
using System.Windows.Data;

namespace MediaEditWPF.Converters;

public class MultiBindingConverter : IMultiValueConverter
{
    public static readonly MultiBindingConverter Instance = new();

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        return values.Clone(); // Return a copy of the values array
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}