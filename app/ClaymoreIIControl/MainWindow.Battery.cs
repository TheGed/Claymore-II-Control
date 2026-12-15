using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using ClaymoreIIControl.Services;
using D = System.Drawing;
using WinForms = System.Windows.Forms;

namespace ClaymoreIIControl;

/// <summary>v1.9.2 battery care (user, 2026-11-18: the first battery swelled after months on the cable). The keyboard
/// has no command to stop or limit charging, so the app can only tell: Windows notifications "charged — unplug the
/// cable", "battery low — plug it in", "charging voltage high", and a tray icon with a small badge for charging /
/// charged / low / high voltage. All three can be switched off (Settings › Battery Care). While the window is hidden
/// a 30 s timer asks the bridge; while it is open RefreshStatus calls <see cref="BatteryWatch"/>.
/// The low level comes from the voltage reading (12 01 [12..13], verified as the voltage in v1.9.5; ASUS C11P1707, 4.35 V full).</summary>
public partial class MainWindow
{
    // v1.9.3: the "unplug" level the user picked (Device › Battery); v1.9.5: judged by the keyboard's own % (see BatteryWatch).
    DateTime _fullSince = DateTime.MaxValue;
    DateTime _doneSince = DateTime.MaxValue;   // v1.25: on the cable, not charging, 95 % or more - since when
    const int HighMv = 4410;      // while charging: above the 4.35 V end voltage +-1 % (C11P1707, v1.9.5)
    const int LowPct = 20;
    static readonly int[] LowSteps = { 20, 15, 10, 5 };    // v1.9.8 (user): one warning at each, never twice in a discharge

    bool _fullTold, _highTold;
    int _lowToldAt = int.MaxValue;     // lowest step already warned about in this discharge (MaxValue = none yet)
    int _lowLevel = int.MaxValue;      // the steady level of this discharge: only goes down until the keyboard charges
    DateTime _highSince = DateTime.MaxValue;
    string _trayBadge = "?";
    D.Icon? _trayBadgeIcon;

    void InitBatteryWatch()
    {
        // v1.10 (D1): no 30 s timer any more; every status the bridge pushes goes through BatteryWatch (StatusPushed)
        if (_app.UnplugAt < 0) _app.UnplugAt = _app.ChargeNotify ? 90 : 0;      // v1.9.3: from the v1.9.2 switch
        _app.LowNotify ??= _app.ChargeNotify;
        (_app.UnplugAt switch { 80 => Unplug80, 100 => Unplug100, 0 => Unplug0, _ => Unplug90 }).IsChecked = true;
        BatLowNotify.IsChecked = _app.LowNotify;
        VoltageWarn.IsChecked = _app.VoltageWarn;
        TrayBatteryIcon.IsChecked = _app.TrayBatteryIcon;
        // v1.22 (F14): evening reminder
        _app.EveningBatteryHour = Math.Clamp(_app.EveningBatteryHour, 17, 23);
        if (EveningBatteryHour.Items.Count == 0)
            for (int h = 17; h <= 23; h++) EveningBatteryHour.Items.Add(new System.Windows.Controls.ComboBoxItem { Content = $"{h:00}:00", Tag = h });
        EveningBatteryHour.SelectedIndex = _app.EveningBatteryHour - 17;
        EveningBatteryNotify.IsChecked = _app.EveningBattery;
        EveningBatteryHour.IsEnabled = _app.EveningBattery;
    }

    /// <summary>v1.22: the evening reminder's hour box (only the hour; ignored while InitBatteryWatch fills it).</summary>
    internal void EveningBatteryHour_Changed()
    {
        if (EveningBatteryHour.SelectedItem is not System.Windows.Controls.ComboBoxItem { Tag: int eh } || eh == _app.EveningBatteryHour) return;
        _app.EveningBatteryHour = eh;
        _app.Save();
    }

    internal void BatteryCare_Click(object sender, RoutedEventArgs e)
    {
        _app.LowNotify = BatLowNotify.IsChecked == true;
        _app.VoltageWarn = VoltageWarn.IsChecked == true;
        _app.TrayBatteryIcon = TrayBatteryIcon.IsChecked == true;
        _app.EveningBattery = EveningBatteryNotify.IsChecked == true;
        EveningBatteryHour.IsEnabled = _app.EveningBattery;
        _app.Save();
        if (_last is not null) BatteryWatch(_last);
    }

