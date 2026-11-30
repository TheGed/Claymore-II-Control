using System.Windows;
using System.Windows.Controls;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.16 (review D5, user decisions 2026-11-30): Settings › Extras. Focus Timer, Lock Me In, Google Drive
/// backup and the Notification Light are extras: off for new installs (on for installs from before v1.9.16); an extra
/// that is off runs no timer, hook or watcher. Its page or card stays where it was and shows a "Turn on" card instead.
/// Also the profile pop-up (ProfileToast.cs): the bridge sets a named event when the profile in use changes.</summary>
public partial class MainWindow
{
    static readonly (string Id, string Title, string What)[] ExtraList =
    {
        ("focus", "Focus Timer", "A Pomodoro timer on the F-row, with focus keys, sounds and a history."),
        ("lock", "Lock Me In", "During a focus session only your work programs may be in front. Needs the Focus Timer."),
        ("drive", "Google Drive Backup", "A daily copy of your settings in your own Google Drive."),
        ("notify", "Notification Light", "The ROG logo lights up when a Windows notification arrives."),
    };

    internal bool ExtraOn(string id) => _app.Extras is null || _app.Extras.Contains(id);

    bool _extrasLoading;

    void InitExtras()
    {
        _extrasLoading = true;
        SP.ExtraFocus.IsChecked = ExtraOn("focus"); SP.ExtraLock.IsChecked = ExtraOn("lock");
        SP.ExtraDrive.IsChecked = ExtraOn("drive"); SP.ExtraNotify.IsChecked = ExtraOn("notify");
        SP.PopupOn.IsChecked = _app.ProfilePopup; SP.PopupRules.IsChecked = _app.ProfilePopupRules;
        SP.PopupRules.IsEnabled = _app.ProfilePopup;
        _extrasLoading = false;
        FP.FocusOff.Content = OffCard("focus", fill: true);
        FP.LockOff.Content = OffCard("lock", fill: false);
        SP.DriveOff.Content = OffCard("drive", fill: false);
        LightingPage.NotifyOff.Content = OffCard("notify", fill: true);
        ShowExtras();
        StartProfileWatch();
    }

