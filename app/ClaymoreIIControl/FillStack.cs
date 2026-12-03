using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl;

/// <summary>v1.16 (user: "the stacks in the tabs look untidy"): a page column of cards. It stacks like a vertical
/// StackPanel, but when the row is taller than its cards (the Grid row is as tall as the taller column) the cards
/// grow so the two columns of a page end on one line instead of a ragged edge.
/// v1.23 (user: "the empty space at the bottom of a card looks bad"): the extra height is shared by all cards of the
/// column, and a card grows by at most <see cref="MaxGrow"/>; a column with much less in it ends earlier instead of
/// one card with a big empty bottom.</summary>
public sealed class FillStack : Panel
{
    /// <summary>The most a card may grow past its own height.</summary>
    public const double MaxGrow = 24;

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
        int shown = 0; double used = 0;
        foreach (UIElement c in InternalChildren)
            if (c.Visibility != Visibility.Collapsed) { shown++; used += c.DesiredSize.Height; }
        double grow = shown > 0 ? Math.Clamp((final.Height - used) / shown, 0, MaxGrow) : 0;
        double y = 0;
        foreach (UIElement c in InternalChildren)
        {
            double h = c.DesiredSize.Height;
            if (c.Visibility != Visibility.Collapsed) h += grow;
            c.Arrange(new Rect(0, y, final.Width, h));
            y += h;
        }
        return final;
    }
}
