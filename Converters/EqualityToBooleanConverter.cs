using System.Globalization;
using System.Windows.Data;

namespace MediaEditWPF.Converters;

/// <summary>
/// singleton `return true if val1==val2`
/// to check the active RadioButton
/// </summary>
public class EqualityToBooleanConverter : IMultiValueConverter
{
    public static readonly EqualityToBooleanConverter Instance = new();

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values == null || values.Length < 2) return false;
        return Equals(values[0], values[1]);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    { // just to handle the state change.
        return [Binding.DoNothing, Binding.DoNothing];
    }
}