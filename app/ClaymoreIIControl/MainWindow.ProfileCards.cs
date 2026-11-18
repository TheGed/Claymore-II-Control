using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.2 Profiles page (user picked mockup 4): the six profiles as cards in a 3 x 2 grid, each with its
/// preset, macro set, wheel mode and how many app rules use it. The active one is outlined; a click switches to it
/// (keyboard, lighting and macros follow, as with the header buttons). Editing stays in the card below.</summary>
public partial class MainWindow
{
    static string WheelName(string? mode) => mode switch
    {
        "scroll" => "Scroll", "hscroll" => "Scroll sideways", "zoom" => "Zoom", "brightness" => "Brightness",
        "macros" => "Shortcuts", _ => "Volume"
    };

    void BuildProfileCards()
    {
        var host = ProfilesPage?.ProfileCards;
        if (host is null) return;
        host.Children.Clear();
        List<AppRule> rules;
        try { rules = AppRuleStore.List(); } catch { rules = new(); }
        var accent = (Brush)FindResource("AccentBrush");
        for (int n = 1; n <= SlotStore.Count; n++)
        {
            int slot = n;
            bool active = n == _slot;
            var ini = new IniFile(SlotStore.FileOf(n));
            int apps = rules.Count(r => r.Slot == n);
            var muted = new Style(typeof(TextBlock), (Style)FindResource("Hint")) { Setters = { new Setter(TextBlock.MarginProperty, new Thickness(0, 1, 0, 0)), new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis), new Setter(TextBlock.TextWrappingProperty, TextWrapping.NoWrap) } };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            if (active)
            {
                var chip = new Border
                {
                    Background = accent, CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 1, 7, 2), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = "Active", FontSize = 11, Foreground = Brushes.White }
                };
                DockPanel.SetDock(chip, Dock.Right);
                head.Children.Add(chip);
            }
            head.Children.Add(new TextBlock { Text = SlotStore.Label(n), FontSize = 15, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            var body = new StackPanel();
            body.Children.Add(head);
            body.Children.Add(new TextBlock { Style = muted, Text = "Preset: " + (LookStore.LookOf(n) ?? "—") });
            body.Children.Add(new TextBlock { Style = muted, Text = "Macros: " + SlotStore.MacroSet(n) + " · Wheel: " + WheelName(ini.Get("wheel", "mode")) });
            body.Children.Add(new TextBlock { Style = muted, Text = apps == 0 ? "No app rules" : apps == 1 ? "Used by 1 app rule" : $"Used by {apps} app rules" });
            var card = new Border
            {
                Style = (Style)FindResource("Card"), Margin = new Thickness(6, 0, 6, 12), Child = body, Cursor = active ? Cursors.Arrow : Cursors.Hand,
                BorderThickness = new Thickness(active ? 2 : 1), Padding = new Thickness(active ? 15 : 16),
                ToolTip = active ? "The active profile" : "Switch to this profile (the keyboard switches too)"
            };
            if (active) card.BorderBrush = accent;
            System.Windows.Automation.AutomationProperties.SetName(card, "Profile card " + n);
            card.MouseLeftButtonUp += async (_, _) =>
            {
                if (slot == _slot) return;
                await SelectProfile(slot);
                LoadProfiles();                  // the edit card's profile box; also rebuilds these cards
            };
            host.Children.Add(card);
        }
    }
}
