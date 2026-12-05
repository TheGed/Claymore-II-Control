using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ClaymoreIIControl;

/// <summary>v1.23 keyboard styles (owner 2026-12-05: GPT-6.2 designs them, Claude builds them; specs + mockups in the
/// handoff notes). Saved tags stay as before: 3d = 3D (improved), neon = Switchyard, glass = Porcelain, ink = Key Atlas,
/// minimal = Signal Mosaic. One Skin = every static colour and size of a style in the dark or the light (Paper) theme;
/// built once per BuildKeys, so nothing here runs per frame.</summary>
public partial class MainWindow
{
    sealed class Skin
    {
        public string Id = "3d";
        public double Radius = 6;
        public Brush CapFill = Brushes.Black, CapEdge = Brushes.Black, Ink = Brushes.White;
        public Brush UnlitFill = Brushes.Black, UnlitEdge = Brushes.Black, UnlitInk = Brushes.White;
        // case
        public Brush ShellFill = Brushes.Black, ShellEdge = Brushes.Black, Gasket = Brushes.Black;
        public Brush? PlateFill;                   // an inner plate inset PlateInset (null = the shell is the plate)
        public double ShellRadius = 10, PlateInset = 3, PlateRadius = 5;
        public Brush? Well;                        // a recess behind every cap (3D, Switchyard)
        // states
        public Brush Hover = Brushes.White, Sel = Brushes.White;
        public Brush? SelUnder;                    // Signal Mosaic: a dark stroke under the accent so it shows on white
        // badges (cap-local; y = h - TabBottom)
        public double TabW = 10, TabH = 7.5, TabR = 2.5, PaintX = 3, TabBottom = 9, MacRight = 13, MacFont = 7.5;
        public Brush PaintRim = Brushes.Gray, MacFill = Brushes.White, MacRim = Brushes.Gray, MacInk = Brushes.Black;
        public Brush? PaintBase;                   // Signal Mosaic: a dark base with the colour as a swatch inside
        public Brush LockFill = Brushes.LightGreen, LockSocket = Brushes.Black;
        public Brush BarRim = Brushes.Gray;
        public Brush? Substrate;                   // v1.24: logo + bars sit on an opaque substrate (Porcelain, Signal Mosaic)
        public double LogoRimW = 1;                // v1.24: width of the logo's under-stroke (half shows outside the fill)
        public Brush Witness = Brushes.White;      // v1.24: the confirmed-dock mark
        // wheel
        public Brush WheelFill = Brushes.Black, WheelRim = Brushes.Gray, WheelEnd = Brushes.Gray;
        public Color[] Drum = { Colors.Gray, Colors.DimGray, Colors.Black };
        public Brush KnurlLight = Brushes.Transparent, KnurlDark = Brushes.Transparent;
        public double WheelR = 13;
        public Brush TagFill = Brushes.Black, TagRim = Brushes.Gray, TagInk = Brushes.White;
    }

    Skin _skin = new();

    static Brush F(uint rgb, byte a = 255) => Frozen(Rgb(rgb, a));

