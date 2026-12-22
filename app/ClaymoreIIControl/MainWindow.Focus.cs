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
/// the "Focus Timer" key job. The timer itself is <see cref="FocusTimer"/>; it ticks here once a second, also while the
/// window is hidden. The bridge draws the F-row (FOCUS command, times out by itself 15 s after the app's last word) and
/// flashes the chosen light at the end of a phase (FLASH). A key with the job "focus:toggle|skip|stop" is counted by
/// the bridge; the counts come back in every FOCUS reply and are acted on here.</summary>
public partial class MainWindow
{
    FocusTimer? _focus;
    readonly DispatcherTimer _focusTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    bool _focusLoading, _focusBridgeOn, _focusBusy;
    int[]? _focusCounts;

    /// <summary>The "Focus Timer" key jobs (Macros &amp; wheel and the Focus page's "Timer Keys"); tags = focus:&lt;job&gt;.</summary>
    static readonly (string Job, string Label)[] FocusJobs =
    {
        ("toggle", L.T("Start / pause")), ("skip", L.T("Skip to the next")), ("break", L.T("Short break now")),
        ("long", L.T("Long break now")), ("focus", L.T("Focus session now")), ("mode", L.T("Focus mode on / off")), ("stop", L.T("Focus mode off")),
    };
    static string FocusJobLabel(string job) => FocusJobs.FirstOrDefault(j => j.Job == job.Trim().ToLowerInvariant()).Label ?? L.T("Start / pause");

    /// <summary>Keys offered on the Focus page (M1 / M2 suggested: without a macro they do nothing, so nothing is lost).</summary>
    static readonly string[] FocusKeyChoices = { "M1", "M2", "M3", "M4", "Pause", "ScrollLock", "Insert" };
    static readonly (string Job, string Key)[] FocusSuggested = { ("toggle", "M1"), ("skip", "M2"), ("mode", "M1+M2") };

    Pages.FocusPage FP => FocusPage;

    static readonly (string Tag, string Label)[] FlashLights =
        { ("esc", L.T("Esc key")), ("logo", L.T("Keyboard logo")), ("bars", L.T("Light bars")), ("frow", L.T("F-row")), ("all", L.T("Whole keyboard")), ("off", L.T("Off")) };

    void InitFocus()
    {
        _focus = new FocusTimer(_app);
        _focusLoading = true;
        Fill(FP.FocusMinBox, 15, 20, 25, 30, 45, 50, 60, 90);
        Fill(FP.ShortMinBox, 3, 5, 10, 15);
        Fill(FP.LongMinBox, 10, 15, 20, 30);
        Fill(FP.LongEveryBox, 2, 3, 4, 5, 6);
        foreach (var box in new[] { FP.FocusFlashBox })
            foreach (var (tag, label) in FlashLights) box.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
        DefaultFocusKeys();
        if (ExtraOn("focus") && _app.FocusNotify) FocusNotification.WarmUp();   // v2.0.1: slow first time, off the window's thread
        LoadFocusSettings();
        LoadFocusExtras();
        _focusLoading = false;
        _focusTimer.Tick += async (_, _) => await FocusTick();
        StartFocusKeyWatch();
        FocusTimerSync();
        _ = FocusNow();                   // first FOCUS POLL = the baseline of the key-job counts
        InitLock();                       // v1.9.8 Lock me in
        ShowFocus();

        static void Fill(ComboBox box, params int[] values) { foreach (int v in values) box.Items.Add(v.ToString()); }
    }

    void LoadFocusSettings()
    {
        bool was = _focusLoading; _focusLoading = true;
        FP.FocusMinBox.Text = _app.FocusMin.ToString(); FP.ShortMinBox.Text = _app.ShortBreakMin.ToString();
        FP.LongMinBox.Text = _app.LongBreakMin.ToString(); FP.LongEveryBox.Text = _app.LongBreakEvery.ToString();
        SelectByTag(FP.FocusAutoBox, _app.AutoMode); SelectByTag(FP.FocusWaitBox, Math.Clamp(_app.FocusAutoWait, 0, 120).ToString());
        FP.FocusWaitRow.Visibility = _app.AutoMode == "off" ? Visibility.Collapsed : Visibility.Visible;
        FP.FocusFRow.IsChecked = _app.FocusFRow;
        FP.FocusNotify.IsChecked = _app.FocusNotify; FP.FocusLogOn.IsChecked = _app.FocusLog;
        SelectByTag(FP.FocusFlashBox, _app.FocusFlash);
        _focusLoading = was;
    }

    /// <summary>v1.9.16 (review O1): the 1 s tick runs only while focus mode is on. Off, nothing runs: a focus key job
    /// wakes the app through the bridge's named event (StartFocusKeyWatch) and the counts are read once.</summary>
    void FocusTimerSync()
    {
        bool want = _focus is { Active: true } && ExtraOn("focus");
        if (want && !_focusTimer.IsEnabled) _focusTimer.Start();
        else if (!want && _focusTimer.IsEnabled) _focusTimer.Stop();
        if (_lockReady) LockSync();
    }

    bool _focusKeyWatch;
    volatile bool _focusKeyPending;
    void StartFocusKeyWatch()
    {
        if (_focusKeyWatch) return;
        // v1.10 (D1): the bridge pushes EVENT FOCUSKEY over the control pipe (was a named event + a thread)
        _focusKeyWatch = true;
        _bridge.FocusKeyPushed += () => Dispatcher.BeginInvoke(async () =>
        {
            if (!ExtraOn("focus")) return;          // D5: Focus switched off in Settings › Extras
            _focusKeyPending = true;
            if (_focusBusy) return;                 // the running FocusNow reads again when it ends
            await FocusNow();
        });
    }

