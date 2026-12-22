using System.IO;

namespace ClaymoreIIControl.Services;

/// <summary>
/// Named lighting looks. Each profile is a small .ini in %LOCALAPPDATA%\ClaymoreIIControl\Profiles holding the lighting
/// part of ClaymoreIIBridge.ini: who controls the keyboard, effect + colours + speed/brightness, static colour and ripples.
/// Macros, power, battery and app settings are never part of a profile.
/// </summary>
public static class ProfileStore
{
    /// <summary>(section, key, default) — the defaults match the bridge's built-in defaults.</summary>
    public static readonly (string Section, string Key, string Default)[] Keys =
    {
        ("keyboard", "base", "effect"), ("keyboard", "base_color", "0040FF"),
        ("effect", "name", "wave"), ("effect", "color1", "009BFF"), ("effect", "color2", "FF008C"),
        ("effect", "speed", "1.0"), ("effect", "brightness", "100"), ("effect", "reverse", "false"), ("effect", "beam_width", "0.175"),
        ("effect", "colors", ""), ("effect", "background", ""), ("effect", "all_colours", "true"),     // v1.9.6
        ("ripple", "mode", "auto"), ("ripple", "color", "FFFFFF"), ("ripple", "speed", "16"), ("ripple", "width", "1.6"),
        ("ripple", "life", "0.9"), ("ripple", "strength", "1.0"),
        ("ripple", "brightness", "100"), ("keyboard", "fixed_brightness", "100"),     // v1.9.5
    };

    public static string Dir => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "Profiles");
    /// <summary>v1.10 (D2): numbered files preset-NN.ini, names in index.ini (Services/NamedIndex.cs).</summary>
    public static readonly NamedIndex Index = new(() => Dir, "preset");
    public static string FileOf(string name) => Index.PathOf(name);
    /// <summary>The file for a preset that may be new (gets a number).</summary>
    public static string NewFileOf(string name) => Index.NewPathOf(name);

    public static List<string> List()
    {
        return Index.Names();
    }

    public static bool Exists(string name) => File.Exists(FileOf(name));

    /// <summary>Returns an error message for an unusable name, or null.</summary>
    public static string? Validate(string name)
    {
        name = name.Trim();
        if (name.Length == 0) return L.T("Enter a name.");
        if (name.Length > 40) return L.T("Use 40 characters or fewer.");
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.')) return L.T("Don't use \\ / : * ? \" < > | in the name.");
        if (name.Contains("..")) return L.T("Don't use two dots in a row in the name.");      // v2.0.6: the bridge refuses such a name (SafeName)
        return null;
    }

    /// <summary>Save the lighting part of the current settings as a profile (overwrites).</summary>
    public static void Save(string name, IniFile current)
    {
        current.Load();
        Directory.CreateDirectory(Dir);
        var p = new IniFile(NewFileOf(name));
        foreach (var (s, k, d) in Keys) p.Set(s, k, current.Get(s, k) ?? d);
        p.Save();
    }

    /// <summary>Write a profile's values into the bridge settings (the bridge picks them up within a second).</summary>
    public static bool Apply(string name, IniFile target)
    {
        if (!Exists(name)) return false;
        var p = new IniFile(FileOf(name));
        target.Load();
        foreach (var (s, k, d) in Keys) target.Set(s, k, p.Get(s, k) ?? d);
        target.Save();
        return true;
    }

    public static void Delete(string name) => Index.Delete(name);

    public static void Rename(string from, string to) => Index.Rename(from, to);

    /// <summary>Creates a few starter looks the first time (only when the folder doesn't exist yet).</summary>
    public static void EnsureStarters()
    {
        if (Directory.Exists(Dir)) return;
        Directory.CreateDirectory(Dir);
        Starter(L.T("Ocean wave"), ("effect", "name", "wave"), ("effect", "color1", "009BFF"), ("effect", "color2", "00FFC8"));
        Starter("Rainbow", ("effect", "name", "rainbow"));
        Starter("Visor", ("effect", "name", "visor"), ("effect", "color1", "FF0040"), ("effect", "color2", "140008"), ("ripple", "mode", "color"), ("ripple", "color", "FF6080"));
        Starter(L.T("Warm white"), ("keyboard", "base", "static"), ("keyboard", "base_color", "FFD8A8"), ("ripple", "mode", "color"), ("ripple", "color", "FF8000"));
        Starter(L.T("Lights off"), ("keyboard", "base", "static"), ("keyboard", "base_color", "000000"), ("ripple", "mode", "off"));
        Starter(L.T("Sync with OpenRGB"), ("keyboard", "base", "follow"));
    }

    static void Starter(string name, params (string s, string k, string v)[] values)
    {
        var p = new IniFile(NewFileOf(name));
        foreach (var (s, k, d) in Keys) p.Set(s, k, values.FirstOrDefault(v => v.s == s && v.k == k).v ?? d);
        p.Save();
    }
}

