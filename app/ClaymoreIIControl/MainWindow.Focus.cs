using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ClaymoreIIControl.Services;
using WinForms = System.Windows.Forms;

namespace ClaymoreIIControl;

/// <summary>v1.9.4 focus timer (Pomodoro, user picked mockup P5 A): the Focus page, the Home card, the tray submenu and
/// the "Focus timer" key job. The timer itself is <see cref="FocusTimer"/>; it ticks here once a second, also while the
/// window is hidden. The bridge draws the F-row (FOCUS command, times out by itself 15 s after the app's last word) and
/// flashes the chosen light at the end of a phase (FLASH). A key with the job "focus:toggle|skip|stop" is counted by
/// the bridge; the counts come back in every FOCUS reply and are acted on here.</summary>
public partial class MainWindow
{
    FocusTimer? _focus;
    readonly DispatcherTimer _focusTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    bool _focusLoading, _focusBridgeOn, _hasFocusKey, _focusBusy;
    int _focusKeyCheck;
    (int T, int S, int P)? _focusCounts;

    Pages.FocusPage FP => FocusPage;

    static readonly (string Tag, string Label)[] FlashLights =
        { ("esc", "Esc key"), ("logo", "ROG logo"), ("bars", "Battery bars"), ("frow", "F-row"), ("all", "Whole keyboard"), ("off", "Off") };

    void InitFocus()
    {
        _focus = new FocusTimer(_app);
        _focusLoading = true;
        Fill(FP.FocusMinBox, 15, 20, 25, 30, 45, 50, 60, 90);
        Fill(FP.ShortMinBox, 3, 5, 10, 15);
        Fill(FP.LongMinBox, 10, 15, 20, 30);
        Fill(FP.LongEveryBox, 2, 3, 4, 5, 6);
        foreach (var box in new[] { FP.FocusFlashBox, FP.NotifyFlashBox })
            foreach (var (tag, label) in FlashLights) box.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
        LoadFocusSettings();
        _focusLoading = false;
        _focusTimer.Tick += async (_, _) => await FocusTick();
        _focusTimer.Start();
        ShowFocus();

        static void Fill(ComboBox box, params int[] values) { foreach (int v in values) box.Items.Add(v.ToString()); }
    }

    void LoadFocusSettings()
    {
        bool was = _focusLoading; _focusLoading = true;
        FP.FocusMinBox.Text = _app.FocusMin.ToString(); FP.ShortMinBox.Text = _app.ShortBreakMin.ToString();
        FP.LongMinBox.Text = _app.LongBreakMin.ToString(); FP.LongEveryBox.Text = _app.LongBreakEvery.ToString();
        FP.FocusAutoNext.IsChecked = _app.FocusAutoNext; FP.FocusFRow.IsChecked = _app.FocusFRow;
        FP.FocusNotify.IsChecked = _app.FocusNotify; FP.FocusLogOn.IsChecked = _app.FocusLog;
        SelectByTag(FP.FocusFlashBox, _app.FocusFlash); SelectByTag(FP.NotifyFlashBox, _app.NotifyFlash);
        _focusLoading = was;
    }

    // ---- once a second -------------------------------------------------------------------------------
    async Task FocusTick()
    {
        if (_focus is null || _focusBusy) return;
        _focusBusy = true;
        try
        {
            string ended = _focus.Tick();
            if (ended.Length > 0) PhaseEnded(ended);
            await FocusBridge();
            ShowFocus();
        }
        finally { _focusBusy = false; }
    }

