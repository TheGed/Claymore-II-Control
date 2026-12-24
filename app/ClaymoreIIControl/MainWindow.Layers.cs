using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

// v1.9.18 "new lights":
//  - Lighting › More Lights: F12 evening dimming ([evening]), F2 wheel level bar ([levelbar]), F4 mic mute light ([mic])
//  - Lighting › Layers (D4): every layer in the bridge's drawing order, top wins, with what it does now; pointing at a
//    key on the map names the layer that colours it (bridge LAYERS: one owner per light, recorded while asked)
//  - F1 "Why is my keyboard dark?": tray item, a button on Layers, and a line on Home only while the keyboard is dark
//  - v1.12 F3 typing-language light ([langlight]): a colour per Windows input language on the logo or a key
public partial class MainWindow
{
    Pages.LightingPage LPl => LightingPage;

    // ---- More Lights ----------------------------------------------------------------------------------------------
    static readonly string[] HalfHours = Enumerable.Range(0, 48).Select(i => $"{i / 2:00}:{(i % 2) * 30:00}").ToArray();

    void LoadNewLights()
    {
        bool was = _loading; _loading = true;
        try
        {
            if (LPl.EveningFromBox.Items.Count == 0)
                foreach (var h in HalfHours) { LPl.EveningFromBox.Items.Add(new ComboBoxItem { Content = h, Tag = h }); LPl.EveningToBox.Items.Add(new ComboBoxItem { Content = h, Tag = h }); }
            LPl.EveningOnBox.IsChecked = GetB("evening", "on", false);
            SelectClock(LPl.EveningFromBox, Get("evening", "from", "23:00"));
            SelectClock(LPl.EveningToBox, Get("evening", "to", "07:00"));
            LPl.EveningLevel.Value = GetD("evening", "level", 30);
            LPl.DongleDimBox.IsChecked = GetB("dongle", "dim", false);       // v2.0.7
            LPl.DongleLevel.Value = GetD("dongle", "level", 50);
            LPl.LevelBarBox.IsChecked = GetB("levelbar", "on", true);
            LPl.LoadOnBox.IsChecked = GetB("loadbar", "on", false);       // v1.22
            SelectTag(LPl.LoadSourceBox, Get("loadbar", "source", "cpu"));
            SelectTag(LPl.LoadRowBox, Get("loadbar", "row", "numrow"));
            FillMicKeys();
            SelectTag(LPl.MicKeyBox, Get("mic", "key", "none"));
            LPl.MicToggleBox.IsChecked = GetB("mic", "toggle", true);
            SetSwatch(LPl.MicColorBtn, Get("mic", "color", "FF0000"));
            LPl.LangOnBox.IsChecked = GetB("langlight", "on", false);
            FillLangTargets();
            SelectTag(LPl.LangTargetBox, Get("langlight", "target", "logo"));
            BuildLangRows();
            ShowNewLightsState();
        }
        finally { _loading = was; }
    }

    static void SelectClock(ComboBox box, string v)
    {
        // a time that isn't on the half hour (typed into the .ini) is added to the list so it shows as it is
        if (!box.Items.Cast<ComboBoxItem>().Any(i => (string)i.Tag == v) && TimeSpan.TryParseExact(v, @"hh\:mm", CultureInfo.InvariantCulture, out _))
            box.Items.Add(new ComboBoxItem { Content = v, Tag = v });
        SelectTag(box, v);
    }

    string _micKeysSide = "";
    void FillMicKeys()
    {
        string sig = _side + _iso;
        if (_micKeysSide == sig && LPl.MicKeyBox.Items.Count > 0) return;
        _micKeysSide = sig;
        LPl.MicKeyBox.Items.Clear();
        LPl.MicKeyBox.Items.Add(new ComboBoxItem { Content = L.T("None (off)"), Tag = "none" });
        foreach (var k in KeyboardLayout.Keys(_side, _iso).Where(k => k.Index >= 0 && !k.Name.StartsWith("Logo") && !k.Name.StartsWith("Bar")).GroupBy(k => k.Name).Select(g => g.First()))
            LPl.MicKeyBox.Items.Add(new ComboBoxItem { Content = k.Label.Length > 0 && k.Label != k.Name ? $"{k.Name} ({k.Label})" : k.Name, Tag = k.Name });
    }

