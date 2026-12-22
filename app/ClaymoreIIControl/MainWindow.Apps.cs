using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

// v1.3 "Per-key & per-app": fixed key colours (painted on the preview or set from the macro editor), key sets,
// and the Apps & games page (lighting profile + macro set per foreground program).
public partial class MainWindow
{
    // ---- fixed key colours ([fixed] in the bridge settings: <key> = RRGGBB) ---------------------------
    readonly Dictionary<string, string> _fixed = new(StringComparer.OrdinalIgnoreCase);

    bool OnFixedKeys => _page == "Lighting" && CurrentTab == "Fixed";
    bool Painting => OnFixedKeys && (PaintToggle.IsChecked == true || EraseToggle.IsChecked == true);

    void LoadFixed()
    {
        _fixed.Clear();
        foreach (var (k, v) in _lookIni.Entries("fixed")) if (v.Length == 6) _fixed[k] = v.ToUpperInvariant();
        SetSwatch(PaintColorBtn, _app.PaintColor);
        ShowPaintInfo();
        ResetKeyBorders();
    }

    void ShowPaintInfo()
    {
        PaintInfo.Text = _fixed.Count == 0 ? L.T("No per-key colours yet.") : L.F($"Keys with custom colours: {_fixed.Count} — marked with a brush icon on the map.");
        RenderFixedList();
    }

    /// <summary>Normal thin border on every key; keys with a fixed colour get a brush badge in that colour (the battery
    /// bars and the logo show their colour themselves and get no badge).</summary>
    void ResetKeyBorders()
    {
        foreach (var (_, (b, brush)) in _keys)
        {
            if (b.Tag is "LogoLeft" or "LogoRight") { b.BorderBrush = Brushes.Transparent; continue; }    // the logo never gets a box
            if (_ghostCaps.Contains(b)) { b.BorderThickness = new Thickness(0); continue; }               // v1.24: ISO Enter is drawn, not a Border
            bool bar = b.Tag is string t && t.StartsWith("Bar");
            b.BorderBrush = bar ? BarEdge : KeyEdge(brush);    // v1.23: each style has its own cap edge; v1.24 bars: BarEdge
            b.BorderThickness = new Thickness(bar ? BarEdgeW : EdgeWidth);
        }
        foreach (var n in _badges.Keys) ShowFixedBadge(n, _fixed.GetValueOrDefault(n));
        foreach (var (n, b) in _specialTiles) { b.BorderBrush = n == "Wheel" ? _skin.WheelRim : UnlitEdge; b.BorderThickness = new Thickness(EdgeWidth); }
        // v1.23: picked keys show the style's selection marks (an overlay, so nothing moves); the wheel keeps an accent rim
        ShowSelectionMarks();
        foreach (var n in _sel)
        {
            if (_keyStates.ContainsKey(n)) continue;
            Border? sb = _keys.TryGetValue(KeyboardLayout.LightIndex(n), out var kb) ? kb.border : _specialTiles.GetValueOrDefault(n);
            if (sb is null) continue;
            sb.BorderBrush = (Brush)FindResource("AccentBrush"); sb.BorderThickness = new Thickness(2);
        }
    }

    /// <summary>Gives a key a fixed colour (hex) or hands it back to the normal lighting (null).</summary>
    void SetFixed(string key, string? hex)
    {
        if (hex is null) { if (!_fixed.Remove(key)) return; Set("fixed", key, ""); }
        else { if (_fixed.TryGetValue(key, out var old) && old == hex) return; _fixed[key] = hex; Set("fixed", key, hex); }
        ShowPaintInfo();
        ResetKeyBorders();
    }

    void PaintKey(object sender)
    {
        if (sender is not Border { Tag: string name }) return;
        SetFixed(name, EraseToggle.IsChecked == true ? null : _app.PaintColor);
    }