    /// <summary>Tells the bridge what to draw (or to stop drawing) and reads the key-job counts from its reply.</summary>
    async Task FocusBridge()
    {
        if (_focus is null) return;
        // a key with the job "Focus timer" is looked for every 30 s (profiles and macro sets change the keys)
        if (_focusKeyCheck-- <= 0)
        {
            _focusKeyCheck = 30;
            try { _hasFocusKey = KeysIni().Entries("keys").Any(kv => kv.Value.TrimStart().StartsWith("focus:", StringComparison.OrdinalIgnoreCase)); } catch { }
        }
        string? cmd = null;
        if (_focus.Active && _app.FocusFRow)
        {
            cmd = string.Create(CultureInfo.InvariantCulture,
                $"FOCUS {_focus.Phase} {_focus.LeftSeconds:0.0} {_focus.TotalSeconds:0} {(_focus.Paused ? 1 : 0)}");
            _focusBridgeOn = true;
        }
        else if (_focusBridgeOn) { cmd = "FOCUS OFF"; _focusBridgeOn = false; }
        else if (_hasFocusKey) cmd = "FOCUS POLL";
        if (cmd is null) return;
        string? reply = await _bridge.CommandAsync(cmd);
        if (reply is null || !reply.StartsWith("FOCUS ")) return;
        int Num(string k) { int i = reply.IndexOf(k + "="); return i < 0 ? 0 : int.TryParse(new string(reply[(i + k.Length + 1)..].TakeWhile(char.IsDigit).ToArray()), out int n) ? n : 0; }
        var now = (Num("toggles"), Num("skips"), Num("stops"));
        if (_focusCounts is { } was && now.Item1 >= was.T && now.Item2 >= was.S && now.Item3 >= was.P)
        {
            // more than one press between two polls counts once (a double press shouldn't start and pause at once)
            if (now.Item3 > was.P) FocusStop();
            else if (now.Item2 > was.S) FocusSkip();
            else if (now.Item1 > was.T) FocusToggle();
        }
        _focusCounts = now;                 // first reply (or a restarted bridge): only the baseline
    }

    void PhaseEnded(string ended)
    {
        string next = _focus!.Phase switch { "long" => "a long break", "break" => "a short break", _ => "the next focus session" };
        if (_app.FocusFlash != "off")
            _ = _bridge.CommandAsync($"FLASH {_app.FocusFlash} {PhaseColor(ended)}");
        if (_app.FocusNotify)
            Notify(ended == "focus" ? "Focus session done" : "Break over",
                ended == "focus" ? $"Time for {next}." + (_app.FocusAutoNext ? "" : " Start it when you're ready.")
                                 : "Back to focus." + (_app.FocusAutoNext ? "" : " Start when you're ready."),
                WinForms.ToolTipIcon.Info);
        if (ended == "focus" && _page == "Focus") ShowFocusLog();
    }

    static string PhaseColor(string phase) => phase switch { "focus" => "FF1818", "long" => "185AFF", _ => "18DC3C" };

    // ---- start / pause / skip / stop (page, Home card, tray, key job) ------------------------------------
    internal void FocusToggle() { if (_focus is null) return; _focus.Toggle(); _ = FocusNow(); }
    internal void FocusSkip() { if (_focus is null || !_focus.Active) return; _focus.Skip(); _ = FocusNow(); if (_page == "Focus") ShowFocusLog(); }
    internal void FocusStop() { if (_focus is null || !_focus.Active) return; _focus.Stop(); _ = FocusNow(); if (_page == "Focus") ShowFocusLog(); }

    async Task FocusNow()
    {
        ShowFocus();
        if (_focusBusy) return;
        _focusBusy = true;
        try { await FocusBridge(); } finally { _focusBusy = false; }
    }

    string FocusPhaseLabel => _focus is null || !_focus.Active ? "Ready" : _focus.Phase switch
    {
        "focus" => "Focus", "long" => "Long break", _ => "Short break"
    } + (_focus.Paused ? " · paused" : "");

    void ShowFocus()
    {
        if (_focus is null) return;
        double left = _focus.Active ? _focus.LeftSeconds : Math.Clamp(_app.FocusMin, 1, 180) * 60;
        int sec = (int)Math.Ceiling(left);
        string time = $"{sec / 60:00}:{sec % 60:00}";
        string session = $"session {_focus.Session} of {Math.Max(1, _app.LongBreakEvery)}";
        string phase = !_focus.Active ? "Press Start to begin a focus session"
            : FocusPhaseLabel + (_focus.Paused ? "" : $" · ends {_focus.EndsAt:HH:mm}");
        string start = !_focus.Active ? "Start" : _focus.Paused ? "Resume" : "Pause";
        if (IsVisible && _page == "Focus")
        {
            FP.FocusTime.Text = time; FP.FocusSession.Text = session; FP.FocusPhaseText.Text = phase;
            FP.FocusStartBtn.Content = start;
            FP.FocusSkipBtn.IsEnabled = FP.FocusStopBtn.IsEnabled = _focus.Active;
        }
        if (IsVisible && _page == "Home" && _homeCards.Any(c => c.Id == "focus"))
        {
            HP.HomeFocusTime.Text = time; HP.HomeFocusSession.Text = session; HP.HomeFocusPhase.Text = phase;
            HP.HomeFocusStart.Content = start;
        }
    }

