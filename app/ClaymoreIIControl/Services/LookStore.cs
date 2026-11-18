using System.IO;

namespace ClaymoreIIControl.Services;

/// <summary>
/// v1.6 looks: every lighting setting lives in a look (Profiles\&lt;name&gt;.ini — the folder kept its old name):
/// effect, colours, speed, brightness, ripples, OpenRGB sync ([keyboard] base), its fixed keys ([fixed]), lock-key
/// lights ([locks]) and — only when [battery] own = true — its own battery lights. A profile names its look
/// ([profile] look in Slots\&lt;n&gt;.ini); the bridge reads that file. Editing a look changes every profile using it.
/// </summary>
public static class LookStore
{
    public static string Dir => ProfileStore.Dir;
    public static string FileOf(string name) => Path.Combine(Dir, name + ".ini");
    /// <summary>Battery-light settings a look can override ([battery] own = true); otherwise they are PC-wide.</summary>
    public static readonly string[] BatteryKeys = { "gauge", "low", "indicator", "bar_colors" };

    public static bool IsLookKey(string section, string key, bool ownBattery) =>
        ProfileStore.Keys.Any(k => k.Section == section && k.Key == key) || section is "fixed" or "locks"
        || (section == "battery" && (key == "own" || (ownBattery && BatteryKeys.Contains(key))));

    public static string? LookOf(int slot) => new IniFile(SlotStore.FileOf(slot)).Get("profile", "look") is { Length: > 0 } l ? l : null;

    public static void SetLook(int slot, string look)
    {
        var f = new IniFile(SlotStore.FileOf(slot)); f.Set("profile", "look", look); f.Save();
    }

    /// <summary>Profiles using a look, as their slot tags (1–5, Default).</summary>
    public static List<string> UsedBy(string look) =>
        Enumerable.Range(1, SlotStore.Count).Where(n => string.Equals(LookOf(n), look, StringComparison.OrdinalIgnoreCase)).Select(SlotStore.Tag).ToList();

    /// <summary>A new look: the lighting of <paramref name="from"/> (or the defaults), lock-key lights on and white.</summary>
    public static void Create(string name, string? from)
    {
        Directory.CreateDirectory(Dir);
        if (from is not null && ProfileStore.Exists(from)) { File.Copy(FileOf(from), FileOf(name), true); return; }
        var p = new IniFile(FileOf(name));
        foreach (var (s, k, d) in ProfileStore.Keys) p.Set(s, k, d);
        p.Set("locks", "on", "true"); p.Set("locks", "color", "FFFFFF");
        p.Save();
    }

    public static void Rename(string from, string to)
    {
        File.Move(FileOf(from), FileOf(to));
        for (int n = 1; n <= SlotStore.Count; n++) if (string.Equals(LookOf(n), from, StringComparison.OrdinalIgnoreCase)) SetLook(n, to);
    }

    /// <summary>First v1.6 start: each profile's own lighting (v1.4 kept it in the profile file) becomes a look named
    /// "&lt;profile name&gt; look" (profiles with identical lighting share one), with the PC-wide fixed keys copied in
    /// (fixed keys belong to looks now) and lock-key lights on. The main settings file is backed up first.</summary>
    public static void Migrate(IniFile main)
    {
        if (!Directory.Exists(SlotStore.Dir)) return;
        var todo = Enumerable.Range(1, SlotStore.Count).Where(n => File.Exists(SlotStore.FileOf(n)) && LookOf(n) is null).ToList();
        if (todo.Count == 0) return;
        main.Load();
        try { File.Copy(main.Path, main.Path + ".v15-backup", false); } catch { }
        var fixedKeys = main.Entries("fixed");
        var made = new Dictionary<string, string>();       // lighting signature -> look name
        Directory.CreateDirectory(Dir);
        foreach (int n in todo)
        {
            var slot = new IniFile(SlotStore.FileOf(n));
            var values = ProfileStore.Keys.Select(k => (k.Section, k.Key, Value: slot.Get(k.Section, k.Key) ?? main.Get(k.Section, k.Key) ?? k.Default)).ToList();
            string sig = string.Join("|", values.Select(v => v.Value));
            if (!made.TryGetValue(sig, out var name))
            {
                name = SlotStore.Name(n) + " lighting preset";
                for (int i = 2; ProfileStore.Exists(name); i++) name = $"{SlotStore.Name(n)} lighting preset {i}";
                var p = new IniFile(FileOf(name));
                foreach (var (s, k, v) in values) p.Set(s, k, v);
                foreach (var (k, v) in fixedKeys) p.Set("fixed", k, v);
                p.Set("locks", "on", "true"); p.Set("locks", "color", "FFFFFF");
                p.Save();
                made[sig] = name;
            }
            SetLook(n, name);
        }
        // the fixed keys now live in the looks
        if (fixedKeys.Count > 0) { main.RemoveSection("fixed"); main.Save(); }
    }
}
