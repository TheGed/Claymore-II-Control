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
        _iso = !string.Equals(_ini.Get("keyboard", "layout"), "ansi", StringComparison.OrdinalIgnoreCase);
        BuildKeys("right");
        FillMacroKeys();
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
        var label = (Brush)new BrushConverter().ConvertFrom("#CCFFFFFF")!;
        foreach (var k in KeyboardLayout.Keys(side, _iso))
        {
            // a key drawn in two pieces (ISO Enter) shares one brush
            var brush = k.Index >= 0 && _keys.TryGetValue(k.Index, out var prev) ? prev.brush : new SolidColorBrush(Color.FromRgb(40, 40, 46));
            var b = new Border
            {
                Width = k.W * Unit - 4, Height = k.H * Unit - 4, CornerRadius = new CornerRadius(5),
                Background = brush, BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
                Cursor = Cursors.Hand, ToolTip = k.Name, Tag = k.Name,
                Child = new TextBlock { Text = k.Label, FontSize = 10, Foreground = label, Margin = new Thickness(5, 3, 0, 0) }
            };
            b.MouseLeftButtonUp += Key_Click;
            b.MouseLeftButtonDown += Key_PaintDown; b.MouseEnter += Key_PaintEnter;
            Canvas.SetLeft(b, k.X * Unit + 2); Canvas.SetTop(b, k.Y * Unit + 2 + PreviewTop);
            KeyCanvas.Children.Add(b);
            if (k.Index >= 0) _keys.TryAdd(k.Index, (b, brush));
        }
        // top-left of the main keyboard: the logo (key-table entries 0 and 1) and the battery-indicator bars
        // (rendered by the bridge right after the key table)
        double left = (side == "left" ? 4.25 : 0) * Unit + 4;
        for (int j = 0; j < 2 + KeyboardLayout.IndicatorBars; j++)
        {
            bool logo = j < 2;
            var brush = new SolidColorBrush(Color.FromRgb(40, 40, 46));
            var b = new Border
            {
                Width = logo ? 20 : 30, Height = logo ? 20 : 10, CornerRadius = new CornerRadius(logo ? 10 : 3), Background = brush,
                BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
                ToolTip = logo ? "Logo" : "Battery indicator (shows these colours when it is set to “follows the lighting”)"
            };
            if (logo) { b.Tag = KeyboardLayout.Names[j]; b.Cursor = Cursors.Hand; b.MouseLeftButtonDown += Key_PaintDown; b.MouseEnter += Key_PaintEnter; }
            Canvas.SetLeft(b, left + (logo ? j * 24 : 58 + (j - 2) * 34)); Canvas.SetTop(b, logo ? 4 : 9);
            KeyCanvas.Children.Add(b);
            _keys[logo ? j : KeyboardLayout.Names.Length + j - 2] = (b, brush);
        }
        ResetKeyBorders();
    }

    const double PreviewTop = 30;                 // strip above the keys for the logo and the indicator bars

    async Task RefreshFrame()
    {
        var f = await _bridge.FrameAsync();
        if (f is null) return;
        var (side, rgb) = f.Value;
        if (side != _side) BuildKeys(side);
        foreach (var (i, (_, brush)) in _keys)
            if (i * 3 + 2 < rgb.Length) brush.Color = Color.FromRgb(rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]);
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
        StatusText.Text = s.Connected ? $"Connected · bridge {s.Version}" : "Keyboard not found";
        HomeConn.Text = s.Connected ? "Connected" : "Not found";
        HomeSide.Text = s.Side == "left" ? "Left" : "Right";
        HomeBattery.Text = s.Battery >= 0 ? $"{s.Battery}%" : "Not reported";
        HomeMode.Text = (_ini.Get("keyboard", "base") ?? "effect") switch
        {
            "follow" => s.Sync ? "OpenRGB (synced)" : "OpenRGB (waiting)",
            "static" => "Static colour",
            _ => "Built-in effect"
        };
        if (_page == "Lighting" && SrcFollow.IsChecked == true && !_orgbBusy) _ = RefreshOpenRgbStatus();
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
        if (Painting) return;                                   // painting fixed colours (handled on mouse down)
        if (_page != "Macros") { Select("Macros"); }
        if (MacroKey.Items.Contains(name)) MacroKey.SelectedItem = name;
    }

    // ---- navigation ----------------------------------------------------------------------------
    void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Nav.SelectedItem is not ListBoxItem { Tag: string page } item || HomePage is null) return;
        _page = page;
        string c = item.Content as string ?? page;
        PageTitle.Text = c.Contains("  ") ? c.Split("  ", 2)[1].Trim() : c;
        foreach (var (p, el) in new (string, FrameworkElement)[] { ("Home", HomePage), ("Lighting", LightingPage), ("Ripple", RipplePage),
                 ("Battery", BatteryPage), ("Power", PowerPage), ("Onboard", OnboardPage), ("Macros", MacrosPage), ("Apps", AppsPage), ("Settings", SettingsPage) })
            el.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed;
        PreviewCard.Visibility = page is "Home" or "Lighting" or "Ripple" or "Macros" ? Visibility.Visible : Visibility.Collapsed;
        if (page == "Macros") RefreshMacroList();
        if (page == "Apps") LoadApps();
        if (page != "Lighting") StopPainting();
        if (page != "Onboard" && OnbShow.IsChecked == true) { OnbShow.IsChecked = false; _ = _bridge.OnboardAsync("SHOW 0"); }
        if (page == "Onboard") _ = RefreshStatus();
        if (page == "Lighting" && SrcFollow.IsChecked == true) _ = RefreshOpenRgbStatus();
        UpdateTimers();
    }

    void Select(string page)
    {
        foreach (ListBoxItem it in Nav.Items) if ((string)it.Tag == page) { Nav.SelectedItem = it; break; }
    }

    // ---- settings <-> ini ----------------------------------------------------------------------
    string Get(string section, string key, string def) => _ini.Get(section, key) ?? def;
    double GetD(string section, string key, double def) =>
        double.TryParse(_ini.Get(section, key), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : def;
    bool GetB(string section, string key, bool def) => _ini.Get(section, key) is { } v ? v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1" : def;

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
            _ini.Load();
            foreach (var ((s, k), v) in _pending)
                if (s == "fixed" && v.Length == 0) _ini.Remove(s, k); else _ini.Set(s, k, v);   // empty = key no longer fixed
            _ini.Save();
            _pending.Clear();
        }
        catch (Exception ex) { StatusText.Text = "Couldn't save settings: " + ex.Message; }
    }

    void LoadValues()
    {
        _loading = true;
        try
        {
            _ini.Load();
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
            BlackShutdown.IsChecked = GetB("power", "black_on_shutdown", true);            SelectTag(KbSleep, Get("power", "keyboard_sleep", "default"));
            SelectTag(KbSaving, Get("power", "power_saving", "default"));
            SelectTag(IndicatorBox, Get("battery", "indicator", "default"));
            SelectTag(FollowIdleBox, Get("keyboard", "follow_idle", "hold"));
            LoadFixed();
            LoadMacroSets();
            LoadOnboard();
            MacrosEnabled.IsChecked = GetB("macros", "enabled", true);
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
    }

    void MacroList_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (MacroList.SelectedItem is string s) MacroKey.SelectedItem = s.Split("  →  ")[0];
    }

    void MacroKey_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (MacroKey.SelectedItem is not string key) return;
        string a = KeysIni().Get("keys", key) ?? "";
        ShowMacroFixed(key);
        int c = a.IndexOf(':');
        string type = a.Equals("disabled", StringComparison.OrdinalIgnoreCase) ? "disabled" : c > 0 ? a[..c].Trim().ToLowerInvariant() : "key";
        SelectTag(MacroType, type);
        MacroValue.Text = c > 0 ? a[(c + 1)..].Trim() : "";
        if (type == "media") SelectTag(MacroMedia, MacroValue.Text);
        // highlight the selected key on the preview
        ResetKeyBorders();
        int idx = Array.IndexOf(KeyboardLayout.Names, key);
        if (_keys.TryGetValue(idx, out var kb)) { kb.border.BorderBrush = Brushes.White; kb.border.BorderThickness = new Thickness(2); }
    }

    void MacroType_Changed(object sender, SelectionChangedEventArgs e)
    {
        string t = (MacroType.SelectedItem as ComboBoxItem)?.Tag as string ?? "key";
        MacroValue.Visibility = t is "media" or "disabled" ? Visibility.Collapsed : Visibility.Visible;
        MacroMedia.Visibility = t == "media" ? Visibility.Visible : Visibility.Collapsed;
        MacroValueHint.Text = t switch
        {
            "key" => "e.g. Ctrl+Shift+Esc, Enter, F13, Win+D",
            "text" => "typed exactly as written",
            "run" => @"e.g. notepad.exe, C:\Games\game.exe, https://…",
            _ => ""
        };
    }

    void MacroSave_Click(object sender, RoutedEventArgs e)
    {
        if (MacroKey.SelectedItem is not string key) { StatusText.Text = "Pick a key first"; return; }
        string t = (MacroType.SelectedItem as ComboBoxItem)?.Tag as string ?? "key";
        string action = t switch
        {
            "disabled" => "disabled",
            "media" => "media:" + ((MacroMedia.SelectedItem as ComboBoxItem)?.Tag as string ?? "playpause"),
            _ => $"{t}:{MacroValue.Text.Trim()}"
        };
        if (t is "key" or "text" or "run" && MacroValue.Text.Trim().Length == 0) { StatusText.Text = "Enter a value"; return; }
        var ini = KeysIni(); ini.Set("keys", key, action); ini.Save();
        RefreshMacroList();
    }

    void MacroRemove_Click(object sender, RoutedEventArgs e)
    {
        if (MacroKey.SelectedItem is not string key) return;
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
        _ini.Load();
        string bas = Get("keyboard", "base", "effect"), eff = Get("effect", "name", "wave"), rip = Get("ripple", "mode", "auto");
        menu.Items.Clear();
        var open = new WinForms.ToolStripMenuItem("Open Claymore Control", null, (_, _) => ShowFromTray()) { Font = new System.Drawing.Font(menu.Font, System.Drawing.FontStyle.Bold) };
        menu.Items.Add(open);
        menu.Items.Add(new WinForms.ToolStripSeparator());

        var prof = new WinForms.ToolStripMenuItem("Profile");
        foreach (var n in ProfileStore.List())
            prof.DropDownItems.Add(new WinForms.ToolStripMenuItem(n, null, (_, _) => ApplyProfile(n)) { Checked = n == _app.ActiveProfile });
        if (prof.DropDownItems.Count == 0) prof.DropDownItems.Add(new WinForms.ToolStripMenuItem("(no profiles yet)") { Enabled = false });
        menu.Items.Add(prof);

        var effects = new WinForms.ToolStripMenuItem("Effect");
        foreach (var (tag, name) in TrayEffects)
            effects.DropDownItems.Add(new WinForms.ToolStripMenuItem(name, null, (_, _) => TrayWrite(("keyboard", "base", "effect"), ("effect", "name", tag)))
                { Checked = bas == "effect" && eff == tag });
        menu.Items.Add(effects);

        if (_last is { Connected: true, Profiles: > 0 })
        {
            var onb = new WinForms.ToolStripMenuItem("Onboard profile");
            for (int i = 1; i <= Math.Min(OnboardStore.Slots, _last.Profiles); i++)
            {
                int n = i;
                onb.DropDownItems.Add(new WinForms.ToolStripMenuItem("Profile " + n, null, async (_, _) => await OnbSwitch(n)) { Checked = n == _last.Profile });
            }
            menu.Items.Add(onb);
        }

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
        _ini.Load();
        foreach (var (s, k, v) in values) _ini.Set(s, k, v);
        try { _ini.Save(); } catch (Exception ex) { StatusText.Text = "Couldn't save settings: " + ex.Message; }
        if (IsVisible) LoadValues();
    }

    // ---- profiles --------------------------------------------------------------------------------
    void LoadProfiles()
    {
        bool was = _loading; _loading = true;
        ProfileBox.Items.Clear();
        foreach (var n in ProfileStore.List()) ProfileBox.Items.Add(n);
        ProfileBox.SelectedItem = _app.ActiveProfile is { } a && ProfileBox.Items.Contains(a) ? a : null;
        _loading = was;
        bool sel = ProfileBox.SelectedItem is not null;
        ProfileUpdate.IsEnabled = ProfileRename.IsEnabled = ProfileDelete.IsEnabled = sel;
    }

    void ApplyProfile(string name)
    {
        FlushPending();
        try { if (!ProfileStore.Apply(name, _ini)) { StatusText.Text = $"Profile “{name}” wasn't found"; return; } }
        catch (Exception ex) { StatusText.Text = "Couldn't apply the profile: " + ex.Message; return; }
        _app.ActiveProfile = name; _app.Save();
        if (IsVisible) LoadValues();
        if (_page == "Lighting" && SrcFollow.IsChecked == true) _ = RefreshOpenRgbStatus();
    }

    void Profile_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProfileBox.SelectedItem is not string name) return;
        ApplyProfile(name);
    }

    string? AskName(string title, string initial, string? except = null)
    {
        var d = new InputDialog(title, "Profile name", initial, n =>
            ProfileStore.Validate(n) ?? (!string.Equals(n, except, StringComparison.OrdinalIgnoreCase) && ProfileStore.Exists(n) ? "A profile with that name already exists." : null))
            { Owner = this };
        return d.ShowDialog() == true ? d.Value : null;
    }

    void ProfileSaveNew_Click(object sender, RoutedEventArgs e)
    {
        if (AskName("Save profile", "My look") is not { } name) return;
        FlushPending();
        try { ProfileStore.Save(name, _ini); } catch (Exception ex) { StatusText.Text = "Couldn't save the profile: " + ex.Message; return; }
        _app.ActiveProfile = name; _app.Save();
        LoadProfiles();
    }

    void ProfileUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (ProfileBox.SelectedItem is not string name) return;
        FlushPending();
        try { ProfileStore.Save(name, _ini); StatusText.Text = $"Saved “{name}”"; }
        catch (Exception ex) { StatusText.Text = "Couldn't save the profile: " + ex.Message; }
    }

    void ProfileRename_Click(object sender, RoutedEventArgs e)
    {
        if (ProfileBox.SelectedItem is not string name || AskName("Rename profile", name, except: name) is not { } to || to == name) return;
        try { ProfileStore.Rename(name, to); } catch (Exception ex) { StatusText.Text = "Couldn't rename: " + ex.Message; return; }
        if (_app.ActiveProfile == name) { _app.ActiveProfile = to; _app.Save(); }
        LoadProfiles();
    }

    void ProfileDelete_Click(object sender, RoutedEventArgs e)
    {
        if (ProfileBox.SelectedItem is not string name) return;
        if (MessageBox.Show(this, $"Delete the profile “{name}”? Your current lighting stays as it is.", "Claymore Control",
                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        ProfileStore.Delete(name);
        if (_app.ActiveProfile == name) { _app.ActiveProfile = null; _app.Save(); }
        LoadProfiles();
    }

    // ---- layout / first run ----------------------------------------------------------------------
    void FillMacroKeys()
    {
        var sel = MacroKey.SelectedItem;
        MacroKey.Items.Clear();
        foreach (var n in KeyboardLayout.NamesFor(_iso).Where(n => n is not ("LogoLeft" or "LogoRight" or "Fn"))) MacroKey.Items.Add(n);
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
        if (w.WantsOpenRgb) Select("Lighting");
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        LoadValues();
    }
}
