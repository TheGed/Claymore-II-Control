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
    // v1.24 (GPT spec B §2, owner: no scrolling on Home): the status strip and the map are pinned on top; the standard board
    // below is Quick Switches + Focus | Macros + Usage + Preset | Battery history (packed in this order, see HomeFits)
    const string HomeStandard = "quick:S,macros:S,history:S,usage:S,focus:S,look:S";
    /// <summary>The board's fixed height (spec B: 452 px from y = 460 to 912 at 1360 x 1000).</summary>
    const double HomeBoardH = 452;
    /// <summary>v1.24: every card has one height, whatever its values or width (spec B §2 "compact templates").</summary>
    static double HomeCardHeight(string id) => id switch
    {
        "quick" => 208, "history" => 252, "focus" or "profiles" or "control" or "battery" => 164, _ => 120
    };
    /// <summary>Cards of the saved layout that don't fit the board (shown in "Add card…" as "Not on board").</summary>
    readonly List<string> _homeOverflow = new();
    // v1.9.17 (U12): the macros switch is only on the Macros card; U19: notification light added
    const string QuickStandard = "ripples,locks,openrgb,notify";
    static readonly (string Id, string Label)[] QuickAll =
    {
        ("ripples", L.T("Key ripples")), ("locks", L.T("Lock-key lights")),
        ("openrgb", L.T("OpenRGB sync")), ("battery", L.T("Battery lights")), ("notify", L.T("Notification light")),
    };
    bool _homeEdit;
    List<(string Id, string Size)> _homeCards = new();

    Pages.HomePage HP => HomePage;
    /// <summary>The board's cards (v1.24: the strip "glance" and the map are pinned above the board, not cards on it).</summary>
    Dictionary<string, Border> HomeCardMap() => new()
    {
        ["control"] = HP.CardControl, ["profiles"] = HP.CardProfiles,
        ["look"] = HP.CardLook, ["battery"] = HP.CardBattery, ["quick"] = HP.CardQuick, ["focus"] = HP.CardFocus,
        ["history"] = HP.CardHistory, ["macros"] = HP.CardMacros, ["usage"] = HP.CardUsage,
    };

    /// <summary>v1.24: the map is always on Home (pinned under the strip).</summary>
    bool HomeHasMap => true;

    /// <summary>The map's height on Home: the 264 px card less its padding, header and gap.</summary>
    double HomeMapMax() => _compact ? 150 : 194;

    static List<(string, string)> ParseCards(string? s, IEnumerable<string> known)
    {
        var list = new List<(string, string)>();
        foreach (var part in (s ?? HomeStandard).Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split(':');
            string id = kv[0].Trim(), size = kv.Length > 1 && kv[1].Trim() is "S" or "M" or "L" ? kv[1].Trim() : "M";
            if (known.Contains(id) && !list.Any(x => x.Item1 == id)) list.Add((id, size));    // "status" / "glance" / "map" are pinned now
        }
        return list;
    }

    static int SpanOf(string size) => size == "L" ? 3 : size == "M" ? 2 : 1;

    /// <summary>v1.24 (spec B §2): packs the cards like the board does (highest place first, left on a tie) with their fixed
    /// heights; returns the ids that fit in HomeBoardH, the rest go to <paramref name="overflow"/>.</summary>
    static List<(string Id, string Size)> HomeFits(IEnumerable<(string Id, string Size)> cards, List<string>? overflow = null)
    {
        var tops = new double[MasonryPanel.Columns];
        var fit = new List<(string, string)>();
        foreach (var c in cards)
        {
            int span = SpanOf(c.Size), best = -1; double bestTop = double.MaxValue;
            for (int col = 0; col + span <= MasonryPanel.Columns; col++)
            {
                double top = 0;
                for (int k = col; k < col + span; k++) top = Math.Max(top, tops[k]);
                if (top < bestTop - 0.5) { bestTop = top; best = col; }
            }
            double h = HomeCardHeight(c.Id);
            if (best < 0 || bestTop + h > HomeBoardH + 0.5) { overflow?.Add(c.Id); continue; }
            for (int k = best; k < best + span; k++) tops[k] = bestTop + h + 12;
            fit.Add(c);
        }
        return fit;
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
        {   // v1.14 (D9): once, every Home becomes the simpler standard; a saved layout is kept for "Restore old cards"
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
        // v1.24: only what fits the fixed board is shown; the rest stays saved and waits in "Add card…" (never deleted)
        _homeOverflow.Clear();
        var shown = HomeFits(_homeCards, _homeOverflow);
        for (int i = 0; i < _homeCards.Count; i++)
        {
            var (id, size) = _homeCards[i];
            if (!shown.Contains(_homeCards[i])) continue;
            int span = SpanOf(size);
            var cell = new Grid { Tag = id };
            var card = map[id];
            card.Margin = new Thickness(0);
            card.VerticalAlignment = VerticalAlignment.Top;
            card.Height = HomeCardHeight(id);
            // v1.25 (owner): in edit mode the grip (left) and the ⋯ button (right) sit over the header row - move the
            // card's title in between them so they don't cover it; back to its own margin outside edit mode
            if (card.Child is Panel cp && cp.Children.Count > 0 && cp.Children[0] is FrameworkElement hdr)
            {
                if (!_hdrMargin.ContainsKey(hdr)) _hdrMargin[hdr] = hdr.Margin;
                var m0 = _hdrMargin[hdr];
                hdr.Margin = _homeEdit ? new Thickness(m0.Left + 30, m0.Top, m0.Right + 30, m0.Bottom) : m0;
            }
            cell.Children.Add(card);
            if (_homeEdit) AddEditLayer(cell, i, size);
            MasonryPanel.SetSpan(cell, span);
            board.Children.Add(cell);
            ApplyCardSize(id, span);
        }
        HP.HomeEditBtn.Content = _homeEdit ? L.T("Done") : L.T("Edit Home");
        HP.HomeEditBtn.Style = _homeEdit ? (Style)FindResource("AccentButtonStyle") : (Style)FindResource("SecondaryButton");
        var v = _homeEdit ? Visibility.Visible : Visibility.Collapsed;
        HP.HomeAddBtn.Visibility = HP.HomeResetBtn.Visibility = HP.HomeEditHint.Visibility = v;
        HP.HomeIntroHint.Visibility = HP.HomeStyleBtn.Visibility = _homeEdit ? Visibility.Collapsed : Visibility.Visible;   // one note at a time
        HP.HomeMapTitle.Text = _homeEdit ? L.T("Edit Home") : L.T("Keyboard preview");
        HP.HomeQuickPick.Visibility = Visibility.Collapsed;      // v1.9.5: in the card's edit toolbar (the edit layer covers the card)
        HP.HomeOldBtn.Visibility = _homeEdit && _app.HomeCardsOld is not null ? Visibility.Visible : Visibility.Collapsed;
        HP.HomeAddBtn.IsEnabled = map.Keys.Any(k => !shown.Any(c => c.Id == k));
        PreviewCard.IsHitTestVisible = !_homeEdit || _page != "Home";      // spec B: the pinned map does nothing while editing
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

    readonly Dictionary<FrameworkElement, Thickness> _hdrMargin = new();   // card header margins outside edit mode

    // ---- edit mode: drag to move, right edge = width, tools -------------------------------------------------
    Grid? _dragCell;
    Point _dragStart, _dragGrab;
    bool _dragging;
    DateTime _lastSwap;
    List<(string Id, string Size)>? _dragOrder;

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

        TextBlock? label = null;          // v1.24: the width shows in the ⋯ menu (1 / 2 / 3 columns)
        // the right edge: drag sideways for 1, 2 or 3 columns
        var grip = new System.Windows.Controls.Primitives.Thumb
        {
            Width = 14, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, -7, 14), Cursor = System.Windows.Input.Cursors.SizeWE,
            ToolTip = L.T("Drag to resize the card (1, 2 or 3 columns)"),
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
            if (idx >= 0 && span != cur && !HomeFitsWith(idx, span))
            {
                if (label is not null) label.Text = L.T("Not enough room");      // spec B: a resize that would overflow is refused
                span = cur;
            }
            int own = _homeCards.FindIndex(c => c.Id == (string)cell.Tag);      // v2.0.6 (review): the list also holds cards that don't fit on the board
            if (idx >= 0 && own >= 0 && span != cur)
            {
                MasonryPanel.SetSpan(cell, span);
                _homeCards[own] = (_homeCards[own].Id, span == 3 ? "L" : span == 2 ? "M" : "S");
                ApplyCardSize(_homeCards[own].Id, span);      // v1.9.11 (user): the inside reflows while dragging, not after
                if (label is not null) label.Text = span == 3 ? L.T("3 columns") : span == 2 ? L.T("2 columns") : L.T("1 column");
            }
        };
        grip.DragCompleted += (_, _) => { SetCellShadow(cell, false); SaveHomeCards(); RebuildHomeSoon(); };
        cell.Children.Add(grip);

        // v1.24 (GPT spec B §2): a six-dot grip at the left of the card's header (drag handle, Tab stop) and a ⋯ button at
        // the right with Move earlier / Move later / 1-3 columns / Hide card (and Choose switches… on Quick Switches)
        var gripIcon = new TextBlock { Text = "", FontFamily = IconFont, FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var handle = new Button { Content = gripIcon, Width = 32, Height = 32, Padding = new Thickness(0), Style = (Style)FindResource("SubtleButton"),
                                  HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 8, 0, 0),
                                  Cursor = System.Windows.Input.Cursors.SizeAll, ToolTip = L.T("Drag to move this card") };
        System.Windows.Automation.AutomationProperties.SetName(handle, L.F($"Move {L.T(HomeCardMap()[(string)cell.Tag].Tag as string ?? "")}"));
        handle.PreviewMouseLeftButtonDown += (_, e) => { _dragCell = cell; _dragStart = e.GetPosition(HP.HomeGrid); _dragging = false; layer.CaptureMouse(); e.Handled = true; };
        handle.KeyDown += (_, e) =>
        {
            // keyboard move: arrows move the card earlier / later in the board order
            int idx = i;
            if (e.Key is System.Windows.Input.Key.Left or System.Windows.Input.Key.Up && idx > 0) { (_homeCards[idx - 1], _homeCards[idx]) = (_homeCards[idx], _homeCards[idx - 1]); }
            else if (e.Key is System.Windows.Input.Key.Right or System.Windows.Input.Key.Down && idx < _homeCards.Count - 1) { (_homeCards[idx + 1], _homeCards[idx]) = (_homeCards[idx], _homeCards[idx + 1]); }
            else return;
            e.Handled = true;
            var shown = _homeCards.Where(c => HP.HomeGrid.Children.OfType<Grid>().Any(g => (string)g.Tag == c.Id)).ToList();
            if (HomeFits(shown).Count != shown.Count) { (_homeCards[idx], _homeCards[e.Key is System.Windows.Input.Key.Left or System.Windows.Input.Key.Up ? idx - 1 : idx + 1]) = (_homeCards[e.Key is System.Windows.Input.Key.Left or System.Windows.Input.Key.Up ? idx - 1 : idx + 1], _homeCards[idx]); return; }
            string id = (string)cell.Tag;
            SaveHomeCards(); BuildHome();
            if (HP.HomeGrid.Children.OfType<Grid>().FirstOrDefault(g => (string)g.Tag == id) is { } moved)
                Dispatcher.BeginInvoke(() => moved.Children.OfType<Button>().FirstOrDefault()?.Focus(), System.Windows.Threading.DispatcherPriority.Loaded);
        };
        cell.Children.Add(handle);
        var more = new Button { Content = new TextBlock { Text = "", FontFamily = IconFont, FontSize = 14 }, Width = 32, Height = 32, Padding = new Thickness(0),
                                Style = (Style)FindResource("SubtleButton"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                                Margin = new Thickness(0, 8, 8, 0), ToolTip = L.T("Card options") };
        System.Windows.Automation.AutomationProperties.SetName(more, L.T("Card options"));
        more.Click += (_, _) =>
        {
            var m = new ContextMenu { PlacementTarget = more, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            MenuItem Item(string text, Action a, bool on = true, bool check = false)
            {
                var it = new MenuItem { Header = text, IsEnabled = on, IsCheckable = check, IsChecked = check };
                it.Click += (_, _) => { a(); SaveHomeCards(); BuildHome(); };
                m.Items.Add(it);
                return it;
            }
            Item(L.T("Move earlier"), () => (_homeCards[i - 1], _homeCards[i]) = (_homeCards[i], _homeCards[i - 1]), i > 0);
            Item(L.T("Move later"), () => (_homeCards[i + 1], _homeCards[i]) = (_homeCards[i], _homeCards[i + 1]), i < _homeCards.Count - 1);
            m.Items.Add(new Separator());
            int cur = SpanOf(size);
            foreach (var (n, word) in new[] { (1, L.T("1 column")), (2, L.T("2 columns")), (3, L.T("3 columns")) })
            {
                int span = n;
                int idxOnBoard = HP.HomeGrid.Children.IndexOf(cell);
                var it = Item(word, () => _homeCards[i] = (_homeCards[i].Id, span == 3 ? "L" : span == 2 ? "M" : "S"), n == cur || HomeFitsWith(idxOnBoard, n));
                it.IsCheckable = true; it.IsChecked = n == cur;
            }
            m.Items.Add(new Separator());
            Item(L.T("Hide card"), () => _homeCards.RemoveAt(i));
            if (cell.Tag as string == "quick")
            {
                var pick = new MenuItem { Header = L.T("Choose switches…") };
                pick.Click += (s2, e2) => HomeQuickPick_Click(s2, e2);
                m.Items.Add(pick);
            }
            m.IsOpen = true;
        };
        cell.Children.Add(more);
    }

    /// <summary>v1.24: would the board still fit with card <paramref name="idx"/> (in board order) <paramref name="span"/> wide?</summary>
    bool HomeFitsWith(int idx, int span)
    {
        var shown = HP.HomeGrid.Children.OfType<Grid>().Select(g => (string)g.Tag).ToList();
        var list = _homeCards.Where(c => shown.Contains(c.Id)).ToList();
        if (idx < 0 || idx >= list.Count) return true;
        list[idx] = (list[idx].Id, span == 3 ? "L" : span == 2 ? "M" : "S");
        return HomeFits(list).Count == list.Count;
    }

    /// <summary>v1.9.11: everything inside a card that depends on its width (1, 2 or 3 columns). Called when the board is
    /// built AND while the right edge is dragged, so the card's content reflows live.</summary>
    void ApplyCardSize(string id, int span)
    {
        switch (id)
        {
            // v1.24: fixed heights - a wider card spreads its rows, it never gets taller
            case "history": DrawHomeHistory(); break;
            case "control": HP.HomeCtlGrid.Columns = span == 1 ? 1 : 2; break;
            case "quick":
                HP.HomeQuickList.Columns = span;
                foreach (FrameworkElement row in HP.HomeQuickList.Children) row.Margin = new Thickness(0, 0, span > 1 ? 28 : 0, 0);
                break;
        }
    }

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
            _dragOrder = _homeCards.ToList();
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
            int a = _homeCards.FindIndex(c => c.Id == (string)cell.Tag), b = _homeCards.FindIndex(c => c.Id == (board.Children[j] as Grid)?.Tag as string);
            if (a < 0 || b < 0) break;
            var item = _homeCards[a];
            _homeCards.RemoveAt(a); _homeCards.Insert(b, item);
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
        // v1.24 (spec B §2): a move that would push a card off the fixed board is undone
        var shownIds = HP.HomeGrid.Children.OfType<Grid>().Select(g => (string)g.Tag).ToList();
        var shown = _homeCards.Where(c => shownIds.Contains(c.Id)).ToList();
        if (HomeFits(shown).Count != shown.Count && _dragOrder is not null)
        {
            _homeCards = _dragOrder; _dragOrder = null;
            HP.HomeGrid.Pinned = null; cell.RenderTransform = null;
            BuildHome(); Dialog.Info(this, L.T("Edit Home"), L.T("No room on Home. Move or hide a card first."));
            return;
        }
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
        OfferUndo(L.T("Home now shows the default cards"), () => { _homeCards = oldCards; _app.QuickSwitches = oldQuick; SaveHomeCards(); });   // v1.9.17 (F19)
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
        var onBoard = HP.HomeGrid.Children.OfType<Grid>().Select(g => (string)g.Tag).ToList();
        foreach (var (id, card) in HomeCardMap().Where(kv => !onBoard.Contains(kv.Key)))
        {
            string cid = id;
            bool waiting = _homeOverflow.Contains(id);
            var it = new MenuItem { Header = L.T(card.Tag as string ?? id) + (waiting ? L.T(" · Not on Home") : "") };
            it.Click += (_, _) =>
            {
                // spec B: a card is only added when it fits; nothing else is pushed off the board
                var trial = _homeCards.Where(c => c.Id != cid && onBoard.Contains(c.Id)).ToList();
                trial.Add((cid, "S"));
                if (HomeFits(trial).Count != trial.Count) { Dialog.Info(this, L.T("Edit Home"), L.T("No room on Home. Move or hide a card first.")); return; }
                _homeCards.RemoveAll(c => c.Id == cid);
                int at = _homeCards.FindLastIndex(c => onBoard.Contains(c.Id));
                _homeCards.Insert(at + 1, (cid, "S"));
                SaveHomeCards(); BuildHome();
            };
            menu.Items.Add(it);
        }
        menu.IsOpen = true;
    }

    internal void HomeEditLook_Click(object sender, RoutedEventArgs e) => ProfileEditLook_Click(sender, e);
    internal void HomeDevice_Click(object sender, RoutedEventArgs e) => Select("Device");
    internal void HomeProfiles_Click(object sender, RoutedEventArgs e) => Select("Profiles", "Profiles");
    /// <summary>v1.23: an At a Glance item whose Tag is "Page|Tab" opens that page (and tab).</summary>
    internal void HomeGo_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string t) return;
        var p = t.Split('|');
        Select(p[0], p.Length > 1 && p[1].Length > 0 ? p[1] : null);
    }

    internal void HomeQuickPick_Click(object sender, RoutedEventArgs e)
    {
        var cur = QuickIds();
        var pick = Dialog.Pick(this, L.T("Quick Switches"), L.T("Choose which switches appear on the card."), QuickAll.Select(q => q.Label).ToArray(), L.T("Show these switches"),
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
            "onboard" => L.T("Stored lighting"),
            _ => TrayEffects.FirstOrDefault(t => t.Item1 == eff).Item2 ?? eff
        };
        HP.HomeLookFx.Text = fxName;
        // v1.25 (owner): every colour the preset uses, one dot each (same colour once); the tooltip says where it's used
        var dots = new List<(string Hex, List<string> Roles)>();
        void Add(string? h, string role)
        {
            string x = (h ?? "").Trim().TrimStart('#').ToUpperInvariant();
            if (!ColorPickerWindow.TryHex(x, out _)) return;
            var d = dots.FirstOrDefault(t => t.Hex == x);
            if (d.Hex is null) dots.Add((x, new List<string> { role })); else if (!d.Roles.Contains(role)) d.Roles.Add(role);
        }
        if (bas == "static") Add(Hex(look.Get("keyboard", "base_color"), "0040FF"), L.T("Solid colour"));
        else if (bas == "effect")
        {
            bool allHues = Fx.TryGetValue(eff, out var fxi) && fxi.All && (look.Get("effect", "all_colours") ?? "true") != "false";
            if (!allHues)
            {
                var cols = (look.Get("effect", "colors") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(MaxColours).ToList();
                if (cols.Count == 0) { cols.Add(Hex(look.Get("effect", "color1"), "009BFF")); if (!SingleColour(eff)) cols.Add(Hex(look.Get("effect", "color2"), "FF008C")); }
                foreach (var c in cols) Add(c, L.T("Colours"));
            }
            if (fxi?.Bg is not null) Add(look.Get("effect", "background") is { Length: 6 } bg ? bg : eff == "rain" ? "000000" : Hex(look.Get("effect", "color2"), "FF008C"), L.T("Background"));
        }
        if (bas != "off")
        {
            foreach (var kv in look.Entries("fixed")) Add(kv.Value, L.T("Key Colours"));
            if ((look.Get("ripple", "mode") ?? "off") == "color") Add(look.Get("ripple", "color"), L.T("Key ripples"));
            if ((look.Get("locks", "on") ?? "true") == "true") Add(look.Get("locks", "color"), L.T("Lock-key lights"));
        }
        HP.HomeLookDots.Children.Clear();
        const int MaxDots = 8;                                                  // v2.0.1: one line next to the name
        foreach (var (hex, roles) in dots.Take(MaxDots))
            HP.HomeLookDots.Children.Add(new Border
            {
                Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 5, 0), Background = Sw(hex),
                BorderThickness = new Thickness(1), BorderBrush = (Brush)FindResource("LineBrush"),   // a black or near-black dot stays visible
                ToolTip = string.Join(" · ", roles) + " · #" + hex,
            });
        if (dots.Count > MaxDots)
            HP.HomeLookDots.Children.Add(new TextBlock
            {
                Text = $"+{dots.Count - MaxDots}", FontSize = 12, VerticalAlignment = VerticalAlignment.Center,
                Foreground = (Brush)FindResource("MutedBrush"),
                ToolTip = string.Join(Environment.NewLine, dots.Skip(MaxDots).Select(d => string.Join(" · ", d.Roles) + " · #" + d.Hex)),
            });
        HP.HomeLookDots.Visibility = dots.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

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
        // v2.0.6 (review): the rows stay as long as the same switches are shown: every status (each few seconds on the
        // dongle) built them anew, which took the keyboard focus away and could swallow a click
        var ids = QuickIds().Where(i => QuickAll.Any(q => q.Id == i) && (i != "notify" || ExtraOn("notify"))).ToList();
        string shownIds = string.Join(",", ids);
        bool keep = ids.Count > 0 && list.Tag as string == shownIds && list.Children.Count == ids.Count;
        if (!keep) { list.Children.Clear(); list.Tag = shownIds; }
        _ini.Load();
        foreach (var id in ids)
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
                "ripples" => !on ? L.T("Off") : (look.Get("ripple", "mode") ?? "auto") == "color" ? L.T("Ring on each keypress, your colour") : L.T("Ring on each keypress, contrasting colour"),
                "locks" => on ? L.T("Lights up when Caps Lock, Num Lock or Scroll Lock is on") : L.T("Off"),
                "openrgb" => on ? (_last is { Sync: true } ? L.T("On · receiving colours from OpenRGB") : L.T("On · waiting for OpenRGB")) : L.T("Off · showing your ") + (bas == "static" ? L.T("solid colour") : L.T("effect")),
                "notify" => on ? L.T("The logo lights up for apps you picked") : L.T("Off"),
                _ => on ? L.T("Light bars show the battery level") : L.T("Light bars match the keyboard lighting"),
            };
            if (keep && list.Children[ids.IndexOf(id)] is DockPanel old && old.Children.OfType<CheckBox>().FirstOrDefault() is { } sw)
            {
                if (sw.IsChecked != on) { _quickShowing = true; sw.IsChecked = on; _quickShowing = false; }
                old.ToolTip = status;
                continue;
            }
            var t = new CheckBox { IsChecked = on, VerticalAlignment = VerticalAlignment.Center, Style = (Style)FindResource("Switch") };
            System.Windows.Automation.AutomationProperties.SetName(t, label);
            string qid = id;
            // v2.0.6: Checked / Unchecked, not Click: a screen reader toggles the box without a Click
            t.Checked += (_, _) => { if (!_quickShowing) QuickToggle(qid, true); };
            t.Unchecked += (_, _) => { if (!_quickShowing) QuickToggle(qid, false); };
            // v1.24 (spec B §2): one 28 px line per switch, what it does now in its tooltip
            var row = new DockPanel { Height = 29, LastChildFill = true, ToolTip = status, Background = Brushes.Transparent };
            DockPanel.SetDock(t, Dock.Right);
            t.MinHeight = 28;
            row.Children.Add(t);
            row.Children.Add(new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
            list.Children.Add(row);
        }
        UpdateHomeMacros();
        UpdateHomeHistory();
        if (list.Children.Count == 0) list.Children.Add(new TextBlock { Text = L.T("Choose switches to show here."), Style = TryFindResource("Hint") as Style });
        var qc = _homeCards.FirstOrDefault(c => c.Id == "quick");
        if (qc.Id is not null) ApplyCardSize("quick", qc.Size == "L" ? 3 : qc.Size == "M" ? 2 : 1);
    }

    bool _quickShowing;               // the switch is only shown as it is now, nobody clicked it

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
            case "openrgb": SetSync(on); break;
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
        if (s is null || !s.Reachable) { HP.GlConn.Text = NotRunningText; HP.GlConnIcon.Text = ""; HP.GlConnSig.Visibility = Visibility.Collapsed; sub.Inlines.Clear(); sub.Text = ""; }
        else
        {
            // v1.25 (GPT plan, owner OK): icon + word + Good/Fair/Weak pill; asleep / off / linking replace the word
            string away = s.Connected ? BatteryMath.LinkAsleep(s) : "";
            HP.GlConn.Text = !s.Connected ? L.T("Not connected") : away.Length > 0 ? Cap(away) : s.Usb == "wired" ? L.T("Cable") : s.Usb == "dongle" ? L.T("Wireless") : L.T("Connected");
            HP.GlConnIcon.Text = !s.Connected ? "" : s.Usb == "wired" ? "" : s.Usb == "dongle" ? "" : "";
            // v1.25 (owner): the signal pill + answer time next to "Wireless", in their own TextBlock (inline pills in the
            // trimmed value text measured wrong after a replug: "Wirele…" under the pill)
            HP.GlConnSig.Inlines.Clear();
            if (AppendPill(HP.GlConnSig, s)) { HP.GlConnSig.Visibility = Visibility.Visible; }
            else { HP.GlConnSig.Inlines.Clear(); HP.GlConnSig.ToolTip = null; HP.GlConnSig.Visibility = Visibility.Collapsed; }
            if (HasSignal(s)) SetSignal(sub, s, false);       // the dongle's signal pill + answer time, as on the Keyboard card
            else { sub.Inlines.Clear(); sub.Text = !s.Connected ? L.T("Plug in the cable or turn on the keyboard") : ConnWords(s); }
        }
        HP.GlConnBtn.ToolTip = s is { Reachable: true } ? ConnWords(s) + " · " + L.T("Open Device") + (HasSignal(s) ? Environment.NewLine + Environment.NewLine + BatteryMath.LinkDetail(s) : "") : L.T("Open Device");   // v1.25: the rating details on the whole readout (the pill alone was too small a target)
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
