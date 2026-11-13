using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace ClaymoreIIControl.Services;

/// <summary>Shows a key name (kept as the list item) as what its key cap says on the current Windows layout.</summary>
public sealed class KeyDisplayConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string s ? KeyboardLayout.DisplayName(s) : value;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;

    /// <summary>Item template for a ComboBox whose items are key names.</summary>
    public static DataTemplate Template()
    {
        var tb = new FrameworkElementFactory(typeof(TextBlock));
        tb.SetBinding(TextBlock.TextProperty, new Binding { Converter = new KeyDisplayConverter() });
        return new DataTemplate { VisualTree = tb };
    }
}
