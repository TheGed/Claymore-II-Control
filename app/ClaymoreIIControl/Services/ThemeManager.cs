using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace ClaymoreIIControl.Services;

/// <summary>App themes (v1.6). Each theme sets the shell's brushes (DynamicResource keys below) and the Fluent
/// ThemeMode (Light / Dark) so the built-in controls match. "windows" follows Windows' app mode and accent.</summary>
public static class ThemeManager
{
    public sealed record Palette(string Name, bool Light, string Bg, string Panel, string Surf, string Surf2, string Line,
                                 string Text, string Muted, string Accent, string AccentInk);

    // colours from the approved mockup (Proto.dc.html, THEMES)
    public static readonly (string Id, Palette P)[] Themes =
    {
        ("windows",  new("Windows",  false, "#202020", "#272727", "#2D2D2D", "#353535", "#3D3D3D", "#FFFFFF", "#C5C5C5", "#4CC2FF", "#002B3D")),
        ("graphite", new("Graphite", false, "#0F1114", "#121519", "#171A1F", "#1E2228", "#262B33", "#E7EAEE", "#A0A8B3", "#5AD1B3", "#0B1F1A")),
        ("midnight", new("Midnight", false, "#0B1020", "#0E1428", "#121A2E", "#18233F", "#223052", "#E6EBF5", "#9AA8C4", "#7AA2FF", "#0B1020")),
        ("ember",    new("Ember",    false, "#141012", "#191416", "#1F181B", "#2A2024", "#33262B", "#F3EBE8", "#B8A7A3", "#FF6A4D", "#1A0D09")),
        ("aurora",   new("Aurora",   false, "#120F1F", "#151227", "#1B1730", "#241F40", "#2E2850", "#ECE9F7", "#A9A2C8", "#39D0B4", "#071A16")),
        // v1.24 (GPT spec A §5.21): Paper gets a real surface hierarchy, Mono stays neutral
        ("paper",    new("Paper",    true,  "#F4F5F7", "#EBEEF2", "#FFFFFF", "#EDF0F4", "#D1D6DE", "#18212D", "#485363", "#005FB8", "#FFFFFF")),
        ("mono",     new("Mono",     false, "#0B0B0B", "#111111", "#181818", "#242424", "#383838", "#F5F5F5", "#B8B8B8", "#F5F5F5", "#000000")),
    };

    /// <summary>Windows in light app mode (the Windows theme's light variant).</summary>
    static readonly Palette WindowsLight = new("Windows", true, "#F3F3F3", "#F9F9F9", "#FFFFFF", "#F3F3F3", "#E5E5E5", "#1B1B1B", "#5D5D5D", "#005FB8", "#FFFFFF");

    public static string Current { get; private set; } = "windows";
    public static bool IsLight { get; private set; }

    public static Palette Get(string id) => Themes.FirstOrDefault(t => t.Id == id).P ?? Themes[0].P;

