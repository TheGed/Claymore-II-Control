using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.6 Settings › Backup: all settings (main settings, looks, profiles, key sets, app rules, stored keyboard
/// profiles, app options) in one zip. Restoring asks which parts to take (v1.9) and first saves the current settings to Backups\auto-*.zip.</summary>
public partial class MainWindow
{
    static string DataDir => Path.GetDirectoryName(AppSettings.BridgeIniPath())!;
    static readonly string[] BackupFiles = { "ClaymoreIIBridge.ini", "Apps.ini", "Onboard.ini", "app.json", "Groups.ini" };
    static readonly string[] BackupDirs = { "Profiles", "Slots", "Macros", "Games" };

    /// <summary>The parts a restore can take (v1.9). Has = which zip entries belong to it; Label = its line with a count.</summary>
    sealed record BackupPart(string Id, string Short, Func<string, bool> Has, Func<int, string> Label);   // v1.20 (UX-3): Id = fixed, Short = shown
    static readonly BackupPart[] BackupParts =
    {
        new("main", L.T("main settings"), n => n == "ClaymoreIIBridge.ini", _ => L.T("Main settings (keyboard, power, battery, active profile)")),
        new("presets", L.T("presets"), n => n.StartsWith("Profiles/"), c => L.F($"Lighting presets ({c})")),
        new("profiles", L.T("profiles"), n => n.StartsWith("Slots/"), c => L.F($"Profiles: names, presets, key sets, wheel ({c})")),
        new("macros", L.T("key sets"), n => n.StartsWith("Macros/"), c => L.F($"Key sets ({c})")),
        new("apps", L.T("app rules"), n => n == "Apps.ini" || n.StartsWith("Games/"), _ => L.T("App and game rules, with their own profiles")),
        new("groups", L.T("key groups"), n => n == "Groups.ini", _ => L.T("Key groups")),
        new("onboard", L.T("profiles stored on the keyboard"), n => n == "Onboard.ini", _ => L.T("Profiles stored on the keyboard (sent with Sync)")),
        new("app", L.T("app options"), n => n == "app.json", _ => L.T("App options (theme, page list, keyboard style)")),
    };

    /// <summary>v1.9.14 (security, Kaan's PR #3): no settings file comes near this; a larger entry isn't ours (and could fill the disk).</summary>
    const long MaxBackupEntryBytes = 4 * 1024 * 1024;
    /// <summary>v1.20 (review SEC-9): a backup zip over 20 MB (the Drive limit) or with more than 2,000 entries isn't ours.</summary>
    const long MaxBackupZipBytes = 20 * 1024 * 1024;
    const int MaxBackupEntries = 2000;
    /// <summary>v2.0.4 (Neon review #15): everything read out of one backup, all files together (real backups are KB).</summary>
    const long MaxRestoreBytes = 64 * 1024 * 1024;
    static long _restoreLeft = MaxRestoreBytes;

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
        var d = new Microsoft.Win32.SaveFileDialog { Filter = L.T("Claymore II Control backup") + " (*.zip)|*.zip", FileName = $"ClaymoreIIControl-backup-{DateTime.Now:yyyy-MM-dd}.zip" };
        if (!UiTestMode.ShowDialog(d, this)) return;
        try { WriteBackup(d.FileName); BackupInfo.Text = L.T("Saved ") + Path.GetFileName(d.FileName); }
        catch (Exception ex) { BackupInfo.Text = L.T("Couldn't save the backup: ") + ex.Message; }
    }

    internal void Restore_Click(object sender, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Claymore II Control backup") + " (*.zip)|*.zip" };
        if (!UiTestMode.ShowDialog(d, this)) return;
        RestoreFromZip(d.FileName);
    }

    /// <summary>Restores a backup zip (a file the user picked, or one downloaded from Google Drive).</summary>
    void RestoreFromZip(string zipPath)
    {
        FlushPending();
        Action? undo = null;
        Interlocked.Exchange(ref _restoreLeft, MaxRestoreBytes);   // v2.0.4 (Neon review #15): all files together, not only each one
        try
        {
            if (new FileInfo(zipPath).Length > MaxBackupZipBytes) { BackupInfo.Text = L.T("That file isn't a Claymore II Control backup."); return; }
            using var z = ZipFile.OpenRead(zipPath);
            if (z.Entries.Count > MaxBackupEntries) { BackupInfo.Text = L.T("That file isn't a Claymore II Control backup."); return; }
            // only our own files: no paths outside the settings folder
            var entries = z.Entries.Where(en => IsBackupEntry(en.FullName) && en.Length <= MaxBackupEntryBytes).ToList();
            if (!entries.Any(en => en.FullName == "ClaymoreIIBridge.ini")) { BackupInfo.Text = L.T("That file isn't a Claymore II Control backup."); return; }
            // v1.9 (user): a backup is always complete; restoring asks which parts to take (all ticked)
            var parts = BackupParts.Where(pt => entries.Any(en => pt.Has(en.FullName))).ToArray();
            static bool IsIndex(string n) => n.EndsWith("/index.ini", StringComparison.OrdinalIgnoreCase);   // v1.10: names, not a preset
            string[] labels = parts.Select(pt => pt.Label(entries.Count(en => pt.Has(en.FullName) && !IsIndex(en.FullName)))).ToArray();
            var pick = Dialog.Pick(this, L.T("Restore Settings"), L.T("Choose what to restore. The selected items replace your current ones; the app saves your current settings to the Backups folder first."),
                                   labels, L.T("Restore"));
            if (pick is null) return;
            var chosen = parts.Where((_, i) => pick[i]).ToArray();
            entries = entries.Where(en => chosen.Any(pt => pt.Has(en.FullName))).ToList();
            // v1.9.15 (review S2 / U17): macros in the backup that open programs or type text are listed, unticked;
            // only the ticked ones are restored (a backup from someone else could put "open a program" on Enter)
            var risky = new List<(string Entry, int Line, string Text)>();
            // v1.10 (D2): key sets are numbered files; their names are in the backup's Macros/index.ini
            var setNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (entries.FirstOrDefault(en => en.FullName.Equals("Macros/index.ini", StringComparison.OrdinalIgnoreCase)) is { } ix)
                foreach (var l in ReadEntryLines(ix)) if (l.IndexOf('=') is int q and > 0) setNames["Macros/" + l[..q].Trim() + ".ini"] = l[(q + 1)..].Trim();
            foreach (var en in entries) risky.AddRange(RiskyMacros(en, setNames));
            var keepRisky = new HashSet<(string, int)>();
            if (risky.Count > 0)
            {
                var rp = Dialog.Pick(this, L.T("Macros That Open Apps or Links, Type Text or Press Keys"),
                    L.T("The backup includes key assignments that open an app or link, type text or press other keys. Tick only the assignments you made yourself; the rest won't be restored."),
                    risky.Select(r => r.Text).ToArray(), L.T("Restore"), risky.Select(_ => false).ToArray(), allowNone: true);
                if (rp is null) return;
                for (int i = 0; i < risky.Count; i++) if (rp[i]) keepRisky.Add((risky[i].Entry, risky[i].Line));
            }
            undo = UndoFiles(withApp: true);   // v1.9.17 (F19); v1.20 (COD-7): also put back when the restore fails half-way; v2.0.3 (H4): app.json too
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
                if (risky.Any(r => r.Entry == name) || name == "ClaymoreIIBridge.ini")
                {
                    // write the file without the risky lines that weren't ticked
                    var lines = ReadEntryLines(en);
                    var keep = lines.Where((_, i) => !risky.Any(r => r.Entry == name && r.Line == i) || keepRisky.Contains((name, i)));
                    // v2.0.4 (Neon review #15): [debug] (desk tests, read only) stays this PC's own, never from a backup
                    if (name == "ClaymoreIIBridge.ini") keep = WithoutSection(keep, "debug").Concat(OnlySection(target, "debug"));
                    File.WriteAllLines(target, keep.ToList());
                }
                else if (name.Equals("app.json", StringComparison.OrdinalIgnoreCase))
                {
                    // v2.0.3 (review M12 / H4): the OpenRGB program stays this PC's own choice (a backup can't point
                    // "Start OpenRGB" at another program); the window's older copy may not overwrite it until a restart
                    using var src = new CappedStream(en.Open(), MaxBackupEntryBytes);
                    var node = System.Text.Json.Nodes.JsonNode.Parse(src) as System.Text.Json.Nodes.JsonObject ?? throw new InvalidDataException("app.json");
                    System.Text.Json.Nodes.JsonObject? mineNode = null;
                    try { if (File.Exists(target)) mineNode = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(target)) as System.Text.Json.Nodes.JsonObject; } catch (System.Text.Json.JsonException) { }
                    node.Remove("OpenRgbPath");
                    if (_app.OpenRgbPath is { Length: > 0 } orgb) node["OpenRgbPath"] = orgb;
                    // v2.0.4 (Neon review #15): the Google client and automatic Drive backup stay this PC's own too, and a
                    // focus sound can't point at a network share (opening it would sign in to that server)
                    foreach (var key in new[] { "DriveClientId", "DriveClientSecret", "DriveClientSecretEnc", "DriveAuto" })
                    {
                        node.Remove(key);
                        if (mineNode?[key] is { } mine) node[key] = mine.DeepClone();
                    }
                    foreach (var key in new[] { "FocusSoundEnd", "FocusSoundBreak", "FocusSoundWarn" })
                        if (node[key]?.GetValueKind() == System.Text.Json.JsonValueKind.String && FocusSounds.IsNetworkPath(node[key]!.GetValue<string>())) node.Remove(key);
                    File.WriteAllText(target, node.ToJsonString());
                    AppSettings.Frozen = true;
                }
                else
                {
                    using var src = new CappedStream(en.Open(), MaxBackupEntryBytes);   // v1.20 (SEC-9): the zip's own size field can lie
                    using var dst = File.Create(target);
                    src.CopyTo(dst);
                }
                File.SetLastWriteTime(target, DateTime.Now);
            }
            ProfileStore.Index.Migrate(); MacroSetStore.Index.Migrate();   // v1.10 (D2): a backup from before v1.10 has name-files
            _slotIni = new IniFile(SlotStore.FileOf(_slot));
            EditLook(LookStore.LookOf(_slot));
            LoadValues();
            LoadNotify();                              // v2.0.6 (review): the Keyboard Logo card kept (and wrote back) the old values
            BackupInfo.Text = L.T("Restored: ") + string.Join(", ", chosen.Select(pt => pt.Short)) +
                              (chosen.Any(pt => pt.Id == "app") ? L.T(". App options take effect after you restart the app; until then, changes to them aren't saved.") : ".");
            OfferUndo(L.T("Settings restored"), undo);
        }
        catch (Exception ex)
        {
            // v1.20 (review COD-7): nothing half-written stays behind: the settings from before the restore are put back
            bool rolledBack = true;
            if (undo is not null) { try { undo(); LoadValues(); } catch (Exception rex) { rolledBack = false; AppLog.Write("Restore rollback: " + rex.Message); } }
            // v2.0.3 (review H3): only say "unchanged" when putting everything back worked
            BackupInfo.Text = (rolledBack ? L.T("Couldn't restore (your settings are unchanged): ") : L.T("Couldn't restore, and some settings couldn't be put back. Your earlier settings are in the Backups folder: ")) + ex.Message;
            AppLog.Write("Restore failed: " + ex.Message);
        }
    }

    /// <summary>v1.20 (review SEC-9): a read-only stream that throws after <c>max</c> bytes.</summary>
    sealed class CappedStream(Stream inner, long max) : Stream
    {
        long _read;
        public override int Read(byte[] buffer, int offset, int count)
        {
            int n = inner.Read(buffer, offset, count);
            if ((_read += n) > max || Interlocked.Add(ref _restoreLeft, -n) < 0) throw new InvalidDataException(L.T("A file in the backup is too large."));
            return n;
        }
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _read; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>v2.0.4: the lines of an ini text without one [section] (header and keys).</summary>
    static IEnumerable<string> WithoutSection(IEnumerable<string> lines, string section)
    {
        bool inside = false;
        foreach (var l in lines)
        {
            string t = l.Trim();
            if (t.StartsWith('[')) inside = t.Trim('[', ']').Trim().Equals(section, StringComparison.OrdinalIgnoreCase);
            if (!inside) yield return l;
        }
    }

    /// <summary>v2.0.4: one [section] of an ini file on disk (header and keys), or nothing.</summary>
    static IEnumerable<string> OnlySection(string path, string section)
    {
        string[] lines;
        try { lines = File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>(); } catch (IOException) { yield break; }
        bool inside = false;
        foreach (var l in lines)
        {
            string t = l.Trim();
            if (t.StartsWith('[')) inside = t.Trim('[', ']').Trim().Equals(section, StringComparison.OrdinalIgnoreCase);
            if (inside) yield return l;
        }
    }

    static string[] ReadEntryLines(ZipArchiveEntry en)
    {
        using var r = new StreamReader(new CappedStream(en.Open(), MaxBackupEntryBytes));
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
            if (t.Length == 0 || t[0] is ';' or '#') continue;   // v1.20: comments (the default file explains "<key> = <action>")
            if (t.StartsWith('[')) { section = t.Trim('[', ']').Trim().ToLowerInvariant(); continue; }
            int eq = t.IndexOf('=');
            if (eq <= 0 || section is not ("keys" or "special" or "hold")) continue;   // v1.12: [hold] (F5) too
            string key = t[..eq].Trim(), v = t[(eq + 1)..].Trim();
            if (!IsRiskyJob(v, out string kind, out string arg)) continue;
            string what = kind == "seq" ? arg : arg.Length > 60 ? arg[..57] + "…" : arg;
            if (v.Length > 60) v = v[..57] + "…";
            string where = en.FullName == "ClaymoreIIBridge.ini" ? L.T("Default macros") : setNames.TryGetValue(en.FullName, out var sn) ? sn : Path.GetFileNameWithoutExtension(en.FullName);
            yield return (en.FullName, i, kind switch
            {
                "run" => L.F($"{key} → opens {what}   ({where})"),
                "text" => L.F($"{key} → types {what}   ({where})"),
                "seq" => L.F($"{key} → plays {SeqSteps(what)} key steps, starting with {SeqStart(what)}   ({where})"),
                "key" or "media" => L.F($"{key} → presses {what.Replace("+", " + ")}   ({where})"),
                _ => L.F($"{key} → unknown action \"{v}\"   ({where})"),
            });
        }
    }

    /// <summary>v1.20 (review SEC-1 / SEC-2): an allow-list. Only jobs that can't run a command are let through without a
    /// question: a one-key remap, a mouse button, the wheel, the focus timer, the mic light, "disabled" / "own" / "none",
    /// stored hardware remaps. Everything else (run:, text:, seq:, key combinations, unknown kinds) is listed. The kind is
    /// read exactly as the bridge reads it (text before the first ':', trimmed, lower case), so "run :x" is caught too.</summary>
    internal static bool IsRiskyJob(string v, out string kind, out string arg)
    {
        v = v.Trim();
        int colon = v.IndexOf(':');
        kind = (colon < 0 ? v : v[..colon]).Trim().ToLowerInvariant();
        arg = colon < 0 ? "" : v[(colon + 1)..].Trim();
        if (v.Length == 0) return false;
        if (colon < 0) return kind is not ("disabled" or "own" or "none");
        return kind switch
        {
            "hw" or "wheel" or "mouse" or "focus" or "mic" => false,
            "key" or "media" => arg.Contains('+'),
            _ => true,
        };
    }

    static int SeqSteps(string arg) => arg.Split('|').Count(p => p.Trim() is { Length: >= 2 } s && (s[0] == '+' || s[0] == '-'));

    /// <summary>The first keys a recorded macro presses, e.g. "LeftWin + R".</summary>
    static string SeqStart(string arg)
    {
        var keys = arg.Split('|').Select(p => p.Trim()).Where(p => p.Length >= 2 && p[0] == '+').Select(p => p[1..].Trim()).Take(3).ToList();
        return keys.Count == 0 ? "—" : string.Join(" + ", keys);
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
