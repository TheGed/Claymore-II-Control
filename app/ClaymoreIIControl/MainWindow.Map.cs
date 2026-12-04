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

    // ---- per look: cap shape, edge, legend and the unlit (M1-M4) caps -------------------------------------------------
    double CapRadius => KeyStyle switch { "glass" => 7, "ink" => 3, "minimal" => 5, _ => 6 };
    double EdgeWidth => KeyStyle == "neon" ? 1.5 : 1;
    /// <summary>The cap's outline: the light itself for Neon, nothing for Ink and dark Minimal.</summary>
    Brush KeyEdge(SolidColorBrush light) => KeyStyle switch
    {
        "neon" => light,
        "glass" => Frozen(Rgb(0xFFFFFF, 60)),
        "ink" => Brushes.Transparent,
        "minimal" => Lt ? Frozen(Rgb(0xD3D7DD)) : Brushes.Transparent,
        _ => Lt ? Frozen(Rgb(0x9AA0A8)) : Frozen(Rgb(0x050506))
    };
    Brush UnlitCap => KeyStyle switch
    {
        "neon" => Frozen(Rgb(0x0A0B0E)),
        "glass" => Frozen(Rgb(0xFFFFFF, 22)),
        "ink" => Frozen(Rgb(0xC9C7C0)),
        "minimal" => Lt ? Brushes.White : Frozen(Rgb(0x1C1D22)),
        _ => Lt ? Grad(Rgb(0xF4F5F7), Rgb(0xD5D9DE), 90) : Grad(Rgb(0x2A2C31), Rgb(0x16171A), 90)
    };
    Brush UnlitEdge => KeyStyle switch
    {
        "neon" => Frozen(Rgb(0x4A4E57)),
        "glass" => Frozen(Rgb(0xFFFFFF, 50)),
        "ink" => Brushes.Transparent,
        "minimal" => Lt ? Frozen(Rgb(0xD3D7DD)) : Brushes.Transparent,
        _ => Lt ? Frozen(Rgb(0x9AA0A8)) : Frozen(Rgb(0x050506))
    };
    Brush UnlitInk => KeyStyle switch
    {
        "ink" => Frozen(Rgb(0x3A3C42)),
        "glass" => Frozen(Rgb(0xC8CCD4)),
        "minimal" => MinimalInk,
        _ => Lt ? Frozen(Rgb(0x5B6068)) : Frozen(Rgb(0x9A9EA6))
    };
    static Brush MinimalInk => Lt ? Frozen(Rgb(0x2A2D33)) : Frozen(Rgb(0xD4D7DD));
    static readonly Brush InkDark = Frozen(Rgb(0x0A0A0E, 210)), InkLight = Frozen(Rgb(0xFFFFFF, 235));

    string LastSide => _app.LastSide is "left" or "none" ? _app.LastSide : "right";

    void BuildKeys(string side)
    {
        _side = side; _lastFrame = null;           // new key brushes: the next frame paints them all
        NoNumpadChip.Visibility = side == "none" ? Visibility.Visible : Visibility.Collapsed;
        KeyCanvas.Children.Clear();
        _keys.Clear(); _badges.Clear(); _pending3dBrush.Clear(); _inkLegends.Clear(); _numSubLines.Clear();
        DrawMap(KeyCanvas, side);
        ResetKeyBorders();
        UpdateKeyTips();
        KeySkinsChanged();
        BuildBatteryMini();      // Device › Overview's logo + bars share the new brushes
    }

    /// <summary>Draws the keyboard map onto <paramref name="c"/> (900 x 300): keys registered in _keys for the frame
    /// colours, clicks, tooltips, macro dots. (v1.9: the look-only copy mode is gone; nothing used it.)</summary>
    void DrawMap(Canvas c, string side)
    {
        var badges = new List<UIElement>();
        var all = KeyboardLayout.Keys(side, _iso);
        DrawUnder(c, all);
        foreach (var k in all)
        {
            // a key drawn in two pieces (ISO Enter) shares one brush
            var brush = k.Index >= 0 && _keys.TryGetValue(k.Index, out var prev) ? prev.brush
                      : k.Index >= 0 && _pending3dBrush.Remove(k.Index, out var pb) ? pb : new SolidColorBrush(Color.FromRgb(40, 40, 46));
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
            Canvas.SetLeft(b, k.X * Unit + 2); Canvas.SetTop(b, k.Y * Unit + 2 + PreviewTop);
            c.Children.Add(b);
            if (k.Index >= 0) _keys.TryAdd(k.Index, (b, brush));
            if (!_badges.ContainsKey(k.Name))       // a key drawn in two pieces (ISO Enter) gets one pair
                AddBadges(badges, k.Name, k.X * Unit + 2, k.Y * Unit + 2 + PreviewTop, b.Width, b.Height);
        }
        foreach (var e in badges) c.Children.Add(e);     // after all keys, so a badge is never under a neighbour
        BuildLogoAndBars(c, side, true);
        BuildSpecialKeys(c, side);
    }

    /// <summary>The light brush of key-table entry i (the real map's, so copies follow the live colours).</summary>
    SolidColorBrush LightBrush(int i, bool live) =>
        !live && _keys.TryGetValue(i, out var k) ? k.brush : new SolidColorBrush(Color.FromRgb(40, 40, 46));

    /// <summary>The keycap's own fill per look (the light tints Neon and Glass in KeyFace).</summary>
    Brush CapBackground(SolidColorBrush light) => KeyStyle switch
    {
        "ink" => light,
        "neon" => Frozen(Rgb(0x101217)),       // dark cap, so a key that is off keeps its shape
        "glass" => Brushes.Transparent,
        "minimal" => Lt ? Brushes.White : Frozen(Rgb(0x1C1D22)),
        _ => Skirt3d
    };

    // ---- 3D (research: brushed-aluminium plate on a black body, matte black caps with an inset top, light from the
    // top-left, RGB light leaking out at the cap base) -------------------------------------------------------------------
    static Brush Grad(Color a, Color b, double angle) { var g = new LinearGradientBrush(a, b, angle); g.Freeze(); return g; }
    static Brush Skirt3d => Lt
        ? Grad(Color.FromRgb(0xFB, 0xFB, 0xFC), Color.FromRgb(0xB9, 0xBE, 0xC6), 90)
        : Grad(Color.FromRgb(0x17, 0x18, 0x1B), Color.FromRgb(0x08, 0x09, 0x0B), 90);
    static Brush Top3d => Lt
        ? Grad(Color.FromRgb(0xF4, 0xF5, 0xF7), Color.FromRgb(0xE2, 0xE5, 0xE9), 90)
        : new LinearGradientBrush(new GradientStopCollection { new(Rgb(0x2A2C31), 0), new(Rgb(0x1D1F23), 0.55), new(Rgb(0x191A1E), 1) }, 90);

    /// <summary>Brushed metal: a soft left-to-right sheen (dark gunmetal, or silver in light themes).</summary>
    static Brush PlateSheen(bool light)
    {
        var b = light
            ? new LinearGradientBrush(new GradientStopCollection { new(Color.FromRgb(0xC4, 0xC8, 0xCE), 0), new(Color.FromRgb(0xE4, 0xE7, 0xEB), 0.45), new(Color.FromRgb(0xBC, 0xC1, 0xC8), 1) }, 0)
            : new LinearGradientBrush(new GradientStopCollection { new(Color.FromRgb(0x24, 0x27, 0x2C), 0), new(Color.FromRgb(0x34, 0x38, 0x3F), 0.45), new(Color.FromRgb(0x20, 0x23, 0x28), 1) }, 0);
        b.Freeze();
        return b;
    }

    /// <summary>Fine horizontal streaks over the sheen (a tiled drawing).</summary>
    static Brush PlateStreaks(bool light)
    {
        var tile = new DrawingGroup();
        tile.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 60, 6))));
        var hi = new Pen(new SolidColorBrush(light ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(16, 255, 255, 255)), 0.6);
        var lo = new Pen(new SolidColorBrush(light ? Color.FromArgb(22, 0, 0, 0) : Color.FromArgb(34, 0, 0, 0)), 0.6);
        tile.Children.Add(new GeometryDrawing(null, hi, new LineGeometry(new Point(0, 1.5), new Point(38, 1.5))));
        tile.Children.Add(new GeometryDrawing(null, lo, new LineGeometry(new Point(20, 4.2), new Point(60, 4.2))));
        var b = new DrawingBrush(tile) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 60, 6), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
        b.Freeze();
        return b;
    }

    /// <summary>Glass: a frosted board with two soft colour clouds (violet top-left, teal bottom-right).</summary>
    static UIElement GlassClouds()
    {
        RadialGradientBrush Cloud(uint c, double x, double y, double r)
        {
            var g = new RadialGradientBrush(Rgb(c, 150), Rgb(c, 0)) { Center = new Point(x, y), GradientOrigin = new Point(x, y), RadiusX = r, RadiusY = r * 1.9 };
            g.Freeze(); return g;
        }
        var grid = new Grid();
        grid.Children.Add(new Border { CornerRadius = new CornerRadius(9), Background = Cloud(0x5B3A9E, 0.2, 0.2, 0.45) });
        grid.Children.Add(new Border { CornerRadius = new CornerRadius(9), Background = Cloud(0x167A78, 0.8, 0.7, 0.5) });
        return grid;
    }

    /// <summary>Under the keys: the case plates (main keyboard and numpad module, each from the top strip with the logo /
    /// M keys down to its lowest key) in the look's own colours, then per key what shows around the cap - for 3D a drop
    /// shadow and the RGB light leaking out, for Neon a soft halo (the key's own live brush, so it follows every frame).</summary>
    void DrawUnder(Canvas c, IReadOnlyList<KeyRect> keys)
    {
        string look = KeyStyle;
        foreach (var grp in keys.GroupBy(k => k.Name.StartsWith("Num")))
        {
            double x0 = grp.Min(k => k.X) * Unit, x1 = grp.Max(k => k.X + k.W) * Unit, y1 = grp.Max(k => k.Y + k.H) * Unit + PreviewTop;
            var plate = new Border { Width = x1 - x0 + 16, Height = y1 + 6, CornerRadius = new CornerRadius(10), IsHitTestVisible = false, BorderThickness = new Thickness(1) };
            switch (look)
            {
                case "neon": plate.Background = Frozen(Rgb(0x0A0B0E)); plate.BorderBrush = Frozen(Rgb(0x1C1E24)); break;
                case "glass": plate.Background = Frozen(Rgb(0x14151A)); plate.BorderBrush = Frozen(Rgb(0xFFFFFF, 28)); plate.Child = GlassClouds(); break;
                case "ink": plate.Background = Frozen(Rgb(0xE9E7E1)); plate.BorderBrush = Frozen(Rgb(0xD3D0C8)); break;
                case "minimal": plate.Background = Frozen(Lt ? Rgb(0xF1F2F4) : Rgb(0x121317)); plate.BorderBrush = Frozen(Lt ? Rgb(0xDADDE2) : Rgb(0x1F2126)); break;
                default:
                    plate.Background = PlateSheen(Lt); plate.BorderThickness = new Thickness(1.2);
                    plate.BorderBrush = Grad(Lt ? Color.FromRgb(0xF7, 0xF8, 0xFA) : Color.FromRgb(0x50, 0x55, 0x5E), Lt ? Color.FromRgb(0x8E, 0x94, 0x9C) : Color.FromRgb(0x08, 0x09, 0x0B), 90);
                    plate.Child = new Border { CornerRadius = new CornerRadius(9), Background = PlateStreaks(Lt) };
                    break;
            }
            Canvas.SetLeft(plate, x0 - 8); Canvas.SetTop(plate, 2);
            c.Children.Add(plate);
        }
        if (look is not ("3d" or "neon")) return;
        var shadow = Frozen(Color.FromArgb((byte)(Lt ? 70 : 170), 0, 0, 0));
        foreach (var k in keys)
        {
            double x = k.X * Unit + 2, y = k.Y * Unit + 2 + PreviewTop, w = k.W * Unit - 4, h = k.H * Unit - 4;
            if (look == "3d")
            {
                var sh = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(6), Background = shadow, IsHitTestVisible = false };
                Canvas.SetLeft(sh, x + 1); Canvas.SetTop(sh, y + 2.5);
                c.Children.Add(sh);
            }
            if (k.Index < 0) continue;
            if (!_pending3dBrush.TryGetValue(k.Index, out var brush)) _pending3dBrush[k.Index] = brush = new SolidColorBrush(Color.FromRgb(40, 40, 46));
            // 3D: the light leaks out around the cap, strongest at the base; Neon: a faint halo round the line
            foreach (var (grow, op, dy) in look == "3d" ? new[] { (3.0, 0.16, 1.5), (1.5, 0.32, 1.0) } : new[] { (2.5, 0.16, 0.0) })
            {
                var glow = new Border { Width = w + 2 * grow, Height = h + 2 * grow, CornerRadius = new CornerRadius(CapRadius + grow), Background = brush, Opacity = op, IsHitTestVisible = false };
                Canvas.SetLeft(glow, x - grow); Canvas.SetTop(glow, y - grow + dy);
                c.Children.Add(glow);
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
        Text = s, FontSize = size, FontFamily = KeyFont, FontWeight = FontWeights.SemiBold, Foreground = fg,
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
        if (lines.Count > 1) lines[0].Opacity = 0.85;
        foreach (var l in lines) sp.Children.Add(l);
        FrameworkElement result = sp;
        if (below is not null)
        {
            // v1.22 (user: the numbers moved off centre, the second function was too small): the number stays where every
            // other legend is, the second function sits on the cap's bottom edge; hidden while a badge tab is shown there
            var sub = LegendLine(below, below.Length == 1 ? 9.5 : 8, fg, 1.0);     // the arrows draw small in this font
            sub.VerticalAlignment = VerticalAlignment.Bottom; sub.Opacity = 0.85 * opacity; sub.IsHitTestVisible = false;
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
    static readonly Brush LegendGreyDark = Frozen(Rgb(0x8A8F99)), LegendGreyLight = Frozen(Rgb(0x5B6068));
    static readonly Brush GlassInk = Frozen(Rgb(0xFFFFFF, 240)), GlassInkDark = Frozen(Rgb(0x1A1C22, 220));
    /// <summary>The legend colour for a key colour: Ink flips dark / white by the key's brightness; a legend lit in the
    /// key's colour (3D, Neon) turns neutral grey when that colour would vanish on the cap (a key that is off on a dark
    /// cap, a very light colour on 3D's light caps); Glass is white, dark on a near-white key. Minimal keeps its own (null).</summary>
    Brush? LegendFor(Color c, SolidColorBrush light) => KeyStyle switch
    {
        "ink" => IsBright(c) ? InkDark : InkLight,
        "neon" => IsOff(c) ? LegendGreyDark : light,
        "glass" => Luma(c) > 0.8 ? GlassInkDark : GlassInk,
        "3d" => Lt ? (Luma(c) > 0.72 ? LegendGreyLight : light) : (IsOff(c) ? LegendGreyDark : light),
        _ => null
    };
    /// <summary>Space kept free under the legend for the badge tabs (3D: inside the top face, which already ends 5 px up).</summary>
    double LegendLift => KeyStyle == "3d" ? 3 : 7;

    UIElement KeyFace(int index, string name, string text, SolidColorBrush light)
    {
        var g = new Grid();
        double r = CapRadius - 1;
        switch (KeyStyle)
        {
            case "neon":
                // a line in the key's colour (the Border's edge), a faint tint inside, the legend lit in the colour
                // (a faint grey copy under the lit legend keeps a dark / unlit key readable)
                g.Children.Add(new Rectangle { Fill = light, Opacity = 0.08, RadiusX = r, RadiusY = r });
                g.Children.Add(Legend(index, name, text, LegendFor(light.Color, light) ?? light));
                g.Children.Add(Legend(-1, name, text, Frozen(Rgb(0xFFFFFF)), 0.28));   // a white core: deep blues stay readable
                break;
            case "glass":
                // frosted tinted glass: the colour, a gloss from the top-left, white legends
                g.Children.Add(new Rectangle { Fill = light, OpacityMask = GlassFade, RadiusX = r, RadiusY = r });
                g.Children.Add(new Rectangle { Fill = GlassGloss, RadiusX = r, RadiusY = r });
                g.Children.Add(Legend(index, name, text, LegendFor(light.Color, light)!));
                break;
            case "ink":
                // the cap is the light itself; the legend is dark on bright colours and white on dark ones (ShowFrame)
                g.Children.Add(Legend(index, name, text, LegendFor(light.Color, light)!));
                break;
            case "minimal":
                // a neutral cap and legend; the colour is a bar along the bottom edge
                g.Children.Add(new Border { Height = 3, VerticalAlignment = VerticalAlignment.Bottom, Background = light, CornerRadius = new CornerRadius(0, 0, r, r) });
                g.Children.Add(Legend(index, name, text, MinimalInk));
                break;
            default:
                {
                    // 3D: the Border is the cap's side wall (dark, lit from above); the top face is inset more at the bottom
                    // (seen slightly from the front). The legend shines through in the key's colour over a faint grey copy,
                    // so unlit keys stay readable.
                    var top = new Border
                    {
                        Margin = new Thickness(3, 1.5, 3, 5), CornerRadius = new CornerRadius(4), Background = Top3d,
                        BorderBrush = Frozen(Lt ? Color.FromArgb(220, 255, 255, 255) : Color.FromArgb(26, 255, 255, 255)),
                        BorderThickness = new Thickness(0, 1, 0, 0)
                    };
                    var tg = new Grid();
                    tg.Children.Add(Legend(index, name, text, LegendFor(light.Color, light) ?? light));
                    if (!Lt) tg.Children.Add(Legend(-1, name, text, Frozen(Rgb(0xFFFFFF)), 0.22));     // shine-through: a lighter core
                    top.Child = tg;
                    g.Children.Add(top);
                    break;
                }
        }
        return g;
    }
    static readonly Brush GlassGloss = MakeGlassGloss();
    /// <summary>Glass: the colour strongest at the top-left, thinner towards the bottom-right (as tinted glass).</summary>
    static readonly Brush GlassFade = MakeGlassFade();
    static Brush MakeGlassFade()
    {
        var b = new LinearGradientBrush(Color.FromArgb(175, 0, 0, 0), Color.FromArgb(80, 0, 0, 0), new Point(0.2, 0), new Point(0.8, 1));
        b.Freeze();
        return b;
    }
    static Brush MakeGlassGloss()
    {
        var b = new LinearGradientBrush(new GradientStopCollection { new(Rgb(0xFFFFFF, 70), 0), new(Rgb(0xFFFFFF, 14), 0.45), new(Rgb(0xFFFFFF, 0), 1) }, new Point(0, 0), new Point(0.6, 1));
        b.Freeze();
        return b;
    }

    // ---- badges --------------------------------------------------------------------------------------------------------
    const double BadgeW = 15, BadgeH = 13;

    /// <summary>Creates the (hidden) badge pair for a key whose cap is at (x, y) with size w x h: tabs flush in the cap's
    /// bottom corners, following its corner radius (user, 2026-12-01) - fixed colour (brush) bottom-left, macro (M)
    /// bottom-right. Two tabs are 30 px wide on a 36 px cap, so they never touch; the legend sits above them. Minimal:
    /// the tabs stand on the colour bar (the brush tab has the bar's colour, so it grows out of it).</summary>
    void AddBadges(List<UIElement> into, string name, double x, double y, double w, double h)
    {
        double r = CapRadius;
        Border Badge(UIElement child, double left, CornerRadius cr)
        {
            var b = new Border { Width = BadgeW, Height = BadgeH, CornerRadius = cr, Child = child, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            Canvas.SetLeft(b, left); Canvas.SetTop(b, y + h - BadgeH);
            into.Add(b);
            return b;
        }
        var fix = Badge(new TextBlock { Text = "", FontFamily = IconFont, FontSize = 8.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                        x, new CornerRadius(0, 5, 0, r));
        // v1.17 (user): Ink gets the same light M tab as the other looks (its black tab looked awful), with a dark rim
        // so it stays apart from a light cap
        var mac = Badge(new TextBlock { Text = "M", FontFamily = KeyFont, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Frozen(Rgb(0x0B0B0D)),
                                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                        x + w - BadgeW, new CornerRadius(5, 0, r, 0));
        mac.Background = Frozen(Rgb(0xE9EAED));
        if (KeyStyle == "ink") { mac.BorderBrush = Frozen(Rgb(0x0B0B0D, 140)); mac.BorderThickness = new Thickness(1); }
        _badges[name] = (fix, mac);
        if (_numSubLines.TryGetValue(name, out var subs))
        {
            void Sync(object? s, DependencyPropertyChangedEventArgs e)
            {
                var v = fix.IsVisible || mac.IsVisible ? Visibility.Hidden : Visibility.Visible;
                foreach (var t in subs) t.Visibility = v;
            }
            fix.IsVisibleChanged += Sync; mac.IsVisibleChanged += Sync;
        }
    }

    /// <summary>Shows the brush badge in the key's fixed colour (brush glyph black or white, whichever reads) or hides it.
    /// Ink: a dark tab with a white brush (the cap itself already shows the colour). A very dark colour gets a grey rim
    /// so the tab still shows on a dark cap.</summary>
    void ShowFixedBadge(string name, string? hex)
    {
        if (!_badges.TryGetValue(name, out var bd)) return;
        if (hex is null || hex.Length != 6) { bd.fix.Visibility = Visibility.Collapsed; return; }
        var c = Color.FromRgb(Convert.ToByte(hex[..2], 16), Convert.ToByte(hex[2..4], 16), Convert.ToByte(hex[4..], 16));
        var glyph = (TextBlock)bd.fix.Child;
        double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
        // v1.17 (user: Ink's black tabs "look awful"): every look, Ink too, shows the tab in the key's colour
        bd.fix.Background = Frozen(c);
        glyph.Foreground = lum > 0.6 ? Frozen(Color.FromRgb(0x11, 0x11, 0x11)) : Brushes.White;
        bool rim = lum < 0.18 || KeyStyle == "ink";          // Ink: the cap is the same colour, a light rim sets the tab off
        bd.fix.BorderBrush = rim ? Frozen(KeyStyle == "ink" ? Rgb(0xFFFFFF, 200) : Rgb(0x8A8F99)) : null;
        bd.fix.BorderThickness = new Thickness(rim ? 1 : 0);
        bd.fix.Visibility = Visibility.Visible;
    }

    /// <summary>Top-left of the main keyboard: the keyboard logo (key-table entries 0 = LogoLeft and 1 = LogoRight, drawn as
    /// the left and right half of the logo — which LED lights which half is unverified) and the 4 battery-indicator
    /// bars stacked on top of each other (Bar1 at the bottom … Bar4 at the top), rendered by the bridge after the keys.</summary>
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
        for (int j = 0; j < 2; j++)
        {
            var brush = LightBrush(j, live);
            // v1.17: the part of the logo this light shows (own logo: C = left light, II = right light)
            var half = new Border { Child = MapLogo.Part(j, brush, LogoW, LogoH), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                                    Tag = KeyboardLayout.Names[j], IsHitTestVisible = false };
            logoCanvas.Children.Add(half);
            if (live) _keys[j] = (half, brush);
        }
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
                Width = BarW, Height = BarH, CornerRadius = new CornerRadius(0.8), Background = brush, BorderThickness = new Thickness(0.6), BorderBrush = CapEdge,
                RenderTransform = new SkewTransform(-45, 0), Tag = "Bar" + bar      // x' = x - y: the bottom edge sits BarH further left
            };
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

    /// <summary>The numpad's wheel (a knurled roller with a mode badge) and M1–M4 above the numpad, as on the keyboard.
    /// They have no light; a click opens them in Macros &amp; wheel.</summary>
    void BuildSpecialKeys(Canvas c, string side)
    {
        _specialTiles.Clear();
        if (side == "none") return;                    // M1–M4 and the wheel are on the numpad
        double x0 = (side == "left" ? 0 : 18.5) * Unit;
        var fill = UnlitCap;            // v1.15: M1-M4 have no light - the look's unlit cap, never a colour
        var label = Frozen(Rgb(0xFFFFFF, 0xE6));   // wheel badge text (on its own dark pill)
        Border Tile(string name, UIElement child, double x, double y, double w, double h, double r)
        {
            var b = new Border
            {
                Width = w, Height = h, CornerRadius = new CornerRadius(r), Background = fill, Tag = name,
                BorderThickness = new Thickness(EdgeWidth), BorderBrush = UnlitEdge, Child = child
            };
            { b.Cursor = Cursors.Hand; b.MouseLeftButtonUp += Key_Click; _specialTiles[name] = b; }
            Canvas.SetLeft(b, x); Canvas.SetTop(b, y);
            c.Children.Add(b);
            if (name.StartsWith('M'))      // M1–M4: the macro badge (no light, so never a brush badge)
            {
                var list = new List<UIElement>();
                AddBadges(list, name, x, y, w, h);
                foreach (var e in list) c.Children.Add(e);
            }
            return b;
        }
        // the roller: fine vertical ridges between two end caps, a badge with the current mode on top
        var ridges = new DrawingBrush(new GeometryDrawing(Frozen(Color.FromArgb(70, 255, 255, 255)), null, new RectangleGeometry(new Rect(0, 0, 1.4, 10))))
        { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 4, 10), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
        var roller = new Grid();
        roller.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromRgb(0x3A, 0x3E, 0x46), Color.FromRgb(0x14, 0x16, 0x1A), 90), CornerRadius = new CornerRadius(4), Margin = new Thickness(10, 1, 10, 1) });
        roller.Children.Add(new Border { Background = ridges, CornerRadius = new CornerRadius(4), Margin = new Thickness(10, 1, 10, 1) });
        roller.Children.Add(new Border { Width = 9, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(5, 2, 2, 5), Background = Frozen(Color.FromRgb(0x2C, 0x30, 0x37)) });
        roller.Children.Add(new Border { Width = 9, HorizontalAlignment = HorizontalAlignment.Right, CornerRadius = new CornerRadius(2, 5, 5, 2), Background = Frozen(Color.FromRgb(0x2C, 0x30, 0x37)) });
        var badge = new TextBlock { FontSize = 12, FontFamily = KeyFont, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Text = WheelBadgeText() };
        _wheelBadge = badge;
        roller.Children.Add(new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(8, 0, 8, 0),   // v1.22 (user): 9.5 -> 12, it was too small
            CornerRadius = new CornerRadius(8), Background = Frozen(Color.FromArgb(0xD0, 0x10, 0x12, 0x16)),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = "⇅ ", FontSize = 12, Foreground = label, VerticalAlignment = VerticalAlignment.Center }, badge } }
        });
        var wheel = Tile("Wheel", roller, x0 + 6, 4, 4 * Unit - 12, 26, 13);
        wheel.Background = Brushes.Transparent;
        // hover: glow in the accent colour, so it reads as clickable
        wheel.MouseEnter += (_, _) => { wheel.BorderBrush = (Brush)FindResource("AccentBrush"); wheel.Effect = new DropShadowEffect { Color = ((SolidColorBrush)FindResource("AccentBrush")).Color, BlurRadius = 12, ShadowDepth = 0, Opacity = 0.9 }; };
        wheel.MouseLeave += (_, _) => { wheel.Effect = null; ResetKeyBorders(); };
        for (int i = 0; i < 4; i++)
            Tile("M" + (i + 1), new TextBlock { Text = "M" + (i + 1), FontSize = 12.5, FontFamily = KeyFont, FontWeight = FontWeights.SemiBold, Foreground = UnlitInk, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                 x0 + i * Unit + 2, 38, Unit - 4, 54, CapRadius);
        UpdateWheelBadge();
    }

    void UpdateWheelBadge()
    {
        if (_wheelBadge is null || WheelModeBox is null) return;
        _wheelBadge.Text = WheelBadgeText();
    }

    string WheelBadgeText() => WheelModeBox is null ? L.T("Volume") : WheelMode switch
    {
        "scroll" => L.T("Scroll"), "hscroll" => L.T("Sideways"), "zoom" => L.T("Zoom"), "brightness" => L.T("Brightness"), "macros" => L.T("Macros"), _ => L.T("Volume")
    };

    /// <summary>v1.10 (D1): a frame the bridge pushed (only while the preview is shown, see UpdateTimers).</summary>
    void ShowFrame(string side, byte[] rgb)
    {
        if (!IsVisible) return;
        if (side != _side) BuildKeys(side);
        // v1.9.10: a still frame (static colour, lights off, a paused effect) changes nothing on the screen, and only the
        // keys whose colour changed are touched - every brush change makes WPF draw that key again
        if (_lastFrame is not null && rgb.AsSpan().SequenceEqual(_lastFrame)) return;
        _lastFrame = rgb;
        foreach (var (i, (_, brush)) in _keys)
        {
            if (i * 3 + 2 >= rgb.Length) continue;
            var c = Color.FromRgb(rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]);
            if (brush.Color != c) brush.Color = c;
            // keep the legend readable on its cap (LegendFor); only touched when the choice changes
            if (_inkLegends.TryGetValue(i, out var lines) && lines.Count > 0 && LegendFor(c, brush) is Brush want && lines[0].Foreground != want)
                foreach (var l in lines) l.Foreground = want;
        }
    }
    byte[]? _lastFrame;
}
