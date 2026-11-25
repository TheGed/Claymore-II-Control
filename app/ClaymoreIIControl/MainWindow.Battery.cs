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
/// charged / low / high voltage. All three can be switched off (Settings › Battery care). While the window is hidden
/// a 30 s timer asks the bridge; while it is open RefreshStatus calls <see cref="BatteryWatch"/>.
/// The low level comes from the voltage reading (12 01 [12..13], verified as the voltage in v1.9.5; ASUS C11P1707, 4.35 V full).</summary>
public partial class MainWindow
{
    // v1.9.3: the "unplug" level the user picked (Device › Battery); v1.9.5: judged by the keyboard's own % (see BatteryWatch).
    DateTime _fullSince = DateTime.MaxValue;
    const int HighMv = 4410;      // while charging: above the 4.35 V end voltage +-1 % (C11P1707, v1.9.5)
    const int LowPct = 20;
    static readonly int[] LowSteps = { 20, 15, 10, 5 };    // v1.9.8 (user): one warning at each, never twice in a discharge

    readonly DispatcherTimer _batteryTimer = new() { Interval = TimeSpan.FromSeconds(30) };
    bool _fullTold, _highTold;
    int _lowToldAt = int.MaxValue;     // lowest step already warned about in this discharge (MaxValue = none yet)
    int _lowLevel = int.MaxValue;      // the steady level of this discharge: only goes down until the keyboard charges
    DateTime _highSince = DateTime.MaxValue;
    string _trayBadge = "?";
    D.Icon? _trayBaseIcon, _trayBadgeIcon;

    void InitBatteryWatch()
    {
        _batteryTimer.Tick += async (_, _) =>
        {
            if (IsVisible && WindowState != WindowState.Minimized) return;       // RefreshStatus does it then
            BatteryWatch(await _bridge.StatusAsync());
        };
        _batteryTimer.Start();
        if (_app.UnplugAt < 0) _app.UnplugAt = _app.ChargeNotify ? 90 : 0;      // v1.9.3: from the v1.9.2 switch
        _app.LowNotify ??= _app.ChargeNotify;
        (_app.UnplugAt switch { 80 => Unplug80, 100 => Unplug100, 0 => Unplug0, _ => Unplug90 }).IsChecked = true;
        BatLowNotify.IsChecked = _app.LowNotify;
        VoltageWarn.IsChecked = _app.VoltageWarn;
        TrayBatteryIcon.IsChecked = _app.TrayBatteryIcon;
    }

