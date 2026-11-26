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
            "lighting_levels" => "Lit bars = charge.",
            "off" => "Off (dark).",
            _ => "The keyboard's own.",
        };
        string g = Get("battery", "gauge", "low") ?? "low";
        DevicePage.BatShowsKeys.Text = g switch
        {
            "off" => "Nothing.",
            "always" => "F1–F10 always show the level.",
            _ => $"Esc pulses red below {Get("battery", "low", "20")}%.",
        };
    }

    internal void BatteryLights_Click(object sender, RoutedEventArgs e) => Select("Lighting", "BatteryLights");

    // ---- v1.9.11 re-pair the dongle (docs/protocol.md "Dongle pairing"; the bridge runs it, PAIR START / PAIR GET) ----
    internal async void RepairDongle_Click(object sender, RoutedEventArgs e)
    {
        var s = _last;
        if (s is null || !s.Connected) { Dialog.Info(this, "Re-Pair Dongle", "The keyboard isn't connected. Plug in the USB cable and the dongle, then try again."); return; }
        if (s.Usb != "wired" || !s.DonglePresent)
        {
            Dialog.Info(this, "Re-Pair Dongle", "Plug in the USB cable AND the dongle at the same time (the app must show “Wired · dongle on standby”), then try again.");
            return;
        }
        if (!Dialog.Confirm(this, "Re-pair the keyboard with its dongle?",
                "Use this when the keyboard no longer links over the 2.4 GHz dongle.\n\n" +
                "The old pairing is cleared and a new one is written into the keyboard and the dongle (about 3 seconds). " +
                "Don't unplug anything meanwhile.\n\nIf it fails, the keyboard still works on the cable, and ASUS's Pairing Tool can pair them again.",
                "Re-pair", danger: true)) return;
        string? r = await _bridge.CommandAsync("PAIR START");
        if (r != "PAIR started") { Dialog.Info(this, "Re-Pair Dongle", "Couldn't start: " + (r ?? "no answer from the bridge").Replace("PAIR error=", "").Replace('_', ' ')); return; }
        StatusText.Text = "Pairing the dongle…";
        string state = "running";
        for (int i = 0; i < 40 && state == "running"; i++)
        {
            await System.Threading.Tasks.Task.Delay(250);
            var g = await _bridge.CommandAsync("PAIR GET");
            if (g is not null && g.StartsWith("PAIR state=")) state = g["PAIR state=".Length..];
        }
        StatusText.Text = "";
        if (state == "done")
            Dialog.Info(this, "Re-Pair Dongle", "Pairing completed. Unplug the USB cable: the keyboard should now link over the dongle (press a key if it sleeps).");
        else
            Dialog.Info(this, "Re-Pair Dongle", "Pairing didn't finish: " + state.Replace("error:", "").Replace("cleared_", "").Replace('_', ' ') +
                (state.Contains("cleared_") ? "\n\nThe old pairing was already cleared. Try again, or use ASUS's Pairing Tool." : "\n\nNothing was changed."));
    }
}
