using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.7 key popup on the keyboard map (user, 2026-11-13; same card look as the ROG logo popup, see Ui.cs).
/// Lighting: a click opens the colour popup for that key right there (swatches, "More colours…", group chips,
/// Follow lighting, "Macro for this key →"); Ctrl-click or a drag picks several keys. Home / Profiles: the popup first
/// asks "Colour" or "Macro or remap"; Colour edits the ACTIVE profile's look. Macros &amp; wheel keeps its own click
/// (macro editor). M1–M4 and the wheel have no light: their popup only links to Macros &amp; wheel.
/// Colours stay per key in the look's [fixed]; groups (Services/KeyGroups.cs) only select keys.</summary>
public partial class MainWindow
{
    Popup? _keyPopup;
    Border? _keyCard;
    FrameworkElement? _popupAnchor;
    readonly List<string> _sel = new();      // keys picked on the map (accent outline, see ResetKeyBorders)
    bool _dragSel, _choice;

    static readonly string[] DefaultSwatches = { "FF0000", "FF8000", "FFD000", "00FF40", "00C0FF", "0040FF", "A020F0", "FFFFFF" };

    bool OnMap(string n) => n is not ("LogoLeft" or "LogoRight") && _keys.ContainsKey(KeyboardLayout.LightIndex(n));
    bool KeyPopupPage => _page is "Lighting" or "Home" or "Profiles";

    // ---- picking keys ----------------------------------------------------------------------------------
    /// <summary>Mouse down on a key: a new pick, or Ctrl adds / removes it. A drag (Lighting) adds the keys it crosses.</summary>
    void SelectDown(string name)
    {
        if (!KeyPopupPage || !OnMap(name)) return;
        bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0 && _page == "Lighting";
        if (!ctrl) _sel.Clear();
        if (ctrl && _sel.Contains(name)) _sel.Remove(name); else if (!_sel.Contains(name)) _sel.Add(name);
        _dragSel = _page == "Lighting";
        ResetKeyBorders();
    }

    void SelectEnter(string name)
    {
        if (!_dragSel || !OnMap(name) || _sel.Contains(name)) return;
        _sel.Add(name);
        ResetKeyBorders();
    }

    /// <summary>Mouse up on a key or tile on Lighting / Home / Profiles.</summary>
    void KeyPopupClick(string name, FrameworkElement anchor)
    {
        _dragSel = false;
        if (_specialTiles.ContainsKey(name)) { _sel.Clear(); _sel.Add(name); _choice = false; OpenKeyPopup(anchor); return; }
        if (!OnMap(name)) return;
        if (_sel.Count == 0) { CloseKeyPopup(); return; }      // Ctrl-click took the last key away
        _choice = _page != "Lighting" && _sel.Count == 1;
        OpenKeyPopup(anchor);
    }

