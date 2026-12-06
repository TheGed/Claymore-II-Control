using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

// v1.15 keyboard map (user, 2026-12-01): five key looks - 3D (one realistic style; replaced 3D, 3D soft, Real and Glow),
// Neon line, Glass, Ink (a light board) and Minimal (colour as a bar on the key). Legends centred on the cap (the
// shifted sign small above), Chakra Petch. The keyboard logo in two halves (one per logo LED), the 4 stacked battery bars,
// M1-M4 (never lit: they have no light) and the numpad wheel as a knurled roller with a mode badge.
public partial class MainWindow
{
    const double PreviewTop = 40;                 // strip above the keys for the logo, the bars and the wheel
    readonly Dictionary<string, Border> _specialTiles = new();
    /// <summary>Corner badges per key (v1.15, user: "flush in the corners, a bit bigger, never overlapping"): a brush tab
    /// flush in the cap's bottom-left corner filled with the key's fixed colour (ResetKeyBorders) and an "M" tab flush in
    /// the bottom-right corner for a macro or remap (UpdateKeyTips). Each follows the cap's corner radius; the legend
    /// sits above them. On the map canvas above every key, so no look can hide them; not clickable.</summary>
    readonly Dictionary<string, (Border fix, Border mac)> _badges = new();
    TextBlock? _wheelBadge;
    static readonly FontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    // map colours follow the theme (ThemeManager: Map*Brush); read when the keys are built
    Brush KeyCap => (Brush)FindResource("MapCapBrush");
    Brush KeyLabel => (Brush)FindResource("MapInkBrush");
    Brush CapEdge => (Brush)FindResource("MapEdgeBrush");
    internal Brush MapEdge => CapEdge;
    static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    static Color Rgb(uint v, byte a = 255) => Color.FromArgb(a, (byte)(v >> 16), (byte)(v >> 8), (byte)v);
    /// <summary>Keycap font: Chakra Petch (bundled, OFL; user pick 2026-12-01 - angled like the ROG legends; the real
    /// legend font is ASUS's own drawing), Bahnschrift as a fallback.</summary>
    static readonly FontFamily KeyFont = new(new Uri("pack://application:,,,/"), "./Fonts/#Chakra Petch, Bahnschrift, Segoe UI");

    /// <summary>The five looks; older saved names map onto them (glow / 3dsoft / real -> 3d, outline -> neon, fill -> glass).</summary>
    internal static string NormLook(string? s) => s switch
    {
        "neon" or "glass" or "ink" or "minimal" => s, "outline" => "neon", "fill" => "glass", _ => "3d"
    };
    string KeyStyle => NormLook(_app.KeyStyle);
    static bool Lt => ThemeManager.IsLight;

    // ---- per style: cap shape, edge and the unlit (M1-M4) caps; every value comes from _skin (MainWindow.MapSkins.cs) --
    double CapRadius => _skin.Radius;
    double EdgeWidth => 1;
    /// <summary>The cap's outline: a fixed colour of the style (v1.23: the light never draws the outline).</summary>
    Brush KeyEdge(SolidColorBrush light) => _skin.CapEdge;
    Brush UnlitCap => _skin.UnlitFill;
    Brush UnlitEdge => _skin.UnlitEdge;
    Brush UnlitInk => _skin.UnlitInk;
    /// <summary>Parts that only show while their key is lit (3D: the lip and the spill under the cap).</summary>
    readonly Dictionary<int, List<UIElement>> _offParts = new();
    void AddOffPart(int index, UIElement e)
    {
        if (index < 0) return;
        if (!_offParts.TryGetValue(index, out var l)) _offParts[index] = l = new List<UIElement>();
        l.Add(e);
        e.Visibility = Visibility.Collapsed;          // a new key starts off (black) until the first frame
    }

    string LastSide => _app.LastSide is "left" or "none" ? _app.LastSide : "right";

    void BuildKeys(string side)
    {
        _side = side; _lastFrame = null;           // new key brushes: the next frame paints them all
        _skin = MakeSkin();
        NoNumpadChip.Visibility = side == "none" ? Visibility.Visible : Visibility.Collapsed;
        KeyCanvas.Children.Clear();
        _keys.Clear(); _badges.Clear(); _lockLamps.Clear(); _keyStates.Clear(); _offParts.Clear(); _glazes.Clear(); _paintSwatch.Clear(); _pending3dBrush.Clear(); _inkLegends.Clear(); _numSubLines.Clear();
        DrawMap(KeyCanvas, side);
        ResetKeyBorders();
        UpdateKeyTips();
        PollLocks(true);
        KeySkinsChanged();
        BuildBatteryMini();      // Device › Overview's logo + bars share the new brushes
    }

    /// <summary>Draws the keyboard map onto <paramref name="c"/> (900 x 300): keys registered in _keys for the frame
    /// colours, clicks, tooltips, macro dots. (v1.9: the look-only copy mode is gone; nothing used it.)</summary>
    void DrawMap(Canvas c, string side)
    {
        var badges = new List<UIElement>();
        var all = KeyboardLayout.Keys(side, _iso);
        _ghostCaps.Clear();
        DrawUnder(c, all);
        var iso = IsoEnter(all);
        if (iso is { } ip)
        {
            var pieces = all.Where(k => k.Name == "Enter").OrderBy(k => k.Y).ToList();
            DrawIsoEnter(c, badges, ip, pieces[0], pieces[1]);
        }
        foreach (var k in all)
        {
            if (iso is not null && k.Name == "Enter") continue;     // v1.24: drawn as one stepped cap (DrawIsoEnter)
            // a key drawn in two pieces (ISO Enter) shares one brush
            var brush = k.Index >= 0 && _keys.TryGetValue(k.Index, out var prev) ? prev.brush
                      : k.Index >= 0 && _pending3dBrush.Remove(k.Index, out var pb) ? pb : NewLightBrush();
            var b = new Border
            {
                Width = k.W * Unit - 4, Height = k.H * Unit - 4, CornerRadius = new CornerRadius(CapRadius),
                Background = CapBackground(brush), BorderThickness = new Thickness(EdgeWidth), BorderBrush = KeyEdge(brush),
                Tag = k.Name, Child = KeyFace(k.Index, k.Name, k.Label, brush)
            };
            {
                b.Cursor = Cursors.Hand; b.ToolTip = k.Name;
                b.MouseLeftButtonUp += Key_Click;
                b.MouseLeftButtonDown += Key_PaintDown; b.MouseEnter += Key_PaintEnter;
                b.MouseEnter += Key_LayerEnter;        // v1.9.18 D4: Lighting › Layers names the key's layer
            }
            double x = k.X * Unit + 2, y = k.Y * Unit + 2 + PreviewTop;
            Canvas.SetLeft(b, x); Canvas.SetTop(b, y);
            c.Children.Add(b);
            if (k.Index >= 0) _keys.TryAdd(k.Index, (b, brush));
            AddStateOverlays(badges, k.Name, x, y, b.Width, b.Height, b);
            if (!_badges.ContainsKey(k.Name))       // a key drawn in two pieces (ISO Enter) gets one pair
                AddBadges(badges, k.Name, x, y, b.Width, b.Height);
            AddLockLamp(badges, k.Name, x, y, b.Width);
        }
        foreach (var e in badges) c.Children.Add(e);     // after all keys, so a badge is never under a neighbour
        BuildLogoAndBars(c, side, true);
        BuildSpecialKeys(c, side);
    }

