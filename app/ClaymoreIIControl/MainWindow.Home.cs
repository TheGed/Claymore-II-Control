using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9 editable Home (user picked mockup 2A): cards in a 3-column grid, each S (1 column), M (2) or L (3),
/// in the order saved in app.json (<see cref="AppSettings.HomeCards"/>). "Edit Home" shows per-card tools
/// (S / M / L, move up / down, hide) plus "+ Add card" and "Reset". The Quick switches card shows the switches picked
/// with "Choose…" (<see cref="AppSettings.QuickSwitches"/>); each writes the setting through TrayWrite.</summary>
public partial class MainWindow
{
    const string HomeStandard = "map:L,status:L,battery:S,look:S,quick:S,control:M,profiles:S";   // v1.9.2 (mockup 1); map v1.9.3
    const string QuickStandard = "ripples,locks,macros,openrgb";
    static readonly (string Id, string Label)[] QuickAll =
    {
        ("ripples", "Key ripples"), ("locks", "Lock-key lights"), ("macros", "Macros and remaps"),
        ("openrgb", "Lighting from OpenRGB"), ("battery", "Battery level on the indicator bars"),
    };
    bool _homeEdit;
    List<(string Id, string Size)> _homeCards = new();

    Pages.HomePage HP => HomePage;
    Dictionary<string, Border> HomeCardMap() => new()
    {
        ["status"] = HP.CardStatus, ["control"] = HP.CardControl, ["profiles"] = HP.CardProfiles,
        ["look"] = HP.CardLook, ["battery"] = HP.CardBattery, ["quick"] = HP.CardQuick, ["map"] = HP.CardMap, ["focus"] = HP.CardFocus,
    };

    bool HomeHasMap => _homeCards.Any(c => c.Id == "map");

    /// <summary>The map's height limit on Home, by its card size (the width limits it too).</summary>
    double HomeMapMax() => _homeCards.FirstOrDefault(c => c.Id == "map").Size switch { "S" => 180, "M" => 220, _ => 260 };   // v1.9.3 (user): L = Lighting / Keys size

    static List<(string, string)> ParseCards(string? s, IEnumerable<string> known)
    {
        var list = new List<(string, string)>();
        foreach (var part in (s ?? HomeStandard).Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split(':');
            string id = kv[0].Trim(), size = kv.Length > 1 && kv[1].Trim() is "S" or "M" or "L" ? kv[1].Trim() : "M";
            if (known.Contains(id) && !list.Any(x => x.Item1 == id)) list.Add((id, size));
        }
        return list;
    }

    void SaveHomeCards()
    {
        _app.HomeCards = string.Join(",", _homeCards.Select(c => c.Id + ":" + c.Size));
        if (_app.HomeCards == HomeStandard) _app.HomeCards = null;
        _app.Save();
    }

