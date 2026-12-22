using System.IO;

namespace ClaymoreIIControl.Services;

/// <summary>
/// Macro sets: named groups of key assignments. "Default" is the [keys] section of ClaymoreIIBridge.ini; every other
/// set is Macros\&lt;name&gt;.ini with its own [keys] section. [macros] set = &lt;name&gt; picks the one normally in use;
/// an app rule can switch to another one while its program is in front.
/// </summary>
public static class MacroSetStore
{
    public const string Default = "Default";
    public static string Dir => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "Macros");
    /// <summary>v1.10 (D2): numbered files macros-NN.ini, names in index.ini (Services/NamedIndex.cs).</summary>
    public static readonly NamedIndex Index = new(() => Dir, "macros");
    public static string FileOf(string name) => Index.PathOf(name);
    public static bool IsDefault(string? name) => string.IsNullOrEmpty(name) || name.Equals(Default, StringComparison.OrdinalIgnoreCase);

    /// <summary>"Default" followed by the named sets.</summary>
    public static List<string> List()
    {
        var list = new List<string> { Default };
        list.AddRange(Index.Names().Where(n => !IsDefault(n)));
        return list;
    }

    public static bool Exists(string name) => IsDefault(name) || File.Exists(FileOf(name));

    public static void Create(string name)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllLines(Index.NewPathOf(name), new[] { "; Claymore II Control macro set — edit it in the app (Macros page)", "[keys]" });
    }

    public static void Delete(string name) => Index.Delete(name);

    /// <summary>v1.9.3 (user): a copy of a set under a new name. "Default" lives in the main settings' [keys].</summary>
    public static void Duplicate(string from, string to, IniFile main)
    {
        Directory.CreateDirectory(Dir);
        if (IsDefault(from))
        {
            var lines = new List<string> { "; Claymore II Control macro set — edit it in the app (Macros page)", "[keys]" };
            lines.AddRange(main.Entries("keys").Select(kv => kv.Key + " = " + kv.Value));
            var hold = main.Entries("hold").ToList();      // v1.12 F5
            if (hold.Count > 0) { lines.Add("[hold]"); lines.AddRange(hold.Select(kv => kv.Key + " = " + kv.Value)); }
            var hw = main.Entries("hw").ToList();          // v2.0.6: which profiles store the "hw:" keys
            if (hw.Count > 0) { lines.Add("[hw]"); lines.AddRange(hw.Select(kv => kv.Key + " = " + kv.Value)); }
            File.WriteAllLines(Index.NewPathOf(to), lines);
        }
        else File.Copy(FileOf(from), Index.NewPathOf(to), true);
    }

    /// <summary>v1.9.3 (user): renames the file and every place that names the set (profiles, game profiles, app rules).</summary>
    public static void Rename(string from, string to)
    {
        Index.Rename(from, to);
        bool Same(string? s) => s is not null && s.Equals(from, StringComparison.OrdinalIgnoreCase);
        var files = Enumerable.Range(1, SlotStore.Count).Select(SlotStore.FileOf).ToList();
        try { if (Directory.Exists(GameStore.Dir)) files.AddRange(Directory.GetFiles(GameStore.Dir, "*.ini")); } catch { }
        foreach (var f in files.Where(File.Exists))
        {
            var ini = new IniFile(f);
            if (Same(ini.Get("macros", "set"))) { ini.Set("macros", "set", to); ini.Save(); }
        }
        foreach (var r in AppRuleStore.List().Where(r => Same(r.Macros))) AppRuleStore.Save(r with { Macros = to });
    }
}

/// <summary>One app rule: while <see cref="Exe"/> is the program in front, use profile <see cref="Slot"/> (1..6: its
/// lighting and macro set). Rules from v1.3 have Slot 0 and a look name / macro set instead; they keep working.</summary>
public sealed record AppRule(string Exe, int Slot, string Profile = "", string Macros = "", bool Own = false);

/// <summary>v1.9 game profiles (user picked mockup 1A): a rule can have its own profile instead of one of the 6. It is
/// Games\&lt;exe&gt;.ini, in the same format as Slots\&lt;n&gt;.ini ([profile] name / look, [macros] set, [wheel] mode),
/// app only (never on the keyboard). It starts as a copy of a profile, with a copy of that profile's look.</summary>
public static class GameStore
{
    public static string Dir => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "Games");
    public static string FileOf(string exe) => SafeNames.FileIn(Dir, exe);   // v1.9.15 S1
    public static bool Exists(string exe) => File.Exists(FileOf(exe));

    /// <summary>Creates the game profile for <paramref name="exe"/> from profile <paramref name="slot"/>; returns its look's name.</summary>
    public static string Create(string exe, int slot)
    {
        Directory.CreateDirectory(Dir);
        var src = SlotStore.FileOf(slot);
        if (File.Exists(src)) File.Copy(src, FileOf(exe), true); else File.WriteAllText(FileOf(exe), "");
        var ini = new IniFile(FileOf(exe));
        string baseName = Path.GetFileNameWithoutExtension(exe);
        if (baseName.Length > 0) baseName = char.ToUpper(baseName[0]) + baseName[1..];
        string look = baseName + " preset";
        for (int i = 2; ProfileStore.Exists(look); i++) look = $"{baseName} preset {i}";
        string? from = ini.Get("profile", "look");
        if (from is { Length: > 0 } && ProfileStore.Exists(from)) File.Copy(ProfileStore.FileOf(from), ProfileStore.NewFileOf(look), true);
        else File.WriteAllText(ProfileStore.NewFileOf(look), "");
        ini.Set("profile", "name", baseName);
        ini.Set("profile", "look", look);
        ini.Save();
        return look;
    }

    public static void Delete(string exe) { try { File.Delete(FileOf(exe)); } catch { } }
}

/// <summary>App rules, stored in Apps.ini next to the bridge settings: one section per program file name.</summary>
public static class AppRuleStore
{
    public static string FilePath => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "Apps.ini");

    public static List<AppRule> List()
    {
        var ini = new IniFile(FilePath);
        return ini.Sections().Select(s => new AppRule(s, int.TryParse(ini.Get(s, "slot"), out int n) && n is >= 1 and <= SlotStore.Count ? n : 0,
                                 ini.Get(s, "profile") ?? "", ini.Get(s, "macros") ?? "", ini.Get(s, "own") is "true" or "1"))
                  .OrderBy(r => r.Exe, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static void Save(AppRule rule)
    {
        var ini = new IniFile(FilePath);
        ini.Set(rule.Exe, "slot", rule.Own ? "0" : rule.Slot.ToString());
        ini.Set(rule.Exe, "own", rule.Own ? "true" : "false");
        ini.Set(rule.Exe, "profile", rule.Slot > 0 || rule.Own ? "" : rule.Profile);
        ini.Set(rule.Exe, "macros", rule.Slot > 0 || rule.Own ? "" : rule.Macros);
        ini.Save();
    }

    public static void Remove(string exe)
    {
        var ini = new IniFile(FilePath);
        ini.RemoveSection(exe);
        ini.Save();
    }

    /// <summary>Turns what the user typed or picked into a program file name ("Game" → "game.exe"), or null if unusable.</summary>
    public static string? Normalise(string? text)
    {
        string t = (text ?? "").Trim().Trim('"');
        if (t.Length == 0) return null;
        try { t = Path.GetFileName(t); } catch { return null; }
        if (t.Length == 0 || t.IndexOfAny(new[] { '[', ']', '=', ';' }) >= 0 || t.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
        if (!Path.HasExtension(t)) t += ".exe";
        return t.ToLowerInvariant();
    }
}
