using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaymoreControl.Services;
using WinForms = System.Windows.Forms;

namespace ClaymoreControl;

public partial class MainWindow : Window
{
    const double Unit = 40;                       // px per key unit on the preview canvas
    readonly IniFile _ini = new(AppSettings.BridgeIniPath());
    readonly BridgeClient _bridge = new();
    readonly AppSettings _app = AppSettings.Load();
    readonly DispatcherTimer _frameTimer = new() { Interval = TimeSpan.FromMilliseconds(66) };
    readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    readonly Dictionary<(string, string), string> _pending = new();
    readonly Dictionary<int, (Border border, SolidColorBrush brush)> _keys = new();
    string _side = "", _page = "Home";
    bool _loading, _iso = true;
    WinForms.NotifyIcon? _tray;

    public MainWindow()
    {
        InitializeComponent();
        try { ProfileStore.EnsureStarters(); } catch { }
        try { SlotStore.EnsureCreated(_ini); } catch { }
        _slot = SlotStore.ActiveFromIni(_ini);
        _slotIni = new IniFile(SlotStore.FileOf(_slot));
        _iso = !string.Equals(_ini.Get("keyboard", "layout"), "ansi", StringComparison.OrdinalIgnoreCase);
        KeyboardLayout.SetLabels(_ini.Get("keyboard", "labels"));
        BuildKeys("right");
        FillMacroKeys();
        FillMacroPick();
        PreviewKeyDown += Window_PreviewKeyDown;
        PreviewKeyUp += Window_PreviewKeyUp;
        LoadValues();
        _frameTimer.Tick += async (_, _) => await RefreshFrame();
        _statusTimer.Tick += async (_, _) => await RefreshStatus();
        _saveTimer.Tick += (_, _) => FlushPending();
        IsVisibleChanged += (_, _) => UpdateTimers();
        StateChanged += (_, _) => { UpdateTimers(); if (WindowState == WindowState.Minimized) TrimMemory(); };
        Loaded += async (_, _) =>
        {
            UpdateTimers();
            if (!_app.FirstRunDone) RunFirstRun();
            await RefreshStatus();
        };
        EnsureTray();
        AboutText.Text = $"Claymore Control {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}  ·  settings: {_ini.Path}";
    }

    // ---- timers: only work while the window is actually visible --------------------------------
    void UpdateTimers()
    {
        bool visible = IsVisible && WindowState != WindowState.Minimized;
        bool preview = visible && PreviewCard.Visibility == Visibility.Visible;
        if (preview) _frameTimer.Start(); else _frameTimer.Stop();
        if (visible) _statusTimer.Start(); else _statusTimer.Stop();
    }

    // ---- keyboard preview ----------------------------------------------------------------------
    void BuildKeys(string side)
    {
        _side = side;
        KeyCanvas.Children.Clear();
        _keys.Clear();
        _keyDots.Clear();
        foreach (var k in KeyboardLayout.Keys(side, _iso))
        {
            // a key drawn in two pieces (ISO Enter) shares one brush
            var brush = k.Index >= 0 && _keys.TryGetValue(k.Index, out var prev) ? prev.brush : new SolidColorBrush(Color.FromRgb(40, 40, 46));
            var b = new Border
            {
                Width = k.W * Unit - 4, Height = k.H * Unit - 4, CornerRadius = new CornerRadius(5),
                Background = KeyCap, BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
                Cursor = Cursors.Hand, ToolTip = k.Name, Tag = k.Name,
                Child = KeyFace(k.Name, k.Label, brush)
            };
            b.MouseLeftButtonUp += Key_Click;
            b.MouseLeftButtonDown += Key_PaintDown; b.MouseEnter += Key_PaintEnter;
            Canvas.SetLeft(b, k.X * Unit + 2); Canvas.SetTop(b, k.Y * Unit + 2 + PreviewTop);
            KeyCanvas.Children.Add(b);
            if (k.Index >= 0) _keys.TryAdd(k.Index, (b, brush));
        }
        // top-left of the main keyboard: the logo (key-table entries 0 and 1) and the battery-indicator bars
        // (rendered by the bridge right after the key table). The bars are slanted stripes stacked on top of each
        // other like on the keyboard: Bar1 at the bottom, Bar4 at the top, each one a little further right.
        double left = (side == "left" ? 4.25 : 0) * Unit + 4;
        for (int j = 0; j < 2 + KeyboardLayout.IndicatorBars; j++)
        {
            bool logo = j < 2;
            int bar = j - 1;                                              // 1..4 for the bars
            var brush = new SolidColorBrush(Color.FromRgb(40, 40, 46));
            var b = new Border
            {
                Width = logo ? 20 : 46, Height = logo ? 20 : 8, CornerRadius = new CornerRadius(logo ? 10 : 1), Background = brush,
                BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
                ToolTip = logo ? "Logo — click to set its colour" : $"Battery indicator light {bar} — click to set its colour (shows the lighting when the indicator is set to “follows the lighting”)",
                RenderTransform = logo ? null : new SkewTransform(-35, 0)
            };
            // logo and indicator bars can be painted with a fixed colour like keys; a click opens their colour editor
            b.Tag = logo ? KeyboardLayout.Names[j] : "Bar" + bar;
            b.Cursor = Cursors.Hand; b.MouseLeftButtonDown += Key_PaintDown; b.MouseEnter += Key_PaintEnter; b.MouseLeftButtonUp += Key_Click;
            Canvas.SetLeft(b, left + (logo ? j * 24 : 66 + (bar - 1) * 7)); Canvas.SetTop(b, logo ? 10 : 39 - bar * 9);
            KeyCanvas.Children.Add(b);
            _keys[logo ? j : KeyboardLayout.Names.Length + j - 2] = (b, brush);
        }
        BuildSpecialKeys(side);
        ResetKeyBorders();
        UpdateKeyTips();
    }

    const double PreviewTop = 40;                 // strip above the keys for the logo and the indicator bars

    readonly Dictionary<string, Border> _specialTiles = new();