    /// <summary>The skin of the current style and theme (every value from the design specs).</summary>
    Skin MakeSkin()
    {
        bool p = Lt;
        Brush accent = (Brush)FindResource("AccentBrush");
        switch (KeyStyle)
        {
            case "neon":        // Switchyard: a matte switch tester, the light in the recessed floor
                return new Skin
                {
                    Id = "neon", Radius = 3,
                    CapFill = F(p ? 0xF8FBFCu : 0x28343D), CapEdge = F(p ? 0x80939Du : 0x50616B), Ink = F(p ? 0x203039u : 0xF0F5F7),
                    UnlitFill = F(p ? 0xEDF4F6u : 0x202C34), UnlitEdge = F(p ? 0x879AA3u : 0x495D67), UnlitInk = F(p ? 0x40545Eu : 0xB9C9D0),
                    ShellFill = F(p ? 0xBDCACEu : 0x101820), ShellEdge = F(p ? 0x82959Eu : 0x34434D), PlateFill = F(p ? 0xDAE4E8u : 0x18242C),
                    ShellRadius = 8, PlateInset = 3, PlateRadius = 5, Gasket = F(p ? 0x53666Eu : 0x090F14), Well = F(0x0C1319),
                    Hover = F(p ? 0x455D69u : 0xC2D3DA), Sel = F(p ? 0x8F4700u : 0xFFC66D),
                    TabW = 11, TabH = 9, TabR = 2, PaintX = 2, TabBottom = 11, MacRight = 13, MacFont = 7.5,
                    PaintRim = F(0x758893), MacFill = F(p ? 0xDCE6EBu : 0xC9D5DB), MacRim = F(p ? 0x647984u : 0x72868F), MacInk = F(0x14232C),
                    LockFill = F(p ? 0x06764Du : 0x80EEAB), LockSocket = F(p ? 0x53666Eu : 0x101820), BarRim = F(p ? 0x57707Eu : 0x5C707C),
                    WheelFill = F(0x101820), WheelRim = F(0x50616B), WheelEnd = F(0x22313B), WheelR = 8,
                    Drum = new[] { Rgb(0x485B66), Rgb(0x2E3D47), Rgb(0x18232B) },
                    KnurlLight = F(0xA4B8C2, 0x42), KnurlDark = F(0x0B1217, 0xA6),
                    TagFill = F(0x101820), TagRim = F(0x5C707C), TagInk = F(0xF0F5F7),
                    LogoRimW = 1, Witness = F(p ? 0x8F4700u : 0xFFC66D),
                };
            case "glass":       // Porcelain (v2, see PorcelainSkin)
                return PorcelainSkin(p);
            case "ink":         // Key Atlas: a technical drawing, the light as a small sample square
                return new Skin
                {
                    Id = "ink", Radius = 0,
                    CapFill = F(p ? 0xFFFCF5u : 0x273544), CapEdge = F(p ? 0x7E8C99u : 0x52677C), Ink = F(p ? 0x243547u : 0xE3EDF7),
                    UnlitFill = F(p ? 0xE8E4DBu : 0x1D2936), UnlitEdge = F(p ? 0x7E8C99u : 0x52677C), UnlitInk = F(p ? 0x43586Du : 0xBFCFDE),
                    ShellFill = F(p ? 0xDCD9D0u : 0x1C2430), ShellEdge = F(p ? 0x687785u : 0x65798C), PlateFill = F(p ? 0xF5F2EAu : 0x222D3A),
                    ShellRadius = 5, PlateInset = 3, PlateRadius = 2, Gasket = F(p ? 0x687785u : 0x111820),
                    Hover = F(p ? 0x43586Du : 0xD7E4EF), Sel = F(p ? 0x174F80u : 0x9BCFFF),
                    TabW = 11, TabH = 10, TabR = 0, PaintX = 3, TabBottom = 13, MacRight = 14, MacFont = 9.5,
                    PaintRim = F(p ? 0x536678u : 0xA7B9C9), MacFill = F(p ? 0xF5F2EAu : 0x18232E), MacRim = F(p ? 0x536678u : 0xA7B9C9), MacInk = F(p ? 0x243547u : 0xE3EDF7),
                    LockFill = F(p ? 0x12714Cu : 0x8EF0B8), LockSocket = F(p ? 0xFFFCF5u : 0x111820), BarRim = F(p ? 0x536678u : 0x7B8FA3),
                    WheelFill = F(p ? 0xF5F2EAu : 0x19232F), WheelRim = F(p ? 0x687785u : 0x65798C), WheelEnd = F(p ? 0x9EACBAu : 0x1C2430), WheelR = 5,
                    Drum = p ? new[] { Rgb(0xE8EEF3), Rgb(0xC5D0DA), Rgb(0x9EACBA) } : new[] { Rgb(0x3A4A5C), Rgb(0x2A3646), Rgb(0x17202B) },
                    KnurlLight = F(p ? 0x43586Du : 0x9BB3CA, p ? (byte)0x80 : (byte)0x70), KnurlDark = Brushes.Transparent,
                    TagFill = F(p ? 0xF5F2EAu : 0x19232F), TagRim = F(p ? 0x687785u : 0x65798C), TagInk = F(p ? 0x243547u : 0xE3EDF7),
                    LogoRimW = 0.8, Witness = F(p ? 0x174F80u : 0x9BCFFF),
                };
            case "minimal":     // Signal Mosaic: a flat board, each cap a field of the live colour
                return new Skin
                {
                    Id = "minimal", Radius = 6,
                    CapFill = F(p ? 0xF9FAFCu : 0x2B3038), CapEdge = F(p ? 0x7A8492u : 0x454C57), Ink = F(p ? 0x252B34u : 0xE8EBF0),
                    UnlitFill = F(p ? 0xF9FAFCu : 0x2B3038), UnlitEdge = F(p ? 0x7A8492u : 0x454C57), UnlitInk = F(p ? 0x252B34u : 0xE8EBF0),
                    ShellFill = F(p ? 0xB7BFC9u : 0x13151A), ShellEdge = F(p ? 0x969FAAu : 0x363B45), PlateFill = F(p ? 0xDBDFE5u : 0x20242A),
                    ShellRadius = 12, PlateInset = 3, PlateRadius = 9, Gasket = F(p ? 0x626E7Du : 0x0D0F12),
                    Hover = F(p ? 0x465363u : 0xD8DFE8), Sel = F(0x68E5CD), SelUnder = F(0x101217),
                    TabW = 11, TabH = 9, TabR = 2, PaintX = 3, TabBottom = 12, MacRight = 14, MacFont = 8,
                    PaintBase = F(0x101217), PaintRim = F(0xE0E5EC), MacFill = F(0xEDF0F4), MacRim = F(0x101217), MacInk = F(0x101217),
                    LockFill = F(0x91F2AE), LockSocket = F(0x101217), BarRim = F(p ? 0x626E7Du : 0x68717F),
                    WheelFill = F(p ? 0xB7BFC9u : 0x13151A), WheelRim = F(p ? 0x7A8492u : 0x525B68), WheelEnd = F(p ? 0x505C6Bu : 0x252C36), WheelR = 13,
                    Drum = new[] { Rgb(0x3A414C), Rgb(0x2A3039), Rgb(0x171A20) },
                    KnurlLight = F(0xFFFFFF, 0x30), KnurlDark = F(0x000000, 0x50),
                    TagFill = F(0x12161C), TagRim = F(0x525B68), TagInk = F(0xE1E7EE),
                    LogoRimW = 1.5, Substrate = F(p ? 0xAAB2BEu : 0x13151A), Witness = F(p ? 0x007B69u : 0x68E5CD),
                };
            default:            // 3D (improved): brushed metal, recessed wells, the light on a lip at the cap's base
                return new Skin
                {
                    Id = "3d", Radius = 6,
                    CapFill = F(p ? 0xB2B8C1u : 0x191B20), CapEdge = F(p ? 0x747E8Bu : 0x0C0E11), Ink = F(p ? 0x303946u : 0xCFD6DF),
                    UnlitFill = F(p ? 0xB2B8C1u : 0x191B20), UnlitEdge = F(p ? 0x747E8Bu : 0x0C0E11), UnlitInk = F(p ? 0x44505Du : 0xAAB3BE),
                    ShellFill = PlateSheen(p), ShellEdge = F(p ? 0x858E9Au : 0x14171B), ShellRadius = 10, Gasket = F(p ? 0x59636Fu : 0x0D0F12),
                    Well = F(p ? 0xA0A7B1u : 0x101216),
                    Hover = F(p ? 0x485564u : 0xBEC7D2), Sel = AccentFor(accent, p ? 0x005FB8u : 0x4CC2FF),
                    TabW = 10, TabH = 7.5, TabR = 2.5, PaintX = 3, TabBottom = 9, MacRight = 13, MacFont = 7.5,
                    PaintRim = F(p ? 0x65707Du : 0x939CA8), MacFill = F(p ? 0xDBE1E8u : 0x303640), MacRim = F(p ? 0x798593u : 0x717D8E), MacInk = F(p ? 0x26313Eu : 0xDFE6EF),
                    LockFill = F(0x88E8A5), LockSocket = F(p ? 0x3F4A56u : 0x111217), BarRim = F(p ? 0x596575u : 0x697481),
                    WheelFill = F(p ? 0xA0A7B1u : 0x101216), WheelRim = F(p ? 0x747E8Bu : 0x434B57), WheelEnd = F(p ? 0x8A94A1u : 0x292E35), WheelR = 13,
                    Drum = p ? new[] { Rgb(0xD8DDE4), Rgb(0xA8B0BB), Rgb(0x727C89) } : new[] { Rgb(0x414650), Rgb(0x30353D), Rgb(0x15171B) },
                    KnurlLight = F(0xFFFFFF, p ? (byte)0x55 : (byte)0x38), KnurlDark = F(0x000000, p ? (byte)0x35 : (byte)0x48),
                    TagFill = F(p ? 0xE9EDF2u : 0x191D23), TagRim = F(p ? 0x8893A1u : 0x505B69), TagInk = F(p ? 0x303946u : 0xE8EDF3),
                    LogoRimW = 2, Witness = AccentFor(accent, p ? 0x005FB8u : 0x4CC2FF),
                };
        }
    }

