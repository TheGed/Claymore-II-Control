using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.24 keyboard-style leftovers from GPT's specs (design1/ in the v1.23 notes): ISO Enter drawn as one stepped
/// silhouette, the confirmed-dock witness mark, Key Atlas registration crosses, Porcelain's one-piece case.</summary>
public partial class MainWindow
{
    /// <summary>Set from STATUS: the numpad side was reported by the keyboard now (not only remembered from last time).</summary>
    bool _dockConfirmed;
    /// <summary>Transparent hit targets that stand in for a drawn cap (ISO Enter's two pieces): ResetKeyBorders keeps them bare.</summary>
    readonly HashSet<Border> _ghostCaps = new();

    /// <summary>The dock's confirmation changed: the case is drawn again (rare: connect / disconnect).</summary>
    void ShowDockMark()
    {
        if (_side is "left" or "right" && KeyCanvas.Children.Count > 0) BuildKeys(_side);
    }

    // ---- ISO Enter ------------------------------------------------------------------------------------------------------
    /// <summary>The two pitch rectangles of the tall ISO Enter (upper wide piece, lower narrow piece), or null on ANSI.</summary>
    static (Rect Up, Rect Lo)? IsoEnter(IReadOnlyList<KeyRect> keys)
    {
        var e = keys.Where(k => k.Name == "Enter").ToList();
        if (e.Count != 2) return null;
        var up = e[0].Y <= e[1].Y ? e[0] : e[1];
        var lo = ReferenceEquals(up, e[0]) ? e[1] : e[0];
        return (new Rect(up.X * Unit, up.Y * Unit + PreviewTop, up.W * Unit, up.H * Unit),
                new Rect(lo.X * Unit, lo.Y * Unit + PreviewTop, lo.W * Unit, lo.H * Unit));
    }

    /// <summary>The union of the two pitch rectangles inset per side (l, t, r, b; negative = outward), rounded: convex
    /// corners <paramref name="rc"/>, the step's concave corner <paramref name="rcc"/>.</summary>
    static Geometry IsoGeo((Rect Up, Rect Lo) p, double l, double t, double r, double b, double rc, double rcc)
    {
        double ux = p.Up.Left, uy = p.Up.Top, rx = p.Up.Right, uy2 = p.Up.Bottom, lx = p.Lo.Left, ly2 = p.Lo.Bottom;
        var pts = new[] { new Point(ux + l, uy + t), new Point(rx - r, uy + t), new Point(rx - r, ly2 - b), new Point(lx + l, ly2 - b),
                          new Point(lx + l, uy2 - b), new Point(ux + l, uy2 - b) };
        var radii = new[] { rc, rc, rc, rc, rcc, rc };
        return RoundedPoly(pts, radii);
    }

    /// <summary>A closed polygon with each corner rounded (a quadratic curve through the corner, radius limited to half of
    /// the shorter neighbouring edge).</summary>
    static Geometry RoundedPoly(Point[] pts, double[] radii)
    {
        int n = pts.Length;
        Point Toward(Point a, Point b, double d) { var v = b - a; double len = v.Length; return len < 1e-6 ? a : a + v * (d / len); }
        double R(int i)
        {
            Point a = pts[(i - 1 + n) % n], p = pts[i], c = pts[(i + 1) % n];
            return Math.Max(0, Math.Min(radii[i], Math.Min((p - a).Length, (c - p).Length) / 2));
        }
        var f = new PathFigure { IsClosed = true, IsFilled = true, StartPoint = Toward(pts[0], pts[1], R(0)) };
        for (int k = 1; k <= n; k++)
        {
            int i = k % n;
            Point prev = pts[(i - 1 + n) % n], p = pts[i], next = pts[(i + 1) % n];
            double rr = R(i);
            f.Segments.Add(new LineSegment(Toward(p, prev, rr), true));
            if (rr > 0) f.Segments.Add(new QuadraticBezierSegment(p, Toward(p, next, rr), true));
        }
        var g = new PathGeometry(new[] { f });
        g.Freeze();
        return g;
    }

