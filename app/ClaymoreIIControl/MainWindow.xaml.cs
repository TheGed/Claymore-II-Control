using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaymoreIIControl.Services;
using WinForms = System.Windows.Forms;

namespace ClaymoreIIControl;

public partial class MainWindow : Window
{
    const double Unit = 40;                       // px per key unit on the preview canvas
    readonly IniFile _ini = new(AppSettings.BridgeIniPath());
    readonly BridgeClient _bridge = new();
    readonly AppSettings _app = AppSettings.Load();
    // v1.10 (D1): status and the preview frame are pushed by the bridge; this timer only keeps a preset preview alive
    // and the OpenRGB card current, and talks to the bridge only while a preview is shown
    readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    readonly Dictionary<(string, string), string> _pending = new();
    readonly Dictionary<int, (Border border, SolidColorBrush brush)> _keys = new();
    string _side = "", _page = "Home";
    bool _loading, _iso = true;
    WinForms.NotifyIcon? _tray;

    /// <summary>The one main window (pages forward their control events here, see Pages\*.xaml.cs).</summary>
    internal static MainWindow Instance = null!;
    /// <summary>False while the window and its pages are still being built: page events are ignored until then
    /// (LoadValues fills every control afterwards).</summary>
    internal static bool Ready;

    public MainWindow()
    {
        Instance = this;
        InitializeComponent();
        Ui.LiftShadow(UndoBar);   // v1.22: sharp text in the Undo bar
        // v1.18: Static colour picked inside the card, live on the keyboard; a finished pick goes to the recent colours
        BasePicker.Changed += c => Set("keyboard", "base_color", ColorPickerWindow.Hex(c));
        BasePicker.Committed += c => { FlushPending(); AddRecentColour(ColorPickerWindow.Hex(c)); };
        L.Apply(this);   // v1.11: XAML texts in the chosen language (pages do their own)
        // v1.8 (user): the window opens big enough that no text wraps, and can't shrink below that (MinWidth = the
        // narrowest width without wraps, checked with --fitcheck) — except on screens smaller than that
        var work = SystemParameters.WorkArea;
        MinWidth = Math.Min(MinWidth, work.Width); Width = Math.Min(Width, work.Width);
        MinHeight = Math.Min(MinHeight, work.Height); Height = Math.Min(Height, work.Height);
        Ready = true;
        InitShell();
        InitCompact();   // v2.0.1: smaller spacing on short screens (150 % laptops)
        InitTabMapHosts();
        try { ProfileStore.EnsureStarters(); } catch (Exception ex) { AppLog.Write("Starter presets: " + ex.Message); }
        ProfileStore.Index.Migrate(); MacroSetStore.Index.Migrate();   // v1.10 (D2): old name-files get numbers, once
        try { SlotStore.EnsureCreated(_ini); } catch (Exception ex) { AppLog.Write("Profile files: " + ex.Message); }
        try { LookStore.Migrate(_ini); } catch (Exception ex) { AppLog.Write("Preset move: " + ex.Message); }
        try { LookStore.MigrateBattery(_ini); } catch (Exception ex) { AppLog.Write("Battery lights move: " + ex.Message); }
        if (!_app.PresetsRenamed) { try { LookStore.RenameOldLooks(); } catch (Exception ex) { AppLog.Write("Preset rename: " + ex.Message); } _app.PresetsRenamed = true; _app.Save(); }   // v1.9.17 (U6), once
        _slot = SlotStore.ActiveFromIni(_ini);
        _slotIni = new IniFile(SlotStore.FileOf(_slot));
        EditLook(LookStore.LookOf(_slot));
        _iso = !string.Equals(_ini.Get("keyboard", "layout"), "ansi", StringComparison.OrdinalIgnoreCase);
        KeyboardLayout.SetLabels(_ini.Get("keyboard", "labels"));
        BuildKeys(LastSide);
        FillMacroKeys();
        FillMacroPick();
        PreviewKeyDown += Window_PreviewKeyDown;
        PreviewKeyUp += Window_PreviewKeyUp;
        LoadValues();
        BuildHome();
        InitFocus();                // MainWindow.Focus.cs
        InitNotify();               // MainWindow.Notify.cs (v1.9.13 notification light)
        Activated += (_, _) => NotifyRecheck();     // v1.9.17 (U3)
        // v1.24 owner: coming back with Alt+Tab counts as keyboard input, so WPF drew the focus ring on the last clicked
        // nav item / tab. On leaving, the focus goes to the window itself (no ring); a text field keeps it (caret).
        Deactivated += (_, _) =>
        {
            if (FocusManager.GetFocusedElement(this) is not System.Windows.Controls.Primitives.TextBoxBase and not PasswordBox)
                FocusManager.SetFocusedElement(this, this);
        };
        InitDrive();                // MainWindow.Drive.cs
        InitExtras();               // MainWindow.Extras.cs (v1.9.16 Settings › Extras + profile pop-up)
        InitUpdates();              // MainWindow.Updates.cs (v1.9.5)
        _statusTimer.Tick += (_, _) =>
        {
            if (_previewSent && _look is not null) _ = _bridge.CommandAsync("PREVIEW " + _look);   // v1.9.6: keeps the preview alive
            if (OnTab("Looks") && SrcFollow.IsChecked == true && !_orgbBusy) _ = RefreshOpenRgbStatus();
        };
        // v1.10 (D1): what the bridge pushes (background thread -> UI thread)
        _bridge.StatusPushed += s => Dispatcher.BeginInvoke(() => StatusPushed(s));
        _bridge.FramePushed += (side, rgb) => Dispatcher.BeginInvoke(() => ShowFrame(side, rgb));
        _bridge.ConnectionChanged += up => Dispatcher.BeginInvoke(() =>
        {
            AppLog.Change("pipe", up ? "Connected to the bridge" : "Bridge connection ended");
            if (up) { _ = RefreshStatus(); if (_focusCounts is null) _ = FocusNow(); }   // v2.0.3 (review M6): the focus-key baseline, also when the first poll ran before the pipe was up
            else { _misses = 3; ApplyStatus(new BridgeStatus(false, false, "right", -1, -1, false, "")); }
        });
        _saveTimer.Tick += (_, _) => FlushPending();
        IsVisibleChanged += (_, _) => { UpdateTimers(); LayersShown(); };        // v2.0.6: Lighting › Overview goes on after the tray
        HookWide();                                               // v1.17 (user): no scaling; a wide window gets more card columns
        StateChanged += (_, _) => { UpdateTimers(); if (WindowState == WindowState.Minimized) { TrimMemory(); TrimWhileHidden(); } };
        Loaded += async (_, _) =>
        {
            UpdateTimers();
            if (!_app.FirstRunDone && !UiTestMode.On) RunFirstRun();
            await RefreshStatus();
        };
        if (!UiTestMode.On)         // v1.9.10: the UI test's copy changes no sign-in entry and has no tray icon or bridge watch
        {
            StartupManager.TrayDefault(_app);      // v1.9.8: tray icon at sign-in by default (once)
            EnsureTray();
            InitBridgeWatch();      // v1.9.9 (MainWindow.Shell.cs)
        }
        InitBatteryWatch();
        AboutText.Text = L.F($"Claymore II Control {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}  ·  settings: {_ini.Path}")
            + Environment.NewLine + L.T("Unofficial, not affiliated with ASUS. No warranty (MIT licence).");   // v1.18: also before the service answers
    }

    // ---- timers: only work while the window is actually visible --------------------------------
    void UpdateTimers()
    {
        bool visible = IsVisible && WindowState != WindowState.Minimized;
        bool preview = visible && (PreviewCard.Visibility == Visibility.Visible || OnDeviceOverview);   // Device › Overview shows live bars
        _bridge.WatchFrames(preview);                           // v1.10 (D1): the bridge pushes frames only while shown
        if (visible && !_statusTimer.IsEnabled) _ = RefreshStatus();   // what changed while hidden
        if (visible) _statusTimer.Start(); else _statusTimer.Stop();
        if (!visible && Previewing) EndPreviewIfAway();         // v1.9.6: hidden / minimised = back to the profile's preset
    }

    // ---- keyboard preview: MainWindow.Map.cs ----

    /// <summary>The six profiles in the page header: the active one shows its name, the others their number.</summary>
    void UpdateHeaderProfiles()
    {
        if (HeaderProfiles is null) return;
        if (HeaderProfiles.Children.Count != SlotStore.Count)
        {
            HeaderProfiles.Children.Clear();
            for (int n = 1; n <= SlotStore.Count; n++)
            {
                int slot = n;
                // v1.24 (spec A §1.5): 1-5 are 32 wide, Default at least 76; the captions never change, the name has its own field
                var b = new System.Windows.Controls.Primitives.ToggleButton { MinWidth = n == SlotStore.Count ? 76 : 32, Margin = new Thickness(n == 1 ? 0 : 4, 0, 0, 0),
                                                                              Style = (Style)FindResource("ProfilePill") };
                System.Windows.Automation.AutomationProperties.SetName(b, L.T("Profile ") + n);
                // v1.9.6: Checked / Unchecked instead of Click, so a toggle from UI Automation (screen readers, uitest)
                // switches too; setting IsChecked from code for the active profile changes nothing (slot == _slot)
                b.Checked += async (_, _) =>
                {
                    if (slot == _slot) return;
                    await SelectProfile(slot);
                    UpdateHeaderProfiles();
                };
                b.Unchecked += (_, _) => { if (slot == _slot) b.IsChecked = true; };   // a click on the active one changes nothing
                HeaderProfiles.Children.Add(b);
            }
        }
        int i = 1;
        foreach (System.Windows.Controls.Primitives.ToggleButton b in HeaderProfiles.Children)
        {
            string label = SlotStore.Label(i);
            b.IsChecked = i == _slot;
            b.Content = i == SlotStore.Count ? L.T("Default") : SlotStore.Tag(i);
            b.ToolTip = i == _slot ? label + L.T(" — the active profile") : label + L.T(" — switch to this profile (the keyboard switches too)");
            System.Windows.Automation.AutomationProperties.SetHelpText(b, label);
            i++;
        }
        HeaderProfileName.Text = SlotStore.Name(_slot);
        HeaderProfileName.ToolTip = SlotStore.Label(_slot);
        if (_page == "Profiles") BuildProfileCards();
    }

    BridgeStatus? _last;
    int _misses;

    // v1.20 (review UX-4): for the first 5 s after the window opens, before the pipe ever answered, the app says
    // "Connecting…" instead of "Helper not running" (every start used to open with that red line)
    readonly DateTime _openedAt = DateTime.Now;
    bool _everReachable;
    // v1.23 (review: "Helper not running · Start again" showed for a few seconds while the helper ran - after the app
    // restarts, the helper's pipe can take ~10 s to take the new window): while the helper's process exists, say
    // "Connecting…" for up to 30 s after the last answer (a helper that hangs longer gets "not running" + Start again);
    // the process is looked up at most every 3 s
    bool StillConnecting => !_everReachable && DateTime.Now - _openedAt < TimeSpan.FromSeconds(5)
                            || DateTime.Now - (_lastReachAt ?? _openedAt) < TimeSpan.FromSeconds(30) && BridgeProcessAlive;
    DateTime? _lastReachAt;
    DateTime _aliveAt; bool _alive;
    bool BridgeProcessAlive
    {
        get
        {
            if (DateTime.Now - _aliveAt < TimeSpan.FromSeconds(3)) return _alive;
            _aliveAt = DateTime.Now;
            var ps = System.Diagnostics.Process.GetProcessesByName("ClaymoreIIBridge");
            _alive = ps.Length > 0;
            foreach (var p in ps) p.Dispose();
            return _alive;
        }
    }
    string NotRunningText => StillConnecting ? L.T("Connecting…") : BridgeProcessAlive ? L.T("Service not responding") : L.T("Service not running");   // v1.24 (spec A §1.6)

    async Task RefreshStatus()
    {
        var s = await _bridge.StatusAsync();
        // v1.9.5 (user: "says unavailable, then immediately comes alive"): an ask that lands while another request is in
        // flight, or a reply that is a little late, is not a dead bridge. Keep the last status until 3 asks in a row get
        // no answer (v1.10: a closed pipe says so at once, see ConnectionChanged).
        if (!s.Reachable && ++_misses < 3 && _last is not null) return;
        ApplyStatus(s);
    }

    /// <summary>v1.10 (D1): a status the bridge pushed. While the window is hidden only the battery watch needs it.</summary>
    void StatusPushed(BridgeStatus s)
    {
        if (IsVisible && WindowState != WindowState.Minimized) ApplyStatus(s);
        else { _last = s; _misses = 0; BatteryWatch(s); }
    }