    void Key_PaintDown(object sender, MouseButtonEventArgs e)
    {
        if (Painting) { PaintKey(sender); e.Handled = true; return; }
        if (sender is Border { Tag: string n }) SelectDown(n);          // key popup selection (MainWindow.KeyPopup.cs)
    }
    void Key_PaintEnter(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        if (Painting) PaintKey(sender);
        else if (sender is Border { Tag: string n }) SelectEnter(n);
    }

    internal void Paint_Click(object sender, RoutedEventArgs e)
    {
        // paint and erase exclude each other
        if (sender == PaintToggle && PaintToggle.IsChecked == true) EraseToggle.IsChecked = false;
        if (sender == EraseToggle && EraseToggle.IsChecked == true) PaintToggle.IsChecked = false;
    }

    void StopPainting() { PaintToggle.IsChecked = false; EraseToggle.IsChecked = false; }

    internal void PaintColor_Click(object sender, RoutedEventArgs e)
    {
        if (PickColour(PaintColorBtn, L.T("Paint colour")) is not { } hex) return;
        _app.PaintColor = hex; _app.Save();
        EraseToggle.IsChecked = false; PaintToggle.IsChecked = true;
    }

    internal void PaintClear_Click(object sender, RoutedEventArgs e)
    {
        if (_fixed.Count == 0) return;
        if (!Dialog.Confirm(this, L.T("Clear all per-key colours?"), L.F($"This clears the preset's per-key colours ({_fixed.Count}). The affected keys will use the lighting effect again."),
                L.T("Clear all"), danger: true)) return;
        FlushPending();
        if (TakeUndo() is not { } undo) return;   // v2.0.3 (review H3)
        int cleared = _fixed.Count;
        foreach (var k in _fixed.Keys.ToList()) SetFixed(k, null);
        FlushPending();
        OfferUndo((cleared == 1 ? L.T("1 per-key colour cleared") : L.F($"{cleared} per-key colours cleared")), undo);
    }

    /// <summary>Opens the colour picker for a swatch button; returns the picked hex (and updates the swatch) or null.</summary>
    string? PickColour(Button swatch, string title)
    {
        var cur = (swatch.Background as SolidColorBrush)?.Color ?? Colors.White;
        var dlg = new ColorPickerWindow(cur, _app.RecentColors, title, recommended: KeyColourRecommendation(),
                                        recommendedWhy: L.T("Stands out from your lighting")) { Owner = this };
        if (dlg.ShowDialog() != true) return null;
        string hex = ColorPickerWindow.Hex(dlg.SelectedColor);
        SetSwatch(swatch, hex);
        _app.RecentColors.Remove(hex);
        _app.RecentColors.Insert(0, hex);
        if (_app.RecentColors.Count > 16) _app.RecentColors.RemoveRange(16, _app.RecentColors.Count - 16);
        _app.Save();
        return hex;
    }

