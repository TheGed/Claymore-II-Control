namespace ClaymoreIIControl.Services;

/// <summary>
/// Key names a macro can send ("key:Ctrl+Shift+F5"). Must match BuildVk() in the bridge; the virtual-key code is used
/// to turn a recorded key press back into a name.
/// </summary>
public static class KeyNames
{
    public static readonly string[] Modifiers = { "LeftCtrl", "RightCtrl", "LeftShift", "RightShift", "LeftAlt", "RightAlt", "LeftWin", "RightWin" };

    /// <summary>v2.0.5 (owner): the old names without a side. Macros saved with them keep working (the bridge sends the
    /// LEFT key for them); the picker and the recorders no longer offer them.</summary>
    public static readonly string[] Sideless = { "Ctrl", "Shift", "Alt", "Win" };

    /// <summary>True for a name a macro may use: one from <see cref="All"/> or an old one without a side.</summary>
    public static bool IsKnown(string name) =>
        All.Any(k => k.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) || Sideless.Any(n => n.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>(name, virtual-key code, group for the picker list).</summary>
    public static readonly (string Name, int Vk, string Group)[] All = Build();

    static (string, int, string)[] Build()
    {
        var l = new List<(string, int, string)>
        {
            // v2.0.5 (owner): left and right are separate keys everywhere (picker, Record, the step recorder)
            ("LeftCtrl", 0xA2, "Modifiers"), ("RightCtrl", 0xA3, "Modifiers"), ("LeftShift", 0xA0, "Modifiers"), ("RightShift", 0xA1, "Modifiers"),
            ("LeftAlt", 0xA4, "Modifiers"), ("RightAlt", 0xA5, "Modifiers"), ("LeftWin", 0x5B, "Modifiers"), ("RightWin", 0x5C, "Modifiers"),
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

    /// <summary>Name for a virtual-key code from a key press, or null. v2.0.5: a modifier keeps its side (LeftCtrl /
    /// RightCtrl ...); a side-less code (0x10-0x12, seldom seen) counts as the left key.</summary>
    public static string? FromVk(int vk) => vk switch
    {
        0x11 => "LeftCtrl", 0x10 => "LeftShift", 0x12 => "LeftAlt",
        _ => All.FirstOrDefault(k => k.Vk == vk).Name
    };

    /// <summary>The modifier name used inside a combo (v2.0.5: with its side, "RightCtrl" stays "RightCtrl"), or null
    /// for other keys. Old side-less names count as modifiers too.</summary>
    public static string? ComboModifier(string name) =>
        Modifiers.FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? Sideless.FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase));
}