    void ApplyStatus(BridgeStatus s)
    {
        if (s.Reachable) { _last = s; _misses = 0; _bridgeTries = 0; _everReachable = true; _lastReachAt = DateTime.Now; }
        AppLog.Change("bridge", !s.Reachable ? "Bridge not answering" : s.Connected ? $"Bridge {s.Version}: keyboard connected ({s.Usb})" : $"Bridge {s.Version}: keyboard not found");
        UpdateKeyboardReadback(s);
        UpdateStatusCard(s);
        if (_page == "Home") UpdateHomeDark(s);     // v1.9.18 F1
        if (_page == "Lighting" && OnTab("MoreLights")) ShowNewLightsState();
        if (_page == "Lighting" && OnTab("BatteryLights")) ShowDongleState();      // v2.0.7
        BatteryWatch(s);
        UpdateBatteryHealth(s);
        UpdateFirmware(s);
        if (!s.Reachable)
        {
            BridgeGone();
            if (_dockConfirmed) { _dockConfirmed = false; ShowDockMark(); }
            StatusText.Text = "";
            HomeConn.Text = NotRunningText; HomeSide.Text = "—"; UpdateGlance(s);   // v1.14 (D9)
            if (StillConnecting) _ = Task.Delay(5200).ContinueWith(_ => Dispatcher.BeginInvoke(() => { if (!_everReachable) ApplyStatus(new BridgeStatus(false, false, "right", -1, -1, false, "")); }));
            return;
        }
        // v1.9.4 (mockup 8): plain words in the sidebar; the service version is under Settings › More
        // v1.24: the footer's own label says the connection; this line is only for messages (and what to do without a keyboard)
        string connLine = s.Connected ? "" : NoKeyboardHint;
        if (StatusText.Text != connLine && (StatusText.Text.Length == 0 || StatusText.Text == NoKeyboardHint || StatusText.Text is "Wired" or "Wireless")) StatusText.Text = connLine;
        string about = L.F($"Claymore II Control {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}  ·  background service {s.Version}  ·  settings: {_ini.Path}")
            + Environment.NewLine + L.T("Unofficial, not affiliated with ASUS. No warranty (MIT licence).");   // v1.17: v2.0 checklist (About disclaimer)
        if (AboutText.Text != about) AboutText.Text = about;      // v1.18: status comes every few seconds, only re-lay out on a change
        // v1.9.11 (user): the value is one word; under it, on the dongle, the signal pill + ms (or "dongle on standby")
        HomeConn.Text = !s.Connected ? L.T("Not connected") : s.Usb == "wired" ? L.T("Wired") : s.Usb == "dongle" ? L.T("Wireless") : L.T("Connected");
        HomeConn.ToolTip = ConnWords(s);
        if (HasSignal(s)) SetSignal(HP.HomeConnSub, s, false);
        else if (!s.Connected) { HP.HomeConnSub.Inlines.Clear(); HP.HomeConnSub.Text = L.T("Plug in the cable or turn on the keyboard"); HP.HomeConnSub.ToolTip = NoKeyboardHint; }   // v1.9.17 (U1)
        else { HP.HomeConnSub.Inlines.Clear(); HP.HomeConnSub.Text = Cap(s.Usb == "wired" && s.DonglePresent ? L.T("dongle on standby") : s.Usb == "dongle" ? BatteryMath.LinkAsleep(s) : ""); HP.HomeConnSub.ToolTip = null; }
        HomeSide.Text = s.Side switch { "left" => L.T("Left"), "none" => L.T("Not attached"), _ => L.T("Right") };
        // v1.25 (owner): where the numpad's keys / wheel are set, say it isn't attached (the settings stay)
        var pad = s.Connected && s.Side == "none" ? Visibility.Visible : Visibility.Collapsed;
        MacrosPage.NoPadKeys.Visibility = MacrosPage.NoPadWheel.Visibility = LightingPage.NoPadLevel.Visibility = ProfilesPage.NoPadProfile.Visibility = pad;
        if (s.Side is "left" or "right" or "none")
        {   // v1.16 (user): remember the side, so the next start draws it before the keyboard answers
            bool confirmed = s.Connected && s.SideRaw >= 0;      // v1.24: the dock's witness mark only for a side the keyboard reported
            if (s.Side != _side) { _dockConfirmed = confirmed; BuildKeys(s.Side); }
            else if (confirmed != _dockConfirmed) { _dockConfirmed = confirmed; ShowDockMark(); }
            if (s.Side != _app.LastSide) { _app.LastSide = s.Side; _app.Save(); }
        }
        // the keyboard's profile was switched (with its own key, or elsewhere): follow it
        if (s.Profile == _switchTarget) { _switchTarget = 0; _switchingUntil = DateTime.MinValue; }   // v1.9.6: the bridge confirmed our switch
        if (s.Connected && s.Profile is >= 1 and <= SlotStore.Count && s.Profile != _slot && s.Onboard != "syncing" && DateTime.UtcNow > _switchingUntil
            // v2.0.6 (review): not while a dialog is open: a colour picker's preview, OK and Cancel went into the other profile's
            // preset. The next status after it (every few seconds) is followed.
            && !System.Windows.Interop.ComponentDispatcher.IsThreadModal)
        {
            UseSlot(s.Profile);
            try { _ini.Load(); _ini.Set("profiles", "active", _slot.ToString(CultureInfo.InvariantCulture)); _ini.Save(); } catch (Exception ex) { AppLog.Write("Saving the active profile: " + ex.Message); }
            if (IsVisible) LoadValues();
        }
        // v1.9.11 (user): the Keyboard card shows the app rule in effect (the profile itself is in the header)
        bool ruleOn = s.App.Length > 0;
        HomeProfile.Text = ruleOn ? s.App : L.T("None");
        HP.HomeRuleSub.Text = ruleOn ? (s.Slot is >= 1 && s.Slot != _slot ? L.T("Uses profile ") + SlotStore.Label(s.Slot) : L.T("Uses its own profile")) : L.T("No listed app in the foreground");
        HomeMode.Text = s.Control == "onboard" ? L.T("Stored on keyboard") : (ActiveLookIni().Get("keyboard", "base") ?? "effect") switch
        {
            "follow" => s.Sync ? L.T("OpenRGB sync") : L.T("OpenRGB sync (waiting)"),
            "static" => L.T("Solid colour"),
            "off" => L.T("Lights off"),
            "onboard" => L.T("Stored lighting"),
            _ => EffectName(ActiveLookIni().Get("effect", "name") ?? "wave")      // v1.9.17 (U12): which effect
        };
        if (_page == "Apps") ShowAppNow(s);
        UpdateGlance(s);   // v1.14 (D9)
        int lvlNow = BatteryMath.Shown(s);     // v1.9.8: the one battery number
        BatBig.Text = lvlNow >= 0 ? $"{lvlNow}%" : "—";
        BatBar.Value = Math.Max(0, lvlNow);
        BatBar.Foreground = lvlNow is >= 0 and <= 20 ? Brushes.IndianRed : lvlNow is > 20 and <= 40 ? Brushes.Goldenrod : (Brush)FindResource("AccentBrush");
        // v1.9.11 (user: "its own line"): Power / Connection / Signal / Voltage / App estimate rows
        BatState.Text = s.NoBattery ? L.T("No battery · runs on USB power") : s.Battery < 0 ? L.T("Not reported") : BatteryMath.State(s) is { Length: > 0 } pst ? pst : "—";
        DevicePage.BatConn.Text = ConnWords(s);
        bool sig = HasSignal(s);
        if (sig) SetSignal(DevicePage.BatSignal, s, true);
        DevicePage.BatSignal.Visibility = DevicePage.BatSignalLabel.Visibility = sig ? Visibility.Visible : Visibility.Collapsed;
        BatVolt.Text = s.Mv > 0 ? $"{s.Mv / 1000.0:0.00} V" + (s.BatteryState == 1 ? L.T(" (charging)") : "") : "";
        BatVolt.Visibility = DevicePage.BatVoltLabel.Visibility = BatVolt.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        string est = BatteryMath.EstimateText(s);      // the app's own % (on battery only)
        BatVoltHint.Text = est.Length > 0 ? est + L.T(" (from your usage)") : "";
        BatVoltHint.Visibility = DevicePage.BatEstLabel.Visibility = est.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_page == "Home") UpdateHomeCards();
    }

    void Key_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border { Tag: string name }) return;
        if (Painting && !_specialTiles.ContainsKey(name)) return;   // painting fixed colours (handled on mouse down)
        if (Painting) StopPainting();
        if (OnGroupsTab) { GroupKeyClick(name); return; }                                                         // MainWindow.Groups.cs
        if (_page is "Lighting" or "Home" or "Profiles") { KeyPopupClick(name, (FrameworkElement)sender); return; }   // MainWindow.KeyPopup.cs
        if (name == "Wheel") { Select("Macros", "Wheel"); return; }
        if (_page != "Macros") { Select("Macros"); }
        if (MacroKey.Items.Contains(name)) { MacroKey.SelectedItem = name; ShowMacro(); }
    }

    // ---- navigation ----------------------------------------------------------------------------
    void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Nav.SelectedItem is not ListBoxItem { Tag: string page } item || HomePage is null) return;
        _page = page;
        string c = System.Windows.Automation.AutomationProperties.GetName(item);
        PageTitle.Text = c.Length > 0 ? c : page;
        foreach (var (p, el) in new (string, FrameworkElement)[] { ("Home", HomePage), ("Profiles", ProfilesPage), ("Macros", MacrosPage),
                 ("Lighting", LightingPage), ("Apps", AppsPage), ("Focus", FocusPage), ("Device", DevicePage), ("Settings", SettingsPage) })
            el.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed;
        if (page == "Macros") RefreshMacroList();
        WatchOrgb(page == "Settings");   // v1.25: live OpenRGB state on Settings
        if (page == "Apps") LoadApps();
        if (page == "Home") _ = RefreshStatus();
        if (page == "Focus") { ShowFocusLog(); ShowFocus(); ShowLockState(); }
        if (page == "Home") ShowFocus();
        PageSubtitle.Text = SubtitleOf(page);
        PageShown();
    }

    /// <summary>The tab shown inside the current page (Profiles: Lighting / Ripple / Onboard / Wheel;
    /// Keyboard: Battery / Power / Layout), or "".</summary>
    string CurrentTab => (TabsOf(_page)?.SelectedItem as TabItem)?.Tag as string ?? "";

    bool OnTab(string tab) => CurrentTab == tab;

    /// <summary>After a page or tab change: the preview only where keys are shown or clicked; paint / eraser only while
    /// Lighting › Fixed keys is open (they switch off on any other tab or page).</summary>
    void PageShown()
    {
        PlaceMap();        // on Settings the map moves into Appearance › Keyboard skin (MainWindow.KeyLook.cs)
        PreviewCard.Visibility = (_page is "Home" && HomeHasMap) || _page is "Lighting" or "Macros" or "Settings"
            ? Visibility.Visible : Visibility.Collapsed;
        // v1.9.2 (user picked mockups 1 + 4): the map is smaller where the page's controls matter more, and the
        // profile row in the header is hidden where the page itself is about profiles or not about them at all
        MapBox.MaxHeight = PageMapMax();
        if (_page != "Home" && _page != "Settings") PreviewCard.IsHitTestVisible = !PassiveMap;
        UpdateMapFocusable();                                  // v1.24: the map is a Tab stop where it does something
        HeaderProfileBar.Visibility = _page is "Profiles" or "Apps" or "Focus" or "Settings" || _page == "Device" && CurrentTab == "Layout" ? Visibility.Collapsed : Visibility.Visible;   // v1.24 (R20): not on Device › Layout
        if (_page == "Profiles") BuildProfileCards();
        if (!OnFixedKeys) StopPainting();
        CloseKeyPopup();
        // v1.19 (user): the key picked on Macros › Keys is let go on any tab or page change, so coming back shows
        // "Click a key on the map" again and no key keeps its outline (the editor, the list and the map)
        if (!(_page == "Macros" && CurrentTab == "Keys") && MacroKey.SelectedItem is not null) { MacroList.SelectedItem = null; MacroKey.SelectedItem = null; }
        GroupsShown();
        if (_page == "Macros" && CurrentTab == "Keys" && MacroKey.SelectedItem is string mk && mk != "Wheel" && !_sel.Contains(mk)) { _sel.Add(mk); ResetKeyBorders(); }
        if (OnDeviceOverview) UpdateBatteryShows();
        UpdateBatteryHealth(_last, force: true);
        if (OnTab("Looks") && SrcFollow.IsChecked == true) _ = RefreshOpenRgbStatus();
        if (OnTab("NotifyLight")) { BuildNotifyApps(); ShowNotifyAccess(); }   // v1.9.13
        EndPreviewIfAway();                                       // v1.9.6: leaving Lighting › Presets ends a preset preview
        LayersShown();                                            // v1.9.18: Lighting › Layers / More Lights
        if (OnTab("Appearance"))                                  // v1.17: own logo or the user's logo.svg
        { MapLogo.Load(); SettingsPage.LogoInfo.Text = MapLogo.Source is { } src ? L.F($"Custom logo in the preview.{src}") : L.T("Logo in the keyboard preview: the app's own design"); }
        UpdateTimers();
    }

    internal void Tabs_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (e.OriginalSource != sender || HomePage is null) return;     // ignore combo boxes inside the tabs
        PageShown();
    }

    internal void Select(string page, string? tab = null)
    {
        foreach (ListBoxItem it in Nav.Items) if ((string)it.Tag == page) { Nav.SelectedItem = it; break; }
        var tabs = TabsOf(page);
        if (tab is not null && tabs is not null)
            foreach (TabItem t in tabs.Items) if ((string)t.Tag == tab) { tabs.SelectedItem = t; break; }
    }

    // ---- settings <-> ini ----------------------------------------------------------------------
    // Profile settings (lighting + macro set) live in the active profile's file (Slots\<n>.ini), everything else in
    // the main settings. Get / Set / FlushPending send each key to the right file.
    int _slot = 1;
    IniFile _slotIni = new(SlotStore.FileOf(1));

    /// <summary>Which file a setting lives in (v1.6): lighting -> the look being edited, look / macro set / wheel ->
    /// the active profile, the rest -> the main settings.</summary>
    IniFile FileFor(string section, string key) =>
        LookStore.IsLookKey(section, key) ? _lookIni : SlotStore.IsProfileKey(section, key) ? _slotIni : _ini;
    // v1.9.3: a profile without its own battery indicator uses the main setting (as the bridge does)
    string? Raw(string section, string key) => FileFor(section, key).Get(section, key) ??
        (section == "battery" && FileFor(section, key) == _slotIni ? _ini.Get(section, key) : null);
    string Get(string section, string key, string def) => Raw(section, key) ?? def;
    double GetD(string section, string key, double def) =>
        double.TryParse(Raw(section, key), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : def;
    bool GetB(string section, string key, bool def) => Raw(section, key) is { } v ? v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1" : def;

    /// <summary>Makes profile n the one being shown and edited (pending edits are saved to the old one first).</summary>
    void UseSlot(int n)
    {
        FlushPending();
        ParkPending();
        int before = _slot;
        _slot = Math.Clamp(n, 1, SlotStore.Count);
        if (_slot != before && Ready) ShowSwitched();
        _slotIni = new IniFile(SlotStore.FileOf(_slot));
        EditLook(LookStore.LookOf(_slot));
        UpdateHeaderProfiles();
    }

    System.Windows.Threading.DispatcherTimer? _switchedTimer;

    /// <summary>v1.9.4: "✓ Switched to n · name" next to the header's profiles for 1.5 s.</summary>
    void ShowSwitched()
    {
        SwitchedNote.Text = L.T("✓ Switched to ") + SlotStore.Label(_slot);
        // v1.24 (spec A §1.5): announced to screen readers; nothing on screen changes width
        if (System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(SwitchedNote) is { } peer)
            peer.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
        _switchedTimer ??= new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        _switchedTimer.Stop();
        _switchedTimer.Tick -= SwitchedDone; _switchedTimer.Tick += SwitchedDone;
        _switchedTimer.Start();
    }

    void SwitchedDone(object? sender, EventArgs e) { _switchedTimer?.Stop(); }

    /// <summary>Switches to profile n: the keyboard's active profile, the lighting and the macros all follow.</summary>
    DateTime _switchingUntil;                      // the keyboard needs a moment to report a profile switch
    int _switchTarget;                             // v1.9.6: until the bridge reports it (or 5 s), don't follow another profile

    async Task SelectProfile(int n)
    {
        // v1.9.10 (v1.9.9 item 6, reproduced in the sandbox): clicks 2, 4, 2 in quick succession sent only 2 and 4 - the
        // last status still said 2, so the final switch looked unnecessary. While an earlier switch is under way the
        // status is stale: always send.
        bool switching = DateTime.UtcNow < _switchingUntil;
        _switchingUntil = DateTime.UtcNow.AddSeconds(5);
        _switchTarget = Math.Clamp(n, 1, SlotStore.Count);
        UseSlot(n);
        try { _ini.Load(); _ini.Set("profiles", "active", _slot.ToString(CultureInfo.InvariantCulture)); _ini.Save(); }
        catch (Exception ex) { StatusText.Text = L.T("Couldn't save settings: ") + ex.Message; }
        if (_last is { Connected: true } && (_last.Profile != _slot || switching))
        {
            string? r = await _bridge.OnboardAsync("SWITCH " + _slot);
            if (r is null || !r.Contains("ok")) StatusText.Text = L.T("Couldn't switch the keyboard profile. The app still changed the lighting.");
        }
        if (IsVisible) LoadValues();
        await Task.Delay(300);
        await RefreshStatus();
    }

    void Set(string section, string key, string value)
    {
        if (_loading) return;
        _pending[(section, key)] = value;
        _saveFails = 0;
        _saveTimer.Stop(); _saveTimer.Start();                 // debounce slider drags
    }

    void FlushPending()
    {
        _saveTimer.Stop();
        if (_pending.Count == 0 && _late.Count == 0) return;
        static void Put(IniFile f, string s, string k, string v) { if (s == "fixed" && v.Length == 0) f.Remove(s, k); else f.Set(s, k, v); }   // empty = key no longer fixed
        try
        {
            Exception? late = null;
            foreach (var g in _late.GroupBy(x => x.File).ToList())
                try
                {
                    g.Key.Load();
                    foreach (var (f, s, k, v) in g) Put(f, s, k, v);
                    g.Key.Save();
                    _late.RemoveAll(x => x.File == g.Key);
                }
                catch (Exception ex) { late = ex; }            // the edits of the profile in use are saved all the same
            _ini.Load(); _slotIni.Load(); _lookIni.Load();
            var touched = new HashSet<IniFile>();
            foreach (var ((s, k), v) in _pending)
            {
                var f = FileFor(s, k);
                Put(f, s, k, v);
                touched.Add(f);
            }
            foreach (var f in touched) f.Save();
            _pending.Clear();
            if (late is not null) throw late;
            _saveFails = 0;
        }
        catch (Exception ex)
        {
            StatusText.Text = L.T("Couldn't save settings: ") + ex.Message;
            if (++_saveFails <= 20) _saveTimer.Start();        // v2.0.6 (review): try again by itself (it used to wait for the next change)
        }
    }

    int _saveFails;
    /// <summary>v2.0.6 (review): edits that couldn't be saved before another profile / preset came up, with the file they
    /// belong to (they used to land in the new one).</summary>
    readonly List<(IniFile File, string S, string K, string V)> _late = new();
    void ParkPending()
    {
        foreach (var ((s, k), v) in _pending.ToList())
        {
            var f = FileFor(s, k);
            if (f == _ini) continue;
            _late.Add((f, s, k, v)); _pending.Remove((s, k));
        }
    }

    void LoadValues()
    {
        _loading = true;
        try
        {
            _ini.Load(); _slotIni.Load(); _lookIni.Load();
            MigrateStaticEffect();
            string src = Get("keyboard", "base", "effect");
            (src == "follow" ? SrcFollow : src == "static" ? SrcStatic : src == "off" ? SrcOff : src == "onboard" ? SrcOnboard : SrcEffect).IsChecked = true;
            SelectTag(EffectBox, Get("effect", "name", "wave"));
            ShowColors(ShownEffect);                                       // v1.9.6: colour list + background
            BasePicker.Show(Get("keyboard", "base_color", "0040FF"), _app.RecentColors);
            SetSwatch(RippleColorBtn, Get("ripple", "color", "FFFFFF"));
            EffSpeed.Value = GetD("effect", "speed", 1.0);
            EffBright.Value = GetD("effect", "brightness", 100);
            EffReverse.IsChecked = GetB("effect", "reverse", false);
            EffBeam.Value = GetD("effect", "beam_width", 0.175);
            EffFps.Value = GetD("effect", "fps", 30);
            SelectTag(NumpadSide, Get("keyboard", "numpad", "auto"));
            SelectTag(LayoutBox, _iso ? "iso" : "ansi");
            LoadLabelLayouts();
            TrayAtSignIn.IsChecked = StartupManager.TrayAtSignIn;
            ClaymoreOnlyBox.IsChecked = GetB("input", "claymore_only", true);
            StuckGuardBox.IsChecked = GetB("input", "stuck_guard", true);
            LoadOpenRgbSettings();
            LoadProfiles();            string rm = Get("ripple", "mode", "auto");
            (rm == "color" ? RipColor : rm == "off" ? RipOff : RipAuto).IsChecked = true;
            ShowRippleSettings();
            RipSpeed.Value = GetD("ripple", "speed", 16); RipWidth.Value = GetD("ripple", "width", 1.6);
            RipLife.Value = GetD("ripple", "life", 0.9); RipStrength.Value = GetD("ripple", "strength", 1.0);
            RipBright.Value = GetD("ripple", "brightness", 100); FixedBright.Value = GetD("keyboard", "fixed_brightness", 100);   // v1.9.5
            string g = Get("battery", "gauge", "low");
            (g == "off" ? GaugeOff : g == "always" ? GaugeAlways : GaugeLow).IsChecked = true;
            GaugeLowLevel.Value = GetD("battery", "low", 20);
            BlackSleep.IsChecked = GetB("power", "black_on_sleep", true);
            BlackShutdown.IsChecked = GetB("power", "black_on_shutdown", true);
            PauseLocked.IsChecked = GetB("power", "pause_locked", true);
            BatHistory.IsChecked = GetB("battery", "history", true);            SelectTag(KbSleep, Get("power", "keyboard_sleep", "default")); ShowCableSleep(Get("power", "cable_sleep", "never"));
            SelectTag(KbSaving, Get("power", "power_saving", "default")); SelectTag(KbLowAlert, Get("power", "low_alert", "default"));
            ShowIndicator(Get("battery", "indicator", "default"));
            SelectTag(FollowIdleBox, Get("keyboard", "follow_idle", "hold"));
            SelectTag(WheelModeBox, Get("wheel", "mode", "volume"));
            ShowWheelHint();
            LoadWheelExtras();
            ShowControl(Get("keyboard", "control", "app") == "onboard");
            LoadFixed();
            LoadLookValues();
            LoadNewLights();           // v1.9.18 (MainWindow.Layers.cs)
            LoadMacroSets();
            LoadOnboard();
            MacrosEnabled.IsChecked = GetB("macros", "enabled", true);
            BlockAltTab.IsChecked = GetB("gaming", "block_alt_tab", false); BlockAltF4.IsChecked = GetB("gaming", "block_alt_f4", false);   // v1.9.11, per profile
            (_app.CloseToTray ? CloseTray : CloseExit).IsChecked = true;
            LoadStartup();
            UpdateLightingCards();
            UpdateHomeCards();
        }
        finally { _loading = false; }
    }

    static void SelectTag(ComboBox box, string tag)
    {
        foreach (ComboBoxItem it in box.Items) if (string.Equals((string)it.Tag, tag, StringComparison.OrdinalIgnoreCase)) { box.SelectedItem = it; return; }
        box.SelectedIndex = 0;
    }

    static void SetSwatch(Button b, string hex)
    {
        hex = hex.Trim().TrimStart('#');
        if (hex.Length != 6 || !int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out _)) hex = "FFFFFF";   // v2.0.4 (Neon review #12): a broken value can't stop the page loading
        b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + hex));
        b.ToolTip = "#" + hex.ToUpperInvariant();
        b.Content = "";
    }

    void UpdateLightingCards()
    {
        if (EffectCard is null) return;
        EffectCard.Visibility = SrcEffect.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        StaticCard.Visibility = SrcStatic.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        FollowHint.Visibility = SrcFollow.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        LightingPage.OffHint.Visibility = SrcOff.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        string eff = (EffectBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "wave";
        ShowEffectControls(eff);                                                   // MainWindow.Effects.cs (v1.9.5)
    }

    // ---- who runs the keyboard: Claymore II Control or the onboard memory ([keyboard] control) ------------------
    void ShowControl(bool onboard)
    {
        bool was = _loading; _loading = true;
        (onboard ? CtlOnboardHome : CtlAppHome).IsChecked = true;
        LightingModeNote.Visibility = onboard ? Visibility.Visible : Visibility.Collapsed;
        _loading = was;
    }

    void SetControl(bool onboard)
    {
        Set("keyboard", "control", onboard ? "onboard" : "app");
        FlushPending();
        ShowControl(onboard);
        _ = RefreshStatus();
    }

    internal void Control_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        SetControl(sender == CtlOnboardHome);
    }

    internal void UseAppControl_Click(object sender, RoutedEventArgs e) => SetControl(false);

    internal void Source_Changed(object sender, RoutedEventArgs e)
    {
        UpdateLightingCards();
        if (!_loading && SrcFollow.IsChecked == true && Get("keyboard", "base", "effect") is var was && was != "follow") Set("keyboard", "before_sync", was);   // v2.0.6
        Set("keyboard", "base", SrcFollow.IsChecked == true ? "follow" : SrcStatic.IsChecked == true ? "static" : SrcOff.IsChecked == true ? "off" : SrcOnboard.IsChecked == true ? "onboard" : "effect");
        if (SrcFollow.IsChecked == true) _ = RefreshOpenRgbStatus();
    }

    // ---- OpenRGB (sync) ------------------------------------------------------------------------
    bool _orgbBusy;

    async Task RefreshOpenRgbStatus()
    {
        if (_orgbBusy || OrgbStatus is null) return;
        var st = await _bridge.StatusAsync();
        bool configured = false, visible = false, reachable = false;
        await Task.Run(async () =>
        {
            using var c = await OpenRGBClient.ConnectAsync(6);
            if (c is null) return;
            reachable = true;
            try { configured = c.IsConfigured(); visible = c.DeviceVisible(); } catch { }
        });
        OrgbAdd.IsEnabled = reachable && !configured;
        OrgbRemove.IsEnabled = reachable && configured;
        // v1.9.17 (U2): missing vs. not running, with a button for each
        bool installed = !reachable && await Task.Run(() => OpenRgbLocator.FindExe(_app) is not null);
        var lp = LightingPage;
        lp.OrgbOpen.Visibility = reachable ? Visibility.Collapsed : Visibility.Visible;
        lp.OrgbOpen.Content = installed ? OrgbButtonText() : L.T("Get OpenRGB");
        lp.OrgbAdd.Visibility = lp.OrgbRemove.Visibility = reachable ? Visibility.Visible : Visibility.Collapsed;
        OrgbStatus.Text = !reachable
            ? (installed ? L.T("OpenRGB isn't running. Open it and select SDK Server tab › Start Server.") : L.T("OpenRGB isn't installed. Download and install it for free, then return here."))
            : !configured ? L.T("OpenRGB is running. The keyboard isn't added yet.")
            : !visible ? L.T("Keyboard added — OpenRGB is still detecting it…")
            : st.Sync ? L.T("✔ Synced: OpenRGB is sending colours to the keyboard right now.")
            : L.T("OpenRGB isn't sending lighting yet. In OpenRGB, select “ASUS ROG Claymore II” and choose an effect or colour.");
    }

    internal async void OrgbOpen_Click(object sender, RoutedEventArgs e)
    {
        if (OpenRgbLocator.FindExe(_app) is null)
        {
            try { Process.Start(new ProcessStartInfo("https://openrgb.org/releases.html") { UseShellExecute = true }); } catch { }
            return;
        }
        OpenOpenRGB_Click(sender, e);
        await Task.Delay(4000);                  // give OpenRGB time to start its SDK server
        await RefreshOpenRgbStatus();
    }

    internal async void OrgbAdd_Click(object sender, RoutedEventArgs e)
    {
        _orgbBusy = true; OrgbAdd.IsEnabled = false; OrgbStatus.Text = L.T("Adding the keyboard to OpenRGB…");
        string result = await Task.Run(async () =>
        {
            using (var c6 = await OpenRGBClient.ConnectAsync(6))
            {
                if (c6 is null) return L.T("Couldn't reach OpenRGB.");
                c6.AddDevice();
            }
            for (int i = 0; i < 30; i++)                         // OpenRGB rescans; wait for the device (max ~30 s)
            {
                await Task.Delay(1000);
                using var c5 = await OpenRGBClient.ConnectAsync(5);
                if (c5 is not null && c5.DeviceVisible()) return c5.ConfigureMatrix() ? "" : L.T("Added, but the 21 x 7 grid couldn't be set.");
            }
            return L.T("Added, but OpenRGB hasn't shown the device yet — check OpenRGB's device list.");
        });
        _orgbBusy = false;
        if (result.Length > 0) { OrgbStatus.Text = result; return; }
        await RefreshOpenRgbStatus();
    }

    internal async void OrgbRemove_Click(object sender, RoutedEventArgs e)
    {
        _orgbBusy = true; OrgbRemove.IsEnabled = false; OrgbStatus.Text = L.T("Removing the keyboard from OpenRGB…");
        await Task.Run(async () => { using var c = await OpenRGBClient.ConnectAsync(6); c?.RemoveDevice(); });
        await Task.Delay(2000);
        _orgbBusy = false;
        await RefreshOpenRgbStatus();
    }

    internal void Effect_Changed(object sender, SelectionChangedEventArgs e)
    {
        UpdateLightingCards();
        if (_loading || EffectBox.SelectedItem is not ComboBoxItem { Tag: string t }) return;
        var w = EffectSwitch(t);                       // v1.9.6: speed / size / reverse per effect
        foreach (var (s, k, v) in w) Set(s, k, v);
        Set("effect", "name", t);
        _loading = true;
        try
        {
            EffSpeed.Value = GetDv(w, "speed", 1.0);
            EffBeam.Value = GetDv(w, "beam_width", 0.175);
            EffReverse.IsChecked = w.Any(x => x.k == "reverse" && x.v == "true");
        }
        finally { _loading = false; }

        static double GetDv((string s, string k, string v)[] w, string key, double def) =>
            double.TryParse(w.FirstOrDefault(x => x.k == key).v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : def;
    }

    internal void Slider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (sender is not Slider { Tag: string tag } s) return;
        var p = tag.Split(':');
        Set(p[0], p[1], s.Value.ToString(p[2], CultureInfo.InvariantCulture));
    }

    internal void Check_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: string tag } c) { var p = tag.Split(':'); Set(p[0], p[1], c.IsChecked == true ? "true" : "false"); }
    }

    // v1.9.7 (user): lights off after n minutes on the USB cable (the bridge's own timer; the keyboard never sleeps there)
    void ShowCableSleep(string v)
    {
        bool was = _loading; _loading = true;
        if (int.TryParse(v, out int m) && m > 0 && !CableSleep.Items.Cast<ComboBoxItem>().Any(i => (string)i.Tag == v))
            CableSleep.Items.Insert(CableSleep.Items.Count - 1, new ComboBoxItem { Tag = v, Content = m == 1 ? L.T("1 minute") : L.F($"{m} minutes") });
        SelectTag(CableSleep, v);
        _loading = was;
    }

    internal void CableSleep_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || CableSleep.SelectedItem is not ComboBoxItem { Tag: string t }) return;
        if (t != "custom") { Set("power", "cable_sleep", t); return; }
        string old = Get("power", "cable_sleep", "never");
        var d = new InputDialog(L.T("Plugged in: lights off after"), L.T("Minutes without input (1–240):"), int.TryParse(old, out _) ? old : "20",
            n => int.TryParse(n, out int x) && x >= 1 && x <= 240 ? null : L.T("Type a number of minutes from 1 to 240.")) { Owner = this };
        string v = d.ShowDialog() == true ? int.Parse(d.Value).ToString() : old;
        if (v != old) Set("power", "cable_sleep", v);
        ShowCableSleep(v);
    }

    internal void Combo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox { Tag: string tag } c && c.SelectedItem is ComboBoxItem { Tag: string v }) { var p = tag.Split(':'); Set(p[0], p[1], v); }
        if (sender == IndicatorBox) IndicatorChanged();
    }

    // v1.9.6 (user): "Follows the lighting" + a checkbox -> "lighting_levels" = lighting colours, lit bars = charge
    string IndicatorChoice() => IndicatorBox.SelectedItem is ComboBoxItem { Tag: string t }
        ? (t == "lighting" && IndicatorLevelsBox.IsChecked == true ? "lighting_levels" : t) : "default";

    void ShowIndicator(string v)
    {
        bool was = _loading; _loading = true;
        if (v == "lighting_levels") IndicatorLevelsBox.IsChecked = true;
        else if (v == "lighting") IndicatorLevelsBox.IsChecked = false;
        // v1.9.6 (user): "Leave as it is" removed; an old "default" shows as the keyboard's own level (nothing is written until changed)
        SelectTag(IndicatorBox, v == "lighting_levels" ? "lighting" : v == "default" ? "battery" : v);
        ShowIndicatorParts();
        _loading = was;
    }

    /// <summary>Description, "show the charge" checkbox, steps and colours for the chosen battery-bar mode.</summary>
    void ShowIndicatorParts()
    {
        string t = (IndicatorBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "battery";
        bool levels = t == "levels", charge = t == "lighting" && IndicatorLevelsBox.IsChecked == true;
        IndicatorLevelsBox.Visibility = t == "lighting" ? Visibility.Visible : Visibility.Collapsed;
        LightingPage.BarColorsPanel.Visibility = levels ? Visibility.Visible : Visibility.Collapsed;
        LightingPage.BarStepsPanel.Visibility = levels || charge ? Visibility.Visible : Visibility.Collapsed;
        var st = BarSteps();
        IndicatorHint.Text = t switch
        {
            "battery" => L.T("The keyboard controls the bars based on battery level: 4 bars over 75%, 3 bars at 75–51%, 2 bars at 50–26%, ")
                + L.T("1 bar at 25% or less (not tested on the keyboard; this threshold can't be changed). The ASUS manual says the keyboard logo pulses red below 25%."),
            "lighting" => charge
                ? L.F($"The bars use the lighting colours. The number lit shows the battery level: 4 bars over {st[0]}%, 3 bars at {st[0]}–{st[1] + 1}%, 2 bars at {st[1]}–{st[2] + 1}%, 1 bar at {st[2]}% or less.")
                : L.T("The bars show the lighting's colours, like the rest of the keyboard."),
            "levels" => L.T("Claymore II Control lights the bars itself, in these colours:"),
            "off" => L.T("All 4 bars stay off, regardless of the lighting effect."),
            _ => "",
        };
    }

    void IndicatorChanged()
    {
        ShowIndicatorParts();
        if (_loading) return;
        string v = IndicatorChoice();
        Set("battery", "indicator", v);
        if (v is "battery" or "levels" or "lighting_levels") Set("battery", "indicator_on", v);
    }

    internal void IndicatorLevels_Click(object sender, RoutedEventArgs e) => IndicatorChanged();

    /// <summary>v1.9.3: what "battery level on the bars" means in this profile: the keyboard's own level or my colours.</summary>
    string IndicatorOn() => Get("battery", "indicator_on", "battery") is { } v && v is "levels" or "lighting_levels" ? v : "battery";

    internal void RippleMode_Changed(object sender, RoutedEventArgs e)
    {
        Set("ripple", "mode", RipColor.IsChecked == true ? "color" : RipOff.IsChecked == true ? "off" : "auto");
        ShowRippleSettings();
    }

    /// <summary>v1.9.5 (user): ripple settings show only while ripples are on; the colour only for "Custom colour".</summary>
    void ShowRippleSettings()
    {
        if (LightingPage?.RippleSettings is not { } g) return;
        g.Visibility = RipOff.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
        // v1.9.17: the colour row only for "Custom colour" (contrast mode picks its own colour)
        LightingPage.RipColorLabel.Visibility = LightingPage.RipColorRow.Visibility = RipColor.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void Gauge_Changed(object sender, RoutedEventArgs e) =>
        Set("battery", "gauge", GaugeOff.IsChecked == true ? "off" : GaugeAlways.IsChecked == true ? "always" : "low");

    internal void PickColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } b) return;
        var cur = (b.Background as SolidColorBrush)?.Color ?? Colors.White;
        var p = tag.Split(':');
        string what = tag switch { "effect:background" => LightingPage.BgLabel.Text, "ripple:color" => L.T("Ripple colour"), "locks:color" => L.T("Lock-key light colour"), "mic:color" => L.T("Mic mute colour"),
                                   _ when tag.StartsWith("langlight:") => L.T("Typing language colour"), _ => L.T("Solid colour") };
        // live preview: the keyboard shows the colour while you pick (cancel puts the old one back)
        string? rec = RecommendFor(tag);                  // v1.9.6: background / ripple colour that goes with the effect
        var dlg = new ColorPickerWindow(cur, _app.RecentColors, what, recommended: rec,
                                        recommendedWhy: tag == "effect:background" ? L.T("Background colour for the effect") : L.T("Goes with your effect colours"))
                  { Owner = this, Preview = c => Set(p[0], p[1], ColorPickerWindow.Hex(c)) };
        if (dlg.ShowDialog() != true) { FlushPending(); return; }
        string hex = ColorPickerWindow.Hex(dlg.SelectedColor);
        SetSwatch(b, hex);
        Set(p[0], p[1], hex);
        FlushPending();
        if (tag is "effect:background" or "ripple:color") ShowColors(ShownEffect);
        _app.RecentColors.Remove(hex);
        _app.RecentColors.Insert(0, hex);
        if (_app.RecentColors.Count > 16) _app.RecentColors.RemoveRange(16, _app.RecentColors.Count - 16);
        _app.Save();
    }

    // ---- macros ----------------------------------------------------------------------------------
    internal void MacrosEnabled_Click(object sender, RoutedEventArgs e) => Set("macros", "enabled", MacrosEnabled.IsChecked == true ? "true" : "false");

    void RefreshMacroList()
    {
        UpdateMacroRemove();
        MacroList.Items.Clear();
        // v1.9.2 (mockup 2): rows in words ("PageDown → remapped to Tab"), the key name in the Tag
        var kini = KeysIni();
        var holds = kini.Entries("hold").ToDictionary(e => e.Key, e => e.Value, StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in kini.Entries("keys"))
            MacroList.Items.Add(MacroRow(k, Cap(DescribeAction(v)) + (holds.TryGetValue(k, out var h) ? L.T(", held: ") + DescribeAction(h) : "")));
        // v1.12 F5: keys with only a hold job (a tap types the key itself)
        foreach (var (k, h) in holds)
            if (kini.Get("keys", k) is null)
                MacroList.Items.Add(MacroRow(k, L.T("held: ") + DescribeAction(h)));
        MacrosPage.MacroListEmpty.Visibility = MacroList.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateKeyTips();
    }

    /// <summary>v1.23 (review: the actions were cut off under a sideways scrollbar): one row = the key in Bold in its own
    /// column, the action cut with "…" in the rest; the whole text is the tooltip.</summary>
    static ListBoxItem MacroRow(string key, string action)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var kt = new TextBlock { Text = KeyWord(key), FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var at = new TextBlock { Text = action, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(at, 1);
        g.Children.Add(kt); g.Children.Add(at);
        return new ListBoxItem { Tag = key, Content = g, ToolTip = $"{KeyWord(key)} → {action}", HorizontalContentAlignment = HorizontalAlignment.Stretch };
    }

    static string KeyWord(string k) => k switch { "WheelUp" => L.T("Wheel up"), "WheelDown" => L.T("Wheel down"), _ => k };

    /// <summary>v1.9.11 (user: "use caps when start of the sentence"): first letter upper case, for word fragments
    /// shown on their own line (the same fragments stay lower case inside sentences).</summary>
    internal static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    /// <summary>A [keys] entry in words for the "Changed Keys" list.</summary>
    static string DescribeAction(string a)
    {
        if (a.TrimStart().StartsWith("hw:", StringComparison.OrdinalIgnoreCase)) return DescribeAction(a.Trim()[3..]) + L.T(" (on the keyboard)");   // v1.9.11
        string t = MacroTypeOf(a);
        int c = a.IndexOf(':');
        string v = c > 0 ? a[(c + 1)..].Trim() : "";
        static string Cut(string x) => x.Length > 28 ? x[..27] + "…" : x;
        return t switch
        {
            "key" => L.T("acts as ") + (v.Length > 0 ? v : a.Trim()),
            "other" => L.F($"sends {v.ToUpperInvariant()} (for other apps)"),
            "text" => L.F($"types “{Cut(v)}”"),
            "seq" => MacroRecorderWindow.Describe(v),
            "run" => L.T("opens ") + Cut(System.IO.Path.GetFileName(v.TrimEnd('/', '\\')) is { Length: > 0 } f ? f : v),
            "media" => L.T("media: ") + v switch
            {
                "playpause" => "play / pause", "next" => L.T("next track"), "prev" => L.T("previous track"), "stop" => "stop",
                "mute" => "mute", "volup" => L.T("volume up"), "voldown" => L.T("volume down"), "micmute" => "microphone mute on / off", _ => v
            },
            "wheel" => L.T("wheel: ") + v,
            "mouse" => v switch { "left" => L.T("left mouse button"), "right" => L.T("right mouse button"), "middle" => L.T("middle mouse button"), "back" => L.T("mouse back button"), "forward" => L.T("mouse forward button"), _ => L.T("mouse: ") + v },
            "focus" => L.T("focus timer: ") + FocusJobLabel(v).ToLowerInvariant(),
            "mic" => L.T("toggle microphone mute on / off"),
            "disabled" => L.T("turned off"),
            "own" => L.T("keyboard's own function"),
            "default" => "default",
            _ => Cut(a.Trim())
        };
    }

    internal void MacroList_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (MacroList.SelectedItem is not ListBoxItem { Tag: string k }) return;
        if (k is "WheelUp" or "WheelDown") { SelectTag(WheelDirBox, k); MacroKey.SelectedItem = "Wheel"; ShowMacro(); }
        else MacroKey.SelectedItem = k;
    }

    internal void MacroKey_Changed(object sender, SelectionChangedEventArgs e) => ShowMacro();

    /// <summary>The [keys] entry being edited: the selected key, or for "Wheel" the chosen direction.</summary>
    string? EditKey => MacroKey.SelectedItem is "Wheel" ? (WheelDirBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "WheelUp" : MacroKey.SelectedItem as string;

    internal void WheelDir_Changed(object sender, SelectionChangedEventArgs e) { if (MacroKey is not null && MacroKey.SelectedItem is "Wheel") ShowMacro(); }

    /// <summary>v1.23 (owner): Remove only shows while the picked key has something to remove (a job or a hold job).</summary>
    void UpdateMacroRemove()
    {
        bool has = EditKey is string k && (!string.IsNullOrWhiteSpace(KeysIni().Get("keys", k)) || !string.IsNullOrWhiteSpace(KeysIni().Get("hold", k)));
        MacrosPage.MacroRemoveBtn.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        MacrosPage.MacroOnKeyboard.Margin = new Thickness(has ? 16 : 8, 0, 0, 0);
    }

    /// <summary>v1.23 (owner): the ✕ next to the key list - no key picked, as when the page opens.</summary>
    internal void MacroKeyClear_Click(object sender, RoutedEventArgs e)
    {
        MacroList.SelectedItem = null;
        MacroKey.SelectedItem = null;
    }

    void ShowMacro()
    {
        StopRecording();
        // v1.19 (user): on Macros the key being edited has the accent outline on the map (gone again on a tab / page change)
        if (_page == "Macros" && !_groupMode)
        {
            _sel.Clear();
            if (MacroKey.SelectedItem is string s && s != "Wheel") _sel.Add(s);
            ResetKeyBorders();
        }
        bool picked = MacroKey.SelectedItem is string;                 // v1.9.2: the editor appears once a key is picked
        MacrosPage.MacroEmpty.Visibility = picked ? Visibility.Collapsed : Visibility.Visible;
        MacrosPage.MacroEditRows.Visibility = picked ? Visibility.Visible : Visibility.Collapsed;
        MacrosPage.MacroSaved.Text = "";
        MacrosPage.MacroKeyClear.Visibility = picked ? Visibility.Visible : Visibility.Collapsed;
        UpdateMacroRemove();
        if (MacroKey.SelectedItem is not string sel || EditKey is not string key) return;
        string a = KeysIni().Get("keys", key) ?? "";
        bool onKb = a.TrimStart().StartsWith("hw:", StringComparison.OrdinalIgnoreCase);     // v1.9.11 stored in the keyboard
        if (onKb) a = a.Trim()[3..];
        MacroOnKeyboard.IsChecked = onKb;
        MacroOnKeyboard.Visibility = KeyboardLayout.IsSpecial(sel) || sel == "Wheel" ? Visibility.Collapsed : Visibility.Visible;
        ShowMacroFixed(key);
        // the logo and the indicator bars are lights without a key: only their colour can be set; the wheel has
        // a mode, and macros only in "Own macros" mode
        bool lightOnly = KeyboardLayout.LightOnly.Contains(sel), wheel = sel == "Wheel";
        bool macroRows = !lightOnly && (!wheel || WheelMode == "macros");
        var mv = macroRows ? Visibility.Visible : Visibility.Collapsed;
        MacroActionLabel.Visibility = MacroTypeChips.Visibility = MacroValueLabel.Visibility = MacroValueRow.Visibility = MacroButtons.Visibility = mv;
        // v1.12 F5: tap / hold for the keys of the key table (not M1-M4, the wheel or lights)
        _holdShown = KeysIni().Get("hold", key) ?? "";
        ShowHold(_holdShown);
        WheelLabel.Visibility = WheelEditPanel.Visibility = wheel ? Visibility.Visible : Visibility.Collapsed;
        WheelDirBox.Visibility = WheelMode == "macros" ? Visibility.Visible : Visibility.Collapsed;
        WheelEditNote.Text = WheelMode == "macros" ? "" :
            L.F($"The wheel is set to “{(WheelModeBox.SelectedItem as ComboBoxItem)?.Content}” in this profile; pick “Shortcut or macro per direction” to give it your own shortcuts.");
        MacroColourLabel.Visibility = MacroColourRow.Visibility = wheel || KeyboardLayout.IsSpecial(sel) ? Visibility.Collapsed : Visibility.Visible;
        MacroLightNote.Visibility = lightOnly ? Visibility.Visible : Visibility.Collapsed;
        MacroLightNote.Text = LightNoteText;
        MacroColourLabel.Text = lightOnly ? L.T("Colour") : L.T("Key colour");
        // M1–M4: without a macro they do nothing (or their wheel job); "Keyboard's own" gives back their media function
        string? media = MKeyMedia(key);
        MacroTypeOwn.Visibility = media is null ? Visibility.Collapsed : Visibility.Visible;
        MacroTypeOwn.Content = L.F($"Keyboard's own ({media})");
        MacroTypeDefault.Content = media is null ? L.T("Default (normal key action)")
            : BuiltInAction(key) is string job && job != "nothing" ? L.F($"Default ({job})") : L.T("Nothing (no macro)");
        int c = a.IndexOf(':');
        string type = MacroTypeOf(a);
        if (type == "own" && media is null) type = "default";
        _shownType = type; _shownValue = c > 0 ? a[(c + 1)..].Trim() : "";
        SelectTag(MacroType, type);
        MacroValue.Text = _shownValue;
        if (type == "media") SelectTag(MacroMedia, MacroValue.Text);
        if (type == "mouse") SelectTag(MacroMouse, MacroValue.Text.ToLowerInvariant());
        if (type == "other") SelectTag(MacroOther, MacroValue.Text.ToUpperInvariant());
        if (type == "focus") SelectTag(MacroFocus, MacroValue.Text.ToLowerInvariant());
        if (type == "wheel") { InitWheelUi(); SelectTag(MacroWheelAct, MacroValue.Text.ToLowerInvariant()); }
        MacroType_Changed(MacroType, null!);           // refresh the hint (M3 / M4 have a built-in job)
        BuildMacroChips();
        // highlight the selected key on the preview
        ResetKeyBorders();
        int idx = KeyboardLayout.LightIndex(sel);
        if (_keys.TryGetValue(idx, out var kb)) { kb.border.BorderBrush = Brushes.White; kb.border.BorderThickness = new Thickness(2); }
        if (_specialTiles.TryGetValue(sel, out var st)) { st.BorderBrush = Brushes.White; st.BorderThickness = new Thickness(2); }
    }

    static string LightNoteText => L.T("This light has no key, so you can't assign it a macro. Set its colour under Lighting › Key Colours or leave it to match the lighting effect. For the battery bars, select “Follows the lighting” to match the effect.");

    /// <summary>The editor's action type of a [keys] entry: default (none), own, disabled, key, text, run, media, wheel.</summary>
    static string MacroTypeOf(string a)
    {
        a = a.Trim();
        if (a.Length == 0 || a.Equals("none", StringComparison.OrdinalIgnoreCase)) return "default";
        if (a.Equals("disabled", StringComparison.OrdinalIgnoreCase)) return "disabled";
        if (a.Equals("own", StringComparison.OrdinalIgnoreCase)) return "own";
        int c = a.IndexOf(':');
        // v1.9.8: a remap to F13-F24 (keys no real key sends) = "Key for other programs"
        if (c > 0 && a[..c].Trim().Equals("key", StringComparison.OrdinalIgnoreCase) && IsOtherKey(a[(c + 1)..].Trim())) return "other";
        return c > 0 ? a[..c].Trim().ToLowerInvariant() : "key";
    }

    static bool IsOtherKey(string v) => v.Length is 3 && v[0] is 'F' or 'f' && int.TryParse(v[1..], out int n) && n is >= 13 and <= 24;

    // ---- v1.9.4: action chips mirror the hidden MacroType list (same items, short labels, full name for screen readers)
    bool _chipSync;

    void BuildMacroChips()
    {
        _chipSync = true;
        try
        {
            MacroTypeChips.Items.Clear();
            foreach (ComboBoxItem it in MacroType.Items)
            {
                if (it.Visibility != Visibility.Visible) continue;
                string tag = (string)it.Tag, full = it.Content?.ToString() ?? tag;
                string label = tag switch
                {
                    "default" => full.StartsWith(L.T("Nothing")) ? L.T("Nothing") : L.T("Default"), "own" => L.T("Keyboard's own"), "key" => L.T("Key or shortcut"),
                    "text" => L.T("Text"), "seq" => L.T("Recorded"), "run" => L.T("Open"), "media" => L.T("Media"), "mouse" => L.T("Mouse"), "other" => L.T("For other apps"), "wheel" => L.T("Wheel"), "focus" => L.T("Focus timer"), "disabled" => L.T("Off"), _ => full
                };
                var chip = new ListBoxItem { Content = label, Tag = it, ToolTip = full };
                System.Windows.Automation.AutomationProperties.SetName(chip, full);
                MacroTypeChips.Items.Add(chip);
                if (MacroType.SelectedItem == it) MacroTypeChips.SelectedItem = chip;
            }
        }
        finally { _chipSync = false; }
    }

    internal void MacroTypeChips_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_chipSync || MacroTypeChips.SelectedItem is not ListBoxItem { Tag: ComboBoxItem it }) return;
        MacroType.SelectedItem = it;           // MacroType_Changed does the rest
    }

    string _shownType = "default", _shownValue = "";     // the saved action of the key on show, for the type switch

    internal void MacroType_Changed(object sender, SelectionChangedEventArgs e)
    {
        string t = (MacroType.SelectedItem as ComboBoxItem)?.Tag as string ?? "key";
        // another type picked: the value box shows the saved value of that type, or nothing (not the old type's text)
        if (e is not null && t is "key" or "text" or "run" or "seq") MacroValue.Text = t == _shownType ? _shownValue : "";
        MacroValue.Visibility = t is "media" or "mouse" or "focus" or "disabled" or "default" or "own" or "wheel" or "other" or "seq" ? Visibility.Collapsed : Visibility.Visible;
        // v1.9.19: text fields (F8) and the recorder (F7); a recorded macro or a text with fields can't be stored on the keyboard
        if (MacroField is not null) MacroField.Visibility = t == "text" ? Visibility.Visible : Visibility.Collapsed;
        if (MacroSteps is not null) MacroSteps.Visibility = t == "seq" ? Visibility.Visible : Visibility.Collapsed;
        if (MacroOnKeyboard is not null && MacroKey.SelectedItem is string selKey)
            MacroOnKeyboard.Visibility = t is "seq" or "text" or "run" || KeyboardLayout.IsSpecial(selKey) || selKey == "Wheel" || HoldPicked ? Visibility.Collapsed : Visibility.Visible;
        if (MacrosPage?.MacroHoldRow is not null) ShowHoldRow();
        if (MacroOther is not null) MacroOther.Visibility = t == "other" ? Visibility.Visible : Visibility.Collapsed;
        if (t == "other" && MacroOther is { SelectedIndex: < 0 }) MacroOther.SelectedIndex = 0;
        if (MacroWheelAct is not null) MacroWheelAct.Visibility = t == "wheel" ? Visibility.Visible : Visibility.Collapsed;
        if (t == "wheel") InitWheelUi();
        MacroRecord.Visibility = MacroPick.Visibility = t == "key" ? Visibility.Visible : Visibility.Collapsed;
        if (t != "key") StopRecording();
        MacroMedia.Visibility = t == "media" ? Visibility.Visible : Visibility.Collapsed;
        if (MacroMouse is not null) MacroMouse.Visibility = t == "mouse" ? Visibility.Visible : Visibility.Collapsed;
        if (t == "mouse" && MacroMouse is { SelectedIndex: < 0 }) MacroMouse.SelectedIndex = 0;
        if (MacroFocus is not null) MacroFocus.Visibility = t == "focus" ? Visibility.Visible : Visibility.Collapsed;
        MacroValueHint.Text = Cap(t switch
        {
            "key" => "",
            "text" => L.T("typed as written; fields are filled in"),
            "seq" => MacroValue.Text.Trim().Length == 0 ? L.T("nothing recorded yet") : MacroRecorderWindow.Describe(MacroValue.Text.Trim()),
            "run" => L.T(@"e.g. notepad.exe, C:\Games\game.exe, https://…"),
            "default" => EditKey is string k && BuiltInAction(k) is string b
                ? (b == "nothing" ? L.T("the key does nothing (Save removes a macro)") : L.F($"built in: {b} (Save removes a macro)"))
                : L.T("no macro: the key works normally (Save removes a macro)"),
            "own" => L.T("the keyboard's built-in media function"),
            "focus" => L.T("controls the timer on the Focus page"),
            "other" => L.T("no standard key sends this input: assign it to an action in a game, OBS, Discord, AutoHotkey…"),
            "mouse" => L.T("holds the mouse button down until you release the key"),
            "wheel" => L.T("next mode / hold use the wheel's settings (Key: Wheel)"),
            _ => ""
        });
    }

    // ---- numpad wheel mode ([wheel] mode, per profile) -------------------------------------------------
    string WheelMode => (WheelModeBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "volume";

    internal void WheelMode_Changed(object sender, SelectionChangedEventArgs e)
    {
        ShowWheelHint();
        if (MacroKey is not null && MacroKey.SelectedItem is "Wheel") ShowMacro();
        if (_loading || WheelModeBox.SelectedItem is null) return;
        Set("wheel", "mode", WheelMode);
        FlushPending();
        UpdateKeyTips();
    }

    void ShowWheelHint()
    {
        if (WheelHint is null) return;
        WheelShortcutRow.Visibility = WheelMode == "macros" ? Visibility.Visible : Visibility.Collapsed;
        WheelHint.Text = L.F($"Saved in {SlotStore.Label(_slot)}. ") + WheelMode switch
        {
            "volume" => L.T("The wheel adjusts Windows volume directly."),
            "scroll" => L.T("Turn the wheel to scroll the window under the pointer. The wheel no longer changes volume."),
            "hscroll" => L.T("Turn the wheel to scroll sideways in timelines, spreadsheets and wide pages (up = left, like Shift + mouse wheel). The wheel no longer changes volume."),
            "zoom" => L.T("Turn the wheel to zoom in and out in browsers and most apps (like Ctrl + mouse wheel). The wheel no longer changes volume."),
            "brightness" => L.T("Changes the brightness of the monitor under the mouse over DDC/CI (most external monitors; turn DDC/CI on in the monitor's menu). Not tested yet."),
            _ => L.T("Pick a ready-made pair, or pick a direction and give it a shortcut / macro below and Save; the keyboard's volume change is switched off.")
        } + L.T(" Requires “Macros and key assignments” to be on.");
    }

    // ---- preview tooltips: what each key does -----------------------------------------------------------
    /// <summary>What a key does, in words ("Macro: …", "Default", "Does nothing", "Keyboard's own: …").</summary>
    string KeyDoes(IniFile keys, string name)
    {
        string a = keys.Get("keys", name) ?? "";
        string held = keys.Get("hold", name) is { Length: > 0 } h ? "\n" + L.T("When held: ") + DescribeAction(h) : "";   // v1.12 F5
        return (a.Equals("own", StringComparison.OrdinalIgnoreCase) && MKeyMedia(name) is string m ? L.T("Keyboard's own: ") + m
            : a.Length > 0 ? L.T("Macro: ") + a : BuiltInAction(name) is string b ? (b == "nothing" ? L.T("Does nothing") : L.T("Default: ") + b) : L.T("Default")) + held;
    }

    void UpdateKeyTips()
    {
        if (MacroKey is null) return;
        IniFile keys; try { keys = KeysIni(); } catch { return; }
        string Tip(string name)
        {
            string label = KeyboardLayout.SpecialLabel(name) ?? KeyboardLayout.Label(name);
            if (name == "Wheel")
            {
                string mode = (WheelModeBox.SelectedItem as ComboBoxItem)?.Content as string ?? "Volume";
                if (WheelMode != "macros") return L.F($"Numpad wheel\n{mode}\nClick to change");
                return L.F($"Numpad wheel — custom macros\nUp: {keys.Get("keys", "WheelUp") ?? "—"}\nDown: {keys.Get("keys", "WheelDown") ?? "—"}\nClick to edit");
            }
            string fix = _fixed.TryGetValue(name, out var hex) ? L.F($"\nPer-key colour #{hex}") : "";
            return $"{label}\n" + KeyDoes(keys, name) + fix + L.T("\nClick to edit");
        }
        foreach (var (_, (b, _)) in _keys) if (b.Tag is string n && !KeyboardLayout.LightOnly.Contains(n)) b.ToolTip = Tip(n);
        // an "M" badge on every key with a macro or remap (M1-M4 also for "Keyboard's own"): what is assigned, at a glance
        foreach (var (n, bd) in _badges)
        {
            bd.mac.Visibility = (keys.Get("keys", n) ?? "").Length > 0 || (keys.Get("hold", n) ?? "").Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        foreach (var (n, b) in _specialTiles) b.ToolTip = Tip(n);
        UpdateWheelBadge();
    }

    internal void KeyboardCheck_Click(object sender, RoutedEventArgs e)
    {
        FlushPending();
        new KeyboardCheckWindow(_bridge, k => KeysIni().Get("keys", k)) { Owner = this }.ShowDialog();
        _ = RefreshStatus();
    }

    // ---- recording a key / combination for "Remap to key / combo" -------------------------------------
    bool _recording;
    readonly List<string> _recMods = new();

    void FillMacroPick()
    {
        MacroPick.Items.Clear();
        MacroPick.Items.Add(new ComboBoxItem { Content = L.T("Pick a key…"), IsEnabled = false });
        string group = "";
        foreach (var (name, _, g) in KeyNames.All)
        {
            if (g != group) { group = g; MacroPick.Items.Add(new ComboBoxItem { Content = "— " + g + " —", IsEnabled = false }); }
            // punctuation / digits / letters: also show what the key types on this PC's Windows layout (e.g. Semicolon = Ş)
            string? local = g is "Punctuation" or "Letters" or "Digits" ? KeyboardLayout.VkLabel(KeyNames.All.First(k => k.Name == name).Vk) : null;
            string shown = local is null || string.Equals(local, name, StringComparison.OrdinalIgnoreCase) ? name : $"{name}   ({local})";
            MacroPick.Items.Add(new ComboBoxItem { Content = shown, Tag = name });
        }
        MacroPick.SelectedIndex = 0;
    }

    internal void MacroPick_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (MacroPick.SelectedItem is not ComboBoxItem { Tag: string name }) return;
        // after a modifier the picked key joins the combination; otherwise it replaces the value
        var parts = MacroValue.Text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        bool join = parts.Count > 0 && parts.All(p => KeyNames.ComboModifier(p) is not null) && !parts.Contains(name);
        MacroValue.Text = join ? string.Join("+", parts.Append(name)) : name;
        MacroPick.SelectedIndex = 0;
    }

    internal async void MacroRecord_Click(object sender, RoutedEventArgs e)
    {
        if (_recording) { StopRecording(); return; }
        _recording = true; _recMods.Clear();
        MacroRecord.Content = L.T("Press keys… (Esc cancels)");
        MacroValue.Text = "";
        // the bridge would otherwise run an existing macro instead of letting the key through
        await _bridge.CommandAsync("PAUSE 1");
        Keyboard.Focus(MacroRecord);
    }

    void StopRecording()
    {
        if (!_recording) return;
        _recording = false;
        MacroRecord.Content = L.T("Record");
        _ = _bridge.CommandAsync("PAUSE 0");
    }

    static int VkOf(KeyEventArgs e) => KeyInterop.VirtualKeyFromKey(e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key);

    void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_recording) return;
        e.Handled = true;
        if (e.Key == Key.Escape && _recMods.Count == 0) { StopRecording(); return; }
        if (KeyNames.FromVk(VkOf(e)) is not { } name) return;
        if (KeyNames.ComboModifier(name) is { } mod)
        {
            if (!_recMods.Contains(mod)) _recMods.Add(mod);
            MacroValue.Text = string.Join("+", _recMods) + "+…";
            _lastModName = name;
            return;
        }
        MacroValue.Text = string.Join("+", _recMods.Append(name));
        StopRecording();
    }

    string _lastModName = "";

    void Window_PreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (!_recording) return;
        e.Handled = true;
        // a modifier pressed and released on its own (e.g. CapsLock → Ctrl) is the whole recording
        if (_recMods.Count > 0 && KeyNames.FromVk(VkOf(e)) is { } name && KeyNames.ComboModifier(name) is not null)
        {
            MacroValue.Text = _recMods.Count == 1 ? _lastModName : string.Join("+", _recMods);
            StopRecording();
        }
    }

    // ---- v1.12 F5 tap / hold ----------------------------------------------------------------------------------
    string _holdShown = "", _holdCustom = "";
    bool _holdSync;

    /// <summary>The hold job picked in the editor ("" = none).</summary>
    string HoldJob => MacroHold.SelectedItem is ComboBoxItem { Tag: string t } ? (t == "custom" ? (_holdCustom.Length > 0 ? "key:" + _holdCustom : "") : t) : "";
    bool HoldPicked => MacrosPage?.MacroHoldRow is { Visibility: Visibility.Visible } && HoldJob.Length > 0;

    void ShowHold(string job)
    {
        _holdSync = true;
        try
        {
            var item = MacroHold.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag != "custom" && ((string)i.Tag).Equals(job, StringComparison.OrdinalIgnoreCase));
            _holdCustom = item is null && job.StartsWith("key:", StringComparison.OrdinalIgnoreCase) ? job[4..].Trim() : "";
            MacroHold.SelectedItem = item ?? (job.Length > 0 ? MacroHold.Items.Cast<ComboBoxItem>().First(i => (string)i.Tag == "custom") : MacroHold.Items[0]);
        }
        finally { _holdSync = false; }
        ShowHoldRow();
    }

    void ShowHoldRow()
    {
        string t = (MacroType.SelectedItem as ComboBoxItem)?.Tag as string ?? "key";
        bool keyTable = MacroKey.SelectedItem is string sel && !KeyboardLayout.LightOnly.Contains(sel) && sel != "Wheel" && !KeyboardLayout.IsSpecial(sel);
        bool can = keyTable && t is not ("wheel" or "own") && MacroOnKeyboard.IsChecked != true;
        var v = can ? Visibility.Visible : Visibility.Collapsed;
        MacrosPage.MacroHoldLabel.Visibility = MacrosPage.MacroHoldRow.Visibility = MacroButtons.Visibility == Visibility.Visible ? v : Visibility.Collapsed;
        string job = HoldJob;
        ShowHoldTime(job.Length > 0);
        MacrosPage.MacroHoldHint.Text = job.Length == 0 ? "" : L.F($"tap: the action above · held {HoldMs()} ms or with another key: {DescribeAction(job)}");
    }

    // v1.18 (CLAUDE.md "every setting in the UI"): the hold time, one value for every key, next to "When held"
    void ShowHoldTime(bool visible)
    {
        var box = MacrosPage.MacroHoldMs;
        if (box.Items.Count == 0)
            foreach (int ms in HoldTimes) box.Items.Add(new ComboBoxItem { Content = ms + " ms", Tag = ms });
        int now = HoldMs();
        _holdSync = true;
        box.SelectedItem = box.Items.Cast<ComboBoxItem>().OrderBy(i => Math.Abs((int)i.Tag - now)).First();
        _holdSync = false;
        box.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    static readonly int[] HoldTimes = { 150, 200, 250, 300, 400, 500, 700, 1000 };

    internal void MacroHoldMs_Changed()
    {
        if (_holdSync || MacrosPage.MacroHoldMs.SelectedItem is not ComboBoxItem { Tag: int ms } || ms == HoldMs()) return;
        Set("macros", "hold_ms", ms.ToString(System.Globalization.CultureInfo.InvariantCulture));
        FlushPending();
        ShowHoldRow();
    }

    int HoldMs() { try { return int.TryParse(_ini.Get("macros", "hold_ms"), out int ms) ? Math.Clamp(ms, 100, 1000) : 200; } catch { return 200; } }

    internal void MacroHold_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_holdSync || MacroHold.SelectedItem is not ComboBoxItem { Tag: string t }) return;
        if (t == "custom")
        {
            var dlg = new InputDialog(L.T("When held"), L.T("Key or shortcut to send while you hold this key (for example, RightCtrl or Ctrl+Shift):"), _holdCustom,
                v => v.Length == 0 ? L.T("Enter a key.")
                   : v.Split('+', StringSplitOptions.TrimEntries).All(KeyNames.IsKnown) ? null
                   : L.T("Use key names from the key list, joined with +.")) { Owner = this };
            if (dlg.ShowDialog() == true) _holdCustom = dlg.Value;
            else { ShowHold(_holdShown); return; }
        }
        ShowHoldRow();
        MacroType_Changed(MacroType, null!);           // "Store on the keyboard" hides while a hold job is picked
        if (HoldJob != _holdShown) MacrosPage.MacroSaved.Text = L.T("Not saved yet: click Save");
    }

    // ---- v1.9.19 F7 / F8 ----------------------------------------------------------------------------------
    internal void MacroSteps_Click(object sender, RoutedEventArgs e)
    {
        if (EditKey is not string key) return;
        var w = new MacroRecorderWindow(KeyWord(key), MacroValue.Text.Trim(), c => _bridge.CommandAsync(c)) { Owner = this };
        if (w.ShowDialog() != true) return;
        MacroValue.Text = w.Value;
        MacroType_Changed(MacroType, null!);          // the hint shows what was recorded
        MacrosPage.MacroSaved.Text = L.T("Not saved yet: click Save");
    }

    internal void MacroField_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (MacroField.SelectedItem is not ComboBoxItem { Tag: string field }) return;
        int at = Math.Clamp(MacroValue.CaretIndex, 0, MacroValue.Text.Length);
        MacroValue.Text = MacroValue.Text.Insert(at, field);
        MacroValue.CaretIndex = at + field.Length;
        MacroField.SelectedIndex = 0;
        MacroValue.Focus();
    }

    /// <summary>v1.21 (review COD-13): spaces at the start / end of a typed text become {space} (the settings file
    /// trims values); the spaces in between stay as they are.</summary>
    internal static string EdgeSpaces(string text)
    {
        string core = text.Trim(' ');
        if (core.Length == 0) return text.Trim();
        int lead = text.Length - text.TrimStart(' ').Length, trail = text.Length - text.TrimEnd(' ').Length;
        return string.Concat(Enumerable.Repeat("{space}", lead)) + core.Trim() + string.Concat(Enumerable.Repeat("{space}", trail));
    }

    internal async void MacroSave_Click(object sender, RoutedEventArgs e)
    {
        StopRecording();
        if (EditKey is not string key) { StatusText.Text = L.T("Pick a key first"); return; }
        string t = (MacroType.SelectedItem as ComboBoxItem)?.Tag as string ?? "key";
        string hold = HoldJob;
        if (t == "default" && hold.Length == 0) { MacroRemove_Click(sender, e); return; }   // v2.0.3 (review M8): a hold job alone is saved below
        if (t == "default" && hold.Length > 0)
        {
            // v1.12 F5: no tap job of its own (the key types itself), only a hold job
            var hi = KeysIni();
            if ((hi.Get("keys", key) ?? "").TrimStart().StartsWith("hw:", StringComparison.OrdinalIgnoreCase)) { StatusText.Text = L.T("Remove the action saved on the keyboard first"); return; }
            hi.Remove("keys", key); hi.Set("hold", key, hold); hi.Save();
            _holdShown = hold;
            RefreshMacroList(); ShowSaved(L.T("Saved ✓"));
            return;
        }
        string action = t switch
        {
            "disabled" => "disabled",
            "own" => "own",
            "media" => "media:" + ((MacroMedia.SelectedItem as ComboBoxItem)?.Tag as string ?? "playpause"),
            "mouse" => "mouse:" + ((MacroMouse.SelectedItem as ComboBoxItem)?.Tag as string ?? "left"),
            "wheel" => "wheel:" + ((MacroWheelAct.SelectedItem as ComboBoxItem)?.Tag as string ?? "cycle"),
            "focus" => "focus:" + ((MacroFocus.SelectedItem as ComboBoxItem)?.Tag as string ?? "toggle"),
            "other" => "key:" + ((MacroOther.SelectedItem as ComboBoxItem)?.Tag as string ?? "F13"),
            "text" => "text:" + EdgeSpaces(MacroValue.Text),   // v1.21 (COD-13): "Regards, " keeps its last space
            _ => $"{t}:{MacroValue.Text.Trim()}"
        };
        if (t is "key" or "text" or "run" && MacroValue.Text.Trim().Length == 0) { StatusText.Text = L.T("Enter a value"); return; }
        if (t == "seq" && MacroValue.Text.Trim().Length == 0) { StatusText.Text = L.T("Select “Record or edit steps…” to record the steps first"); return; }
        var ini = KeysIni();
        string set = CurrentSet; int slot = _slot;       // v2.0.6: what the keyboard is asked for, even if the profile changes meanwhile
        bool wasOnKb = (ini.Get("keys", key) ?? "").TrimStart().StartsWith("hw:", StringComparison.OrdinalIgnoreCase);
        bool onKb = MacroOnKeyboard.Visibility == Visibility.Visible && MacroOnKeyboard.IsChecked == true && hold.Length == 0;
        if (onKb || wasOnKb)
        {
            // stored in another profile: it can only be taken back there; and two profiles can't store different jobs from one set
            bool others = HwSlots(ini, key).Any(n => n != slot);
            if (!onKb && HwElsewhere(ini, key) || onKb && others && (ini.Get("keys", key) ?? "").Trim() != "hw:" + action) { StatusText.Text = HwLeftText(new[] { key }); ShowSaved(L.T("Not saved")); return; }   // v2.0.6
            // v1.9.11: write it into the keyboard (or give the key back its normal job there) before saving
            string? r = await _bridge.SlowCommandAsync("HW " + key + " " + (onKb ? action : "default"));
            if (r != "HW ok")
            {
                string why = r?.Replace("HW error=", "") switch
                {
                    "action_not_supported" => L.T("this action can't be stored on the keyboard (supported: a key, a shortcut, left / right mouse button, volume up, mute, off)"),
                    "key_not_supported" => L.T("this key can't be changed on the keyboard"),
                    "not_linked" => L.T("the keyboard is asleep - press a key and try again"),
                    "not_connected" or null => L.T("the keyboard isn't connected"),
                    var x => x.Replace('_', ' ')
                };
                StatusText.Text = L.T("Not stored on the keyboard: ") + why;
                ShowSaved(L.T("Not saved"));
                return;
            }
        }
        if (onKb || wasOnKb) ini.Load();
        if (!MarkHw(ini, key, slot, onKb))
        {
            ini.Save(); StatusText.Text = HwLeftText(new[] { key }); ShowSaved(L.T("Not saved")); return;       // still stored in another profile
        }
        ini.Set("keys", key, onKb ? "hw:" + action : action);
        if (hold.Length > 0 && MacrosPage.MacroHoldRow.Visibility == Visibility.Visible) ini.Set("hold", key, hold); else ini.Remove("hold", key);   // v1.12 F5
        ini.Save();
        RefreshMacroList();
        if (set == CurrentSet) _holdShown = ini.Get("hold", key) ?? "";
        // owner 2026-12-06: say where the job now lives - unticking a stored key and saving moves it to the app
        if (wasOnKb && !onKb)
        {
            ShowSaved(L.T("Moved to the app ✓"));
            StatusText.Text = L.F($"{KeyWord(key)} is no longer stored on the keyboard. It works only while the app is running.");
        }
        else ShowSaved(onKb ? L.T("Saved on the keyboard ✓") : L.T("Saved ✓"));
    }

    /// <summary>A short "Saved" next to the Save button, gone after 2 seconds.</summary>
    void ShowSaved(string text)
    {
        var t = MacrosPage.MacroSaved;
        t.Text = text;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) => { timer.Stop(); if (t.Text == text) t.Text = ""; };
        timer.Start();
    }

    internal async void MacroRemove_Click(object sender, RoutedEventArgs e)
    {
        if (EditKey is not string key) return;
        var ini = KeysIni(); int slot = _slot;
        bool hw = (ini.Get("keys", key) ?? "").TrimStart().StartsWith("hw:", StringComparison.OrdinalIgnoreCase);
        if (hw)
        {
            if (HwElsewhere(ini, key)) { StatusText.Text = HwLeftText(new[] { key }); return; }        // v2.0.6
            // v1.9.11: give the key its normal job back in the keyboard too
            if (await _bridge.SlowCommandAsync("HW " + key + " default") != "HW ok") { StatusText.Text = L.T("Couldn't restore this key on the keyboard. Wake the keyboard or connect it, then try again."); return; }
        }
        if (TakeUndo() is not { } undo) return;   // v2.0.3 (review H3)
        if (hw)
        {
            ini.Load();
            if (!MarkHw(ini, key, slot, false)) { ini.Save(); StatusText.Text = HwLeftText(new[] { key }); return; }     // still stored in another profile
        }
        ini.Remove("keys", key); ini.Remove("hold", key); ini.Save();
        _holdShown = "";
        RefreshMacroList();
        ShowMacro();                                   // owner 2026-12-06: the editor goes back to Default too
        ShowSaved(hw ? L.T("Removed from the keyboard ✓") : L.T("Default restored ✓"));
        if (!hw) OfferUndo(L.F($"{KeyWord(key)} is back to normal"), undo);   // v1.9.17 (F19); a key stored on the keyboard isn't written back
    }

    // ---- settings page ---------------------------------------------------------------------------
    internal void Close_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _app.CloseToTray = CloseTray.IsChecked == true;
        _app.AskedCloseBehaviour = true;
        _app.Save();
    }

    void LoadStartup()
    {
        int? d = StartupManager.GetDelaySeconds();
        (d is null ? StartOff : d == 0 ? StartNow : StartDelay).IsChecked = true;
        SelectTag(StartDelaySecs, d is > 0 ? d.Value.ToString() : "10");
    }

    void ApplyStartup()
    {
        if (_loading || StartOff is null) return;
        int? delay = StartOff.IsChecked == true ? null
                   : StartNow.IsChecked == true ? 0
                   : int.Parse((StartDelaySecs.SelectedItem as ComboBoxItem)?.Tag as string ?? "10");
        string? err = StartupManager.Set(delay);
        StartupHint.Text = err is null
            ? (delay is null ? L.T("Keyboard lighting won't start with Windows.") : delay == 0 ? L.T("Starts right after you sign in.") : L.F($"Starts {delay} s after you sign in."))
            : L.T("Couldn't change the startup setting: ") + err;
    }

    internal void Startup_Changed(object sender, RoutedEventArgs e) => ApplyStartup();
    internal void StartDelay_Changed(object sender, SelectionChangedEventArgs e) { if (StartDelay?.IsChecked == true) ApplyStartup(); }

    // ---- OpenRGB location / profile ----------------------------------------------------------------
    void LoadOpenRgbSettings()
    {
        bool was = _loading; _loading = true;
        try
        {
            string? exe = OpenRgbLocator.FindExe(_app);
            OrgbPathBox.Text = exe ?? L.T("Not found — use Browse…");
            ShowPathEnd(OrgbPathBox, exe);                         // v1.17: a long path shows its end (the file name) + full path as tooltip
            var (taskExe, taskProfile, taskName) = OpenRgbLocator.FromTask();
            OrgbProfileBox.Items.Clear();
            OrgbProfileBox.Items.Add(new ComboBoxItem { Tag = null, Content = taskProfile is null ? L.T("Automatic (none found)") : L.F($"Same as sign-in ({taskProfile})"),   // v1.25 (owner): shows the profile   // v1.20 (UX-6): shorter, fits the box
                ToolTip = taskProfile is null ? null : L.F($"Automatic — same as your sign-in task (“{taskProfile}”)") });
            OrgbProfileBox.Items.Add(new ComboBoxItem { Tag = "", Content = L.T("OpenRGB default settings") });   // v1.25 (owner): no --profile
            foreach (var n in OpenRgbLocator.Profiles(exe)) OrgbProfileBox.Items.Add(new ComboBoxItem { Tag = n, Content = n });
            OrgbProfileBox.SelectedItem = OrgbProfileBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, _app.OpenRgbProfile)) ?? OrgbProfileBox.Items[0];
            string src = _app.OpenRgbPath is not null && exe == _app.OpenRgbPath ? L.T("chosen by you")
                       : taskExe is not null && exe == taskExe ? L.F($"from your sign-in task “{taskName}”")
                       : exe is null ? "" : L.T("found automatically");
            OrgbHint.Text = exe is null
                ? L.T("OpenRGB wasn't found. Click Browse… and choose OpenRGB.exe.")
                : L.F($"App: {src}. The button starts OpenRGB with the profile above.");
            RefreshOrgbRun();
        }
        finally { _loading = was; }
    }

    string? PickOpenRgb()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = L.T("Where is OpenRGB.exe?"), Filter = "OpenRGB|OpenRGB.exe|" + L.T("Apps") + " (*.exe)|*.exe",
            InitialDirectory = Path.GetDirectoryName(OpenRgbLocator.FindExe(_app) ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "\\")
        };
        if (dlg.ShowDialog(this) != true) return null;
        _app.OpenRgbPath = dlg.FileName; _app.Save();
        LoadOpenRgbSettings();
        return dlg.FileName;
    }

    internal void OrgbBrowse_Click(object sender, RoutedEventArgs e) => PickOpenRgb();

    internal void OrgbDetect_Click(object sender, RoutedEventArgs e)
    {
        _app.OpenRgbPath = null; _app.OpenRgbProfile = null; _app.Save();
        LoadOpenRgbSettings();
    }

    internal void OrgbProfile_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || OrgbProfileBox.SelectedItem is not ComboBoxItem it) return;
        _app.OpenRgbProfile = it.Tag as string; _app.Save();
    }

    /// <summary>v1.25 (owner): the button only starts OpenRGB; while it runs, the button is off and says so.</summary>
    static string OrgbButtonText() => OpenRgbLocator.State() == OpenRgbLocator.RunState.NotRunning ? L.T("Start OpenRGB") : L.T("OpenRGB is running");

    System.Windows.Threading.DispatcherTimer? _orgbTimer;
    string? _orgbProfile; bool _orgbProfileRead;

    /// <summary>v1.25 (owner): Settings › OpenRGB shows live whether OpenRGB runs and with which profile it started
    /// (checked every 2 s while the page is open, so the button never shows an old state).</summary>
    void RefreshOrgbRun()
    {
        bool running = OpenRgbLocator.State() != OpenRgbLocator.RunState.NotRunning;
        SettingsPage.OrgbOpenBtn.Content = running ? L.T("OpenRGB is running") : L.T("Start OpenRGB");
        SettingsPage.OrgbOpenBtn.IsEnabled = !running;
        if (!running) { SettingsPage.OrgbRunInfo.Visibility = Visibility.Collapsed; _orgbProfileRead = false; return; }
        if (!_orgbProfileRead) { _orgbProfile = OpenRgbLocator.RunningProfile(); _orgbProfileRead = true; }   // WMI once per start, not every 2 s
        string? now = _orgbProfile, want = OpenRgbLocator.FindProfile(_app) ?? "";
        string text = now is null ? L.T("Open it from its icon in the system tray.")
            : (now.Length == 0 ? L.T("Started with OpenRGB's default settings.") : L.F($"Started with the profile “{now}”."))
              + (now != want ? " " + L.T("The profile chosen above applies the next time OpenRGB starts.") : "");
        SettingsPage.OrgbRunInfo.Text = text;
        SettingsPage.OrgbRunInfo.Visibility = Visibility.Visible;
    }

    void WatchOrgb(bool on)
    {
        if (!on) { _orgbTimer?.Stop(); return; }
        RefreshOrgbRun();
        _orgbTimer ??= new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _orgbTimer.Tick -= OrgbTick; _orgbTimer.Tick += OrgbTick; _orgbTimer.Start();
    }
    void OrgbTick(object? s, EventArgs e) { if (!IsVisible) return; if (_page == "Settings") RefreshOrgbRun(); else _orgbTimer?.Stop(); }   // v2.0.3 (review L1): no process look-ups while in the tray

    internal async void OpenOpenRGB_Click(object sender, RoutedEventArgs e)
    {
        string? exe = OpenRgbLocator.FindExe(_app);
        if (exe is null)
        {
            if (!Dialog.Confirm(this, L.T("OpenRGB wasn't found"), L.T("Show where OpenRGB.exe is on this PC?"), L.T("Find OpenRGB.exe…"))) return;
            exe = PickOpenRgb();
            if (exe is null) return;
        }
        if (OpenRgbLocator.State() == OpenRgbLocator.RunState.InTray)   // v1.25: it can only be opened from its own tray icon
        { Dialog.Info(this, L.T("OpenRGB is in the system tray"), L.T("OpenRGB is already running. Double-click its icon in the system tray to open its window.")); return; }
        if (OpenRgbLocator.Open(exe, OpenRgbLocator.FindProfile(_app)) is { } err)
            Dialog.Info(this, L.T("Couldn't start OpenRGB"), err);
        await Task.Delay(1500);                                    // OpenRGB needs a moment to show its window
        RefreshOrgbRun();
    }

    internal void OpenIni_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo("notepad.exe", $"\"{_ini.Path}\"") { UseShellExecute = true });

    internal void OpenLogs_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Path.GetDirectoryName(_ini.Path)}\"") { UseShellExecute = true });

    // ---- close / tray ----------------------------------------------------------------------------
    protected override void OnClosing(CancelEventArgs e)
    {
        FlushPending();
        if (!_app.AskedCloseBehaviour && !_exiting)       // v2.0.6 (review): not on tray › Exit (the bridge came back while the question was open)
        {
            bool? tray = Dialog.Choose(this, L.T("Keep the app in the system tray?"),
                L.T("Closing the window can either keep Claymore II Control running in the system tray or exit the app. Your lighting stays on either way.\n\nYou can change this later in Settings."),
                L.T("Keep in tray"), L.T("Exit"));
            if (tray is null) { e.Cancel = true; return; }
            _app.CloseToTray = tray == true; _app.AskedCloseBehaviour = true; _app.Save();
            _loading = true; (_app.CloseToTray ? CloseTray : CloseExit).IsChecked = true; _loading = false;
        }
        if (_app.CloseToTray && !_exiting)
        {
            e.Cancel = true;
            EnsureTray();
            Hide();
            TrimMemory();
            TrimWhileHidden();
            return;
        }
        if (!_quitSent) TellBridgeBeforeExit("APP EXIT");   // v2.0.3 (review M11): the bridge must not start the app again
        _tray?.Dispose();
        _bridge.Dispose();
        Application.Current.Shutdown();
    }

    bool _exiting, _quitSent;

    /// <summary>v2.0.3 (review M11): sends the last word to the bridge and waits for its answer (at most 1.5 s) before the
    /// pipe is closed, so it can't get lost behind another request.</summary>
    void TellBridgeBeforeExit(string cmd)
    {
        try { System.Threading.Tasks.Task.Run(() => _bridge.CommandAsync(cmd)).Wait(1500); } catch (Exception ex) { AppLog.Write("Exit: " + ex.Message); }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);

    /// <summary>When hidden or minimised, give memory back to Windows so the tray icon costs only a few MB.</summary>
    internal static void TrimMemory()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
        GC.WaitForPendingFinalizers();
        using var self = Process.GetCurrentProcess();          // v2.0.3 (review L1): disposed
        SetProcessWorkingSetSize(self.Handle, -1, -1);
    }

    System.Windows.Threading.DispatcherTimer? _trimTimer;
    int _trimTicks;

    /// <summary>v2.0.1 (measured 2026-12-12: the app stayed at about 140 MB after its window went to the tray): the trim
    /// right after Hide() comes too early, while WPF still lets go of the window's drawing. Trim again 3 s and 30 s later,
    /// then every 5 minutes while hidden when the working set has grown past 40 MB (a later trim from outside held at
    /// about 10 MB). Stops when the window is shown again.</summary>
    internal void TrimWhileHidden()
    {
        _trimTimer ??= new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        _trimTimer.Tick -= TrimTick; _trimTimer.Tick += TrimTick;
        _trimTicks = 0;
        _trimTimer.Interval = TimeSpan.FromSeconds(3);
        _trimTimer.Start();
    }

    void TrimTick(object? sender, EventArgs e)
    {
        if (IsVisible && WindowState != WindowState.Minimized) { _trimTimer!.Stop(); return; }
        _trimTicks++;
        using var me = Process.GetCurrentProcess();
        if (_trimTicks <= 2 || me.WorkingSet64 > 40L * 1024 * 1024) TrimMemory();
        _trimTimer!.Interval = _trimTicks == 1 ? TimeSpan.FromSeconds(27) : TimeSpan.FromMinutes(5);
    }

    void EnsureTray()
    {
        if (_tray is not null || UiTestMode.On) return;
        // v1.18: the tray icon is drawn for the tray's size (MainWindow.Battery.cs TrayIcon / Services/TrayIconArt)
        System.Drawing.Icon? icon = null;
        try { icon = TrayIcon(TrayIconArt.Bar.None, -1); } catch { }
        try { icon ??= System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!); } catch { }
        _tray = new WinForms.NotifyIcon { Icon = icon ?? System.Drawing.SystemIcons.Application, Text = L.T("Claymore II Control"), Visible = true };
        _trayBadgeIcon = icon;                           // v2.0.4 (Neon review #9): the first battery badge disposes it
        _tray.DoubleClick += (_, _) => ShowFromTray();
        var menu = new WinForms.ContextMenuStrip();
        menu.Opening += (_, _) => BuildTrayMenu(menu);
        BuildTrayMenu(menu);
        _tray.ContextMenuStrip = menu;
    }

    static string NoKeyboardHint => L.T("Plug in the USB cable, or plug in the dongle and turn on the keyboard. If the keyboard is asleep, press a key.");

    static readonly (string tag, string name)[] TrayEffects =
        { ("breathing", L.T("Breathing")), ("cycle", L.T("Colour cycle")), ("rainbow", L.T("Rainbow wave")), ("wave", L.T("Colour wave")),
          ("visor", L.T("Visor")), ("spot", L.T("Spotlight")), ("gradient", L.T("Gradient")), ("aurora", L.T("Aurora")), ("fire", L.T("Fire")), ("starry", L.T("Starry night")), ("rain", L.T("Rain")),
          ("heatmap", L.T("Typing heatmap")), ("audio", L.T("Music: sound meter")), ("eq", L.T("Music: equalizer bars")), ("bass", L.T("Music: bass pulse")) };   // v1.9.5: same as the Lighting list

    static string EffectName(string tag) => TrayEffects.FirstOrDefault(t => t.tag == tag).name ?? tag;

    System.Drawing.Font? _trayBold;                     // v2.0.4 (Neon review #9): one bold font, not one per menu opening

    /// <summary>Tray quick-switch: profiles, effects, who controls the keyboard, ripples on/off.</summary>
    void BuildTrayMenu(WinForms.ContextMenuStrip menu)
    {
        FlushPending();
        // v2.0.3 (review M9): the hidden window doesn't follow profile switches; the menu (ticks, Lights off) must use the
        // keyboard's active profile, so catch up with the last status first
        if (_last is { Connected: true } ls && ls.Profile is >= 1 && ls.Profile <= SlotStore.Count && ls.Profile != _slot && ls.Onboard != "syncing" && DateTime.UtcNow > _switchingUntil && !System.Windows.Interop.ComponentDispatcher.IsThreadModal) UseSlot(ls.Profile);
        _ini.Load(); _slotIni.Load(); _lookIni.Load();
        string bas = Get("keyboard", "base", "effect"), eff = Get("effect", "name", "wave"), rip = Get("ripple", "mode", "auto");
        // v2.0.4 (Neon review #9): the old items (and their handles) go with the old menu
        foreach (var old in menu.Items.Cast<WinForms.ToolStripItem>().ToList()) old.Dispose();
        menu.Items.Clear();
        // v1.9.8 (user): the battery at the top of the menu
        if (_last is { Reachable: true, Connected: true } bs && (BatteryMath.Shown(bs) >= 0 || bs.NoBattery))
        {
            string st = BatteryMath.State(bs);
            menu.Items.Add(new WinForms.ToolStripMenuItem(bs.NoBattery ? L.T("Keyboard: no battery · USB power")
                : L.F($"Keyboard battery: {BatteryMath.ShownText(bs)}") + (st.Length > 0 && st != L.T("On battery") ? " · " + char.ToLowerInvariant(st[0]) + st[1..] : "")) { Enabled = false });
            menu.Items.Add(new WinForms.ToolStripSeparator());
        }
        var open = new WinForms.ToolStripMenuItem(L.T("Open Claymore II Control"), null, (_, _) => ShowFromTray()) { Font = _trayBold ??= new System.Drawing.Font(menu.Font, System.Drawing.FontStyle.Bold) };
        menu.Items.Add(open);
        menu.Items.Add(new WinForms.ToolStripSeparator());

        // v1.9.17 (U21): the six profiles right in the menu (one click), then Lights off
        for (int i = 1; i <= SlotStore.Count; i++)
        {
            int n = i;
            menu.Items.Add(new WinForms.ToolStripMenuItem(SlotStore.Label(n), null, async (_, _) => await SelectProfile(n)) { Checked = n == _slot });
        }
        menu.Items.Add(new WinForms.ToolStripMenuItem(L.T("Lights off"), null, (_, _) =>
        {
            if (bas != "off") { _app.LastLightBase = bas; _app.Save(); }
            TrayWrite(("keyboard", "base", bas == "off" ? (_app.LastLightBase is "static" or "follow" or "onboard" ? _app.LastLightBase : "effect") : "off"));
        }) { Checked = bas == "off" });
        menu.Items.Add(new WinForms.ToolStripMenuItem(L.T("Why is my keyboard dark?"), null, async (_, _) => await AskWhyDark()));   // v1.9.18 F1
        menu.Items.Add(new WinForms.ToolStripSeparator());

        var looks = new WinForms.ToolStripMenuItem(L.T("Lighting preset"));
        foreach (var n in ProfileStore.List())
            looks.DropDownItems.Add(new WinForms.ToolStripMenuItem(n, null, (_, _) => ApplyLook(n)));
        if (looks.DropDownItems.Count == 0) looks.DropDownItems.Add(new WinForms.ToolStripMenuItem(L.T("(no presets yet)")) { Enabled = false });
        menu.Items.Add(looks);

        var effects = new WinForms.ToolStripMenuItem(L.T("Effect"));
        foreach (var (tag, name) in TrayEffects)
            effects.DropDownItems.Add(new WinForms.ToolStripMenuItem(name, null, (_, _) => TrayWrite([("keyboard", "base", "effect"), .. EffectSwitch(tag), ("effect", "name", tag)]))
                { Checked = bas == "effect" && eff == tag });
        menu.Items.Add(effects);

        bool onb = Get("keyboard", "control", "app") == "onboard";
        menu.Items.Add(new WinForms.ToolStripMenuItem(L.T("Keyboard's stored lights"), null, (_, _) => SetControl(!onb)) { Checked = onb });
        menu.Items.Add(new WinForms.ToolStripMenuItem(L.T("OpenRGB sync"), null, (_, _) =>
            SetSync(bas != "follow")) { Checked = bas == "follow" });
        menu.Items.Add(new WinForms.ToolStripMenuItem(L.T("Ripples"), null, (_, _) =>
        {
            if (rip != "off") { _app.LastRippleMode = rip; _app.Save(); }
            TrayWrite(("ripple", "mode", rip == "off" ? (_app.LastRippleMode is "color" ? "color" : "auto") : "off"));
        }) { Checked = rip != "off" });

        if (ExtraOn("focus")) menu.Items.Add(FocusTrayMenu());       // MainWindow.Focus.cs (v1.9.16: only with the extra on)
        menu.Items.Add(UpdateTrayItem());      // MainWindow.Updates.cs (v1.9.5)

        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(L.T("Exit"), null, (_, _) =>
        {
            _exiting = true;
            // v1.9.11 (user): Exit stops the bridge too - nothing keeps running unseen. The keyboard gets its own lighting
            // back; the bridge starts again with the app or at the next sign-in.
            TellBridgeBeforeExit("APP QUIT"); _quitSent = true;   // v2.0.3 (review M11): waited for
            if (IsLoaded) Close();
            else { FlushPending(); _tray?.Dispose(); _bridge.Dispose(); Application.Current.Shutdown(); }   // started in the tray, never shown
        });
    }

    /// <summary>v2.0.6 (review): OpenRGB sync on / off from Home or the tray; off brings back what the preset showed before
    /// (a solid colour or the stored lighting used to become the effect).</summary>
    void SetSync(bool on)
    {
        string bas = Get("keyboard", "base", "effect");
        if (!on) TrayWrite(("keyboard", "base", Get("keyboard", "before_sync", "effect") is ("static" or "onboard") and var before ? before : "effect"));
        else if (bas != "follow") TrayWrite(("keyboard", "before_sync", bas), ("keyboard", "base", "follow"));
    }

    void TrayWrite(params (string s, string k, string v)[] values)
    {
        FlushPending();
        foreach (var (s, k, v) in values) _pending[(s, k)] = v;     // FlushPending sends each key to the right file
        FlushPending();
        if (IsVisible) LoadValues();
    }

    // ---- profiles (6, = the keyboard's onboard profiles) and looks (saved lighting styles) -------------------
    void LoadProfiles()
    {
        bool was = _loading; _loading = true;
        ProfileBox.Items.Clear();
        for (int n = 1; n <= SlotStore.Count; n++) ProfileBox.Items.Add(new ComboBoxItem { Content = SlotStore.Label(n), Tag = n });
        ProfileBox.SelectedIndex = _slot - 1;
        UpdateHeaderProfiles();
        FillLooks();
        _loading = was;
    }

    internal async void Profile_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProfileBox.SelectedItem is not ComboBoxItem { Tag: int n } || n == _slot) return;
        await SelectProfile(n);
    }

    internal void ProfileRename_Click(object sender, RoutedEventArgs e)
    {
        var d = new InputDialog(L.T("Rename profile ") + _slot, L.T("Profile name"), SlotStore.Name(_slot), ProfileStore.Validate) { Owner = this };
        if (d.ShowDialog() != true) return;
        try { SlotStore.SetName(_slot, d.Value); } catch (Exception ex) { StatusText.Text = L.T("Couldn't rename: ") + ex.Message; return; }
        LoadProfiles();
        LoadOnboard();
    }

    // ---- layout / first run ----------------------------------------------------------------------
    void FillMacroKeys()
    {
        var sel = MacroKey.SelectedItem;
        MacroKey.ItemTemplate ??= KeyDisplayConverter.Template();       // items stay key names; shown as the local key cap
        MacroKey.Items.Clear();
        foreach (var n in KeyboardLayout.NamesFor(_iso).Where(n => n is not ("LogoLeft" or "LogoRight" or "Fn"))) MacroKey.Items.Add(n);
        foreach (var (n, _) in KeyboardLayout.SpecialKeys.Where(k => !k.Name.StartsWith("Wheel"))) MacroKey.Items.Add(n);   // numpad M1-M4 (no light)
        foreach (var (n, _) in KeyboardLayout.Combos) MacroKey.Items.Add(n);             // v2.0.1: M1+M2, M2+M3, M3+M4 together
        MacroKey.Items.Add("Wheel");                                                     // the numpad wheel: mode + its two directions
        foreach (var n in KeyboardLayout.LightOnly) MacroKey.Items.Add(n);               // logo + indicator bars (colour only)
        if (sel is not null && MacroKey.Items.Contains(sel)) MacroKey.SelectedItem = sel;
    }

    void SetLayout(bool iso)
    {
        _iso = iso;
        BuildKeys(_side.Length > 0 ? _side : LastSide);
        FillMacroKeys();
    }

    internal void Layout_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LayoutBox.SelectedItem is not ComboBoxItem { Tag: string t }) return;
        Set("keyboard", "layout", t);
        SetLayout(t == "iso");
    }

    void LoadLabelLayouts()
    {
        LabelsBox.Items.Clear();
        LabelsBox.Items.Add(new ComboBoxItem { Content = L.T("Same as Windows language"), Tag = "auto" });
        foreach (var (h, name) in KeyboardLayout.Installed())
            LabelsBox.Items.Add(new ComboBoxItem { Content = name, Tag = h.ToInt64().ToString("X") });
        SelectTag(LabelsBox, KeyboardLayout.LabelLayout == IntPtr.Zero ? "auto" : KeyboardLayout.LabelLayout.ToInt64().ToString("X"));
    }

    internal void Labels_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LabelsBox.SelectedItem is not ComboBoxItem { Tag: string t }) return;
        Set("keyboard", "labels", t);
        KeyboardLayout.SetLabels(t);
        SetLayout(_iso);           // redraws the preview labels and the macro key list
        FillMacroPick();
    }

    internal void TrayAtSignIn_Click(object sender, RoutedEventArgs e)
    {
        try { StartupManager.TrayAtSignIn = TrayAtSignIn.IsChecked == true; }
        catch (Exception ex) { StatusText.Text = L.T("Couldn't change the setting: ") + ex.Message; }
    }

    /// <summary>v2.0.1: ripples / Type heat only from the Claymore's keys (the bridge tells keyboards apart with Raw Input).</summary>
    internal void ClaymoreOnly_Click(object sender, RoutedEventArgs e) => Set("input", "claymore_only", ClaymoreOnlyBox.IsChecked == true ? "1" : "0");
    internal void StuckGuard_Click(object sender, RoutedEventArgs e) => Set("input", "stuck_guard", StuckGuardBox.IsChecked == true ? "1" : "0");   // v2.0.5

    internal void FirstRun_Click(object sender, RoutedEventArgs e) => RunFirstRun();

    // v1.9.4 app tour (TourWindow.cs): once after the first-time setup, again from Settings › More
    TourWindow? _tour;
    internal void Tour_Click(object sender, RoutedEventArgs e) => ShowTour();
    void ShowTour()
    {
        if (_tour is not null) { _tour.Activate(); return; }
        if (!IsVisible) ShowFromTray();
        _tour = new TourWindow(this, st => Select(st.Page, st.Tab));
        _tour.Closed += (_, _) => _tour = null;
        _tour.Show();
    }

    void RunFirstRun()
    {
        FlushPending();
        var w = new FirstRunWindow(_ini, _app) { Owner = this };
        bool done = w.ShowDialog() == true;
        _app.FirstRunDone = true; _app.Save();     // skipping also counts; it can be run again from Settings
        if (!_app.TourDone) { _app.TourDone = true; _app.Save(); Dispatcher.BeginInvoke(ShowTour, System.Windows.Threading.DispatcherPriority.ApplicationIdle); }
        if (!done) return;
        _ini.Load(); _slotIni.Load();
        EditLook(LookStore.LookOf(_slot));          // v2.0.6 (review): the preset picked in the setup, not the one from before it
        SetLayout(!string.Equals(_ini.Get("keyboard", "layout"), "ansi", StringComparison.OrdinalIgnoreCase));
        LoadValues();
        if (w.WantsOpenRgb) Select("Lighting", "Looks");
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        LoadValues();
    }
}
