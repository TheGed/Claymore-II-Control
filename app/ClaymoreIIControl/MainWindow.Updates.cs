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
        SP.UpdateStatus.Text = L.F($"This is version {Updater.Current.ToString(3)}.") + (_app.LastUpdateCheck is { } t ? L.F($" Last check {t.ToLocalTime():d MMM HH:mm}.") : "");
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
        if (manual) SP.UpdateStatus.Text = L.T("Checking…");
        try
        {
            var (rel, err) = await Updater.LatestAsync();
            _app.LastUpdateCheck = DateTime.UtcNow; _app.Save();
            if (rel is null) { SP.UpdateStatus.Text = err ?? L.T("Couldn't read the latest release."); return; }
            bool newer = rel.Version > Updater.Current;
            _update = newer ? rel : null;
            SP.UpdateStatus.Text = newer ? L.F($"Version {rel.Version.ToString(3)} is available (you have {Updater.Current.ToString(3)}).")
                                         : L.F($"You have the latest version ({Updater.Current.ToString(3)}). Checked {DateTime.Now:HH:mm}.");
            SP.UpdateInstallBtn.Content = newer && AppSettings.IsPortable ? L.T("Open download page") : newer ? L.F($"Install {rel.Version.ToString(3)}") : L.T("Install");
            SP.UpdateInstallBtn.Visibility = newer ? Visibility.Visible : Visibility.Collapsed;
            if (newer && !manual) Notify(L.T("Update available"), L.F($"Claymore II Control {rel.Version.ToString(3)} is ready. Install it from Settings › Updates (or from the tray icon)."), WinForms.ToolTipIcon.Info);
            if (newer) AppLog.Write($"Update {rel.Version.ToString(3)} available");
        }
        catch (Exception ex) { SP.UpdateStatus.Text = L.T("Couldn't check for updates: ") + ex.Message; }
        finally { _updateBusy = false; SP.UpdateCheckBtn.IsEnabled = true; }
    }

    internal async Task InstallUpdate()
    {
        if (_update is not { } rel || _updateBusy) return;
        if (AppSettings.IsPortable)
        {
            // v2.0.6 (review): the Setup would install a second copy with settings of its own and leave this one as it is
            Process.Start(new ProcessStartInfo($"https://github.com/{Updater.Repo}/releases/tag/{rel.Tag}") { UseShellExecute = true })?.Dispose();
            SP.UpdateStatus.Text = L.T("The download page is open in your browser. Download the new portable version, exit the app and copy its files over the ones in this folder. The Data folder keeps your settings.");
            return;
        }
        if (!Dialog.Confirm(this, L.F($"Install version {rel.Version.ToString(3)}?"),
                L.T("The app downloads and verifies the installer, then opens it. The app and its background service close during installation; your settings are kept."),
                L.T("Download and install"))) return;
        _updateBusy = true;
        SP.UpdateInstallBtn.IsEnabled = false;
        SP.UpdateStatus.Text = L.T("Downloading…");
        try
        {
            // v1.20 (review COD-3): the download shows how far it is
            var progress = new Progress<int>(p => SP.UpdateStatus.Text = p >= 0 ? L.F($"Downloading… {p} %") : L.T("Downloading…"));
            string setup = await Updater.DownloadAsync(rel, progress);
            SP.UpdateStatus.Text = L.T("Download verified. Opening the installer…");
            AppLog.Write($"Installing update {rel.Version.ToString(3)}");
            await _bridge.CommandAsync("APP EXIT");          // v1.9.11: don't let the bridge restart the app during the update
            Process.Start(new ProcessStartInfo(setup) { UseShellExecute = true });
            _exiting = true;
            FlushPending();
            Application.Current.Shutdown();
        }
        catch (Exception ex) { SP.UpdateStatus.Text = L.T("Update not installed: ") + ex.Message; AppLog.Write("Update failed: " + ex.Message); }
        finally { _updateBusy = false; SP.UpdateInstallBtn.IsEnabled = true; }
    }

    WinForms.ToolStripMenuItem UpdateTrayItem() => _update is { } rel
        ? new WinForms.ToolStripMenuItem(L.F($"Install update {rel.Version.ToString(3)}…"), null, (_, _) => Dispatcher.Invoke(async () => { ShowFromTray(); Select("Settings"); await InstallUpdate(); }))
        : new WinForms.ToolStripMenuItem(L.T("Check for updates"), null, (_, _) => Dispatcher.Invoke(async () => { ShowFromTray(); Select("Settings"); await CheckUpdates(true); }));
}
