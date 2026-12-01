using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl;

/// <summary>v1.16 (user: "the stacks in the tabs look untidy"): a page column of cards. It stacks like a vertical
/// StackPanel, but its last card grows down to the bottom of the row, so the two columns of a page end on one line
/// instead of a ragged edge (the Grid row is as tall as the taller column).</summary>
public sealed class FillStack : Panel
{
    protected override Size MeasureOverride(Size available)
    {
        double w = 0, h = 0;
        foreach (UIElement c in InternalChildren)
        {
            c.Measure(new Size(available.Width, double.PositiveInfinity));
            w = Math.Max(w, c.DesiredSize.Width); h += c.DesiredSize.Height;
        }
        return new Size(w, h);
    }

    protected override Size ArrangeOverride(Size final)
    {
        UIElement? last = null;
        foreach (UIElement c in InternalChildren) if (c.Visibility != Visibility.Collapsed) last = c;
        double y = 0;
        foreach (UIElement c in InternalChildren)
        {
            double h = c.DesiredSize.Height;
            if (c == last) h = Math.Max(h, final.Height - y);
            c.Arrange(new Rect(0, y, final.Width, h));
            y += h;
        }
        return final;
    }
}