    internal void BatteryCare_Click(object sender, RoutedEventArgs e)
    {
        _app.LowNotify = BatLowNotify.IsChecked == true;
        _app.VoltageWarn = VoltageWarn.IsChecked == true;
        _app.TrayBatteryIcon = TrayBatteryIcon.IsChecked == true;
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
        bool full = onCable && (!charging || reached);
        int level = known ? Level(s) : -1;
        bool low = false;                   // v1.9.8: set below from the steady level only
        bool highNow = charging && s.Mv >= HighMv;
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
                Notify("Charging voltage is high", $"The battery reads {s.Mv / 1000.0:0.00} V while charging (normal: up to 4.35 V). Unplug the USB cable. If the keyboard's back looks swollen, stop using it.", WinForms.ToolTipIcon.Warning);
            }
            else if (_app.UnplugAt > 0 && full && !_fullTold)
            {
                _fullTold = true;
                Notify(_app.UnplugAt == 100 || !charging ? "Keyboard charged" : $"Keyboard at about {_app.UnplugAt}%", "Unplug the USB cable: staying on the charger all the time wears out the battery." +
                       (s.DonglePresent ? " The keyboard keeps working on the dongle." : ""), WinForms.ToolTipIcon.Info);
            }
            else if (_app.LowNotify == true && low && LowSteps.Where(t => lowLevel <= t).DefaultIfEmpty(int.MaxValue).Min() is int step
                     && step < _lowToldAt)
            {
                _lowToldAt = step;
                Notify(step <= 5 ? "Keyboard battery almost empty" : "Keyboard battery low",
                       $"About {Math.Max(lowLevel, 0)}% left (estimated from the voltage). Connect the USB cable to charge.", WinForms.ToolTipIcon.Warning);
            }
        }

        // tray icon badge + tooltip
        string badge = !_app.TrayBatteryIcon || !known ? "" : high ? "high" : charging && !full ? "charging" : full ? "full" : low ? "low" : "";
        if (_tray is not null)
        {
            string tip = "Claymore II Control";
            string st = BatteryMath.State(s);       // v1.9.5: same words as the app ("charging", "charged · on the cable", …)
            if (known) tip += $" · {BatteryMath.ShownText(s)}" + (st.Length > 0 ? " · " + char.ToLowerInvariant(st[0]) + st[1..] : "");
            if (s.NoBattery && s.Reachable && s.Connected) tip += " · no battery · USB power";
            if (s.Audio) tip += " · reacting to sound";      // v1.9.4: the sound meter effect is on
            _tray.Text = tip.Length > 63 ? tip[..63] : tip;
            // v1.9.8 (user decision 2026-11-24): a ring round the icon filled to the battery % (green > 50, yellow 20-50,
            // red < 20) on battery and while charging; none when charged on the cable / no battery / the option is off
            int ring = !_app.TrayBatteryIcon || !known || s.NoBattery || full || level < 0 ? -1 : Math.Clamp(level, 0, 100);
            string key = badge + "|" + (ring < 0 ? -1 : (ring + 2) / 5 * 5);
            if (key != _trayBadge) { _trayBadge = key; SetTrayBadge(badge, ring < 0 ? -1 : (ring + 2) / 5 * 5); }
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
    string _curveLogged = "built-in";

    void Notify(string title, string text, WinForms.ToolTipIcon icon)
    {
        AppLog.Write("Notification: " + title);
        _tray?.ShowBalloonTip(10000, title, text, icon);
    }

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    /// <summary>The app icon with a small round badge at the bottom right: green bolt (charging), green tick (charged),
    /// red "!" (low), amber "!" (high voltage). "" = the plain app icon.</summary>
    void SetTrayBadge(string badge, int ring = -1)
    {
        if (_tray is null) return;
        _trayBaseIcon ??= _tray.Icon;
        var old = _trayBadgeIcon;
        if ((badge.Length == 0 && ring < 0) || _trayBaseIcon is null) { _tray.Icon = _trayBaseIcon; _trayBadgeIcon = null; }
        else
        {
            int n = Math.Max(16, WinForms.SystemInformation.SmallIconSize.Width);
            using var bmp = new D.Bitmap(n, n);
            using (var g = D.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = D.Drawing2D.SmoothingMode.AntiAlias;
                if (ring < 0) g.DrawIcon(new D.Icon(_trayBaseIcon, n, n), new D.Rectangle(0, 0, n, n));
                else
                {
                    // the icon a little smaller inside a battery ring (grey track + coloured arc from the top, clockwise)
                    float th = Math.Max(2f, n / 8f), inset = th + 1;
                    using (var small = new D.Icon(_trayBaseIcon, n, n))
                        g.DrawIcon(small, new D.Rectangle((int)inset, (int)inset, (int)(n - 2 * inset), (int)(n - 2 * inset)));
                    var rect = new D.RectangleF(th / 2, th / 2, n - th, n - th);
                    using (var track = new D.Pen(D.Color.FromArgb(110, 128, 128, 128), th)) g.DrawEllipse(track, rect);
                    var col = ring > 50 ? D.Color.FromArgb(0x22, 0xC5, 0x5E) : ring >= 20 ? D.Color.FromArgb(0xEA, 0xB3, 0x08) : D.Color.FromArgb(0xEF, 0x44, 0x44);
                    using var arc = new D.Pen(col, th) { StartCap = D.Drawing2D.LineCap.Round, EndCap = D.Drawing2D.LineCap.Round };
                    if (ring > 0) g.DrawArc(arc, rect, -90, Math.Max(8, 360f * ring / 100));
                }
                if (badge.Length > 0)
                {
                float d = n * 0.62f, x = n - d, y = n - d;
                var fill = badge switch { "low" => D.Color.FromArgb(0xE5, 0x39, 0x35), "high" => D.Color.FromArgb(0xF5, 0x9E, 0x0B), _ => D.Color.FromArgb(0x22, 0xA5, 0x4B) };
                using (var edge = new D.SolidBrush(D.Color.FromArgb(0x1E, 0x1E, 0x1E))) g.FillEllipse(edge, x - 1, y - 1, d + 2, d + 2);
                using (var b = new D.SolidBrush(fill)) g.FillEllipse(b, x, y, d, d);
                using var ink = new D.SolidBrush(D.Color.White);
                using var pen = new D.Pen(D.Color.White, Math.Max(1.5f, d / 6)) { StartCap = D.Drawing2D.LineCap.Round, EndCap = D.Drawing2D.LineCap.Round };
                float cx = x + d / 2, cy = y + d / 2, r = d / 2;
                switch (badge)
                {
                    case "charging":      // lightning bolt
                        g.FillPolygon(ink, new[]
                        {
                            new D.PointF(cx + r * 0.15f, cy - r * 0.75f), new D.PointF(cx - r * 0.45f, cy + r * 0.10f),
                            new D.PointF(cx - r * 0.02f, cy + r * 0.10f), new D.PointF(cx - r * 0.15f, cy + r * 0.75f),
                            new D.PointF(cx + r * 0.45f, cy - r * 0.10f), new D.PointF(cx + r * 0.02f, cy - r * 0.10f)
                        });
                        break;
                    case "full":          // tick
                        g.DrawLines(pen, new[] { new D.PointF(cx - r * 0.45f, cy), new D.PointF(cx - r * 0.1f, cy + r * 0.38f), new D.PointF(cx + r * 0.45f, cy - r * 0.38f) });
                        break;
                    default:              // "!"
                        g.DrawLine(pen, cx, cy - r * 0.5f, cx, cy + r * 0.1f);
                        g.FillEllipse(ink, cx - pen.Width / 2, cy + r * 0.32f, pen.Width, pen.Width);
                        break;
                }
                }
            }
            var h = bmp.GetHicon();
            _trayBadgeIcon = (D.Icon)D.Icon.FromHandle(h).Clone();
            DestroyIcon(h);
            _tray.Icon = _trayBadgeIcon;
        }
        old?.Dispose();
    }
}
