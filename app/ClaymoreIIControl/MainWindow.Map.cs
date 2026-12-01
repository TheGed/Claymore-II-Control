using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

// v1.6 keyboard map: five key styles (Settings › Appearance › Keyboard skin), the ROG logo in two halves (one per logo
// LED), the 4 stacked battery bars, M1–M4 and the numpad wheel as a knurled roller with a mode badge.
public partial class MainWindow
{
    const double PreviewTop = 40;                 // strip above the keys for the logo, the bars and the wheel
    readonly Dictionary<string, Border> _specialTiles = new();
    /// <summary>Corner badges per key (v1.8, user choice "key colour + neutral M"): a lock badge bottom-right filled
    /// with the key's fixed colour (ResetKeyBorders) and a neutral "M" badge top-right for a macro or remap
    /// (UpdateKeyTips). They sit on the map canvas above every key, so no key skin can hide them; not clickable.</summary>
    readonly Dictionary<string, (Border fix, Border mac)> _badges = new();
    /// <summary>Glow strip / Minimal dot per key (first piece only), moved aside for the lock badge.</summary>
    readonly Dictionary<string, FrameworkElement> _lightMarks = new();
    TextBlock? _wheelBadge;
    static readonly FontFamily IconFont = new(L.T("Segoe Fluent Icons, Segoe MDL2 Assets"));
    // map colours follow the theme (ThemeManager: Map*Brush); read when the keys are built
    Brush KeyCap => (Brush)FindResource("MapCapBrush");
    Brush KeyLabel => (Brush)FindResource("MapInkBrush");
    Brush CapEdge => (Brush)FindResource("MapEdgeBrush");
    internal Brush MapEdge => CapEdge;
    static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    /// <summary>Keycap font: Oxanium (bundled, OFL; closest free match to the keycaps), Bahnschrift as a fallback.</summary>
    static readonly FontFamily KeyFont = new(new Uri("pack://application:,,,/"), "./Fonts/#Oxanium, Bahnschrift, Segoe UI");
    string KeyStyle => _app.KeyStyle;