    // ---- once a second (only while focus mode is on) ---------------------------------------------------
    async Task FocusTick()
    {
        if (_focus is null || _focusBusy) return;
        _focusBusy = true;
        try
        {
            double before = _focus.Active && !_focus.Paused && !_focus.Ready ? _focus.LeftSeconds : -1;
            string ended = _focus.Tick();
            if (ended.Length > 0) PhaseEnded(ended);
            else if (before > 60 && _focus.LeftSeconds <= 60 && !_focus.Paused) FocusSounds.Play(_app.FocusSoundWarn, _app.FocusVolume);
            await FocusBridge();
            if (_focusKeyPending || FocusBridgeStale()) await FocusBridge();   // v1.25: changed while we were asking
            ShowFocus();
            FocusToast(false);
        }
        finally { _focusBusy = false; }
    }

    /// <summary>v1.25: the bridge still draws the F-row although focus mode is off (or the other way round).</summary>
    bool FocusBridgeStale() => _focus is not null && _focusBridgeOn != (_focus.Active && _app.FocusFRow);

    /// <summary>Tells the bridge what to draw (or to stop drawing) and reads the key-job counts from its reply.</summary>
    async Task FocusBridge()
    {
        if (_focus is null) return;
        string? cmd = null;
        if (_focus.Active && _app.FocusFRow)
        {
            cmd = string.Create(CultureInfo.InvariantCulture,
                $"FOCUS {_focus.Phase} {_focus.LeftSeconds:0.0} {_focus.TotalSeconds:0} {(_focus.Ready ? 2 : _focus.Paused ? 1 : 0)} {Dim(PhaseColor(_focus.Phase))} {SpentArg()}");
            _focusBridgeOn = true;
        }
        else if (_focusBridgeOn) { cmd = "FOCUS OFF"; _focusBridgeOn = false; }
        // v1.9.8: always poll the focus-key counts - the app's loaded macro set can be another one than the keyboard's
        // (the hidden window doesn't follow profile switches), so "does a key have a focus job" can't be judged here.
        // AWAKE = focus mode is on with the F-row off: the bridge still keeps the keyboard from sleeping.
        else cmd = _focus.Active ? "FOCUS AWAKE" : "FOCUS POLL";
        bool fromKey = _focusKeyPending; _focusKeyPending = false;
        string? reply = await _bridge.CommandAsync(cmd);
        if (reply is null || !reply.StartsWith("FOCUS ")) return;
        int Num(string k) { int i = reply.IndexOf(k + "="); return i < 0 ? 0 : int.TryParse(new string(reply[(i + k.Length + 1)..].TakeWhile(char.IsDigit).ToArray()), out int n) ? n : 0; }
        // same order as the bridge's FOCUS_JOBS: toggle, skip, stop (= focus mode off), break, long, focus, mode
        int[] now = { Num("toggles"), Num("skips"), Num("stops"), Num("breaks"), Num("longs"), Num("focuses"), Num("modes") };
        // v1.9.16: woken by a key but the counts went down = the bridge restarted since the last read: count from 0
        if (fromKey && _focusCounts is { } old && !now.Zip(old).All(p => p.First >= p.Second)) _focusCounts = new int[now.Length];
        if (_focusCounts is { } was && now.Zip(was).All(p => p.First >= p.Second))
        {
            // several presses between two polls count once, the strongest job wins (off > on/off > start a phase > skip > toggle)
            bool Pressed(int i) => now[i] > was[i];
            if (Pressed(2)) FocusStop();
            else if (Pressed(6)) FocusMode(!_focus.Active);
            else if (Pressed(4)) FocusStartNow("long");
            else if (Pressed(3)) FocusStartNow("break");
            else if (Pressed(5)) FocusStartNow("focus");
            else if (Pressed(1)) FocusSkip();
            else if (Pressed(0)) FocusToggle();
        }
        _focusCounts = now;                 // first reply (or a restarted bridge): only the baseline
    }

    void PhaseEnded(string ended)
    {
        string next = _focus!.Phase switch { "long" => L.T("a long break"), "break" => L.T("a short break"), _ => L.T("the next focus session") };
        if (_app.FocusFlash != "off")
            _ = _bridge.CommandAsync($"FLASH {_app.FocusFlash} {PhaseColor(ended)}");
        FocusSounds.Play(ended == "focus" ? _app.FocusSoundEnd : _app.FocusSoundBreak, _app.FocusVolume);
        if (_app.FocusNotify)
        {
            string title = ended == "focus" ? L.T("Focus session done") : L.T("Break over");
            string? wait = _focus.AutoStartIn >= 0 ? L.F($" Starts in {Math.Ceiling(_focus.AutoStartIn):0} s.") : _focus.Started ? "" : null;
            string body = ended == "focus" ? L.F($"Time for {next}.") + (wait ?? L.T(" Press Start when you're ready."))
                                           : L.T("Back to focus.") + (wait ?? L.T(" Start when you're ready."));
            if (!FocusToast(true, title, body)) Notify(title, body, WinForms.ToolTipIcon.Info);     // no notification centre: a tray balloon
        }
        if (ended == "focus" && _page == "Focus") ShowFocusLog();
    }

