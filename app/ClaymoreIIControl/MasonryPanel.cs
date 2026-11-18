using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ClaymoreIIControl;

/// <summary>v1.9.5 Home layout (user: "cards in the same row take as much space as the tallest"): a 3-column board where
/// every card keeps its own height. Each child spans 1–3 columns (<see cref="SpanProperty"/>); in order, a card goes to
/// the columns where it can sit highest (left first on a tie), like a Pinterest board.</summary>
public sealed class MasonryPanel : Panel
{
    public const int Columns = 3;
    public double Gap { get; set; } = 12;

    public static readonly DependencyProperty SpanProperty = DependencyProperty.RegisterAttached("Span", typeof(int), typeof(MasonryPanel),
        new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsParentMeasure | FrameworkPropertyMetadataOptions.AffectsParentArrange));
    public static int GetSpan(UIElement e) => (int)e.GetValue(SpanProperty);
    public static void SetSpan(UIElement e, int v) => e.SetValue(SpanProperty, Math.Clamp(v, 1, Columns));

    /// <summary>The rectangles of the last arrange, in child order (for drag and drop).</summary>
    public List<Rect> Slots { get; } = new();

    /// <summary>v1.9.5 (user: "they move so quickly"): cards glide to a new place (220 ms). The card being dragged
    /// (<see cref="Pinned"/>) follows the mouse instead.</summary>
    public UIElement? Pinned { get; set; }
    readonly Dictionary<UIElement, Rect> _last = new();

    double ColWidth(double width) => Math.Max(40, (width - Gap * (Columns - 1)) / Columns);
    double SpanWidth(double width, int span) => ColWidth(width) * span + Gap * (span - 1);

    List<Rect> Pack(double width, Func<UIElement, double, double> height)
    {
        var tops = new double[Columns];
        var rects = new List<Rect>();
        double cw = ColWidth(width);
        foreach (UIElement child in InternalChildren)
        {
            int span = Math.Clamp(GetSpan(child), 1, Columns);
            if (child.Visibility == Visibility.Collapsed) { rects.Add(Rect.Empty); continue; }
            int best = 0; double bestTop = double.MaxValue;
            for (int c = 0; c + span <= Columns; c++)
            {
                double top = 0;
                for (int k = c; k < c + span; k++) top = Math.Max(top, tops[k]);
                if (top < bestTop - 0.5) { bestTop = top; best = c; }
            }
            double w = SpanWidth(width, span), h = height(child, w);
            rects.Add(new Rect(best * (cw + Gap), bestTop, w, h));
            for (int k = best; k < best + span; k++) tops[k] = bestTop + h + Gap;
        }
        return rects;
    }

    public static void Glide(UIElement child, double dx, double dy)
    {
        // continue from where a running glide is now, so quick changes don't jump
        if (child.RenderTransform is TranslateTransform cur && !cur.IsFrozen) { dx += cur.X; dy += cur.Y; }
        var t = new TranslateTransform(dx, dy);
        child.RenderTransform = t;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(dx, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(dy, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
    }

    protected override Size MeasureOverride(Size available)
    {
        double width = double.IsInfinity(available.Width) ? 900 : available.Width;
        var rects = Pack(width, (c, w) => { c.Measure(new Size(w, double.PositiveInfinity)); return c.DesiredSize.Height; });
        double bottom = rects.Where(r => !r.IsEmpty).Select(r => r.Bottom).DefaultIfEmpty(0).Max();
        return new Size(width, bottom);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var rects = Pack(final.Width, (c, w) => { c.Measure(new Size(w, double.PositiveInfinity)); return c.DesiredSize.Height; });
        Slots.Clear(); Slots.AddRange(rects);
        int i = 0;
        foreach (UIElement child in InternalChildren)
        {
            var r = rects[i++];
            if (r.IsEmpty) continue;
            child.Arrange(r);
            if (_last.TryGetValue(child, out var old) && child != Pinned && (Math.Abs(old.X - r.X) > 0.5 || Math.Abs(old.Y - r.Y) > 0.5))
                Glide(child, old.X - r.X, old.Y - r.Y);
            _last[child] = r;
        }
        foreach (var gone in _last.Keys.Where(k => !InternalChildren.Contains(k)).ToList()) _last.Remove(gone);
        return final;
    }
}