    // ---- the popup -------------------------------------------------------------------------------------
    void OpenKeyPopup(FrameworkElement anchor)
    {
        if (_keyPopup is null)
        {
            _keyCard = Ui.Card(new StackPanel());
            _keyPopup = new Popup { Child = _keyCard, Placement = PlacementMode.Bottom, StaysOpen = true, AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade };
            _keyPopup.Closed += (_, _) => { _sel.Clear(); _dragSel = false; ResetKeyBorders(); };
            // it stays open while keys are Ctrl-clicked; anything else closes it
            PreviewMouseLeftButtonDown += (_, e) => { if (_keyPopup.IsOpen && !IsMapKey(e.OriginalSource as DependencyObject)) CloseKeyPopup(); };
            PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && _keyPopup.IsOpen) { CloseKeyPopup(); e.Handled = true; } };
            Deactivated += (_, _) => CloseKeyPopup();
            LocationChanged += (_, _) => CloseKeyPopup();
            SizeChanged += (_, _) => CloseKeyPopup();
        }
        _keyCard!.LayoutTransform = ZoomTransform;              // v1.16: as big as the scaled window
        _popupAnchor = anchor;
        _keyPopup.PlacementTarget = anchor;
        RenderKeyPopup();
        ResetKeyBorders();
        if (!_keyPopup.IsOpen) _keyPopup.IsOpen = true;
        else { _keyPopup.HorizontalOffset += 0.1; _keyPopup.HorizontalOffset -= 0.1; }     // follow the new anchor
    }

    void CloseKeyPopup() { if (_keyPopup is { IsOpen: true }) _keyPopup.IsOpen = false; }

    /// <summary>True for a click on a key or tile of the map (those keep the popup open: they change the pick).</summary>
    bool IsMapKey(DependencyObject? d)
    {
        for (; d is not null; d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is Border { Tag: string n } && (OnMap(n) || _specialTiles.ContainsKey(n))) return true;
        return false;
    }

    void RenderKeyPopup()
    {
        if (_keyCard is null || _sel.Count == 0) return;
        var p = new StackPanel { Margin = new Thickness(14), Width = 340 };
        var keys = _sel.ToArray();
        p.Children.Add(Ui.TitleRow(PopupTitle(keys), CloseKeyPopup));
        if (keys.Length == 1 && _specialTiles.ContainsKey(keys[0])) NoLightContent(p, keys[0]);
        else if (_choice) ChoiceContent(p, keys[0]);
        else ColourContent(p, keys);
        _keyCard.Child = p;
    }

    string PopupTitle(string[] keys)
    {
        if (keys.Length == 1) return KeyTitle(keys[0]);
        var g = GroupOf(keys);
        return g is null ? $"{keys.Length} keys" : $"{g} · {keys.Length} keys";
    }

    static string KeyTitle(string n) =>
        n.StartsWith("Bar") && n.Length == 4 ? L.T("Battery bar ") + n[3]
        : n == "Wheel" ? L.T("Numpad Wheel")
        : KeyboardLayout.SpecialKeys.FirstOrDefault(k => k.Name == n).Label ?? KeyboardLayout.DisplayName(n);

    /// <summary>All groups with the keys that are on this map (ISO / ANSI).</summary>
    List<(string Name, string[] Keys, bool Custom)> Groups()
    {
        var list = new List<(string, string[], bool)>();
        foreach (var (n, k) in KeyGroups.BuiltIn) { var on = k.Where(OnMap).ToArray(); if (on.Length > 0) list.Add((L.T(n), on, false)); }   // v1.12: shown translated (only the user's groups are stored by name)
        list.Add((L.T("All keys"), KeyGroups.AllKeys(_iso).Where(OnMap).ToArray(), false));
        foreach (var (n, k) in KeyGroups.Custom()) { var on = k.Where(OnMap).ToArray(); if (on.Length > 0) list.Add((n, on, true)); }
        return list;
    }

    string? GroupOf(string[] keys) =>
        Groups().FirstOrDefault(g => g.Keys.Length == keys.Length && g.Keys.All(keys.Contains)).Name;

    // ---- Lighting: colour content ------------------------------------------------------------------------
    void ColourContent(StackPanel p, string[] keys)
    {
        var cols = keys.Select(k => _fixed.TryGetValue(k, out var v) ? v : null).ToList();
        string? same = cols.All(c => c is not null && c == cols[0]) ? cols[0] : null;
        bool anyFixed = cols.Any(c => c is not null);
        string state = !anyFixed ? (keys.Length == 1 ? L.T("Follows the lighting now. Choose a colour:") : L.T("They follow the lighting now. Choose a colour for all:"))
                     : same is not null ? L.F($"Per-key colour #{same}. Choose another:") : L.T("Mixed colours. Choose one for all:");
        p.Children.Add(Ui.Sub(state));

        var sw = new WrapPanel();
        var swatches = _app.RecentColors.Where(h => h.Length == 6).Concat(DefaultSwatches).Distinct(StringComparer.OrdinalIgnoreCase).Take(8);
        foreach (var hex in swatches)
        {
            var c = (Color)ColorConverter.ConvertFromString("#" + hex);
            var b = new Button
            {
                Width = 26, Height = 26, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(0), Cursor = Cursors.Hand, ToolTip = "#" + hex,
                Content = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(c) },
                BorderThickness = new Thickness(same == hex.ToUpperInvariant() ? 2 : 0)
            };
            if (same == hex.ToUpperInvariant()) b.SetResourceReference(Control.BorderBrushProperty, "AccentBrush");
            System.Windows.Automation.AutomationProperties.SetName(b, L.T("Colour #") + hex);
            string h = hex.ToUpperInvariant();
            b.Click += (_, _) => { foreach (var k in keys) SetFixed(k, h); FlushPending(); AddRecentColour(h); RenderKeyPopup(); };
            sw.Children.Add(b);
        }
        var more = new Button { Content = L.T("More colours…"), FontSize = 12, Height = 26, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 0, 6) };
        more.Click += (_, _) =>
        {
            var anchor = _popupAnchor; var picked = keys;
            CloseKeyPopup();
            PickFixedColour(keys.Length == 1 ? KeyTitle(keys[0]) : PopupTitle(keys), picked);
            if (anchor is not null && anchor.IsVisible) { _sel.Clear(); _sel.AddRange(picked); _choice = false; OpenKeyPopup(anchor); }
        };
        sw.Children.Add(more);
        p.Children.Add(sw);

        // groups: pick a whole group, save the current pick as a group
        p.Children.Add(Ui.Sub(keys.Length == 1 ? L.T("Colour more keys at once:") : L.T("Groups:"), 8, 6));
        var chips = new WrapPanel();
        string? cur = GroupOf(keys);
        if (keys.Length == 1) chips.Children.Add(Chip(L.T("Just ") + KeyTitle(keys[0]), true, () => { }));
        foreach (var (n, gk, _) in Groups())
            chips.Children.Add(Chip(n, n == cur, () => { _sel.Clear(); _sel.AddRange(gk); ResetKeyBorders(); RenderKeyPopup(); }));
        if (keys.Length > 1 && cur is null)
            chips.Children.Add(Chip(L.T("Save as group…"), false, () => SaveGroup(keys)));
        p.Children.Add(chips);
        if (cur is not null && Groups().Any(g => g.Name == cur && g.Custom))
            p.Children.Add(Ui.Link(L.F($"Delete the group “{cur}”"), (_, _) =>
            {
                var anchor = _popupAnchor; var picked = keys;
                CloseKeyPopup();
                if (Dialog.Confirm(this, L.F($"Delete the group “{cur}”?"), L.T("Only the group goes. The keys keep their colours."), L.T("Delete"), danger: true))
                {
                    var undo = UndoFiles();
                    KeyGroups.Delete(cur);
                    OfferUndo(L.F($"Group “{cur}” deleted"), undo);
                }
                if (anchor is not null) { _sel.AddRange(picked); OpenKeyPopup(anchor); }
            }));
        if (_page == "Lighting" && keys.Length == 1)
            p.Children.Add(Ui.Foot(L.T("Ctrl-click or drag over keys to pick several.")));

        var row = new DockPanel { Margin = new Thickness(0, 10, 0, 0), LastChildFill = false };
        var follow = new Button { Content = L.T("Follow lighting"), FontSize = 12, IsEnabled = anyFixed, ToolTip = L.T("Give these keys back to the lighting effect") };
        follow.Click += (_, _) => { foreach (var k in keys) SetFixed(k, null); FlushPending(); RenderKeyPopup(); };
        row.Children.Add(follow);
        if (keys.Length == 1 && !KeyboardLayout.LightOnly.Contains(keys[0]))
        {
            var link = Ui.Link(L.T("Macro for this key →"), (_, _) => GoToMacro(keys[0]));
            DockPanel.SetDock(link, Dock.Right);
            row.Children.Add(link);
        }
        p.Children.Add(row);
        p.Children.Add(Ui.Foot(_page == "Lighting" ? L.F($"Saved in the preset “{_look}”.")
                                                   : L.F($"Saved in “{_look}”, the preset of profile {SlotStore.Label(_slot)}.")));
    }

    ToggleButton Chip(string text, bool on, Action click)
    {
        var t = new ToggleButton { Content = text, IsChecked = on, FontSize = 12, Padding = new Thickness(9, 2, 9, 3), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand };
        t.Click += (_, _) => { t.IsChecked = on; click(); };     // the look follows the pick, not the toggle
        return t;
    }

    void SaveGroup(string[] keys)
    {
        var anchor = _popupAnchor;
        CloseKeyPopup();
        var dlg = new InputDialog(L.T("Save as group"), L.T("A name for these keys, e.g. “Gaming keys”:"), "", n => KeyGroups.CheckName(n)) { Owner = this };
        if (dlg.ShowDialog() == true) KeyGroups.Save(dlg.Value, keys);
        if (anchor is not null) { _sel.AddRange(keys); OpenKeyPopup(anchor); }
    }

    // ---- Home / Profiles: colour or macro --------------------------------------------------------------
    void ChoiceContent(StackPanel p, string key)
    {
        p.Children.Add(Ui.Sub(L.T("What do you want to change?")));
        string? fixedHex = LookStore.LookOf(_slot) is { } l && ProfileStore.Exists(l)
            ? new IniFile(LookStore.FileOf(l)).Get("fixed", key) is { Length: 6 } v ? v.ToUpperInvariant() : null : null;
        string does; try { does = KeyDoes(KeysIni(), key); } catch { does = L.T("Default"); }
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Tile("", L.T("Colour"), fixedHex is null ? L.T("Follows the lighting") : "#" + fixedHex, () => { EditActiveLook(); _choice = false; RenderKeyPopup(); }));
        if (!KeyboardLayout.LightOnly.Contains(key))
            row.Children.Add(Tile("", L.T("Macro or remap"), does, () => GoToMacro(key)));
        p.Children.Add(row);
        p.Children.Add(Ui.Foot(L.T("Colour changes the preset of the active profile. Macro opens Macros & Wheel with this key picked.")));
    }

    Button Tile(string glyph, string label, string state, Action click)
    {
        var body = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        body.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 6) });
        body.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
        body.Children.Add(Ui.Themed(new TextBlock { Text = state, FontSize = 11, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 140 }, TextBlock.ForegroundProperty, "MutedBrush"));
        var b = new Button { Content = body, Width = 154, Padding = new Thickness(6, 10, 6, 10), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Stretch };
        System.Windows.Automation.AutomationProperties.SetName(b, label);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Home / Profiles colour the key in the active profile's look: switch the look being edited to it.</summary>
    void EditActiveLook()
    {
        string? l = LookStore.LookOf(_slot);
        if (l is null || !ProfileStore.Exists(l) || l.Equals(_look, StringComparison.OrdinalIgnoreCase)) return;
        FlushPending();
        EditLook(l);
        var keep = _sel.ToList();
        LoadValues();
        _sel.Clear(); _sel.AddRange(keep);
    }

    // ---- M1–M4 and the wheel: no light -------------------------------------------------------------------
    void NoLightContent(StackPanel p, string key)
    {
        p.Children.Add(Ui.Sub(key == "Wheel" ? L.T("The wheel has no light. What it does is set in Macros & Wheel › Wheel.")
                                             : L.F($"{key} has no light, so it can't get a colour.")));
        p.Children.Add(Ui.Link(key == "Wheel" ? L.T("Wheel settings →") : L.T("Macro for this key →"), (_, _) => GoToMacro(key)));
    }

    void GoToMacro(string key)
    {
        CloseKeyPopup();
        if (key == "Wheel") { Select("Macros", "Wheel"); return; }
        Select("Macros", "Keys");
        if (MacroKey.Items.Contains(key)) { MacroKey.SelectedItem = key; ShowMacro(); }
    }
}
