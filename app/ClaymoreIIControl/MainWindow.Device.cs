using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ClaymoreIIControl;

/// <summary>Device › Overview (v1.8, user mockup 2B): battery and power on one tab. "On the keyboard" shows the ROG logo
/// and the 4 battery bars drawn exactly as on the map (BuildLogoAndBars with live = false: same shapes, sharing the real
/// map's light brushes, so the colours are live while the frame timer runs — see UpdateTimers).</summary>
public partial class MainWindow
{
    bool OnDeviceOverview => _page == "Device" && OnTab("Overview");

    /// <summary>Redraws the logo + bars copy; called after every map rebuild (the brushes are new then).</summary>
    void BuildBatteryMini()
    {
        if (DevicePage?.BatMiniHost is not { } host) return;
        var c = new Canvas { Width = 146, Height = 40, RenderTransform = new TranslateTransform(-18, 0),   // the logo starts 20 px in
 IsHitTestVisible = false };
        BuildLogoAndBars(c, "right", false);
        host.Child = new Viewbox { Height = 46, Child = c };
    }

    /// <summary>The two "how the battery is shown" lines, in words.</summary>
    void UpdateBatteryShows()
    {
        if (DevicePage is null) return;
        string ind = Get("battery", "indicator", "default") ?? "default";
        DevicePage.BatShowsBars.Text = ind switch
        {
            "battery" => "The battery level.",
            "lighting" => "Follow the lighting.",
            "levels" => "Level in your colours.",
            "lighting_levels" => "Follows the lighting, lit bars = charge.",
            "off" => "Off (dark).",
            _ => "The keyboard's own.",
        };
        string g = Get("battery", "gauge", "low") ?? "low";
        DevicePage.BatShowsKeys.Text = g switch
        {
            "off" => "Nothing.",
            "always" => "F1–F10 always show the level.",
            _ => $"Esc pulses red below {Get("battery", "low", "20")} %.",
        };
    }

    internal void BatteryLights_Click(object sender, RoutedEventArgs e) => Select("Lighting", "BatteryLights");
}
