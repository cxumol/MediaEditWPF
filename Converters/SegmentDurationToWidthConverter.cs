using System;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Data;
using System.Globalization;

namespace MediaEditWPF.Converters;

/// <summary>
/// Converts start and end TimeSpan to a width (double)
/// Expects MultiBinding with the following values:
/// [0]: Start TimeSpan.
/// [1]: End TimeSpan.
/// [2]: The total duration of the media in milliseconds (long).
/// [3]: The actual width of the container (e.g., the Canvas).
/// </summary>
public class SegmentDurationToWidthConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 4 ||
            !(values[0] is TimeSpan startTime) ||
            !(values[1] is TimeSpan endTime) ||
            !(values[2] is long totalDuration) ||
            !(values[3] is double containerWidth))
        {
            return 0.0;
        }

        if (endTime <= startTime || totalDuration == 0 || containerWidth == 0)
        {
            return 0.0;
        }

        var segmentDurationMs = (endTime - startTime).TotalMilliseconds;
        var width = (segmentDurationMs / totalDuration) * containerWidth;

        return Math.Max(0, width);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}