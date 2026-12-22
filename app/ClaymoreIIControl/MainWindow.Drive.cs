using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Threading;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.4 Settings › General › Backup › Google Drive (user, 2026-11-18): connect with Google sign-in in the
/// browser, "Back up now", "Restore from Drive…", and an automatic backup once a day when the settings changed (keeps
/// the last 10). Off by default. The Drive calls are in <see cref="DriveBackup"/>.</summary>
public partial class MainWindow
{
    DriveBackup? _drive;
    readonly DispatcherTimer _driveTimer = new() { Interval = TimeSpan.FromMinutes(2) };
    bool _driveBusy;

    Pages.SettingsPage SP => SettingsPage;

    void InitDrive()
    {
        _drive = new DriveBackup(_app);
        SP.DriveAuto.IsChecked = _app.DriveAuto;
        SP.DriveClientId.Text = _app.DriveClientId ?? ""; SP.DriveClientSecret.Text = _app.DriveClientSecret ?? "";
        // first look 2 minutes after the start, then every 30 minutes (a backup goes up at most once a day)
        _driveTimer.Tick += async (_, _) => { _driveTimer.Interval = TimeSpan.FromMinutes(30); await DriveAutoCheck(); };
        DriveSync();                // v1.9.16: only with the extra on, daily backup on and Drive connected
        ShowDrive();
    }

    void ShowDrive(string? message = null)
    {
        if (_drive is null) return;
        var st = _drive.St;
        SP.DriveStatus.Text = message ?? (!_drive.SetUp ? L.T("Not set up in this copy of the app.")
            : !_drive.Connected ? L.T("Not connected.")
            : L.T("Connected") + (st.LastUpload > DateTime.MinValue ? L.F($" · last backup {st.LastUpload.ToLocalTime():d MMM HH:mm}") : L.T(" · no backup yet"))
              + (st.LastError is { Length: > 0 } err ? L.T(" · last backup attempt failed: ") + err : ""));
        SP.DriveStatus.ToolTip = SP.DriveStatus.Text;
        bool on = _drive.Connected && !_driveBusy;
        SP.DriveConnectBtn.Visibility = _drive.Connected ? Visibility.Collapsed : Visibility.Visible;
        SP.DriveConnectBtn.IsEnabled = _drive.SetUp && (!_driveBusy || _driveSignIn is not null);
        SP.DriveConnectBtn.Content = _driveSignIn is not null ? L.T("Cancel sign-in") : L.T("Connect Google Drive…");   // v1.20 (UX-11)
        SP.DriveNowBtn.IsEnabled = SP.DriveRestoreBtn.IsEnabled = on;
        SP.DriveDisconnectBtn.Visibility = _drive.Connected ? Visibility.Visible : Visibility.Collapsed;
        SP.DriveAuto.IsEnabled = _drive.SetUp;
    }

    /// <summary>v1.20 (review UX-11): while the browser sign-in waits, the Connect button cancels it.</summary>
    CancellationTokenSource? _driveSignIn;

    internal async void DriveConnect()
    {
        if (_drive is null) return;
        if (_driveSignIn is not null) { _driveSignIn.Cancel(); return; }
        if (_driveBusy) return;
        _driveBusy = true; _driveSignIn = new CancellationTokenSource();
        ShowDrive(L.T("Waiting for Google sign-in in your browser…"));
        string? err = await _drive.ConnectAsync(_driveSignIn.Token);
        bool cancelled = _driveSignIn.IsCancellationRequested;
        _driveSignIn.Dispose(); _driveSignIn = null;
        _driveBusy = false;
        if (cancelled) { AppLog.Write("Google Drive sign-in cancelled"); ShowDrive(L.T("Sign-in cancelled.")); return; }
        AppLog.Write(err is null ? "Google Drive connected" : "Google Drive connect failed: " + err);
        ShowDrive(err);
        if (err is null) DriveSync();              // v2.0.6 (review): "every day" ticked before connecting starts now, not after a restart
        if (err is null) { if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }   // back from the browser
    }

    internal async void DriveDisconnect()
    {
        if (_drive is null || _driveBusy) return;
        if (!Dialog.Confirm(this, L.T("Disconnect Google Drive?"), L.T("The app removes its sign-in from this PC and asks Google to revoke its access. Your existing backups stay in Google Drive."), L.T("Disconnect"))) return;
        await _drive.DisconnectAsync();
        AppLog.Write("Google Drive disconnected");
        ShowDrive();
    }

    internal void DriveAuto_Click()
    {
        _app.DriveAuto = SP.DriveAuto.IsChecked == true; _app.Save();
        if (_app.DriveAuto && _drive?.Connected == true) { _driveTimer.Stop(); _driveTimer.Interval = TimeSpan.FromSeconds(5); }
        DriveSync();
    }

    internal void DriveClientSave()
    {
        string id = SP.DriveClientId.Text.Trim(), secret = SP.DriveClientSecret.Text.Trim();
        if (id != (_app.DriveClientId ?? "") && _drive?.Connected == true) _ = _drive.DisconnectAsync();     // another client: sign in again
        _app.DriveClientId = id.Length > 0 ? id : null; _app.DriveClientSecret = secret.Length > 0 ? secret : null; _app.Save();
        ShowDrive(id.Length > 0 ? L.T("Your Google credentials are set. Select Connect Google Drive to sign in.") : null);
    }

    internal async void DriveNow() => await DriveUpload(manual: true);

