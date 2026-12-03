using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ClaymoreIIControl;

/// <summary>v1.17 (user: "more should fit on a full screen, texts stay the same size"): the pages are built as two card
/// columns (a Grid with columns *, 12, * holding a <see cref="FillStack"/> or a card in each). When such a grid is
/// wide enough, its cards are moved, in reading order (left column first, then right), into 3 or 4 columns of about
/// the same height; when it narrows again they go back to two columns (v1.23: the page's own split, unless moving the
/// cards at the border evens the columns out by more than 40 px). Names and events of the cards
/// are untouched (only their parent panel changes).</summary>
public static class CardColumns
{
    const double MinCol = 500, Gap = 12;

    sealed class State
    {
        public required List<(UIElement Container, int Col, List<UIElement>? Items)> Original;
        public string Key = "";
    }

    static readonly Dictionary<Grid, State> _grids = new();

    /// <summary>Finds the two-column card grids under <paramref name="root"/> (pages are created before this) and
    /// keeps them sized to their width.</summary>
    public static void Attach(FrameworkElement root)
    {
        root.Loaded += (_, _) => Scan(root);
        if (root.IsLoaded) Scan(root);
    }

    static void Scan(DependencyObject root)
    {
        foreach (var g in Find(root))
        {
            if (_grids.ContainsKey(g)) continue;
            var orig = new List<(UIElement, int, List<UIElement>?)>();
            foreach (UIElement c in g.Children)
                orig.Add((c, Grid.GetColumn(c), c is FillStack fs ? fs.Children.Cast<UIElement>().ToList() : null));
            _grids[g] = new State { Original = orig };
            g.SizeChanged += (_, e) => { if (e.WidthChanged) Reflow(g); };
            // a card shown or hidden later (e.g. another effect's settings) re-balances the columns
            foreach (var (container, _, items) in orig)
                foreach (var card in items ?? [container])
                    System.ComponentModel.DependencyPropertyDescriptor.FromProperty(UIElement.VisibilityProperty, typeof(UIElement))
                        .AddValueChanged(card, (_, _) => g.Dispatcher.BeginInvoke(() => Reflow(g), System.Windows.Threading.DispatcherPriority.Loaded));
            if (g.ActualWidth > 0) Reflow(g);
        }
    }

    static IEnumerable<Grid> Find(DependencyObject root)
    {
        foreach (var o in LogicalTreeHelper.GetChildren(root))
        {
            if (o is not DependencyObject d) continue;
            if (d is Grid g && IsCardGrid(g)) { yield return g; continue; }
            foreach (var x in Find(d)) yield return x;
        }
    }

    static bool IsCardGrid(Grid g)
    {
        var cd = g.ColumnDefinitions;
        if (cd.Count != 3 || g.RowDefinitions.Count > 1) return false;
        if (!(cd[0].Width.IsStar && cd[0].Width.Value == 1 && cd[2].Width.IsStar && cd[2].Width.Value == 1)) return false;
        if (!(cd[1].Width.IsAbsolute && cd[1].Width.Value == Gap)) return false;
        bool left = false, right = false;
        foreach (UIElement c in g.Children)
        {
            int col = Grid.GetColumn(c);
            if (col == 0) left = true; else if (col == 2) right = true; else return false;
            if (c is not (FillStack or Border)) return false;
        }
        return left && right;
    }

    static void Reflow(Grid g, bool force = false)
    {
        var st = _grids[g];
        double w = g.ActualWidth;
        if (w <= 0) return;
        // every card in reading order: the left column's cards first, then the right column's
        var cards = new List<UIElement>();
        int origLeft = 0;
        foreach (var (container, col, items) in st.Original.OrderBy(o => o.Col))
        {
            var list = items ?? [container];
            cards.AddRange(list);
            if (col == 0) origLeft += list.Count;
        }
        bool Shown(UIElement c) => c.Visibility != Visibility.Collapsed;
        int shown = cards.Count(Shown);
        int cols = Math.Clamp(Math.Min((int)((w + Gap) / (MinCol + Gap)), shown), 2, 4);
        double colW = (w - Gap * (cols - 1)) / cols;
        // hidden cards (Collapsed, e.g. other effects' settings) count 0 and never start a column of their own
        var h = cards.Select(c => { if (!Shown(c)) return 0.0; c.Measure(new Size(colW, double.PositiveInfinity)); return c.DesiredSize.Height; }).ToList();

        // where each column starts (index into cards)
        var starts = new List<int> { 0 };
        if (cols == 2)
        {
            // v1.23 (user: empty space under the cards): keep the page's own two columns unless moving the cards at
            // the border (reading order kept) makes the columns clearly more even
            double total = h.Sum();
            double Diff(int s) => Math.Abs(total - 2 * h.Take(s).Sum());
            int best = origLeft; double bestDiff = Diff(origLeft);
            for (int s = 1; s < cards.Count; s++)
            {
                if (!Shown(cards[s]) || !cards.Take(s).Any(Shown)) continue;
                double d = Diff(s);
                if (d < bestDiff) { best = s; bestDiff = d; }
            }
            starts.Add(Diff(origLeft) - bestDiff > 40 ? best : origLeft);
        }
        else
        {
            // column-major split into columns of about the same height, reading order kept
            double target = h.Sum() / cols;
            int k = 0, placed = 0, inCol = 0; double acc = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                if (Shown(cards[i]))
                {
                    int left = shown - placed;                    // visible cards still to place
                    if (k < cols - 1 && inCol > 0 && (acc + h[i] / 2 > target || left <= cols - 1 - k)) { k++; acc = 0; inCol = 0; starts.Add(i); }
                    placed++; inCol++;
                }
                acc += h[i];
            }
        }
        string key = string.Join(",", starts) + "/" + cols;
        if (key == st.Key && !force) return;
        st.Key = key;

        // take every card out of its current panel and put them into one FillStack per column
        foreach (UIElement c in g.Children.Cast<UIElement>().ToList()) if (c is FillStack f) f.Children.Clear();
        g.Children.Clear();
        g.ColumnDefinitions.Clear();
        for (int c = 0; c < starts.Count; c++)
        {
            var stack = new FillStack();
            int end = c + 1 < starts.Count ? starts[c + 1] : cards.Count;
            for (int i = starts[c]; i < end; i++) stack.Children.Add(cards[i]);
            if (c > 0) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Gap) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(stack, c * 2);
            g.Children.Add(stack);
        }
    }
}