    // ---- v1.12 F3 typing-language light -------------------------------------------------------------------------
    static readonly string[] LangDefaults = { "2F7BFF", "FF3B30", "34C759", "FFCC00", "AF52DE", "00C7BE" };

    /// <summary>The input languages Windows offers (Settings › Time and language), in its order.</summary>
    static List<CultureInfo> InputLanguages()
    {
        var list = new List<CultureInfo>();
        try { foreach (var o in InputLanguageManager.Current.AvailableInputLanguages ?? Array.Empty<object>()) if (o is CultureInfo c && !list.Any(x => x.Name == c.Name)) list.Add(c); }
        catch { }
        return list;
    }

    string LangColourOf(string name, int i) => Raw("langlight", name) is { Length: 6 } v ? v.ToUpperInvariant() : LangDefaults[i % LangDefaults.Length];

    string _langTargetsSide = "";
    void FillLangTargets()
    {
        string sig = _side + _iso;
        if (_langTargetsSide == sig && LPl.LangTargetBox.Items.Count > 0) return;
        _langTargetsSide = sig;
        LPl.LangTargetBox.Items.Clear();
        LPl.LangTargetBox.Items.Add(new ComboBoxItem { Content = L.T("Keyboard logo"), Tag = "logo" });
        foreach (var k in KeyboardLayout.Keys(_side, _iso).Where(k => k.Index >= 0 && !k.Name.StartsWith("Logo") && !k.Name.StartsWith("Bar")).GroupBy(k => k.Name).Select(g => g.First()))
            LPl.LangTargetBox.Items.Add(new ComboBoxItem { Content = k.Label.Length > 0 && k.Label != k.Name ? $"{k.Name} ({k.Label})" : k.Name, Tag = k.Name });
    }

    void BuildLangRows()
    {
        var host = LPl.LangRows;
        host.Children.Clear();
        var langs = InputLanguages();
        if (langs.Count == 0) { host.Children.Add(Ui.Sub(L.T("Windows lists no input languages."), 0, 0)); return; }
        for (int i = 0; i < langs.Count; i++)
        {
            var c = langs[i];
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var sw = new Button { Width = 56, Height = 28, Margin = new Thickness(8, 0, 0, 0), Tag = "langlight:" + c.Name, ToolTip = L.T("Colour while this language is in use") };
            System.Windows.Automation.AutomationProperties.SetName(sw, L.T("Colour for ") + c.NativeName);
            sw.Click += (s, e) => PickColor_Click(s, e);
            SetSwatch(sw, LangColourOf(c.Name, i));
            DockPanel.SetDock(sw, Dock.Right); row.Children.Add(sw);
            row.Children.Add(Ui.Themed(new TextBlock { Text = c.NativeName, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = c.Name },
                TextBlock.ForegroundProperty, "TextBrush"));
            host.Children.Add(row);
        }
    }

    /// <summary>Turning the light on writes the shown colours of languages that have none yet, so the bridge knows them.</summary>
    void SaveLangDefaults()
    {
        var langs = InputLanguages();
        for (int i = 0; i < langs.Count; i++)
            if (Raw("langlight", langs[i].Name) is null) Set("langlight", langs[i].Name, LangDefaults[i % LangDefaults.Length]);
    }

