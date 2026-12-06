using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl;

/// <summary>v1.25 (owner: "symmetric, equal gaps, by the item sizes and the screen size"): lays its children out in one
/// row, each as wide as it needs, the first at the left edge, the last at the right edge and the same gap between every
/// two. When the row is too narrow, the widest items give up width first (their texts trim), the short ones keep theirs.</summary>
public sealed class SpreadPanel : Panel
{
    double[] _w = [];

    protected override Size MeasureOverride(Size available)
    {
        var kids = InternalChildren;
        int n = kids.Count;
        var want = new double[n];
        double h = 0, sum = 0;
        for (int i = 0; i < n; i++)
        {
            kids[i].Measure(new Size(double.PositiveInfinity, available.Height));
            want[i] = kids[i].DesiredSize.Width; sum += want[i];
        }
        _w = (double[])want.Clone();
        if (!double.IsInfinity(available.Width) && sum > available.Width && n > 0)
        {
            // water-filling: a cap so that sum(min(want, cap)) == available
            var sorted = want.OrderBy(x => x).ToArray();
            double left = available.Width, cap = 0; int rest = n;
            foreach (double x in sorted)
            {
                if (x * rest <= left) { left -= x; rest--; continue; }
                cap = left / rest; break;
            }
            for (int i = 0; i < n; i++) _w[i] = Math.Min(want[i], cap);
        }
        // Measure again with a smaller width only when an item really has to give some up. A child is later
        // re-measured alone with its last width, so a finite width here would freeze it: "Wireless" -> "Not connected"
        // stayed as wide as "Wireless" and trimmed, and the signal pill next to it got no room.
        for (int i = 0; i < n; i++)
        {
            if (_w[i] < want[i]) { kids[i].Measure(new Size(_w[i], available.Height)); }
            h = Math.Max(h, kids[i].DesiredSize.Height);
        }
        return new Size(double.IsInfinity(available.Width) ? _w.Sum() : available.Width, h);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var kids = InternalChildren;
        int n = kids.Count;
        if (n == 0 || _w.Length != n) return final;
        double gap = n > 1 ? Math.Max(0, (final.Width - _w.Sum()) / (n - 1)) : 0, x = 0;
        for (int i = 0; i < n; i++)
        {
            kids[i].Arrange(new Rect(x, 0, _w[i], final.Height));
            x += _w[i] + gap;
        }
        return final;
    }
}
