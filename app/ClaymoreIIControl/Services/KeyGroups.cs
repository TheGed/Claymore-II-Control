using System.IO;

namespace ClaymoreIIControl.Services;

/// <summary>Key groups for colouring several keys at once (v1.7). A group is only a quick way to SELECT keys: colours
/// are still stored per key in the look's [fixed], so the bridge knows nothing about groups. Built-in groups are fixed;
/// the user's own groups are PC-wide in Groups.ini next to the settings ([groups] name = Key,Key,…, key names as in
/// KeyboardLayout.Names).</summary>
public static class KeyGroups
{
    static string FilePath => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "Groups.ini");

    static readonly string[] Numpad = { "NumLock", "NumDivide", "NumMultiply", "NumMinus", "Num7", "Num8", "Num9", "NumPlus",
                                        "Num4", "Num5", "Num6", "Num1", "Num2", "Num3", "NumEnter", "Num0", "NumDecimal" };

    /// <summary>Built-in groups, in the order the popup shows them.</summary>
    public static readonly (string Name, string[] Keys)[] BuiltIn =
    {
        ("WASD", new[] { "W", "A", "S", "D" }),
        ("Arrows", new[] { "Up", "Left", "Down", "Right" }),
        ("F-keys", new[] { "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12" }),
        ("Numbers", new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" }),
        ("Letters", "QWERTYUIOPASDFGHJKLZXCVBNM".Select(c => c.ToString()).ToArray()),
        ("Numpad", Numpad),
        ("Ins / Home / PgUp", new[] { "Insert", "Home", "PageUp", "Delete", "End", "PageDown" }),
        ("Modifiers", new[] { "LeftShift", "RightShift", "LeftCtrl", "RightCtrl", "LeftAlt", "RightAlt", "LeftWin", "Fn", "Menu" }),
        ("Light bars", new[] { "Bar1", "Bar2", "Bar3", "Bar4" }),
    };

    /// <summary>Every key light on the map except the logo (it has its own popup).</summary>
    public static string[] AllKeys(bool iso) =>
        KeyboardLayout.NamesFor(iso).Where(n => n is not ("LogoLeft" or "LogoRight")).ToArray();

    public static List<(string Name, string[] Keys)> Custom()
    {
        var ini = new IniFile(FilePath);
        return ini.Entries("groups")
            .Select(e => (e.Key, e.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
            .Where(g => g.Item2.Length > 0).ToList();
    }

    public static bool IsBuiltIn(string name) => BuiltIn.Any(g => g.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || L.T(g.Name).Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Error text for a new group name, or null when it's fine.</summary>
    public static string? CheckName(string name)
    {
        if (name.Length == 0) return L.T("Enter a name.");
        if (name.IndexOfAny(new[] { '=', '[', ']', ';', ',' }) >= 0) return L.T("A name can't contain = [ ] ; or a comma.");
        if (IsBuiltIn(name) || name.Equals("All keys", StringComparison.OrdinalIgnoreCase) || name.Equals(L.T("All keys"), StringComparison.OrdinalIgnoreCase)) return L.T("That's a built-in group's name.");
        return null;
    }

    public static void Save(string name, IEnumerable<string> keys)
    {
        var ini = new IniFile(FilePath);
        ini.Set("groups", name, string.Join(",", keys));
        ini.Save();
    }

    public static void Delete(string name)
    {
        var ini = new IniFile(FilePath);
        ini.Remove("groups", name);
        ini.Save();
    }
}