    /// <summary>v1.9.5: the focus notification (Services/FocusNotification): quiet in the notification centre while focus
    /// mode is on, refreshed every 10 s or when something changes; pops up only when a phase ends. Returns false when
    /// Windows' notifications can't be used (then the caller shows a tray balloon).</summary>
    bool FocusToast(bool popUp, string? title = null, string? body = null)
    {
        if (_focus is null) return false;
        if (!_focus.Active || !_app.FocusNotify) { FocusNotification.Hide(); _toastKey = ""; return true; }
        int sec = (int)Math.Ceiling(_focus.LeftSeconds);
        string start = _focus.Ready ? L.T("Start") : _focus.Paused ? L.T("Resume") : L.T("Pause");
        string key = $"{_focus.Phase}|{start}|{_focus.Session}";
        bool due = popUp || key != _toastKey || (DateTime.UtcNow - _toastAt).TotalSeconds >= 10;
        string phase = _focus.Phase switch { "focus" => L.T("Focus"), "long" => L.T("Long break"), _ => L.T("Short break") };
        title ??= _focus.Ready ? L.F($"Focus timer · {phase.ToLowerInvariant()} ready") : _focus.Paused ? L.F($"{phase} · paused") : phase;
        body ??= _focus.AutoStartIn >= 0 ? L.F($"Starts automatically in {Math.Ceiling(_focus.AutoStartIn):0} s.")
               : _focus.Ready ? L.T("When you're ready, select Start or press your assigned key.")
                              : L.F($"Session {_focus.Session} of {Math.Max(1, _app.LongBreakEvery)}") + (_focus.Paused ? "" : L.F($" · ends at {_focus.EndsAt:HH:mm}"));
        double done = _focus.TotalSeconds > 0 ? 1 - _focus.LeftSeconds / _focus.TotalSeconds : 0;
        // v1.9.8: every second the time + bar change in place; every 10 s (and on a change) it is still replaced, so it
        // stays the newest in the notification centre (user, I17: keep that)
        if (!due) { FocusNotification.Update(title, body, phase, _focus.Ready ? 0 : done, L.F($"{sec / 60:00}:{sec % 60:00} left")); return true; }
        _toastKey = key; _toastAt = DateTime.UtcNow;
        bool shown = FocusNotification.Show(title, body, phase, _focus.Ready ? 0 : done, L.F($"{sec / 60:00}:{sec % 60:00} left"), start, popUp);
        if (!shown) _toastKey = "";               // v2.0.1: not ready yet (warming up in the background): try again next second
        return shown;
    }
    string _toastKey = "";
    DateTime _toastAt;

    /// <summary>A colour at the F-row brightness (Focus page › F-row brightness).</summary>
    string Dim(string hex)
    {
        double k = Math.Clamp(_app.FocusBright, 10, 100) / 100.0;
        var c = FromHex(hex);
        return $"{(byte)(c.R * k):X2}{(byte)(c.G * k):X2}{(byte)(c.B * k):X2}";
    }

    /// <summary>The bridge's used-up-keys argument: RRGGBB or "none" (the normal lighting shows through).</summary>
    string SpentArg() => _app.FocusSpent == "normal" ? "none" : Dim(Hex6(_app.FocusSpent, "000000"));

    /// <summary>The phase colours (Focus page › Colours; user default red / green / blue).</summary>
    string PhaseColor(string phase) => Hex6(phase switch { "focus" => _app.FocusColor, "long" => _app.LongColor, _ => _app.BreakColor },
                                            phase switch { "focus" => "FF1818", "long" => "185AFF", _ => "18DC3C" });
    static string Hex6(string? v, string def) => v is { Length: 6 } && v.All(Uri.IsHexDigit) ? v.ToUpperInvariant() : def;

    // ---- start / pause / skip / stop (page, Home card, tray, key job) ------------------------------------
    internal void FocusToggle() { if (_focus is null || !ExtraOn("focus")) return; _focus.Toggle(); _ = FocusNow(); FocusToast(false); }
    internal void FocusSkip() { if (_focus is null || !_focus.Active) return; _focus.Skip(); _ = FocusNow(); FocusToast(false); if (_page == "Focus") ShowFocusLog(); }
    internal void FocusStop() => FocusMode(false);

    // ---- v1.24 (GPT spec B §9, review R18): one start model on the Focus page -------------------------------------------
    string PickedPhase => (FP.FocusPhasePick.SelectedItem as ComboBoxItem)?.Tag as string ?? "focus";

    /// <summary>Start runs the phase shown in the picker; while a phase runs it pauses / resumes.</summary>
    internal void FocusStartPicked()
    {
        if (_focus is null || !ExtraOn("focus")) return;
        if (!_focus.Active || (_focus.Ready && PickedPhase != _focus.Phase)) FocusStartNow(PickedPhase);
        else FocusToggle();
    }

    /// <summary>v1.24 (spec B §9): "End timer" hands the F-row back (the same as switching focus mode off).</summary>
    internal void FocusEnd() => FocusStop();
    internal void FocusMode_Changed(bool on) { if (!_focusLoading) FocusMode(on); }

    /// <summary>Focus mode on (the F-row shows the timer, ready for Start) or off (normal lighting, timer stopped).</summary>
    internal void FocusMode(bool on)
    {
        if (_focus is null || on == _focus.Active || (on && !ExtraOn("focus"))) { ShowFocus(); return; }
        if (on) _focus.TurnOn(); else _focus.TurnOff();
        _ = FocusNow();
        FocusToast(false);
        if (_page == "Focus") ShowFocusLog();
    }

    async Task FocusNow()
    {
        FocusTimerSync();
        ShowFocus();
        if (_focusBusy) return;
        _focusBusy = true;
        try
        {
            await FocusBridge();
            // a key came in while the first read was on its way, or a key job changed focus mode during it (v1.25, owner:
            // M1 + M2 turned focus mode off in the app but the F-row kept blinking "ready": FocusMode's own FocusNow
            // found us busy and nothing told the bridge FOCUS OFF, and the once-a-second tick only runs while it's on)
            for (int i = 0; i < 3 && (_focusKeyPending || FocusBridgeStale()); i++) await FocusBridge();
        }
        finally { _focusBusy = false; }
        FocusTimerSync();
        ShowFocus();
    }

    string FocusPhaseLabel => _focus is null || !_focus.Active ? L.T("Off") : _focus.Phase switch
    {
        "focus" => L.T("Focus"), "long" => L.T("Long break"), _ => L.T("Short break")
    } + (_focus.Ready ? L.T(" · ready") : _focus.Paused ? L.T(" · paused") : "");

    string _pickerFollowed = "";

    int PhaseMinutes(string phase) => phase switch
    {
        "break" => Math.Clamp(_app.ShortBreakMin, 1, 180), "long" => Math.Clamp(_app.LongBreakMin, 1, 180), _ => Math.Clamp(_app.FocusMin, 1, 180)
    };

