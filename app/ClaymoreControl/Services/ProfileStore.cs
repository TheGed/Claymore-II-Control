using System.IO;

namespace ClaymoreControl.Services;

/// <summary>
/// Named lighting looks. Each profile is a small .ini in %LOCALAPPDATA%\ClaymoreControl\Profiles holding the lighting
/// part of ClaymoreBridge.ini: who controls the keyboard, effect + colours + speed/brightness, static colour and ripples.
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
        ("ripple", "mode", "auto"), ("ripple", "color", "FFFFFF"), ("ripple", "speed", "16"), ("ripple", "width", "1.6"),
        ("ripple", "life", "0.9"), ("ripple", "strength", "1.0"),
    };

    public static string Dir => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "Profiles");
    static string FileOf(string name) => Path.Combine(Dir, name + ".ini");

    public static List<string> List()
    {
        try
        {
            return Directory.Exists(Dir)
                ? Directory.GetFiles(Dir, "*.ini").Select(f => Path.GetFileNameWithoutExtension(f)!).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList()
                : new List<string>();
        }
        catch { return new List<string>(); }
    }

    public static bool Exists(string name) => File.Exists(FileOf(name));

    /// <summary>Returns an error message for an unusable name, or null.</summary>
    public static string? Validate(string name)
    {
        name = name.Trim();
        if (name.Length == 0) return "Enter a name.";
        if (name.Length > 40) return "Use 40 characters or fewer.";
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.')) return "Don't use \\ / : * ? \" < > | in the name.";
        return null;
    }

    /// <summary>Save the lighting part of the current settings as a profile (overwrites).</summary>
    public static void Save(string name, IniFile current)
    {
        current.Load();
        Directory.CreateDirectory(Dir);
        var p = new IniFile(FileOf(name));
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

    public static void Delete(string name) { try { File.Delete(FileOf(name)); } catch { } }

    public static void Rename(string from, string to) => File.Move(FileOf(from), FileOf(to));

    /// <summary>Creates a few starter looks the first time (only when the folder doesn't exist yet).</summary>
    public static void EnsureStarters()
    {
        if (Directory.Exists(Dir)) return;
        Directory.CreateDirectory(Dir);
        Starter("Ocean wave", ("effect", "name", "wave"), ("effect", "color1", "009BFF"), ("effect", "color2", "00FFC8"));
        Starter("Rainbow", ("effect", "name", "rainbow"));
        Starter("Visor", ("effect", "name", "visor"), ("effect", "color1", "FF0040"), ("effect", "color2", "140008"), ("ripple", "mode", "color"), ("ripple", "color", "FF6080"));
        Starter("Warm white", ("keyboard", "base", "static"), ("keyboard", "base_color", "FFD8A8"), ("ripple", "mode", "color"), ("ripple", "color", "FF8000"));
        Starter("Lights off", ("keyboard", "base", "static"), ("keyboard", "base_color", "000000"), ("ripple", "mode", "off"));
        Starter("Sync with OpenRGB", ("keyboard", "base", "follow"));
    }

    static void Starter(string name, params (string s, string k, string v)[] values)
    {
        var p = new IniFile(FileOf(name));
        foreach (var (s, k, d) in Keys) p.Set(s, k, values.FirstOrDefault(v => v.s == s && v.k == k).v ?? d);
        p.Save();
    }
}