/// <summary>
/// v1.4 profiles: the keyboard's 6 onboard profiles, each a full profile. Slots\&lt;n&gt;.ini holds its name, the app
/// lighting (the same keys as a look) and its macro set; slot&lt;n&gt; in Onboard.ini holds what the keyboard stores
/// itself. The bridge uses the keyboard's active profile (also when switched with the keyboard's own key);
/// [profiles] active in the main settings is the fallback while the keyboard can't report it.
/// The app edits the active profile's file directly (see MainWindow.Get/Set).
/// </summary>
public static class SlotStore
{
    public const int Count = 6;
    public static string Dir => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "Slots");
    public static string FileOf(int n) => Path.Combine(Dir, n + ".ini");

    /// <summary>Settings that belong to a profile (v1.6): its look, macro set and wheel. All lighting is in the look.</summary>
    public static bool IsProfileKey(string section, string key) =>
        (section == "macros" && key == "set") || section == "gaming" || (section == "wheel" && key != "hint") || (section == "profile" && key == "look") ||
        (section == "battery" && key is "indicator" or "indicator_on" or "gauge" or "low" or "bar_colors" or "bar_steps");   // v1.9.6 (user): all battery lights per profile

    /// <summary>The profile's name; slot 6 starts as "Default" (the keyboard's legend for slot 6 reads "Default", not "6").</summary>
    public static string Name(int n) => new IniFile(FileOf(n)).Get("profile", "name") is { Length: > 0 } s && !(n == Count && s == "Profile " + n) ? s : DefaultName(n);
    public static string DefaultName(int n) => n == Count ? "Default" : "Profile " + n;
    /// <summary>The slot's tag as printed on the keyboard: 1–5, then "Default".</summary>
    public static string Tag(int n) => n == Count ? "Default" : n.ToString(System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>"2 · Work", "Default · Movie", or just "Default" while slot 6 keeps its starting name.</summary>
    public static string Label(int n) => n == Count && Name(n) == "Default" ? "Default" : $"{Tag(n)} · {Name(n)}";

    public static void SetName(int n, string name)
    {
        var f = new IniFile(FileOf(n)); f.Set("profile", "name", name.Trim()); f.Save();
    }

    public static string MacroSet(int n) => new IniFile(FileOf(n)).Get("macros", "set") ?? MacroSetStore.Default;

    /// <summary>The profile the main settings name as active (1..6).</summary>
    public static int ActiveFromIni(IniFile main) => int.TryParse(main.Get("profiles", "active"), out int a) && a is >= 1 and <= Count ? a : 1;

    /// <summary>First start of v1.4: every profile starts with the current lighting and macro set, so nothing changes
    /// until the user edits one. Existing profile files are never touched.</summary>
    public static void EnsureCreated(IniFile main)
    {
        Directory.CreateDirectory(Dir);
        main.Load();
        for (int n = 1; n <= Count; n++)
        {
            if (File.Exists(FileOf(n))) continue;
            var p = new IniFile(FileOf(n));
            p.Set("profile", "name", DefaultName(n));
            foreach (var (s, k, d) in ProfileStore.Keys) p.Set(s, k, main.Get(s, k) ?? d);
            p.Set("macros", "set", main.Get("macros", "set") ?? MacroSetStore.Default);
            p.Save();
        }
    }

    /// <summary>Profiles that use a macro set go back to Default when the set is deleted.</summary>
    public static void ForgetMacroSet(string set)
    {
        for (int n = 1; n <= Count; n++)
            if (MacroSet(n).Equals(set, StringComparison.OrdinalIgnoreCase)) { var p = new IniFile(FileOf(n)); p.Set("macros", "set", MacroSetStore.Default); p.Save(); }
    }
}