    void BuildKeys(string side)
    {
        _side = side; _lastFrame = null;           // new key brushes: the next frame paints them all
        NoNumpadChip.Visibility = side == "none" ? Visibility.Visible : Visibility.Collapsed;
        KeyCanvas.Children.Clear();
        _keys.Clear(); _badges.Clear(); _pending3dBrush.Clear(); _lightMarks.Clear(); _hasFix.Clear();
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
        if (KeyStyle is "3d" or "3dsoft") Draw3dUnder(c, all, KeyStyle == "3dsoft");
        foreach (var k in all)
        {
            // a key drawn in two pieces (ISO Enter) shares one brush
            var brush = k.Index >= 0 && _keys.TryGetValue(k.Index, out var prev) ? prev.brush
                      : k.Index >= 0 && _pending3dBrush.Remove(k.Index, out var pb) ? pb : new SolidColorBrush(Color.FromRgb(40, 40, 46));
            var b = new Border
            {
                Width = k.W * Unit - 4, Height = k.H * Unit - 4, CornerRadius = new CornerRadius(KeyStyle is "real" or "3d" or "3dsoft" ? 6 : 5),
                Background = CapBackground(brush), BorderThickness = new Thickness(1), BorderBrush = CapEdge,
                Tag = k.Name, Child = KeyFace(k.Name, k.Label, brush)
            };
            if (KeyStyle == "real") b.Effect = new DropShadowEffect { Color = Colors.White, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.0 };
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

    /// <summary>The keycap's own fill per style: dark caps (glow, real), the light itself (fill), nothing (outline, minimal).</summary>
    Brush CapBackground(SolidColorBrush light) => KeyStyle switch
    {
        "fill" => light,
        "outline" or "minimal" => Brushes.Transparent,
        "3d" or "3dsoft" => Skirt3d,
        "real" => ThemeManager.IsLight ? new LinearGradientBrush(Color.FromRgb(0xF7, 0xF8, 0xFA), Color.FromRgb(0xD9, 0xDC, 0xE1), 90)
                                       : new LinearGradientBrush(Color.FromRgb(0x2A, 0x2E, 0x36), Color.FromRgb(0x15, 0x17, 0x1C), 90),
        _ => KeyCap
    };

    // ---- v1.9.2 "3D" skin (research: brushed-aluminium plate on a black body, matte black caps with an inset top,
    // light from the top-left, RGB glow at the cap base) ----------------------------------------------------------
    static Brush Grad(Color a, Color b, double angle) { var g = new LinearGradientBrush(a, b, angle); g.Freeze(); return g; }
    static Brush Skirt3d => ThemeManager.IsLight
        ? Grad(Color.FromRgb(0xFB, 0xFB, 0xFC), Color.FromRgb(0xB9, 0xBE, 0xC6), 90)
        : Grad(Color.FromRgb(0x3B, 0x3F, 0x47), Color.FromRgb(0x0E, 0x10, 0x13), 90);
    static Brush Top3d => ThemeManager.IsLight
        ? Grad(Color.FromRgb(0xF4, 0xF5, 0xF7), Color.FromRgb(0xE2, 0xE5, 0xE9), 90)
        : Grad(Color.FromRgb(0x27, 0x2A, 0x31), Color.FromRgb(0x1C, 0x1E, 0x23), 90);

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

    /// <summary>Under the 3D keys: the case plates (main keyboard and numpad module, each from the top strip with the
    /// logo / M keys down to its lowest key), then per key a drop shadow down-right and the RGB light leaking out
    /// around the cap (the key's own live brush, so it follows every frame).</summary>
    void Draw3dUnder(Canvas c, IReadOnlyList<KeyRect> keys, bool soft)
    {
        bool lt = ThemeManager.IsLight;
        foreach (var grp in keys.GroupBy(k => k.Name.StartsWith("Num")))
        {
            double x0 = grp.Min(k => k.X) * Unit, x1 = grp.Max(k => k.X + k.W) * Unit, y1 = grp.Max(k => k.Y + k.H) * Unit + PreviewTop;
            var plate = new Border
            {
                Width = x1 - x0 + 16, Height = y1 + 6, CornerRadius = new CornerRadius(10), Background = PlateSheen(lt), IsHitTestVisible = false,
                BorderThickness = new Thickness(1.2),
                BorderBrush = Grad(lt ? Color.FromRgb(0xF7, 0xF8, 0xFA) : Color.FromRgb(0x50, 0x55, 0x5E), lt ? Color.FromRgb(0x8E, 0x94, 0x9C) : Color.FromRgb(0x08, 0x09, 0x0B), 90),
                Child = new Border { CornerRadius = new CornerRadius(9), Background = PlateStreaks(lt) }
            };
            Canvas.SetLeft(plate, x0 - 8); Canvas.SetTop(plate, 2);
            c.Children.Add(plate);
        }
        var shadow = Frozen(Color.FromArgb((byte)(lt ? 70 : 160), 0, 0, 0));
        foreach (var k in keys)
        {
            double x = k.X * Unit + 2, y = k.Y * Unit + 2 + PreviewTop, w = k.W * Unit - 4, h = k.H * Unit - 4;
            var sh = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(6), Background = shadow, IsHitTestVisible = false };
            Canvas.SetLeft(sh, x + 1); Canvas.SetTop(sh, y + 2.5);
            c.Children.Add(sh);
            if (k.Index < 0) continue;
            if (!_pending3dBrush.TryGetValue(k.Index, out var brush)) _pending3dBrush[k.Index] = brush = new SolidColorBrush(Color.FromRgb(40, 40, 46));
            if (soft)
            {
                // "3D soft": only the light that leaks out under the cap onto the plate, below the key
                var leak = new Border { Width = w - 4, Height = 7, CornerRadius = new CornerRadius(3.5), Background = brush, Opacity = 0.55, IsHitTestVisible = false,
                                        Effect = null };
                Canvas.SetLeft(leak, x + 2); Canvas.SetTop(leak, y + h - 3);
                c.Children.Add(leak);
                var halo = new Border { Width = w + 2, Height = 10, CornerRadius = new CornerRadius(5), Background = brush, Opacity = 0.18, IsHitTestVisible = false };
                Canvas.SetLeft(halo, x - 1); Canvas.SetTop(halo, y + h - 4);
                c.Children.Add(halo);
                continue;
            }
            foreach (var (grow, op) in new[] { (3.0, 0.16), (1.5, 0.30) })
            {
                var glow = new Border { Width = w + 2 * grow, Height = h + 2 * grow, CornerRadius = new CornerRadius(6 + grow), Background = brush, Opacity = op, IsHitTestVisible = false };
                Canvas.SetLeft(glow, x - grow); Canvas.SetTop(glow, y - grow + 1);
                c.Children.Add(glow);
            }
        }
    }
    readonly Dictionary<int, SolidColorBrush> _pending3dBrush = new();

    UIElement KeyFace(string name, string text, SolidColorBrush light)
    {
        var g = new Grid();
        var label = new TextBlock { Text = text, FontSize = 10, FontFamily = KeyFont, Foreground = KeyLabel, Margin = new Thickness(5, 3, 0, 0) };
        switch (KeyStyle)
        {
            case "fill":
                label.FontWeight = FontWeights.SemiBold; label.Foreground = Brushes.White;      // white in every theme (user, v1.8)
                label.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 3, ShadowDepth = 0, Opacity = 0.9 };
                break;
            case "outline":
                g.Children.Add(new Rectangle { Stroke = light, StrokeThickness = 1.6, RadiusX = 4, RadiusY = 4 });
                break;
            case "minimal":
                var dot = new Ellipse { Fill = light, Width = 6, Height = 6, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 0, 6) };
                g.Children.Add(dot);
                _lightMarks.TryAdd(name, dot);
                break;
            case "3d" or "3dsoft":
                {
                    // v1.9.2 "3D" skin: the Border itself is the cap's side wall (Skirt3d, lit from above); the top face is
                    // inset more at the bottom (seen slightly from the front). The legend is lit in the key's colour
                    // (shine-through) over a faint grey copy, so unlit keys stay readable.
                    var top = new Border
                    {
                        Margin = new Thickness(3, 1.5, 3, 5), CornerRadius = new CornerRadius(4), Background = Top3d,
                        BorderBrush = Frozen(ThemeManager.IsLight ? Color.FromArgb(220, 255, 255, 255) : Color.FromArgb(34, 255, 255, 255)),
                        BorderThickness = new Thickness(0, 1, 0, 0)
                    };
                    var tg = new Grid();
                    tg.Children.Add(new TextBlock { Text = text, FontSize = 9.5, FontFamily = KeyFont, FontWeight = FontWeights.SemiBold, Foreground = KeyLabel, Opacity = 0.45, Margin = new Thickness(3, 1, 0, 0) });
                    tg.Children.Add(new TextBlock { Text = text, FontSize = 9.5, FontFamily = KeyFont, FontWeight = FontWeights.SemiBold, Foreground = light, Margin = new Thickness(3, 1, 0, 0) });
                    top.Child = tg;
                    g.Children.Add(top);
                    return g;
                }
            case "real":
                // the light shines through the legend and leaks out under the cap (a glow band at the bottom edge)
                label.Foreground = light; label.FontWeight = FontWeights.SemiBold;
                g.Children.Add(new Rectangle { Fill = light, Opacity = 0.55, Height = 3, RadiusX = 1.5, RadiusY = 1.5, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(1, 0, 1, -1),
                                               Effect = new BlurEffect { Radius = 3 } });
                g.Children.Add(new Border { BorderBrush = Frozen(Color.FromArgb(40, 255, 255, 255)), BorderThickness = new Thickness(0, 1, 0, 0), CornerRadius = new CornerRadius(4), Margin = new Thickness(2, 1, 2, 4) });
                break;
            default:      // glow: a tint plus a bright strip along the bottom edge, so the lettering stays readable
                g.Children.Add(new Rectangle { Fill = light, Opacity = 0.30, RadiusX = 4, RadiusY = 4 });
                var strip = new Rectangle { Fill = light, Height = 4, RadiusX = 2, RadiusY = 2, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(3, 0, 3, 2) };
                g.Children.Add(strip);
                _lightMarks.TryAdd(name, strip);
                break;
        }
        g.Children.Add(label);
        return g;
    }

    /// <summary>Creates the (hidden) badge pair for a key whose cap is at (x, y) with size w x h, inside the cap on
    /// opposite bottom corners (user, v1.8): fixed colour bottom-left, macro bottom-right. The label (top-left) stays
    /// free; the skins' light dot / strip make room while a badge shows (MakeRoomForBadge). Inside the cap, so badges of
    /// neighbouring keys never touch.</summary>
    void AddBadges(List<UIElement> into, string name, double x, double y, double w, double h)
    {
        var bed = (Brush)FindResource("MapBedBrush");
        Border Badge(UIElement child, double left, double top)
        {
            var b = new Border
            {
                Width = 14, Height = 14, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1.5),
                BorderBrush = bed, Child = child, IsHitTestVisible = false, Visibility = Visibility.Collapsed
            };
            Canvas.SetLeft(b, left); Canvas.SetTop(b, top);
            into.Add(b);
            return b;
        }
        var ink = ((SolidColorBrush)KeyLabel).Color;
        var fix = Badge(new TextBlock { Text = "\uE72E", FontFamily = IconFont, FontSize = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                        x + 2, y + h - 16);
        var mac = Badge(new TextBlock { Text = "M", FontFamily = KeyFont, FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = bed,
                                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) },
                        x + w - 16, y + h - 16);
        mac.Background = Frozen(Color.FromRgb(ink.R, ink.G, ink.B));      // opaque ink (the dark theme's ink is slightly see-through)
        _badges[name] = (fix, mac);
    }

    /// <summary>Shows the lock badge in the key's fixed colour (lock glyph black or white, whichever reads) or hides it.</summary>
    void ShowFixedBadge(string name, string? hex)
    {
        if (!_badges.TryGetValue(name, out var bd)) return;
        _hasFix[name] = hex is { Length: 6 };
        MakeRoomForBadge(name);
        if (hex is null || hex.Length != 6) { bd.fix.Visibility = Visibility.Collapsed; return; }
        var c = Color.FromRgb(Convert.ToByte(hex[..2], 16), Convert.ToByte(hex[2..4], 16), Convert.ToByte(hex[4..], 16));
        bd.fix.Background = Frozen(c);
        ((TextBlock)bd.fix.Child).Foreground = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255 > 0.6 ? Frozen(Color.FromRgb(0x11, 0x11, 0x11)) : Brushes.White;
        bd.fix.Visibility = Visibility.Visible;
    }

    /// <summary>The skin's own light mark (Glow strip, Minimal dot) gives way to the badges: the strip runs between
    /// them, the dot (bottom-left) hides under a lock badge (the badge shows the colour instead).</summary>
    void MakeRoomForBadge(string name)
    {
        if (!_lightMarks.TryGetValue(name, out var m)) return;
        bool fix = _hasFix.GetValueOrDefault(name), mac = _badges.TryGetValue(name, out var bd) && bd.mac.Visibility == Visibility.Visible;
        if (m is Ellipse) m.Visibility = fix ? Visibility.Hidden : Visibility.Visible;
        else m.Margin = new Thickness(fix ? 19 : 3, 0, mac ? 19 : 3, 2);
    }
    readonly Dictionary<string, bool> _hasFix = new();

    /// <summary>Top-left of the main keyboard: the ROG logo (key-table entries 0 = LogoLeft and 1 = LogoRight, drawn as
    /// the left and right half of the logo — which LED lights which half is unverified) and the 4 battery-indicator
    /// bars stacked on top of each other (Bar1 at the bottom … Bar4 at the top), rendered by the bridge after the keys.</summary>
    void BuildLogoAndBars(Canvas c, string side, bool live)
    {
        // v1.9.2: sizes and places taken from a photo of the real keyboard (user, 2026-11-18), scaled to 90 % so the strip
        // keeps a margin above and below: the logo starts half-way over Esc, the four bars are long flat parallelograms
        // slanted at ~45°, one stack from above F1 (bottom bar) to above F2's right edge (top bar).
        double ox = (side == "left" ? 4.25 : side == "none" ? KeyboardLayout.NoNumpadShift : 0) * Unit + 2;   // Esc's left edge
        const double LogoW = 46, LogoH = 23, StackTop = 7, BarH = 6.2, BarPitch = 7.4, BarW = 32;
        double left = ox + 20;
        var geo = Geometry.Parse(RogLogo.Path);
        geo.Freeze();
        // one clickable logo; its two halves are the two logo lights (each coloured live by its own LED)
        var logoCanvas = new Canvas { Width = LogoW, Height = LogoH };
        for (int j = 0; j < 2; j++)
        {
            var brush = LightBrush(j, live);
            var path = new Path { Data = geo, Fill = brush, Stretch = Stretch.Uniform, Width = LogoW, Height = LogoH };
            var holder = new Canvas { Width = LogoW / 2, Height = LogoH, ClipToBounds = true };
            Canvas.SetLeft(path, j == 0 ? 0 : -LogoW / 2);
            holder.Children.Add(path);
            var half = new Border { Child = holder, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Tag = KeyboardLayout.Names[j], IsHitTestVisible = false };
            Canvas.SetLeft(half, j * LogoW / 2);
            logoCanvas.Children.Add(half);
            if (live) _keys[j] = (half, brush);
        }
        var logo = new Border { Child = logoCanvas, Background = Brushes.Transparent, Tag = "Logo", CornerRadius = new CornerRadius(6) };
        if (live)
        {
            logo.Cursor = Cursors.Hand; logo.ToolTip = L.T("ROG logo (2 lights) - click to choose its colours");
            logo.MouseEnter += (_, _) => logo.Effect = new DropShadowEffect { Color = ((SolidColorBrush)FindResource("AccentBrush")).Color, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.9 };
            logo.MouseLeave += (_, _) => logo.Effect = null;
            logo.MouseLeftButtonUp += (_, e) => { e.Handled = true; ShowLogoPopup(logo); };
        }
        Canvas.SetLeft(logo, left); Canvas.SetTop(logo, StackTop + (4 * BarPitch - LogoH) / 2 - 1.5);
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
                b.ToolTip = L.F($"Battery bar {bar} of 4 ({(bar == 1 ? "bottom" : bar == 4 ? "top" : "middle")}) — click to set its colour");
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
        var fill = KeyCap;
        var label = KeyLabel;
        Border Tile(string name, UIElement child, double x, double y, double w, double h, double r)
        {
            var b = new Border
            {
                Width = w, Height = h, CornerRadius = new CornerRadius(r), Background = fill, Tag = name,
                BorderThickness = new Thickness(1), BorderBrush = CapEdge, Child = child
            };
            { b.Cursor = Cursors.Hand; b.MouseLeftButtonUp += Key_Click; _specialTiles[name] = b; }
            Canvas.SetLeft(b, x); Canvas.SetTop(b, y);
            c.Children.Add(b);
            if (name.StartsWith('M'))      // M1–M4: the macro badge (no light, so never a lock badge)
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
        var badge = new TextBlock { FontSize = 9.5, FontFamily = KeyFont, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Text = WheelBadgeText() };
        _wheelBadge = badge;
        roller.Children.Add(new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(7, 1, 7, 1),
            CornerRadius = new CornerRadius(8), Background = Frozen(Color.FromArgb(0xD0, 0x10, 0x12, 0x16)),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = "⇅ ", FontSize = 9.5, Foreground = label, VerticalAlignment = VerticalAlignment.Center }, badge } }
        });
        var wheel = Tile("Wheel", roller, x0 + 6, 4, 4 * Unit - 12, 26, 13);
        wheel.Background = Brushes.Transparent;
        // hover: glow in the accent colour, so it reads as clickable
        wheel.MouseEnter += (_, _) => { wheel.BorderBrush = (Brush)FindResource("AccentBrush"); wheel.Effect = new DropShadowEffect { Color = ((SolidColorBrush)FindResource("AccentBrush")).Color, BlurRadius = 12, ShadowDepth = 0, Opacity = 0.9 }; };
        wheel.MouseLeave += (_, _) => { wheel.Effect = null; ResetKeyBorders(); };
        for (int i = 0; i < 4; i++)
            Tile("M" + (i + 1), new TextBlock { Text = "M" + (i + 1), FontSize = 10, FontFamily = KeyFont, Foreground = label, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                 x0 + i * Unit + 2, 38, Unit - 4, 54, 4);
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
        }
    }
    byte[]? _lastFrame;
}
