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
        ("focus", L.T("Focus Timer"), L.T("A Pomodoro timer on the F-row, with focus keys, sounds and a session history.")),
        ("lock", L.T("Lock Me In"), L.T("Only work apps can come to the front during a focus session. Requires the Focus Timer.")),
        ("drive", L.T("Google Drive Backup"), L.T("Backs up your settings to Google Drive daily when they change.")),
        ("notify", L.T("Notification Light"), L.T("The keyboard logo lights up when a Windows notification arrives.")),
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
        panel.Children.Add(new TextBlock { Text = title + L.T(" is off"), Style = (Style)FindResource("SectionTitle"), Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(new TextBlock { Text = what, Style = (Style)FindResource("Hint"), TextWrapping = TextWrapping.Wrap, Tag = "wrap" });
        panel.Children.Add(new TextBlock
        {
            Text = id == "lock" && !ExtraOn("focus") ? L.T("Turning this on also turns on the Focus Timer. Manage optional features in Settings › Features.")
                 : L.T("This feature doesn't run while it's off. Manage optional features in Settings › Features."),
            Style = (Style)FindResource("Hint"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Tag = "wrap", Margin = new Thickness(0, 4, 0, 0)
        });
        var btn = new Button { Content = L.T("Turn on"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0),
                               Style = (Style)FindResource("AccentButtonStyle") };
        System.Windows.Automation.AutomationProperties.SetName(btn, L.T("Turn on ") + title);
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
        if (on && list.Contains("focus")) { DefaultFocusKeys(); BuildFocusKeys(); }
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
            hint.Text = !ExtraOn("focus") ? L.T("Turning this on also turns on the Focus Timer. Manage optional features in Settings › Features.")
                                          : L.T("This feature doesn't run while it's off. Manage optional features in Settings › Features.");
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
    bool _profileWatch;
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
        if (_profileWatch) return;
        _profileWatch = true;
        // v1.10 (D1): the bridge pushes EVENT PROFILE over the control pipe (was a named event + a thread)
        _bridge.ProfilePushed += () => Dispatcher.BeginInvoke(async () => await ProfileChanged());
        _bridge.PanicPushed += on => Dispatcher.BeginInvoke(() => PanicSwitched(on));
    }

    /// <summary>v2.0.0 (owner): Pause held 3 s switched macros and key assignments; the bridge saved it, the app shows it
    /// (always, the profile pop-up setting doesn't apply: it's the only sign the keys changed) and updates its switches.</summary>
    void PanicSwitched(bool on)
    {
        _ini.Set("macros", "enabled", on ? "true" : "false");          // the bridge already wrote the same to the file
        MacrosEnabled.IsChecked = on;
        UpdateHomeCards();
        if (UiTestMode.On) return;
        _profileToast ??= new ProfileToast();
        _profileToast.Show("⏸", on ? L.T("Macros and key assignments on") : L.T("Macros and key assignments off"),
            new[] { ("", on ? L.T("Hold Pause for 3 seconds to turn them off again.") : L.T("Hold Pause for 3 seconds to turn them on again.")) },
            L.T("Pause key"), 4);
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
        if (onboard) chips.Add(("", L.T("Stored on the keyboard")));
        else
        {
            string? look = LookStore.LookOf(slot);
            chips.Add(("", L.T("Lighting: ") + (look ?? L.T("its own"))));
            string set = SlotStore.MacroSet(slot);
            chips.Add(("", L.T("Macros: ") + (MacroSetStore.IsDefault(set) ? L.T("Default set") : set)));
        }
        if (rule.Length > 0) chips.Add(("", L.T("App rule: ") + System.IO.Path.GetFileNameWithoutExtension(rule.Replace('_', ' '))));
        _profileToast ??= new ProfileToast();
        _profileToast.Show(SlotStore.Tag(slot) == "Default" ? "D" : SlotStore.Tag(slot), SlotStore.Name(slot),
                           chips.Select(c => (c.Item1, c.Item2)));
    }
}
