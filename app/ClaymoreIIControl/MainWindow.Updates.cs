using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using ClaymoreIIControl.Services;
using WinForms = System.Windows.Forms;

namespace ClaymoreIIControl;

/// <summary>v1.9.5 Settings › General › Updates (user): "Check for updates" (at start and once a day; off unless the
/// user or the installer turns it on), Check now, Install. The tray has "Check for updates" / "Install update x.y.z".
/// Nothing installs without a click. The GitHub side is <see cref="Updater"/>.</summary>
public partial class MainWindow
{
    readonly DispatcherTimer _updateTimer = new() { Interval = TimeSpan.FromMinutes(1) };
    Updater.Release? _update;
    bool _updateBusy;

    void InitUpdates()
    {
        if (UiTestMode.On) return;                 // v1.9.10: the UI test's copy looks for nothing online
        SP.UpdateAuto.IsChecked = _app.UpdateCheck;
        SP.UpdateStatus.Text = $"This is version {Updater.Current.ToString(3)}." + (_app.LastUpdateCheck is { } t ? $" Last check {t.ToLocalTime():d MMM HH:mm}." : "");
        // first look a minute after the start (the "at start" check), then hourly: a check runs when 23.5 h have passed
        _updateTimer.Tick += async (_, _) =>
        {
            bool first = _updateTimer.Interval < TimeSpan.FromMinutes(2);
            _updateTimer.Interval = TimeSpan.FromHours(1);
            if (!_app.UpdateCheck) return;
            if (first || _app.LastUpdateCheck is null || DateTime.UtcNow - _app.LastUpdateCheck.Value > TimeSpan.FromHours(23.5)) await CheckUpdates(false);
        };
        _updateTimer.Start();
    }

    internal void UpdateAuto_Click()
    {
        _app.UpdateCheck = SP.UpdateAuto.IsChecked == true;
        _app.Save();
    }

    internal async Task CheckUpdates(bool manual)
    {
        if (_updateBusy) return;
        _updateBusy = true;
        SP.UpdateCheckBtn.IsEnabled = false;
        if (manual) SP.UpdateStatus.Text = "Checking…";
        try
        {
            var (rel, err) = await Updater.LatestAsync();
            _app.LastUpdateCheck = DateTime.UtcNow; _app.Save();
            if (rel is null) { SP.UpdateStatus.Text = err ?? "Couldn't read the latest release."; return; }
            bool newer = rel.Version > Updater.Current;
            _update = newer ? rel : null;
            SP.UpdateStatus.Text = newer ? $"Version {rel.Version.ToString(3)} is available (you have {Updater.Current.ToString(3)})."
                                         : $"You have the latest version ({Updater.Current.ToString(3)}). Checked {DateTime.Now:HH:mm}.";
            SP.UpdateInstallBtn.Content = newer ? $"Install {rel.Version.ToString(3)}" : "Install";
            SP.UpdateInstallBtn.Visibility = newer ? Visibility.Visible : Visibility.Collapsed;
            if (newer && !manual) Notify("Update available", $"Claymore II Control {rel.Version.ToString(3)} is ready. Settings › Updates (or the tray) installs it.", WinForms.ToolTipIcon.Info);
            if (newer) AppLog.Write($"Update {rel.Version.ToString(3)} available");
        }
        catch (Exception ex) { SP.UpdateStatus.Text = "Couldn't check: " + ex.Message; }
        finally { _updateBusy = false; SP.UpdateCheckBtn.IsEnabled = true; }
    }

    internal async Task InstallUpdate()
    {
        if (_update is not { } rel || _updateBusy) return;
        if (!Dialog.Confirm(this, $"Install version {rel.Version.ToString(3)}?",
                "The setup is downloaded, its checksum is checked, then the installer opens. The app and the keyboard driver close while it installs; your settings stay.",
                "Download and install")) return;
        _updateBusy = true;
        SP.UpdateInstallBtn.IsEnabled = false;
        SP.UpdateStatus.Text = "Downloading…";
        try
        {
            string setup = await Updater.DownloadAsync(rel);
            SP.UpdateStatus.Text = "Checksum OK. Starting the installer…";
            AppLog.Write($"Installing update {rel.Version.ToString(3)}");
            await _bridge.CommandAsync("APP EXIT");          // v1.9.11: don't let the bridge restart the app during the update
            Process.Start(new ProcessStartInfo(setup) { UseShellExecute = true });
            _exiting = true;
            FlushPending();
            Application.Current.Shutdown();
        }
        catch (Exception ex) { SP.UpdateStatus.Text = "Update not installed: " + ex.Message; AppLog.Write("Update failed: " + ex.Message); }
        finally { _updateBusy = false; SP.UpdateInstallBtn.IsEnabled = true; }
    }

    WinForms.ToolStripMenuItem UpdateTrayItem() => _update is { } rel
        ? new WinForms.ToolStripMenuItem($"Install update {rel.Version.ToString(3)}…", null, (_, _) => Dispatcher.Invoke(async () => { ShowFromTray(); Select("Settings"); await InstallUpdate(); }))
        : new WinForms.ToolStripMenuItem("Check for updates", null, (_, _) => Dispatcher.Invoke(async () => { ShowFromTray(); Select("Settings"); await CheckUpdates(true); }));
}