    internal void NewLights_Changed(object sender)
    {
        if (_loading) return;
        if (sender == LPl.EveningOnBox) Set("evening", "on", LPl.EveningOnBox.IsChecked == true ? "true" : "false");
        else if (sender == LPl.EveningFromBox && LPl.EveningFromBox.SelectedItem is ComboBoxItem { Tag: string f }) Set("evening", "from", f);
        else if (sender == LPl.EveningToBox && LPl.EveningToBox.SelectedItem is ComboBoxItem { Tag: string t }) Set("evening", "to", t);
        else if (sender == LPl.DongleDimBox)
        {
            Set("dongle", "dim", LPl.DongleDimBox.IsChecked == true ? "true" : "false");
            Set("dongle", "level", LPl.DongleLevel.Value.ToString("F0", CultureInfo.InvariantCulture));
        }
        else if (sender == LPl.LevelBarBox) Set("levelbar", "on", LPl.LevelBarBox.IsChecked == true ? "true" : "false");
        else if (sender == LPl.LoadOnBox) Set("loadbar", "on", LPl.LoadOnBox.IsChecked == true ? "true" : "false");
        else if (sender == LPl.LoadSourceBox && LPl.LoadSourceBox.SelectedItem is ComboBoxItem { Tag: string ls }) Set("loadbar", "source", ls);
        else if (sender == LPl.LoadRowBox && LPl.LoadRowBox.SelectedItem is ComboBoxItem { Tag: string lr }) Set("loadbar", "row", lr);
        else if (sender == LPl.MicKeyBox && LPl.MicKeyBox.SelectedItem is ComboBoxItem { Tag: string k }) Set("mic", "key", k);
        else if (sender == LPl.MicToggleBox) Set("mic", "toggle", LPl.MicToggleBox.IsChecked == true ? "true" : "false");
        else if (sender == LPl.LangOnBox) { bool on = LPl.LangOnBox.IsChecked == true; Set("langlight", "on", on ? "true" : "false"); if (on) SaveLangDefaults(); }
        else if (sender == LPl.LangTargetBox && LPl.LangTargetBox.SelectedItem is ComboBoxItem { Tag: string lt }) Set("langlight", "target", lt);
        ShowNewLightsState();
    }

    /// <summary>v2.0.7: Lighting › Battery › Dongle Brightness: what it does now.</summary>
    void ShowDongleState()
    {
        bool on = LPl.DongleDimBox.IsChecked == true;
        LPl.DongleLevel.IsEnabled = on; LPl.DongleLevel.Opacity = on ? 1 : 0.45;
        int now = _last is { Reachable: true, Connected: true } s ? s.DongleDim : 100;
        LPl.DongleDimNow.Text = (!on ? "" : now < 100 ? L.F($"Dimmed now ({now}%). ") : L.T("Not dimmed now. "))
            + L.T("This applies to every profile, to save battery. On the cable the keyboard returns to its normal brightness. Stored lighting isn't dimmed.");
    }