    // ---- fixed colour from the macro editor ------------------------------------------------------------
    /// <summary>v1.9.17 (U22): the key editor only shows the key's per-key colour; it is set under Lighting › Keys &amp;
    /// Groups (one place).</summary>
    void ShowMacroFixed(string key)
    {
        bool on = _fixed.TryGetValue(key, out var hex);
        try { MacrosPage.MacroFixedSwatch.Background = on ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + hex!.TrimStart('#'))) : Brushes.Transparent; }
        catch { MacrosPage.MacroFixedSwatch.Background = Brushes.Transparent; }
        MacrosPage.MacroFixedSwatch.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        MacrosPage.MacroFixedText.Text = on ? L.F($"#{hex!.TrimStart('#').ToUpperInvariant()} · change it under ") : L.T("None · set it under ");
    }

    // ---- key sets --------------------------------------------------------------------------------------
    IniFile? _setIni;                                        // file of the set being edited (null = Default = [keys] in the main settings)

    /// <summary>The .ini that holds the [keys] of the macro set shown on the Macros page, freshly loaded.</summary>
    IniFile KeysIni()
    {
        if (_setIni is null) { FlushPending(); _ini.Load(); return _ini; }
        _setIni.Load();
        return _setIni;
    }

    void LoadMacroSets()
    {
        bool was = _loading; _loading = true;
        string cur = Get("macros", "set", MacroSetStore.Default);
        if (!MacroSetStore.Exists(cur)) cur = MacroSetStore.Default;
        MacroSetBox.Items.Clear();
        foreach (var n in MacroSetStore.List()) MacroSetBox.Items.Add(n);
        MacroSetBox.SelectedItem = MacroSetBox.Items.Cast<string>().FirstOrDefault(n => n.Equals(cur, StringComparison.OrdinalIgnoreCase)) ?? MacroSetStore.Default;
        _loading = was;
        UseMacroSet((string)MacroSetBox.SelectedItem);
    }

    string CurrentSet => MacroSetBox.SelectedItem as string ?? MacroSetStore.Default;
    string? _shownSet;

    void UseMacroSet(string name)
    {
        bool other = _shownSet is not null && !_shownSet.Equals(name, StringComparison.OrdinalIgnoreCase);
        _shownSet = name;
        _setIni = MacroSetStore.IsDefault(name) ? null : new IniFile(MacroSetStore.FileOf(name));
        MacroSetDelete.IsEnabled = MacroSetRename.IsEnabled = _setIni is not null;
        // v1.12 (D3): the keys belong to the profile; sharing is named only when it happens
        var others = SharedWith(_slot, name, false);
        MacroSetFor.Text = others.Count == 0 ? L.F($"Key assignments you make here are saved in {SlotStore.Label(_slot)}.")
            : L.F($"These key assignments are shared with {string.Join(", ", others)}. Changes here also apply there.");
        if (_page == "Macros") RefreshMacroList();
        else UpdateKeyTips();          // v1.17 (user): the map's M badges follow the set on every page, not only after visiting Macros
        // v2.0.6 (review): the editor shows the new set's action, not the old one's (Save would have written that into it)
        if (other && MacroKey.SelectedItem is not null) ShowMacro();
        if (other && _page == "Focus") BuildFocusKeys();
    }

    internal void MacroSet_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || MacroSetBox.SelectedItem is not string name) return;
        Set("macros", "set", name);
        FlushPending();
        UseMacroSet(name);
    }

    internal void MacroSetNew_Click(object sender, RoutedEventArgs e)
    {
        var d = new InputDialog(L.T("New key set"), L.T("Name (for example, the game's title)"), L.T("Gaming"), n =>
            ProfileStore.Validate(n) ?? (MacroSetStore.Exists(n.Trim()) ? L.T("A key set with that name already exists.") : null)) { Owner = this };
        if (d.ShowDialog() != true) return;
        try { MacroSetStore.Create(d.Value); } catch (Exception ex) { StatusText.Text = L.T("Couldn't create the key set: ") + ex.Message; return; }
        Set("macros", "set", d.Value);
        FlushPending();
        LoadMacroSets();
    }

    internal void MacroSetDuplicate_Click(object sender, RoutedEventArgs e)
    {
        if (MacroSetBox.SelectedItem is not string name) return;
        string suggest = name + " copy";
        for (int i = 2; MacroSetStore.Exists(suggest); i++) suggest = $"{name} copy {i}";
        var d = new InputDialog(L.T("Duplicate key set"), L.F($"Name for the copy of “{name}”"), suggest, n =>
            ProfileStore.Validate(n) ?? (MacroSetStore.Exists(n.Trim()) ? L.T("A key set with that name already exists.") : null)) { Owner = this };
        if (d.ShowDialog() != true) return;
        FlushPending();
        try { MacroSetStore.Duplicate(name, d.Value.Trim(), _ini); } catch (Exception ex) { StatusText.Text = L.T("Couldn't copy the key set: ") + ex.Message; return; }
        Set("macros", "set", d.Value.Trim());      // the active profile uses the copy, ready to edit
        FlushPending();
        LoadMacroSets();
    }

    internal void MacroSetRename_Click(object sender, RoutedEventArgs e)
    {
        if (MacroSetBox.SelectedItem is not string name || MacroSetStore.IsDefault(name)) return;
        var d = new InputDialog(L.T("Rename key set"), L.T("New name"), name, n =>
            ProfileStore.Validate(n) ?? (!n.Trim().Equals(name, StringComparison.OrdinalIgnoreCase) && MacroSetStore.Exists(n.Trim()) ? L.T("A key set with that name already exists.") : null)) { Owner = this };
        if (d.ShowDialog() != true || d.Value.Trim() == name) return;
        FlushPending();
        try { MacroSetStore.Rename(name, d.Value.Trim()); } catch (Exception ex) { StatusText.Text = L.T("Couldn't rename the key set: ") + ex.Message; return; }
        _slotIni.Load();
        LoadMacroSets();
    }

    /// <summary>v1.9.5 (user): clears every key of the selected macro set after a warning (the set itself stays).</summary>
    internal async void MacroSetReset_Click(object sender, RoutedEventArgs e)
    {
        if (MacroSetBox.SelectedItem is not string name) return;
        var ini = KeysIni();
        int n = ini.Entries("keys").Select(e => e.Key).Union(ini.Entries("hold").Select(e => e.Key), StringComparer.OrdinalIgnoreCase).Count();
        if (n == 0) { MacroSetFor.Text = L.F($"“{name}” already uses the default key assignments — nothing to restore."); return; }
        if (!Dialog.Confirm(this, L.F($"Restore all keys in “{name}”?"), (n == 1 ? L.T("1 key returns to its default action. Its macro, reassigned key or focus action is removed.") : L.F($"{n} keys return to their default actions. Their macros, reassigned keys or focus actions are removed.")),
                L.T("Restore all keys"), danger: true)) return;
        if (!await HwToApp(ini, null) || name != CurrentSet) return;        // v2.0.6: also in the keyboard; Undo then brings them back as the app's
        ini.Load();
        if (TakeUndo() is not { } undo) return;   // v2.0.3 (review H3)
        ini.RemoveSection("keys"); ini.RemoveSection("hold"); ini.Save();
        RefreshMacroList();
        MacroSetFor.Text = L.F($"✓ All {n} keys in “{name}” are back to their default actions.");
        OfferUndo(L.F($"Keys in “{name}” restored"), undo);
    }

    internal async void MacroSetDelete_Click(object sender, RoutedEventArgs e)
    {
        if (MacroSetBox.SelectedItem is not string name || MacroSetStore.IsDefault(name)) return;
        if (!Dialog.Confirm(this, L.F($"Delete the key set “{name}”?"), L.T("This also deletes its key assignments. Profiles that use it switch to the Default key set."),
                L.T("Delete"), danger: true)) return;
        FlushPending();
        if (!await HwToApp(KeysIni(), null) || name != CurrentSet) return;  // v2.0.6
        if (TakeUndo() is not { } undo) return;   // v2.0.3 (review H3)
        MacroSetStore.Delete(name);
        SlotStore.ForgetMacroSet(name);
        foreach (var r in AppRuleStore.List().Where(r => r.Macros.Equals(name, StringComparison.OrdinalIgnoreCase)))
            AppRuleStore.Save(r with { Macros = "" });
        Set("macros", "set", MacroSetStore.Default);
        FlushPending();
        LoadMacroSets();
        OfferUndo(L.F($"Key set “{name}” deleted"), undo);
    }

    // ---- Apps & games: program -> profile (its lighting and macro set) ---------------------------------------
    // v1.24 (GPT spec B §9, review R17): one list, one editor. The editor opens for a picked rule or "Add game or app";
    // Save rule is greyed until the rule is complete, the first missing thing is said under the fields.
    bool _appEditing;
    string? _appEditExe;          // the rule being edited (null = a new one)

    void LoadApps()
    {
        string? selExe = (AppList.SelectedItem as ListBoxItem)?.Tag as string;
        bool was = _loading; _loading = true;
        string? profTag = (AppProfile.SelectedItem as ComboBoxItem)?.Tag as string;
        AppProfile.Items.Clear();
        AppProfile.Items.Add(new ComboBoxItem { Tag = "", Content = L.T("Choose a profile"), Foreground = (Brush)FindResource("MutedBrush") });
        for (int n = 1; n <= SlotStore.Count; n++) AppProfile.Items.Add(new ComboBoxItem { Tag = n.ToString(), Content = SlotStore.Label(n) });
        AppProfile.Items.Add(new ComboBoxItem { Tag = "own", Content = L.T("Separate profile for this app") });
        SelectTag(AppProfile, profTag ?? "");
        _loading = was;

        AppList.Items.Clear();
        List<AppRule> rules;
        try { rules = AppRuleStore.List(); } catch { rules = new(); }
        string active = _last is { Reachable: true } ls ? ls.App : "";
        foreach (var r in rules)
        {
            string what = r.Own ? L.T("Separate profile") : r.Slot > 0 ? SlotStore.Label(r.Slot) : L.T("This older rule needs a profile");
            var row = new Grid { Height = 40 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(55, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(45, GridUnitType.Star) });
            var name = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (string.Equals(active, r.Exe, StringComparison.OrdinalIgnoreCase))
            {
                var dot = new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = L.T("Active now") };
                dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentMarkBrush");
                name.Children.Add(dot);
            }
            name.Children.Add(new TextBlock { Text = r.Exe, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = r.Exe });
            row.Children.Add(name);
            var prof = new TextBlock { Text = what, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(prof, 1); row.Children.Add(prof);
            var line = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom };
            line.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            Grid.SetColumnSpan(line, 2); row.Children.Add(line);
            var item = new ListBoxItem { Tag = r.Exe, Content = row, Padding = new Thickness(8, 0, 0, 0), MinHeight = 40 };
            System.Windows.Automation.AutomationProperties.SetName(item, r.Exe + " · " + what);
            AppList.Items.Add(item);
        }
        if (selExe is not null) AppList.SelectedItem = AppList.Items.Cast<ListBoxItem>().FirstOrDefault(i => (string)i.Tag == selExe);
        bool none = rules.Count == 0;
        AppsPage.AppEmpty.Visibility = none ? Visibility.Visible : Visibility.Collapsed;
        AppList.Visibility = none ? Visibility.Collapsed : Visibility.Visible;
        if (_last is not null) ShowAppNow(_last);
        ShowAppEditor();
    }

    void ShowAppNow(BridgeStatus s) =>
        AppNow.Text = !s.Reachable ? "" : s.App.Length > 0 ? L.F($"Active now: the rule for {s.App}.") : L.T("No rule is active right now.");

    internal void AppList_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || AppList.SelectedItem is not ListBoxItem { Tag: string exe }) return;
        var r = AppRuleStore.List().FirstOrDefault(x => x.Exe == exe);
        if (r is null) return;
        _appEditing = true; _appEditExe = r.Exe;
        bool was = _loading; _loading = true;
        AppExe.Text = r.Exe;
        SelectTag(AppProfile, r.Own ? "own" : r.Slot > 0 ? r.Slot.ToString() : "");
        _loading = was;
        ShowOwnPanel(); ShowAppEditor();
    }

    /// <summary>Programs running now that have a window (file names), without this app.</summary>
    static SortedSet<string> RunningPrograms()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        // v1.22 (owner: README pictures must not show his programs): developer pictures can list sample names instead
        if (UiTestMode.On && Environment.GetEnvironmentVariable("CLAYMORE_SHOT_PROGRAMS") is { Length: > 0 } sample)
        {
            foreach (var n in sample.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) names.Add(n);
            return names;
        }
        foreach (var p in Process.GetProcesses())
        {
            try { if (p.MainWindowHandle != IntPtr.Zero && p.ProcessName.Length > 0) names.Add(p.ProcessName.ToLowerInvariant() + ".exe"); }
            catch { }
            finally { p.Dispose(); }
        }
        // this app and Windows' own windows (never a game)
        foreach (var w in new[] { "claymoreiicontrol.exe", "claymorecontrol.exe", "applicationframehost.exe", "explorer.exe", "systemsettings.exe",
                                  "textinputhost.exe", "shellexperiencehost.exe", "searchhost.exe", "startmenuexperiencehost.exe", "lockapp.exe" })
            names.Remove(w);
        return names;
    }

    /// <summary>The program box is the one "running now" list: filled each time it opens.</summary>
    internal void AppExe_DropDownOpened(object sender, EventArgs e)
    {
        string text = AppExe.Text;
        bool was = _loading; _loading = true;
        AppExe.Items.Clear();
        foreach (var n in RunningPrograms()) AppExe.Items.Add(n);
        AppExe.Text = text;
        _loading = was;
    }

    /// <summary>A program picked from the list that already has a rule opens that rule.</summary>
    internal void AppExe_Selected()
    {
        if (_loading || AppExe.SelectedItem is not string exe) return;
        if (_appEditExe is null && AppList.Items.Cast<ListBoxItem>().FirstOrDefault(i => string.Equals((string)i.Tag, exe, StringComparison.OrdinalIgnoreCase)) is { } existing)
        { AppList.SelectedItem = existing; return; }
        ValidateApp();
    }

    /// <summary>Kept for older paths (the v1.9.2 Running Now list is gone; the program box lists them).</summary>
    internal void FillRunning() { }
    internal void AppRunning_Changed(object sender, SelectionChangedEventArgs e) { }

    internal void AppAdd_Click(object sender, RoutedEventArgs e)
    {
        bool was = _loading; _loading = true;
        AppList.SelectedItem = null;
        AppExe.Text = "";
        SelectTag(AppProfile, "");
        _loading = was;
        _appEditing = true; _appEditExe = null;
        ShowOwnPanel(); ShowAppEditor();
        AppExe.Focus();
    }

    internal void AppExeTyped() { if (!_loading && _appEditing) ValidateApp(); }

    internal void AppCancel()
    {
        _appEditing = false; _appEditExe = null;
        bool was = _loading; _loading = true; AppList.SelectedItem = null; _loading = was;
        ShowAppEditor();
        if (AppList.Items.Count > 0) AppList.Focus(); else AppsPage.AppAddBtn.Focus();
    }

    internal void AppOpenRule()
    {
        if (AppRuleStore.Normalise(AppExe.Text) is { } exe && AppList.Items.Cast<ListBoxItem>().FirstOrDefault(i => (string)i.Tag == exe) is { } it) AppList.SelectedItem = it;
    }

    void ShowAppEditor()
    {
        var ap = AppsPage;
        ap.AppEditor.Visibility = _appEditing ? Visibility.Visible : Visibility.Collapsed;
        ap.AppEditorIdle.Visibility = _appEditing ? Visibility.Collapsed : Visibility.Visible;
        ap.AppEditTitle.Text = _appEditExe is { } x ? L.F($"Rule for {x}") : L.T("New Rule");
        ap.AppRemoveBtn.Visibility = _appEditExe is not null ? Visibility.Visible : Visibility.Collapsed;
        ValidateApp();
    }

    /// <summary>Save rule only for a complete rule: a program, a profile, not a second rule for the same program, and a change
    /// when editing. The first thing missing is said in one short line.</summary>
    void ValidateApp()
    {
        var ap = AppsPage;
        string? exe = AppRuleStore.Normalise(AppExe.Text);
        string tag = (AppProfile.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
        var rules = AppRuleStore.List();
        // v2.0.6 (review): also when an existing rule is given the name of another one (it was replaced without a word)
        bool dup = exe is not null && !string.Equals(exe, _appEditExe, StringComparison.OrdinalIgnoreCase) && rules.Any(r => string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase));
        var cur = _appEditExe is null ? null : rules.FirstOrDefault(r => r.Exe == _appEditExe);
        bool same = cur is not null && exe == cur.Exe && tag == (cur.Own ? "own" : cur.Slot.ToString());
        string msg = exe is null ? L.T("Choose an app to continue.") : dup ? L.T("Rule already exists.") : tag.Length == 0 ? L.T("Choose a profile to continue.")
                   : same ? L.T("No changes to save.") : "";
        if (!_appMsgSticky) { ap.AppMsg.Text = msg; ap.AppMsg.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush"); }
        ap.AppOpenRule.Visibility = dup ? Visibility.Visible : Visibility.Collapsed;
        ap.AppSaveBtn.IsEnabled = msg.Length == 0;
        _appMsgSticky = false;
    }
    bool _appMsgSticky;

    internal void AppBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = L.T("Choose an App or Game"), Filter = L.T("Apps") + " (*.exe)|*.exe" };
        if (UiTestMode.ShowDialog(dlg, this)) { AppExe.Text = System.IO.Path.GetFileName(dlg.FileName).ToLowerInvariant(); ValidateApp(); }
    }

    void AppSaved(string text)
    {
        AppsPage.AppMsg.Text = text; AppsPage.AppMsg.SetResourceReference(TextBlock.ForegroundProperty, "AccentMarkBrush");
        _appMsgSticky = true;
    }

    internal void AppSave_Click(object sender, RoutedEventArgs e)
    {
        ValidateApp();
        if (!AppsPage.AppSaveBtn.IsEnabled || AppRuleStore.Normalise(AppExe.Text) is not { } exe) return;     // no Enter bypass
        FlushPending();
        string tag = (AppProfile.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
        string? msg;
        try
        {
            if (_appEditExe is { } old && old != exe)
            {
                // v2.0.6 (review): the program's own profile goes with the rule (it was left behind and a new one made)
                if (tag == "own" && GameStore.Exists(old) && !GameStore.Exists(exe)) System.IO.File.Move(GameStore.FileOf(old), GameStore.FileOf(exe));
                AppRuleStore.Remove(old);
            }
            if (tag == "own")
            {
                // v1.9 game profile: made on the first save, as a copy of the active profile (and of its look)
                string? made = !GameStore.Exists(exe) ? GameStore.Create(exe, _slot) : null;
                AppRuleStore.Save(new AppRule(exe, 0, Own: true));
                msg = made is not null ? L.F($"✓ Saved. Created a separate profile from {SlotStore.Label(_slot)} with the preset “{made}”.") : L.F($"✓ Saved. {exe} uses a separate profile.");
                FillLooks();
            }
            else
            {
                int slot = int.Parse(tag);
                AppRuleStore.Save(new AppRule(exe, slot));
                msg = L.F($"✓ Saved. {SlotStore.Label(slot)} applies while {exe} is in the foreground.");
            }
        }
        catch (Exception ex) { AppsPage.AppMsg.Text = L.T("Couldn't save: ") + ex.Message; return; }
        _appEditExe = exe; AppExe.Text = exe;
        AppSaved(msg);
        LoadApps();
        if (AppList.Items.Cast<ListBoxItem>().FirstOrDefault(i => (string)i.Tag == exe) is { } it) { bool was = _loading; _loading = true; AppList.SelectedItem = it; _loading = was; it.Focus(); }
        ShowOwnPanel();
    }

    internal void AppRemove_Click(object sender, RoutedEventArgs e)
    {
        if ((_appEditExe ?? AppRuleStore.Normalise(AppExe.Text)) is not { } exe) return;
        bool own = GameStore.Exists(exe);
        if (TakeUndo() is not { } undo) return;   // v2.0.3 (review H3)
        try { AppRuleStore.Remove(exe); GameStore.Delete(exe); } catch (Exception ex) { AppsPage.AppMsg.Text = L.T("Couldn't remove: ") + ex.Message; return; }
        _appEditing = false; _appEditExe = null;
        LoadApps();
        OfferUndo(L.F($"Rule for {exe} removed") + (own ? L.T(" The lighting preset isn't deleted.") : ""), undo);
    }

    // ---- v1.9 game profiles: the rule's own look / macro set / wheel, saved straight to Games\<exe>.ini -------
    void ShowOwnPanel()
    {
        var ap = AppsPage;
        bool own = (AppProfile.SelectedItem as ComboBoxItem)?.Tag as string == "own";
        ap.AppOwnPanel.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
        if (!own) return;
        string? exe = AppRuleStore.Normalise(AppExe.Text);
        bool exists = exe is not null && GameStore.Exists(exe) && AppRuleStore.List().Any(r => r.Exe == exe && r.Own);
        ap.AppOwnEdit.Visibility = exists ? Visibility.Visible : Visibility.Collapsed;
        ap.AppOwnHint.Text = exists ? L.T("Stored in the app, not on the keyboard. Changes are saved immediately.")
                                    : L.F($"Saving the rule copies {SlotStore.Label(_slot)} and its preset. You can then edit the copy here.");
        if (!exists) return;
        var g = new IniFile(GameStore.FileOf(exe!));
        bool was = _loading; _loading = true;
        ap.AppOwnLook.Items.Clear();
        foreach (var n in ProfileStore.List()) ap.AppOwnLook.Items.Add(new ComboBoxItem { Content = n, Tag = n });
        SelectTag(ap.AppOwnLook, g.Get("profile", "look") ?? "");
        ap.AppOwnMacros.Items.Clear();
        foreach (var n in MacroSetStore.List()) ap.AppOwnMacros.Items.Add(new ComboBoxItem { Content = n, Tag = n });
        string set = g.Get("macros", "set") ?? MacroSetStore.Default;
        SelectTag(ap.AppOwnMacros, MacroSetStore.Exists(set) ? set : MacroSetStore.Default);
        SelectTag(ap.AppOwnWheel, g.Get("wheel", "mode") ?? "volume");
        _loading = was;
    }

    internal void AppProfile_Changed(object sender, SelectionChangedEventArgs e) { if (!_loading) { ShowOwnPanel(); ValidateApp(); } }

    internal void AppOwn_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || sender is not ComboBox { Tag: string what } box || box.SelectedItem is not ComboBoxItem { Tag: string v }) return;
        if (AppRuleStore.Normalise(AppExe.Text) is not { } exe || !GameStore.Exists(exe)) return;
        try
        {
            var g = new IniFile(GameStore.FileOf(exe));
            if (what == "look") g.Set("profile", "look", v); else if (what == "macros") g.Set("macros", "set", v); else g.Set("wheel", "mode", v);
            g.Save();
            AppSaved(L.T("Saved."));
        }
        catch (Exception ex) { AppsPage.AppMsg.Text = L.T("Couldn't save: ") + ex.Message; }
        if (what == "look") LoadApps();
    }

    internal void AppOwnEditLook_Click(object sender, RoutedEventArgs e)
    {
        if (AppsPage.AppOwnLook.SelectedItem is not ComboBoxItem { Tag: string look }) return;
        FlushPending();
        // v2.0.6 (review): the page first: while its last tab is still up, the page change ends any preview and went back to
        // the profile's own preset, so the game's changes were saved there
        Select("Lighting", "Looks");
        EditLook(look); LoadValues();
    }
}
