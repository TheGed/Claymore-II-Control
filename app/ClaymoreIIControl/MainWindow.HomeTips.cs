using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ClaymoreIIControl;

/// <summary>v1.9.17 (review U20): three small tips in Home's top row (in place of the page note) after the first
/// start - where to pick a colour, how to give a key a job, where the battery lights are. A click opens the place,
/// ✕ closes the tip for good (<see cref="Services.AppSettings.HomeTipsHidden"/>); hidden while Home is edited.</summary>
public partial class MainWindow
{
    static readonly (string Id, string Title, string Text, string Page, string? Tab)[] HomeTipList =
    {
        ("colour", L.T("Pick a colour"), L.T("Lighting › Effects: choose an effect, set a solid colour or sync with OpenRGB."), "Lighting", "Looks"),
        ("keys", L.T("Give a key a job"), L.T("Click a key in the preview or open Macros & Wheel to assign a macro or shortcut, or set a key to open an app."), "Macros", "Keys"),
        ("battery", L.T("Battery lights"), L.T("Lighting › Battery: choose how the light bars and keys show the battery level."), "Lighting", "BatteryLights"),
        // v2.0.0 (owner: the panic key was nowhere to be found in the app)
        ("panic", L.T("Stuck key?"), L.T("Hold Pause for 3 seconds to turn macros and key assignments off. Hold it again to turn them back on."), "Macros", "Keys"),
    };

    void BuildHomeTips()
    {
        var host = HP.HomeTips;
        host.Children.Clear();
        var left = HomeTipList.Where(t => !_app.HomeTipsHidden.Contains(t.Id)).ToList();
        bool show = left.Count > 0 && !_homeEdit;
        host.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        // v2.0.1: the tips live in Home's top line (was the footer); the preview's instruction stays in its header
        foreach (var tip in left)
        {
            var title = new TextBlock { Text = L.T("Tip: ") + tip.Title + "  ›", VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = tip.Text };
            title.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            string page = tip.Page; string? tab = tip.Tab;
            title.MouseLeftButtonUp += (_, e) => { e.Handled = true; Select(page, tab); };
            System.Windows.Automation.AutomationProperties.SetName(title, L.T("Tip: ") + tip.Title);
            var close = new Button
            {
                Content = "✕", FontSize = 10, Padding = new Thickness(5, 0, 5, 0), MinWidth = 0, MinHeight = 0, Margin = new Thickness(6, 0, 0, 0),
                ToolTip = L.T("Don't show this tip again"), Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Center,
            };
            System.Windows.Automation.AutomationProperties.SetName(close, L.T("Close the tip ") + tip.Title);
            string id = tip.Id;
            close.Click += (_, _) => { _app.HomeTipsHidden.Add(id); _app.Save(); BuildHomeTips(); };
            var box = new Border
            {
                Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { title, close } },
                CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 4, 4, 4), Margin = new Thickness(0, 0, 8, 0), BorderThickness = new Thickness(1),
            };
            box.SetResourceReference(Border.BackgroundProperty, "Surf2Brush");
            box.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            host.Children.Add(box);
        }
    }
}
