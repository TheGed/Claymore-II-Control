using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace ClaymoreIIControl;

/// <summary>Settings › Appearance › Keyboard skin (user mockup, 2026-11-13): a row of skin names (segmented buttons)
/// over the app's real keyboard map, moved into the card while Settings is open (see PlaceMap). Clicking a name
/// switches the skin at once (the map on every page). Tried first and dropped: screenshots (layouts and languages
/// differ), five live copies (laggy), one copy (no live lighting on Settings, dark after a skin change).</summary>
public partial class MainWindow
{
    static readonly (string Tag, string Name)[] KeyStyles =
        { ("3d", "3D"), ("neon", L.T("Switchyard")), ("glass", L.T("Porcelain")), ("ink", L.T("Key Atlas")), ("minimal", L.T("Signal Mosaic")) };   // v1.23: new looks (GPT design, owner), saved tags kept

    readonly Dictionary<string, RadioButton> _skinButtons = new();

    void BuildKeySkinList()
    {
        KeySkinList.Children.Clear();
        _skinButtons.Clear();
        foreach (var (tag, name) in KeyStyles)
        {
            var rb = new RadioButton
            {
                GroupName = "keyskin", Tag = tag, Content = name, IsChecked = KeyStyle == tag, Cursor = Cursors.Hand,
                Style = (Style)FindResource("ChipRadio"),           // v1.24 (spec A §3.17): one segmented group
            };
            System.Windows.Automation.AutomationProperties.SetName(rb, L.T("Keyboard skin ") + name);
            rb.Checked += (_, _) =>
            {
                if (KeyStyle == tag && _app.KeyStyle == tag) return;
                _app.KeyStyle = tag; _app.Save();
                var colours = _keys.ToDictionary(k => k.Key, k => k.Value.brush.Color);   // no dark flash until the next frame
                BuildKeys(_side.Length > 0 ? _side : LastSide);
                foreach (var (i, c) in colours) if (_keys.TryGetValue(i, out var k)) k.brush.Color = c;
                RefreshLightParts();
            };
            KeySkinList.Children.Add(rb);
            _skinButtons[tag] = rb;
        }
        Seg.Apply(KeySkinList);
    }

    static ControlTemplate? _segment;
    /// <summary>One segment: plain text; the picked one is an accent pill with AccentInk text.</summary>
    static ControlTemplate SegmentTemplate()
    {
        if (_segment is not null) return _segment;
        var bd = new FrameworkElementFactory(typeof(Border), "Bd");
        bd.SetValue(Border.PaddingProperty, new Thickness(14, 5, 14, 6));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        bd.SetValue(Border.MarginProperty, new Thickness(1, 0, 1, 0));
        bd.SetResourceReference(TextElement.ForegroundProperty, "TextBrush");
        bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var t = new ControlTemplate(typeof(RadioButton)) { VisualTree = bd };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("SurfBrush"), "Bd"));
        t.Triggers.Add(hover);
        var on = new Trigger { Property = RadioButton.IsCheckedProperty, Value = true };
        on.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("AccentBrush"), "Bd"));
        on.Setters.Add(new Setter(TextElement.ForegroundProperty, new DynamicResourceExtension("AccentInkBrush"), "Bd"));
        on.Setters.Add(new Setter(TextElement.FontWeightProperty, FontWeights.Bold, "Bd"));
        t.Triggers.Add(on);
        return _segment = t;
    }

    /// <summary>Called after the real map was rebuilt: keeps the picked skin name in step.</summary>
    void KeySkinsChanged()
    {
        foreach (var (tag, rb) in _skinButtons) rb.IsChecked = KeyStyle == tag;
    }

    Panel? _mapHome;
    int _mapIndex;
    Thickness _mapMargin;

    /// <summary>On Settings the app's one keyboard map (PreviewCard) moves into Appearance › Keyboard skin, so the skin
    /// picker shows the real map with its live lighting (the frame timer runs while the map is visible) at no extra
    /// cost. There it can't be clicked. Leaving Settings puts it back above the pages.</summary>
    readonly Dictionary<TabItem, Border> _tabMapHosts = new();

    /// <summary>v1.9.4 (tabs A): each Lighting / Keys tab gets an empty slot above its content; PlaceMap puts the one
    /// map into the open tab's slot, so the tabs stay right under the page title on every page.</summary>
    void InitTabMapHosts()
    {
        foreach (var tabs in new[] { LightingTabs, KeysTabs })
            foreach (TabItem t in tabs.Items)
            {
                if (t.Content is not UIElement old) continue;
                t.Content = null;
                var host = new Border { Margin = new Thickness(0, 12, 0, 0) };
                if (old is FrameworkElement fe && fe.Margin.Top >= 12) fe.Margin = new Thickness(fe.Margin.Left, 0, fe.Margin.Right, fe.Margin.Bottom);
                var dp = new DockPanel();
                DockPanel.SetDock(host, Dock.Top);
                dp.Children.Add(host); dp.Children.Add(old);
                t.Content = dp;
                _tabMapHosts[t] = host;
            }
    }

    void PlaceMap()
    {
        // v1.9.3: on Home the map sits in its own Home card (HomePage.CardMap) when that card is shown
        // v1.9.4 (user picked tabs A): on Lighting and Keys the map sits under the tabs, at the top of the open tab
        // v1.24: on Home the map sits bare in the pinned preview card (that card has the bed colour and the header)
        bool home = _page == "Home";
        PreviewCard.BorderThickness = new Thickness(home ? 0 : 1);
        PreviewCard.Padding = new Thickness(home ? 0 : 15);
        if (home) PreviewCard.Background = Brushes.Transparent; else PreviewCard.SetResourceReference(Border.BackgroundProperty, "MapBedBrush");
        MapLookBtn.Visibility = home || _page == "Settings" ? Visibility.Collapsed : Visibility.Visible;
        Border? host = _page == "Settings" ? KeySkinHost : home ? HP.CardMapHost
            : _page is "Lighting" or "Macros" && TabsOf(_page)?.SelectedItem is TabItem ti && _tabMapHosts.TryGetValue(ti, out var th) ? th : null;
        if (host is not null)
        {
            if (PreviewCard.Parent == host) return;
            if (PreviewCard.Parent is Border old && old != host) old.Child = null;
            if (PreviewCard.Parent is Panel p)
            {
                _mapHome = p; _mapIndex = p.Children.IndexOf(PreviewCard); _mapMargin = PreviewCard.Margin;
                p.Children.Remove(PreviewCard);
            }
            else if (PreviewCard.Parent is Border b) b.Child = null;
            PreviewCard.Margin = _tabMapHosts.ContainsValue(host) ? _mapMargin : new Thickness(0);
            PreviewCard.IsHitTestVisible = host != KeySkinHost;
            host.Child = PreviewCard;
            if (host == KeySkinHost) KeySkinsChanged();
        }
        else if (PreviewCard.Parent is Border b && _mapHome is not null)
        {
            b.Child = null;
            PreviewCard.Margin = _mapMargin;
            PreviewCard.IsHitTestVisible = true;
            _mapHome.Children.Insert(Math.Min(_mapIndex, _mapHome.Children.Count), PreviewCard);
        }
    }

    void MapLook_Click(object sender, RoutedEventArgs e) => Select("Settings", "Appearance");

    internal void GoLighting_Click(object sender, RoutedEventArgs e) => Select("Lighting");
}
