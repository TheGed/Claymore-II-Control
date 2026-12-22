using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaymoreIIControl.Services;

/// <summary>v1.13 (F13): a preset as one line of text ("CL2P1." + base64url of deflated "section.key=value" lines),
/// to paste on another PC or send to a friend. Safe by construction: only lighting values (effect, colours, numbers,
/// ripples, per-key colours, lock-key lights) go in or come out — never a name, macro, program or path. Every value of
/// a pasted code is checked against a fixed list of keys and a pattern; anything else is dropped.</summary>
public static class PresetCode
{
    public const string Prefix = "CL2P1.";
    const int MaxText = 16 * 1024, MaxCode = 8 * 1024;

    static readonly Regex Hex = new("^[0-9A-Fa-f]{6}$"), HexList = new("^([0-9A-Fa-f]{6})(,[0-9A-Fa-f]{6}){0,15}$"),
        Token = new("^[a-z0-9_]{1,20}$"), Num = new(@"^-?\d{1,4}(\.\d{1,6})?$"), KeyName = new("^[A-Za-z0-9]{1,20}$");

    enum Kind { Colour, ColourOrEmpty, ColourList, Number, Bool, Token }

    /// <summary>The kind of value a lighting key may hold, or null when the key never goes into a code.</summary>
    static Kind? KindOf(string section, string key)
    {
        switch (section)
        {
            case "keyboard":
                return key switch { "base" => Kind.Token, "base_color" => Kind.Colour, "fixed_brightness" => Kind.Number, _ => null };
            case "effect":
                if (key.StartsWith("speed_") || key.StartsWith("beam_width_")) return Token.IsMatch(key) ? Kind.Number : null;
                if (key.StartsWith("reverse_")) return Token.IsMatch(key) ? Kind.Bool : null;
                return key switch
                {
                    "name" => Kind.Token, "color1" or "color2" => Kind.Colour, "colors" => Kind.ColourList, "background" => Kind.ColourOrEmpty,
                    "speed" or "brightness" or "beam_width" => Kind.Number, "reverse" or "all_colours" => Kind.Bool, _ => null,
                };
            case "ripple":
                return key switch
                {
                    "mode" => Kind.Token, "color" => Kind.Colour,
                    "speed" or "width" or "life" or "strength" or "brightness" => Kind.Number, _ => null,
                };
            case "fixed":
                return KeyName.IsMatch(key) && ValidKeys.Contains(key) ? Kind.Colour : null;
            case "locks":
                return key switch { "on" => Kind.Bool, "color" => Kind.Colour, _ => null };
        }
        return null;
    }

    static readonly HashSet<string> ValidKeys = new(KeyboardLayout.NamesFor(true).Concat(KeyboardLayout.NamesFor(false)).Concat(KeyboardLayout.LightOnly), StringComparer.Ordinal);

    static bool ValueOk(Kind kind, string v) => kind switch
    {
        Kind.Colour => Hex.IsMatch(v),
        Kind.ColourOrEmpty => v.Length == 0 || Hex.IsMatch(v),
        Kind.ColourList => v.Length == 0 || HexList.IsMatch(v),
        Kind.Number => Num.IsMatch(v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && d >= 0 && d <= 1000,
        Kind.Bool => v is "true" or "false",
        Kind.Token => Token.IsMatch(v),
        _ => false,
    };

    /// <summary>The code for a preset file (only the values that pass the same checks as a pasted code).</summary>
    public static string Encode(IniFile look)
    {
        look.Load();
        var sb = new StringBuilder();
        foreach (var section in new[] { "keyboard", "effect", "ripple", "fixed", "locks" })
            foreach (var (k, v) in look.Entries(section))
                if (KindOf(section, k) is { } kind && ValueOk(kind, v.Trim())) sb.Append(section).Append('.').Append(k).Append('=').Append(v.Trim()).Append('\n');
        var raw = Encoding.UTF8.GetBytes(sb.ToString());
        using var ms = new MemoryStream();
        using (var z = new DeflateStream(ms, CompressionLevel.SmallestSize, true)) z.Write(raw);
        return Prefix + Convert.ToBase64String(ms.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Reads a code. Returns the checked values, or null with <paramref name="error"/> set.</summary>
    public static List<(string Section, string Key, string Value)>? Decode(string code, out string? error)
    {
        error = L.T("This isn't a preset code. Copy it again with Manage… › Copy as code.");
        code = new string(code.Where(c => !char.IsWhiteSpace(c)).ToArray());
        if (!code.StartsWith(Prefix, StringComparison.Ordinal) || code.Length > MaxCode) return null;
        string b = code[Prefix.Length..].Replace('-', '+').Replace('_', '/');
        b += new string('=', (4 - b.Length % 4) % 4);
        string text;
        try
        {
            var data = Convert.FromBase64String(b);
            using var z = new DeflateStream(new MemoryStream(data), CompressionMode.Decompress);
            var buf = new byte[MaxText + 1];
            int n = 0, r;
            while (n < buf.Length && (r = z.Read(buf, n, buf.Length - n)) > 0) n += r;
            if (n > MaxText) return null;
            text = Encoding.UTF8.GetString(buf, 0, n);
        }
        catch { return null; }
        var list = new List<(string, string, string)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            int dot = line.IndexOf('.'), eq = line.IndexOf('=');
            if (dot <= 0 || eq < dot + 2) continue;
            string s = line[..dot], k = line[(dot + 1)..eq], v = line[(eq + 1)..];
            if (KindOf(s, k) is not { } kind || !ValueOk(kind, v) || !seen.Add(s + "." + k)) continue;
            list.Add((s, k, v));
        }
        if (!list.Any(x => x.Item1 is "keyboard" or "effect")) return null;
        error = null;
        return list;
    }

    /// <summary>A new preset made from a code: the defaults, then the code's values.</summary>
    public static void CreateFrom(string name, List<(string Section, string Key, string Value)> values)
    {
        LookStore.Create(name, null);
        var p = new IniFile(LookStore.FileOf(name));
        foreach (var (s, k, v) in values) p.Set(s, k, v);
        p.Save();
    }
}
