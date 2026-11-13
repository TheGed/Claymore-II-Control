namespace ClaymoreIIControl.Services;

/// <summary>
/// Key names a macro can send ("key:Ctrl+Shift+F5"). Must match BuildVk() in the bridge; the virtual-key code is used
/// to turn a recorded key press back into a name.
/// </summary>
public static class KeyNames
{
    public static readonly string[] Modifiers = { "Ctrl", "Shift", "Alt", "Win" };

    /// <summary>(name, virtual-key code, group for the picker list).</summary>
    public static readonly (string Name, int Vk, string Group)[] All = Build();

    static (string, int, string)[] Build()
    {
        var l = new List<(string, int, string)>
        {
            ("Ctrl", 0x11, "Modifiers"), ("Shift", 0x10, "Modifiers"), ("Alt", 0x12, "Modifiers"), ("Win", 0x5B, "Modifiers"),
            ("RightCtrl", 0xA3, "Modifiers"), ("RightShift", 0xA1, "Modifiers"), ("RightAlt", 0xA5, "Modifiers"),
        };
        for (char c = 'A'; c <= 'Z'; c++) l.Add((c.ToString(), c, "Letters"));
        for (char c = '0'; c <= '9'; c++) l.Add((c.ToString(), c, "Digits"));
        for (int i = 1; i <= 24; i++) l.Add(("F" + i, 0x6F + i, "Function keys"));
        foreach (var (n, v) in new[] { ("Esc", 0x1B), ("Enter", 0x0D), ("Tab", 0x09), ("Space", 0x20), ("Backspace", 0x08), ("Delete", 0x2E),
                     ("Insert", 0x2D), ("Home", 0x24), ("End", 0x23), ("PageUp", 0x21), ("PageDown", 0x22), ("Up", 0x26), ("Down", 0x28),
                     ("Left", 0x25), ("Right", 0x27), ("CapsLock", 0x14), ("PrintScreen", 0x2C), ("Pause", 0x13), ("ScrollLock", 0x91),
                     ("NumLock", 0x90), ("Menu", 0x5D) })
            l.Add((n, v, "Editing and navigation"));
        foreach (var (n, v) in new[] { ("Minus", 0xBD), ("Equals", 0xBB), ("Comma", 0xBC), ("Period", 0xBE), ("Slash", 0xBF), ("Semicolon", 0xBA),
                     ("Quote", 0xDE), ("LeftBracket", 0xDB), ("RightBracket", 0xDD), ("Backslash", 0xDC), ("Backtick", 0xC0) })
            l.Add((n, v, "Punctuation"));        // US names; the picker adds what each types on this PC's layout
        for (int i = 0; i <= 9; i++) l.Add(("Num" + i, 0x60 + i, "Numpad"));
        foreach (var (n, v) in new[] { ("NumMultiply", 0x6A), ("NumPlus", 0x6B), ("NumMinus", 0x6D), ("NumDecimal", 0x6E), ("NumDivide", 0x6F) })
            l.Add((n, v, "Numpad"));
        foreach (var (n, v) in new[] { ("playpause", 0xB3), ("next", 0xB0), ("prev", 0xB1), ("stop", 0xB2), ("mute", 0xAD), ("volup", 0xAF), ("voldown", 0xAE) })
            l.Add((n, v, "Media"));
        return l.ToArray();
    }

    public static bool IsModifier(string name) => Modifiers.Contains(name) || name is "RightCtrl" or "RightShift" or "RightAlt";

    /// <summary>Name for a virtual-key code from a key press, or null. Left/right modifiers: left = the plain name.</summary>
    public static string? FromVk(int vk) => vk switch
    {
        0xA2 => "Ctrl", 0xA0 => "Shift", 0xA4 => "Alt", 0x5C => "Win",
        _ => All.FirstOrDefault(k => k.Vk == vk).Name
    };

    /// <summary>The generic modifier name used inside a combo ("RightCtrl" → "Ctrl"), or null for other keys.</summary>
    public static string? ComboModifier(string name) => name switch
    {
        "Ctrl" or "RightCtrl" => "Ctrl", "Shift" or "RightShift" => "Shift", "Alt" or "RightAlt" => "Alt", "Win" => "Win", _ => null
    };
}