    internal void ShowFocus()
    {
        if (_focus is null) return;
        // v2.0.1 (review): when the timer queues the next phase ("Starting in 10 s"), the picker moves to it once; a
        // phase picked by hand after that stays
        if (_focus.Active && _focus.Ready && _focus.Phase != _pickerFollowed)
        {
            _pickerFollowed = _focus.Phase;
            bool was = _focusLoading; _focusLoading = true;
            try { SelectTag(FP.FocusPhasePick, _focus.Phase is "break" or "long" ? _focus.Phase : "focus"); }
            finally { _focusLoading = was; }
        }
        else if (!_focus.Active || !_focus.Ready) _pickerFollowed = "";
        // v2.0.1 (owner): with no phase running, the picker decides the time shown (Short break → 05:00 at once)
        bool idle = !_focus.Active || _focus.Ready;
        string shownPhase = idle && IsVisible && _page == "Focus" ? PickedPhase : _focus.Active ? _focus.Phase : "focus";
        double left = idle && !(_focus.Ready && shownPhase == _focus.Phase) ? PhaseMinutes(shownPhase) * 60 : _focus.LeftSeconds;
        int sec = (int)Math.Ceiling(left);
        string time = $"{sec / 60:00}:{sec % 60:00}";
        string session = L.F($"session {_focus.Session} of {Math.Max(1, _app.LongBreakEvery)}");
        string phase = !_focus.Active ? L.T("Focus timer off · F-row shows your lighting")
            : _focus.Ready ? FocusPhaseLabel + L.T(" · press Start")
            : FocusPhaseLabel + (_focus.Paused ? "" : L.F($" · ends at {_focus.EndsAt:HH:mm}"));
        string start = !_focus.Active || _focus.Ready ? L.T("Start") : _focus.Paused ? L.T("Resume") : L.T("Pause");
        var accent = new SolidColorBrush(FromHex(PhaseColor(shownPhase)));
        _focusLoading = true;
        try
        {
            if (IsVisible && _page == "Focus")
            {
                FP.FocusTime.Text = time; FP.FocusSession.Text = _focus.Active ? session : ""; FP.FocusPhaseText.Text = phase;
                FP.FocusStartBtn.Content = start;
                FP.FocusSkipBtn.IsEnabled = FP.FocusEndBtn.IsEnabled = _focus.Active;
                // the picker shows the phase in use; it can't change while one runs or is paused
                FP.FocusPhasePick.IsEnabled = !_focus.Active || (_focus.Ready && _focus.AutoStartIn <= 0);   // v2.0.3 (review M7): not while "Starting in n s" counts down (that phase starts)
                if (_focus.Active && !_focus.Ready) SelectTag(FP.FocusPhasePick, _focus.Phase is "break" or "long" ? _focus.Phase : "focus");
                FP.FocusPhaseText.Text = !_focus.Active ? L.T("Ready") : _focus.Ready ? (_focus.AutoStartIn > 0 ? L.F($"Starting in {(int)Math.Ceiling(_focus.AutoStartIn)} s") : L.T("Ready"))
                                       : _focus.Paused ? L.T("Paused") : L.F($"In progress · ends at {_focus.EndsAt:HH:mm}");
                FP.FocusModeSwitch.IsChecked = _focus.Active;
                // v2.0.1: the dot always shows the colour of the phase shown (picked or running)
                FP.FocusPhaseDot.Fill = accent;
                FP.FocusPhaseDot.Visibility = Visibility.Visible;
                FP.FocusTime.Opacity = 1;
                FP.FocusTimerBody.Opacity = _focus.Active ? 1 : 0.5;
            }
            if (IsVisible && _page == "Home" && _homeCards.Any(c => c.Id == "focus"))
            {
                bool extra = ExtraOn("focus");
                // v1.24 (spec B §9): one short status next to the time; Start / Pause / Resume, Skip and End timer
                HP.HomeFocusTime.Text = time; HP.HomeFocusSession.Text = _focus.Active ? session : "";
                HP.HomeFocusPhase.Text = !extra ? L.T("Focus timer is off") : !_focus.Active ? L.T("Ready to focus")
                    : _focus.Ready ? FocusPhaseLabel + L.T(" · Ready") : _focus.Paused ? FocusPhaseLabel + L.T(" · Paused") : FocusPhaseLabel + L.F($" · ends at {_focus.EndsAt:HH:mm}");
                HP.HomeFocusPhase.ToolTip = phase;
                HP.HomeFocusStart.Content = start; HP.HomeFocusStart.IsEnabled = HP.HomeFocusMode.IsEnabled = extra;
                HP.HomeFocusSkip.IsEnabled = HP.HomeFocusEnd.IsEnabled = _focus.Active;
                HP.HomeFocusMode.IsChecked = _focus.Active;
                HP.HomeFocusTime.Opacity = 1;
            }
        }
        finally { _focusLoading = false; }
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
        LoadFocusSettings();               // v2.0.6 (review): a number outside the range shows what is used
        _focus?.RefreshReady();
        ShowFocus();
    }

    internal void FocusSwitch_Click(object sender)
    {
        if (_focusLoading || sender is not CheckBox cb) return;
        bool on = cb.IsChecked == true;
        switch (cb.Tag as string)
        {
            case "frow": _app.FocusFRow = on; break;
            case "notify": _app.FocusNotify = on; break;
            case "log": _app.FocusLog = on; break;
        }
        _app.Save();
        _ = FocusNow();
    }

    /// <summary>v1.9.8: Focus page › "Start by itself" (4 choices) and "Wait before it starts".</summary>
    internal void FocusAuto_Changed(object sender)
    {
        if (_focusLoading || sender is not ComboBox { SelectedItem: ComboBoxItem { Tag: string tag } } box) return;
        if (box == FP.FocusAutoBox) { _app.FocusAuto = tag; _app.FocusAutoNext = tag != "off"; }
        else if (int.TryParse(tag, out int s)) _app.FocusAutoWait = s;
        FP.FocusWaitRow.Visibility = _app.AutoMode == "off" ? Visibility.Collapsed : Visibility.Visible;
        _app.Save();
    }

    internal void FlashLight_Changed(object sender)
    {
        if (_focusLoading || sender is not ComboBox { SelectedItem: ComboBoxItem { Tag: string tag } } box) return;
        if (box.Tag as string == "notify") _app.NotifyFlash = tag; else _app.FocusFlash = tag;
        _app.Save();
    }