    /// <summary>Under the ISO Enter: one well (3D, Switchyard) and the light outside the cap (3D spill under the lower piece,
    /// Switchyard channel down the shared right edge and along the lower piece's bottom).</summary>
    void DrawIsoUnder(Canvas c, (Rect Up, Rect Lo) p, int index)
    {
        var s = _skin;
        if (s.Well is not null)
        {
            var g = s.Id == "neon" ? IsoGeo(p, 1.5, 1.5, -1.25, -1.25, 3.5, 2) : IsoGeo(p, 1, 1, 1, 0, 7, 2);
            c.Children.Add(new Path { Data = g, Fill = s.Well, IsHitTestVisible = false });
        }
        if (index < 0) return;
        if (!_pending3dBrush.TryGetValue(index, out var brush)) _pending3dBrush[index] = brush = NewLightBrush();
        double lx = p.Lo.Left + 2, lw = p.Lo.Width - 4, yb = p.Lo.Bottom - 2, xr = p.Up.Right - 2, yt = p.Up.Top + 2;
        if (s.Id == "3d")
        {
            var spill = new Border { Width = Math.Max(2, lw - 10), Height = 2, CornerRadius = new CornerRadius(1), Background = brush, Opacity = 0.2, IsHitTestVisible = false };
            Canvas.SetLeft(spill, lx + 5); Canvas.SetTop(spill, yb);
            c.Children.Add(spill);
            AddOffPart(index, spill);
        }
        else if (s.Id == "neon")
        {
            foreach (var (off, width, op) in new[] { (1.75, 3.0, 0.2), (1.25, 2.0, 1.0) })
            {
                var g = Geometry.Parse(FormattableString.Invariant(
                    $"M{xr + off},{yt + 4} V{yb - 0.75} Q{xr + off},{yb + off} {xr - 0.75},{yb + off} H{lx + 4}"));
                g.Freeze();
                c.Children.Add(new Path { Data = g, Stroke = brush, StrokeThickness = width, Opacity = op, IsHitTestVisible = false });
            }
        }
    }

