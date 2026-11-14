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
    static readonly FontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");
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
        _side = side;
        KeyCanvas.Children.Clear();
        _keys.Clear(); _badges.Clear(); _lightMarks.Clear(); _hasFix.Clear();
        DrawMap(KeyCanvas, side, true);
        ResetKeyBorders();
        UpdateKeyTips();
        KeySkinsChanged();
        BuildBatteryMini();      // Device › Overview's logo + bars share the new brushes
    }

    /// <summary>Draws the keyboard map onto <paramref name="c"/> (900 x 300). live = the real map (keys registered in
    /// _keys for the frame colours, clicks, tooltips, macro dots). Otherwise a look-only copy for the Settings skin
    /// tiles: same layout, labels and numpad side, sharing the real map's light brushes (so it shows the live
    /// lighting too), nothing clickable, nothing registered. Copies must be drawn after the real map.</summary>
    void DrawMap(Canvas c, string side, bool live)
    {
        var badges = new List<UIElement>();
        foreach (var k in KeyboardLayout.Keys(side, _iso))
        {
            // a key drawn in two pieces (ISO Enter) shares one brush
            var brush = k.Index >= 0 && _keys.TryGetValue(k.Index, out var prev) ? prev.brush : new SolidColorBrush(Color.FromRgb(40, 40, 46));
            var b = new Border
            {
                Width = k.W * Unit - 4, Height = k.H * Unit - 4, CornerRadius = new CornerRadius(KeyStyle == "real" ? 6 : 5),
                Background = CapBackground(brush), BorderThickness = new Thickness(1), BorderBrush = CapEdge,
                Tag = k.Name, Child = KeyFace(k.Name, k.Label, brush, live)
            };
            if (KeyStyle == "real") b.Effect = new DropShadowEffect { Color = Colors.White, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.0 };
            if (live)
            {
                b.Cursor = Cursors.Hand; b.ToolTip = k.Name;
                b.MouseLeftButtonUp += Key_Click;
                b.MouseLeftButtonDown += Key_PaintDown; b.MouseEnter += Key_PaintEnter;
            }
            Canvas.SetLeft(b, k.X * Unit + 2); Canvas.SetTop(b, k.Y * Unit + 2 + PreviewTop);
            c.Children.Add(b);
            if (live && k.Index >= 0) _keys.TryAdd(k.Index, (b, brush));
            if (live && !_badges.ContainsKey(k.Name))       // a key drawn in two pieces (ISO Enter) gets one pair
                AddBadges(badges, k.Name, k.X * Unit + 2, k.Y * Unit + 2 + PreviewTop, b.Width, b.Height);
        }
        foreach (var e in badges) c.Children.Add(e);     // after all keys, so a badge is never under a neighbour
        BuildLogoAndBars(c, side, live);
        BuildSpecialKeys(c, side, live);
    }

    /// <summary>The light brush of key-table entry i (the real map's, so copies follow the live colours).</summary>
    SolidColorBrush LightBrush(int i, bool live) =>
        !live && _keys.TryGetValue(i, out var k) ? k.brush : new SolidColorBrush(Color.FromRgb(40, 40, 46));

    /// <summary>The keycap's own fill per style: dark caps (glow, real), the light itself (fill), nothing (outline, minimal).</summary>
    Brush CapBackground(SolidColorBrush light) => KeyStyle switch
    {
        "fill" => light,
        "outline" or "minimal" => Brushes.Transparent,
        "real" => ThemeManager.IsLight ? new LinearGradientBrush(Color.FromRgb(0xF7, 0xF8, 0xFA), Color.FromRgb(0xD9, 0xDC, 0xE1), 90)
                                       : new LinearGradientBrush(Color.FromRgb(0x2A, 0x2E, 0x36), Color.FromRgb(0x15, 0x17, 0x1C), 90),
        _ => KeyCap
    };

    UIElement KeyFace(string name, string text, SolidColorBrush light, bool live = true)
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
                if (live) _lightMarks.TryAdd(name, dot);
                break;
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
                if (live) _lightMarks.TryAdd(name, strip);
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
        double left = (side == "left" ? 4.25 : 0) * Unit + 4;
        const double LogoW = 62, LogoH = 34;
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
            logo.Cursor = Cursors.Hand; logo.ToolTip = "ROG logo (2 lights) - click to choose its colours";
            logo.MouseEnter += (_, _) => logo.Effect = new DropShadowEffect { Color = ((SolidColorBrush)FindResource("AccentBrush")).Color, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.9 };
            logo.MouseLeave += (_, _) => logo.Effect = null;
            logo.MouseLeftButtonUp += (_, e) => { e.Handled = true; ShowLogoPopup(logo); };
        }
        Canvas.SetLeft(logo, left); Canvas.SetTop(logo, 3);
        c.Children.Add(logo);
        for (int bar = 1; bar <= KeyboardLayout.IndicatorBars; bar++)
        {
            int idx = KeyboardLayout.Names.Length + bar - 1;
            var brush = LightBrush(idx, live);
            var b = new Border
            {
                Width = 46, Height = 7, CornerRadius = new CornerRadius(1.5), Background = brush, BorderThickness = new Thickness(1), BorderBrush = CapEdge,
                RenderTransform = new SkewTransform(-40, 0), Tag = "Bar" + bar
            };
            if (live)
            {
                b.Cursor = Cursors.Hand;
                b.ToolTip = $"Battery bar {bar} of 4 ({(bar == 1 ? "bottom" : bar == 4 ? "top" : "middle")}) — click to set its colour";
                b.MouseLeftButtonDown += Key_PaintDown; b.MouseEnter += Key_PaintEnter; b.MouseLeftButtonUp += Key_Click;
                _keys[idx] = (b, brush);
            }
            Canvas.SetLeft(b, left + LogoW + 10 + (bar - 1) * 6); Canvas.SetTop(b, 37 - bar * 9);
            c.Children.Add(b);
        }
    }

    /// <summary>The numpad's wheel (a knurled roller with a mode badge) and M1–M4 above the numpad, as on the keyboard.
    /// They have no light; a click opens them in Keys &amp; macros.</summary>
    void BuildSpecialKeys(Canvas c, string side, bool live)
    {
        if (live) _specialTiles.Clear();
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
            if (live) { b.Cursor = Cursors.Hand; b.MouseLeftButtonUp += Key_Click; _specialTiles[name] = b; }
            Canvas.SetLeft(b, x); Canvas.SetTop(b, y);
            c.Children.Add(b);
            if (live && name.StartsWith('M'))      // M1–M4: the macro badge (no light, so never a lock badge)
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
        if (live) _wheelBadge = badge;
        roller.Children.Add(new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(7, 1, 7, 1),
            CornerRadius = new CornerRadius(8), Background = Frozen(Color.FromArgb(0xD0, 0x10, 0x12, 0x16)),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = "⇅ ", FontSize = 9.5, Foreground = label, VerticalAlignment = VerticalAlignment.Center }, badge } }
        });
        var wheel = Tile("Wheel", roller, x0 + 6, 4, 4 * Unit - 12, 26, 13);
        wheel.Background = Brushes.Transparent;
        // hover: glow in the accent colour, so it reads as clickable
        if (live) wheel.MouseEnter += (_, _) => { wheel.BorderBrush = (Brush)FindResource("AccentBrush"); wheel.Effect = new DropShadowEffect { Color = ((SolidColorBrush)FindResource("AccentBrush")).Color, BlurRadius = 12, ShadowDepth = 0, Opacity = 0.9 }; };
        if (live) wheel.MouseLeave += (_, _) => { wheel.Effect = null; ResetKeyBorders(); };
        for (int i = 0; i < 4; i++)
            Tile("M" + (i + 1), new TextBlock { Text = "M" + (i + 1), FontSize = 10, FontFamily = KeyFont, Foreground = label, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                 x0 + i * Unit + 2, 38, Unit - 4, 54, 4);
        if (live) UpdateWheelBadge();
    }

    void UpdateWheelBadge()
    {
        if (_wheelBadge is null || WheelModeBox is null) return;
        _wheelBadge.Text = WheelBadgeText();
    }

    string WheelBadgeText() => WheelModeBox is null ? "Volume" : WheelMode switch
    {
        "scroll" => "Scroll", "hscroll" => "Sideways", "zoom" => "Zoom", "brightness" => "Brightness", "macros" => "Macros", _ => "Volume"
    };

    async Task RefreshFrame()
    {
        var f = await _bridge.FrameAsync();
        if (f is null) return;
        var (side, rgb) = f.Value;
        if (side != _side) BuildKeys(side);
        foreach (var (i, (_, brush)) in _keys)
            if (i * 3 + 2 < rgb.Length) brush.Color = Color.FromRgb(rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]);
    }
}