    internal void FocusTryFlash()
    {
        if (_app.FocusFlash == "off") { FP.FocusPhaseText.Text = L.T("The flash is off"); return; }
        _ = _bridge.CommandAsync($"FLASH {_app.FocusFlash} {PhaseColor("focus")}");
    }

    internal void FocusDefaults()
    {
        var d = new AppSettings();
        _app.FocusMin = d.FocusMin; _app.ShortBreakMin = d.ShortBreakMin; _app.LongBreakMin = d.LongBreakMin;
        _app.LongBreakEvery = d.LongBreakEvery; _app.FocusAutoNext = d.FocusAutoNext; _app.FocusAuto = d.FocusAuto; _app.FocusAutoWait = d.FocusAutoWait; _app.FocusFRow = d.FocusFRow;
        _app.FocusNotify = d.FocusNotify; _app.FocusLog = d.FocusLog; _app.FocusFlash = d.FocusFlash; _app.NotifyFlash = d.NotifyFlash;
        _app.FocusColor = _app.BreakColor = _app.LongColor = null;
        _app.FocusSpent = d.FocusSpent; _app.FocusBright = d.FocusBright; _app.FocusVolume = d.FocusVolume;
        _app.FocusSoundEnd = d.FocusSoundEnd; _app.FocusSoundBreak = d.FocusSoundBreak; _app.FocusSoundWarn = d.FocusSoundWarn;
        ShowFocusColors();
        _app.Save();
        LoadFocusSettings();
        LoadFocusExtras();
        _focus?.RefreshReady();
        ShowFocus();
    }

    // ---- the log ------------------------------------------------------------------------------------------
    internal void FocusOpenLog()
    {
        if (!File.Exists(FocusTimer.LogPath)) { FP.FocusWeekTotal.Text = L.T("No sessions logged yet"); return; }
        Process.Start(new ProcessStartInfo(FocusTimer.LogPath) { UseShellExecute = true });
    }

    internal void FocusClearLog()
    {
        if (!File.Exists(FocusTimer.LogPath)) return;
        if (Dialog.Choose(this, L.T("Clear the focus log?"), L.T("This will delete all logged focus sessions from this PC. This can't be undone."), L.T("Clear"), L.T("Keep")) != true) return;
        try { File.Delete(FocusTimer.LogPath); } catch (Exception ex) { FP.FocusWeekTotal.Text = L.T("Couldn't clear: ") + ex.Message; return; }
        ShowFocusLog();
    }