    // ---- settings --------------------------------------------------------------------------------------
    internal void FocusNum_Changed(object sender)
    {
        if (_focusLoading || sender is not ComboBox box) return;
        string text = box.SelectedItem as string ?? box.Text;
        if (!int.TryParse(text.Trim(), out int v)) { LoadFocusSettings(); return; }
        switch (box.Tag as string)
        {
            case "focus": _app.FocusMin = Math.Clamp(v, 1, 180); break;
            case "short": _app.ShortBreakMin = Math.Clamp(v, 1, 60); break;
            case "long": _app.LongBreakMin = Math.Clamp(v, 1, 120); break;
            case "every": _app.LongBreakEvery = Math.Clamp(v, 1, 12); break;
        }
        _app.Save();
        ShowFocus();
    }

    internal void FocusSwitch_Click(object sender)
    {
        if (_focusLoading || sender is not CheckBox cb) return;
        bool on = cb.IsChecked == true;
        switch (cb.Tag as string)
        {
            case "auto": _app.FocusAutoNext = on; break;
            case "frow": _app.FocusFRow = on; break;
            case "notify": _app.FocusNotify = on; break;
            case "log": _app.FocusLog = on; break;
        }
        _app.Save();
        _ = FocusNow();
    }

    internal void FlashLight_Changed(object sender)
    {
        if (_focusLoading || sender is not ComboBox { SelectedItem: ComboBoxItem { Tag: string tag } } box) return;
        if (box.Tag as string == "notify") _app.NotifyFlash = tag; else _app.FocusFlash = tag;
        _app.Save();
    }

    internal void FocusTryFlash()
    {
        if (_app.FocusFlash == "off") { FP.FocusPhaseText.Text = "The flash is off"; return; }
        _ = _bridge.CommandAsync($"FLASH {_app.FocusFlash} {PhaseColor("focus")}");
    }

    internal void FocusDefaults()
    {
        var d = new AppSettings();
        _app.FocusMin = d.FocusMin; _app.ShortBreakMin = d.ShortBreakMin; _app.LongBreakMin = d.LongBreakMin;
        _app.LongBreakEvery = d.LongBreakEvery; _app.FocusAutoNext = d.FocusAutoNext; _app.FocusFRow = d.FocusFRow;
        _app.FocusNotify = d.FocusNotify; _app.FocusLog = d.FocusLog; _app.FocusFlash = d.FocusFlash; _app.NotifyFlash = d.NotifyFlash;
        _app.Save();
        LoadFocusSettings();
        ShowFocus();
    }

    // ---- the log ------------------------------------------------------------------------------------------
    internal void FocusOpenLog()
    {
        if (!File.Exists(FocusTimer.LogPath)) { FP.FocusWeekTotal.Text = "No sessions logged yet"; return; }
        Process.Start(new ProcessStartInfo(FocusTimer.LogPath) { UseShellExecute = true });
    }

    internal void FocusClearLog()
    {
        if (!File.Exists(FocusTimer.LogPath)) return;
        if (Dialog.Choose(this, "Clear the focus log?", "All logged focus sessions are deleted from this PC. This can't be undone.", "Clear", "Keep") != true) return;
        try { File.Delete(FocusTimer.LogPath); } catch (Exception ex) { FP.FocusWeekTotal.Text = "Couldn't clear: " + ex.Message; return; }
        ShowFocusLog();
    }