    /// <summary>The "Turn on" card shown in place of an extra that is off.</summary>
    FrameworkElement OffCard(string id, bool fill)
    {
        var (_, title, what) = ExtraList.First(e => e.Id == id);
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = title + " is off", Style = (Style)FindResource("SectionTitle"), Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(new TextBlock { Text = what, Style = (Style)FindResource("Hint"), TextWrapping = TextWrapping.Wrap, Tag = "wrap" });
        panel.Children.Add(new TextBlock
        {
            Text = id == "lock" && !ExtraOn("focus") ? "Turning it on also turns on the Focus Timer. Settings › Extras has every extra."
                 : "Nothing of it runs while it is off. Settings › Extras has every extra.",
            Style = (Style)FindResource("Hint"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Tag = "wrap", Margin = new Thickness(0, 4, 0, 0)
        });
        var btn = new Button { Content = "Turn on", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0),
                               Style = (Style)FindResource("AccentButtonStyle") };
        System.Windows.Automation.AutomationProperties.SetName(btn, "Turn on " + title);
        btn.Click += (_, _) => SetExtra(id, true);
        panel.Children.Add(btn);
        if (!fill) return panel;
        var card = new Border { Style = (Style)FindResource("Card"), Child = panel, MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 0, 0) };
        return card;
    }

    internal void Extra_Click(CheckBox cb)
    {
        if (_extrasLoading || cb.Tag is not string id) return;
        SetExtra(id, cb.IsChecked == true);
    }

    void SetExtra(string id, bool on)
    {
        var list = _app.Extras ?? ExtraList.Select(e => e.Id).ToList();
        list.Remove(id);
        if (on) list.Add(id);
        if (on && id == "lock" && !list.Contains("focus")) list.Add("focus");     // Lock me in works only in focus sessions
        _app.Extras = list;
        _app.Save();
        AppLog.Write($"Extra {id} {(on ? "on" : "off")}");
        ApplyExtras();
    }

    /// <summary>Starts or stops what each extra runs and shows each page or its "Turn on" card.</summary>
    void ApplyExtras()
    {
        if (!ExtraOn("focus") && _focus is { Active: true }) FocusMode(false);
        FocusTimerSync();                                   // also Lock me in (LockSync)
        DriveSync();
        if (ExtraOn("notify") && _app.NotifyOn && !_notes.Running && !UiTestMode.On) _ = StartNotes();
        else if (!ExtraOn("notify") && _notes.Running) StopNotes();
        ShowExtras();
    }

    void ShowExtras()
    {
        _extrasLoading = true;
        SP.ExtraFocus.IsChecked = ExtraOn("focus"); SP.ExtraLock.IsChecked = ExtraOn("lock");
        SP.ExtraDrive.IsChecked = ExtraOn("drive"); SP.ExtraNotify.IsChecked = ExtraOn("notify");
        _extrasLoading = false;
        static Visibility V(bool b) => b ? Visibility.Visible : Visibility.Collapsed;
        FP.FocusTabs.Visibility = V(ExtraOn("focus")); FP.FocusOff.Visibility = V(!ExtraOn("focus"));
        FP.LockBox.Visibility = V(ExtraOn("lock")); FP.LockOff.Visibility = V(!ExtraOn("lock"));
        FP.LockOnSwitch.Visibility = V(ExtraOn("lock"));
        SP.DriveBox.Visibility = V(ExtraOn("drive")); SP.DriveOff.Visibility = V(!ExtraOn("drive"));
        LightingPage.NotifyBox.Visibility = V(ExtraOn("notify")); LightingPage.NotifyOff.Visibility = V(!ExtraOn("notify"));
        if (FP.LockOff.Content is StackPanel { Children.Count: > 2 } lp && lp.Children[2] is TextBlock hint)
            hint.Text = !ExtraOn("focus") ? "Turning it on also turns on the Focus Timer. Settings › Extras has every extra."
                                          : "Nothing of it runs while it is off. Settings › Extras has every extra.";
        ShowFocus();
    }

    /// <summary>Drive: the 30 min check runs only with the extra on, the daily backup on and Drive connected.</summary>
    void DriveSync()
    {
        bool want = ExtraOn("drive") && _app.DriveAuto && _drive?.Connected == true;
        if (want && !_driveTimer.IsEnabled) _driveTimer.Start();
        else if (!want) _driveTimer.Stop();
    }

    // ---- profile pop-up -------------------------------------------------------------------------------------
    ProfileToast? _profileToast;
    Thread? _profileThread;
    string _popupRule = "";

    internal void Popup_Click(CheckBox cb)
    {
        if (_extrasLoading) return;
        if (cb.Tag as string == "rules") _app.ProfilePopupRules = cb.IsChecked == true;
        else { _app.ProfilePopup = cb.IsChecked == true; SP.PopupRules.IsEnabled = _app.ProfilePopup; }
        _app.Save();
    }

    internal async void PopupTry_Click()
    {
        var s = await _bridge.StatusAsync();
        int slot = s.Slot is >= 1 and <= SlotStore.Count ? s.Slot : _slot;
        ShowProfileToast(slot, s.App, s.Control == "onboard");
    }

    void StartProfileWatch()
    {
        if (_profileThread is not null) return;
        EventWaitHandle ev;
        try { ev = new EventWaitHandle(false, EventResetMode.AutoReset, UiTestMode.On ? @"Local\ClaymoreIIControlAppUiTestProfile" : @"Local\ClaymoreIIControlProfile"); }
        catch (Exception x) { AppLog.Write("Profile pop-up: no event (" + x.Message + ")"); return; }
        _profileThread = new Thread(() =>
        {
            while (ev.WaitOne())
                Dispatcher.BeginInvoke(async () => await ProfileChanged());
        }) { IsBackground = true, Name = "profile pop-up" };
        _profileThread.Start();
    }

    async Task ProfileChanged()
    {
        if (!_app.ProfilePopup) return;
        BridgeStatus? s = null;
        for (int i = 0; i < 4 && s is not { Connected: true }; i++)      // a status poll may be in flight: try again shortly
        {
            s = await _bridge.StatusAsync();
            if (s is not { Connected: true }) await Task.Delay(150);
        }
        if (s is null || s.Slot < 1 || s.Slot > SlotStore.Count) return;
        string rule = s.App is "-" or null ? "" : s.App;
        bool byRule = rule.Length > 0 || _popupRule.Length > 0;          // a rule started or ended
        _popupRule = rule;
        if (byRule && !_app.ProfilePopupRules) return;
        if (IsActive && WindowState != WindowState.Minimized) return;   // the app is in front: its own window shows it
        ShowProfileToast(s.Slot, rule, s.Control == "onboard");
    }

    void ShowProfileToast(int slot, string rule, bool onboard)
    {
        if (UiTestMode.On) return;
        var chips = new List<(string, string)>();
        if (onboard) chips.Add(("", "Stored on the keyboard"));
        else
        {
            string? look = LookStore.LookOf(slot);
            chips.Add(("", "Lighting: " + (look ?? "its own")));
            string set = SlotStore.MacroSet(slot);
            chips.Add(("", "Macros: " + (MacroSetStore.IsDefault(set) ? "Default set" : set)));
        }
        if (rule.Length > 0) chips.Add(("", "App rule: " + System.IO.Path.GetFileNameWithoutExtension(rule.Replace('_', ' '))));
        _profileToast ??= new ProfileToast();
        _profileToast.Show(SlotStore.Tag(slot) == "Default" ? "D" : SlotStore.Tag(slot), SlotStore.Name(slot),
                           chips.Select(c => (c.Item1, c.Item2)));
    }
}
