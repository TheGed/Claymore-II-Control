using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.6 Settings › Backup: all settings (main settings, looks, profiles, macro sets, app rules, stored keyboard
/// profiles, app options) in one zip. Restoring asks which parts to take (v1.9) and first saves the current settings to Backups\auto-*.zip.</summary>
public partial class MainWindow
{
    static string DataDir => Path.GetDirectoryName(AppSettings.BridgeIniPath())!;
    static readonly string[] BackupFiles = { "ClaymoreIIBridge.ini", "Apps.ini", "Onboard.ini", "app.json", "Groups.ini" };
    static readonly string[] BackupDirs = { "Profiles", "Slots", "Macros", "Games" };

    /// <summary>The parts a restore can take (v1.9). Has = which zip entries belong to it; Label = its line with a count.</summary>
    sealed record BackupPart(string Short, Func<string, bool> Has, Func<int, string> Label);
    static readonly BackupPart[] BackupParts =
    {
        new(L.T("main settings"), n => n == "ClaymoreIIBridge.ini", _ => L.T("Main settings (keyboard, power, battery, active profile)")),
        new("looks", n => n.StartsWith("Profiles/"), c => L.F($"Lighting presets ({c})")),
        new("profiles", n => n.StartsWith("Slots/"), c => L.F($"Profiles: names, presets, macro sets, wheel ({c})")),
        new(L.T("macro sets"), n => n.StartsWith("Macros/"), c => L.F($"Macro sets ({c})")),
        new(L.T("app rules"), n => n == "Apps.ini" || n.StartsWith("Games/"), _ => L.T("App and game rules, with their own profiles")),
        new(L.T("key groups"), n => n == "Groups.ini", _ => L.T("Key groups")),
        new(L.T("stored keyboard profiles"), n => n == "Onboard.ini", _ => L.T("Profiles stored on the keyboard (sent with Sync)")),
        new(L.T("app options"), n => n == "app.json", _ => L.T("App options (theme, page list, key style)")),
    };

    /// <summary>v1.9.14 (security, Kaan's PR #3): no settings file comes near this; a larger entry isn't ours (and could fill the disk).</summary>
    const long MaxBackupEntryBytes = 4 * 1024 * 1024;

    /// <summary>True for the files a backup holds: one of <see cref="BackupFiles"/>, or "dir/name.ini" directly in one of
    /// <see cref="BackupDirs"/>. The name must be a plain file name: a zip entry such as "Profiles/..\..\x.ini" has only one
    /// '/', but Windows reads the '\' as a folder step out of the settings folder (a backup can also come from Google Drive).</summary>
    internal static bool IsBackupEntry(string fullName)
    {
        if (BackupFiles.Contains(fullName)) return true;
        int slash = fullName.IndexOf('/');
        if (slash <= 0 || !BackupDirs.Contains(fullName[..slash])) return false;
        string name = fullName[(slash + 1)..];
        return name.Length > 4 && name.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)
            && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0          // includes / \ : and control characters
            && !name.StartsWith('.') && !name.Contains("..");
    }

    static void WriteBackup(string zipPath)
    {
        string tmp = zipPath + ".tmp";
        File.Delete(tmp);
        using (var z = ZipFile.Open(tmp, ZipArchiveMode.Create))
        {
            foreach (var f in BackupFiles) { var p = Path.Combine(DataDir, f); if (File.Exists(p)) z.CreateEntryFromFile(p, f); }
            foreach (var d in BackupDirs)
            {
                var p = Path.Combine(DataDir, d);
                if (Directory.Exists(p)) foreach (var f in Directory.GetFiles(p, "*.ini")) z.CreateEntryFromFile(f, d + "/" + Path.GetFileName(f));
            }
        }
        File.Move(tmp, zipPath, true);
    }

    internal void Backup_Click(object sender, RoutedEventArgs e)
    {
        FlushPending();
        var d = new Microsoft.Win32.SaveFileDialog { Filter = "Claymore II Control backup (*.zip)|*.zip", FileName = $"ClaymoreIIControl-backup-{DateTime.Now:yyyy-MM-dd}.zip" };
        if (!UiTestMode.ShowDialog(d, this)) return;
        try { WriteBackup(d.FileName); BackupInfo.Text = L.T("Saved ") + Path.GetFileName(d.FileName); }
        catch (Exception ex) { BackupInfo.Text = L.T("Couldn't save the backup: ") + ex.Message; }
    }

    internal void Restore_Click(object sender, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "Claymore II Control backup (*.zip)|*.zip" };
        if (!UiTestMode.ShowDialog(d, this)) return;
        RestoreFromZip(d.FileName);
    }

    /// <summary>Restores a backup zip (a file the user picked, or one downloaded from Google Drive).</summary>
    void RestoreFromZip(string zipPath)
    {
        FlushPending();
        try
        {
            using var z = ZipFile.OpenRead(zipPath);
            // only our own files: no paths outside the settings folder
            var entries = z.Entries.Where(en => IsBackupEntry(en.FullName) && en.Length <= MaxBackupEntryBytes).ToList();
            if (!entries.Any(en => en.FullName == "ClaymoreIIBridge.ini")) { BackupInfo.Text = L.T("That file isn't a Claymore II Control backup."); return; }
            // v1.9 (user): a backup is always complete; restoring asks which parts to take (all ticked)
            var parts = BackupParts.Where(pt => entries.Any(en => pt.Has(en.FullName))).ToArray();
            static bool IsIndex(string n) => n.EndsWith("/index.ini", StringComparison.OrdinalIgnoreCase);   // v1.10: names, not a preset
            string[] labels = parts.Select(pt => pt.Label(entries.Count(en => pt.Has(en.FullName) && !IsIndex(en.FullName)))).ToArray();
            var pick = Dialog.Pick(this, L.T("Restore Settings"), L.T("Take these from the backup. They replace what you have now; your current settings are saved to the Backups folder first."),
                                   labels, L.T("Restore"));
            if (pick is null) return;
            var chosen = parts.Where((_, i) => pick[i]).ToArray();
            entries = entries.Where(en => chosen.Any(pt => pt.Has(en.FullName))).ToList();
            // v1.9.15 (review S2 / U17): macros in the backup that open programs or type text are listed, unticked;
            // only the ticked ones are restored (a backup from someone else could put "open a program" on Enter)
            var risky = new List<(string Entry, int Line, string Text)>();
            // v1.10 (D2): macro sets are numbered files; their names are in the backup's Macros/index.ini
            var setNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (entries.FirstOrDefault(en => en.FullName.Equals("Macros/index.ini", StringComparison.OrdinalIgnoreCase)) is { } ix)
                foreach (var l in ReadEntryLines(ix)) if (l.IndexOf('=') is int q and > 0) setNames["Macros/" + l[..q].Trim() + ".ini"] = l[(q + 1)..].Trim();
            foreach (var en in entries) risky.AddRange(RiskyMacros(en, setNames));
            var keepRisky = new HashSet<(string, int)>();
            if (risky.Count > 0)
            {
                var rp = Dialog.Pick(this, L.T("Macros That Open Programs or Type Text"),
                    L.T("The backup has keys that open a program or link, or type text. Tick only the ones you made yourself; the others are left out."),
                    risky.Select(r => r.Text).ToArray(), L.T("Restore"), risky.Select(_ => false).ToArray(), allowNone: true);
                if (rp is null) return;
                for (int i = 0; i < risky.Count; i++) if (rp[i]) keepRisky.Add((risky[i].Entry, risky[i].Line));
            }
            var undo = UndoFiles();         // v1.9.17 (F19)
            string auto = Path.Combine(DataDir, "Backups"); Directory.CreateDirectory(auto);
            WriteBackup(Path.Combine(auto, $"auto-{DateTime.Now:yyyy-MM-dd-HHmmss}.zip"));
            foreach (var dir in BackupDirs) if (entries.Any(en => en.FullName.StartsWith(dir + "/")))
                foreach (var f in Directory.Exists(Path.Combine(DataDir, dir)) ? Directory.GetFiles(Path.Combine(DataDir, dir), "*.ini") : Array.Empty<string>()) File.Delete(f);
            foreach (var en in entries)
            {
                string name = en.FullName;
                var target = Path.GetFullPath(Path.Combine(DataDir, name.Replace('/', Path.DirectorySeparatorChar)));
                if (!target.StartsWith(Path.GetFullPath(DataDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (risky.Any(r => r.Entry == name))
                {
                    // write the file without the risky lines that weren't ticked
                    var lines = ReadEntryLines(en);
                    File.WriteAllLines(target, lines.Where((_, i) => !risky.Any(r => r.Entry == name && r.Line == i) || keepRisky.Contains((name, i))));
                }
                else en.ExtractToFile(target, true);
                File.SetLastWriteTime(target, DateTime.Now);
            }
            ProfileStore.Index.Migrate(); MacroSetStore.Index.Migrate();   // v1.10 (D2): a backup from before v1.10 has name-files
            _slotIni = new IniFile(SlotStore.FileOf(_slot));
            EditLook(LookStore.LookOf(_slot));
            LoadValues();
            BackupInfo.Text = L.T("Restored: ") + string.Join(", ", chosen.Select(pt => pt.Short)) +
                              (chosen.Any(pt => pt.Short == "app options") ? L.T(". Some app options (theme, window) apply after a restart.") : ".");
            OfferUndo(L.T("Settings restored"), undo);
        }
        catch (Exception ex) { BackupInfo.Text = L.T("Couldn't restore: ") + ex.Message; }
    }

    static string[] ReadEntryLines(ZipArchiveEntry en)
    {
        using var r = new StreamReader(en.Open());
        var list = new List<string>();
        for (string? l; (l = r.ReadLine()) is not null;) list.Add(l);
        return list.ToArray();
    }

    /// <summary>v1.9.15 (review S2): run: / text: actions in the [keys] / [special] sections of a backup entry.</summary>
    static IEnumerable<(string Entry, int Line, string Text)> RiskyMacros(ZipArchiveEntry en, Dictionary<string, string> setNames)
    {
        var lines = ReadEntryLines(en);
        string section = "";
        for (int i = 0; i < lines.Length; i++)
        {
            string t = lines[i].Trim();
            if (t.StartsWith('[')) { section = t.Trim('[', ']').Trim().ToLowerInvariant(); continue; }
            int eq = t.IndexOf('=');
            if (eq <= 0 || section is not ("keys" or "special" or "hold")) continue;   // v1.12: [hold] (F5) too
            string key = t[..eq].Trim(), v = t[(eq + 1)..].Trim();
            bool run = v.StartsWith("run:", StringComparison.OrdinalIgnoreCase), text = v.StartsWith("text:", StringComparison.OrdinalIgnoreCase);
            if (!run && !text) continue;
            string what = v[(v.IndexOf(':') + 1)..].Trim();
            if (what.Length > 60) what = what[..57] + "…";
            string where = en.FullName == "ClaymoreIIBridge.ini" ? L.T("Default macros") : setNames.TryGetValue(en.FullName, out var sn) ? sn : Path.GetFileNameWithoutExtension(en.FullName);
            yield return (en.FullName, i, $"{key} → {(run ? "opens" : "types")} {what}   ({where})");
        }
    }

    // ---- Profiles page: which look the active profile uses
    void FillProfileLook()
    {
        bool was = _loading; _loading = true;
        ProfileLookBox.Items.Clear();
        string? cur = LookStore.LookOf(_slot);
        foreach (var n in ProfileStore.List())
        {
            ProfileLookBox.Items.Add(new ComboBoxItem { Content = n, Tag = n });
            if (n.Equals(cur, StringComparison.OrdinalIgnoreCase)) ProfileLookBox.SelectedIndex = ProfileLookBox.Items.Count - 1;
        }
        _loading = was;
    }

    internal void ProfileLook_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProfileLookBox.SelectedItem is not ComboBoxItem { Tag: string n }) return;
        ApplyLook(n);
    }

    internal void ProfileEditLook_Click(object sender, RoutedEventArgs e)
    {
        EditLook(LookStore.LookOf(_slot)); LoadValues();
        Select("Lighting", "Looks");
    }
}