    /// <summary>Once a day at most, and only when the settings differ from the last uploaded backup.</summary>
    async Task DriveAutoCheck()
    {
        if (_drive is null || !_app.DriveAuto || !_drive.Connected || _driveBusy) return;
        if (DateTime.UtcNow - _drive.St.LastUpload < TimeSpan.FromHours(23.5)) return;
        if (SettingsHash() == _drive.St.LastHash) return;
        await DriveUpload(manual: false);
    }

    async Task DriveUpload(bool manual)
    {
        if (_drive is null || !_drive.Connected || _driveBusy) return;
        _driveBusy = true; ShowDrive(L.T("Backing up to Google Drive…"));
        string tmp = Path.Combine(Path.GetTempPath(), $"ClaymoreIIControl-backup-{Guid.NewGuid():N}.zip");
        string? msg = null;
        try
        {
            FlushPending();
            string hash = SettingsHash();
            WriteBackup(tmp);
            await _drive.UploadAsync(tmp, $"ClaymoreIIControl-backup-{DateTime.Now:yyyy-MM-dd-HHmm}.zip");
            _drive.St.LastUpload = DateTime.UtcNow; _drive.St.LastHash = hash; _drive.St.LastError = null;
            AppLog.Write("Google Drive backup uploaded" + (manual ? "" : " (daily)"));
        }
        catch (Exception ex)
        {
            _drive.St.LastError = ex.Message.Length > 80 ? ex.Message[..80] + "…" : ex.Message;
            AppLog.Write("Google Drive backup failed: " + ex.Message);
            if (manual) msg = L.T("Couldn't back up: ") + ex.Message;
        }
        finally { try { File.Delete(tmp); } catch { } }
        _drive.SaveState();
        _driveBusy = false;
        ShowDrive(msg);
    }

    internal async void DriveRestore()
    {
        if (_drive is null || !_drive.Connected || _driveBusy) return;
        _driveBusy = true; ShowDrive(L.T("Looking for backups in Google Drive…"));
        string tmp = Path.Combine(Path.GetTempPath(), $"ClaymoreIIControl-restore-{Guid.NewGuid():N}.zip");
        try
        {
            var list = await _drive.ListAsync();
            // v2.0.4 (Neon review #8): stays busy while the choice is open, so the automatic backup can't start a
            // Drive call next to the download
            ShowDrive();
            if (list.Count == 0) { _driveBusy = false; ShowDrive(L.T("There are no backups in your Google Drive yet.")); return; }
            int pick = Dialog.PickOne(this, L.T("Restore from Google Drive"), L.T("Choose a backup. On the next screen, choose what to restore."),
                list.Select(f => L.F($"{f.Created:ddd d MMM yyyy, HH:mm}  ·  {Math.Max(1, f.Size / 1024)} KB")).ToArray(), L.T("Next"));
            if (pick < 0) { _driveBusy = false; ShowDrive(); return; }
            ShowDrive(L.T("Downloading the backup…"));
            await _drive.DownloadAsync(list[pick].Id, tmp);
            _driveBusy = false; ShowDrive();
            RestoreFromZip(tmp);                       // asks which parts, saves the current settings first (MainWindow.Backup.cs)
        }
        catch (Exception ex) { _driveBusy = false; ShowDrive(L.T("Couldn't restore: ") + ex.Message); }
        finally { try { File.Delete(tmp); } catch { } }
    }

    /// <summary>A fingerprint of everything a backup holds (file names + contents), to skip unchanged daily backups.</summary>
    static string SettingsHash()
    {
        using var sha = SHA256.Create();
        var files = BackupFiles.Select(f => Path.Combine(DataDir, f))
            .Concat(BackupDirs.SelectMany(d => Directory.Exists(Path.Combine(DataDir, d)) ? Directory.GetFiles(Path.Combine(DataDir, d), "*.ini") : Array.Empty<string>()))
            .Where(File.Exists).OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
        foreach (var f in files)
        {
            byte[] name = System.Text.Encoding.UTF8.GetBytes(Path.GetRelativePath(DataDir, f).ToLowerInvariant());
            sha.TransformBlock(name, 0, name.Length, null, 0);
            byte[] data;
            try { data = File.ReadAllBytes(f); } catch { continue; }
            // v2.0.6 (review): notes the app keeps for itself (last update check, last profile ...) are no changed settings;
            // they made an identical backup every day, and only the newest 10 are kept
            string fn = Path.GetFileName(f);
            if (fn.Equals("app.json", StringComparison.OrdinalIgnoreCase))
                try
                {
                    if (System.Text.Json.Nodes.JsonNode.Parse(data) is System.Text.Json.Nodes.JsonObject o)
                    {
                        foreach (var k in new[] { nameof(AppSettings.LastUpdateCheck), nameof(AppSettings.EveningBatteryTold), nameof(AppSettings.NotifySeen), nameof(AppSettings.LastSide) }) o.Remove(k);
                        data = System.Text.Encoding.UTF8.GetBytes(o.ToJsonString());
                    }
                }
                catch (System.Text.Json.JsonException) { }
            else if (fn.Equals("ClaymoreIIBridge.ini", StringComparison.OrdinalIgnoreCase))
                data = System.Text.Encoding.UTF8.GetBytes(string.Join("\n", WithoutSection(System.Text.Encoding.UTF8.GetString(data).Split('\n'), "profiles")));
            sha.TransformBlock(data, 0, data.Length, null, 0);
        }
        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return Convert.ToHexString(sha.Hash!);
    }
}
