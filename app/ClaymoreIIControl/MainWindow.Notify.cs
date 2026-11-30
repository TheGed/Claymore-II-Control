using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.13 (user, 2026-11-30): Lighting › Notification Light. The app notices Windows notifications
/// (Services/NotificationWatcher: only the sending app, never the text) and asks the bridge to play a look on the ROG
/// logo's two LEDs (NOTIFY SHOW / REMIND, bridge Bridge.Effects.cs). The logo's own look when nothing plays is the
/// bridge setting [logo] (own, style, color, color2, speed, brightness).</summary>
public partial class MainWindow
{
    static readonly (string Tag, string Label)[] NotifyStyles =
    {
        ("double", "Double blink"), ("flash", "Flash"), ("breathe", "Breathe"), ("heartbeat", "Heartbeat"),
        ("alternate", "Left and right in turn"), ("wave", "Colour wave (both colours)"), ("rainbow", "Rainbow"),
        ("static", "Solid colour"), ("split", "Left / right colour"),
    };
    static readonly int[] NotifySecondsList = { 2, 3, 5, 10, 20, 30, 60 };

    readonly NotificationWatcher _notes = new();
    readonly DispatcherTimer _remindTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    // notifications waiting for the reminder: id -> (arrived, first input after it, look)
    readonly Dictionary<uint, (DateTime At, DateTime FirstInput, string Look)> _remind = new();
    DateTime _remindSent = DateTime.MinValue;
    bool _remindOn, _notifyLoading;
    string _notifyLast = "";

    Pages.LightingPage LPn => LightingPage;

    void InitNotify()
    {
        _notifyLoading = true;
        foreach (var (tag, label) in NotifyStyles)
        {
            LPn.NotifyStyleBox.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
            LPn.NotifyRemindStyleBox.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
            LPn.LogoStyleBox.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
        }
        LPn.LogoStyleBox.Items.Add(new ComboBoxItem { Content = "Off (dark)", Tag = "off" });
        foreach (int s in NotifySecondsList) LPn.NotifySecondsBox.Items.Add(new ComboBoxItem { Content = s == 1 ? "1 second" : $"{s} seconds", Tag = s.ToString(CultureInfo.InvariantCulture) });
        LoadNotify();
        _notifyLoading = false;
        _notes.Arrived += OnNotification;
        _notes.Removed += ids => { if (_app.NotifyRemind == "cleared") foreach (var id in ids) _remind.Remove(id); };
        _remindTimer.Tick += (_, _) => RemindTick();
        if (_app.NotifyOn && !UiTestMode.On) _ = StartNotes();
        ShowNotifyAccess();
    }

    void LoadNotify()
    {
        bool was = _notifyLoading; _notifyLoading = true;
        LPn.NotifyOnBox.IsChecked = _app.NotifyOn;
        SelectByTag(LPn.NotifyStyleBox, _app.NotifyStyle);
        SetSwatch(LPn.NotifyColor1Btn, _app.NotifyColor); SetSwatch(LPn.NotifyColor2Btn, _app.NotifyColor2);
        LPn.NotifySpeed.Value = Math.Clamp(_app.NotifySpeed, 0.3, 3);
        LPn.NotifyBright.Value = Math.Clamp(_app.NotifyBright, 10, 100);
        SelectByTag(LPn.NotifySecondsBox, _app.NotifySeconds.ToString(CultureInfo.InvariantCulture));
        if (LPn.NotifySecondsBox.SelectedIndex < 0) SelectByTag(LPn.NotifySecondsBox, "5");
        SelectByTag(LPn.NotifyRemindBox, _app.NotifyRemind);
        SelectByTag(LPn.NotifyRemindStyleBox, _app.NotifyRemindStyle);
        LPn.NotifyQuietBox.IsChecked = _app.NotifyQuiet; LPn.NotifyWakeBox.IsChecked = _app.NotifyWake;
        _ini.Load();
        LPn.LogoOwnBox.IsChecked = GetIni("own", "false") is "true" or "1";
        SelectByTag(LPn.LogoStyleBox, GetIni("style", "static"));
        SetSwatch(LPn.LogoColor1Btn, GetIni("color", "FFFFFF")); SetSwatch(LPn.LogoColor2Btn, GetIni("color2", "0078FF"));
        LPn.LogoSpeed.Value = Math.Clamp(Num(GetIni("speed", "1"), 1), 0.3, 3);
        LPn.LogoBright.Value = Math.Clamp(Num(GetIni("brightness", "100"), 100), 0, 100);
        NotifyEnable();
        BuildNotifyApps();
        _notifyLoading = was;

        string GetIni(string k, string def) => _ini.Get("logo", k) ?? def;
        static double Num(string s, double def) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : def;
    }