    /// <summary>The level to judge by = the one battery number (v1.9.8, BatteryMath.Shown).</summary>
    static int Level(BridgeStatus s) => BatteryMath.Shown(s);

    internal void BatteryWatch(BridgeStatus s)
    {
        BatteryMath.Feed(s);                // v1.9.8: the steady voltage estimate (first, the pages read it afterwards)
        LearnBatteryCurve(false);
        bool known = s.Reachable && s.Connected && s.Battery >= 0;
        bool charging = known && s.BatteryState == 1;
        bool onCable = known && s.Usb == "wired";
        // charged: the keyboard's own % reached the chosen level while charging, or it stopped charging on the cable.
        // v1.9.5 (seen 2026-11-18/19): while charging, the voltage reads 4.33-4.40 V from ~81 % on (charger pushing), so
        // the voltage cannot tell 80 % from 100 %; the keyboard's % climbed smoothly 74 -> 100 and is used instead.
        bool reached = charging && s.Battery >= Math.Min(100, _app.UnplugAt is > 0 ? _app.UnplugAt : 100);
        if (reached) { if (_fullSince == DateTime.MaxValue) _fullSince = DateTime.UtcNow; } else _fullSince = DateTime.MaxValue;
        if (_app.UnplugAt == 100) reached = reached && DateTime.UtcNow - _fullSince > TimeSpan.FromMinutes(30);
        // v1.25 (owner 2026-12-06: "Keyboard charged" popped up at 38 % right after the cable went in): the first STATUS
        // on the cable still carries the dongle's last "not charging" reading, so "on the cable and not charging" alone
        // isn't "done". It now needs a high level and one minute without charging.
        bool doneNow = onCable && !charging && s.Battery >= 95;
        if (doneNow) { if (_doneSince == DateTime.MaxValue) _doneSince = DateTime.UtcNow; } else _doneSince = DateTime.MaxValue;
        bool full = onCable && (reached || (doneNow && DateTime.UtcNow - _doneSince > TimeSpan.FromMinutes(1)));
        int level = known ? Level(s) : -1;
        bool low = false;                   // v1.9.8: set below from the steady level only
        bool highNow = charging && s.Mv >= HighMv && s.Mv <= 4500;   // v2.0.4: above 4.5 V the keyboard's reading isn't the cell (it reads up to 4.87 V after a full charge): no warning
        if (highNow) { if (_highSince == DateTime.MaxValue) _highSince = DateTime.UtcNow; } else _highSince = DateTime.MaxValue;
        bool high = highNow && DateTime.UtcNow - _highSince > TimeSpan.FromMinutes(5);

        // v1.9.11: by the keyboard's own % again (Shown). v1.9.8 note: by the voltage estimate (the keyboard's own % said 39 % at the 11-23 link loss,
        // 2026-11-23), but only a steady one - the median of the last 5 min, at least 4 readings (the voltage reads low
        // right after a wake, then higher, which made v1.9.7 warn again and again) - and it only goes down until the
        // keyboard charges. After an app restart the steps start over, so a still-low battery is told once more (user).
        if (known && (charging || onCable)) { _lowToldAt = int.MaxValue; _lowLevel = int.MaxValue; }
        int steady = known && !onCable && !charging && BatteryMath.Steady ? BatteryMath.Shown(s) : -1;
        if (steady >= 0) _lowLevel = Math.Min(_lowLevel, steady);
        int lowLevel = _lowLevel == int.MaxValue ? -1 : _lowLevel;
        if (known && !onCable && !charging && lowLevel >= 0 && lowLevel <= LowPct) low = true;

        // notifications: each once per charge / discharge; re-armed when the state ends
        if (known)
        {
            if (!onCable) _fullTold = false;
            if (!charging) _highTold = false;
            if (_app.VoltageWarn && high && !_highTold)
            {
                _highTold = true;
                Notify(L.T("Charging voltage is high"), L.F($"The battery is at {s.Mv / 1000.0:0.00} V while charging (the app uses 4.35 V as its full-charge reference). Unplug the USB cable. If the back of the keyboard is bulging, stop using it."), WinForms.ToolTipIcon.Warning);
            }
            else if (_app.UnplugAt > 0 && full && !_fullTold)
            {
                _fullTold = true;
                Notify(_app.UnplugAt == 100 || !charging ? L.T("Keyboard charged") : L.F($"Keyboard at about {_app.UnplugAt}%"), L.T("Unplug the USB cable. Leaving the keyboard plugged in all the time can wear out the battery faster.") +
                       (s.DonglePresent ? L.T(" The keyboard still works wirelessly through the dongle.") : ""), WinForms.ToolTipIcon.Info);
            }
            else if (_app.LowNotify == true && low && LowSteps.Where(t => lowLevel <= t).DefaultIfEmpty(int.MaxValue).Min() is int step
                     && step < _lowToldAt)
            {
                _lowToldAt = step;
                Notify(step <= 5 ? L.T("Keyboard battery almost empty") : L.T("Keyboard battery low"),
                       /* v2.0.4: the keyboard's own %, not the voltage (since v1.9.11) */ L.F($"About {Math.Max(lowLevel, 0)}% left. Connect the USB cable to charge."), WinForms.ToolTipIcon.Warning);
            }
        }

        if (known && !charging && !onCable && !s.NoBattery) EveningBatteryCheck(s, level);

        // tray icon badge + tooltip
        string badge = !_app.TrayBatteryIcon || !known ? "" : high ? "high" : charging && !full ? "charging" : full ? "full" : low ? "low" : "";
        if (_tray is not null)
        {
            string tip = L.T("Claymore II Control");
            string st = BatteryMath.State(s);       // v1.9.5: same words as the app ("charging", "charged · on the cable", …)
            if (known) tip += $" · {BatteryMath.ShownText(s)}" + (st.Length > 0 ? " · " + char.ToLowerInvariant(st[0]) + st[1..] : "");
            if (s.NoBattery && s.Reachable && s.Connected) tip += L.T(" · no battery · USB power");
            if (s.Audio) tip += L.T(" · reacting to sound");      // v1.9.4: the sound meter effect is on
            _tray.Text = tip.Length > 63 ? tip[..63] : tip;
            // v1.18 (user): a bar under the logo, filled to the battery % (was a ring, v1.9.8); full on the cable = a full bar;
            // none when there is no battery / the level is unknown / the option is off
            int bar = !_app.TrayBatteryIcon || !known || s.NoBattery || (level < 0 && !full) ? -1 : full ? 100 : Math.Clamp(level, 0, 100);
            string key = badge + "|" + bar;
            if (key != _trayBadge) { _trayBadge = key; SetTrayBadge(badge, bar); }   // every 1 %
        }
    }

