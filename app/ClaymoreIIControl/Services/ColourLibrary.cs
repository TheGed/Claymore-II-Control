using System.Windows.Media;

namespace ClaymoreIIControl.Services;

/// <summary>
/// v1.9.6 (user: "cool colour presets that go well together", "find more from the internet, 4 or more colours",
/// "lists for single colours: pastel, vibrant, matte …"): palettes for the effects' colour lists, single-colour sets
/// for the colour picker, and the "goes with your colours" suggestions (next colour, ripple colour, background).
/// Sources: well-known open-source theme palettes (Nord, Dracula, Catppuccin, Gruvbox, Tokyo Night, Rosé Pine) and
/// design-blog palettes found 2026-11-19 (designyourway.net, media.io, filmora, gridfiti, screensnap); near-black
/// colours from those became the palette's background (on LEDs near-black is just "off").
/// </summary>
public static class ColourLibrary
{
    /// <summary>Colours = the effect's list; Accent = the colour recommended with it (ripples, "+", the picker's
    /// Recommended); Bg = background for effects that have one (null = worked out from the colours).</summary>
    public sealed record Palette(string Name, string[] Colors, string Accent, string? Bg = null);

    static Palette P(string name, string colors, string accent, string? bg = null) => new(name, colors.Split(' '), accent, bg);

    public static readonly Palette[] Palettes =
    {
        // two colours
        P("Ocean", "009BFF 00FFC8", "FFD000", "001428"), P("Sunset", "FF3C00 FFB000", "7B00FF", "1A0500"),
        P("Cyberpunk", "FF008C 00E5FF", "FFE600", "0A0014"), P("Vaporwave", "B000FF FF6EC7", "00E5FF", "12001E"),
        P("Forest", "00C853 B2FF59", "FFD000", "001A08"), P("Ice", "80D8FF FFFFFF", "9D00FF", "001020"),
        P("Lava", "FF0000 FF7A00", "FFE000", "1A0000"), P("Royal", "3D00FF FFC400", "FFFFFF", "08001E"),
        P(L.T("Mint & peach"), "3DFFB0 FF9E80", "FF6EC7"), P("Toxic", "39FF14 7A00FF", "FF008C", "040A00"),
        // three colours
        P("Synthwave", "FF00A0 7B00FF 00D4FF", "FFE600", "0A0018"), P("Tropical", "FFD000 FF4F79 00E0B0", "FFFFFF"),
        P(L.T("Northern lights"), "00FF9C 00B3FF 9D00FF", "FF4FD8", "000A14"), P("Fire", "FFE000 FF6A00 FF0000", "FFFFFF", "140000"),
        P("Galaxy", "1A00FF B000FF FF4FD8", "00E5FF", "05001A"), P(L.T("Deep sea"), "003CFF 00C8FF 00FFB4", "FFFFFF", "00081A"),
        P("Candy", "FF6EC7 FFF36E 6EFFF3", "B000FF"), P("Retro", "FF2E63 FFD31D 08D9D6", "3A0CA3"),
        P("Autumn", "FF9A00 FF3D00 8B0000", "FFE000", "100500"), P(L.T("Fire & ice"), "00B4FF FFFFFF FF3000", "9D00FF"),
        P(L.T("Synthwave sunset"), "FF1493 FF7F11 00F5FF", "7B00FF", "05030F"), P(L.T("Laser grid"), "FF2E63 08D9D6 F8F3FF", "FFE600", "050816"),
        P("Halloween", "FF6A00 7B00FF 39FF14", "FFE000", "0A0500"), P("Christmas", "FF0000 00C853 FFFFFF", "FFD700", "001005"),
        // four or more (user: "4 or more coloured palettes")
        P(L.T("Neon boss battle"), "FF007F 00F0FF FFE600 40FF8C", "FFFFFF", "0F0F1E"), P(L.T("Neon arcade"), "00F5FF 7C4DFF FF2DAA F7F7FF", "FFE600", "0B0F1A"),
        P(L.T("Vaporwave grid"), "FF5DA2 00E5FF 7CFF6B FDF0D5", "B000FF", "2B193D"), P(L.T("Midnight neon"), "15FFB5 3D5AFE FF1744 B0BEC5", "FFE600", "0A0B10"),
        P("Miami", "FF71CE 01CDFE 05FFA1 B967FF FFFB96", "FF2E63", "10001A"), P("Spring", "FFB7C5 B5EAD7 FFF5BA C7CEEA", "FF6EC7"),
        P(L.T("Kawaii pastel"), "BEFCFF FFDAF5 B0E1FF E6C6FF DEFFFA", "FFF3B0"), P(L.T("Soft pixel"), "FF9ECB 9BE7FF FFF3B0 B4FF9F", "E6C6FF", "16121F"),
        P(L.T("Y2K pastel"), "C8B6FF B8C0FF BBD0FF E7C6FF FFD6FF", "FFF3B0"), P("Nord", "88C0D0 81A1C1 5E81AC B48EAD A3BE8C", "EBCB8B", "2E3440"),
        P("Dracula", "BD93F9 FF79C6 8BE9FD 50FA7B FFB86C", "F1FA8C", "282A36"), P("Catppuccin", "F5C2E7 CBA6F7 89B4FA 94E2D5 A6E3A1", "F9E2AF", "1E1E2E"),
        P("Gruvbox", "FB4934 FABD2F B8BB26 83A598 D3869B", "FE8019", "282828"), P(L.T("Tokyo Night"), "7AA2F7 BB9AF7 7DCFFF 9ECE6A", "F7768E", "1A1B26"),
        P(L.T("Rosé Pine"), "EB6F92 F6C177 EBBCBA 9CCFD8 C4A7E7", "31748F", "191724"), P("Rainbow", "E40303 FF8C00 FFED00 008026 004DFF 750787", "FFFFFF"),
    };