    /// <summary>A new key's live brush: black (Signal Mosaic: see-through, so the cap shows) until a frame arrives.</summary>
    SolidColorBrush NewLightBrush() => new(_skin.Id == "minimal" ? Colors.Transparent : Colors.Black);

    /// <summary>The light brush of key-table entry i (the real map's, so copies follow the live colours).</summary>
    SolidColorBrush LightBrush(int i, bool live) =>
        !live && _keys.TryGetValue(i, out var k) ? k.brush : NewLightBrush();

    /// <summary>The keycap's own fill (static; the light shows in KeyFace / DrawUnder per style).</summary>
    Brush CapBackground(SolidColorBrush light) => _skin.CapFill;

    // ---- 3D: brushed metal plate, recessed wells, matte caps with a top face, the light on a lip at the base -----------
    static Brush Grad(Color a, Color b, double angle) { var g = new LinearGradientBrush(a, b, angle); g.Freeze(); return g; }
    static Brush Top3d => Lt
        ? Freeze(new LinearGradientBrush(new GradientStopCollection { new(Rgb(0xF4F5F7), 0), new(Rgb(0xEBEDF0), 0.55), new(Rgb(0xE2E5E9), 1) }, 90))
        : Freeze(new LinearGradientBrush(new GradientStopCollection { new(Rgb(0x2A2C31), 0), new(Rgb(0x1D1F23), 0.55), new(Rgb(0x191A1E), 1) }, 90));
    static Brush Freeze(Brush b) { b.Freeze(); return b; }

    /// <summary>Brushed metal: a soft left-to-right sheen (dark gunmetal, or silver in light themes).</summary>
    static Brush PlateSheen(bool light)
    {
        var b = light
            ? new LinearGradientBrush(new GradientStopCollection { new(Color.FromRgb(0xC4, 0xC8, 0xCE), 0), new(Color.FromRgb(0xE4, 0xE7, 0xEB), 0.45), new(Color.FromRgb(0xBC, 0xC1, 0xC8), 1) }, 0)
            : new LinearGradientBrush(new GradientStopCollection { new(Color.FromRgb(0x24, 0x27, 0x2C), 0), new(Color.FromRgb(0x34, 0x38, 0x3F), 0.45), new(Color.FromRgb(0x20, 0x23, 0x28), 1) }, 0);
        b.Freeze();
        return b;
    }

