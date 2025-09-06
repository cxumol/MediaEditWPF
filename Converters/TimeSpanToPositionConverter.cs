using System.Diagnostics;
using System.Globalization;
using System.Windows.Data;
using System.Windows;


namespace MediaEditWPF.Converters;

/// <summary>
/// Converts a TimeSpan value to a horizontal position (double) on a Canvas.
/// Expects MultiBinding with the following values:
/// [0]: The TimeSpan value to convert (e.g., segment's StartTime).
/// [1]: The total duration of the media in milliseconds (long).
/// [2]: The actual width of the container (e.g., the Canvas).
/// </summary>
public class TimeSpanToPositionConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        // var debugVals = string.Join(", ", values.Select(v => v == DependencyProperty.UnsetValue ? "UnsetValue" : v?.ToString() ?? "null"));
        // Debug.WriteLine($"[TimeSpanToPositionConverter] Input: {debugVals}");
        if (values.Length < 3 ||
            !(values[0] is TimeSpan startTime) ||
            !(values[1] is long totalDuration) ||
            !(values[2] is double containerWidth))
        {
            return 0.0;
        }

        if (totalDuration == 0 || containerWidth == 0)
        {
            return 0.0;
        }

        double position = (startTime.TotalMilliseconds / totalDuration) * containerWidth;
        // debugVals = string.Join(", ", startTime.TotalMilliseconds, totalDuration, containerWidth, position);
        // Debug.WriteLine($"[TimeSpanToPositionConverter] Converts: {debugVals}");
        if (double.IsNaN(position) || double.IsInfinity(position))
        {
            return 0.0;
        }
        return position;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}