    void NotifyEnable()
    {
        bool on = LPn.NotifyOnBox.IsChecked == true;
        LPn.NotifyLookGrid.IsEnabled = LPn.NotifyRemindBox.IsEnabled = LPn.NotifyQuietBox.IsEnabled = LPn.NotifyWakeBox.IsEnabled = on;
        LPn.NotifyRemindStyleBox.IsEnabled = LPn.NotifyRemindTryBtn.IsEnabled = on && _app.NotifyRemind != "off";
        LPn.LogoLookGrid.IsEnabled = LPn.LogoOwnBox.IsChecked == true;
        ShowColourRow(false);
        ShowColourRow(true);
    }
    /// <summary>How many colours a style uses: 0 (rainbow, off), 1, or 2 (left / right or a pair).</summary>
    static int ColourCount(string? style) => style switch
    {
        "rainbow" or "off" => 0,
        "split" or "alternate" or "wave" => 2,
        _ => 1,
    };
    static string? SelTag(ComboBox b) => (b.SelectedItem as ComboBoxItem)?.Tag as string;

    /// <summary>v1.9.13 (user): one colour button for one-colour effects, two (+ the two-colour presets) for two-colour
    /// effects, none for Rainbow / Off.</summary>
    void ShowColourRow(bool logo)
    {
        string? style = logo ? SelTag(LPn.LogoStyleBox) ?? "static" : _app.NotifyStyle;
        int k = ColourCount(style);
        var label = logo ? LPn.LogoColorsLabel : LPn.NotifyColorsLabel;
        var panel = logo ? LPn.LogoColorsPanel : LPn.NotifyColorsPanel;
        var l1 = logo ? LPn.LogoColor1Label : LPn.NotifyColor1Label;
        var l2 = logo ? LPn.LogoColor2Label : LPn.NotifyColor2Label;
        var b2 = logo ? LPn.LogoColor2Btn : LPn.NotifyColor2Btn;
        var presets = logo ? LPn.LogoPresets : LPn.NotifyPresets;
        label.Visibility = panel.Visibility = k == 0 ? Visibility.Collapsed : Visibility.Visible;
        label.Text = k == 2 ? "Colours" : "Colour";
        bool lr = style is "split" or "alternate";
        l1.Text = lr ? "Left" : "1"; l2.Text = lr ? "Right" : "2";
        l1.Visibility = k == 2 ? Visibility.Visible : Visibility.Collapsed;
        l2.Visibility = b2.Visibility = presets.Visibility = k == 2 ? Visibility.Visible : Visibility.Collapsed;
        if (k == 2) BuildPairPresets(logo);
    }

    (string, string) CurrentPair(bool logo) => logo
        ? (_ini.Get("logo", "color") ?? "FFFFFF", _ini.Get("logo", "color2") ?? "0078FF")
        : (_app.NotifyColor, _app.NotifyColor2);