    void ShowNewLightsState()
    {
        ShowDongleState();
        bool on = LPl.EveningOnBox.IsChecked == true;
        LPl.EveningFromBox.IsEnabled = LPl.EveningToBox.IsEnabled = LPl.EveningLevel.IsEnabled = on;
        string from = (LPl.EveningFromBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "23:00", to = (LPl.EveningToBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "07:00";
        int now = _last is { Reachable: true } s ? s.Evening : 100;
        LPl.EveningNow.Text = !on ? L.T("Off: the keyboard keeps its normal brightness all day.")
            : from == to ? L.T("Pick two different times.")
            : (now < 100 ? L.F($"Dimmed now ({now}%). ") : L.T("Not dimmed now. ")) + L.F($"Evening dimming runs from {from} to {to} and dims the lights gradually over 10 minutes. It doesn't apply to stored lighting.");
        LPl.LoadSourceBox.IsEnabled = LPl.LoadRowBox.IsEnabled = LPl.LoadOnBox.IsChecked == true;
        bool mic = LPl.MicKeyBox.SelectedItem is ComboBoxItem { Tag: string k } && k != "none";
        LPl.MicToggleBox.IsEnabled = LPl.MicColorBtn.IsEnabled = mic;
        int m = _last is { Reachable: true } st ? st.Mic : -1;
        bool lang = LPl.LangOnBox.IsChecked == true;
        LPl.LangTargetBox.IsEnabled = LPl.LangRows.IsEnabled = lang;
        string ln = _last is { Reachable: true } ls ? ls.Lang : "";
        string lnName = ln.Length == 0 ? "" : InputLanguages().FirstOrDefault(c => c.Name.Equals(ln, StringComparison.OrdinalIgnoreCase))?.NativeName ?? ln;
        LPl.LangNowText.Text = !lang ? L.T("Off: the logo and keys show the lighting.")
            : ln.Length == 0 ? L.T("Typing language unknown: the keyboard is disconnected or no app is active.")
            : L.F($"Active app's typing language: {lnName}.");
        LPl.MicNow.Text = !mic ? L.T("Choose a key for this light.") : m == 1 ? L.T("Microphone: muted (the key is lit).") : m == 0 ? L.T("Microphone: unmuted.") : L.T("Microphone: not found yet (no default microphone, or the keyboard isn't connected).");
    }

    // ---- Layers (D4) ---------------------------------------------------------------------------------------------
    /// <summary>Top first (the bridge draws them bottom-up, Bridge.Effects.cs Render). Id = the bridge's LAYER_IDS.</summary>
    static readonly (string id, string name, string page, string? tab, string idle)[] LayerList =
    {
        ("flash", L.T("Focus flash"), "Focus", null, L.T("Only when a focus phase ends")),
        ("lang", L.T("Typing language light"), "Lighting", "MoreLights", L.T("On · shows the active app's typing language")),
        ("logo", L.T("Keyboard logo / notification light"), "Lighting", "NotifyLight", L.T("Follows the lighting")),
        ("focus", L.T("Focus timer on F1–F12"), "Focus", null, L.T("Only during a focus session")),
        ("mic", L.T("Mic mute light"), "Lighting", "MoreLights", L.T("On · lit while the microphone is muted")),
        ("level", L.T("Wheel level bar on 1–0"), "Lighting", "MoreLights", L.T("On · shows while you turn the wheel")),
        ("load", L.T("PC activity bar"), "Lighting", "MoreLights", L.T("On · processor or memory use")),
        ("locks", L.T("Lock-key lights"), "Lighting", "Looks", L.T("On · shows when Caps Lock, Num Lock or Scroll Lock is active")),
        ("fixed", L.T("Painted keys"), "Lighting", "Fixed", L.T("On")),
        ("bars", L.T("Light bars (battery)"), "Lighting", "BatteryLights", L.T("On")),
        ("gauge", L.T("Battery key gauge"), "Lighting", "BatteryLights", L.T("On · Esc pulses when the battery is low")),
        ("ripple", "Ripples", "Lighting", "Looks", L.T("On · when you type")),
        ("base", L.T("Lighting"), "Lighting", "Looks", ""),
    };
    static readonly string[] LayerIds = { "none", "base", "ripple", "gauge", "bars", "fixed", "locks", "level", "mic", "focus", "logo", "flash", "lang", "load" };

    readonly DispatcherTimer _layersTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    bool _layersHooked;
    LayersInfo? _layers;
    string _hoverKey = "";

    sealed record LayersInfo(HashSet<string> On, string Base, int Evening, int Dongle, int Mic, bool Idle, string Owner);

    async Task<LayersInfo?> FetchLayers()
    {
        string? r = await _bridge.CommandAsync("LAYERS");
        if (r is null || !r.StartsWith("LAYERS")) return null;
        var kv = r.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1]);
        int I(string k, int d) => kv.TryGetValue(k, out var v) && int.TryParse(v, out int n) ? n : d;
        return new LayersInfo(kv.GetValueOrDefault("on", "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(), kv.GetValueOrDefault("base", ""),
                              I("evening", 100), I("dongledim", 100), I("mic", -1), I("idle", 0) == 1, kv.GetValueOrDefault("owner", "-") is var o && o != "-" ? o : "");
    }

    /// <summary>Called from PageShown: the 1 s LAYERS poll runs only while Lighting › Layers is on screen.</summary>
    void LayersShown()
    {
        if (!_layersHooked) { _layersHooked = true; _layersTimer.Tick += async (_, _) => await RefreshLayers(); }
        bool show = _page == "Lighting" && OnTab("Layers") && IsVisible;
        if (show) { FillLayerKeys(); _layersTimer.Start(); _ = RefreshLayers(); } else _layersTimer.Stop();
        if (_page == "Lighting" && OnTab("MoreLights")) { FillMicKeys(); FillLangTargets(); SelectTag(LPl.LangTargetBox, Get("langlight", "target", "logo")); BuildLangRows(); ShowNewLightsState(); }
    }

    async Task RefreshLayers()
    {
        if (!(_page == "Lighting" && OnTab("Layers") && IsVisible)) { _layersTimer.Stop(); return; }
        _layers = await FetchLayers();
        BuildLayerRows();
        ShowHover();
    }

    string BaseWords(string b) => b switch
    {
        "" => "—",
        "static" => L.T("Solid colour"),
        "follow" => L.T("OpenRGB sync"),
        "off" => L.T("Off (dark)"),
        "onboard" => L.T("Stored lighting"),
        _ when b.StartsWith("effect:") => L.T("Effect: ") + EffectName(b[7..]),
        _ => b
    };

    string LayerName(string id) => id == "none" ? L.T("Nothing (dark)") : id == "base" ? L.T("Lighting · ") + BaseWords(_layers?.Base ?? "")
                                 : LayerList.FirstOrDefault(l => l.id == id).name ?? id;

    /// <summary>v1.24 (spec B §6): one 32 px button per layer (42 % name, the rest what it does now, a › at the end), lit
    /// layers in Bold; a click opens the layer's settings. The rows are kept and only their texts change each second.</summary>
    readonly Dictionary<string, (Button B, TextBlock Name, TextBlock State)> _layerRows = new();
    void BuildLayerRows()
    {
        var host = LPl.LayersHost;
        var ly = _layers;
        if (_layerRows.Count == 0)
        {
            host.Children.Clear();
            foreach (var (id, name, page, tab, _) in LayerList)
            {
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                var n1 = new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                var n2 = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                n2.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                var chev = new TextBlock { Text = "\uE76C", FontFamily = IconFont, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
                chev.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                Grid.SetColumn(n2, 1); Grid.SetColumn(chev, 2);
                g.Children.Add(n1); g.Children.Add(n2); g.Children.Add(chev);
                var b = new Button { Content = g, Style = (Style)FindResource("SubtleButton"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(8, 0, 8, 0), Height = 32 };
                string p = page; string? t = tab;
                b.Click += (_, _) => Select(p, t);
                var wrap = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Child = b };
                wrap.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
                host.Children.Add(wrap);
                _layerRows[id] = (b, n1, n2);
            }
            var over = new TextBlock { Name = "LayersOver", Margin = new Thickness(0, 8, 0, 0), FontSize = 12, Height = 18, TextTrimming = TextTrimming.CharacterEllipsis };
            over.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            host.Children.Add(over);
        }
        foreach (var (id, name, _, _, idle) in LayerList)
        {
            var (b, n1, n2) = _layerRows[id];
            int count = ly is null ? 0 : ly.Owner.Count(c => OwnerId(c) == id);
            bool on = ly?.On.Contains(id) == true;
            string state = ly is null ? "—"
                         : id == "base" ? BaseWords(ly.Base) + (count > 0 ? " · " + LightsNow(count) : "")
                         : count > 0 ? LightsNow(count)
                         : on || id is "flash" or "focus" or "logo" ? idle
                         : L.T("Off");
            if (n2.Text != state) n2.Text = state;
            n1.FontWeight = count > 0 ? FontWeights.Bold : FontWeights.Normal;
            System.Windows.Automation.AutomationProperties.SetName(b, name + " · " + L.T("Open settings"));
            System.Windows.Automation.AutomationProperties.SetHelpText(b, name + ": " + state);
        }
        if (host.Children[^1] is TextBlock overText)
            overText.Text = ly is null ? L.T("Can't show live lighting layers")
                : ly.Idle ? L.T("Sleep timer: lights off until you press a key")
                : ly.Evening < 100 ? L.F($"Evening dimming: {ly.Evening}%") + (ly.Dongle < 100 ? " · " + L.F($"Dongle brightness: {ly.Dongle}%") : "")
                : ly.Dongle < 100 ? L.F($"Dongle brightness: {ly.Dongle}%")
                : GetB("evening", "on", false) ? L.T("Evening dimming: outside scheduled hours") : L.T("Evening dimming off");
    }

    static string LightsNow(int n) => n == 1 ? L.T("1 light now") : L.F($"{n} lights now");

    /// <summary>v1.24 (R13): the Key box - every key of the map, for keyboard and screen-reader users.</summary>
    void FillLayerKeys()
    {
        var box = LPl.LayerKeyBox;
        if (box.Items.Count > 0 && (string?)box.Tag == _side + _iso) return;
        box.Tag = _side + _iso;
        bool was = _loading; _loading = true;
        box.Items.Clear();
        foreach (var k in KeyboardLayout.Keys(_side, _iso).Where(k => k.Index >= 0).GroupBy(k => k.Name).Select(g => g.First()))
            box.Items.Add(new ComboBoxItem { Content = KeyboardLayout.DisplayName(k.Name), Tag = k.Name });
        _loading = was;
    }

    internal void LayerKeyPicked()
    {
        if (_loading || LPl.LayerKeyBox.SelectedItem is not ComboBoxItem { Tag: string name }) return;
        _hoverKey = name;
        ShowHover();
    }

    static string LightsWord(int n) => n == 1 ? L.T("1 light") : L.F($"{n} lights");
    static string OwnerId(char c) { int n = Uri.IsHexDigit(c) ? Convert.ToInt32(c.ToString(), 16) : 0; return n < LayerIds.Length ? LayerIds[n] : "none"; }

    /// <summary>Map hover (MainWindow.Map.cs DrawMap hooks every key): the name of the layer that colours it.</summary>
    void Key_LayerEnter(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string name } || !(_page == "Lighting" && OnTab("Layers"))) return;
        _hoverKey = name;
        ShowHover();
        bool was = _loading; _loading = true;
        LPl.LayerKeyBox.SelectedItem = LPl.LayerKeyBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == name);
        _loading = was;
    }

    Dictionary<string, int>? _keyIndex; string _keyIndexSig = "";
    void ShowHover()
    {
        if (_hoverKey.Length == 0) return;
        string sig = _side + _iso;
        if (_keyIndex is null || _keyIndexSig != sig)
        {
            _keyIndexSig = sig;
            _keyIndex = new(StringComparer.OrdinalIgnoreCase);
            foreach (var k in KeyboardLayout.Keys(_side, _iso)) if (k.Index >= 0) _keyIndex.TryAdd(k.Name, k.Index);
        }
        var ly = _layers;
        string o = ly?.Owner ?? "";
        int idx = _keyIndex.TryGetValue(_hoverKey, out int i) ? i
                : _hoverKey.Length == 4 && _hoverKey.StartsWith("Bar") && char.IsDigit(_hoverKey[3]) && o.Length >= 4 ? o.Length - 4 + (_hoverKey[3] - '1') : -1;
        string label = _hoverKey;
        if (ly is null) { LPl.LayerHover.Text = label; LPl.LayerHoverSub.Text = L.T("The background service didn't respond."); return; }
        if (idx < 0 || idx >= o.Length) { LPl.LayerHover.Text = label; LPl.LayerHoverSub.Text = o.Length == 0 ? L.T("Reading lighting layers…") : L.T("No light"); return; }
        string id = OwnerId(o[idx]);
        LPl.LayerHover.Text = $"{label}: {LayerName(id)}";
        LPl.LayerHoverSub.Text = ly.Idle ? L.T("The sleep timer turned the lights off.")
                               : ly.Evening < 100 ? L.F($"Evening dimming sets the lights to {ly.Evening}% of their usual brightness.")
                               : ly.Dongle < 100 ? L.F($"Dongle brightness: {ly.Dongle}%")
                               : id == "none" ? L.T("No layer lights this key now.") : "";
    }

    // ---- F1 "Why is my keyboard dark?" ----------------------------------------------------------------------------
    sealed record DarkAnswer(string Text, string? FixLabel, Action? Fix, bool Dark);

    /// <summary>The first state that explains a dark (or dim) keyboard, from STATUS and the settings, with a fix.
    /// Dark = true when the keyboard really is dark / almost dark now (Home shows only those).</summary>
    DarkAnswer WhyDark(BridgeStatus? s)
    {
        if (s is not { Reachable: true })
            return new(L.T("The app can't control the lights because its background service isn't running."), L.T("Start it"), () => _ = StartBridgeNow(true), false);
        if (!s.Connected) return new(L.T("The keyboard isn't connected. ") + NoKeyboardHint, null, null, false);
        if (s.Released) return new(L.T("The app has stopped using the keyboard for an ASUS firmware update."), L.T("Done — take the keyboard back"), () => _ = _bridge.CommandAsync("RELEASE 0"), true);
        if (s.Blackout) return new(L.T("The keyboard lights are off because the PC is going to sleep or shutting down."), null, null, true);
        if (s.IdlePause)
            return new(L.T("The sleep timer turned the lights off after a period of inactivity. Press any key to turn them back on."), L.T("Change the timer"), () => { ShowFromTrayIfHidden(); Select("Device", "Overview"); }, true);
        if (s.Control == "onboard")
            return new(L.T("The keyboard shows its own stored lighting, so the app's lighting is off."), L.T("Let this app control the lights"), () => SetControl(false), s.Lit is >= 0 and < 4);
        if (s.ShowingOnboard) return new(L.T("The keyboard is temporarily showing stored lighting from Profiles."), null, null, false);
        var look = ActiveLookIni();
        string bas = look.Get("keyboard", "base") ?? "effect";
        double bright = double.TryParse(look.Get("effect", "brightness"), NumberStyles.Float, CultureInfo.InvariantCulture, out double b) ? b : 100;
        bool dark = s.Lit is >= 0 and < 4;
        if (bas == "off")
            return new(L.T("The lighting is turned off (Lights off)."), L.T("Turn the lights on"), () =>
                TrayWrite(("keyboard", "base", _app.LastLightBase is "static" or "follow" or "onboard" ? _app.LastLightBase : "effect")), dark);
        if (bright <= 5)
            return new(L.F($"The lighting brightness is {bright:0}%."), L.T("Set it to 100%"), () => TrayWrite(("effect", "brightness", "100")), dark);
        if (s.Evening < 100)
            return new(L.F($"Evening dimming is on: the lights are at {s.Evening}% until {Get("evening", "to", "07:00")}."), L.T("Turn it off"), () => TrayWrite(("evening", "on", "false")), dark);
        if (s.DongleDim < 100 && (dark || !(bas == "follow" && !s.Sync)))
            return new(L.F($"Dongle brightness is on: the lights are at {s.DongleDim}% while the keyboard runs on the dongle."), L.T("Turn it off"), () => TrayWrite(("dongle", "dim", "false")), dark);
        if (bas == "follow" && !s.Sync && dark)
            return new(L.T("OpenRGB sync is on, but the app isn't receiving lighting from OpenRGB."), L.T("Open Lighting"), () => { ShowFromTrayIfHidden(); Select("Lighting", "Looks"); }, true);
        if (dark)
            return new(L.T("The colours of the lighting are very dark or black."), L.T("Open Lighting"), () => { ShowFromTrayIfHidden(); Select("Lighting", "Looks"); }, true);
        // v2.0.6 (review): whole sentences, so it is translated
        return new(s.Lit >= 0 ? L.F($"Nothing in the app keeps it dark: the lights are on (about {s.Lit}%). If the keyboard itself is dark, press a key (it may be asleep) or check the cable / dongle.")
                              : L.T("Nothing in the app keeps it dark: the lights are on. If the keyboard itself is dark, press a key (it may be asleep) or check the cable / dongle."), null, null, false);
    }

    void ShowFromTrayIfHidden() { if (!IsVisible || WindowState == WindowState.Minimized) ShowFromTray(); }

    internal async void WhyDark_Click() => await AskWhyDark();

    async Task AskWhyDark()
    {
        var s = await _bridge.StatusAsync();
        if (s.Reachable) _last = s;
        var a = WhyDark(s);
        Window? owner = IsVisible ? this : null;
        if (a.Fix is null) Dialog.Info(owner, L.T("Why is my keyboard dark?"), a.Text);
        else if (Dialog.Confirm(owner, L.T("Why is my keyboard dark?"), a.Text, a.FixLabel!)) { a.Fix(); _ = RefreshStatus(); }
    }

    DarkAnswer? _homeDark;
    /// <summary>Home: the line shows only while the keyboard really is dark; the tips wait meanwhile.</summary>
    void UpdateHomeDark(BridgeStatus s)
    {
        var a = WhyDark(s);
        bool show = a.Dark && !_homeEdit;
        bool was = HP.HomeDark.Visibility == Visibility.Visible;
        _homeDark = show ? a : null;
        HP.HomeDark.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (show)
        {
            HP.HomeDarkText.Text = L.T("Keyboard dark: ") + a.Text;
            HP.HomeDarkText.ToolTip = a.Text;
            HP.HomeDarkFix.Content = a.FixLabel ?? "";
            HP.HomeDarkFix.Visibility = a.Fix is null ? Visibility.Collapsed : Visibility.Visible;
            HP.HomeTips.Visibility = Visibility.Collapsed;
        }
        else if (was) BuildHomeTips();
    }

    internal void HomeDarkFix_Click()
    {
        _homeDark?.Fix?.Invoke();
        _ = RefreshStatus();
    }
}
