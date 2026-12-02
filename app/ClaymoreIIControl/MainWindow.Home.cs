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
    // v1.14 (D9, Fable review): Home answers three questions at a glance (connected? battery? which profile?) plus the
    // live map; every other card is optional ("+ Add card"). Before: "map:L,status:L,battery:S,look:S,quick:S,control:M,profiles:S"
    const string HomeStandard = "glance:L,map:L";
    // v1.9.17 (U12): the macros switch is only on the Macros card; U19: notification light added
    const string QuickStandard = "ripples,locks,openrgb,notify";
    static readonly (string Id, string Label)[] QuickAll =
    {
        ("ripples", L.T("Key ripples")), ("locks", L.T("Lock-key lights")),
        ("openrgb", L.T("OpenRGB sync")), ("battery", L.T("Battery lights show the level")), ("notify", L.T("Notification light")),
    };
    bool _homeEdit;
    List<(string Id, string Size)> _homeCards = new();

    Pages.HomePage HP => HomePage;
    Dictionary<string, Border> HomeCardMap() => new()
    {
        ["status"] = HP.CardStatus, ["control"] = HP.CardControl, ["profiles"] = HP.CardProfiles,
        ["look"] = HP.CardLook, ["battery"] = HP.CardBattery, ["quick"] = HP.CardQuick, ["map"] = HP.CardMap, ["focus"] = HP.CardFocus,
        ["history"] = HP.CardHistory, ["macros"] = HP.CardMacros, ["glance"] = HP.CardGlance,
    };

    bool HomeHasMap => _homeCards.Any(c => c.Id == "map");

    /// <summary>The map's height limit on Home, by its card size (the width limits it too).</summary>
    double HomeMapMax() => _homeCards.FirstOrDefault(c => c.Id == "map").Size switch { "S" => 180, "M" => 190, _ => 240 };   // v1.9.3 (user): L = Lighting / Keys size; v1.9.17: M 220 -> 190, L 260 -> 240 (no scrolling at 1300)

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

    /// <summary>v1.9.5 (user): puts the cards on the board (MasonryPanel: 3 columns, each card its own height). In edit mode
    /// a card is dragged to move it, its right edge is dragged to change its width (1–3 columns), ✕ hides it; ↑ / ↓ stay
    /// for keyboard and screen-reader use. Cards have a soft shadow and lift while dragged.</summary>
    void BuildHome()
    {
        HookHomeTitles();
        var map = HomeCardMap();
        if (!_app.HomeSimple)
        {   // v1.14 (D9): once, every Home becomes the simpler standard; a saved layout is kept for "My old cards"
            _app.HomeSimple = true;
            if (_app.HomeCards is not null) { _app.HomeCardsOld = _app.HomeCards; _app.HomeCards = null; }
            _app.HomeMapCard = true;
            _app.Save();
        }
        if (_homeCards.Count == 0 && _app.HomeCards is not "")
        {
            // v1.9.3: a layout saved before the map became a card gets the map on top, once
            if (_app.HomeCards is { } saved && !_app.HomeMapCard && !saved.Contains("map:")) { _app.HomeCards = "map:L," + saved; }
            if (!_app.HomeMapCard) { _app.HomeMapCard = true; _app.Save(); }
            _homeCards = ParseCards(_app.HomeCards, map.Keys);
        }
        var board = HP.HomeGrid;
        foreach (var b in map.Values) DetachCard(b);
        board.Children.Clear();
        for (int i = 0; i < _homeCards.Count; i++)
        {
            var (id, size) = _homeCards[i];
            int span = size == "L" ? 3 : size == "M" ? 2 : 1;
            var cell = new Grid { Tag = id };
            var card = map[id];
            card.Margin = new Thickness(0);
            card.VerticalAlignment = VerticalAlignment.Top;
            cell.Children.Add(Ui.ShadowLayer(card, CardShadow(false)));   // v1.22: shadow on its own layer, so the card texts stay sharp
            cell.Children.Add(card);
            if (_homeEdit) AddEditLayer(cell, i, size);
            MasonryPanel.SetSpan(cell, span);
            board.Children.Add(cell);
            ApplyCardSize(id, span);
        }
        HP.HomeEditBtn.Content = _homeEdit ? L.T("Done") : L.T("Edit Home");
        var v = _homeEdit ? Visibility.Visible : Visibility.Collapsed;
        HP.HomeAddBtn.Visibility = HP.HomeResetBtn.Visibility = HP.HomeEditHint.Visibility = v;
        HP.HomeIntroHint.Visibility = v == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;   // v1.9.10: one note at a time
        HP.HomeQuickPick.Visibility = Visibility.Collapsed;      // v1.9.5: in the card's edit toolbar (the edit layer covers the card)
        HP.HomeOldBtn.Visibility = _homeEdit && _app.HomeCardsOld is not null ? Visibility.Visible : Visibility.Collapsed;
        HP.HomeAddBtn.IsEnabled = map.Keys.Any(k => !_homeCards.Any(c => c.Id == k));
        BuildHomeTips();                                          // v1.9.17 (U20)
        UpdateHomeCards();
        if (_page == "Home") { PlaceMap(); PreviewCard.Visibility = HomeHasMap ? Visibility.Visible : Visibility.Collapsed; MapBox.MaxHeight = HomeMapMax(); }
    }

    void RebuildHomeSoon()
    {
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        t.Tick += (_, _) => { t.Stop(); if (_dragCell is null) BuildHome(); };
        t.Start();
    }

    static System.Windows.Media.Effects.DropShadowEffect CardShadow(bool lifted) =>
        new() { BlurRadius = lifted ? 28 : 14, ShadowDepth = lifted ? 8 : 2, Opacity = lifted ? 0.35 : 0.16, Direction = 270 };

    static void SetCellShadow(Grid cell, bool lifted)
    {
        foreach (var c in cell.Children) if (c is Border { Tag: "shadow" } s) { s.Effect = CardShadow(lifted); return; }
    }

    static void DetachCard(Border b)
    {
        if (b.Parent is Panel p) p.Children.Remove(b);
    }

    // ---- edit mode: drag to move, right edge = width, tools -------------------------------------------------
    Grid? _dragCell;
    Point _dragStart, _dragGrab;
    bool _dragging;
    DateTime _lastSwap;

    void AddEditLayer(Grid cell, int i, string size)
    {
        var accent = (Brush)FindResource("AccentBrush");
        // a layer over the card: catches the drag (the card's own buttons don't react while editing) and shows the outline
        var layer = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(18, 128, 128, 128)), BorderBrush = accent, BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(12), Cursor = System.Windows.Input.Cursors.SizeAll,
            ToolTip = L.T("Drag to move this card"),
        };
        layer.MouseLeftButtonDown += (_, e) => { _dragCell = cell; _dragStart = e.GetPosition(HP.HomeGrid); _dragging = false; layer.CaptureMouse(); e.Handled = true; };
        layer.MouseMove += (_, e) => { if (_dragCell == cell && layer.IsMouseCaptured) DragMove(cell, e.GetPosition(HP.HomeGrid)); };
        layer.MouseLeftButtonUp += (_, e) => { layer.ReleaseMouseCapture(); DragEnd(cell); e.Handled = true; };
        layer.LostMouseCapture += (_, _) => DragEnd(cell);
        cell.Children.Add(layer);

        var label = new TextBlock { Text = size switch { "S" => L.T("1 column"), "M" => L.T("2 columns"), _ => L.T("3 columns") }, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), Opacity = 0.7 };
        // the right edge: drag sideways for 1, 2 or 3 columns
        var grip = new System.Windows.Controls.Primitives.Thumb
        {
            Width = 14, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, -7, 14), Cursor = System.Windows.Input.Cursors.SizeWE,
            ToolTip = L.T("Drag to make the card wider or narrower (1, 2 or 3 columns)"),
            Template = GripTemplate(),
        };
        System.Windows.Automation.AutomationProperties.SetName(grip, L.T("Card width"));
        // v1.9.5 (user: "it flickers constantly"): the width comes from the mouse position on the board, measured from
        // the card's left edge when the drag started (the edge itself moves with the card, which made it jump back and
        // forth), and only changes once the mouse is 24 px past the middle between two widths
        double left = 0;
        grip.DragStarted += (_, _) => { left = cell.TranslatePoint(new Point(0, 0), HP.HomeGrid).X; SetCellShadow(cell, true); };
        grip.DragDelta += (_, _) =>
        {
            var board = HP.HomeGrid;
            double col = (board.ActualWidth - board.Gap * 2) / 3, step = col + board.Gap;
            double w = System.Windows.Input.Mouse.GetPosition(board).X - left;
            int cur = MasonryPanel.GetSpan(cell);
            double exact = (w + board.Gap) / step;                // 1.0 = one column wide, 2.0 = two…
            int span = cur;
            if (exact > cur + 0.5 + 24 / step) span = cur + 1;
            else if (exact < cur - 0.5 - 24 / step) span = cur - 1;
            span = Math.Clamp(span, 1, 3);
            int idx = board.Children.IndexOf(cell);
            if (idx >= 0 && span != cur)
            {
                MasonryPanel.SetSpan(cell, span);
                _homeCards[idx] = (_homeCards[idx].Id, span == 3 ? "L" : span == 2 ? "M" : "S");
                ApplyCardSize(_homeCards[idx].Id, span);      // v1.9.11 (user): the inside reflows while dragging, not after
                if (label is not null) label.Text = span == 3 ? L.T("3 columns") : span == 2 ? L.T("2 columns") : L.T("1 column");
            }
        };
        grip.DragCompleted += (_, _) => { SetCellShadow(cell, false); SaveHomeCards(); RebuildHomeSoon(); };
        cell.Children.Add(grip);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 12, 0) };
        Button Tool(string text, string tip, Action a, bool on = true)
        {
            var b = new Button { Content = text, ToolTip = tip, Padding = new Thickness(7, 1, 7, 1), Margin = new Thickness(3, 0, 0, 0), MinWidth = 0, FontSize = 12, IsEnabled = on };
            b.Click += (_, _) => { a(); SaveHomeCards(); BuildHome(); };
            return b;
        }
        bar.Children.Add(label);
        if (cell.Tag as string == "quick")
        {
            var pick = new Button { Content = L.T("Choose switches…"), Padding = new Thickness(7, 1, 7, 1), Margin = new Thickness(0, 0, 3, 0), FontSize = 12, ToolTip = L.T("Which switches this card shows") };
            pick.Click += (s, e) => HomeQuickPick_Click(s, e);
            bar.Children.Add(pick);
        }
        bar.Children.Add(Tool("↑", L.T("Earlier"), () => (_homeCards[i - 1], _homeCards[i]) = (_homeCards[i], _homeCards[i - 1]), i > 0));
        bar.Children.Add(Tool("↓", L.T("Later"), () => (_homeCards[i + 1], _homeCards[i]) = (_homeCards[i], _homeCards[i + 1]), i < _homeCards.Count - 1));
        bar.Children.Add(Tool("✕", L.T("Hide this card (+ Add card brings it back)"), () => _homeCards.RemoveAt(i)));
        cell.Children.Add(bar);
    }

    /// <summary>v1.9.11: everything inside a card that depends on its width (1, 2 or 3 columns). Called when the board is
    /// built AND while the right edge is dragged, so the card's content reflows live.</summary>
    void ApplyCardSize(string id, int span)
    {
        switch (id)
        {
            case "status": StatusLayout(span == 1 ? 2 : 4); break;
            case "glance": HP.HomeGlanceGrid.Columns = span == 1 ? 1 : 3; break;
            case "macros": SideBySide(HP.HomeMacroBtn, span > 1); break;
            case "history": HP.HomeHistCanvas.Height = span == 1 ? 70 : span == 2 ? 90 : 110; DrawHomeHistory(); break;
            case "map": if (_page == "Home") MapBox.MaxHeight = HomeMapMax(); break;
            case "control": HP.HomeCtlGrid.Columns = span == 1 ? 1 : 2; break;
            case "quick":
                HP.HomeQuickList.Columns = span;
                foreach (FrameworkElement row in HP.HomeQuickList.Children) row.Margin = new Thickness(0, 4, span > 1 ? 28 : 0, 4);
                break;
            case "look": SideBySide(HP.HomeLookBtn, span > 1); break;
            case "battery": SideBySide(HP.HomeBatBtn, span > 1); break;
            case "focus": SideBySide(HP.HomeFocusBtns, span > 1); HP.HomeFocusBtns.VerticalAlignment = span > 1 ? VerticalAlignment.Bottom : VerticalAlignment.Top; break;
        }
    }

    /// <summary>Keyboard card: items in 2 or 4 columns with the same gap between them (Auto columns; the last one fills
    /// the rest so a long app name is cut with "…" instead of leaving the card).</summary>
    void StatusLayout(int cols)
    {
        var g = HP.HomeStatusGrid; int i = 0;
        for (int c = 0; c < g.ColumnDefinitions.Count; c++)
            g.ColumnDefinitions[c].Width = c < cols ? new GridLength(1, GridUnitType.Star) : new GridLength(0);   // v1.16 (user): spread like the glance card, not packed left
        foreach (UIElement e in g.Children) { Grid.SetColumn(e, i % cols); Grid.SetRow(e, i / cols); i++; }
        _statusCols = cols;
        if (!_statusWatch)
        {   // v1.11: with longer translated texts the first Auto columns can leave the last one almost no room (its text
            // then wraps one letter per line): fall back to 2 columns while it is narrower than 150 px
            _statusWatch = true;
            g.LayoutUpdated += (_, _) =>
            {
                if (_statusCols == 4 && g.ActualWidth > 0 && g.ColumnDefinitions[3].ActualWidth < 130)
                    Dispatcher.BeginInvoke(() => { if (_statusCols == 4) StatusLayout(2); });
            };
        }
    }
    int _statusCols; bool _statusWatch;

    /// <summary>A card's button under its content (1 column) or to the right of it (2-3 columns).</summary>
    static void SideBySide(FrameworkElement button, bool wide)
    {
        Grid.SetRow(button, wide ? 0 : 1);
        Grid.SetColumn(button, wide ? 1 : 0);
        button.Margin = wide ? new Thickness(16, 0, 0, 0) : new Thickness(0, 10, 0, 0);
    }

    static ControlTemplate GripTemplate()
    {
        var t = new ControlTemplate(typeof(System.Windows.Controls.Primitives.Thumb));
        var outer = new FrameworkElementFactory(typeof(Border));
        outer.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var bar = new FrameworkElementFactory(typeof(Border));
        bar.SetValue(FrameworkElement.WidthProperty, 6.0);
        bar.SetValue(FrameworkElement.HeightProperty, 44.0);
        bar.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
        bar.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
        bar.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        outer.AppendChild(bar);
        t.VisualTree = outer;
        return t;
    }

    void DragMove(Grid cell, Point p)
    {
        var board = HP.HomeGrid;
        if (!_dragging)
        {
            if ((p - _dragStart).Length < 5) return;
            _dragging = true;
            int i0 = board.Children.IndexOf(cell);
            var slot0 = board.Slots[i0];
            _dragGrab = new Point(_dragStart.X - slot0.X, _dragStart.Y - slot0.Y);
            Panel.SetZIndex(cell, 10);
            board.Pinned = cell;
            SetCellShadow(cell, true);
            cell.Opacity = 0.92;
        }
        int from = board.Children.IndexOf(cell);
        // the card under the pointer takes the dragged card's place
        // one swap at a time: after a swap the others glide for 220 ms; swapping again meanwhile made cards jump
        bool settled = (DateTime.UtcNow - _lastSwap).TotalMilliseconds > 260;
        for (int j = 0; settled && j < board.Slots.Count && j < board.Children.Count; j++)
        {
            if (j == from || !board.Slots[j].Contains(p)) continue;
            _lastSwap = DateTime.UtcNow;
            var item = _homeCards[from];
            _homeCards.RemoveAt(from); _homeCards.Insert(j, item);
            board.Children.RemoveAt(from); board.Children.Insert(j, cell);
            board.UpdateLayout();
            from = j;
            break;
        }
        var slot = board.Slots[from];
        cell.RenderTransform = new TranslateTransform(p.X - _dragGrab.X - slot.X, p.Y - _dragGrab.Y - slot.Y);
    }

    void DragEnd(Grid cell)
    {
        if (_dragCell != cell) return;
        _dragCell = null;
        if (!_dragging) return;
        _dragging = false;
        HP.HomeGrid.Pinned = null;
        cell.Opacity = 1; Panel.SetZIndex(cell, 0); SetCellShadow(cell, false);
        // the dropped card glides into its place too
        if (cell.RenderTransform is TranslateTransform tt) MasonryPanel.Glide(cell, tt.X, tt.Y); else cell.RenderTransform = null;
        SaveHomeCards();
        RebuildHomeSoon();                      // indices in the tools' closures changed; after the glide
    }

    internal void HomeEdit_Click(object sender, RoutedEventArgs e) { _homeEdit = !_homeEdit; BuildHome(); }

    internal void HomeReset_Click(object sender, RoutedEventArgs e)
    {
        var oldCards = _homeCards.ToList(); string? oldQuick = _app.QuickSwitches;
        _homeCards = ParseCards(HomeStandard, HomeCardMap().Keys);
        _app.QuickSwitches = null;
        SaveHomeCards(); BuildHome();
        OfferUndo(L.T("Home is back to the standard cards"), () => { _homeCards = oldCards; _app.QuickSwitches = oldQuick; SaveHomeCards(); });   // v1.9.17 (F19)
    }

    /// <summary>v1.14 (D9): back to the layout saved before Home became simpler (Undo for 10 s).</summary>
    internal void HomeOld_Click(object sender, RoutedEventArgs e)
    {
        if (_app.HomeCardsOld is not { } old) return;
        var cur = _homeCards.ToList();
        _homeCards = ParseCards(old, HomeCardMap().Keys);
        _app.HomeCardsOld = null;
        SaveHomeCards(); BuildHome();
        OfferUndo(L.T("Home shows your old cards"), () => { _homeCards = cur; _app.HomeCardsOld = old; SaveHomeCards(); });
    }

    internal void HomeAdd_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = HP.HomeAddBtn, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var (id, card) in HomeCardMap().Where(kv => !_homeCards.Any(c => c.Id == kv.Key)))
        {
            string cid = id;
            var it = new MenuItem { Header = card.Tag as string ?? id };
            it.Click += (_, _) => { _homeCards.Add((cid, cid is "status" or "glance" ? "L" : "S")); SaveHomeCards(); BuildHome(); };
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
        var pick = Dialog.Pick(this, L.T("Quick Switches"), L.T("Which switches the card shows."), QuickAll.Select(q => q.Label).ToArray(), L.T("Show these"),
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
            "follow" => L.T("Colours from OpenRGB"),
            "static" => L.T("Solid colour"),
            "off" => L.T("Lights off"),
            _ => TrayEffects.FirstOrDefault(t => t.Item1 == eff).Item2 ?? eff
        };
        HP.HomeLookFx.Text = fxName;
        HP.HomeLookC1.Background = Sw(bas == "static" ? Hex(look.Get("keyboard", "base_color"), "0040FF") : Hex(look.Get("effect", "color1"), "009BFF"));
        HP.HomeLookC2.Background = Sw(Hex(look.Get("effect", "color2"), "FF008C"));
        HP.HomeLookC1.Visibility = HP.HomeLookC2.Visibility = bas == "follow" || eff is "rainbow" or "cycle" ? Visibility.Collapsed : Visibility.Visible;
        if (bas == "static") HP.HomeLookC2.Visibility = Visibility.Collapsed;
        if (bas == "off") HP.HomeLookC1.Visibility = HP.HomeLookC2.Visibility = Visibility.Collapsed;

        var s = _last;
        HP.HomeBatBig.Text = BatteryMath.Shown(s) is >= 0 and var hp ? $"{hp}%" : "—";     // v1.9.8: the one battery number
        int hb = BatteryMath.Shown(s);
        HP.HomeBatBar.Value = Math.Max(0, hb);
        HP.HomeBatBar.Foreground = hb is >= 0 and <= 20 ? Brushes.IndianRed : hb is > 20 and <= 40 ? Brushes.Goldenrod : (Brush)FindResource("AccentBrush");
        HP.HomeBatState.Text = s is null || !s.Reachable ? NotRunningText : BatteryMath.State(s) is { Length: > 0 } st ? st : L.T("Not reported");
        HP.HomeBatVolt.Text = s is { Reachable: true } ? (s.Mv > 0 ? $"{s.Mv / 1000.0:0.00} V" + (s.BatteryState == 1 ? L.T(" (charging)") : "") : "") : "";
        HP.HomeBatVolt.Visibility = HP.HomeBatVolt.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateGlance(s);

        // quick switches: read straight from the files (the active look for lighting switches)
        var list = HP.HomeQuickList;
        list.Children.Clear();
        _ini.Load();
        foreach (var id in QuickIds())
        {
            var (_, label) = QuickAll.FirstOrDefault(q => q.Id == id);
            if (label is null) continue;
            if (id == "notify" && !ExtraOn("notify")) continue;     // an extra that is off has no switch
            bool on = id switch
            {
                "ripples" => (look.Get("ripple", "mode") ?? "auto") != "off",
                "locks" => look.Get("locks", "on") is "true" or "1",
                "macros" => (_ini.Get("macros", "enabled") ?? "true") is "true" or "1",
                "openrgb" => bas == "follow",
                "notify" => _app.NotifyOn,
                _ => Get("battery", "indicator", "default") is "battery" or "levels" or "lighting_levels",
            };
            // v1.9.4 (user picked mockup 3): a switch with a line saying what it does right now
            string status = id switch
            {
                "ripples" => !on ? L.T("Off") : (look.Get("ripple", "mode") ?? "auto") == "color" ? L.T("Ring from every key, your colour") : L.T("Ring from every key, contrast colour"),
                "locks" => on ? L.T("Lit while Caps, Num or Scroll Lock is on") : L.T("Off"),
                "openrgb" => on ? (_last is { Sync: true } ? L.T("On · OpenRGB is sending") : L.T("On · waiting for OpenRGB")) : L.T("Off · showing your ") + (bas == "static" ? L.T("static colour") : L.T("effect")),
                "notify" => on ? L.T("The logo lights up for apps you picked") : L.T("Off"),
                _ => on ? L.T("Light bars show the battery level") : L.T("Light bars follow the lighting"),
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
        UpdateHomeMacros();
        UpdateHomeHistory();
        if (list.Children.Count == 0) list.Children.Add(new TextBlock { Text = L.T("No switches picked."), Style = TryFindResource("Hint") as Style });
        var qc = _homeCards.FirstOrDefault(c => c.Id == "quick");
        if (qc.Id is not null) ApplyCardSize("quick", qc.Size == "L" ? 3 : qc.Size == "M" ? 2 : 1);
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
            case "notify": SetNotifyOn(on); break;
            case "openrgb": TrayWrite(("keyboard", "base", on ? "follow" : "effect")); break;
            // v1.9.3 (user): switching on brings back what this profile uses ("battery" = the keyboard's own level,
            // "levels" = my colours), not always the keyboard's own; kept in the profile as [battery] indicator_on
            case "battery":
                string cur = Get("battery", "indicator", "default");
                if (on) TrayWrite(("battery", "indicator", IndicatorOn()));
                else if (cur is "battery" or "levels" or "lighting_levels") TrayWrite(("battery", "indicator_on", cur), ("battery", "indicator", "lighting"));
                else TrayWrite(("battery", "indicator", "lighting"));
                break;
        }
        UpdateHomeCards();
    }

    /// <summary>v1.14 (D9): the "At a Glance" card - connection, the one battery number, the profile in use (+ its preset,
    /// or the app rule in effect). Called from UpdateHomeCards and with every status (RefreshStatus).</summary>
    void UpdateGlance(BridgeStatus? s)
    {
        if (!Ready) return;
        var sub = HP.GlConnSub;
        if (s is null || !s.Reachable) { HP.GlConn.Text = NotRunningText; sub.Inlines.Clear(); sub.Text = ""; }
        else
        {
            HP.GlConn.Text = !s.Connected ? L.T("Not connected") : s.Usb == "wired" ? L.T("Wired") : s.Usb == "dongle" ? L.T("Wireless") : L.T("Connected");
            if (HasSignal(s)) SetSignal(sub, s, false);       // the dongle's signal pill + answer time, as on the Keyboard card
            else { sub.Inlines.Clear(); sub.Text = !s.Connected ? L.T("Plug in the cable or switch it on") : ConnWords(s); }
        }
        HP.GlConnBtn.ToolTip = s is { Reachable: true } ? ConnWords(s) + " · " + L.T("Open Device") : L.T("Open Device");
        int b = BatteryMath.Shown(s);
        HP.GlBat.Text = b >= 0 ? $"{b}%" : "—";
        HP.GlBatBar.Value = Math.Max(0, b);
        HP.GlBatBar.Foreground = b is >= 0 and <= 20 ? Brushes.IndianRed : b is > 20 and <= 40 ? Brushes.Goldenrod : (Brush)FindResource("AccentBrush");
        HP.GlBatSub.Text = s is null || !s.Reachable ? "" : s.NoBattery ? L.T("No battery · runs on USB power") : BatteryMath.State(s) is { Length: > 0 } st ? st : L.T("Not reported");
        HP.GlProfile.Text = SlotStore.Label(_slot);
        bool rule = s is { Reachable: true } && s.App.Length > 0;
        string preset = LookStore.LookOf(_slot) is { Length: > 0 } lk ? L.T("Preset: ") + lk : "";
        HP.GlProfileSub.Text = rule ? L.T("App rule: ") + s!.App : s is { Control: "onboard" } ? L.T("Stored on keyboard") : preset;
    }
}