    public static bool WindowsUsesLight()
    {
        try { return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0) is int v && v == 1; }
        catch { return false; }
    }

    static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    /// <summary>Applies a theme. accent = "theme" | "windows" (v1.9: the unfinished "lighting" choice was removed by
    /// the user; an old "lighting" setting reads as "theme").</summary>
    public static void Apply(string id, string accent)
    {
        var p = Get(id);
        if (id == "windows" && WindowsUsesLight()) p = WindowsLight;
        Current = Themes.Any(t => t.Id == id) ? id : "windows";
        Color acc = accent switch
        {
            "windows" => SystemColors.AccentColor,
            _ => id == "windows" ? SystemColors.AccentColor : C(p.Accent)
        };
        // v1.24 (spec A §5.21): black or white on the accent, whichever contrasts more (WCAG)
        Color ink = Contrast(acc, Colors.Black) >= Contrast(acc, Colors.White) ? Colors.Black : Colors.White;

        var app = Application.Current;
#pragma warning disable WPF0001
        app.ThemeMode = p.Light ? ThemeMode.Light : ThemeMode.Dark;
#pragma warning restore WPF0001
        var r = app.Resources;
        ControlStyles(app, r);
        // a key is set at the top level (for DynamicResource users, e.g. our own XAML) and also inside Fluent's own
        // dictionaries, whose templates look these brushes up with StaticResource
        void B(string key, Color c)
        {
            var b = new SolidColorBrush(c); b.Freeze(); r[key] = b;
            foreach (var d in Nested(r)) if (d.Contains(key)) d[key] = b;
        }
        B("BgBrush", C(p.Bg)); B("PanelBrush", C(p.Panel)); B("SurfBrush", C(p.Surf)); B("Surf2Brush", C(p.Surf2));
        B("LineBrush", C(p.Line)); B("TextBrush", C(p.Text)); B("MutedBrush", C(p.Muted));
        B("AccentBrush", acc); B("AccentInkBrush", ink);
        // keyboard map: dark in dark themes; light grey with dark legends in light themes (less contrast on a white page)
        B("MapBedBrush", p.Light ? C("#D3D7DD") : C("#14171D"));
        B("MapCapBrush", p.Light ? C("#EEF0F3") : C("#1B1E25"));
        B("MapInkBrush", p.Light ? C("#2A2E35") : Color.FromArgb(0xE6, 255, 255, 255));
        B("MapEdgeBrush", p.Light ? Color.FromArgb(0x30, 0, 0, 0) : Color.FromArgb(60, 255, 255, 255));
        IsLight = p.Light;
        Roles(id, p, acc, ink, B);
        // Fluent controls (buttons, radio / check boxes, sliders, toggles) use these brushes; their own colours are
        // StaticResource-bound to the Windows accent, so the brushes themselves are replaced here
        Color A(byte alpha) => Color.FromArgb(alpha, acc.R, acc.G, acc.B);
        Color text = p.Light ? Mix(acc, Colors.Black, 0.25) : Mix(acc, Colors.White, 0.35);
        foreach (var k in new[] { "AccentFillColorDefaultBrush", "AccentFillColorSelectedTextBackgroundBrush", "AccentDefaultBrush", "AccentButtonBorderBrush", "AccentControlElevationBorderBrush" }) B(k, acc);
        B("AccentFillColorSecondaryBrush", A(0xE6)); B("AccentSecondaryBrush", A(0xE6)); B("AccentButtonBorderBrushPointerOver", A(0xE6));
        B("AccentFillColorTertiaryBrush", A(0xCC)); B("AccentTertiaryBrush", A(0xCC)); B("AccentButtonBorderBrushPressed", A(0xCC));
        B("AccentTextFillColorPrimaryBrush", text); B("AccentTextFillColorSecondaryBrush", text); B("AccentTextFillColorTertiaryBrush", Color.FromArgb(0xCC, text.R, text.G, text.B));
        B("TextOnAccentFillColorPrimaryBrush", ink); B("TextOnAccentFillColorSelectedTextBrush", ink);
        B("TextOnAccentFillColorSecondaryBrush", Color.FromArgb(0xB3, ink.R, ink.G, ink.B));
        // Fluent's templates mostly read the Windows accent through SystemColors' accent keys (DynamicResource)
        void S(ResourceKey colorKey, ResourceKey brushKey, Color c) { r[colorKey] = c; var b = new SolidColorBrush(c); b.Freeze(); r[brushKey] = b; }
        S(SystemColors.AccentColorKey, SystemColors.AccentColorBrushKey, acc);
        S(SystemColors.AccentColorLight1Key, SystemColors.AccentColorLight1BrushKey, Mix(acc, Colors.White, 0.15));
        S(SystemColors.AccentColorLight2Key, SystemColors.AccentColorLight2BrushKey, Mix(acc, Colors.White, 0.30));
        S(SystemColors.AccentColorLight3Key, SystemColors.AccentColorLight3BrushKey, Mix(acc, Colors.White, 0.45));
        S(SystemColors.AccentColorDark1Key, SystemColors.AccentColorDark1BrushKey, Mix(acc, Colors.Black, 0.15));
        S(SystemColors.AccentColorDark2Key, SystemColors.AccentColorDark2BrushKey, Mix(acc, Colors.Black, 0.30));
        S(SystemColors.AccentColorDark3Key, SystemColors.AccentColorDark3BrushKey, Mix(acc, Colors.Black, 0.45));
    }

    /// <summary>v1.24 (GPT spec A §3.12, §5.21, spec C §2): the derived roles every control and chart uses - lead card,
    /// hover / pressed layers, the selection tint, control edges, focus ring, plot bed, danger and the accent as ink.</summary>
    static void Roles(string id, Palette p, Color acc, Color ink, Action<string, Color> B)
    {
        Color bg = C(p.Bg), panel = C(p.Panel), surf = C(p.Surf), surf2 = C(p.Surf2), line = C(p.Line), text = C(p.Text), muted = C(p.Muted);
        bool paper = id == "paper", mono = id == "mono";
        B("LeadBrush", Mix(surf, surf2, 0.5));
        B("Surf2HoverBrush", Mix(surf2, text, 0.08)); B("Surf2PressBrush", Mix(surf2, text, 0.04));
        B("SubtleHoverBrush", Color.FromArgb(0x14, text.R, text.G, text.B)); B("SubtlePressBrush", Color.FromArgb(0x0A, text.R, text.G, text.B));
        B("SelTintBrush", Color.FromArgb(0x24, acc.R, acc.G, acc.B)); B("SelTintHoverBrush", Color.FromArgb(0x33, acc.R, acc.G, acc.B));
        B("SelTintPressBrush", Color.FromArgb(0x42, acc.R, acc.G, acc.B));
        B("AccentHoverBrush", Mix(acc, ink, 0.08)); B("AccentPressBrush", Mix(acc, ink, 0.16));
        B("DisabledFillBrush", Mix(surf2, surf, 0.55)); B("DisabledInkBrush", Mix(muted, surf, 0.45));
        // control edges: at least 3:1 against both surfaces
        Color edge = paper ? C("#788596") : mono ? C("#707070") : line;
        if (!paper && !mono) for (int i = 0; i < 20 && (Contrast(edge, surf2) < 3 || Contrast(edge, surf) < 3); i++) edge = Mix(edge, text, 0.08);
        B("ControlEdgeBrush", edge);
        B("FocusBrush", paper ? C("#00519A") : mono ? Colors.White : text);
        B("DangerBrush", paper ? C("#A5212D") : mono ? C("#F5F5F5") : p.Light ? C("#B42333") : C("#FF8585"));
        // the accent as ink (rules, markers, links): mixed toward the text colour until it reads (4.5:1) on every surface
        Color mark = acc;
        for (int i = 0; i < 20 && new[] { surf, bg, panel, Mix(surf, acc, 0.14) }.Any(sf => Contrast(mark, sf) < 4.5); i++) mark = Mix(mark, text, 0.05);
        B("AccentMarkBrush", mark);
        // plot bed (spec C §2): Windows dark #171A20, light themes #F1F3F6, Mono #101010, other darks 65 % Bg + 35 % Surf
        Color bed = mono ? C("#101010") : p.Light ? C("#F1F3F6") : id == "windows" ? C("#171A20") : Mix(bg, surf, 0.35);
        B("PlotBrush", bed); B("PlotGridBrush", Mix(bed, text, 0.12)); B("PlotBaseBrush", Mix(bed, text, 0.24));
    }

    /// <summary>v1.24 (spec A §3.14): drop-downs and text boxes 32 high, 13 px, Surf2 with the control edge - built on
    /// the current Fluent style (made again after every ThemeMode change, which swaps Fluent's dictionaries).</summary>
    static void ControlStyles(Application app, ResourceDictionary r)
    {
        foreach (var t in new[] { typeof(System.Windows.Controls.ComboBox), typeof(System.Windows.Controls.TextBox) })
        {
            r.Remove(t);
            var st = new Style(t, app.TryFindResource(t) as Style);
            st.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 32.0));
            st.Setters.Add(new Setter(System.Windows.Controls.Control.FontSizeProperty, 13.0));
            st.Setters.Add(new Setter(System.Windows.Controls.Control.BackgroundProperty, new DynamicResourceExtension("Surf2Brush")));
            st.Setters.Add(new Setter(System.Windows.Controls.Control.BorderBrushProperty, new DynamicResourceExtension("ControlEdgeBrush")));
            if (app.TryFindResource("AppFocus") is Style f) st.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, f));
            r[t] = st;
        }
    }

    static double Lum(Color c)
    {
        static double L(byte v) { double s = v / 255.0; return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
    }
    public static double Contrast(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }

    static IEnumerable<ResourceDictionary> Nested(ResourceDictionary r)
    {
        foreach (var d in r.MergedDictionaries)
        {
            yield return d;
            foreach (var n in Nested(d)) yield return n;
        }
    }

    public static Color Mix(Color a, Color b, double t) =>
        Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