    /// <summary>This week's minutes per day as bars (Monday first), today's total and the last sessions.</summary>
    void ShowFocusLog()
    {
        var log = FocusTimer.ReadLog();
        var today = DateTime.Today;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var todays = log.Where(e => e.Start.Date == today).ToList();
        FP.FocusToday.Text = todays.Count == 0 ? "No focus sessions today yet"
            : $"Today: {todays.Count(e => e.Result == "finished")} finished · {todays.Sum(e => e.Real)} min of focus";

        var grid = FP.FocusWeek;
        grid.Children.Clear(); grid.ColumnDefinitions.Clear();
        int[] mins = new int[7];
        foreach (var e in log) { int d = (e.Start.Date - monday).Days; if (d is >= 0 and < 7) mins[d] += e.Real; }
        int max = Math.Max(30, mins.Max());
        var accent = (Brush)FindResource("AccentBrush");
        var hint = (Brush)FP.FocusWeekTotal.Foreground;
        for (int d = 0; d < 7; d++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var col = new DockPanel { Margin = new Thickness(4, 0, 4, 0) };
            var label = new TextBlock
            {
                Text = monday.AddDays(d).ToString("ddd", CultureInfo.CurrentCulture), FontSize = 11, Foreground = hint,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            DockPanel.SetDock(label, Dock.Bottom);
            col.Children.Add(label);
            var bar = new Border
            {
                Background = accent, CornerRadius = new CornerRadius(3), VerticalAlignment = VerticalAlignment.Bottom,
                Height = Math.Max(mins[d] > 0 ? 3 : 1, 70.0 * mins[d] / max), Opacity = mins[d] > 0 ? 1 : 0.3,
                ToolTip = $"{monday.AddDays(d):dddd}: {mins[d]} min"
            };
            col.Children.Add(bar);
            Grid.SetColumn(col, d);
            grid.Children.Add(col);
        }
        int week = mins.Sum();
        FP.FocusWeekTotal.Text = $"This week: {week / 60} h {week % 60} min of focus";

        FP.FocusRecent.Children.Clear();
        foreach (var e in log.OrderByDescending(e => e.Start).Take(5))
            FP.FocusRecent.Children.Add(new TextBlock
            {
                Text = $"{e.Start:ddd d MMM HH:mm}  ·  {e.Real} of {e.Planned} min  ·  {e.Result}",
                Foreground = e.Result == "finished" ? (Brush)FindResource("TextFillColorPrimaryBrush") : hint, Margin = new Thickness(0, 1, 0, 1)
            });
        if (FP.FocusRecent.Children.Count == 0)
            FP.FocusRecent.Children.Add(new TextBlock { Text = _app.FocusLog ? "None yet" : "The log is off", Foreground = hint });
        ShowFocus();
    }

    // ---- tray ---------------------------------------------------------------------------------------------
    WinForms.ToolStripMenuItem FocusTrayMenu()
    {
        var f = _focus;
        string title = f is null || !f.Active ? "Focus timer"
            : $"Focus timer ({FocusPhaseLabel.ToLowerInvariant()}, {(int)Math.Ceiling(f.LeftSeconds / 60)} min left)";
        var m = new WinForms.ToolStripMenuItem(title);
        string start = f is null || !f.Active ? "Start a focus session" : f.Paused ? "Resume" : "Pause";
        m.DropDownItems.Add(new WinForms.ToolStripMenuItem(start, null, (_, _) => Dispatcher.Invoke(FocusToggle)));
        m.DropDownItems.Add(new WinForms.ToolStripMenuItem("Skip to the next", null, (_, _) => Dispatcher.Invoke(FocusSkip)) { Enabled = f?.Active == true });
        m.DropDownItems.Add(new WinForms.ToolStripMenuItem("Stop", null, (_, _) => Dispatcher.Invoke(FocusStop)) { Enabled = f?.Active == true });
        m.DropDownItems.Add(new WinForms.ToolStripSeparator());
        m.DropDownItems.Add(new WinForms.ToolStripMenuItem("Open the Focus page", null, (_, _) => Dispatcher.Invoke(() => { ShowFromTray(); Select("Focus"); })));
        return m;
    }
}
