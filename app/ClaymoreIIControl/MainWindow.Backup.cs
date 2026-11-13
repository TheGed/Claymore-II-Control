using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.6 Settings › Backup: all settings (main settings, looks, profiles, macro sets, app rules, stored keyboard
/// profiles, app options) in one zip. Restoring first saves the current settings to Backups\auto-*.zip.</summary>
public partial class MainWindow
{
    static string DataDir => Path.GetDirectoryName(AppSettings.BridgeIniPath())!;
    static readonly string[] BackupFiles = { "ClaymoreIIBridge.ini", "Apps.ini", "Onboard.ini", "app.json" };
    const string LegacyIni = "ClaymoreBridge.ini";   // name of the settings file before v1.7
    static readonly string[] BackupDirs = { "Profiles", "Slots", "Macros" };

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
        if (d.ShowDialog(this) != true) return;
        try { WriteBackup(d.FileName); BackupInfo.Text = "Saved " + Path.GetFileName(d.FileName); }
        catch (Exception ex) { BackupInfo.Text = "Couldn't save the backup: " + ex.Message; }
    }

    internal void Restore_Click(object sender, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "Claymore II Control backup (*.zip)|*.zip" };
        if (d.ShowDialog(this) != true) return;
        if (MessageBox.Show(this, "Replace all settings with the ones in this backup? Your current settings are saved to the Backups folder first.",
                            "Restore settings", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        FlushPending();
        try
        {
            using var z = ZipFile.OpenRead(d.FileName);
            // only our own files: no paths outside the settings folder
            var entries = z.Entries.Where(en => BackupFiles.Contains(en.FullName) || en.FullName == LegacyIni
                || BackupDirs.Any(dir => en.FullName.StartsWith(dir + "/") && en.Name.EndsWith(".ini") && en.FullName.Count(c => c == '/') == 1)).ToList();
            if (!entries.Any(en => en.FullName is "ClaymoreIIBridge.ini" or LegacyIni)) { BackupInfo.Text = "That file isn't a Claymore II Control backup."; return; }
            string auto = Path.Combine(DataDir, "Backups"); Directory.CreateDirectory(auto);
            WriteBackup(Path.Combine(auto, $"auto-{DateTime.Now:yyyy-MM-dd-HHmmss}.zip"));
            foreach (var dir in BackupDirs) if (entries.Any(en => en.FullName.StartsWith(dir + "/")))
                foreach (var f in Directory.Exists(Path.Combine(DataDir, dir)) ? Directory.GetFiles(Path.Combine(DataDir, dir), "*.ini") : Array.Empty<string>()) File.Delete(f);
            foreach (var en in entries)
            {
                // backups made before v1.7 carry the settings as ClaymoreBridge.ini
                string name = en.FullName == LegacyIni ? "ClaymoreIIBridge.ini" : en.FullName;
                if (name != en.FullName && entries.Any(x => x.FullName == name)) continue;
                var target = Path.Combine(DataDir, name.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                en.ExtractToFile(target, true);
                File.SetLastWriteTime(target, DateTime.Now);
            }
            _slotIni = new IniFile(SlotStore.FileOf(_slot));
            EditLook(LookStore.LookOf(_slot));
            LoadValues();
            BackupInfo.Text = "Restored. Some app options (theme, window) apply after a restart.";
        }
        catch (Exception ex) { BackupInfo.Text = "Couldn't restore: " + ex.Message; }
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