    /// <summary>The numpad's wheel and M1–M4 above the numpad (as on the keyboard). They have no light; a click
    /// opens their macro in the macro editor.</summary>
    void BuildSpecialKeys(string side)
    {
        _specialTiles.Clear();
        double x0 = (side == "left" ? 0 : 18.5) * Unit;
        var fill = new SolidColorBrush(Color.FromRgb(24, 24, 28));
        var label = (Brush)new BrushConverter().ConvertFrom("#99FFFFFF")!;
        Border Tile(string name, string text, string tip, double x, double y, double w, double h, double r)
        {
            var b = new Border
            {
                Width = w, Height = h, CornerRadius = new CornerRadius(r), Background = fill, Cursor = Cursors.Hand, Tag = name,
                BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), ToolTip = tip,
                Child = new TextBlock { Text = text, FontSize = 10, Foreground = label, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            b.MouseLeftButtonUp += Key_Click;
            Canvas.SetLeft(b, x); Canvas.SetTop(b, y);
            KeyCanvas.Children.Add(b);
            _specialTiles[name] = b;
            return b;
        }
        Tile("Wheel", "wheel", "Wheel — click to choose what it does", x0 + 6, 4, 4 * Unit - 12, 26, 12);
        for (int i = 0; i < 4; i++)
            Tile("M" + (i + 1), "M" + (i + 1), $"M{i + 1} — click to set its macro (no light)", x0 + i * Unit + 2, 38, Unit - 4, 54, 4);
    }

    async Task RefreshFrame()
    {
        var f = await _bridge.FrameAsync();
        if (f is null) return;
        var (side, rgb) = f.Value;
        if (side != _side) BuildKeys(side);
        foreach (var (i, (_, brush)) in _keys)
            if (i * 3 + 2 < rgb.Length) brush.Color = Color.FromRgb(rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]);
    }

    // A key on the preview is a dark keycap; its light shows as a tint and a bright strip along the bottom edge, so
    // the lettering stays readable whatever the colour (white lettering on a light-blue or yellow key wasn't).
    static readonly Brush KeyCap = Frozen(Color.FromRgb(0x1B, 0x1E, 0x25)), KeyLabel = Frozen(Color.FromArgb(0xE6, 255, 255, 255)),
                          DotFill = Frozen(Colors.White), DotEdge = Frozen(Color.FromArgb(0xB0, 0, 0, 0));
    static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    /// <summary>Small white dots on the keys that have a macro or remap (key name -> dot); see UpdateKeyTips.</summary>
    readonly Dictionary<string, UIElement> _keyDots = new();