    void BuildPairPresets(bool logo)
    {
        var panel = logo ? LPn.LogoPresets : LPn.NotifyPresets;
        panel.Children.Clear();
        var (c1, c2) = CurrentPair(logo);
        var accent = TryFindResource("AccentFillColorDefaultBrush") as Brush ?? Brushes.DodgerBlue;
        foreach (var p in ColourLibrary.Palettes.Where(p => p.Colors.Length == 2))
        {
            bool on = string.Equals(p.Colors[0], c1, StringComparison.OrdinalIgnoreCase) && string.Equals(p.Colors[1], c2, StringComparison.OrdinalIgnoreCase);
            var pair = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var h in p.Colors) pair.Children.Add(new Border { Width = 11, Height = 16, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + h)) });
            var b = new Button
            {
                Content = pair, Padding = new Thickness(3), Margin = new Thickness(0, 0, 5, 4), MinWidth = 0, MinHeight = 0,
                BorderThickness = new Thickness(on ? 2 : 1), ToolTip = p.Name + (on ? " (in use)" : ""),
            };
            if (on) b.BorderBrush = accent;
            System.Windows.Automation.AutomationProperties.SetName(b, (logo ? "Logo colours " : "Notification colours ") + p.Name);
            var cols = p.Colors;
            b.Click += (_, _) => SetPair(logo, cols[0], cols[1]);
            panel.Children.Add(b);
        }
    }

    void SetPair(bool logo, string c1, string c2)
    {
        if (logo) { Set("logo", "color", c1); Set("logo", "color2", c2); FlushPending(); }
        else { _app.NotifyColor = c1; _app.NotifyColor2 = c2; _app.Save(); }
        SetSwatch(logo ? LPn.LogoColor1Btn : LPn.NotifyColor1Btn, c1);
        SetSwatch(logo ? LPn.LogoColor2Btn : LPn.NotifyColor2Btn, c2);
        BuildPairPresets(logo);
        if (!logo && _app.NotifyOn) NotifyTry();          // show the new pair on the keyboard at once
    }

    internal void Notify_Changed()
    {
        if (_notifyLoading) return;
        bool wasOn = _app.NotifyOn;
        _app.NotifyOn = LPn.NotifyOnBox.IsChecked == true;
        _app.NotifyStyle = SelTag(LPn.NotifyStyleBox) ?? _app.NotifyStyle;
        _app.NotifySpeed = Math.Round(LPn.NotifySpeed.Value, 1);
        _app.NotifyBright = (int)LPn.NotifyBright.Value;
        if (int.TryParse(SelTag(LPn.NotifySecondsBox), out int sec)) _app.NotifySeconds = sec;
        _app.NotifyRemind = SelTag(LPn.NotifyRemindBox) ?? _app.NotifyRemind;
        _app.NotifyRemindStyle = SelTag(LPn.NotifyRemindStyleBox) ?? _app.NotifyRemindStyle;
        _app.NotifyQuiet = LPn.NotifyQuietBox.IsChecked == true; _app.NotifyWake = LPn.NotifyWakeBox.IsChecked == true;
        _app.Save();
        // the logo's own look goes to the bridge settings (re-read live)
        Set("logo", "own", LPn.LogoOwnBox.IsChecked == true ? "true" : "false");
        if (SelTag(LPn.LogoStyleBox) is { } ls) Set("logo", "style", ls);
        Set("logo", "speed", LPn.LogoSpeed.Value.ToString("0.0", CultureInfo.InvariantCulture));
        Set("logo", "brightness", LPn.LogoBright.Value.ToString("F0", CultureInfo.InvariantCulture));
        NotifyEnable();
        if (_app.NotifyOn != wasOn)
        {
            if (_app.NotifyOn) _ = StartNotes(); else StopNotes();
        }
        if (_app.NotifyRemind == "off" && _remind.Count > 0) _remind.Clear();
    }

    internal void NotifyColor_Click(Button b)
    {
        if (PickColour(b, "Notification light colour") is not { } hex) return;
        switch (b.Tag as string)
        {
            case "n1": _app.NotifyColor = hex; _app.Save(); break;
            case "n2": _app.NotifyColor2 = hex; _app.Save(); break;
            case "l1": Set("logo", "color", hex); FlushPending(); break;
            case "l2": Set("logo", "color2", hex); FlushPending(); break;
        }
        bool logo = (b.Tag as string)?.StartsWith('l') == true;
        if (ColourCount(logo ? SelTag(LPn.LogoStyleBox) : _app.NotifyStyle) == 2) BuildPairPresets(logo);
    }

    internal void NotifyTry() => _ = _bridge.CommandAsync(ShowCommand(DefaultLook(), wake: true));

    /// <summary>Plays the reminder for 8 s (then off again, unless real reminders are waiting).</summary>
    internal async void NotifyTryRemind()
    {
        string style = SelTag(LPn.NotifyRemindStyleBox) ?? _app.NotifyRemindStyle;
        await _bridge.CommandAsync($"NOTIFY REMIND {style} {_app.NotifyColor} {_app.NotifyColor2} {_app.NotifySpeed.ToString("0.0", CultureInfo.InvariantCulture)} {_app.NotifyBright}");
        await Task.Delay(8000);
        if (_remind.Count == 0) { _remindOn = false; await _bridge.CommandAsync("NOTIFY REMIND OFF"); }
    }

    internal void NotifyAccess_Click()
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:privacy-notifications") { UseShellExecute = true }); } catch { }
    }

    async Task StartNotes()
    {
        bool ok = await _notes.StartAsync();
        if (ok) _remindTimer.Start();
        ShowNotifyAccess();
    }

    void StopNotes()
    {
        _notes.Stop(); _remindTimer.Stop(); _remind.Clear();
        if (_remindOn) { _remindOn = false; _ = _bridge.CommandAsync("NOTIFY REMIND OFF"); }
        ShowNotifyAccess();
    }

    void ShowNotifyAccess()
    {
        bool denied = _notes.Access is "denied" or "error";
        LPn.NotifyAccessBtn.Visibility = denied ? Visibility.Visible : Visibility.Collapsed;
        LPn.NotifyAccess.Text = !_app.NotifyOn ? "Off. When on, the app only sees which app sent a notification, never what it says."
            : denied ? "Windows doesn't let the app see notifications. Allow it under Privacy › Notifications, then turn this off and on."
            : _notes.Running ? "On: watching for new notifications." + _notifyLast + (Get("keyboard", "control", "app") == "onboard" ? " The keyboard shows its onboard profiles now, so the logo light only works when the app controls the lighting." : "")
            : "Starting…";
    }

    // ---- looks ----------------------------------------------------------------------------------------------
    /// <summary>"style c1 c2 speed" for the normal look.</summary>
    string DefaultLook() => $"{_app.NotifyStyle} {_app.NotifyColor} {_app.NotifyColor2} {_app.NotifySpeed.ToString("0.0", CultureInfo.InvariantCulture)}";

    string ShowCommand(string look, bool wake) =>
        $"NOTIFY SHOW {look} {_app.NotifySeconds} {_app.NotifyBright}" + (wake ? " wake" : "");

    void OnNotification(NotificationWatcher.Info n)
    {
        if (!_app.NotifyOn) return;
        var rule = _app.NotifyApps.FirstOrDefault(r => string.Equals(r.Id, n.AppId, StringComparison.OrdinalIgnoreCase));
        if (rule?.Mode == "off") return;
        _notifyLast = $" Last: {n.AppName}, {DateTime.Now:HH:mm}."; ShowNotifyAccess();
        if (_app.NotifyQuiet && NotificationWatcher.Quiet()) return;
        string look = rule is { Mode: "own" }
            ? $"{rule.Style} {rule.Color} {rule.Color2} {_app.NotifySpeed.ToString("0.0", CultureInfo.InvariantCulture)}"
            : DefaultLook();
        _ = _bridge.CommandAsync(ShowCommand(look, _app.NotifyWake));
        if (_app.NotifyRemind != "off") { _remind[n.Id] = (n.At, DateTime.MinValue, look); _remindSent = DateTime.MinValue; }
        if (LightingPage.IsVisible) BuildNotifyApps();
    }

    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size; public uint Time; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput li);
    static DateTime LastInputUtc()
    {
        var li = new LastInput { Size = 8 };
        if (!GetLastInputInfo(ref li)) return DateTime.UtcNow;
        return DateTime.UtcNow.AddMilliseconds(-unchecked((uint)Environment.TickCount - li.Time));
    }

    /// <summary>Once a second: drop reminders that are done, keep the bridge's REMIND alive (it fades 15 s after the last).</summary>
    void RemindTick()
    {
        if (_app.NotifyRemind == "input" && _remind.Count > 0)
        {
            // "until I use the PC again": glows on for 8 s after the first input that came after the notification's
            // own light, so it is still seen when someone comes back to a dark keyboard
            var last = LastInputUtc();
            foreach (var id in _remind.Keys.ToList())
            {
                var r = _remind[id];
                if (r.FirstInput == DateTime.MinValue)
                {
                    if (last > r.At.AddSeconds(_app.NotifySeconds)) _remind[id] = (r.At, last, r.Look);
                }
                else if ((DateTime.UtcNow - r.FirstInput).TotalSeconds >= 8) _remind.Remove(id);
            }
        }
        if (_remind.Count == 0)
        {
            if (_remindOn) { _remindOn = false; _ = _bridge.CommandAsync("NOTIFY REMIND OFF"); }
            return;
        }
        // only after the notification's own light has played
        var newest = _remind.Values.OrderByDescending(v => v.At).First();
        if ((DateTime.UtcNow - newest.At).TotalSeconds < _app.NotifySeconds) return;
        if (_remindOn && (DateTime.UtcNow - _remindSent).TotalSeconds < 5) return;
        var p = newest.Look.Split(' ');
        if (p.Length < 4) return;
        _remindOn = true; _remindSent = DateTime.UtcNow;
        _ = _bridge.CommandAsync($"NOTIFY REMIND {_app.NotifyRemindStyle} {p[1]} {p[2]} {p[3]} {_app.NotifyBright}");
    }

    // ---- per-app list ---------------------------------------------------------------------------------------
    void BuildNotifyApps()
    {
        var host = LPn.NotifyAppsHost;
        host.Children.Clear();
        var apps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in _app.NotifyApps) apps[r.Id] = r.Name;
        foreach (var (id, name) in _notes.AppsSeen) apps[id] = name;
        if (apps.Count == 0)
        {
            host.Children.Add(new TextBlock
            {
                Style = (Style)FindResource("Hint"),
                Text = _app.NotifyOn ? "No app has notifications in Windows right now." : "Turn on the notification light to see the apps here."
            });
            return;
        }
        var panel = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };   // room for the scroll bar
        foreach (var (id, name) in apps.OrderBy(a => a.Value, StringComparer.CurrentCultureIgnoreCase))
        {
            var rule = _app.NotifyApps.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var mode = new ComboBox { Width = 150, Margin = new Thickness(0, 0, 8, 0) };
            AutomationPropertiesName(mode, name + " notification light");
            foreach (var (t, l) in new[] { ("normal", "Normal look"), ("own", "Own look"), ("off", "No light") })
                mode.Items.Add(new ComboBoxItem { Content = l, Tag = t });
            SelectByTag(mode, rule?.Mode ?? "normal");
            var style = new ComboBox { Width = 150, Margin = new Thickness(0, 0, 8, 0) };
            foreach (var (t, l) in NotifyStyles) style.Items.Add(new ComboBoxItem { Content = l, Tag = t });
            SelectByTag(style, rule?.Style ?? _app.NotifyStyle);
            var c1 = new Button { Width = 40, Height = 26, Margin = new Thickness(0, 0, 6, 0), ToolTip = "Colour (left for left / right effects)" };
            var c2 = new Button { Width = 40, Height = 26, ToolTip = "Second colour (right)" };
            SetSwatch(c1, rule?.Color ?? _app.NotifyColor); SetSwatch(c2, rule?.Color2 ?? _app.NotifyColor2);
            var own = new StackPanel { Orientation = Orientation.Horizontal, Visibility = rule?.Mode == "own" ? Visibility.Visible : Visibility.Collapsed };
            own.Children.Add(style); own.Children.Add(c1); own.Children.Add(c2);
            void ShowRowColours()
            {
                int k = ColourCount(SelTag(style));
                c1.Visibility = k >= 1 ? Visibility.Visible : Visibility.Collapsed;
                c2.Visibility = k == 2 ? Visibility.Visible : Visibility.Collapsed;
            }
            ShowRowColours();
            DockPanel.SetDock(mode, Dock.Right); DockPanel.SetDock(own, Dock.Right);
            row.Children.Add(own); row.Children.Add(mode);
            row.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = name });

            NotifyAppRule Rule()
            {
                var r = _app.NotifyApps.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                if (r is null)
                {
                    r = new NotifyAppRule { Id = id, Name = name, Style = _app.NotifyStyle, Color = _app.NotifyColor, Color2 = _app.NotifyColor2 };
                    _app.NotifyApps.Add(r);
                }
                return r;
            }
            mode.SelectionChanged += (_, _) =>
            {
                string m = SelTag(mode) ?? "normal";
                if (m == "normal") _app.NotifyApps.RemoveAll(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                else Rule().Mode = m;
                own.Visibility = m == "own" ? Visibility.Visible : Visibility.Collapsed;
                _app.Save();
            };
            style.SelectionChanged += (_, _) => { Rule().Style = SelTag(style) ?? "double"; _app.Save(); ShowRowColours(); };
            c1.Click += (_, _) => { if (PickColour(c1, name + " colour") is { } h) { Rule().Color = h; _app.Save(); } };
            c2.Click += (_, _) => { if (PickColour(c2, name + " second colour") is { } h) { Rule().Color2 = h; _app.Save(); } };
            panel.Children.Add(row);
        }
        host.Children.Add(new ScrollViewer { Content = panel, MaxHeight = 140, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        static void AutomationPropertiesName(DependencyObject o, string n) => System.Windows.Automation.AutomationProperties.SetName(o, n);
    }
}