    /// <summary>Puts the cards into the grid: left to right, a new row when a card doesn't fit beside the last one.</summary>
    void BuildHome()
    {
        var map = HomeCardMap();
        if (_homeCards.Count == 0 && _app.HomeCards is not "")
        {
            // v1.9.3: a layout saved before the map became a card gets the map on top, once
            if (_app.HomeCards is { } saved && !_app.HomeMapCard && !saved.Contains("map:")) { _app.HomeCards = "map:L," + saved; }
            if (!_app.HomeMapCard) { _app.HomeMapCard = true; _app.Save(); }
            _homeCards = ParseCards(_app.HomeCards, map.Keys);
        }
        var grid = HP.HomeGrid;
        foreach (var b in map.Values) DetachCard(b);
        grid.Children.Clear(); grid.RowDefinitions.Clear();
        int row = -1, col = 3;
        for (int i = 0; i < _homeCards.Count; i++)
        {
            var (id, size) = _homeCards[i];
            int span = size == "L" ? 3 : size == "M" ? 2 : 1;
            if (col + span > 3) { row++; col = 0; grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); }
            var cell = new Grid { Margin = new Thickness(col == 0 ? 0 : 6, 0, col + span == 3 ? 0 : 6, 0) };
            var card = map[id];
            card.Margin = new Thickness(0, 0, 0, 12);
            card.VerticalAlignment = VerticalAlignment.Stretch;
            cell.Children.Add(card);
            if (_homeEdit) cell.Children.Add(CardTools(i, size));
            Grid.SetRow(cell, row); Grid.SetColumn(cell, col); Grid.SetColumnSpan(cell, span);
            grid.Children.Add(cell);
            col += span;
            if (id == "status") HP.HomeStatusGrid.Columns = size == "L" ? 5 : size == "M" ? 3 : 2;
        }
        HP.HomeEditBtn.Content = _homeEdit ? "Done" : "Edit Home";
        var v = _homeEdit ? Visibility.Visible : Visibility.Collapsed;
        HP.HomeAddBtn.Visibility = HP.HomeResetBtn.Visibility = HP.HomeEditHint.Visibility = HP.HomeQuickPick.Visibility = v;
        HP.HomeAddBtn.IsEnabled = map.Keys.Any(k => !_homeCards.Any(c => c.Id == k));
        UpdateHomeCards();
        if (_page == "Home") { PlaceMap(); PreviewCard.Visibility = HomeHasMap ? Visibility.Visible : Visibility.Collapsed; MapBox.MaxHeight = HomeMapMax(); }
    }

    static void DetachCard(Border b)
    {
        if (b.Parent is Panel p) p.Children.Remove(b);
    }

    /// <summary>The edit tools on a card's top-right corner.</summary>
    UIElement CardTools(int i, string size)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 8, 0) };
        Button Tool(string text, string tip, Action a, bool on = true, bool active = false)
        {
            var b = new Button { Content = text, ToolTip = tip, Padding = new Thickness(7, 1, 7, 1), Margin = new Thickness(3, 0, 0, 0), MinWidth = 0, FontSize = 12, IsEnabled = on };
            if (active && TryFindResource("AccentButtonStyle") is Style s) b.Style = s;
            b.Click += (_, _) => { a(); SaveHomeCards(); BuildHome(); };
            return b;
        }
        foreach (var sz in new[] { "S", "M", "L" })
        {
            string z = sz;
            bar.Children.Add(Tool(z, z switch { "S" => "Small: a third of the width", "M" => "Medium: two thirds", _ => "Large: the whole width" },
                                  () => _homeCards[i] = (_homeCards[i].Id, z), true, size == z));
        }
        bar.Children.Add(Tool("↑", "Earlier", () => (_homeCards[i - 1], _homeCards[i]) = (_homeCards[i], _homeCards[i - 1]), i > 0));
        bar.Children.Add(Tool("↓", "Later", () => (_homeCards[i + 1], _homeCards[i]) = (_homeCards[i], _homeCards[i + 1]), i < _homeCards.Count - 1));
        bar.Children.Add(Tool("✕", "Hide this card (+ Add card brings it back)", () => _homeCards.RemoveAt(i)));
        return bar;
    }

    internal void HomeEdit_Click(object sender, RoutedEventArgs e) { _homeEdit = !_homeEdit; BuildHome(); }

    internal void HomeReset_Click(object sender, RoutedEventArgs e)
    {
        _homeCards = ParseCards(HomeStandard, HomeCardMap().Keys);
        _app.QuickSwitches = null;
        SaveHomeCards(); BuildHome();
    }

    internal void HomeAdd_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = HP.HomeAddBtn, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var (id, card) in HomeCardMap().Where(kv => !_homeCards.Any(c => c.Id == kv.Key)))
        {
            string cid = id;
            var it = new MenuItem { Header = card.Tag as string ?? id };
            it.Click += (_, _) => { _homeCards.Add((cid, cid == "status" ? "L" : "S")); SaveHomeCards(); BuildHome(); };
            menu.Items.Add(it);
        }
        menu.IsOpen = true;
    }

    internal void HomeEditLook_Click(object sender, RoutedEventArgs e) => ProfileEditLook_Click(sender, e);
    internal void HomeDevice_Click(object sender, RoutedEventArgs e) => Select("Device");
    internal void HomeProfiles_Click(object sender, RoutedEventArgs e) => Select("Profiles", "Profiles");

    internal void HomeQuickPick_Click(object sender, RoutedEventArgs e)
    {
        var cur = QuickIds();
        var pick = Dialog.Pick(this, "Quick switches", "Which switches the card shows.", QuickAll.Select(q => q.Label).ToArray(), "Show these",
                               QuickAll.Select(q => cur.Contains(q.Id)).ToArray());
        if (pick is null) return;
        _app.QuickSwitches = string.Join(",", QuickAll.Where((_, i) => pick[i]).Select(q => q.Id));
        if (_app.QuickSwitches == QuickStandard) _app.QuickSwitches = null;
        _app.Save();
        UpdateHomeCards();
    }

    List<string> QuickIds() => (_app.QuickSwitches ?? QuickStandard).Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

    /// <summary>Fills the look, battery and quick-switch cards (status and profiles are filled by RefreshStatus).</summary>
    void UpdateHomeCards()
    {
        if (!Ready) return;
        var look = ActiveLookIni();
        string bas = look.Get("keyboard", "base") ?? "effect", eff = look.Get("effect", "name") ?? "wave";
        HP.HomeLookName.Text = LookStore.LookOf(_slot) ?? "—";
        string Hex(string? h, string def) => (h ?? def).TrimStart('#');
        Brush Sw(string hex) { try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + hex)); } catch { return Brushes.Transparent; } }
        string fxName = bas switch
        {
            "follow" => "Colours from OpenRGB",
            "static" => "Static colour",
            _ => TrayEffects.FirstOrDefault(t => t.Item1 == eff).Item2 ?? eff
        };
        HP.HomeLookFx.Text = fxName;
        HP.HomeLookC1.Background = Sw(bas == "static" ? Hex(look.Get("keyboard", "base_color"), "0040FF") : Hex(look.Get("effect", "color1"), "009BFF"));
        HP.HomeLookC2.Background = Sw(Hex(look.Get("effect", "color2"), "FF008C"));
        HP.HomeLookC1.Visibility = HP.HomeLookC2.Visibility = bas == "follow" || eff is "rainbow" or "cycle" ? Visibility.Collapsed : Visibility.Visible;
        if (bas == "static") HP.HomeLookC2.Visibility = Visibility.Collapsed;

        var s = _last;
        HP.HomeBatBig.Text = s is { Reachable: true, Battery: >= 0 } ? $"{s.Battery}%" : "—";
        HP.HomeBatState.Text = s is null || !s.Reachable ? "Service not running" : s.Battery < 0 ? "Not reported (wired)" : s.BatteryState == 1 ? "Charging · wired" : s.Usb == "wired" ? "Not charging · wired" : s.Usb == "dongle" ? "On battery · wireless" : "On battery";
        HP.HomeBatVolt.Text = s is { Reachable: true } ? BatteryMath.Line(s).Replace("Voltage ", "").Replace("estimated about", "about") : "";
        HP.HomeBatVolt.Visibility = HP.HomeBatVolt.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        // quick switches: read straight from the files (the active look for lighting switches)
        var list = HP.HomeQuickList;
        list.Children.Clear();
        _ini.Load();
        foreach (var id in QuickIds())
        {
            var (_, label) = QuickAll.FirstOrDefault(q => q.Id == id);
            if (label is null) continue;
            bool on = id switch
            {
                "ripples" => (look.Get("ripple", "mode") ?? "auto") != "off",
                "locks" => look.Get("locks", "on") is "true" or "1",
                "macros" => (_ini.Get("macros", "enabled") ?? "true") is "true" or "1",
                "openrgb" => bas == "follow",
                _ => Get("battery", "indicator", "default") is "battery" or "levels",
            };
            // v1.9.4 (user picked mockup 3): a switch with a line saying what it does right now
            string status = id switch
            {
                "ripples" => !on ? "Off" : (look.Get("ripple", "mode") ?? "auto") == "color" ? "Ring from every key, your colour" : "Ring from every key, contrast colour",
                "locks" => on ? "Lit while Caps, Num or Scroll Lock is on" : "Off",
                "macros" => on ? "On · macro set " + (Get("macros", "set", "Default") is { Length: > 0 } ms ? ms : "Default") : "Off · keys work as normal",
                "openrgb" => on ? (_last is { Sync: true } ? "On · OpenRGB is sending" : "On · waiting for OpenRGB") : "Off · showing your " + (bas == "static" ? "static colour" : "effect"),
                _ => on ? "Bars show the battery level" : "Bars follow the lighting",
            };
            var t = new CheckBox { IsChecked = on, VerticalAlignment = VerticalAlignment.Center, Style = (Style)FindResource("Switch") };
            System.Windows.Automation.AutomationProperties.SetName(t, label);
            string qid = id;
            t.Click += (_, _) => QuickToggle(qid, t.IsChecked == true);
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4), LastChildFill = true };
            DockPanel.SetDock(t, Dock.Right);
            row.Children.Add(t);
            row.Children.Add(new StackPanel
            {
                Margin = new Thickness(0, 0, 10, 0),
                Children =
                {
                    new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis },
                    new TextBlock { Text = status, Style = (Style)FindResource("Hint"), FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis },
                }
            });
            list.Children.Add(row);
        }
        if (list.Children.Count == 0) list.Children.Add(new TextBlock { Text = "No switches picked.", Style = TryFindResource("Hint") as Style });
    }

    void QuickToggle(string id, bool on)
    {
        var look = ActiveLookIni();
        switch (id)
        {
            case "ripples":
                string rip = look.Get("ripple", "mode") ?? "auto";
                if (!on && rip != "off") { _app.LastRippleMode = rip; _app.Save(); }
                TrayWrite(("ripple", "mode", on ? (_app.LastRippleMode is "color" ? "color" : "auto") : "off"));
                break;
            case "locks": TrayWrite(("locks", "on", on ? "true" : "false")); break;
            case "macros": TrayWrite(("macros", "enabled", on ? "true" : "false")); break;
            case "openrgb": TrayWrite(("keyboard", "base", on ? "follow" : "effect")); break;
            // v1.9.3 (user): switching on brings back what this profile uses ("battery" = the keyboard's own level,
            // "levels" = my colours), not always the keyboard's own; kept in the profile as [battery] indicator_on
            case "battery":
                string cur = Get("battery", "indicator", "default");
                if (on) TrayWrite(("battery", "indicator", IndicatorOn()));
                else if (cur is "battery" or "levels") TrayWrite(("battery", "indicator_on", cur), ("battery", "indicator", "lighting"));
                else TrayWrite(("battery", "indicator", "lighting"));
                break;
        }
        UpdateHomeCards();
    }
}