    /// <summary>Single-colour sets for the picker (user: "pastel colours, vibrant colours, matte colours etc.").</summary>
    public static readonly (string Name, string[] Colors)[] Sets =
    {
        ("Vibrant", "FF0000 FF4000 FF8000 FFBF00 FFFF00 80FF00 00FF00 00FF80 00FFFF 0080FF 0000FF 8000FF FF00FF FF0080".Split(' ')),
        ("Neon", "FF073A FF5F1F FFF01F CCFF00 39FF14 0FF0FC 1F51FF BC13FE FF10F0 FF2E63".Split(' ')),
        ("Pastel", "FFB3BA FFDFBA FFFFBA BAFFC9 BAE1FF D7BAFF FFBAF2 C9FFF5 FFD6E0 E2F0CB B5EAD7 C7CEEA".Split(' ')),
        ("Matte", "B5838D 6D6875 7D8F69 A3A380 8E9AAF CBC0D3 D4A373 9C6644 588157 52796F 7F5539 6B705C".Split(' ')),
        ("Warm", "FF2400 FF4500 FF6347 FF7F50 FFA500 FFC300 FFD700 FF8C69 E25822 FF1E56".Split(' ')),
        ("Cool", "00BFFF 1E90FF 4169E1 00CED1 40E0D0 7B68EE 6A5ACD 48D1CC 00FA9A 8A2BE2".Split(' ')),
        ("Earth", "8B5A2B A0522D CD853F DEB887 556B2F 6B8E23 808000 BC8F8F 2E8B57 D2B48C".Split(' ')),
        ("Whites", "FFFFFF FFF4E5 FFE4C4 FFD8A8 E8F0FF C0C0C0 808080 404040 202020 000000".Split(' ')),
    };

    /// <summary>v1.9.6 (user: "3 colour presets for focus too"): focus / short break / long break.</summary>
    public static readonly Palette[] FocusPresets =
    {
        P("Classic", "FF1818 18DC3C 185AFF", ""), P("Calm", "FF6A3D 3DFFB0 6E7BFF", ""), P("Synthwave", "FF00A0 00D4FF 7B00FF", ""),
        P("Pastel", "FF9AA2 B5EAD7 C7CEEA", ""), P("Forest", "FFB000 00C853 00897B", ""), P("Ocean", "FF5E5B 00CECB 0077FF", ""),
        P("Sunset", "FF3C00 FFD000 9D00FF", ""), P("Warm", "FF4500 FFB000 FFE4C4", ""), P("Nord", "BF616A A3BE8C 5E81AC", ""),
        P("Dracula", "FF5555 50FA7B BD93F9", ""), P("Catppuccin", "F38BA8 A6E3A1 89B4FA", ""), P("Gruvbox", "FB4934 B8BB26 83A598", ""),
    };