    /// <summary>Porcelain (v2, owner: "black on white looks bad"): satin cream caps, warm-grey legends, an off key shows a
    /// warm-grey groove; the light is a glaze in that groove whose opacity follows the light's strength (GlazeOpacity).</summary>
    static Skin PorcelainSkin(bool p) => new()
    {
        Id = "glass", Radius = 5,
        CapFill = Freeze(new LinearGradientBrush(Rgb(0xF2EEE5), Rgb(0xDED5C8), 90)), CapEdge = F(0xA89C8B), Ink = F(0x645A4E),
        UnlitFill = F(0xD8D0C2), UnlitEdge = F(0xA89C8B), UnlitInk = F(0x645A4E),
        ShellFill = F(p ? 0xC9C5BDu : 0x24272D), ShellEdge = F(p ? 0x868078u : 0x505761), PlateFill = F(p ? 0xE4E0D8u : 0x343840),
        ShellRadius = 10, PlateInset = 3, PlateRadius = 7, Gasket = F(p ? 0xA0988Eu : 0x171A1F),
        Hover = F(0x8B7C6B), Sel = F(p ? 0x245B91u : 0x9ACBFF),
        TabW = 11, TabH = 8, TabR = 2, PaintX = 0, TabBottom = 8, MacRight = 11, MacFont = 8.5,
        PaintBase = F(0xE0D4C1), PaintRim = F(0xA89C8B), MacFill = F(0xE0D4C1), MacRim = F(0xA89C8B), MacInk = F(0x645A4E),
        LockFill = F(0xB6D5B3), LockSocket = F(0x9F9281), BarRim = F(p ? 0x9F9281u : 0x8B929D),
        WheelFill = F(p ? 0xE4E0D8u : 0x292C32), WheelRim = F(0x9E9180), WheelEnd = F(0xB6AB9B), WheelR = 6,
        Drum = new[] { Rgb(0xC8C1B5), Rgb(0xE9E2D6), Rgb(0xB6AB9B) },
        KnurlLight = Brushes.Transparent, KnurlDark = F(0x8F8171),
        TagFill = F(p ? 0xE4E0D8u : 0x292C32), TagRim = F(p ? 0xA0988Eu : 0x646C78), TagInk = F(p ? 0x645A4Eu : 0xF2EEE5),
        LogoRimW = 2, Substrate = F(p ? 0xC5BCAFu : 0x494E57), Witness = F(p ? 0x245B91u : 0x9ACBFF),
    };