    /// <summary>v1.9.8: learn the voltage → % curve from battery-history.csv (Services/BatteryLearn) at the start and then
    /// once an hour, in the background.</summary>
    void LearnBatteryCurve(bool force)
    {
        if (!force && DateTime.UtcNow - _learnedAt < TimeSpan.FromHours(1)) return;
        _learnedAt = DateTime.UtcNow;
        _ = Task.Run(() =>
        {
            try
            {
                var rows = ReadHistory().Select(r => new BatteryLearn.Row(r.T, r.Pct, r.State, r.Mv, r.Usb)).ToList();
                var got = BatteryLearn.Learn(rows, BatteryMath.BuiltInEstimate);
                Dispatcher.BeginInvoke(() =>
                {
                    BatteryMath.UseModel(got);
                    if (got is not null && BatteryMath.CurveSource != _curveLogged)
                    {
                        _curveLogged = BatteryMath.CurveSource;
                        AppLog.Write($"Battery model {_curveLogged}, full = {got.FullMinutes / 60:0.0} h awake: " + string.Join(" ", got.Curve.Select(p => $"{p.Mv}={p.Pct}")));
                    }
                });
            }
            catch (Exception ex) { AppLog.Write("Battery learning failed: " + ex.Message); }
        });
    }
    DateTime _learnedAt = DateTime.MinValue;

    // ---- v1.22 (F14, owner 2026-12-02): "charge it tonight" ----------------------------------------------------------
    // Once a day, from the chosen hour (local time), on battery: the awake time left (learned model, BatteryMath.TimeLeft)
    // is compared with how long the keyboard is usually awake in a day (battery-history.csv: one row per awake minute
    // since bridge v1.9.8; the last 7 full days that have rows). Without a learned model: 35 % or less counts as "won't
    // last". A Windows notification + the logo breathes orange for a minute (NOTIFY SHOW, it doesn't wake a dark keyboard).
    DateTime _eveningChecked = DateTime.MinValue;
    double _usualAwakeMin = -1;
    DateTime _usualAwakeAt = DateTime.MinValue;