    /// <summary>v1.9.6 (user): colours for the 4 battery bars, 4 bars → 1 bar; the last one always warns (red / orange).</summary>
    public static readonly Palette[] BatteryPresets =
    {
        new(L.T("Traffic light"), new[] { "3DDC84", "3DDC84", "F5B942", "FF4D4D" }, "FFFFFF"),
        new("Classic", new[] { "00FF00", "9DFF00", "FFA500", "FF0000" }, "FFFFFF"),
        new(L.T("Cool to hot"), new[] { "00B4FF", "00FFC8", "FFC800", "FF2800" }, "FFFFFF"),
        new("Neon", new[] { "00FFA3", "00C2FF", "FF00D4", "FF2E2E" }, "FFFFFF"),
        new("Pastel", new[] { "A8E6CF", "DCEDC1", "FFD3B6", "FF8B94" }, "FFFFFF"),
        new(L.T("Colour-blind safe"), new[] { "56B4E9", "0072B2", "E69F00", "D55E00" }, "FFFFFF"),
    };

    public static bool Same(IList<string> a, IList<string> b) =>
        a.Count == b.Count && a.Zip(b).All(z => z.First.TrimStart('#').Equals(z.Second.TrimStart('#'), StringComparison.OrdinalIgnoreCase));

    public static Palette? Find(IList<string> colors) => Palettes.FirstOrDefault(p => Same(p.Colors, colors));

    /// <summary>A colour that goes with <paramref name="colors"/>: the palette's accent when they are one of ours,
    /// else the hue in the middle of the biggest gap on the colour wheel (full colour).</summary>
    public static string Recommend(IList<string> colors)
    {
        if (Find(colors) is { } p) return p.Accent;
        var hues = Hues(colors);
        if (hues.Count == 0) return "00C8FF";
        hues.Sort();
        double best = -1, at = 0;
        for (int i = 0; i < hues.Count; i++)
        {
            double a = hues[i], b = i + 1 < hues.Count ? hues[i + 1] : hues[0] + 360, gap = b - a;
            if (gap > best) { best = gap; at = (a + gap / 2) % 360; }
        }
        return ColorPickerWindow.Hex(ColorPickerWindow.FromHsv(at, 1, 1));
    }

    /// <summary>A background that goes with <paramref name="colors"/> (user: "recommended background like ripple"):
    /// the palette's own, else a deep, dim shade of the first colour's hue, so the colours glow on it.</summary>
    public static string RecommendBackground(IList<string> colors)
    {
        if (Find(colors) is { Bg: { } bg }) return bg;
        var hues = Hues(colors);
        return hues.Count == 0 ? "0A0A14" : ColorPickerWindow.Hex(ColorPickerWindow.FromHsv(hues[0], 0.85, 0.12));
    }

    /// <summary>v1.9.6 (user): colour for the Focus timer's used-up F keys. They sit next to keys lit in the phase colour,
    /// so the colour must not be mistaken for any of the 3 phase colours: the hue furthest from all of them (middle of
    /// the biggest gap on the wheel), and dim + a little muted so the keys still left stay the bright part. With no
    /// clear hues (whites / greys) a dim violet.</summary>
    public static string RecommendSpent(IList<string> phaseColors)
    {
        var hues = Hues(phaseColors);
        double at = 275;
        if (hues.Count > 0)
        {
            hues.Sort();
            double best = -1;
            for (int i = 0; i < hues.Count; i++)
            {
                double a = hues[i], b = i + 1 < hues.Count ? hues[i + 1] : hues[0] + 360, gap = b - a;
                if (gap > best) { best = gap; at = (a + gap / 2) % 360; }
            }
        }
        return ColorPickerWindow.Hex(ColorPickerWindow.FromHsv(at, 0.7, 0.32));
    }

    static List<double> Hues(IList<string> colors)
    {
        var hues = new List<double>();
        foreach (var h in colors)
            if (ColorPickerWindow.TryHex(h, out Color c)) { var (hh, ss, vv) = ColorPickerWindow.ToHsv(c); if (ss > 0.25 && vv > 0.25) hues.Add(hh); }
        return hues;
    }
}