    /// <summary>Porcelain's glaze: (max channel / 160)², so off is the bare groove and a dim light only tints it.</summary>
    static double GlazeOpacity(Color c) { double t = Math.Min(1, Math.Max(c.R, Math.Max(c.G, c.B)) / 160.0); return t * t; }
    readonly Dictionary<int, List<UIElement>> _glazes = new();

    /// <summary>The theme accent when it stands out on the case, else the spec's fallback (3D selection).</summary>
    static Brush AccentFor(Brush accent, uint fallback)
    {
        if (accent is not SolidColorBrush sb) return F(fallback);
        double l = RelLum(sb.Color), surf = RelLum(Lt ? Rgb(0xB2B8C1) : Rgb(0x191B20));
        double ratio = (Math.Max(l, surf) + 0.05) / (Math.Min(l, surf) + 0.05);
        return ratio >= 3 ? accent : F(fallback);
    }

    /// <summary>WCAG relative luminance (sRGB).</summary>
    static double RelLum(Color c)
    {
        static double Lin(byte v) { double s = v / 255.0; return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }
    static double Contrast(Color a, Color b) { double x = RelLum(a), y = RelLum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }

    // ---- per-key overlays: hover outline and selection marks (never a border change, so nothing moves) -----------------
    readonly Dictionary<string, (Shape hover, UIElement sel)> _keyStates = new();

    void AddStateOverlays(List<UIElement> into, string name, double x, double y, double w, double h, Border cap)
    {
        if (_keyStates.ContainsKey(name)) return;
        var s = _skin;
        bool outside = s.Id == "minimal";
        double inset = outside ? -0.5 : 1.5, r = Math.Max(0, (outside ? s.Radius + 0.5 : s.Radius - 1.5));
        var hover = new Rectangle
        {
            Width = w - 2 * inset, Height = h - 2 * inset, RadiusX = r, RadiusY = r, Stroke = s.Hover, StrokeThickness = 1,
            IsHitTestVisible = false, Visibility = Visibility.Collapsed
        };
        Canvas.SetLeft(hover, x + inset); Canvas.SetTop(hover, y + inset);
        into.Add(hover);
        var sel = SelectionMarks(w, h);
        Canvas.SetLeft(sel, x); Canvas.SetTop(sel, y);
        into.Add(sel);
        _keyStates[name] = (hover, sel);
        cap.MouseEnter += (_, _) => hover.Visibility = Visibility.Visible;
        cap.MouseLeave += (_, _) => hover.Visibility = Visibility.Collapsed;
    }

    /// <summary>The selection marks of the style for a w x h cap: corner brackets (3D, Switchyard: four; Signal Mosaic:
    /// top-left + bottom-right over a dark under-stroke) or two diagonal ticks (Key Atlas).</summary>
    UIElement SelectionMarks(double w, double h, double blShift = 0)
    {
        var s = _skin;
        Geometry g;
        if (s.Id == "ink")
            g = Geometry.Parse(FormattableString.Invariant($"M-1,4 L4,-1 M{w - 4},{h + 1} L{w + 1},{h - 4}"));
        else if (s.Id == "minimal")
            g = Geometry.Parse(FormattableString.Invariant(
                $"M0.5,10 V6 A5.5,5.5 0 0 1 6,0.5 H10 M{w - 0.5},{h - 10} V{h - 6} A5.5,5.5 0 0 1 {w - 6},{h - 0.5} H{w - 10}"));
        else
        {
            double a = s.Id == "neon" ? 1 : 2, l = s.Id == "neon" ? 8 : 9, q = s.Id == "neon" ? 3 : 4;   // inset, arm end, curve end
            g = Geometry.Parse(
                FormattableString.Invariant($"M{a},{l} V{q} Q{a},{a} {q},{a} H{l} ") +
                FormattableString.Invariant($"M{w - l},{a} H{w - q} Q{w - a},{a} {w - a},{q} V{l} ") +
                FormattableString.Invariant($"M{w - a},{h - l} V{h - q} Q{w - a},{h - a} {w - q},{h - a} H{w - l} ") +
                FormattableString.Invariant($"M{blShift + l},{h - a} H{blShift + q} Q{blShift + a},{h - a} {blShift + a},{h - q} V{h - l}"));
        }
        g.Freeze();
        var path = new Path { Data = g, Stroke = s.Sel, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Flat, StrokeEndLineCap = PenLineCap.Flat,
                              IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        if (s.SelUnder is null) return path;
        // Signal Mosaic: the same path 4 px wide in near-black under the 2 px accent, so it shows on a white key too
        var under = new Path { Data = g, Stroke = s.SelUnder, StrokeThickness = 4, IsHitTestVisible = false };
        var top = new Path { Data = g, Stroke = s.Sel, StrokeThickness = 2, IsHitTestVisible = false };
        var both = new Canvas { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        both.Children.Add(under); both.Children.Add(top);
        return both;
    }

    /// <summary>Shows the selection marks of the picked keys (ResetKeyBorders calls this instead of the old 2 px border).</summary>
    void ShowSelectionMarks()
    {
        foreach (var (n, (_, sel)) in _keyStates) sel.Visibility = _sel.Contains(n) ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>After colours were copied onto new key brushes (a style change): the lit-only parts and Porcelain's glaze
    /// follow those colours at once (the next frame may be identical and change nothing).</summary>
    void RefreshLightParts()
    {
        foreach (var (i, (_, brush)) in _keys)
        {
            var c = brush.Color;
            bool off = c.A == 0 || c is { R: 0, G: 0, B: 0 };
            if (_skin.Id == "minimal" && off && c.A != 0) brush.Color = Colors.Transparent;
            if (_offParts.TryGetValue(i, out var parts)) foreach (var e in parts) e.Visibility = off ? Visibility.Collapsed : Visibility.Visible;
            if (_glazes.TryGetValue(i, out var gl)) foreach (var e in gl) e.Opacity = GlazeOpacity(c);
        }
    }

    // ---- the brush glyph of the paint tab ---------------------------------------------------------------------------
    static readonly Geometry BrushGlyph = MakeBrushGlyph();
    static Geometry MakeBrushGlyph()
    {
        var g = Geometry.Parse("M0.6,6.4 C0.8,5.1 1.2,4.2 2.5,4.2 L3,4.5 5.4,1.1 Q6,0.5 6.6,1.1 Q7,1.6 6.5,2.2 L3.8,5.2 C3.7,6.4 2.6,6.6 0.6,6.4 Z");
        g.Freeze();
        return g;
    }
}
