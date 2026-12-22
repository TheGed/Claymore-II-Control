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
    public static string FileOf(string name) => ProfileStore.FileOf(name);     // v1.10: numbered files (NamedIndex)
    /// <summary>Battery-light settings: per profile since v1.9.6 (before: PC-wide, or a look's own with [battery] own = true).</summary>
    public static readonly string[] BatteryKeys = { "gauge", "low", "indicator", "bar_colors", "bar_steps" };

    public static bool IsLookKey(string section, string key) =>
        ProfileStore.Keys.Any(k => k.Section == section && k.Key == key) || section is "fixed" or "locks"
        || (section == "keyboard" && key == "before_sync")          // v2.0.6: what the preset showed before OpenRGB sync (app only)
        || (section == "effect" && (key.StartsWith("speed_") || key.StartsWith("beam_width_") || key.StartsWith("reverse_")));   // v1.9.6: per effect

    public static string? LookOf(int slot) => new IniFile(SlotStore.FileOf(slot)).Get("profile", "look") is { Length: > 0 } l ? l : null;

    public static void SetLook(int slot, string look)
    {
        var f = new IniFile(SlotStore.FileOf(slot)); f.Set("profile", "look", look); f.Save();
    }

    /// <summary>What uses a look: profiles as their slot tags (1–5, Default), then (v2.0.6, review) the programs whose app
    /// rule has a profile of its own with it, or an older rule that names it.</summary>
    public static List<string> UsedBy(string look)
    {
        var used = Enumerable.Range(1, SlotStore.Count).Where(n => string.Equals(LookOf(n), look, StringComparison.OrdinalIgnoreCase)).Select(SlotStore.Tag).ToList();
        try
        {
            foreach (var r in AppRuleStore.List())
                if (string.Equals(r.Own ? new IniFile(GameStore.FileOf(r.Exe)).Get("profile", "look") : r.Slot == 0 ? r.Profile : null, look, StringComparison.OrdinalIgnoreCase)) used.Add(r.Exe);
        }
        catch (Exception e) { AppLog.Write("Preset use in app rules: " + e.Message); }
        return used;
    }

    /// <summary>A new look: the lighting of <paramref name="from"/> (or the defaults), lock-key lights on and white.</summary>
    public static void Create(string name, string? from)
    {
        Directory.CreateDirectory(Dir);
        if (from is not null && ProfileStore.Exists(from)) { File.Copy(FileOf(from), ProfileStore.NewFileOf(name), true); return; }
        var p = new IniFile(ProfileStore.NewFileOf(name));
        foreach (var (s, k, d) in ProfileStore.Keys) p.Set(s, k, d);
        p.Set("locks", "on", "true"); p.Set("locks", "color", "FFFFFF");
        p.Save();
    }

    public static void Rename(string from, string to)
    {
        ProfileStore.Rename(from, to);
        for (int n = 1; n <= SlotStore.Count; n++) if (string.Equals(LookOf(n), from, StringComparison.OrdinalIgnoreCase)) SetLook(n, to);
        FollowRename(new(StringComparer.OrdinalIgnoreCase) { [from] = to });
    }

    /// <summary>App rules (Apps.ini) and their own profiles (Games\*.ini) name a renamed preset by its new name.</summary>
    static void FollowRename(Dictionary<string, string> map)
    {
        if (Directory.Exists(GameStore.Dir))
            foreach (var f in Directory.GetFiles(GameStore.Dir, "*.ini"))
            {
                var g = new IniFile(f);
                if (g.Get("profile", "look") is { } l && map.TryGetValue(l, out var to)) { g.Set("profile", "look", to); g.Save(); }
            }
        var apps = new IniFile(AppRuleStore.FilePath);
        bool changed = false;
        foreach (var s in apps.Sections())
            if (apps.Get(s, "profile") is { } l && map.TryGetValue(l, out var to)) { apps.Set(s, "profile", to); changed = true; }
        if (changed) apps.Save();
    }

    /// <summary>First v1.6 start: each profile's own lighting (v1.4 kept it in the profile file) becomes a look named
    /// "&lt;profile name&gt; look" (profiles with identical lighting share one), with the PC-wide fixed keys copied in
    /// (fixed keys belong to looks now) and lock-key lights on. The main settings file is backed up first.</summary>
    /// <summary>v1.9.6 (user: "each profile can have its own battery indicator, no need PC-wide"): once, every profile
    /// gets its own copy of the battery lights: a look's own ones ([battery] own = true) if it had them, else the
    /// PC-wide ones. The PC-wide values stay as the starting point for profiles that have none.</summary>
    public static void MigrateBattery(IniFile main)
    {
        main.Load();
        if (main.Get("battery", "per_profile") == "true" || !Directory.Exists(SlotStore.Dir)) return;
        try { File.Copy(main.Path, main.Path + ".v196-backup", false); } catch { }
        for (int n = 1; n <= SlotStore.Count; n++)
        {
            if (!File.Exists(SlotStore.FileOf(n))) continue;
            var slot = new IniFile(SlotStore.FileOf(n));
            IniFile? look = LookOf(n) is { } l && File.Exists(FileOf(l)) ? new IniFile(FileOf(l)) : null;
            bool own = look?.Get("battery", "own") == "true";
            foreach (var k in BatteryKeys)
            {
                string? v = own ? look!.Get("battery", k) : null;
                if (v is not null) slot.Set("battery", k, v);
                else if (slot.Get("battery", k) is null && main.Get("battery", k) is { } m) slot.Set("battery", k, m);
            }
            slot.Save();
        }
        main.Set("battery", "per_profile", "true");
        main.Save();
    }

    /// <summary>v1.9.17 (review U6, once): presets still named after the old word "look" ("Profile 4 look", "Default
    /// look 2") become "… preset". Profiles, app rules (Apps.ini) and their own profiles (Games\*.ini) follow.</summary>
    public static void RenameOldLooks()
    {
        if (!Directory.Exists(Dir)) return;
        var rx = new System.Text.RegularExpressions.Regex(@"^(.*\S) look( \d+)?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        foreach (var n in ProfileStore.List())
        {
            var m = rx.Match(n);
            if (!m.Success) continue;
            string stem = m.Groups[1].Value, to = stem + " preset" + m.Groups[2].Value;
            for (int i = 2; ProfileStore.Exists(to); i++) to = $"{stem} preset {i}";
            try { Rename(n, to); } catch { }          // profiles, app rules and their own profiles follow
        }
    }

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
        var lighting = todo.ToDictionary(n => n, n =>
        {
            var slot = new IniFile(SlotStore.FileOf(n));
            return ProfileStore.Keys.Select(k => (k.Section, k.Key, Value: slot.Get(k.Section, k.Key) ?? main.Get(k.Section, k.Key) ?? k.Default)).ToList();
        });
        string Sig(int n) => string.Join("|", lighting[n].Select(v => v.Value));
        foreach (int n in todo)
        {
            var values = lighting[n];
            string sig = Sig(n);
            if (!made.TryGetValue(sig, out var name))
            {
                // v1.20 (review UX-8): a preset several profiles start with (every new install: all six) is "Standard
                // preset", not "Profile 1 lighting preset" (changing "profile 2's lighting" changed it for all six)
                string stem = todo.Count(m => Sig(m) == sig) > 1 ? L.T("Standard preset") : SlotStore.Name(n) + " lighting preset";
                name = stem;
                for (int i = 2; ProfileStore.Exists(name); i++) name = $"{stem} {i}";
                var p = new IniFile(ProfileStore.NewFileOf(name));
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