    /// <summary>This week's minutes per day as bars (Monday first), today's total and the last sessions.</summary>
    void ShowFocusLog()
    {
        BuildFocusKeys();
        ShowFocusColors();
        FP.FocusKeysHint.Text = FocusKeysHint();
        var log = FocusTimer.ReadLog();
        var today = DateTime.Today;
        // v1.9.8 (user): browse back weeks; the chart shows each day's total in h + min
        var thisMonday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        DateTime first = log.Count > 0 ? log.Min(e => e.Start.Date) : today;
        int oldest = -(int)Math.Ceiling((thisMonday - first.AddDays(-(((int)first.DayOfWeek + 6) % 7))).TotalDays / 7);
        _focusWeek = Math.Clamp(_focusWeek, Math.Min(0, oldest), 0);
        var monday = thisMonday.AddDays(7 * _focusWeek);
        if (_focusDay is DateTime fd && (fd < monday || fd >= monday.AddDays(7))) _focusDay = null;
        _pickingDay = true;
        FP.FocusDatePick.DisplayDateEnd = today;
        FP.FocusDatePick.SelectedDate = _focusDay;
        _pickingDay = false;
        FP.FocusWeekTitle.Text = _focusWeek == 0 ? L.T("This Week") : _focusWeek == -1 ? L.T("Last Week") : L.F($"Week of {monday:d MMM}");
        FP.FocusWeekBack.IsEnabled = _focusWeek > Math.Min(0, oldest);
        FP.FocusWeekNext.IsEnabled = _focusWeek < 0;
        var todays = log.Where(e => e.Start.Date == today).ToList();
        FP.FocusToday.Text = todays.Count == 0 ? L.T("No focus sessions yet today")
            : L.F($"Today: {todays.Count(e => e.Result == "finished")} sessions completed · {(todays.Sum(e => e.Real) is var tm && tm >= 60 ? L.F($"{tm / 60} h {tm % 60} min") : L.F($"{todays.Sum(e => e.Real)} min"))} of focus");

        var grid = FP.FocusWeek;
        grid.Children.Clear(); grid.ColumnDefinitions.Clear();
        int[] mins = new int[7];
        foreach (var e in log) { int d = (e.Start.Date - monday).Days; if (d is >= 0 and < 7) mins[d] += e.Real; }
        int max = Math.Max(30, mins.Max());
        static string Hm(int m) => m >= 60 ? $"{m / 60} h {m % 60:00}" : L.F($"{m} min");
        var accent = (Brush)FindResource("AccentBrush");
        var hint = (Brush)FP.FocusWeekTotal.Foreground;
        for (int d = 0; d < 7; d++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var day = monday.AddDays(d);
            // v1.9.11 (user): click a day to see its sessions (the picked day is drawn full, the others lighter)
            var col = new DockPanel { Margin = new Thickness(4, 0, 4, 0), Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand,
                                      ToolTip = L.F($"{day:dddd d MMM}: {Hm(mins[d])} of focus · view sessions") };
            col.MouseLeftButtonUp += (_, _) => FocusPickDay(day);
            var label = new TextBlock
            {
                Text = monday.AddDays(d).ToString("ddd", CultureInfo.CurrentCulture), FontSize = 11, Foreground = hint,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            DockPanel.SetDock(label, Dock.Bottom);
            col.Children.Add(label);
            var total = new TextBlock
            {
                Text = mins[d] > 0 ? Hm(mins[d]) : "", FontSize = 11, Foreground = hint, HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            DockPanel.SetDock(total, Dock.Bottom);
            col.Children.Add(total);
            var bar = new Border
            {
                Background = accent, CornerRadius = new CornerRadius(3), VerticalAlignment = VerticalAlignment.Bottom,
                Height = Math.Max(mins[d] > 0 ? 3 : 1, 70.0 * mins[d] / max),
                Opacity = mins[d] == 0 ? 0.3 : _focusDay is DateTime sel && sel != day ? 0.45 : 1
            };
            col.Children.Add(bar);
            Grid.SetColumn(col, d);
            grid.Children.Add(col);
        }
        int week = mins.Sum();
        FP.FocusWeekTotal.Text = L.F($"{(_focusWeek == 0 ? L.T("This week") : L.T("That week"))}: {week / 60} h {week % 60} min of focus");

        // recent sessions: a picked day's sessions (all), else the newest 5 (this week) or that week's last 5.
        // v1.9.11 (user): the minutes really focused ("23 min"), not "23 of 25"
        FP.FocusRecent.Children.Clear();
        FP.FocusRecentTitle.Text = _focusDay is DateTime pd ? L.F($"Sessions on {pd:dddd d MMM}") : L.T("Recent Sessions");
        var shown = _focusDay is DateTime pday ? log.Where(e => e.Start.Date == pday).OrderBy(e => e.Start)
            : log.Where(e => _focusWeek == 0 || (e.Start.Date >= monday && e.Start.Date < monday.AddDays(7))).OrderByDescending(e => e.Start).Take(5);
        foreach (var e in shown)
            FP.FocusRecent.Children.Add(new TextBlock
            {
                Text = L.F($"{e.Start:ddd d MMM HH:mm}  ·  {e.Real} min  ·  {ResultWord(e.Result)}"),
                Foreground = e.Result == "finished" ? (Brush)FindResource("TextFillColorPrimaryBrush") : hint, Margin = new Thickness(0, 1, 0, 1)
            });
        if (FP.FocusRecent.Children.Count == 0)
            FP.FocusRecent.Children.Add(new TextBlock { Text = !_app.FocusLog ? L.T("The log is off") : _focusDay is not null ? L.T("No sessions that day") : L.T("None yet"), Foreground = hint });
        ShowFocus();
    }

    /// <summary>v1.22: the logged result ("finished" / "stopped" / "skipped", kept in English in the log) in the app's language.</summary>
    static string ResultWord(string r) => r switch { "finished" => L.T("finished"), "stopped" => L.T("stopped"), "skipped" => L.T("skipped"), _ => r };

    int _focusWeek;            // v1.9.8: 0 = this week, -1 = last week, ...
    internal void FocusWeekMove(int by) { _focusWeek += by; _focusDay = null; ShowFocusLog(); }
    DateTime? _focusDay;       // v1.9.11: a picked day (its sessions are listed), null = recent sessions
    bool _pickingDay;
    /// <summary>v1.9.11 (user: "focus history selecting dates"): show the week of that day and the day's sessions.
    /// Picking the same day again on the chart goes back to the recent sessions.</summary>
    internal void FocusPickDay(DateTime d, bool fromPicker = false)
    {
        if (_pickingDay) return;
        d = d.Date;
        if (!fromPicker && _focusDay == d) { _focusDay = null; ShowFocusLog(); return; }
        var today = DateTime.Today;
        var thisMonday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var dMonday = d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
        _focusWeek = (int)Math.Round((dMonday - thisMonday).TotalDays / 7);
        _focusDay = d;
        ShowFocusLog();
    }

    internal void FocusStartNow(string phase) { if (_focus is null || !ExtraOn("focus")) return; _focus.StartNow(phase); _ = FocusNow(); if (_page == "Focus") ShowFocusLog(); }

    // ---- Timer keys (Focus page): which key does which focus job, in the active profile's macro set ----------------
    bool _focusKeysLoading;

    /// <summary>One row per job: its key ("None", one of <see cref="FocusKeyChoices"/> or an M key combo), read from [keys].
    /// v2.0.1 (owner): the rows know each other - a key or combo that already has another timer job isn't offered.</summary>
    void BuildFocusKeys()
    {
        _focusKeysLoading = true;
        try
        {
            var grid = FP.FocusKeysGrid;
            grid.Children.Clear(); grid.RowDefinitions.Clear();
            var entries = KeysIni().Entries("keys").ToList();
            string? KeyOf(string job) => entries.FirstOrDefault(kv => kv.Value.Trim().Equals("focus:" + job, StringComparison.OrdinalIgnoreCase)).Key;
            for (int r = 0; r < FocusJobs.Length; r++)
            {
                var (job, label) = FocusJobs[r];
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, r == 0 ? 0 : 6, 0, 0) };
                Grid.SetRow(text, r); grid.Children.Add(text);
                var box = new ComboBox { Width = 190, Tag = job, Margin = new Thickness(0, r == 0 ? 0 : 6, 0, 0) };
                System.Windows.Automation.AutomationProperties.SetName(box, L.T("Key for ") + label);
                box.Items.Add(new ComboBoxItem { Content = L.T("None"), Tag = "" });
                string? current = KeyOf(job);
                // v2.0.1 (review): every key that holds another timer job, not only the first one found
                var taken = entries.Where(kv => kv.Value.Trim().StartsWith("focus:", StringComparison.OrdinalIgnoreCase)
                        && !kv.Value.Trim().Equals("focus:" + job, StringComparison.OrdinalIgnoreCase))
                    .Select(kv => kv.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var keys = FocusKeyChoices.Concat(KeyboardLayout.Combos.Select(c => c.Name)).ToList();
                if (current is not null && !keys.Contains(current)) keys.Add(current);         // set in Macros & wheel on another key
                foreach (var k in keys.Where(k => !taken.Contains(k)))
                    box.Items.Add(new ComboBoxItem { Content = FocusKeyText(k), Tag = k });
                SelectByTag(box, current ?? "");
                box.SelectionChanged += FocusKey_Changed;
                Grid.SetRow(box, r); Grid.SetColumn(box, 1); grid.Children.Add(box);
            }
            FP.FocusKeysSet.Text = L.T("In the key set of the active profile: ") + (Get("macros", "set", "") is { Length: > 0 } set ? set : L.T("the main settings"));
        }
        catch { }
        finally { _focusKeysLoading = false; }
    }

    /// <summary>"M1", "M1 + M2", or the key cap name.</summary>
    static string FocusKeyText(string key) => key.Contains('+') ? key.Replace("+", " + ") : key is "M1" or "M2" or "M3" or "M4" ? key : KeyboardLayout.DisplayName(key);

    async void FocusKey_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_focusKeysLoading || sender is not ComboBox { Tag: string job, SelectedItem: ComboBoxItem { Tag: string key } }) return;
        await AssignFocusKeys(new[] { (job, key) });
        BuildFocusKeys();
    }

    /// <summary>v2.0.1 (owner): with the Focus Timer on, M1 = start / pause, M2 = skip and M1 + M2 together = focus mode
    /// on / off from the start, so a running timer can always be stopped from the keyboard. Only once, only when no key
    /// has a focus job yet and M1, M2 and M1+M2 are free (a macro there is never replaced).</summary>
    internal void DefaultFocusKeys()
    {
        MigrateFocusChord();
        if (_app.FocusKeysDefaulted || !ExtraOn("focus")) return;
        try
        {
            var ini = KeysIni();
            var entries = ini.Entries("keys").ToList();
            bool anyFocus = entries.Any(kv => kv.Value.TrimStart().StartsWith("focus:", StringComparison.OrdinalIgnoreCase));
            // v2.0.1 (review): a key that is the wheel's cycle / hold key isn't free either
            bool free = FocusSuggested.All(p => (ini.Get("keys", p.Key) ?? "").Trim().Length == 0
                && !p.Key.Equals(WheelKey("cycle_key"), StringComparison.OrdinalIgnoreCase)
                && !p.Key.Equals(WheelKey("hold_key"), StringComparison.OrdinalIgnoreCase));
            if (!anyFocus && free)
            {
                foreach (var (job, key) in FocusSuggested) ini.Set("keys", key, "focus:" + job);
                ini.Save();
                AppLog.Write("Focus keys: M1 / M2 / M1+M2 given their default jobs");
            }
        }
        catch { return; }
        _app.FocusKeysDefaulted = true;
        _app.Save();
    }

    /// <summary>v2.0.1: until now two M keys with timer jobs pressed together switched focus mode by themselves (built
    /// into the bridge). That is a [keys] combo now; once, every key set that relied on it gets the combo written out
    /// (the neighbouring pair with timer jobs, M1+M2 first) so nothing stops working.</summary>
    void MigrateFocusChord()
    {
        if (_app.FocusChordMigrated) return;
        try
        {
            FlushPending();
            var files = new List<IniFile> { _ini };
            foreach (var n in MacroSetStore.List().Where(n => !MacroSetStore.IsDefault(n)))
                try { files.Add(new IniFile(MacroSetStore.FileOf(n))); } catch { }
            foreach (var ini in files)
            {
                ini.Load();
                var e = ini.Entries("keys").ToList();
                bool Focus(string k) => e.Any(kv => kv.Key.Equals(k, StringComparison.OrdinalIgnoreCase) && kv.Value.TrimStart().StartsWith("focus:", StringComparison.OrdinalIgnoreCase));
                if (e.Any(kv => kv.Value.Trim().Equals("focus:mode", StringComparison.OrdinalIgnoreCase))) continue;
                if (e.Count(kv => kv.Key.ToUpperInvariant() is "M1" or "M2" or "M3" or "M4" && kv.Value.TrimStart().StartsWith("focus:", StringComparison.OrdinalIgnoreCase)) < 2) continue;
                var pair = KeyboardLayout.Combos.Select(c => c.Name).FirstOrDefault(c => Focus(c.Split('+')[0]) && Focus(c.Split('+')[1]) && (ini.Get("keys", c) ?? "").Trim().Length == 0);
                if (pair is null) continue;
                ini.Set("keys", pair, "focus:mode");
                ini.Save();
                AppLog.Write($"Focus keys: {pair} = focus mode on / off (was the built-in chord)");
            }
        }
        catch (Exception ex) { AppLog.Write("Focus chord move: " + ex.Message); return; }
        _app.FocusChordMigrated = true;
        _app.Save();
    }

    internal async void FocusSuggestedKeys()
    {
        await AssignFocusKeys(FocusSuggested);
        BuildFocusKeys();
    }

    /// <summary>Gives each job its key (key "" = none). A key that already has another job is only replaced after asking.
    /// Returns false when the user said no.</summary>
    async Task<bool> AssignFocusKeys(IEnumerable<(string Job, string Key)> pairs)
    {
        var ini = KeysIni();
        var list = pairs.ToList();
        var taken = list.Where(p => p.Key.Length > 0)
            .Select(p => (p.Key, Old: ini.Get("keys", p.Key) ?? ""))
            .Where(x => x.Old.Trim().Length > 0 && !x.Old.Trim().StartsWith("focus:", StringComparison.OrdinalIgnoreCase)).ToList();
        if (taken.Count > 0 && !Dialog.Confirm(this, L.T("Replace this key assignment?"),
                string.Join("\n", taken.Select(t => L.F($"{KeyboardLayout.DisplayName(t.Key)} now: {DescribeAction(t.Old)}"))) + L.T("\n\nThe key will control the focus timer instead."), L.T("Replace")))
            return false;
        // v2.0.6 (review): a key stored in the keyboard gets its normal job back there first, or the timer never sees it
        string set = CurrentSet;
        if (!await HwToApp(ini, taken.Select(t => t.Key)) || set != CurrentSet) return false;
        ini = KeysIni();
        foreach (var (job, key) in list)
        {
            // one key per job: the job leaves the key it had before
            foreach (var (k, v) in ini.Entries("keys").ToList())
                if (v.Trim().Equals("focus:" + job, StringComparison.OrdinalIgnoreCase)) ini.Remove("keys", k);
            if (key.Length > 0) ini.Set("keys", key, "focus:" + job);
        }
        ini.Save();
        RefreshMacroList();
        return true;
    }

    // ---- phase colours (user, 2026-11-18: "think about colours"): one swatch each, the classic red / green / blue by default
    internal void FocusColor_Click(object sender)
    {
        if (sender is not Button { Tag: string phase }) return;
        string cur = PhaseColor(phase);
        string what = phase switch { "focus" => L.T("Focus colour"), "long" => L.T("Long break colour"), _ => L.T("Short break colour") };
        var dlg = new ColorPickerWindow(FromHex(cur), _app.RecentColors, what) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        string hex = ColorPickerWindow.Hex(dlg.SelectedColor);
        if (phase == "focus") _app.FocusColor = hex; else if (phase == "long") _app.LongColor = hex; else _app.BreakColor = hex;
        _app.Save();
        ShowFocusColors();
        _ = FocusNow();
    }

    void ShowFocusColors()
    {
        ShowFocusPresets();
        foreach (var (btn, phase) in new[] { (FP.FocusColorFocus, "focus"), (FP.FocusColorBreak, "break"), (FP.FocusColorLong, "long") })
            if (btn.Content is StackPanel { Children.Count: > 0 } sp && sp.Children[0] is Border sw) sw.Background = new SolidColorBrush(FromHex(PhaseColor(phase)));
    }

    /// <summary>v1.9.6 (user: "3 colour presets for focus too"): focus / short break / long break in one click; the
    /// preset in use is outlined.</summary>
    void ShowFocusPresets()
    {
        var panel = FP.FocusPresets;
        panel.Children.Clear();
        var cur = new List<string> { PhaseColor("focus"), PhaseColor("break"), PhaseColor("long") };
        var accent = TryFindResource("AccentFillColorDefaultBrush") as Brush ?? Brushes.DodgerBlue;
        foreach (var p in Services.ColourLibrary.FocusPresets)
        {
            bool on = Services.ColourLibrary.Same(p.Colors, cur);
            var bar = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var h in p.Colors) bar.Children.Add(new Border { Width = 14, Height = 18, Background = new SolidColorBrush(FromHex(h)) });
            var b = new Button
            {
                Content = bar, Padding = new Thickness(3), Margin = new Thickness(6, 0, 0, 6), MinWidth = 0,
                BorderThickness = new Thickness(on ? 2 : 1),
                ToolTip = L.F($"{p.Name}: focus, short break, long break") + (on ? L.T(" (in use)") : ""),
            };
            if (on) b.BorderBrush = accent;
            System.Windows.Automation.AutomationProperties.SetName(b, L.T("Focus colours ") + p.Name);
            var cols = p.Colors;
            b.Click += (_, _) =>
            {
                _app.FocusColor = cols[0]; _app.BreakColor = cols[1]; _app.LongColor = cols[2];
                _app.Save();
                ShowFocusColors();
                _ = FocusNow();
            };
            panel.Children.Add(b);
        }
    }

    static Color FromHex(string hex) => Color.FromRgb(Convert.ToByte(hex[..2], 16), Convert.ToByte(hex[2..4], 16), Convert.ToByte(hex[4..6], 16));

    /// <summary>"M1: start / pause (M1 + M2: focus mode on / off) · M2: skip" from the keys that have a focus job.</summary>
    string FocusKeysHint()
    {
        try
        {
            var parts = KeysIni().Entries("keys")
                .Where(kv => kv.Value.TrimStart().StartsWith("focus:", StringComparison.OrdinalIgnoreCase))
                .Select(kv => (Key: kv.Key, Job: kv.Value.Trim()[6..].Trim().ToLowerInvariant()))
                .OrderBy(x => x.Key)
                .Select(x => $"{FocusKeyText(x.Key)}: {FocusJobLabel(x.Job).ToLowerInvariant()}")
                .ToList();
            return parts.Count == 0 ? L.T("No timer keys assigned yet. Choose keys under Timer Keys or assign M1 and M2.") : L.T("Keys: ") + string.Join(" · ", parts);
        }
        catch { return ""; }
    }

    // ---- tray ---------------------------------------------------------------------------------------------
    WinForms.ToolStripMenuItem FocusTrayMenu()
    {
        var f = _focus;
        bool on = f?.Active == true;
        string title = !on ? L.T("Focus mode")
            : f!.Ready ? L.F($"Focus timer ({FocusPhaseLabel.ToLowerInvariant()})")
            : L.F($"Focus timer ({FocusPhaseLabel.ToLowerInvariant()}, {(int)Math.Ceiling(f.LeftSeconds / 60)} min left)");
        var m = new WinForms.ToolStripMenuItem(title);
        m.DropDownItems.Add(new WinForms.ToolStripMenuItem(L.T("Focus mode"), null, (_, _) => Dispatcher.Invoke(() => FocusMode(!on))) { Checked = on });
        m.DropDownItems.Add(new WinForms.ToolStripSeparator());
        string start = !on || f!.Ready ? L.T("Start") : f.Paused ? L.T("Resume") : L.T("Pause");
        m.DropDownItems.Add(new WinForms.ToolStripMenuItem(start, null, (_, _) => Dispatcher.Invoke(FocusToggle)));
        m.DropDownItems.Add(new WinForms.ToolStripMenuItem(L.T("Skip to the next"), null, (_, _) => Dispatcher.Invoke(FocusSkip)) { Enabled = on });
        m.DropDownItems.Add(new WinForms.ToolStripMenuItem(L.T("Short break now"), null, (_, _) => Dispatcher.Invoke(() => FocusStartNow("break"))));
        m.DropDownItems.Add(new WinForms.ToolStripMenuItem(L.T("Long break now"), null, (_, _) => Dispatcher.Invoke(() => FocusStartNow("long"))));
        m.DropDownItems.Add(new WinForms.ToolStripSeparator());
        m.DropDownItems.Add(new WinForms.ToolStripMenuItem(L.T("Open the Focus page"), null, (_, _) => Dispatcher.Invoke(() => { ShowFromTray(); Select("Focus"); })));
        return m;
    }
}
