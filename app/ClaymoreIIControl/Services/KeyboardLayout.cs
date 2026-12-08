using System.Runtime.InteropServices;
using System.Text;

namespace ClaymoreIIControl.Services;

public sealed record KeyRect(int Index, string Name, string Label, double X, double Y, double W, double H);

/// <summary>Physical key layout of the Claymore II (100%, detachable numpad left or right), in key units.
/// Key indices match the bridge's key table (same order as ClaymoreIIBridge.KEY_NAMES).
/// ISO: tall Enter, key next to Enter (IsoHash, scan 0x2B), short left Shift + extra key (IsoBackslash).
/// ANSI: wide Enter, Backslash above Enter, long left Shift.</summary>
public static class KeyboardLayout
{
    public static readonly string[] Names = {
        "LogoLeft", "LogoRight",
        "Esc", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12", "PrintScreen", "ScrollLock", "Pause",
        "Backtick", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "Minus", "Equals", "Backspace", "Insert", "Home", "PageUp", "NumLock", "NumDivide", "NumMultiply", "NumMinus",
        "Tab", "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P", "LeftBracket", "RightBracket", "Backslash", "Delete", "End", "PageDown", "Num7", "Num8", "Num9", "NumPlus",
        "CapsLock", "A", "S", "D", "F", "G", "H", "J", "K", "L", "Semicolon", "Quote", "IsoHash", "Enter", "Num4", "Num5", "Num6",
        "LeftShift", "IsoBackslash", "Z", "X", "C", "V", "B", "N", "M", "Comma", "Period", "Slash", "RightShift", "Up", "Num1", "Num2", "Num3", "NumEnter",
        "LeftCtrl", "LeftWin", "LeftAlt", "Space", "RightAlt", "Fn", "Menu", "RightCtrl", "Left", "Down", "Right", "Num0", "NumDecimal" };

    static readonly Dictionary<string, string> Labels = new()
    {
        ["Backtick"] = "`", ["Minus"] = "-", ["Equals"] = "=", ["Backspace"] = "⌫", ["PrintScreen"] = "PrtSc", ["ScrollLock"] = "ScrLk",
        ["PageUp"] = "PgUp", ["PageDown"] = "PgDn", ["Insert"] = "Ins", ["Delete"] = "Del", ["NumLock"] = "Num", ["NumDivide"] = "/",
        ["NumMultiply"] = "*", ["NumMinus"] = "-", ["NumPlus"] = "+", ["NumEnter"] = "⏎", ["NumDecimal"] = ".", ["LeftBracket"] = "[",
        ["RightBracket"] = "]", ["Backslash"] = "\\", ["CapsLock"] = "Caps", ["Semicolon"] = ";", ["Quote"] = "'", ["Enter"] = "Enter",
        ["LeftShift"] = "Shift", ["RightShift"] = "Shift", ["IsoBackslash"] = "\\", ["IsoHash"] = "#", ["Comma"] = ",", ["Period"] = ".", ["Slash"] = "/",
        ["LeftCtrl"] = "Ctrl", ["RightCtrl"] = "Ctrl", ["LeftWin"] = "Win", ["LeftAlt"] = "Alt", ["RightAlt"] = "AltGr", ["Space"] = "",
        ["Menu"] = "☰", ["Up"] = "↑", ["Down"] = "↓", ["Left"] = "←", ["Right"] = "→",
        ["Num0"] = "0", ["Num1"] = "1", ["Num2"] = "2", ["Num3"] = "3", ["Num4"] = "4", ["Num5"] = "5", ["Num6"] = "6", ["Num7"] = "7", ["Num8"] = "8", ["Num9"] = "9",
    };