    UIElement KeyFace(string name, string text, Brush light)
    {
        var g = new Grid();
        g.Children.Add(new System.Windows.Shapes.Rectangle { Fill = light, Opacity = 0.30, RadiusX = 4, RadiusY = 4 });
        g.Children.Add(new System.Windows.Shapes.Rectangle { Fill = light, Height = 4, RadiusX = 2, RadiusY = 2, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(3, 0, 3, 2) });
        g.Children.Add(new TextBlock { Text = text, FontSize = 10, Foreground = KeyLabel, Margin = new Thickness(5, 3, 0, 0) });
        if (!_keyDots.ContainsKey(name))             // a key drawn in two pieces (ISO Enter) gets one dot
        {
            var dot = new System.Windows.Shapes.Ellipse
            {
                Width = 7, Height = 7, Fill = DotFill, Stroke = DotEdge, StrokeThickness = 1, Visibility = Visibility.Collapsed,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 4, 0)
            };
            g.Children.Add(dot);
            _keyDots[name] = dot;
        }
        return g;
    }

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
                var b = new System.Windows.Controls.Primitives.ToggleButton { MinWidth = 36, Margin = new Thickness(4, 0, 0, 0), Padding = new Thickness(10, 4, 10, 4) };
                System.Windows.Automation.AutomationProperties.SetName(b, "Profile " + n);
                b.Click += async (_, _) =>
                {
                    if (slot == _slot) { b.IsChecked = true; return; }      // a click on the active one changes nothing
                    await SelectProfile(slot);
                    UpdateHeaderProfiles();
                };
                HeaderProfiles.Children.Add(b);
            }
        }
        int i = 1;
        foreach (System.Windows.Controls.Primitives.ToggleButton b in HeaderProfiles.Children)
        {
            string label = SlotStore.Label(i);
            b.IsChecked = i == _slot;
            b.Content = i == _slot ? label : i.ToString(CultureInfo.InvariantCulture);
            b.ToolTip = i == _slot ? label + " — the active profile" : label + " — switch to this profile (the keyboard switches too)";
            i++;
        }
    }

    BridgeStatus? _last;

    async Task RefreshStatus()
    {
        var s = await _bridge.StatusAsync();
        if (s.Reachable) _last = s;
        UpdateKeyboardReadback(s);
        if (!s.Reachable)
        {
            StatusText.Text = "Bridge not running";
            HomeConn.Text = "Bridge not running"; HomeSide.Text = "—"; HomeBattery.Text = "—";
            return;
        }
        StatusText.Text = s.Connected ? $"Connected{(s.Battery >= 0 ? $" · battery {s.Battery}%" : "")} · bridge {s.Version}" : "Keyboard not found";
        HomeConn.Text = s.Connected ? "Connected" : "Not found";
        HomeSide.Text = s.Side == "left" ? "Left" : "Right";
        HomeBattery.Text = s.Battery >= 0 ? $"{s.Battery}%" : "Not reported";
        // the keyboard's profile was switched (with its own key, or elsewhere): follow it
        if (s.Connected && s.Profile is >= 1 and <= SlotStore.Count && s.Profile != _slot && s.Onboard != "syncing" && DateTime.UtcNow > _switchingUntil)
        {
            UseSlot(s.Profile);
            try { _ini.Load(); _ini.Set("profiles", "active", _slot.ToString(CultureInfo.InvariantCulture)); _ini.Save(); } catch { }
            if (IsVisible) LoadValues();
        }
        HomeProfile.Text = SlotStore.Label(_slot) + (s.App.Length > 0 && s.Slot is >= 1 && s.Slot != _slot ? $" (now {s.Slot}: rule for {s.App})" : "");
        HomeMode.Text = s.Control == "onboard" ? "Onboard memory" : (_slotIni.Get("keyboard", "base") ?? "effect") switch
        {
            "follow" => s.Sync ? "OpenRGB (synced)" : "OpenRGB (waiting)",
            "static" => "Static colour",
            _ => "Built-in effect"
        };
        if (OnTab("Lighting") && SrcFollow.IsChecked == true && !_orgbBusy) _ = RefreshOpenRgbStatus();
        if (_page == "Apps") ShowAppNow(s);
        BatBig.Text = s.Battery >= 0 ? $"{s.Battery}%" : "—";
        BatBar.Value = Math.Max(0, s.Battery);
        BatState.Text = s.Battery < 0
            ? "The keyboard hasn't reported a level (wired mode may not report one)."
            : (s.BatteryState == 1 ? "Charging (as reported by the keyboard)" : "On battery");
    }

    void Key_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border { Tag: string name }) return;
        if (Painting && !_specialTiles.ContainsKey(name)) return;   // painting fixed colours (handled on mouse down)
        if (Painting) StopPainting();
        if (name == "Wheel") { Select("Profiles", "Wheel"); return; }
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
                 ("Apps", AppsPage), ("Keyboard", KeyboardPage), ("Settings", SettingsPage) })
            el.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed;
        if (page == "Macros") RefreshMacroList();
        if (page == "Apps") LoadApps();
        if (page == "Home") _ = RefreshStatus();
        PageShown();
    }

    /// <summary>The tab shown inside the current page (Profiles: Lighting / Ripple / Onboard / Wheel;
    /// Keyboard: Battery / Power / Layout), or "".</summary>
    string CurrentTab => ((_page == "Profiles" ? ProfileTabs : _page == "Keyboard" ? KeyboardTabs : null)?.SelectedItem as TabItem)?.Tag as string ?? "";

    bool OnTab(string tab) => CurrentTab == tab;

    /// <summary>After a page or tab change: the preview only where keys are shown or clicked, painting only on Keys &amp; macros.</summary>
    void PageShown()
    {
        PreviewCard.Visibility = _page is "Home" or "Macros" || (_page == "Profiles" && CurrentTab is "Lighting" or "Ripple")
            ? Visibility.Visible : Visibility.Collapsed;
        if (_page != "Macros") StopPainting();
        if (OnTab("Lighting") && SrcFollow.IsChecked == true) _ = RefreshOpenRgbStatus();
        UpdateTimers();
    }

    void Tabs_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (e.OriginalSource != sender || HomePage is null) return;     // ignore combo boxes inside the tabs
        PageShown();
    }

    void Select(string page, string? tab = null)
    {
        foreach (ListBoxItem it in Nav.Items) if ((string)it.Tag == page) { Nav.SelectedItem = it; break; }
        var tabs = page == "Profiles" ? ProfileTabs : page == "Keyboard" ? KeyboardTabs : null;
        if (tab is not null && tabs is not null)
            foreach (TabItem t in tabs.Items) if ((string)t.Tag == tab) { tabs.SelectedItem = t; break; }
    }

    // ---- settings <-> ini ----------------------------------------------------------------------
    // Profile settings (lighting + macro set) live in the active profile's file (Slots\<n>.ini), everything else in
    // the main settings. Get / Set / FlushPending send each key to the right file.
    int _slot = 1;
    IniFile _slotIni = new(SlotStore.FileOf(1));

    string? Raw(string section, string key) => SlotStore.IsProfileKey(section, key) ? _slotIni.Get(section, key) : _ini.Get(section, key);
    string Get(string section, string key, string def) => Raw(section, key) ?? def;
    double GetD(string section, string key, double def) =>
        double.TryParse(Raw(section, key), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : def;
    bool GetB(string section, string key, bool def) => Raw(section, key) is { } v ? v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1" : def;

    /// <summary>Makes profile n the one being shown and edited (pending edits are saved to the old one first).</summary>
    void UseSlot(int n)
    {
        FlushPending();
        _slot = Math.Clamp(n, 1, SlotStore.Count);
        _slotIni = new IniFile(SlotStore.FileOf(_slot));
        UpdateHeaderProfiles();
    }

    /// <summary>Switches to profile n: the keyboard's active profile, the lighting and the macros all follow.</summary>
    DateTime _switchingUntil;                      // the keyboard needs a moment to report a profile switch

    async Task SelectProfile(int n)
    {
        _switchingUntil = DateTime.UtcNow.AddSeconds(2);
        UseSlot(n);
        try { _ini.Load(); _ini.Set("profiles", "active", _slot.ToString(CultureInfo.InvariantCulture)); _ini.Save(); }
        catch (Exception ex) { StatusText.Text = "Couldn't save settings: " + ex.Message; }
        if (_last is { Connected: true } && _last.Profile != _slot)
        {
            string? r = await _bridge.OnboardAsync("SWITCH " + _slot);
            if (r is null || !r.Contains("ok")) StatusText.Text = "Couldn't switch the keyboard's profile (the app's lighting switched anyway)";
        }
        if (IsVisible) LoadValues();
        await Task.Delay(300);
        await RefreshStatus();
    }

    void Set(string section, string key, string value)
    {
        if (_loading) return;
        _pending[(section, key)] = value;
        _saveTimer.Stop(); _saveTimer.Start();                 // debounce slider drags
    }

    void FlushPending()
    {
        _saveTimer.Stop();
        if (_pending.Count == 0) return;
        try
        {
            _ini.Load(); _slotIni.Load();
            bool main = false, prof = false;
            foreach (var ((s, k), v) in _pending)
            {
                if (SlotStore.IsProfileKey(s, k)) { _slotIni.Set(s, k, v); prof = true; continue; }
                if (s == "fixed" && v.Length == 0) _ini.Remove(s, k); else _ini.Set(s, k, v);   // empty = key no longer fixed
                main = true;
            }
            if (main) _ini.Save();
            if (prof) _slotIni.Save();
            _pending.Clear();
        }
        catch (Exception ex) { StatusText.Text = "Couldn't save settings: " + ex.Message; }
    }

    void LoadValues()
    {
        _loading = true;
        try
        {
            _ini.Load(); _slotIni.Load();
            string src = Get("keyboard", "base", "effect");
            (src == "follow" ? SrcFollow : src == "static" ? SrcStatic : SrcEffect).IsChecked = true;
            SelectTag(EffectBox, Get("effect", "name", "wave"));
            SetSwatch(Color1Btn, Get("effect", "color1", "009BFF"));
            SetSwatch(Color2Btn, Get("effect", "color2", "FF008C"));
            SetSwatch(BaseColorBtn, Get("keyboard", "base_color", "0040FF"));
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
            LoadOpenRgbSettings();
            LoadProfiles();            string rm = Get("ripple", "mode", "auto");
            (rm == "color" ? RipColor : rm == "off" ? RipOff : RipAuto).IsChecked = true;
            RipSpeed.Value = GetD("ripple", "speed", 16); RipWidth.Value = GetD("ripple", "width", 1.6);
            RipLife.Value = GetD("ripple", "life", 0.9); RipStrength.Value = GetD("ripple", "strength", 1.0);
            string g = Get("battery", "gauge", "low");
            (g == "off" ? GaugeOff : g == "always" ? GaugeAlways : GaugeLow).IsChecked = true;
            GaugeLowLevel.Value = GetD("battery", "low", 20);
            BlackSleep.IsChecked = GetB("power", "black_on_sleep", true);
            BlackShutdown.IsChecked = GetB("power", "black_on_shutdown", true);
            PauseLocked.IsChecked = GetB("power", "pause_locked", true);            SelectTag(KbSleep, Get("power", "keyboard_sleep", "default"));
            SelectTag(KbSaving, Get("power", "power_saving", "default"));
            SelectTag(IndicatorBox, Get("battery", "indicator", "default"));
            SelectTag(FollowIdleBox, Get("keyboard", "follow_idle", "hold"));
            SelectTag(WheelModeBox, Get("wheel", "mode", "volume"));
            ShowWheelHint();
            LoadWheelExtras();
            ShowControl(Get("keyboard", "control", "app") == "onboard");
            LoadFixed();
            LoadMacroSets();
            LoadOnboard();
            MacrosEnabled.IsChecked = GetB("macros", "enabled", true);
            int learned = KeyboardLayout.SpecialKeys.Count(k => (_ini.Get("special", k.Name) ?? "").Length > 0);
            SpecialInfo.Text = learned > 0 ? $"using learned codes for {learned} key(s)" : "built in — learning is only needed if the keys don't respond";
            (_app.CloseToTray ? CloseTray : CloseExit).IsChecked = true;
            LoadStartup();
            UpdateLightingCards();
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
        if (hex.Length != 6) hex = "FFFFFF";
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
        string eff = (EffectBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "wave";
        bool two = eff is "wave" or "visor" or "gradient" or "aurora" or "fire" or "heatmap";
        bool one = eff is "static" or "breathing" || two;
        Color1Label.Text = eff switch { "visor" => "Beam", "fire" => "Hot core", "heatmap" => "Hot keys", "gradient" => "Left", _ => "Colour 1" };
        Color2Label.Text = eff switch { "visor" => "Background", "fire" => "Flame", "heatmap" => "Idle keys", "gradient" => "Right", _ => "Colour 2" };
        EffectNote.Text = eff == "heatmap" ? "Keys you use often glow warmer and cool down again. The counts stay in memory only while this effect is on; nothing is saved."
                        : eff == "gradient" ? "A still blend from one colour to the other; it uses no CPU." : "";
        EffectNote.Visibility = EffectNote.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        BeamLabel.Visibility = EffBeam.Visibility = eff == "visor" ? Visibility.Visible : Visibility.Collapsed;
        Color1Label.Visibility = Color1Btn.Visibility = one ? Visibility.Visible : Visibility.Collapsed;
        Color2Label.Visibility = Color2Btn.Visibility = two ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- who runs the keyboard: Claymore Control or the onboard memory ([keyboard] control) ------------------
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

    void Control_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        SetControl(sender == CtlOnboardHome);
    }

    void UseAppControl_Click(object sender, RoutedEventArgs e) => SetControl(false);

    void Source_Changed(object sender, RoutedEventArgs e)
    {
        UpdateLightingCards();
        Set("keyboard", "base", SrcFollow.IsChecked == true ? "follow" : SrcStatic.IsChecked == true ? "static" : "effect");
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
        OrgbStatus.Text = !reachable
            ? "OpenRGB isn't running (or its SDK server is off). Start OpenRGB, then come back here."
            : !configured ? "OpenRGB is running. The keyboard isn't added yet."
            : !visible ? "Keyboard is added — OpenRGB is still detecting it…"
            : st.Sync ? "✔ Synced: OpenRGB is sending colours to the keyboard right now."
            : "Keyboard is in OpenRGB. Pick an effect or colour for “ASUS ROG Claymore II” in OpenRGB (nothing is being sent yet).";
    }

    async void OrgbAdd_Click(object sender, RoutedEventArgs e)
    {
        _orgbBusy = true; OrgbAdd.IsEnabled = false; OrgbStatus.Text = "Adding the keyboard to OpenRGB…";
        string result = await Task.Run(async () =>
        {
            using (var c6 = await OpenRGBClient.ConnectAsync(6))
            {
                if (c6 is null) return "Couldn't reach OpenRGB.";
                c6.AddDevice();
            }
            for (int i = 0; i < 30; i++)                         // OpenRGB rescans; wait for the device (max ~30 s)
            {
                await Task.Delay(1000);
                using var c5 = await OpenRGBClient.ConnectAsync(5);
                if (c5 is not null && c5.DeviceVisible()) return c5.ConfigureMatrix() ? "" : "Added, but the 21 x 7 grid couldn't be set.";
            }
            return "Added, but OpenRGB hasn't shown the device yet — check OpenRGB's device list.";
        });
        _orgbBusy = false;
        if (result.Length > 0) { OrgbStatus.Text = result; return; }
        await RefreshOpenRgbStatus();
    }

    async void OrgbRemove_Click(object sender, RoutedEventArgs e)
    {
        _orgbBusy = true; OrgbRemove.IsEnabled = false; OrgbStatus.Text = "Removing the keyboard from OpenRGB…";
        await Task.Run(async () => { using var c = await OpenRGBClient.ConnectAsync(6); c?.RemoveDevice(); });
        await Task.Delay(2000);
        _orgbBusy = false;
        await RefreshOpenRgbStatus();
    }

    void Effect_Changed(object sender, SelectionChangedEventArgs e)
    {
        UpdateLightingCards();
        if (EffectBox.SelectedItem is ComboBoxItem { Tag: string t }) Set("effect", "name", t);
    }

    void Slider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (sender is not Slider { Tag: string tag } s) return;
        var p = tag.Split(':');
        Set(p[0], p[1], s.Value.ToString(p[2], CultureInfo.InvariantCulture));
    }

    void Check_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: string tag } c) { var p = tag.Split(':'); Set(p[0], p[1], c.IsChecked == true ? "true" : "false"); }
    }

    void Combo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox { Tag: string tag } c && c.SelectedItem is ComboBoxItem { Tag: string v }) { var p = tag.Split(':'); Set(p[0], p[1], v); }
    }

    void RippleMode_Changed(object sender, RoutedEventArgs e) =>
        Set("ripple", "mode", RipColor.IsChecked == true ? "color" : RipOff.IsChecked == true ? "off" : "auto");

    void Gauge_Changed(object sender, RoutedEventArgs e) =>
        Set("battery", "gauge", GaugeOff.IsChecked == true ? "off" : GaugeAlways.IsChecked == true ? "always" : "low");

    void PickColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } b) return;
        var cur = (b.Background as SolidColorBrush)?.Color ?? Colors.White;
        var p = tag.Split(':');
        string what = tag switch { "effect:color1" => Color1Label.Text, "effect:color2" => Color2Label.Text, "ripple:color" => "Ripple colour", _ => "Static colour" };
        // live preview: the keyboard shows the colour while you pick (cancel puts the old one back)
        var dlg = new ColorPickerWindow(cur, _app.RecentColors, what) { Owner = this, Preview = c => Set(p[0], p[1], ColorPickerWindow.Hex(c)) };
        if (dlg.ShowDialog() != true) { FlushPending(); return; }
        string hex = ColorPickerWindow.Hex(dlg.SelectedColor);
        SetSwatch(b, hex);
        Set(p[0], p[1], hex);
        FlushPending();
        _app.RecentColors.Remove(hex);
        _app.RecentColors.Insert(0, hex);
        if (_app.RecentColors.Count > 16) _app.RecentColors.RemoveRange(16, _app.RecentColors.Count - 16);
        _app.Save();
    }

    // ---- macros ----------------------------------------------------------------------------------
    void MacrosEnabled_Click(object sender, RoutedEventArgs e) => Set("macros", "enabled", MacrosEnabled.IsChecked == true ? "true" : "false");

    void RefreshMacroList()
    {
        MacroList.Items.Clear();
        foreach (var (k, v) in KeysIni().Entries("keys")) MacroList.Items.Add($"{k}  →  {v}");
        UpdateKeyTips();
    }

    void MacroList_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (MacroList.SelectedItem is not string s) return;
        string k = s.Split("  →  ")[0];
        if (k is "WheelUp" or "WheelDown") { SelectTag(WheelDirBox, k); MacroKey.SelectedItem = "Wheel"; ShowMacro(); }
        else MacroKey.SelectedItem = k;
    }

    void MacroKey_Changed(object sender, SelectionChangedEventArgs e) => ShowMacro();

    /// <summary>The [keys] entry being edited: the selected key, or for "Wheel" the chosen direction.</summary>
    string? EditKey => MacroKey.SelectedItem is "Wheel" ? (WheelDirBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "WheelUp" : MacroKey.SelectedItem as string;

    void WheelDir_Changed(object sender, SelectionChangedEventArgs e) { if (MacroKey is not null && MacroKey.SelectedItem is "Wheel") ShowMacro(); }

    void ShowMacro()
    {
        StopRecording();
        if (MacroKey.SelectedItem is not string sel || EditKey is not string key) return;
        string a = KeysIni().Get("keys", key) ?? "";
        ShowMacroFixed(key);
        // the logo and the indicator bars are lights without a key: only their colour can be set; the wheel has
        // a mode, and macros only in "Own macros" mode
        bool lightOnly = KeyboardLayout.LightOnly.Contains(sel), wheel = sel == "Wheel";
        bool macroRows = !lightOnly && (!wheel || WheelMode == "macros");
        var mv = macroRows ? Visibility.Visible : Visibility.Collapsed;
        MacroActionLabel.Visibility = MacroType.Visibility = MacroValueLabel.Visibility = MacroValueRow.Visibility = MacroButtons.Visibility = mv;
        WheelLabel.Visibility = WheelEditPanel.Visibility = wheel ? Visibility.Visible : Visibility.Collapsed;
        WheelDirBox.Visibility = WheelMode == "macros" ? Visibility.Visible : Visibility.Collapsed;
        WheelEditNote.Text = WheelMode == "macros" ? "" :
            $"The wheel is set to “{(WheelModeBox.SelectedItem as ComboBoxItem)?.Content}” in this profile; pick “Shortcut or macro per direction” to give it your own shortcuts.";
        MacroColourLabel.Visibility = MacroColourRow.Visibility = wheel || KeyboardLayout.SpecialKeys.Any(k => k.Name == sel) ? Visibility.Collapsed : Visibility.Visible;
        MacroLightNote.Visibility = lightOnly ? Visibility.Visible : Visibility.Collapsed;
        MacroLightNote.Text = LightNoteText;
        MacroColourLabel.Text = lightOnly ? "Colour" : "Key colour";
        MacroFixed.Content = lightOnly ? "Fixed colour for this light" : "Fixed colour for this key";
        int c = a.IndexOf(':');
        string type = a.Length == 0 ? "default" : a.Equals("disabled", StringComparison.OrdinalIgnoreCase) ? "disabled" : c > 0 ? a[..c].Trim().ToLowerInvariant() : "key";
        SelectTag(MacroType, type);
        MacroValue.Text = c > 0 ? a[(c + 1)..].Trim() : "";
        if (type == "media") SelectTag(MacroMedia, MacroValue.Text);
        if (type == "wheel") { InitWheelUi(); SelectTag(MacroWheelAct, MacroValue.Text.ToLowerInvariant()); }
        MacroType_Changed(MacroType, null!);           // refresh the hint (M3 / M4 have a built-in job)
        // highlight the selected key on the preview
        ResetKeyBorders();
        int idx = KeyboardLayout.LightIndex(sel);
        if (_keys.TryGetValue(idx, out var kb)) { kb.border.BorderBrush = Brushes.White; kb.border.BorderThickness = new Thickness(2); }
        if (_specialTiles.TryGetValue(sel, out var st)) { st.BorderBrush = Brushes.White; st.BorderThickness = new Thickness(2); }
    }

    const string LightNoteText = "This is a light without a key, so it has no macro. Give it a fixed colour below, or leave it off so it follows the lighting (the battery bars do that when the battery indicator is set to “follows the lighting”).";

    void MacroType_Changed(object sender, SelectionChangedEventArgs e)
    {
        string t = (MacroType.SelectedItem as ComboBoxItem)?.Tag as string ?? "key";
        MacroValue.Visibility = t is "media" or "disabled" or "default" or "wheel" ? Visibility.Collapsed : Visibility.Visible;
        if (MacroWheelAct is not null) MacroWheelAct.Visibility = t == "wheel" ? Visibility.Visible : Visibility.Collapsed;
        if (t == "wheel") InitWheelUi();
        MacroRecord.Visibility = MacroPick.Visibility = t == "key" ? Visibility.Visible : Visibility.Collapsed;
        if (t != "key") StopRecording();
        MacroMedia.Visibility = t == "media" ? Visibility.Visible : Visibility.Collapsed;
        MacroValueHint.Text = t switch
        {
            "key" => "",
            "text" => "typed exactly as written",
            "run" => @"e.g. notepad.exe, C:\Games\game.exe, https://…",
            "default" => EditKey is string k && BuiltInAction(k) is string b
                ? $"built in: {b} (Save removes a macro)"
                : "no macro: the key works normally (Save removes a macro)",
            "wheel" => "next mode / hold use the wheel's settings (Key: Wheel)",
            _ => ""
        };
    }

    // ---- numpad wheel mode ([wheel] mode, per profile) -------------------------------------------------
    string WheelMode => (WheelModeBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "volume";

    void WheelMode_Changed(object sender, SelectionChangedEventArgs e)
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
        WheelHint.Text = $"Saved in {SlotStore.Label(_slot)}. " + WheelMode switch
        {
            "volume" => "The keyboard changes the Windows volume itself.",
            "scroll" => "Turning the wheel scrolls the window under the mouse; the keyboard's own volume change is switched off.",
            "hscroll" => "Turning the wheel scrolls sideways (up = left, like Shift + mouse wheel) in timelines, spreadsheets and wide pages; the keyboard's volume change is switched off.",
            "zoom" => "Turning the wheel zooms in and out (Ctrl + mouse wheel) in browsers and most apps; the keyboard's volume change is switched off.",
            "brightness" => "Changes the brightness of the monitor under the mouse over DDC/CI (most external monitors; turn DDC/CI on in the monitor's menu). Not tested yet.",
            _ => "Pick a ready-made pair, or pick a direction and give it a shortcut / macro below and Save; the keyboard's volume change is switched off."
        } + " Needs \u201cMacros and remaps enabled\u201d.";
    }

    // ---- preview tooltips: what each key does -----------------------------------------------------------
    void UpdateKeyTips()
    {
        if (MacroKey is null) return;
        IniFile keys; try { keys = KeysIni(); } catch { return; }
        string Tip(string name)
        {
            string label = KeyboardLayout.SpecialKeys.FirstOrDefault(k => k.Name == name).Label ?? KeyboardLayout.Label(name);
            if (name == "Wheel")
            {
                string mode = (WheelModeBox.SelectedItem as ComboBoxItem)?.Content as string ?? "Volume";
                if (WheelMode != "macros") return $"Numpad wheel\n{mode}\nClick to change";
                return $"Numpad wheel — own macros\nUp: {keys.Get("keys", "WheelUp") ?? "—"}\nDown: {keys.Get("keys", "WheelDown") ?? "—"}\nClick to edit";
            }
            string a = keys.Get("keys", name) ?? "";
            string fix = _fixed.TryGetValue(name, out var hex) ? $"\nFixed colour #{hex}" : "";
            return $"{label}\n" + (a.Length > 0 ? "Macro: " + a : BuiltInAction(name) is string b ? "Default: " + b : "Default") + fix + "\nClick to edit";
        }
        foreach (var (_, (b, _)) in _keys) if (b.Tag is string n && !KeyboardLayout.LightOnly.Contains(n)) b.ToolTip = Tip(n);
        // a dot on every key that has a macro or remap, so the preview shows at a glance what is assigned
        foreach (var (n, dot) in _keyDots)
            dot.Visibility = (keys.Get("keys", n) ?? "").Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (n, b) in _specialTiles) b.ToolTip = Tip(n);
    }

    void KeyboardCheck_Click(object sender, RoutedEventArgs e)
    {
        FlushPending();
        new KeyboardCheckWindow(_bridge, k => KeysIni().Get("keys", k)) { Owner = this }.ShowDialog();
        _ = RefreshStatus();
    }

    void LearnKeys_Click(object sender, RoutedEventArgs e)
    {
        FlushPending();
        if (new LearnKeysWindow(_bridge, _ini) { Owner = this }.ShowDialog() == true) LoadValues();
    }

    // ---- recording a key / combination for "Remap to key / combo" -------------------------------------
    bool _recording;
    readonly List<string> _recMods = new();

    void FillMacroPick()
    {
        MacroPick.Items.Clear();
        MacroPick.Items.Add(new ComboBoxItem { Content = "Pick a key…", IsEnabled = false });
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

    void MacroPick_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (MacroPick.SelectedItem is not ComboBoxItem { Tag: string name }) return;
        // after a modifier the picked key joins the combination; otherwise it replaces the value
        var parts = MacroValue.Text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        bool join = parts.Count > 0 && parts.All(p => KeyNames.ComboModifier(p) is not null) && !parts.Contains(name);
        MacroValue.Text = join ? string.Join("+", parts.Append(name)) : name;
        MacroPick.SelectedIndex = 0;
    }

    async void MacroRecord_Click(object sender, RoutedEventArgs e)
    {
        if (_recording) { StopRecording(); return; }
        _recording = true; _recMods.Clear();
        MacroRecord.Content = "Press keys… (Esc cancels)";
        MacroValue.Text = "";
        // the bridge would otherwise run an existing macro instead of letting the key through
        await _bridge.CommandAsync("PAUSE 1");
        Keyboard.Focus(MacroRecord);
    }

    void StopRecording()
    {
        if (!_recording) return;
        _recording = false;
        MacroRecord.Content = "Record";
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

    void MacroSave_Click(object sender, RoutedEventArgs e)
    {
        StopRecording();
        if (EditKey is not string key) { StatusText.Text = "Pick a key first"; return; }
        string t = (MacroType.SelectedItem as ComboBoxItem)?.Tag as string ?? "key";
        if (t == "default") { MacroRemove_Click(sender, e); return; }
        string action = t switch
        {
            "disabled" => "disabled",
            "media" => "media:" + ((MacroMedia.SelectedItem as ComboBoxItem)?.Tag as string ?? "playpause"),
            "wheel" => "wheel:" + ((MacroWheelAct.SelectedItem as ComboBoxItem)?.Tag as string ?? "cycle"),
            _ => $"{t}:{MacroValue.Text.Trim()}"
        };
        if (t is "key" or "text" or "run" && MacroValue.Text.Trim().Length == 0) { StatusText.Text = "Enter a value"; return; }
        var ini = KeysIni(); ini.Set("keys", key, action); ini.Save();
        RefreshMacroList();
    }

    void MacroRemove_Click(object sender, RoutedEventArgs e)
    {
        if (EditKey is not string key) return;
        var ini = KeysIni(); ini.Remove("keys", key); ini.Save();
        RefreshMacroList();
    }

    // ---- settings page ---------------------------------------------------------------------------
    void Close_Changed(object sender, RoutedEventArgs e)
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
            ? (delay is null ? "Keyboard lighting won't start with Windows." : delay == 0 ? "Starts right after you sign in." : $"Starts {delay} s after you sign in.")
            : "Couldn't change the startup setting: " + err;
    }

    void Startup_Changed(object sender, RoutedEventArgs e) => ApplyStartup();
    void StartDelay_Changed(object sender, SelectionChangedEventArgs e) { if (StartDelay?.IsChecked == true) ApplyStartup(); }

    // ---- OpenRGB location / profile ----------------------------------------------------------------
    void LoadOpenRgbSettings()
    {
        bool was = _loading; _loading = true;
        try
        {
            string? exe = OpenRgbLocator.FindExe(_app);
            OrgbPathBox.Text = exe ?? "Not found — use Browse…";
            var (taskExe, taskProfile, taskName) = OpenRgbLocator.FromTask();
            OrgbProfileBox.Items.Clear();
            OrgbProfileBox.Items.Add(new ComboBoxItem { Tag = null, Content = taskProfile is null ? "Automatic (none found)" : $"Automatic — same as your sign-in task (“{taskProfile}”)" });
            OrgbProfileBox.Items.Add(new ComboBoxItem { Tag = "", Content = "No profile" });
            foreach (var n in OpenRgbLocator.Profiles(exe)) OrgbProfileBox.Items.Add(new ComboBoxItem { Tag = n, Content = n });
            OrgbProfileBox.SelectedItem = OrgbProfileBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, _app.OpenRgbProfile)) ?? OrgbProfileBox.Items[0];
            string src = _app.OpenRgbPath is not null && exe == _app.OpenRgbPath ? "chosen by you"
                       : taskExe is not null && exe == taskExe ? $"from your sign-in task “{taskName}”"
                       : exe is null ? "" : "found automatically";
            OrgbHint.Text = exe is null
                ? "OpenRGB wasn't found. Click Browse… and pick OpenRGB.exe."
                : $"Program {src}. “Open OpenRGB” brings an OpenRGB window that is already running to the front; otherwise it starts this program with the profile above, so you always get your own setup.";
        }
        finally { _loading = was; }
    }

    string? PickOpenRgb()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Where is OpenRGB.exe?", Filter = "OpenRGB|OpenRGB.exe|Programs (*.exe)|*.exe",
            InitialDirectory = Path.GetDirectoryName(OpenRgbLocator.FindExe(_app) ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "\\")
        };
        if (dlg.ShowDialog(this) != true) return null;
        _app.OpenRgbPath = dlg.FileName; _app.Save();
        LoadOpenRgbSettings();
        return dlg.FileName;
    }

    void OrgbBrowse_Click(object sender, RoutedEventArgs e) => PickOpenRgb();

    void OrgbDetect_Click(object sender, RoutedEventArgs e)
    {
        _app.OpenRgbPath = null; _app.OpenRgbProfile = null; _app.Save();
        LoadOpenRgbSettings();
    }

    void OrgbProfile_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || OrgbProfileBox.SelectedItem is not ComboBoxItem it) return;
        _app.OpenRgbProfile = it.Tag as string; _app.Save();
    }

    void OpenOpenRGB_Click(object sender, RoutedEventArgs e)
    {
        string? exe = OpenRgbLocator.FindExe(_app);
        if (exe is null)
        {
            if (MessageBox.Show(this, "OpenRGB wasn't found. Show me where OpenRGB.exe is?", "Claymore Control", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
            exe = PickOpenRgb();
            if (exe is null) return;
        }
        if (OpenRgbLocator.Open(exe, OpenRgbLocator.FindProfile(_app)) is { } err)
            MessageBox.Show(this, "Couldn't start OpenRGB: " + err, "Claymore Control");
    }

    void OpenIni_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo("notepad.exe", $"\"{_ini.Path}\"") { UseShellExecute = true });

    void OpenLogs_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Path.GetDirectoryName(_ini.Path)}\"") { UseShellExecute = true });

    // ---- close / tray ----------------------------------------------------------------------------
    protected override void OnClosing(CancelEventArgs e)
    {
        FlushPending();
        if (!_app.AskedCloseBehaviour)
        {
            var r = MessageBox.Show(this,
                "Keep Claymore Control in the tray when you close the window?\n\nYes: minimise to the tray\nNo: exit (your lighting keeps running either way)\n\nYou can change this later in Settings.",
                "Claymore Control", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (r == MessageBoxResult.Cancel) { e.Cancel = true; return; }
            _app.CloseToTray = r == MessageBoxResult.Yes; _app.AskedCloseBehaviour = true; _app.Save();
            _loading = true; (_app.CloseToTray ? CloseTray : CloseExit).IsChecked = true; _loading = false;
        }
        if (_app.CloseToTray && !_exiting)
        {
            e.Cancel = true;
            EnsureTray();
            Hide();
            TrimMemory();
            return;
        }
        _tray?.Dispose();
        _bridge.Dispose();
        Application.Current.Shutdown();
    }

    bool _exiting;

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);

    /// <summary>When hidden or minimised, give memory back to Windows so the tray icon costs only a few MB.</summary>
    internal static void TrimMemory()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
        GC.WaitForPendingFinalizers();
        SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, -1, -1);
    }

    void EnsureTray()
    {
        if (_tray is not null) return;
        System.Drawing.Icon? icon = null;
        try { icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!); } catch { }
        _tray = new WinForms.NotifyIcon { Icon = icon ?? System.Drawing.SystemIcons.Application, Text = "Claymore Control", Visible = true };
        _tray.DoubleClick += (_, _) => ShowFromTray();
        var menu = new WinForms.ContextMenuStrip();
        menu.Opening += (_, _) => BuildTrayMenu(menu);
        BuildTrayMenu(menu);
        _tray.ContextMenuStrip = menu;
    }

    static readonly (string tag, string name)[] TrayEffects =
        { ("static", "Static"), ("breathing", "Breathing"), ("cycle", "Colour cycle"), ("rainbow", "Rainbow wave"), ("wave", "Two-colour wave"), ("visor", "Visor"),
          ("gradient", "Gradient"), ("aurora", "Aurora"), ("fire", "Fire"), ("heatmap", "Typing heatmap") };

    /// <summary>Tray quick-switch: profiles, effects, who controls the keyboard, ripples on/off.</summary>
    void BuildTrayMenu(WinForms.ContextMenuStrip menu)
    {
        FlushPending();
        _ini.Load(); _slotIni.Load();
        string bas = Get("keyboard", "base", "effect"), eff = Get("effect", "name", "wave"), rip = Get("ripple", "mode", "auto");
        menu.Items.Clear();
        var open = new WinForms.ToolStripMenuItem("Open Claymore Control", null, (_, _) => ShowFromTray()) { Font = new System.Drawing.Font(menu.Font, System.Drawing.FontStyle.Bold) };
        menu.Items.Add(open);
        menu.Items.Add(new WinForms.ToolStripSeparator());

        var prof = new WinForms.ToolStripMenuItem("Profile");
        for (int i = 1; i <= SlotStore.Count; i++)
        {
            int n = i;
            prof.DropDownItems.Add(new WinForms.ToolStripMenuItem(SlotStore.Label(n), null, async (_, _) => await SelectProfile(n)) { Checked = n == _slot });
        }
        menu.Items.Add(prof);

        var looks = new WinForms.ToolStripMenuItem("Load a look");
        foreach (var n in ProfileStore.List())
            looks.DropDownItems.Add(new WinForms.ToolStripMenuItem(n, null, (_, _) => ApplyLook(n)));
        if (looks.DropDownItems.Count == 0) looks.DropDownItems.Add(new WinForms.ToolStripMenuItem("(no looks yet)") { Enabled = false });
        menu.Items.Add(looks);

        var effects = new WinForms.ToolStripMenuItem("Effect");
        foreach (var (tag, name) in TrayEffects)
            effects.DropDownItems.Add(new WinForms.ToolStripMenuItem(name, null, (_, _) => TrayWrite(("keyboard", "base", "effect"), ("effect", "name", tag)))
                { Checked = bas == "effect" && eff == tag });
        menu.Items.Add(effects);

        bool onb = Get("keyboard", "control", "app") == "onboard";
        menu.Items.Add(new WinForms.ToolStripMenuItem("Onboard memory mode", null, (_, _) => SetControl(!onb)) { Checked = onb });
        menu.Items.Add(new WinForms.ToolStripMenuItem("Controlled by OpenRGB", null, (_, _) =>
            TrayWrite(("keyboard", "base", bas == "follow" ? "effect" : "follow"))) { Checked = bas == "follow" });
        menu.Items.Add(new WinForms.ToolStripMenuItem("Ripples", null, (_, _) =>
        {
            if (rip != "off") { _app.LastRippleMode = rip; _app.Save(); }
            TrayWrite(("ripple", "mode", rip == "off" ? (_app.LastRippleMode is "color" ? "color" : "auto") : "off"));
        }) { Checked = rip != "off" });

        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) =>
        {
            _exiting = true;
            if (IsLoaded) Close();
            else { FlushPending(); _tray?.Dispose(); _bridge.Dispose(); Application.Current.Shutdown(); }   // started in the tray, never shown
        });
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
        LookBox.Items.Clear();
        LookBox.Items.Add(new ComboBoxItem { Content = "Load a look…", IsEnabled = false });
        foreach (var n in ProfileStore.List()) LookBox.Items.Add(new ComboBoxItem { Content = n, Tag = n });
        LookBox.SelectedIndex = 0;
        LookDelete.IsEnabled = false;
        _loading = was;
    }

    async void Profile_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProfileBox.SelectedItem is not ComboBoxItem { Tag: int n } || n == _slot) return;
        await SelectProfile(n);
    }

    void ProfileRename_Click(object sender, RoutedEventArgs e)
    {
        var d = new InputDialog("Rename profile " + _slot, "Profile name", SlotStore.Name(_slot), ProfileStore.Validate) { Owner = this };
        if (d.ShowDialog() != true) return;
        try { SlotStore.SetName(_slot, d.Value); } catch (Exception ex) { StatusText.Text = "Couldn't rename: " + ex.Message; return; }
        LoadProfiles();
        LoadOnboard();
    }

    /// <summary>Loads a saved look into the profile in use (the bridge picks it up within a second).</summary>
    void ApplyLook(string name)
    {
        FlushPending();
        try { if (!ProfileStore.Apply(name, _slotIni)) { StatusText.Text = $"Look “{name}” wasn't found"; return; } }
        catch (Exception ex) { StatusText.Text = "Couldn't load the look: " + ex.Message; return; }
        _app.ActiveProfile = name; _app.Save();
        if (IsVisible) LoadValues();
        if (OnTab("Lighting") && SrcFollow.IsChecked == true) _ = RefreshOpenRgbStatus();
        StatusText.Text = $"Loaded “{name}” into {SlotStore.Label(_slot)}";
    }

    void Look_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LookBox.SelectedItem is not ComboBoxItem { Tag: string name }) return;
        ApplyLook(name);
        bool was = _loading; _loading = true;
        LookBox.SelectedItem = LookBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => i.Tag as string == name);
        _loading = was;
        LookDelete.IsEnabled = true;
    }

    void LookSave_Click(object sender, RoutedEventArgs e)
    {
        var d = new InputDialog("Save as look", "Look name", "My look", n =>
            ProfileStore.Validate(n) ?? (ProfileStore.Exists(n.Trim()) ? "A look with that name already exists." : null)) { Owner = this };
        if (d.ShowDialog() != true) return;
        FlushPending();
        try { ProfileStore.Save(d.Value, _slotIni); } catch (Exception ex) { StatusText.Text = "Couldn't save the look: " + ex.Message; return; }
        LoadProfiles();
        StatusText.Text = $"Saved the look “{d.Value}”";
    }

    void LookDelete_Click(object sender, RoutedEventArgs e)
    {
        if (LookBox.SelectedItem is not ComboBoxItem { Tag: string name }) return;
        if (MessageBox.Show(this, $"Delete the look “{name}”? Profiles that use it keep their lighting.", "Claymore Control",
                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        ProfileStore.Delete(name);
        if (_app.ActiveProfile == name) { _app.ActiveProfile = null; _app.Save(); }
        LoadProfiles();
    }

    // ---- layout / first run ----------------------------------------------------------------------
    void FillMacroKeys()
    {
        var sel = MacroKey.SelectedItem;
        MacroKey.ItemTemplate ??= KeyDisplayConverter.Template();       // items stay key names; shown as the local key cap
        MacroKey.Items.Clear();
        foreach (var n in KeyboardLayout.NamesFor(_iso).Where(n => n is not ("LogoLeft" or "LogoRight" or "Fn"))) MacroKey.Items.Add(n);
        foreach (var (n, _) in KeyboardLayout.SpecialKeys.Where(k => !k.Name.StartsWith("Wheel"))) MacroKey.Items.Add(n);   // numpad M1-M4 (no light)
        MacroKey.Items.Add("Wheel");                                                     // the numpad wheel: mode + its two directions
        foreach (var n in KeyboardLayout.LightOnly) MacroKey.Items.Add(n);               // logo + indicator bars (colour only)
        if (sel is not null && MacroKey.Items.Contains(sel)) MacroKey.SelectedItem = sel;
    }

    void SetLayout(bool iso)
    {
        _iso = iso;
        BuildKeys(_side.Length > 0 ? _side : "right");
        FillMacroKeys();
    }

    void Layout_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LayoutBox.SelectedItem is not ComboBoxItem { Tag: string t }) return;
        Set("keyboard", "layout", t);
        SetLayout(t == "iso");
    }

    void LoadLabelLayouts()
    {
        LabelsBox.Items.Clear();
        LabelsBox.Items.Add(new ComboBoxItem { Content = "Follow Windows (the language you type in)", Tag = "auto" });
        foreach (var (h, name) in KeyboardLayout.Installed())
            LabelsBox.Items.Add(new ComboBoxItem { Content = name, Tag = h.ToInt64().ToString("X") });
        SelectTag(LabelsBox, KeyboardLayout.LabelLayout == IntPtr.Zero ? "auto" : KeyboardLayout.LabelLayout.ToInt64().ToString("X"));
    }

    void Labels_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LabelsBox.SelectedItem is not ComboBoxItem { Tag: string t }) return;
        Set("keyboard", "labels", t);
        KeyboardLayout.SetLabels(t);
        SetLayout(_iso);           // redraws the preview labels and the macro key list
        FillMacroPick();
    }

    void TrayAtSignIn_Click(object sender, RoutedEventArgs e)
    {
        try { StartupManager.TrayAtSignIn = TrayAtSignIn.IsChecked == true; }
        catch (Exception ex) { StatusText.Text = "Couldn't change the setting: " + ex.Message; }
    }

    void FirstRun_Click(object sender, RoutedEventArgs e) => RunFirstRun();

    void RunFirstRun()
    {
        FlushPending();
        var w = new FirstRunWindow(_ini, _app) { Owner = this };
        bool done = w.ShowDialog() == true;
        _app.FirstRunDone = true; _app.Save();     // skipping also counts; it can be run again from Settings
        if (!done) return;
        _ini.Load();
        SetLayout(!string.Equals(_ini.Get("keyboard", "layout"), "ansi", StringComparison.OrdinalIgnoreCase));
        LoadValues();
        if (w.WantsOpenRgb) Select("Profiles", "Lighting");
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        LoadValues();
    }
}
