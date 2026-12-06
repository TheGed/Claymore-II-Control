using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

// v1.6 shell: page list placement (side / top), status card, page subtitles, themes and the Appearance settings.
public partial class MainWindow
{
    bool _appearanceLoading;
    internal string CurrentTheme => _app.Theme;

    void InitShell()
    {
        ThemeManager.Apply(_app.Theme, _app.Accent);
        ApplyTabStyle();
        ApplyNavPlacement();
        BuildThemeList();
        BuildKeySkinList();
        _appearanceLoading = true;
        SelectByTag(AccentBox, _app.Accent);
        SelectByTag(NavSideBox, _app.Nav);
        SelectByTag(TabStyleBox, _app.TabStyle);
        FillLanguages();
        _appearanceLoading = false;
        PageSubtitle.Text = SubtitleOf("Home");
        ShowVersion();
        // v1.24: a message under the footer ("Preset added…") goes away by itself after 10 s
        var clear = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        clear.Tick += (_, _) => { clear.Stop(); if (StatusText.Text != NoKeyboardHint) StatusText.Text = ""; };
        System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock))
            .AddValueChanged(StatusText, (_, _) => { clear.Stop(); if (StatusText.Text.Length > 0 && StatusText.Text != NoKeyboardHint) clear.Start(); });
        // the Windows theme follows Windows' light / dark mode and accent while the app runs
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category is Microsoft.Win32.UserPreferenceCategory.General or Microsoft.Win32.UserPreferenceCategory.Color or Microsoft.Win32.UserPreferenceCategory.VisualStyle)
                Dispatcher.BeginInvoke(() => { if (_app.Theme == "windows" || _app.Accent == "windows") ThemeManager.Apply(_app.Theme, _app.Accent); });
        };
    }

    /// <summary>Applies the chosen theme; Fluent controls that were already drawn keep their old accent, so the
    /// header's profile buttons (always visible) are rebuilt.</summary>
    void ApplyTheme()
    {
        ThemeManager.Apply(_app.Theme, _app.Accent);
        if (_side.Length > 0) BuildKeys(_side);
        HeaderProfiles.Children.Clear();
        UpdateHeaderProfiles();
    }

    static void SelectByTag(ComboBox box, string tag)
    {
        foreach (ComboBoxItem it in box.Items) if ((string)it.Tag == tag) { box.SelectedItem = it; return; }
        if (box.Items.Count > 0) box.SelectedIndex = 0;
    }

    /// <summary>Tabs of a page, or null for pages without tabs.</summary>
    TabControl? TabsOf(string page) => page switch
    {
        "Lighting" => LightingTabs, "Macros" => KeysTabs, "Device" => DeviceTabs, "Settings" => SettingsTabs, "Focus" => FP.FocusTabs, _ => null
    };

    static string SubtitleOf(string page) => page switch
    {
        "Home" => L.T("What the keyboard is doing right now"),
        "Profiles" => L.T("Each profile has its own lighting, key assignments and wheel mode"),
        "Lighting" => L.T("Lighting presets, per-key colours and battery lights"),
        "Macros" => L.T("What the keys do"),
        "Apps" => L.T("Switch profiles based on which app is in the foreground"),
        "Focus" => L.T("A Pomodoro timer on the F-row: focus, short breaks, long breaks"),
        "Device" => L.T("Claymore II: status, power, battery and layout"),
        "Settings" => L.T("The app itself: startup, backup and appearance"),
        _ => ""
    };

    // ---- page list: side rail or top bar --------------------------------------------------------
    void ApplyNavPlacement()
    {
        bool top = _app.Nav == "top";
        Detach(Nav); Detach(StatusCard);
        Nav.Visibility = Visibility.Visible; StatusCard.Visibility = Visibility.Visible;
        var panel = new FrameworkElementFactory(top ? typeof(WrapPanel) : typeof(StackPanel));
        if (top) panel.SetValue(WrapPanel.OrientationProperty, Orientation.Horizontal);
        Nav.ItemsPanel = new ItemsPanelTemplate(panel);
        Nav.ItemContainerStyle = (Style)FindResource(top ? "NavItemTop" : "NavItem");     // v1.24: the rule on the bottom edge in the top bar
        if (top) { TopNavHost.Content = Nav; TopStatusHost.Content = StatusCard; }
        else { RailNavHost.Content = Nav; RailStatusHost.Content = StatusCard; }
        Rail.Visibility = top ? Visibility.Collapsed : Visibility.Visible;
        RailColumn.Width = top ? new GridLength(0) : new GridLength(240);   // v1.25: was 220
        TopBar.Visibility = top ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(PageScroll, top ? 0 : 1); Grid.SetColumnSpan(PageScroll, top ? 2 : 1);
        // v1.24 owner: the status is its own card (no rule above it); in the top bar it is 240 wide
        StatusCard.BorderThickness = new Thickness(0);
        StatusCard.Padding = new Thickness(0);
        StatusCard.Width = top ? 240 : double.NaN;
    }

    static void Detach(FrameworkElement el)
    {
        switch (el.Parent)
        {
            case Panel p: p.Children.Remove(el); break;
            case ContentControl c: c.Content = null; break;
            case Decorator d: d.Child = null; break;
        }
    }

    void ApplyTabStyle()
    {
        string key = _app.TabStyle switch { "pills" => "TabPills", "segmented" => "TabSegmented", _ => "TabUnderline" };
        var r = Application.Current.Resources;
        r[typeof(TabItem)] = r[key];
        // v1.24 (spec A §1.4): Baseline = a line under the whole strip, Joined = one outline around the group
        r["TabStripLine"] = _app.TabStyle is "pills" or "segmented" ? new Thickness(0) : new Thickness(0, 0, 0, 1);
        r["TabStripBox"] = _app.TabStyle == "segmented" ? new Thickness(1, 1, 0, 1) : new Thickness(0);
    }

    // ---- status card ------------------------------------------------------------------------------
    /// <summary>v1.24 (GPT spec A §1.6): the footer from one snapshot - Wireless / Cable / Keyboard connected / Keyboard
    /// not connected / Connecting… / Helper not running (+ Start again); battery track and % only for a known value.</summary>
    void UpdateStatusCard(BridgeStatus s)
    {
        string icon, label;
        bool battery = false, restart = false;
        if (!s.Reachable)
        {
            bool wait = _bridgeStarting || StillConnecting;
            // spec A §1.6: a helper process that is there but doesn't answer is "not responding" (no Start again: it runs)
            bool alive = !wait && BridgeProcessAlive;
            label = StillConnecting ? L.T("Connecting…") : _bridgeStarting ? L.T("Starting the service…") : alive ? L.T("Service not responding") : L.T("Service not running");
            icon = wait ? "" : "";        // sync / warning
            restart = !wait && !alive;
        }
        else if (!s.Connected) { label = L.T("Keyboard not connected"); icon = ""; }
        else
        {
            label = s.Usb == "wired" ? L.T("Cable") : s.Usb == "dongle" ? L.T("Wireless") : L.T("Keyboard connected");
            icon = s.Usb == "wired" ? "" : s.Usb == "dongle" ? "" : "";
            battery = s.Usb != "wired" && BatteryMath.Shown(s) >= 0 && !s.NoBattery;
        }
        // v1.25 (owner): only the dongle answers (keyboard asleep, off or out of range) - say so instead of a battery
        // line that looks like the keyboard is working; the last % stays only while it's merely asleep
        string away = s.Reachable && s.Connected ? BatteryMath.LinkAsleep(s) : "";
        bool gone = s.LinkState is "off" or "lost";
        StatusConn.Text = label; StatusIcon.Text = icon;
        bool rated = away.Length == 0 && s.Reachable && AppendPill(StatusConn, s);   // v1.25: "Wireless [Good]"
        StatusIcon.SetResourceReference(TextBlock.ForegroundProperty, restart ? "DangerBrush" : "MutedBrush");
        StatusRestart.Visibility = restart ? Visibility.Visible : Visibility.Collapsed;
        // v1.24 owner (the old card said more): % on the right of the first line, a bar, then the state + time left;
        // on the cable too while the keyboard reports its charge
        int shown = s.Reachable && s.Connected && !s.NoBattery && !gone ? BatteryMath.Shown(s) : -1;
        bool bar = shown >= 0;
        StatusBattery.Text = bar ? shown + "%" : "";
        StatusBarLine.Visibility = bar ? Visibility.Visible : Visibility.Collapsed;
        StatusBatteryFill.RenderTransform = new ScaleTransform(Math.Clamp(shown, 0, 100) / 100.0, 1);   // follows the card's width
        StatusBatteryFill.SetResourceReference(Border.BackgroundProperty, bar && shown <= 20 && !BatteryMath.Charging(s) ? "DangerBrush" : "AccentMarkBrush");
        string sub = "";
        if (away.Length > 0) sub = Cap(away);
        else if (s.Reachable && s.Connected)
        {
            sub = BatteryMath.State(s) ?? "";
            if (sub == L.T("On the cable")) sub = "";                       // the first line already says "Cable"
            if (battery && s.BatteryState != 1 && s.Mv > 0 && BatteryMath.EstimateShown(s) is int est and >= 0 && BatteryMath.TimeLeft(est) is TimeSpan tl)
                sub += (sub.Length > 0 ? " · " : "") + RoundLeft(tl, true);     // v1.25 (owner: unclear): "On battery · About 1 d 7 h left"
        }
        else if (s.Reachable) sub = L.T("Plug in the cable or the dongle");
        StatusSub.Text = sub;
        StatusSub.Visibility = sub.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        StatusSub.Margin = new Thickness(0, bar ? 4 : 0, 0, 0);
        StatusBatteryRow.Visibility = bar || sub.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        // v1.25 (owner): today's keyboard-on time from the battery history (the Statistics page's "Today"); hidden without readings
        double today = s.Reachable && Get("battery", "history", "true") != "false" ? GetUsage().OnToday : 0;
        StatusToday.Text = today > 0 ? L.F($"Used today: {Mins(today)}") : "";
        StatusTodayBtn.Visibility = today > 0 ? Visibility.Visible : Visibility.Collapsed;
        StatusMain.ToolTip = (bar ? L.F($"{label} · Battery {shown}%") : label) + " — " + L.T("click to open Device") + (rated ? Environment.NewLine + Environment.NewLine + BatteryMath.LinkDetail(s) : "");
        System.Windows.Automation.AutomationProperties.SetName(StatusMain, (bar ? L.F($"{label} · Battery {shown}%") : label) + (sub.Length > 0 ? " · " + sub : ""));
    }

    void StatusCard_Click(object sender, RoutedEventArgs e) => Select("Device", "Overview");
    void StatusBattery_Click(object sender, RoutedEventArgs e) => Select("Device", "Battery");   // v1.25 (owner): the card's three parts
    void StatusStats_Click(object sender, RoutedEventArgs e) => Select("Device", "Stats");

    /// <summary>v1.24 (owner): the version, always at the bottom of the page list; click = Settings › About (updates).</summary>
    void VersionLabel_Click(object sender, RoutedEventArgs e) => Select("Settings", "About");
    void ShowVersion()
    {
        var v = typeof(MainWindow).Assembly.GetName().Version;
        VersionLabel.Content = v is null ? "" : $"v{v.ToString(3)}";   // v2.0.0 (owner): always three parts, as the tags and releases
        VersionLabel.ToolTip = L.F($"Claymore II Control {v?.ToString(3)} — click to check for updates (Settings › About)");
    }

    static bool IsInside(DependencyObject d, DependencyObject parent)
    {
        for (var x = d; x is not null; x = x is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(x) : LogicalTreeHelper.GetParent(x))
            if (x == parent) return true;
        return false;
    }

    // ---- v1.9.9 (user): bridge gone -> "Start again" button + the app starts it by itself --------------------------
    bool _bridgeStarting;
    DateTime _bridgeTry = DateTime.MinValue;
    int _bridgeTries;

    // the status poll stops while the window is hidden (tray), so a light watchdog looks for the process every 10 s
    readonly System.Windows.Threading.DispatcherTimer _bridgeWatch = new() { Interval = TimeSpan.FromSeconds(10) };
    void InitBridgeWatch()
    {
        _bridgeWatch.Tick += (_, _) => { if (!_bridgeStarting && !StartupManager.BridgeRunning()) BridgeGone(); };
        _bridgeWatch.Start();
    }

    void StatusRestart_Click(object sender, RoutedEventArgs e) { e.Handled = true; _bridgeTries = 0; _ = StartBridgeNow(true); }

    /// <summary>Called while the bridge doesn't answer. By itself: only when no bridge process runs (a hung one is left
    /// alone), at most every 30 s, 3 tries, then only the button (the count resets once the bridge answers).</summary>
    void BridgeGone()
    {
        if (_bridgeStarting || _bridgeTries >= 3 || DateTime.Now - _bridgeTry < TimeSpan.FromSeconds(30) || UiTestMode.On) return;
        if (StartupManager.BridgeRunning()) return;
        _ = StartBridgeNow(false);
    }

    async Task StartBridgeNow(bool byUser)
    {
        if (_bridgeStarting) return;
        _bridgeStarting = true; _bridgeTry = DateTime.Now; _bridgeTries++;
        StatusConn.Text = L.T("Starting the service…"); StatusRestart.Visibility = Visibility.Collapsed;
        string? err = await Task.Run(StartupManager.StartBridge);
        AppLog.Write(err is null ? $"Bridge started again ({(byUser ? "button" : "by itself")})" : "Couldn't start the bridge: " + err);
        for (int i = 0; i < 20 && err is null; i++)
        {
            await Task.Delay(500);
            if ((await _bridge.StatusAsync()).Reachable) break;
        }
        _bridgeStarting = false;
        await RefreshStatus();
        if (err is not null && byUser) Dialog.Info(this, L.T("Claymore II Control"), L.T("The background service couldn't be started: ") + err);   // v1.19: the app's own dialog, not the Windows box
    }

    // ---- developer check: "--fitcheck <file> [width]" lists every wrapping text on every page / tab and exits ----
    internal async Task FitCheck(string file, double width, double height = 0)
    {
        if (width > 0) { MinWidth = 0; Width = width; }
        Height = height > 0 ? height : 1000; WindowState = WindowState.Normal;   // v1.9.9: the default height, for the SCROLL lines
        await Task.Delay(1500);
        var lines = new List<string>();
        double worst = 0;
        foreach (ListBoxItem it in Nav.Items)
        {
            Nav.SelectedItem = it;
            var tabs = TabsOf((string)it.Tag);
            var tabItems = tabs is null ? new List<TabItem?> { null } : tabs.Items.Cast<TabItem?>().ToList();
            foreach (var t in tabItems)
            {
                if (t is not null) tabs!.SelectedItem = t;
                await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                await Task.Delay(300);
                // v1.9.9 (user: no scrolling anywhere at the default window size): pages / tabs taller than the window
                PageScroll.UpdateLayout();
                // v1.19: the map's real size on every page / tab (user: Lighting and Macros must match exactly)
                if (PreviewCard.IsVisible && Environment.GetEnvironmentVariable("CLAYMORE_FITSHOTS") is { Length: > 0 } shotDir)
                {
                    var root = (FrameworkElement)Content;
                    var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                    bmp.Render(root);
                    var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
                    System.IO.Directory.CreateDirectory(shotDir);
                    using var f = System.IO.File.Create(System.IO.Path.Combine(shotDir, $"{it.Tag}-{t?.Tag}.png"));
                    enc.Save(f);
                }
                if (PreviewCard.IsVisible)
                    lines.Add($"{it.Tag}/{t?.Tag}	MAP	box {MapBox.ActualWidth:F1} x {MapBox.ActualHeight:F1}	card {PreviewCard.ActualWidth:F1} x {PreviewCard.ActualHeight:F1}	max {MapBox.MaxHeight:F0}	view {PageScroll.ViewportWidth:F0}");
                if (PageScroll.ExtentHeight - PageScroll.ViewportHeight > 1)
                    lines.Add($"{it.Tag}/{t?.Tag}	SCROLL	page {PageScroll.ExtentHeight:F0}	view {PageScroll.ViewportHeight:F0}	+{PageScroll.ExtentHeight - PageScroll.ViewportHeight:F0}");
                // v1.22: one-line texts that are cut off, or a fixed-width label its text touches (less than 6 px to spare)
                foreach (var tb in Descendants<TextBlock>(this))
                {
                    if (!tb.IsVisible || tb.TextWrapping != TextWrapping.NoWrap || tb.TextTrimming != TextTrimming.None || string.IsNullOrWhiteSpace(tb.Text) || tb.ActualWidth < 1) continue;
                    var ft = new FormattedText(tb.Text, System.Globalization.CultureInfo.CurrentUICulture, tb.FlowDirection,
                        new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch), tb.FontSize, Brushes.Black, null,
                        TextOptions.GetTextFormattingMode(tb), VisualTreeHelper.GetDpi(this).PixelsPerDip);
                    double need = ft.WidthIncludingTrailingWhitespace + tb.Padding.Left + tb.Padding.Right;
                    bool fixedW = !double.IsNaN(tb.Width);
                    double slack = need - (fixedW ? tb.Width - 6 : tb.ActualWidth);
                    if (slack <= 0.5) continue;
                    worst = Math.Max(worst, slack);
                    lines.Add($"{it.Tag}/{t?.Tag}	{(fixedW ? "LABEL" : "CLIP")} width {(fixedW ? tb.Width : tb.ActualWidth):F0}	need {need:F0}	+{slack:F0}	{(tb.Text.Length > 70 ? tb.Text[..70] + "…" : tb.Text)}");
                }
                foreach (var tb in Descendants<TextBlock>(this))
                {
                    if (!tb.IsVisible || tb.TextWrapping == TextWrapping.NoWrap || tb.Tag as string == "wrap" || !double.IsInfinity(tb.MaxWidth) || string.IsNullOrWhiteSpace(tb.Text)) continue;
                    var ft = new FormattedText(tb.Text, System.Globalization.CultureInfo.CurrentUICulture, tb.FlowDirection,
                        new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch), tb.FontSize, Brushes.Black, null,
                        TextOptions.GetTextFormattingMode(tb), VisualTreeHelper.GetDpi(this).PixelsPerDip);   // v1.22: measure in the text's own mode (Display)
                    double need = ft.WidthIncludingTrailingWhitespace + tb.Padding.Left + tb.Padding.Right, slack = need - tb.ActualWidth;
                    if (slack <= 0.5) continue;
                    worst = Math.Max(worst, slack);
                    lines.Add($"{it.Tag}/{t?.Tag}	actual {tb.ActualWidth:F0}	need {need:F0}	+{slack:F0}	{(tb.Text.Length > 70 ? tb.Text[..70] + "…" : tb.Text)}");
                }
                // v1.22 (review UX-6): drop-down boxes cut their shown text off instead of wrapping. Every item is measured
                // against the box's text area (its width minus padding and the ~30 px arrow); COMBO lines list the cut ones.
                foreach (var cb in Descendants<ComboBox>(this))
                {
                    if (!cb.IsVisible || cb.ActualWidth < 1) continue;
                    double room = cb.ActualWidth - cb.Padding.Left - cb.Padding.Right - 30;
                    foreach (var item in cb.Items)
                    {
                        string text = item is ComboBoxItem ci ? ci.Content as string ?? "" : item?.ToString() ?? "";
                        if (text.Length == 0) continue;
                        var ft = new FormattedText(text, System.Globalization.CultureInfo.CurrentUICulture, cb.FlowDirection,
                            new Typeface(cb.FontFamily, cb.FontStyle, cb.FontWeight, cb.FontStretch), cb.FontSize, Brushes.Black, null,
                            TextOptions.GetTextFormattingMode(cb), VisualTreeHelper.GetDpi(this).PixelsPerDip);
                        double slack = ft.WidthIncludingTrailingWhitespace - room;
                        if (slack <= 0.5) continue;
                        worst = Math.Max(worst, slack);
                        lines.Add($"{it.Tag}/{t?.Tag}	COMBO {System.Windows.Automation.AutomationProperties.GetName(cb)}{cb.Name}	room {room:F0}	+{slack:F0}	{(text.Length > 70 ? text[..70] + "…" : text)}");
                    }
                }
            }
        }
        lines.Insert(0, $"window {ActualWidth:F0} x {ActualHeight:F0}; widest extra {worst:F0}");
        System.IO.File.WriteAllLines(file, lines);
        Application.Current.Shutdown();
    }

    static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is T t) yield return t;
            foreach (var d in Descendants<T>(c)) yield return d;
        }
    }

    // ---- developer check: "--shots <folder>" saves a picture of every page (and theme) and exits -------
    static TabControl? ShotTabs(DependencyObject? root)
    {
        if (root == null) return null;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is TabControl tc && tc.IsVisible) return tc;
            if (c is UIElement u && !u.IsVisible) continue;
            if (ShotTabs(c) is { } found) return found;
        }
        return null;
    }

    internal async Task SaveShots(string dir, string[] themes)
    {
        System.IO.Directory.CreateDirectory(dir);
        await Task.Delay(1500);
        // v1.22: README pictures showed "Connecting…" and dark keys - wait (max 10 s) until the bridge answered once
        for (int i = 0; i < 20 && !_everReachable; i++) { await RefreshStatus(); if (!_everReachable) await Task.Delay(500); }
        string keep = _app.KeyStyle;
        foreach (var spec in themes)
        {
            // "theme" or "theme:keystyle"
            var parts = spec.Split(':'); string theme = parts[0];
            if (parts.Length > 1) { _app.KeyStyle = parts[1]; BuildKeys(_side.Length > 0 ? _side : LastSide); }
            ThemeManager.Apply(theme, _app.Accent);
            BuildKeys(_side.Length > 0 ? _side : LastSide);
            foreach (ListBoxItem it in Nav.Items)
            {
                Nav.SelectedItem = it;
                await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                await Task.Delay(400);
                Shot($"{spec.Replace(':', '-')}-{it.Tag}.png");
                // v1.9.6: every inner tab of the page too ("<theme>-<Page>-<tab>.png", for the README)
                var tabs = ShotTabs(Content as DependencyObject);
                if (tabs != null)
                {
                    object first = tabs.SelectedItem;
                    foreach (TabItem t in tabs.Items.OfType<TabItem>().ToList())
                    {
                        tabs.SelectedItem = t;
                        await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                        await Task.Delay(400);
                        string name = new string((t.Header?.ToString() ?? "tab").ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
                        Shot($"{spec.Replace(':', '-')}-{it.Tag}-{name}.png");
                    }
                    tabs.SelectedItem = first;
                }
            }
        }
        _app.KeyStyle = keep;
        // v1.9.11 (user: "check every Home card in all 3 sizes"): Home with every card at 1, 2 and 3 columns (not saved)
        var keepCards = _homeCards.ToList();
        Nav.SelectedItem = Nav.Items.Cast<ListBoxItem>().FirstOrDefault(i => (string)i.Tag == "Home");
        foreach (var size in new[] { "S", "M", "L" })
        {
            _homeCards = HomeCardMap().Keys.Where(k => k != "map").Select(k => (k, size)).ToList();
            BuildHome();
            await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            await Task.Delay(500);
            Shot($"home-cards-{size}.png");
        }
        _homeCards = keepCards; BuildHome();
        // v1.9.6: the battery-indicator card in each mode (shown only, nothing saved: _loading)
        Nav.SelectedItem = Nav.Items.Cast<ListBoxItem>().FirstOrDefault(i => (string)i.Tag == "Lighting");
        if (LightingPage.Content is TabControl ltc && ltc.Items.Cast<TabItem>().FirstOrDefault(t => (t.Header?.ToString() ?? "").Contains("Battery")) is { } bt) ltc.SelectedItem = bt;
        await Task.Delay(400);
        if (IndicatorBox.Parent is FrameworkElement row && row.Parent is FrameworkElement card)
            foreach (var (mode, charge) in new[] { ("battery", false), ("lighting", true), ("levels", false) })
            {
                _loading = true; SelectTag(IndicatorBox, mode); IndicatorLevelsBox.IsChecked = charge; ShowIndicatorParts(); _loading = false;
                await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                await Task.Delay(300);
                var cb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)card.ActualWidth, (int)card.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20)), null, new Rect(0, 0, card.ActualWidth, card.ActualHeight));
                    dc.DrawRectangle(new VisualBrush(card), null, new Rect(0, 0, card.ActualWidth, card.ActualHeight));
                }
                cb.Render(dv);
                var ce = new System.Windows.Media.Imaging.PngBitmapEncoder();
                ce.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(cb));
                using var cf = System.IO.File.Create(System.IO.Path.Combine(dir, $"battery-card-{mode}.png"));
                ce.Save(cf);
            }
        // v1.9.6: the colour picker too (recommended row, colour sets, palettes), opened off-screen
        var list = EffColours(ShownEffect);
        var dlg = new ColorPickerWindow(Colors.Red, _app.RecentColors, L.T("Colour 1"), palettes: true,
                                        recommended: Services.ColourLibrary.Recommend(list), currentList: list)
                  { WindowStartupLocation = WindowStartupLocation.Manual, Left = -5000, Top = 0, ShowActivated = false };
        dlg.Show();
        await Task.Delay(800);
        if (dlg.Content is FrameworkElement pc)
        {
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)pc.ActualWidth, (int)pc.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(pc);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using var f = System.IO.File.Create(System.IO.Path.Combine(dir, "colour-picker.png"));
            enc.Save(f);
        }
        dlg.Close();
        Application.Current.Shutdown();

        void Shot(string file)
        {
            var root = (FrameworkElement)Content;
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(root);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using var f = System.IO.File.Create(System.IO.Path.Combine(dir, file));
            enc.Save(f);
        }
    }

    // ---- Settings → Appearance --------------------------------------------------------------------
    /// <summary>v1.24 (GPT spec A §5.23): each theme is a 120 x 80 tile with a 104 x 44 miniature window - its canvas, a rail
    /// strip and sidebar, a card with a line and an accent button - its name under it, and a check on the picked one.
    /// "Windows" previews the current Windows mode and accent.</summary>
    void BuildThemeList()
    {
        ThemeList.Children.Clear();
        foreach (var (id, p0) in ThemeManager.Themes)
        {
            var p = id == "windows" ? ThemeManager.Get("windows") with { } : p0;
            if (id == "windows" && ThemeManager.WindowsUsesLight()) p = new("Windows", true, "#F3F3F3", "#F9F9F9", "#FFFFFF", "#F3F3F3", "#E5E5E5", "#1B1B1B", "#5D5D5D", "#005FB8", "#FFFFFF");
            Brush B(string hex) => (Brush)new BrushConverter().ConvertFrom(hex)!;
            Brush acc = id == "windows" ? new SolidColorBrush(SystemColors.AccentColor) : B(p.Accent);
            var sample = new Canvas { Width = 104, Height = 44, Background = B(p.Bg), ClipToBounds = true };
            void Put(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); sample.Children.Add(e); }
            Put(new Border { Width = 104, Height = 7, Background = B(p.Panel) }, 0, 0);                       // title strip
            Put(new Border { Width = 22, Height = 37, Background = B(p.Panel) }, 0, 7);                        // sidebar
            Put(new Border { Width = 1, Height = 37, Background = B(p.Line) }, 22, 7);                         // its divider
            Put(new Border { Width = 12, Height = 2, CornerRadius = new CornerRadius(1), Background = B(p.Muted) }, 5, 13);
            Put(new Border { Width = 9, Height = 2, CornerRadius = new CornerRadius(1), Background = B(p.Muted) }, 5, 19);
            Put(new Border { Width = 66, Height = 24, CornerRadius = new CornerRadius(3), Background = B(p.Surf), BorderBrush = B(p.Line), BorderThickness = new Thickness(1) }, 29, 13);
            Put(new Border { Width = 34, Height = 1, Background = B(p.Muted) }, 35, 20);                       // a line of text
            Put(new Border { Width = 19, Height = 6, CornerRadius = new CornerRadius(2), Background = acc }, 35, 26);   // the accent button
            var frame = new Border { Width = 104, Height = 44, CornerRadius = new CornerRadius(4), BorderBrush = B(p.Line), BorderThickness = new Thickness(1),
                                     Child = sample, ClipToBounds = true };
            sample.Clip = new RectangleGeometry(new Rect(0, 0, 102, 42), 3, 3);
            var name = new TextBlock { Text = L.T(p0.Name), Margin = new Thickness(0, 4, 0, 0) };
            var check = new Border
            {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -4, -4, 0), Visibility = _app.Theme == id ? Visibility.Visible : Visibility.Collapsed,
                Child = new System.Windows.Shapes.Path { Data = Geometry.Parse("M4,8.2 L6.8,11 L12,5.4"), StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round },
            };
            check.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
            ((System.Windows.Shapes.Path)check.Child).SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "AccentInkBrush");
            var inner = new Grid();
            inner.Children.Add(new StackPanel { Children = { frame, name } });
            inner.Children.Add(check);
            var b = new RadioButton
            {
                GroupName = "theme", Tag = id, Margin = new Thickness(0, 0, 8, 0), IsChecked = _app.Theme == id, Cursor = Cursors.Hand,
                Content = inner, Template = ThemeTileTemplate(), FocusVisualStyle = (Style)FindResource("AppFocus"),
            };
            System.Windows.Automation.AutomationProperties.SetName(b, L.F($"{L.T(p0.Name)} theme"));
            void Mark() { bool on = b.IsChecked == true; name.FontWeight = on ? FontWeights.Bold : FontWeights.Normal; check.Visibility = on ? Visibility.Visible : Visibility.Collapsed; }
            Mark();
            b.Checked += (_, _) =>
            {
                Mark();
                if (_app.Theme == id) return;
                _app.Theme = id; _app.Save();
                ApplyTheme();
            };
            b.Unchecked += (_, _) => Mark();
            ThemeList.Children.Add(b);
        }
    }

    static ControlTemplate? _themeTile;
    /// <summary>A theme tile: 120 x 80, radius 8, a 1 px line; picked = the selection tint and an accent-ink border.</summary>
    static ControlTemplate ThemeTileTemplate()
    {
        if (_themeTile is not null) return _themeTile;
        var bd = new FrameworkElementFactory(typeof(Border), "Bd");
        bd.SetValue(FrameworkElement.WidthProperty, 120.0);
        bd.SetValue(FrameworkElement.HeightProperty, 80.0);
        bd.SetValue(Border.PaddingProperty, new Thickness(7, 6, 7, 0));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        bd.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var t = new ControlTemplate(typeof(RadioButton)) { VisualTree = bd };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("SubtleHoverBrush"), "Bd"));
        t.Triggers.Add(hover);
        var on = new Trigger { Property = RadioButton.IsCheckedProperty, Value = true };
        on.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("AccentMarkBrush"), "Bd"));
        on.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("SelTintBrush"), "Bd"));
        t.Triggers.Add(on);
        return _themeTile = t;
    }

    internal void Appearance_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_appearanceLoading || sender is not ComboBox { SelectedItem: ComboBoxItem { Tag: string v }, Tag: string what }) return;
        switch (what)
        {
            case "accent": _app.Accent = v; ApplyTheme(); break;
            case "nav": _app.Nav = v; ApplyNavPlacement(); break;
            case "tabs": _app.TabStyle = v; ApplyTabStyle(); break;
        }
        _app.Save();
    }

    // ---- v1.11 (D8) language: "auto" = the Windows display language; the app restarts to use another one ----------
    void FillLanguages()
    {
        var box = SettingsPage.LanguageBox;
        box.Items.Clear();
        string win = L.Languages.First(l => l.Code == L.Resolve("auto")).Name;
        box.Items.Add(new ComboBoxItem { Content = L.F($"Windows language ({win})"), Tag = "auto" });
        foreach (var (code, name) in L.Languages) box.Items.Add(new ComboBoxItem { Content = name, Tag = code });
        SelectByTag(box, string.IsNullOrEmpty(_app.Language) ? "auto" : _app.Language);
    }

    internal void Language_Changed()
    {
        if (_appearanceLoading || SettingsPage.LanguageBox.SelectedItem is not ComboBoxItem { Tag: string v }) return;
        _app.Language = v == "auto" ? null : v;
        _app.Save();
        // the texts are translated when the windows are made: show "Restart now" while the choice differs from the one in use
        SettingsPage.LanguageRestart.Visibility = L.Resolve(_app.Language) != L.Code ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void LanguageRestart_Click()
    {
        App.RestartOnExit = true;
        _exiting = true;
        FlushPending();
        _tray?.Dispose();
        _bridge.Dispose();
        Application.Current.Shutdown();
    }
}