    void EveningBatteryCheck(BridgeStatus s, int level)
    {
        var now = DateTime.Now;
        if (!_app.EveningBattery || level < 0 || now.Hour < _app.EveningBatteryHour) return;
        string today = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (_app.EveningBatteryTold == today || now - _eveningChecked < TimeSpan.FromMinutes(5) || !BatteryMath.Steady) return;
        _eveningChecked = now;
        if (now - _usualAwakeAt > TimeSpan.FromHours(6)) { _usualAwakeAt = now; _usualAwakeMin = UsualAwakeMinutes(ReadHistory(), now.Date); }
        TimeSpan? left = BatteryMath.TimeLeft(level);
        bool shortDay = left is TimeSpan l && _usualAwakeMin > 0 ? l.TotalMinutes < _usualAwakeMin * 1.1 : level <= 35;
        if (!shortDay) return;
        _app.EveningBatteryTold = today; _app.Save();
        string why = left is TimeSpan lt && _usualAwakeMin > 0
            ? L.F($"About {Span(lt)} of use left ({level}%). You usually use the keyboard for about {Span(TimeSpan.FromMinutes(_usualAwakeMin))} a day.")
            : L.F($"About {level}% left.");
        Notify(L.T("Charge the keyboard tonight"), why + " " + L.T("Charge the keyboard tonight so it lasts through tomorrow."), WinForms.ToolTipIcon.Info);
        _ = _bridge.CommandAsync("NOTIFY SHOW breathe FF8C00 FF3000 1.0 60 100");
    }

    /// <summary>Average awake minutes per day over the last 7 days before <paramref name="today"/> that have rows; -1 = no data.</summary>
    static double UsualAwakeMinutes(List<BhRow> rows, DateTime today)
    {
        var days = rows.Where(r => r.T.Date < today && r.T.Date >= today.AddDays(-7)).GroupBy(r => r.T.Date).Select(g => g.Count()).Where(n => n >= 30).ToList();
        return days.Count == 0 ? -1 : days.Average();
    }
    string _curveLogged = "built-in";

    void Notify(string title, string text, WinForms.ToolTipIcon icon)
    {
        AppLog.Write("Notification: " + title);
        _tray?.ShowBalloonTip(10000, title, text, icon);
    }

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    /// <summary>The app icon with a small round badge at the bottom right: green bolt (charging), green tick (charged),
    /// red "!" (low), amber "!" (high voltage). "" = the plain app icon.</summary>
    /// <summary>v1.18 (user pick: "with the bar under it"): the tray icon is drawn for the tray's size (Services/TrayIconArt):
    /// the C II mark, sharp, and under it a battery bar (green > 50 %, yellow 20-50, red below or when low, the app's cyan
    /// while charging, amber when it stays at a high voltage; full on the cable = a full green bar). No bar when the
    /// option is off, the level is unknown or there is no battery.</summary>
    void SetTrayBadge(string badge, int level = -1)
    {
        if (_tray is null) return;
        var old = _trayBadgeIcon;
        var bar = level < 0 ? TrayIconArt.Bar.None : badge switch
        {
            "high" => TrayIconArt.Bar.Warning, "charging" => TrayIconArt.Bar.Charging, "low" => TrayIconArt.Bar.Red,
            _ => level > 50 ? TrayIconArt.Bar.Green : level >= 20 ? TrayIconArt.Bar.Yellow : TrayIconArt.Bar.Red
        };
        _trayBadgeIcon = TrayIcon(bar, level);
        _tray.Icon = _trayBadgeIcon;
        old?.Dispose();
    }

    /// <summary>The tray icon at the tray's small-icon size.</summary>
    static D.Icon TrayIcon(TrayIconArt.Bar bar, int level)
    {
        int n = Math.Max(16, WinForms.SystemInformation.SmallIconSize.Width);
        using var bmp = TrayIconArt.Draw(n, bar, level);
        var h = bmp.GetHicon();
        var icon = (D.Icon)D.Icon.FromHandle(h).Clone();
        DestroyIcon(h);
        return icon;
    }
}
