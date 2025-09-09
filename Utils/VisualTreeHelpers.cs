using System.Windows;
using System.Windows.Media;

namespace MediaEditWPF.Utils;

public static class VisualTreeHelpers
{
    public static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
    {
        do
        {
            if (current is T ancestor) return ancestor;
            current = VisualTreeHelper.GetParent(current);
        }
        while (current != null);
        return null;
    }
}