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
    public static string FileOf(string name) => Path.Combine(Dir, name + ".ini");
    public static bool IsDefault(string? name) => string.IsNullOrEmpty(name) || name.Equals(Default, StringComparison.OrdinalIgnoreCase);

    /// <summary>"Default" followed by the named sets.</summary>
    public static List<string> List()
    {
        var list = new List<string> { Default };
        try
        {
            if (Directory.Exists(Dir))
                list.AddRange(Directory.GetFiles(Dir, "*.ini").Select(f => Path.GetFileNameWithoutExtension(f)!)
                    .Where(n => !IsDefault(n)).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase));
        }
        catch { }
        return list;
    }

    public static bool Exists(string name) => IsDefault(name) || File.Exists(FileOf(name));

    public static void Create(string name)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllLines(FileOf(name), new[] { "; Claymore II Control macro set — edit it in the app (Macros page)", "[keys]" });
    }

    public static void Delete(string name) { try { File.Delete(FileOf(name)); } catch { } }
}

/// <summary>One app rule: while <see cref="Exe"/> is the program in front, use profile <see cref="Slot"/> (1..6: its
/// lighting and macro set). Rules from v1.3 have Slot 0 and a look name / macro set instead; they keep working.</summary>
public sealed record AppRule(string Exe, int Slot, string Profile = "", string Macros = "");

/// <summary>App rules, stored in Apps.ini next to the bridge settings: one section per program file name.</summary>
public static class AppRuleStore
{
    public static string FilePath => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "Apps.ini");

    public static List<AppRule> List()
    {
        var ini = new IniFile(FilePath);
        return ini.Sections().Select(s => new AppRule(s, int.TryParse(ini.Get(s, "slot"), out int n) && n is >= 1 and <= SlotStore.Count ? n : 0,
                                 ini.Get(s, "profile") ?? "", ini.Get(s, "macros") ?? ""))
                  .OrderBy(r => r.Exe, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static void Save(AppRule rule)
    {
        var ini = new IniFile(FilePath);
        ini.Set(rule.Exe, "slot", rule.Slot.ToString());
        ini.Set(rule.Exe, "profile", rule.Slot > 0 ? "" : rule.Profile);
        ini.Set(rule.Exe, "macros", rule.Slot > 0 ? "" : rule.Macros);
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
