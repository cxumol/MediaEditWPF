using System.Windows;

namespace MediaEditWPF.Utils;

/// <summary>
/// A proxy object that can be used as a stable binding source within a DataTemplate
/// to access a DataContext from outside the template's scope.
/// </summary>
public class BindingProxy : Freezable
{
    // Override for the Freezable pattern.
    protected override Freezable CreateInstanceCore()
    {
        return new BindingProxy();
    }

    // The dependency property to hold the data we want to proxy.
    public object Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public static readonly DependencyProperty DataProperty =
        DependencyProperty.Register(nameof(Data), typeof(object), typeof(BindingProxy), new UIPropertyMetadata(null));
}