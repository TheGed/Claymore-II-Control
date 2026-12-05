using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl;

/// <summary>v1.24 (GPT spec A §3.17): segmented groups. Seg.Corner is each segment's corner radius (first: rounded left,
/// last: rounded right, middle: square), so the group reads as one 6-radius outline with shared 1 px separators.
/// Seg.Apply(panel) sets them on a panel's visible RadioButtons; Seg.Auto="True" on a panel does it when it loads.</summary>
public static class Seg
{
    public static readonly DependencyProperty CornerProperty = DependencyProperty.RegisterAttached("Corner", typeof(CornerRadius), typeof(Seg), new(new CornerRadius(6)));
    public static CornerRadius GetCorner(DependencyObject d) => (CornerRadius)d.GetValue(CornerProperty);
    public static void SetCorner(DependencyObject d, CornerRadius v) => d.SetValue(CornerProperty, v);

    public static readonly DependencyProperty AutoProperty = DependencyProperty.RegisterAttached("Auto", typeof(bool), typeof(Seg), new(false, (d, e) =>
    {
        if (d is Panel p && (bool)e.NewValue) p.Loaded += (_, _) => Apply(p);
    }));
    public static bool GetAuto(DependencyObject d) => (bool)d.GetValue(AutoProperty);
    public static void SetAuto(DependencyObject d, bool v) => d.SetValue(AutoProperty, v);

    public static void Apply(Panel p)
    {
        var items = p.Children.OfType<RadioButton>().Where(r => r.Visibility == Visibility.Visible).ToList();
        for (int i = 0; i < items.Count; i++)
            SetCorner(items[i], items.Count == 1 ? new CornerRadius(6) : i == 0 ? new CornerRadius(6, 0, 0, 6) : i == items.Count - 1 ? new CornerRadius(0, 6, 6, 0) : new CornerRadius(0));
    }
}