    /// <summary>Fine horizontal grain over the sheen (a tiled drawing; v1.23: half the old contrast).</summary>
    static Brush PlateStreaks(bool light)
    {
        var tile = new DrawingGroup();
        tile.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 60, 6))));
        var hi = new Pen(new SolidColorBrush(Color.FromArgb(light ? (byte)0x17 : (byte)0x08, 255, 255, 255)), 0.6);
        var lo = new Pen(new SolidColorBrush(Color.FromArgb(light ? (byte)0x0B : (byte)0x11, 0, 0, 0)), 0.6);
        tile.Children.Add(new GeometryDrawing(null, hi, new LineGeometry(new Point(0, 1.5), new Point(38, 1.5))));
        tile.Children.Add(new GeometryDrawing(null, lo, new LineGeometry(new Point(20, 4.2), new Point(60, 4.2))));
        var b = new DrawingBrush(tile) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 60, 6), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
        b.Freeze();
        return b;
    }

    /// <summary>Under the keys: the case (main keyboard and numpad module, each from the top strip with the logo / M keys
    /// down to its lowest key; v1.23: the two meet at a 2 px gasket instead of overlapping), then per key what shows
    /// around the cap - the well, and the light where the style puts it outside the cap (3D: a spill under the base,
    /// Switchyard: a channel down the right side and along the bottom).</summary>
    void DrawUnder(Canvas c, IReadOnlyList<KeyRect> keys)
    {
        var s = _skin;
        var groups = keys.GroupBy(k => k.Name.StartsWith("Num"))
            .Select(g => (Num: g.Key, X0: g.Min(k => k.X) * Unit, X1: g.Max(k => k.X + k.W) * Unit, Y1: g.Max(k => k.Y + k.H) * Unit + PreviewTop))
            .OrderBy(g => g.X0).ToList();
        double? joint = groups.Count == 2 ? (groups[0].X1 + groups[1].X0) / 2 : null;
        bool moduleLeft = groups.Count == 2 && groups[0].Num;
        bool confirmed = _dockConfirmed && joint is not null;     // v1.24: the side the keyboard reported now, not a remembered one
        if (s.Id == "glass")
            // Porcelain (v2 spec): one outer case; the plate splits only at a confirmed joint
            DrawPorcelainCase(c, groups.Min(g => g.X0) - 8, groups.Max(g => g.X1) + 8, groups.Max(g => g.Y1) + 8, joint, confirmed, moduleLeft);
        else
        {
            for (int gi = 0; gi < groups.Count; gi++)
            {
                var (_, x0, x1, y1) = groups[gi];
                bool leftOfJoint = joint is not null && gi == 0, rightOfJoint = joint is not null && gi == 1;
                double l = rightOfJoint ? joint!.Value + 1 : x0 - 8, r = leftOfJoint ? joint!.Value - 1 : x1 + 8;
                // Signal Mosaic keeps its rounded corners at the joint too (each module is its own rounded part)
                bool sq = s.Id != "minimal";
                double sr = s.ShellRadius;
                var cr = new CornerRadius(rightOfJoint && sq ? 0 : sr, leftOfJoint && sq ? 0 : sr, leftOfJoint && sq ? 0 : sr, rightOfJoint && sq ? 0 : sr);
                var shell = new Border { Width = r - l, Height = y1 + 6, CornerRadius = cr, IsHitTestVisible = false, BorderThickness = new Thickness(1),
                                         Background = s.ShellFill, BorderBrush = s.ShellEdge };
                if (s.Id == "3d")
                {
                    // brushed grain + one cool highlight along the top edge
                    var g = new Grid();
                    g.Children.Add(new Border { CornerRadius = cr, Background = PlateStreaks(Lt) });
                    g.Children.Add(new Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(7, 0.5, 7, 0), Fill = F(Lt ? 0xF8FBFFu : 0x59636F) });
                    shell.Child = g;
                }
                else if (s.PlateFill is not null)
                {
                    double pr = s.PlateRadius, pi = s.PlateInset - 1;
                    shell.Child = new Border
                    {
                        Margin = new Thickness(rightOfJoint && sq ? 0 : pi, pi, leftOfJoint && sq ? 0 : pi, pi), Background = s.PlateFill,
                        CornerRadius = new CornerRadius(rightOfJoint && sq ? 0 : pr, leftOfJoint && sq ? 0 : pr, leftOfJoint && sq ? 0 : pr, rightOfJoint && sq ? 0 : pr)
                    };
                }
                Canvas.SetLeft(shell, l); Canvas.SetTop(shell, 2);
                c.Children.Add(shell);
            }
            // the gasket stops short of the case's top and bottom edges, so the two halves read as two parts (GPT check);
            // Key Atlas draws it only at a confirmed joint
            if (joint is double j && (s.Id != "ink" || confirmed))
            {
                double gap = s.Id switch { "minimal" => 12, "ink" => 5, _ => 8 };
                var gasket = new Rectangle { Width = 2, Height = Math.Max(0, Math.Min(groups[0].Y1, groups[1].Y1) + 6 - 2 * gap), Fill = s.Gasket, IsHitTestVisible = false };
                Canvas.SetLeft(gasket, j - 1); Canvas.SetTop(gasket, 2 + gap);
                c.Children.Add(gasket);       // owner 2026-12-06: no dock mark beside the wheel (said nothing the map doesn't show)
            }
        }
        if (s.Id == "ink" && groups.FirstOrDefault(g => !g.Num) is { X1: > 0 } main) DrawRegistration(c, main.X0);
        var iso = IsoEnter(keys);
        if (iso is { } ip) DrawIsoUnder(c, ip, keys.First(k => k.Name == "Enter").Index);
        foreach (var k in keys)
        {
            if (iso is not null && k.Name == "Enter") continue;
            double x = k.X * Unit + 2, y = k.Y * Unit + 2 + PreviewTop, w = k.W * Unit - 4, h = k.H * Unit - 4;
            if (s.Well is not null)
            {
                bool sy = s.Id == "neon";
                var well = new Border { Width = sy ? w + 3.75 : w + 2, Height = sy ? h + 3.75 : h + 3, CornerRadius = new CornerRadius(sy ? 3.5 : 7), Background = s.Well, IsHitTestVisible = false };
                Canvas.SetLeft(well, sy ? x - 0.5 : x - 1); Canvas.SetTop(well, sy ? y - 0.5 : y - 1);
                c.Children.Add(well);
            }
            if (k.Index < 0) continue;
            if (!_pending3dBrush.TryGetValue(k.Index, out var brush)) _pending3dBrush[k.Index] = brush = NewLightBrush();
            if (s.Id == "3d")
            {
                // the light spills 2 px out under the cap's base, at 20 %
                var spill = new Border { Width = Math.Max(2, w - 10), Height = 2, CornerRadius = new CornerRadius(1), Background = brush, Opacity = 0.2, IsHitTestVisible = false };
                Canvas.SetLeft(spill, x + 5); Canvas.SetTop(spill, y + h);
                c.Children.Add(spill);
                AddOffPart(k.Index, spill);
            }
            else if (s.Id == "neon")
            {
                // Switchyard: the light floor - a channel down the right side and along the bottom (a soft outer pass + core)
                foreach (var (off, width, op) in new[] { (1.75, 3.0, 0.2), (1.25, 2.0, 1.0) })
                {
                    var g = Geometry.Parse(FormattableString.Invariant(
                        $"M{w + off},4 V{h - 0.75} Q{w + off},{h + off} {w - 0.75},{h + off} H4"));
                    g.Freeze();
                    var path = new Path { Data = g, Stroke = brush, StrokeThickness = width, Opacity = op, IsHitTestVisible = false };
                    Canvas.SetLeft(path, x); Canvas.SetTop(path, y);
                    c.Children.Add(path);
                }
            }
        }
    }
    readonly Dictionary<int, SolidColorBrush> _pending3dBrush = new();


    // ---- legends -------------------------------------------------------------------------------------------------------
    /// <summary>Map-only symbols for the wide keys and arrows (the key lists keep their names).</summary>
    static readonly Dictionary<string, string> MapIcons = new()
    {
        ["Tab"] = "⇥", ["LeftShift"] = "⇧", ["RightShift"] = "⇧", ["Backspace"] = "⟵", ["Enter"] = "↵", ["NumEnter"] = "↵",
        ["LeftWin"] = "⊞", ["NumMultiply"] = "∗", ["Up"] = "▲", ["Down"] = "▼", ["Left"] = "◀", ["Right"] = "▶"
    };
    /// <summary>The numpad's second function, small under the number (as printed on the keycaps).</summary>
    static readonly Dictionary<string, string> NumSubs = new()
    {
        ["Num7"] = "Home", ["Num8"] = "▲", ["Num9"] = "PgUp", ["Num4"] = "◀", ["Num6"] = "▶",
        ["Num1"] = "End", ["Num2"] = "▼", ["Num3"] = "PgDn", ["Num0"] = "Ins", ["NumDecimal"] = "Del"
    };

    static TextBlock LegendLine(string s, double size, Brush fg, double lead = 1.08) => new()
    {
        Text = s, FontSize = size, FontFamily = KeyFont, FontWeight = FontWeights.Bold, Foreground = fg,
        HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center,
        LineStackingStrategy = LineStackingStrategy.BlockLineHeight, LineHeight = Math.Ceiling(size * lead)
    };

    /// <summary>The legend, centred on the cap: one line (size by length), or the shifted sign small above the main one,
    /// or on the numpad the number with its second function small below. Every line is also kept for Ink's contrast.</summary>
    FrameworkElement Legend(int index, string name, string text, Brush fg, double opacity = 1)
    {
        // centred in the cap above the badge band (LegendLift), so a legend never runs under a corner badge
        var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = opacity, IsHitTestVisible = false,
                                  Margin = new Thickness(0, 0, 0, LegendLift) };
        if (text.Length == 0) return sp;
        string main = MapIcons.GetValueOrDefault(name) ?? text;
        string? above = KeyboardLayout.ShiftLabel(name), below = NumSubs.GetValueOrDefault(name);
        var lines = new List<TextBlock>();
        if (above is not null) lines.Add(LegendLine(above, 8.5, fg, 1.0));     // v1.22 (user: map texts too small): every size up ~15 %
        // v1.23 (owner: the 5 sat lower than the other numbers): Num5 has no second function, but it gets the same size and
        // line as the other numpad numbers, so all of them sit at one height
        bool numDigit = below is not null || name == "Num5";
        double size = above is not null ? 12 : numDigit ? 13.5 : main.Length <= 1 ? 15 : main.Length == 2 ? 12.5 : main.Length <= 4 ? 10.5 : 9;
        lines.Add(LegendLine(main, size, fg, lines.Count > 0 ? 1.0 : 1.08));
        if (lines.Count > 1 && _skin.Id != "minimal") lines[0].Opacity = 0.85;     // Signal Mosaic: full ink on a coloured field
        foreach (var l in lines) sp.Children.Add(l);
        FrameworkElement result = sp;
        if (below is not null)
        {
            // v1.22 (user: the numbers moved off centre, the second function was too small): the number stays where every
            // other legend is, the second function sits on the cap's bottom edge; hidden while a badge tab is shown there
            var sub = LegendLine(below, below.Length == 1 ? 9.5 : 8, fg, 1.0);     // the arrows draw small in this font
            sub.VerticalAlignment = VerticalAlignment.Bottom; sub.Opacity = (_skin.Id == "minimal" ? 1 : 0.85) * opacity; sub.IsHitTestVisible = false;
            sub.Margin = new Thickness(0, 0, 0, KeyStyle == "3d" ? 0 : 1.5);
            if (!_numSubLines.TryGetValue(name, out var subs)) _numSubLines[name] = subs = new List<TextBlock>();
            subs.Add(sub);
            lines.Add(sub);
            result = new Grid { IsHitTestVisible = false, Children = { sp, sub } };
        }
        if (index >= 0)
        {
            if (!_inkLegends.TryGetValue(index, out var list)) _inkLegends[index] = list = new List<TextBlock>();
            list.AddRange(lines);
        }
        return result;
    }
    /// <summary>v1.22: the numpad's second-function lines per key (hidden while a badge tab covers the cap's bottom).</summary>
    readonly Dictionary<string, List<TextBlock>> _numSubLines = new();
    /// <summary>The lit legend lines of each key (ShowFrame keeps them readable: LegendFor).</summary>
    readonly Dictionary<int, List<TextBlock>> _inkLegends = new();
    static double Luma(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
    static bool IsBright(Color c) => Luma(c) > 0.45;
    /// <summary>Off or nearly off (by the strongest channel, so a deep blue still counts as lit).</summary>
    static bool IsOff(Color c) => Math.Max(c.R, Math.Max(c.G, c.B)) < 70;
    static readonly Brush MosaicDark = Frozen(Rgb(0x101217)), MosaicLight = Frozen(Rgb(0xFFFFFF));
    /// <summary>The legend colour for a live colour. v1.23: every style keeps one fixed ink (null = no change), except
    /// Signal Mosaic, whose cap is filled with the light: near-black or white, whichever contrasts more (WCAG); off =
    /// the style's ink on the bare cap.</summary>
    Brush? LegendFor(Color c, SolidColorBrush light) => _skin.Id != "minimal" ? null
        : c.R == 0 && c.G == 0 && c.B == 0 ? _skin.Ink
        : Contrast(c, Rgb(0x101217)) > Contrast(c, Colors.White) ? MosaicDark : MosaicLight;
    /// <summary>Space kept free under the legend for the badge tabs.</summary>
    double LegendLift => _skin.Id switch { "3d" => 3, "minimal" or "glass" => 8, _ => 7 };

    UIElement KeyFace(int index, string name, string text, SolidColorBrush light, Brush? ink = null)
    {
        var s = _skin;
        var g = new Grid();
        ink ??= s.Ink;
        bool lit = index >= 0;
        switch (s.Id)
        {
            case "ink":
                // Key Atlas: a small live sample square in a socket, top-left
                if (lit)
                    g.Children.Add(new Border { Width = 7, Height = 7, Margin = new Thickness(2, 2, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                                                Background = s.PlateFill is null ? s.CapEdge : F(Lt ? 0x536678u : 0x7B8FA3), Padding = new Thickness(1),
                                                Child = new Rectangle { Fill = light }, IsHitTestVisible = false });
                g.Children.Add(Legend(index, name, text, ink));
                break;
            case "minimal":
                // Signal Mosaic: the live colour fills a field 2 px inside the cap edge
                if (lit) g.Children.Add(new Border { Margin = new Thickness(1), CornerRadius = new CornerRadius(4), Background = light, IsHitTestVisible = false });
                g.Children.Add(Legend(index, name, text, ink));
                break;
            case "glass":
                // Porcelain: a warm-grey groove near the bottom; the light is a glaze in it (opacity by strength, ShowFrame)
                if (lit)
                {
                    var groove = new Border { Height = 5, Margin = new Thickness(2, 0, 2, 7), VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(1.5),
                                              Background = F(0xBDB2A3), Padding = new Thickness(1, 1, 1, 0), IsHitTestVisible = false };
                    var bed = new Grid();
                    bed.Children.Add(new Border { CornerRadius = new CornerRadius(1), Background = F(0xD5CCBE) });
                    var glaze = new Border { CornerRadius = new CornerRadius(1), Background = light, Opacity = 0 };
                    bed.Children.Add(glaze);
                    groove.Child = bed;
                    g.Children.Add(groove);
                    if (!_glazes.TryGetValue(index, out var gl)) _glazes[index] = gl = new List<UIElement>();
                    gl.Add(glaze);
                }
                g.Children.Add(Legend(index, name, text, ink));
                break;
            case "neon":
                g.Children.Add(Legend(index, name, text, ink));
                break;
            default:
                {
                    // 3D: the Border is the cap's side wall; a darker skirt at its base, the live lip on it (lit keys only),
                    // and the top face (inset more at the bottom, seen slightly from the front) with one bevel line
                    g.Children.Add(new Border { Height = 2, VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(0, 0, 4, 4), Background = F(Lt ? 0x9099A5u : 0x101114) });
                    if (lit)
                    {
                        var lip = new Border { Height = 2, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(4, 0, 4, 0), CornerRadius = new CornerRadius(1), Background = light, IsHitTestVisible = false };
                        g.Children.Add(lip);
                        AddOffPart(index, lip);
                    }
                    var face = new Border { Margin = new Thickness(3, 2, 3, 4), CornerRadius = new CornerRadius(4), Background = Top3d };
                    var fg = new Grid();
                    fg.Children.Add(new Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(4, 0.5, 4, 0), Fill = F(Lt ? 0xFFFFFFu : 0x41464E) });
                    fg.Children.Add(Legend(index, name, text, ink));
                    face.Child = fg;
                    g.Children.Add(face);
                    break;
                }
        }
        return g;
    }

    /// <summary>The lock lamp's look per style; returns its offset inside the cap.</summary>
    (double X, double Y) LockLampLook(Border lamp, double capW)
    {
        var s = _skin;
        switch (s.Id)
        {
            case "ink":            // a small diamond
                lamp.Width = 9; lamp.Height = 9;
                var d = Geometry.Parse("M4.5,0.5 L8.5,4.5 L4.5,8.5 L0.5,4.5 Z"); d.Freeze();
                lamp.Child = new Path { Data = d, Fill = s.LockFill, Stroke = s.LockSocket, StrokeThickness = 1, StrokeLineJoin = PenLineJoin.Round };
                return (capW - 11.5, 2.5);
            case "minimal":        // a short raised dash in the top-right gutter
                lamp.Width = 9; lamp.Height = 4; lamp.CornerRadius = new CornerRadius(2); lamp.Background = s.LockSocket; lamp.Padding = new Thickness(1);
                lamp.Child = new Border { CornerRadius = new CornerRadius(1), Background = s.LockFill };
                return (capW - 13, 1);
            case "glass":          // a soft green lamp in a warm socket
                lamp.Width = 7; lamp.Height = 7; lamp.CornerRadius = new CornerRadius(1.5); lamp.Background = s.LockSocket; lamp.Padding = new Thickness(1.5);
                lamp.Child = new Border { CornerRadius = new CornerRadius(0.75), Background = s.LockFill };
                return (capW - 11, 3);
            case "neon":
                lamp.Width = 6; lamp.Height = 6; lamp.CornerRadius = new CornerRadius(3); lamp.Background = s.LockFill;
                lamp.BorderBrush = s.LockSocket; lamp.BorderThickness = new Thickness(1);
                return (capW - 9, 3);
            default:               // 3D: a green lamp in a dark socket
                lamp.Width = 6; lamp.Height = 6; lamp.CornerRadius = new CornerRadius(3); lamp.Background = s.LockSocket; lamp.Padding = new Thickness(1);
                lamp.Child = new Ellipse { Fill = s.LockFill };
                return (capW - 9, 3);
        }
    }

    // ---- badges --------------------------------------------------------------------------------------------------------
    /// <summary>Paint swatch inside the paint tab where the style has a base (Signal Mosaic, Porcelain), else null.</summary>
    readonly Dictionary<string, Border> _paintSwatch = new();

    /// <summary>Creates the (hidden) badge pair for a key whose cap is at (x, y) with size w x h: v1.23 (design): paint
    /// tab bottom-left (the assigned colour + a brush glyph, always with a rim so black and white stay visible) and an M
    /// tab bottom-right for a macro or remap; sizes and colours per style (_skin).</summary>
    void AddBadges(List<UIElement> into, string name, double x, double y, double w, double h)
    {
        var s = _skin;
        Border Tab(double left)
        {
            var b = new Border { Width = s.TabW, Height = s.TabH, CornerRadius = new CornerRadius(s.TabR), BorderThickness = new Thickness(1),
                                 IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            Canvas.SetLeft(b, left); Canvas.SetTop(b, y + h - s.TabBottom);
            into.Add(b);
            return b;
        }
        var fix = Tab(x + s.PaintX);
        fix.BorderBrush = s.PaintRim;
        var glyph = new Path { Data = BrushGlyph, Stretch = Stretch.Uniform, Width = Math.Min(6.5, s.TabW - 4), Height = Math.Min(6.5, s.TabH - 3),
                               HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (s.Id == "glass")
        {
            // Porcelain: a warm-grey stamp on the ceramic tab, the colour only in a small glazed swatch on its right
            fix.Background = s.PaintBase;
            glyph.Fill = s.MacInk; glyph.Width = 5; glyph.Height = 5; glyph.HorizontalAlignment = HorizontalAlignment.Left; glyph.Margin = new Thickness(0.5, 0, 0, 0);
            var sw = new Border { Width = 2.5, Height = 4, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0.5, 0), CornerRadius = new CornerRadius(0.5) };
            fix.Child = new Grid { Children = { sw, glyph } };
            _paintSwatch[name] = sw;
        }
        else if (s.PaintBase is not null)
        {
            fix.Background = s.PaintBase;
            var sw = new Border { Margin = new Thickness(0.5), CornerRadius = new CornerRadius(1) };
            fix.Child = new Grid { Children = { sw, glyph } };
            _paintSwatch[name] = sw;
        }
        else fix.Child = glyph;
        var mac = Tab(x + w - s.MacRight);
        mac.Background = s.MacFill; mac.BorderBrush = s.MacRim;
        mac.Child = new TextBlock { Text = "M", FontFamily = KeyFont, FontSize = s.MacFont, FontWeight = FontWeights.Bold, Foreground = s.MacInk,
                                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) };
        _badges[name] = (fix, mac);
        if (_numSubLines.TryGetValue(name, out var subs))
        {
            void Sync(object? sender, DependencyPropertyChangedEventArgs e)
            {
                var v = fix.IsVisible || mac.IsVisible ? Visibility.Hidden : Visibility.Visible;
                foreach (var t in subs) t.Visibility = v;
            }
            fix.IsVisibleChanged += Sync; mac.IsVisibleChanged += Sync;
        }
    }

    /// <summary>Shows the paint tab in the key's assigned colour (glyph near-black or white, whichever contrasts more) or
    /// hides it. M1-M4 never get one (they have no light).</summary>
    void ShowFixedBadge(string name, string? hex)
    {
        if (!_badges.TryGetValue(name, out var bd)) return;
        if (hex is null || hex.Length != 6 || _specialTiles.ContainsKey(name)) { bd.fix.Visibility = Visibility.Collapsed; return; }
        var c = Color.FromRgb(Convert.ToByte(hex[..2], 16), Convert.ToByte(hex[2..4], 16), Convert.ToByte(hex[4..], 16));
        var fill = Frozen(c);
        if (_paintSwatch.TryGetValue(name, out var sw)) sw.Background = fill; else bd.fix.Background = fill;
        var glyph = bd.fix.Child is Grid gg ? (Path)gg.Children[1] : (Path)bd.fix.Child;
        if (_skin.Id != "glass") glyph.Fill = Contrast(c, Rgb(0x0B0D10)) > Contrast(c, Colors.White) ? Frozen(Rgb(0x0B0D10)) : Brushes.White;
        bd.fix.Visibility = Visibility.Visible;
    }

    /// <summary>Top-left of the main keyboard: the keyboard logo (key-table entries 0 = LogoLeft and 1 = LogoRight, drawn as
    /// the left and right half of the logo — which LED lights which half is unverified) and the 4 battery-indicator
    /// bars stacked on top of each other (Bar1 at the bottom … Bar4 at the top), rendered by the bridge after the keys.</summary>
    /// <summary>v1.24 owner: the edge of the logo and the light bars - the style's rim a third of the way to the text
    /// colour, so it stands off the case in every style (the thin rims vanished on the map).</summary>
    Brush BarEdge => _skin.BarRim is SolidColorBrush rb && TryFindResource("TextBrush") is SolidColorBrush tb
        ? new SolidColorBrush(ThemeManager.Mix(rb.Color, tb.Color, 0.35)) : _skin.BarRim;
    const double BarEdgeW = 1.5;

    void BuildLogoAndBars(Canvas c, string side, bool live)
    {
        // v1.9.2: sizes and places taken from a photo of the real keyboard (user, 2026-11-18), scaled to 90 % so the strip
        // keeps a margin above and below: the logo starts half-way over Esc, the four bars are long flat parallelograms
        // slanted at ~45°, one stack from above F1 (bottom bar) to above F2's right edge (top bar).
        double ox = (side == "left" ? 4.25 : side == "none" ? KeyboardLayout.NoNumpadShift : 0) * Unit + 2;   // Esc's left edge
        const double LogoW = 46, LogoH = 23, StackTop = 7, BarH = 6.2, BarPitch = 7.4, BarW = 32;
        double left = ox + 23;            // v1.18 (user): a little further right and down
        // one clickable logo; its two halves are the two logo lights (each coloured live by its own LED)
        var logoCanvas = new Canvas { Width = LogoW, Height = LogoH };
        // v1.24 (GPT specs): a neutral rim around the logo's silhouette (and Porcelain / Signal Mosaic: an opaque substrate)
        // v1.24 owner: the logo's and the bars' edges must be clearly visible (the thin rims vanished on the map): at least
        // 1 px of rim shows outside the logo (the stroke lies half under the fill), the bars get a 1 px edge
        Brush edge = BarEdge;
        if (MapLogo.Outline(edge, Math.Max(2.4, _skin.LogoRimW), _skin.Substrate, LogoW, LogoH) is { } rim) logoCanvas.Children.Add(rim);
        bool glazed = _skin.Id == "glass";
        for (int j = 0; j < 2; j++)
        {
            var brush = LightBrush(j, live);
            // v1.17: the part of the logo this light shows (own logo: C = left light, II = right light)
            var half = new Border { Child = MapLogo.Part(j, brush, LogoW, LogoH), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                                    Tag = KeyboardLayout.Names[j], IsHitTestVisible = false };
            if (glazed) Glaze(j, (FrameworkElement)half.Child, brush);
            logoCanvas.Children.Add(half);
            if (live) _keys[j] = (half, brush);
        }
        // owner: on the small maps (Settings, Home) the II's narrow bars lost the half of the rim that lies under the
        // fill - a thin edge on top of both parts keeps C and II outlined at every size
        if (MapLogo.Outline(edge, 0.9, null, LogoW, LogoH) is { } top) logoCanvas.Children.Add(top);
        var logo = new Border { Child = logoCanvas, Background = Brushes.Transparent, Tag = "Logo", CornerRadius = new CornerRadius(6) };
        if (live)
        {
            // v1.18 (user): back to one chooser on click (left / right / both + Follow lighting); while painting or
            // erasing on Key Colours the C and the II work like keys (each paints its own light). The split sits between
            // the C and the II (a user's own logo: the middle).
            logo.Cursor = Cursors.Hand; logo.ToolTip = L.T("Keyboard logo (2 lights) - click to choose its colours");
            logo.MouseEnter += (_, _) => logo.Effect = new DropShadowEffect { Color = ((SolidColorBrush)FindResource("AccentBrush")).Color, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.9 };
            logo.MouseLeave += (_, _) => logo.Effect = null;
            double split = MapLogo.SplitX(LogoW, LogoH);
            for (int j = 0; j < 2; j++)
            {
                var hit = new Border { Width = j == 0 ? split : LogoW - split, Height = LogoH, Background = Brushes.Transparent, Tag = KeyboardLayout.Names[j] };
                Canvas.SetLeft(hit, j == 0 ? 0 : split);
                hit.MouseLeftButtonDown += (s, e) => { if (Painting) { PaintKey(s); e.Handled = true; } };
                hit.MouseEnter += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed && Painting) PaintKey(s); };
                hit.MouseEnter += Key_LayerEnter;
                hit.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    if (Painting) return;                                   // painted on mouse down
                    if (OnGroupsTab) { GroupKeyClick((string)((Border)s).Tag); return; }
                    logo.Effect = null; ShowLogoPopup(logo);
                };
                logoCanvas.Children.Add(hit);
            }
        }
        Canvas.SetLeft(logo, left); Canvas.SetTop(logo, StackTop + (4 * BarPitch - LogoH) / 2 + 1);
        c.Children.Add(logo);
        for (int bar = 1; bar <= KeyboardLayout.IndicatorBars; bar++)
        {
            int idx = KeyboardLayout.Names.Length + bar - 1;
            var brush = LightBrush(idx, live);
            var b = new Border
            {
                Width = BarW, Height = BarH, CornerRadius = new CornerRadius(0.8), Background = brush, BorderThickness = new Thickness(BarEdgeW), BorderBrush = edge,
                RenderTransform = new SkewTransform(-45, 0), Tag = "Bar" + bar      // x' = x - y: the bottom edge sits BarH further left
            };
            if (_skin.Substrate is not null)
            {
                // v1.24: the bar's substrate shows when it is off; the light lies over it (Porcelain: as a glaze)
                b.Background = _skin.Substrate;
                var lit = new Border { CornerRadius = new CornerRadius(0.4), Background = brush };
                if (glazed) Glaze(idx, lit, brush);
                b.Child = lit;
            }
            if (live)
            {
                b.Cursor = Cursors.Hand;
                b.ToolTip = L.F($"Battery bar {bar} of 4 ({(bar == 1 ? L.T("bottom") : bar == 4 ? L.T("top") : L.T("middle"))}) — click to set its colour");
                b.MouseLeftButtonDown += Key_PaintDown; b.MouseEnter += Key_PaintEnter; b.MouseLeftButtonUp += Key_Click; b.MouseEnter += Key_LayerEnter;
                _keys[idx] = (b, brush);
            }
            // bottom-left corner of bar n: above F1, one pitch further right per bar up
            Canvas.SetLeft(b, ox + 98 + (bar - 1) * BarPitch + BarH); Canvas.SetTop(b, StackTop + (4 - bar) * BarPitch);
            c.Children.Add(b);
        }
    }

    /// <summary>Porcelain: the element shows its light as a glaze, (max channel / 160)² opaque (ShowFrame keeps it).</summary>
    void Glaze(int index, UIElement e, SolidColorBrush brush)
    {
        e.Opacity = GlazeOpacity(brush.Color);
        if (!_glazes.TryGetValue(index, out var gl)) _glazes[index] = gl = new List<UIElement>();
        gl.Add(e);
    }

    /// <summary>The numpad's wheel (a knurled roller with a mode tag) and M1–M4 above the numpad, as on the keyboard.
    /// They have no light; a click opens them in Macros &amp; wheel. v1.23: colours per style (_skin), the mode name only
    /// (no arrows, no level), hover = a rim colour change instead of a glow.</summary>
    void BuildSpecialKeys(Canvas c, string side)
    {
        _specialTiles.Clear(); _wheelGlyph = null;
        if (side == "none") return;                    // M1–M4 and the wheel are on the numpad
        var s = _skin;
        double x0 = (side == "left" ? 0 : 18.5) * Unit;
        Border Tile(string name, UIElement child, double x, double y, double w, double h, double r)
        {
            var b = new Border
            {
                Width = w, Height = h, CornerRadius = new CornerRadius(r), Background = UnlitCap, Tag = name,
                BorderThickness = new Thickness(EdgeWidth), BorderBrush = UnlitEdge, Child = child
            };
            { b.Cursor = Cursors.Hand; b.MouseLeftButtonUp += Key_Click; _specialTiles[name] = b; }
            if (s.Well is not null && name.StartsWith('M'))     // M1-M4 sit in the same wells as the keys (GPT check)
            {
                var well = new Border { Width = w + 2, Height = h + 3, CornerRadius = new CornerRadius(r + 1), Background = s.Well, IsHitTestVisible = false };
                Canvas.SetLeft(well, x - 1); Canvas.SetTop(well, y - 1);
                c.Children.Add(well);
            }
            Canvas.SetLeft(b, x); Canvas.SetTop(b, y);
            c.Children.Add(b);
            if (name.StartsWith('M'))      // M1–M4: hover / selection marks and the macro tab (no light, so never a paint tab)
            {
                var list = new List<UIElement>();
                AddStateOverlays(list, name, x, y, w, h, b);
                AddBadges(list, name, x, y, w, h);
                foreach (var e in list) c.Children.Add(e);
            }
            return b;
        }
        // the roller: a drum with fine ridges between two end caps, the current mode on a tag in the middle
        // (v1.24, GPT specs: Switchyard = drum with smooth shoulders, Porcelain = a small satin roller + a tag beside it,
        // Key Atlas = diagonal hatching, Signal Mosaic = a speaker glyph on the Volume tag)
        double wheelW = 4 * Unit - 12;
        var ridgeTile = new DrawingGroup();
        ridgeTile.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 4, 10))));
        ridgeTile.Children.Add(new GeometryDrawing(s.KnurlDark, null, new RectangleGeometry(new Rect(0, 0, 1, 10))));
        ridgeTile.Children.Add(new GeometryDrawing(s.KnurlLight, null, new RectangleGeometry(new Rect(1, 0, 1, 10))));
        Brush ridges = new DrawingBrush(ridgeTile) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 4, 10), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
        if (s.Id == "ink")
        {
            // drafting hatch: 1 px strokes at 45 degrees, one every 5 px across
            var c0 = ((SolidColorBrush)s.KnurlLight).Color;
            ridges = new LinearGradientBrush(new GradientStopCollection { new(Colors.Transparent, 0), new(Colors.Transparent, 0.8), new(c0, 0.8), new(c0, 1) },
                                             new Point(0, 0), new Point(2.5, 2.5)) { MappingMode = BrushMappingMode.Absolute, SpreadMethod = GradientSpreadMethod.Repeat };
        }
        ridges.Freeze();
        var drum = Freeze(new LinearGradientBrush(new GradientStopCollection { new(s.Drum[0], 0), new(s.Drum[1], 0.46), new(s.Drum[2], 1) }, 90));
        var roller = new Grid();
        var badge = new TextBlock { FontSize = 12, FontFamily = KeyFont, FontWeight = FontWeights.Bold, Foreground = s.TagInk, VerticalAlignment = VerticalAlignment.Center,
                                    TextTrimming = TextTrimming.CharacterEllipsis, Text = WheelBadgeText() };
        _wheelBadge = badge;
        if (s.Id == "glass")
        {
            // Porcelain: a 48 x 16 satin roller on the left with six grooves, the mode tag beside it from x = 54
            var cyl = Freeze(new LinearGradientBrush(new GradientStopCollection { new(Rgb(0xC8C1B5), 0), new(Rgb(0xE9E2D6), 0.38), new(Rgb(0xB6AB9B), 1) }, 90));
            var body = new Grid { Width = 48, Height = 16, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-1, 4, 0, 0) };
            body.Children.Add(new Border { CornerRadius = new CornerRadius(6), Background = cyl, BorderBrush = F(0x9E9180), BorderThickness = new Thickness(1) });
            var grooves = new Canvas { IsHitTestVisible = false };
            foreach (double gx in new[] { 8.5, 14.5, 20.5, 26.5, 32.5, 38.5 })
                grooves.Children.Add(new Line { X1 = gx, X2 = gx, Y1 = 3, Y2 = 13, Stroke = s.KnurlDark, StrokeThickness = 1 });
            body.Children.Add(grooves);
            roller.Children.Add(body);
            badge.HorizontalAlignment = HorizontalAlignment.Center; badge.ToolTip = badge.Text;
            roller.Children.Add(new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(53, 3, 0, 0), Width = wheelW - 54 - 4, Height = 18,
                CornerRadius = new CornerRadius(5), Background = s.TagFill, BorderBrush = s.TagRim, BorderThickness = new Thickness(1), Padding = new Thickness(4, 0, 4, 1), Child = badge
            });
        }
        else
        {
            if (s.Id == "neon")
            {
                // Switchyard: a 20 px drum inset 7 from each end, smooth 8 px shoulders, the knurl only between them
                roller.Children.Add(new Border { Background = drum, CornerRadius = new CornerRadius(3), Margin = new Thickness(6, 1, 6, 1) });
                roller.Children.Add(new Border { Width = 8, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(6, 1, 0, 1), CornerRadius = new CornerRadius(3, 0, 0, 3), Background = s.WheelEnd });
                roller.Children.Add(new Border { Width = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 1, 6, 1), CornerRadius = new CornerRadius(0, 3, 3, 0), Background = s.WheelEnd });
                roller.Children.Add(new Border { Background = ridges, Margin = new Thickness(14, 3, 14, 3) });
            }
            else
            {
                double end = s.Id == "ink" ? 9 : 7;
                roller.Children.Add(new Border { Background = drum, CornerRadius = new CornerRadius(4), Margin = new Thickness(8, 1.5, 8, 1.5) });
                roller.Children.Add(new Border { Background = ridges, Margin = s.Id == "3d" ? new Thickness(10, 1.5, 10, 1.5) : s.Id == "ink" ? new Thickness(end + 1, 1.5, end + 1, 1.5) : new Thickness(16, 3.5, 16, 3.5) });
                if (s.Id == "3d")      // a crown line along the top of the drum
                    roller.Children.Add(new Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(12, 2.5, 12, 0), Fill = F(Lt ? 0xF4F7FAu : 0x707A87) });
                roller.Children.Add(new Border { Width = end, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(1, 2, 0, 2), CornerRadius = new CornerRadius(2), Background = s.WheelEnd });
                roller.Children.Add(new Border { Width = end, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 2, 1, 2), CornerRadius = new CornerRadius(2), Background = s.WheelEnd });
            }
            UIElement tagChild = badge;
            if (s.Id == "minimal")
            {
                // Signal Mosaic: a speaker glyph before "Volume" (the other modes: the name only)
                _wheelGlyph = new TextBlock { Text = "\uE767", FontFamily = IconFont, FontSize = 12, Width = 12, Foreground = s.TagInk, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 4, 0) };
                tagChild = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { _wheelGlyph, badge } };
            }
            roller.Children.Add(new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(8, 0, 8, 1), MinWidth = s.Id == "minimal" ? 72 : 60,
                MaxWidth = wheelW - 42, Height = s.Id == "minimal" ? 18 : 17, CornerRadius = new CornerRadius(s.Id == "minimal" ? 9 : 5), Background = s.TagFill, BorderBrush = s.TagRim, BorderThickness = new Thickness(1),
                Child = tagChild
            });
        }
        var wheel = Tile("Wheel", roller, x0 + 6, 4, 4 * Unit - 12, 26, s.WheelR);
        wheel.Background = s.WheelFill; wheel.BorderBrush = s.WheelRim;
        wheel.MouseEnter += (_, _) => wheel.BorderBrush = s.Hover;
        wheel.MouseLeave += (_, _) => ResetKeyBorders();
        for (int i = 0; i < 4; i++)
            Tile("M" + (i + 1), KeyFace(-1, "M" + (i + 1), "M" + (i + 1), new SolidColorBrush(), UnlitInk), x0 + i * Unit + 2, 38, Unit - 4, 54, CapRadius);
        UpdateWheelBadge();
    }

    void UpdateWheelBadge()
    {
        if (_wheelBadge is null || WheelModeBox is null) return;
        _wheelBadge.Text = WheelBadgeText();
        if (_wheelGlyph is not null) _wheelGlyph.Visibility = WheelMode is "volume" or "" ? Visibility.Visible : Visibility.Collapsed;
    }
    TextBlock? _wheelGlyph;

    string WheelBadgeText() => WheelModeBox is null ? L.T("Volume") : WheelMode switch
    {
        "scroll" => L.T("Scroll"), "hscroll" => L.T("Sideways"), "zoom" => L.T("Zoom"), "brightness" => L.T("Brightness"), "macros" => L.T("Macros"), _ => L.T("Volume")
    };

    /// <summary>v1.10 (D1): a frame the bridge pushed (only while the preview is shown, see UpdateTimers).</summary>
    void ShowFrame(string side, byte[] rgb)
    {
        if (!IsVisible) return;
        if (side != _side) BuildKeys(side);
        PollLocks();
        // v1.9.10: a still frame (static colour, lights off, a paused effect) changes nothing on the screen, and only the
        // keys whose colour changed are touched - every brush change makes WPF draw that key again
        if (_lastFrame is not null && rgb.AsSpan().SequenceEqual(_lastFrame)) return;
        _lastFrame = rgb;
        bool mosaic = _skin.Id == "minimal";
        foreach (var (i, (_, brush)) in _keys)
        {
            if (i * 3 + 2 >= rgb.Length) continue;
            var c = Color.FromRgb(rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]);
            bool off = c.R == 0 && c.G == 0 && c.B == 0;
            // v1.23: Signal Mosaic shows an off key as the bare cap (see-through field); 3D hides its lip and spill when
            // off; Porcelain's glaze follows the light's strength - all touched only when they change
            var show = mosaic && off ? Colors.Transparent : c;
            if (brush.Color != show)
            {
                bool wasOff = brush.Color.A == 0 || brush.Color is { R: 0, G: 0, B: 0 };
                brush.Color = show;
                if (wasOff != off && _offParts.TryGetValue(i, out var parts))
                    foreach (var e in parts) e.Visibility = off ? Visibility.Collapsed : Visibility.Visible;
                if (_glazes.TryGetValue(i, out var gl))
                {
                    double o = GlazeOpacity(c);
                    foreach (var e in gl) if (e.Opacity != o) e.Opacity = o;
                }
            }
            // keep the legend readable on its cap (LegendFor); only touched when the choice changes
            if (_inkLegends.TryGetValue(i, out var lines) && lines.Count > 0 && LegendFor(c, brush) is Brush want && lines[0].Foreground != want)
                foreach (var l in lines) l.Foreground = want;
        }
    }
    byte[]? _lastFrame;
}