    /// <summary>The ISO Enter as one cap: the stepped silhouette with the style's face, one legend on the upper piece, the
    /// badges on the lower piece; two transparent hit targets keep the clicks, painting and tooltips of a normal key.</summary>
    void DrawIsoEnter(Canvas c, List<UIElement> overlays, (Rect Up, Rect Lo) p, KeyRect up, KeyRect lo)
    {
        var s = _skin;
        int index = up.Index;
        var brush = index >= 0 && _pending3dBrush.Remove(index, out var pb) ? pb : NewLightBrush();
        double rc = Math.Max(0, CapRadius - 0.5);
        // the cap: fill + 1 DIP edge (the stroke centred 2.5 in, so its outer side meets the normal 2 DIP inset)
        c.Children.Add(new Path { Data = IsoGeo(p, 2.5, 2.5, 2.5, 2.5, rc, 2), Fill = s.CapFill, Stroke = s.CapEdge, StrokeThickness = 1, IsHitTestVisible = false });
        Rect upCap = new(p.Up.Left + 2, p.Up.Top + 2, p.Up.Width - 4, p.Up.Height - 4), loCap = new(p.Lo.Left + 2, p.Lo.Top + 2, p.Lo.Width - 4, p.Lo.Height - 4);
        void Put(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
        switch (s.Id)
        {
            case "3d":
                Put(new Border { Width = loCap.Width, Height = 2, CornerRadius = new CornerRadius(0, 0, 4, 4), Background = F(Lt ? 0x9099A5u : 0x101114), IsHitTestVisible = false }, loCap.Left, loCap.Bottom - 2);
                if (index >= 0)
                {
                    var lip = new Border { Width = loCap.Width - 8, Height = 2, CornerRadius = new CornerRadius(1), Background = brush, IsHitTestVisible = false };
                    Put(lip, loCap.Left + 4, loCap.Bottom - 2);
                    AddOffPart(index, lip);
                }
                c.Children.Add(new Path { Data = IsoGeo(p, 5, 4, 5, 6, 4, 2), Fill = Top3d, IsHitTestVisible = false });
                Put(new Rectangle { Width = Math.Max(0, upCap.Width - 14), Height = 1, Fill = F(Lt ? 0xFFFFFFu : 0x41464E), IsHitTestVisible = false }, upCap.Left + 7, upCap.Top + 2.5);
                break;
            case "minimal":
                if (index >= 0) c.Children.Add(new Path { Data = IsoGeo(p, 3, 3, 3, 3, 4, 1), Fill = brush, IsHitTestVisible = false });
                break;
            case "glass":
                if (index >= 0)
                {
                    var groove = new Border { Width = loCap.Width - 4, Height = 5, CornerRadius = new CornerRadius(1.5), Background = F(0xBDB2A3), Padding = new Thickness(1, 1, 1, 0), IsHitTestVisible = false };
                    var bed = new Grid();
                    bed.Children.Add(new Border { CornerRadius = new CornerRadius(1), Background = F(0xD5CCBE) });
                    var glaze = new Border { CornerRadius = new CornerRadius(1), Background = brush, Opacity = 0 };
                    bed.Children.Add(glaze);
                    groove.Child = bed;
                    Put(groove, loCap.Left + 2, loCap.Bottom - 7 - 5);
                    if (!_glazes.TryGetValue(index, out var gl)) _glazes[index] = gl = new List<UIElement>();
                    gl.Add(glaze);
                }
                break;
            case "ink":
                if (index >= 0)
                    Put(new Border { Width = 7, Height = 7, Background = F(Lt ? 0x536678u : 0x7B8FA3), Padding = new Thickness(1), Child = new Rectangle { Fill = brush }, IsHitTestVisible = false },
                        upCap.Left + 2, upCap.Top + 2);
                break;
        }
        // one legend, centred on the upper piece
        var legend = new Grid { Width = upCap.Width, Height = upCap.Height, IsHitTestVisible = false };
        legend.Children.Add(Legend(index, up.Name, up.Label, s.Ink));
        Put(legend, upCap.Left, upCap.Top);
        // the hit targets: the upper piece, and the lower piece stretched up over the gutter
        Border Hit(double x, double y, double w, double h)
        {
            var b = new Border { Width = w, Height = h, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Tag = up.Name, Cursor = Cursors.Hand, ToolTip = up.Name };
            b.MouseLeftButtonUp += Key_Click;
            b.MouseLeftButtonDown += Key_PaintDown; b.MouseEnter += Key_PaintEnter;
            b.MouseEnter += Key_LayerEnter;
            _ghostCaps.Add(b);
            Put(b, x, y);
            return b;
        }
        var hu = Hit(upCap.Left, upCap.Top, upCap.Width, upCap.Height);
        var hl = Hit(loCap.Left, loCap.Top - 4, loCap.Width, loCap.Height + 4);
        if (index >= 0) _keys.TryAdd(index, (hu, brush));
        // hover = the silhouette's outline, selection = the style's marks around both pieces
        bool outside = s.Id == "minimal";
        double hi = outside ? 1.5 : 3.5, hr = Math.Max(0, outside ? s.Radius + 0.5 : s.Radius - 1.5);
        var hover = new Path { Data = IsoGeo(p, hi, hi, hi, hi, hr, 1), Stroke = s.Hover, StrokeThickness = 1, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        overlays.Add(hover);
        var sel = SelectionMarks(upCap.Width, loCap.Bottom - upCap.Top, loCap.Left - upCap.Left);
        Canvas.SetLeft(sel, upCap.Left); Canvas.SetTop(sel, upCap.Top);
        overlays.Add(sel);
        _keyStates[up.Name] = (hover, sel);
        foreach (var h in new[] { hu, hl })
        {
            h.MouseEnter += (_, _) => hover.Visibility = Visibility.Visible;
            h.MouseLeave += (_, _) => { if (!hu.IsMouseOver && !hl.IsMouseOver) hover.Visibility = Visibility.Collapsed; };
        }
        AddBadges(overlays, up.Name, loCap.Left, loCap.Top, loCap.Width, loCap.Height);
    }

    // ---- the dock between the main board and the numpad -----------------------------------------------------------------
    /// <summary>The mark that says "the keyboard reported this side now" (per style; only while confirmed).</summary>
    void DrawDockMark(Canvas c, double j, bool moduleLeft)
    {
        var s = _skin;
        double m = moduleLeft ? -1 : 1;           // the module's side of the joint
        void Put(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
        switch (s.Id)
        {
            case "neon":
                foreach (double y in new[] { 2 + 12.5, 2 + 28.5 })
                {
                    c.Children.Add(new Line { X1 = j - 6, X2 = j - 1, Y1 = y, Y2 = y, StrokeThickness = 1, Stroke = moduleLeft ? s.Witness : s.ShellEdge, IsHitTestVisible = false });
                    c.Children.Add(new Line { X1 = j + 1, X2 = j + 6, Y1 = y, Y2 = y, StrokeThickness = 1, Stroke = moduleLeft ? s.ShellEdge : s.Witness, IsHitTestVisible = false });
                }
                break;
            case "glass":
                Put(new Border { Width = 4, Height = 10, CornerRadius = new CornerRadius(2), Background = s.Witness, IsHitTestVisible = false }, j + 2 * m - 2, 33 - 5);
                break;
            case "ink":
                {
                    double y = PreviewTop + 2 * Unit;
                    var g = Geometry.Parse(FormattableString.Invariant($"M{j - 4 * m},{y - 4} L{j + 4 * m},{y - 4} L{j + 4 * m},{y + 4} L{j - 4 * m},{y + 4}"));
                    g.Freeze();
                    // the spine sits on the module: for a left module the points are (4,-4) -> (-4,-4) -> (-4,4) -> (4,4)
                    c.Children.Add(new Path { Data = g, Stroke = s.Witness, StrokeThickness = 1, StrokeLineJoin = PenLineJoin.Miter, IsHitTestVisible = false });
                    break;
                }
            case "minimal":
                Put(new Border { Width = 2, Height = 14, CornerRadius = new CornerRadius(1), Background = s.Witness, IsHitTestVisible = false }, moduleLeft ? j - 1 - 5 - 2 : j + 1 + 5, 2 + 9);
                break;
            default:   // 3D: an accent mark 2 x 10, 1 DIP from the gasket on the module's side
                Put(new Border { Width = 2, Height = 10, CornerRadius = new CornerRadius(1), Background = s.Witness, IsHitTestVisible = false }, moduleLeft ? j - 4 : j + 2, 2 + 10);
                break;
        }
    }

    /// <summary>Key Atlas: registration crosses in the four gaps of the main board's function row.</summary>
    void DrawRegistration(Canvas c, double mainX0)
    {
        double y = PreviewTop + Unit / 2;
        foreach (double f in new[] { 1.5, 6.25, 10.75, 15.125 })
        {
            double x = mainX0 + f * Unit;
            c.Children.Add(new Line { X1 = x - 3, X2 = x + 3, Y1 = y, Y2 = y, Stroke = _skin.ShellEdge, StrokeThickness = 1, IsHitTestVisible = false });
            c.Children.Add(new Line { X1 = x, X2 = x, Y1 = y - 5, Y2 = y + 5, Stroke = _skin.ShellEdge, StrokeThickness = 1, IsHitTestVisible = false });
        }
    }

    /// <summary>Porcelain: one outer case over both parts; the plate splits at the joint (with gasket + lozenge) only while
    /// the keyboard confirms the numpad side.</summary>
    void DrawPorcelainCase(Canvas c, double l, double r, double bottom, double? joint, bool confirmed, bool moduleLeft)
    {
        var s = _skin;
        var shell = new Border { Width = r - l, Height = bottom - 2, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1),
                                 Background = s.ShellFill, BorderBrush = s.ShellEdge, IsHitTestVisible = false };
        Canvas.SetLeft(shell, l); Canvas.SetTop(shell, 2);
        c.Children.Add(shell);
        void Plate(double x0, double x1)
        {
            var pl = new Border { Width = Math.Max(0, x1 - x0), Height = bottom - 2 - 8, CornerRadius = new CornerRadius(6), Background = s.PlateFill, IsHitTestVisible = false };
            Canvas.SetLeft(pl, x0); Canvas.SetTop(pl, 2 + 4);
            c.Children.Add(pl);
        }
        if (joint is double j && confirmed)
        {
            Plate(l + 4, j - 3); Plate(j + 3, r - 4);
            var gasket = new Rectangle { Width = 2, Height = bottom - 2 - 4, Fill = s.Gasket, IsHitTestVisible = false };
            Canvas.SetLeft(gasket, j - 1); Canvas.SetTop(gasket, 2 + 2);
            c.Children.Add(gasket);
            DrawDockMark(c, j, moduleLeft);
        }
        else Plate(l + 4, r - 4);
    }
}
