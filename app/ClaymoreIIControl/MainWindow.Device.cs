using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>Device › Overview (v1.8, user mockup 2B): battery and power on one tab. "On the keyboard" shows the keyboard logo
/// and the 4 battery bars drawn exactly as on the map (BuildLogoAndBars with live = false: same shapes, sharing the real
/// map's light brushes, so the colours are live while the frame timer runs — see UpdateTimers).</summary>
public partial class MainWindow
{
    bool OnDeviceOverview => _page == "Device" && OnTab("Overview");

    /// <summary>Redraws the logo + bars copy; called after every map rebuild (the brushes are new then).</summary>
    void BuildBatteryMini()
    {
        if (DevicePage?.BatMiniHost is not { } host) return;
        var c = new Canvas { Width = 400, Height = 60, IsHitTestVisible = false };
        BuildLogoAndBars(c, "right", false);
        // v1.24 owner: clearer edges in this small copy - the map's logo / bar edge (BarEdge), thicker because the copy is
        // drawn at about half size
        foreach (var b in c.Children.OfType<Border>())
            if (b.Tag is string t && t.StartsWith("Bar")) b.BorderThickness = new Thickness(2.5);
        // centred on what is drawn: the canvas is cut to the bounds of the logo + bars (skewed bars included)
        c.Measure(new Size(c.Width, c.Height)); c.Arrange(new Rect(0, 0, c.Width, c.Height));
        var r = VisualTreeHelper.GetDescendantBounds(c);
        if (r.IsEmpty) return;
        r.Inflate(4, 4);
        c.RenderTransform = new TranslateTransform(-r.X, -r.Y);
        var frame = new Canvas { Width = r.Width, Height = r.Height, ClipToBounds = true, IsHitTestVisible = false };
        frame.Children.Add(c);
        host.Child = new Viewbox { Child = frame, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }

    /// <summary>The two "how the battery is shown" lines, in words.</summary>
    void UpdateBatteryShows()
    {
        if (DevicePage is null) return;
        string ind = Get("battery", "indicator", "default") ?? "default";
        DevicePage.BatShowsBars.Text = ind switch
        {
            "battery" => L.T("The battery level."),
            "lighting" => L.T("Follow the lighting."),
            "levels" => L.T("Level in your colours."),
            "lighting_levels" => L.T("Lit bars = charge."),
            "off" => L.T("Off (dark)."),
            _ => L.T("The keyboard's own."),
        };
        string g = Get("battery", "gauge", "low") ?? "low";
        DevicePage.BatShowsKeys.Text = g switch
        {
            "off" => "Nothing.",
            "always" => L.T("F1–F10 always show the level."),
            _ => L.F($"Esc pulses red below {Get("battery", "low", "20")}%."),
        };
    }

    internal void BatteryLights_Click(object sender, RoutedEventArgs e) => Select("Lighting", "BatteryLights");

    // ---- v1.9.11 re-pair the dongle (docs/protocol.md "Dongle pairing"; the bridge runs it, PAIR START / PAIR GET) ----
    internal async void RepairDongle_Click(object sender, RoutedEventArgs e)
    {
        var s = _last;
        if (s is null || !s.Connected) { Dialog.Info(this, L.T("Re-Pair Dongle"), L.T("The keyboard isn't connected. Plug in the USB cable and the dongle, then try again.")); return; }
        if (s.Usb != "wired" || !s.DonglePresent)
        {
            Dialog.Info(this, L.T("Re-Pair Dongle"), L.T("Plug in the USB cable AND the dongle at the same time (the app must show “Wired · dongle on standby”), then try again."));
            return;
        }
        if (!Dialog.Confirm(this, L.T("Re-pair the keyboard with its dongle?"),
                L.T("Use this when the keyboard no longer links over the 2.4 GHz dongle.\n\n") +
                L.T("The old pairing is cleared and a new one is written into the keyboard and the dongle (about 3 seconds). ") +
                L.T("Don't unplug anything meanwhile.\n\nIf it fails, the keyboard still works on the cable, and ASUS's Pairing Tool can pair them again."),
                L.T("Re-pair"), danger: true)) return;
        string? r = await _bridge.CommandAsync("PAIR START");
        if (r != "PAIR started") { Dialog.Info(this, L.T("Re-Pair Dongle"), L.T("Couldn't start: ") + (r ?? L.T("no answer from the background helper")).Replace("PAIR error=", "").Replace('_', ' ')); return; }
        StatusText.Text = L.T("Pairing the dongle…");
        string state = "running";
        for (int i = 0; i < 40 && state == "running"; i++)
        {
            await System.Threading.Tasks.Task.Delay(250);
            var g = await _bridge.CommandAsync("PAIR GET");
            if (g is not null && g.StartsWith("PAIR state=")) state = g["PAIR state=".Length..];
        }
        StatusText.Text = "";
        if (state == "done")
            Dialog.Info(this, L.T("Re-Pair Dongle"), L.T("Pairing completed. Unplug the USB cable: the keyboard should now link over the dongle (press a key if it sleeps)."));
        else
            Dialog.Info(this, L.T("Re-Pair Dongle"), L.T("Pairing didn't finish: ") + state.Replace("error:", "").Replace("cleared_", "").Replace('_', ' ') +
                (state.Contains("cleared_") ? L.T("\n\nThe old pairing was already cleared. Try again, or use ASUS's Pairing Tool.") : L.T("\n\nNothing was changed.")));
    }
}