    /// <summary>Set-1 scan codes of the character keys, used to read the label from the Windows keyboard layout.</summary>
    static readonly Dictionary<string, uint> Scan = new()
    {
        ["Backtick"] = 0x29, ["1"] = 0x02, ["2"] = 0x03, ["3"] = 0x04, ["4"] = 0x05, ["5"] = 0x06, ["6"] = 0x07, ["7"] = 0x08, ["8"] = 0x09,
        ["9"] = 0x0A, ["0"] = 0x0B, ["Minus"] = 0x0C, ["Equals"] = 0x0D,
        ["Q"] = 0x10, ["W"] = 0x11, ["E"] = 0x12, ["R"] = 0x13, ["T"] = 0x14, ["Y"] = 0x15, ["U"] = 0x16, ["I"] = 0x17, ["O"] = 0x18, ["P"] = 0x19,
        ["LeftBracket"] = 0x1A, ["RightBracket"] = 0x1B, ["Backslash"] = 0x2B, ["IsoHash"] = 0x2B,
        ["A"] = 0x1E, ["S"] = 0x1F, ["D"] = 0x20, ["F"] = 0x21, ["G"] = 0x22, ["H"] = 0x23, ["J"] = 0x24, ["K"] = 0x25, ["L"] = 0x26,
        ["Semicolon"] = 0x27, ["Quote"] = 0x28,
        ["IsoBackslash"] = 0x56, ["Z"] = 0x2C, ["X"] = 0x2D, ["C"] = 0x2E, ["V"] = 0x2F, ["B"] = 0x30, ["N"] = 0x31, ["M"] = 0x32,
        ["Comma"] = 0x33, ["Period"] = 0x34, ["Slash"] = 0x35,
    };

    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int n, [Out] IntPtr[]? list);

    /// <summary>Keyboard language used for key labels ([keyboard] labels); IntPtr.Zero = the current Windows one.</summary>
    public static IntPtr LabelLayout { get; private set; }
    static IntPtr Hkl => LabelLayout != IntPtr.Zero ? LabelLayout : GetKeyboardLayout(0);

    /// <summary>Picks the label language from the setting (hex HKL, or "auto"); only languages installed on this PC.</summary>
    public static void SetLabels(string? setting)
    {
        LabelLayout = IntPtr.Zero;
        if (setting is null || !long.TryParse(setting, System.Globalization.NumberStyles.HexNumber, null, out long v)) return;
        var h = (IntPtr)v;
        if (Installed().Any(l => l.Hkl == h)) LabelLayout = h;
    }

    /// <summary>The keyboard languages installed in Windows, with a readable name (e.g. "Turkish Q", "German").</summary>
    public static IReadOnlyList<(IntPtr Hkl, string Name)> Installed()
    {
        var list = new List<(IntPtr, string)>();
        try
        {
            int n = GetKeyboardLayoutList(0, null);
            var arr = new IntPtr[Math.Max(n, 0)];
            if (n > 0) GetKeyboardLayoutList(n, arr);
            foreach (var h in arr) list.Add((h, LayoutName(h)));
        }
        catch { }
        return list;
    }

    static string LayoutName(IntPtr hkl)
    {
        long v = hkl.ToInt64();
        int lang = (int)(v & 0xFFFF), dev = (int)((v >> 16) & 0xFFFF);
        string? text = null;
        try
        {
            // layout name from the registry (readable without admin): the device id is either a layout id (0xFxxx)
            // or the layout's own KLID
            using var root = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Keyboard Layouts");
            if (root is not null)
            {
                if ((dev & 0xF000) == 0xF000)
                {
                    string id = (dev & 0x0FFF).ToString("X4");
                    foreach (var k in root.GetSubKeyNames())
                    {
                        using var sk = root.OpenSubKey(k);
                        if (string.Equals(sk?.GetValue("Layout Id") as string, id, StringComparison.OrdinalIgnoreCase)) { text = sk!.GetValue("Layout Text") as string; break; }
                    }
                }
                else
                {
                    using var sk = root.OpenSubKey(dev.ToString("X8"));
                    text = sk?.GetValue("Layout Text") as string;
                }
            }
        }
        catch { }
        string culture;
        try { culture = System.Globalization.CultureInfo.GetCultureInfo(lang).DisplayName; } catch { culture = lang.ToString("X4"); }
        return text is { Length: > 0 } && !culture.StartsWith(text, StringComparison.OrdinalIgnoreCase) ? $"{text}  ({culture})" : culture;
    }
    [DllImport("user32.dll")] static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr hkl);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, StringBuilder buf, int size, uint flags, IntPtr hkl);

    /// <summary>The character the current Windows keyboard layout types for a key (e.g. Ğ, Ü, Ş on Turkish Q), or null.</summary>
    static string? LocalLabel(string name)
    {
        if (!Scan.TryGetValue(name, out uint sc)) return null;
        try
        {
            IntPtr hkl = Hkl;
            uint vk = MapVirtualKeyEx(sc, 3 /* MAPVK_VSC_TO_VK_EX */, hkl);
            if (vk == 0) return null;
            var sb = new StringBuilder(8);
            // flag 4: don't change the keyboard state (dead keys stay intact)
            int n = ToUnicodeEx(vk, sc, new byte[256], sb, sb.Capacity, 4, hkl);
            if (n == 0 || sb.Length == 0) return null;          // n < 0: dead key, its accent is still in the buffer
            string s = sb.ToString(0, 1);
            if (char.IsControl(s[0]) || char.IsWhiteSpace(s[0])) return null;
            return s.ToUpper(System.Globalization.CultureInfo.CurrentCulture);
        }
        catch { return null; }
    }

    /// <summary>v1.15: the shifted character of a number / sign key on the current label layout (e.g. "!" over 1), drawn
    /// small above the main legend; null for letters (shift only makes them capitals) and keys without one.</summary>
    public static string? ShiftLabel(string name)
    {
        if (!Scan.TryGetValue(name, out uint sc)) return null;
        string? plain = LocalLabel(name);
        if (plain is null || char.IsLetter(plain[0])) return null;
        try
        {
            IntPtr hkl = Hkl;
            uint vk = MapVirtualKeyEx(sc, 3 /* MAPVK_VSC_TO_VK_EX */, hkl);
            if (vk == 0) return null;
            var state = new byte[256];
            state[0x10] = 0x80;                                    // VK_SHIFT down
            var sb = new StringBuilder(8);
            int n = ToUnicodeEx(vk, sc, state, sb, sb.Capacity, 4, hkl);
            if (n == 0 || sb.Length == 0) return null;
            string s = sb.ToString(0, 1);
            if (char.IsControl(s[0]) || char.IsWhiteSpace(s[0])) return null;
            s = s.ToUpper(System.Globalization.CultureInfo.CurrentCulture);
            return string.Equals(s, plain, StringComparison.OrdinalIgnoreCase) ? null : s;
        }
        catch { return null; }
    }

    public const double Width = 22.5, Height = 6.5;

    /// <summary>Indicator light bars next to the logo. The bridge renders them right after the key table
    /// (frame index Names.Length + n); must match BARS in the bridge.</summary>
    public const int IndicatorBars = 4;

    /// <summary>Frame index of a light name (key name, or Bar1..Bar4); -1 if unknown.</summary>
    public static int LightIndex(string name) =>
        name.Length == 4 && name.StartsWith("Bar") && name[3] is >= '1' and <= '4' ? Names.Length + name[3] - '1' : Array.IndexOf(Names, name);

    /// <summary>Lights without a key (the logo and the battery-indicator bars): only a colour can be set for them.</summary>
    public static readonly string[] LightOnly = { "LogoLeft", "LogoRight", "Bar1", "Bar2", "Bar3", "Bar4" };

    /// <summary>Extra keys without a light: the 4 programmable keys and the wheel on the numpad (it has no press).
    /// Their codes are built into the bridge (learned on a real keyboard); the "Learn the numpad keys" window can
    /// re-learn them if a keyboard sends something else. Names match the bridge.</summary>
    public static readonly (string Name, string Label)[] SpecialKeys =
    {
        ("M1", L.T("M1 (numpad)")), ("M2", L.T("M2 (numpad)")), ("M3", L.T("M3 (numpad)")), ("M4", L.T("M4 (numpad)")),
        ("WheelUp", L.T("Wheel: turn up")), ("WheelDown", L.T("Wheel: turn down")),
    };

    /// <summary>v2.0.1 (owner): two neighbouring M keys pressed together have a job of their own ([keys] "M1+M2" …;
    /// bridge ComboEdge). Only neighbours (owner's choice).</summary>
    public static readonly (string Name, string Label)[] Combos =
    {
        ("M1+M2", L.T("M1 + M2 together (numpad)")), ("M2+M3", L.T("M2 + M3 together (numpad)")), ("M3+M4", L.T("M3 + M4 together (numpad)")),
    };

    /// <summary>A numpad key without a light: M1–M4, the wheel directions or an M key combo.</summary>
    public static bool IsSpecial(string? name) => name is not null && (SpecialKeys.Any(k => k.Name == name) || Combos.Any(k => k.Name == name));

    /// <summary>The list label of a numpad key or combo, or null.</summary>
    public static string? SpecialLabel(string? name) => SpecialKeys.FirstOrDefault(k => k.Name == name).Label ?? Combos.FirstOrDefault(k => k.Name == name).Label;

    static (string n, double x, double y, double w, double h)[] Build(bool iso)
    {
        var l = new List<(string, double, double, double, double)>();
        void Row(double y, double x, params (string n, double w)[] keys) { foreach (var k in keys) { l.Add((k.n, x, y, k.w, 1)); x += k.w; } }
        Row(0, 0, ("Esc", 1)); Row(0, 2, ("F1", 1), ("F2", 1), ("F3", 1), ("F4", 1)); Row(0, 6.5, ("F5", 1), ("F6", 1), ("F7", 1), ("F8", 1));
        Row(0, 11, ("F9", 1), ("F10", 1), ("F11", 1), ("F12", 1)); Row(0, 15.25, ("PrintScreen", 1), ("ScrollLock", 1), ("Pause", 1));
        Row(1.5, 0, ("Backtick", 1), ("1", 1), ("2", 1), ("3", 1), ("4", 1), ("5", 1), ("6", 1), ("7", 1), ("8", 1), ("9", 1), ("0", 1), ("Minus", 1), ("Equals", 1), ("Backspace", 2));
        Row(1.5, 15.25, ("Insert", 1), ("Home", 1), ("PageUp", 1)); Row(1.5, 18.5, ("NumLock", 1), ("NumDivide", 1), ("NumMultiply", 1), ("NumMinus", 1));
        Row(2.5, 0, ("Tab", 1.5), ("Q", 1), ("W", 1), ("E", 1), ("R", 1), ("T", 1), ("Y", 1), ("U", 1), ("I", 1), ("O", 1), ("P", 1), ("LeftBracket", 1), ("RightBracket", 1));
        if (iso) { l.Add(("Enter", 13.5, 2.5, 1.5, 1)); l.Add(("Enter", 13.75, 3.5, 1.25, 1)); }   // tall ISO Enter = two pieces
        else Row(2.5, 13.5, ("Backslash", 1.5));
        Row(2.5, 15.25, ("Delete", 1), ("End", 1), ("PageDown", 1)); Row(2.5, 18.5, ("Num7", 1), ("Num8", 1), ("Num9", 1));
        l.Add(("NumPlus", 21.5, 2.5, 1, 2));
        Row(3.5, 0, ("CapsLock", 1.75), ("A", 1), ("S", 1), ("D", 1), ("F", 1), ("G", 1), ("H", 1), ("J", 1), ("K", 1), ("L", 1), ("Semicolon", 1), ("Quote", 1));
        if (iso) Row(3.5, 12.75, ("IsoHash", 1)); else Row(3.5, 12.75, ("Enter", 2.25));
        Row(3.5, 18.5, ("Num4", 1), ("Num5", 1), ("Num6", 1));
        if (iso) Row(4.5, 0, ("LeftShift", 1.25), ("IsoBackslash", 1)); else Row(4.5, 0, ("LeftShift", 2.25));
        Row(4.5, 2.25, ("Z", 1), ("X", 1), ("C", 1), ("V", 1), ("B", 1), ("N", 1), ("M", 1), ("Comma", 1), ("Period", 1), ("Slash", 1), ("RightShift", 2.75));
        Row(4.5, 16.25, ("Up", 1)); Row(4.5, 18.5, ("Num1", 1), ("Num2", 1), ("Num3", 1));
        l.Add(("NumEnter", 21.5, 4.5, 1, 2));
        Row(5.5, 0, ("LeftCtrl", 1.25), ("LeftWin", 1.25), ("LeftAlt", 1.25), ("Space", 6.25), ("RightAlt", 1.25), ("Fn", 1.25), ("Menu", 1.25), ("RightCtrl", 1.25));
        Row(5.5, 15.25, ("Left", 1), ("Down", 1), ("Right", 1)); Row(5.5, 18.5, ("Num0", 2), ("NumDecimal", 1));
        return l.ToArray();
    }

    static bool IsNumpad(string n) => n.StartsWith("Num");

    /// <summary>Keys that exist on the given layout (for lists such as the macro key picker).</summary>
    public static IEnumerable<string> NamesFor(bool iso) =>
        Names.Where(n => iso ? n != "Backslash" : n is not ("IsoHash" or "IsoBackslash"));

    /// <summary>Short label for a key (the key cap): the local character, or a fixed label, or the name.</summary>
    public static string Label(string name) => LocalLabel(name) ?? Labels.GetValueOrDefault(name, name);

    /// <summary>Name for lists such as the macro key picker: what the key cap shows on the current Windows layout,
    /// with the internal name when it differs, e.g. "Ş   (Semicolon)", "Ü   (LeftBracket)", "Q".</summary>
    public static string DisplayName(string name)
    {
        var special = SpecialLabel(name);
        if (special is not null) return special;
        string? local = LocalLabel(name);
        if (local is null) return name;
        return string.Equals(local, name, StringComparison.OrdinalIgnoreCase) ? name : $"{local}   ({name})";
    }

    /// <summary>The character a virtual-key code types on the current Windows layout (e.g. VK_OEM_1 → "Ş" on Turkish Q),
    /// or null. Used to show what the "US names" of punctuation keys mean on this PC.</summary>
    public static string? VkLabel(int vk)
    {
        try
        {
            uint ch = MapVirtualKeyEx((uint)vk, 2 /* MAPVK_VK_TO_CHAR */, Hkl) & 0xFFFF;
            if (ch == 0 || char.IsControl((char)ch) || char.IsWhiteSpace((char)ch)) return null;
            return ((char)ch).ToString().ToUpper(System.Globalization.CultureInfo.CurrentCulture);
        }
        catch { return null; }
    }

    /// <summary>Key rectangles for the given numpad side ("left", "right" or "none" = numpad removed: main keys only,
    /// centred) and layout. A key can have
    /// more than one rectangle (the ISO Enter).</summary>
    /// <summary>Key units the main keys move right when the numpad is removed (half the numpad's width).</summary>
    public const double NoNumpadShift = 2.125;

    public static IReadOnlyList<KeyRect> Keys(string side, bool iso)
    {
        var list = new List<KeyRect>();
        var labels = new Dictionary<string, string>();
        foreach (var (n, x, y, w, h) in Build(iso))
        {
            double xx = x;
            if (side == "none" && IsNumpad(n)) continue;
            if (side == "left") xx = IsNumpad(n) ? x - 18.5 : x + 4.25;
            else if (side == "none") xx = x + NoNumpadShift;
            int idx = Array.IndexOf(Names, n);
            if (!labels.TryGetValue(n, out var label)) labels[n] = label = Label(n);
            list.Add(new KeyRect(idx, n, list.Any(k => k.Index == idx) ? "" : label, xx, y, w, h));
        }
        return list;
    }
}
