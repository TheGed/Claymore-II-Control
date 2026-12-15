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
            "off" => L.T("Nothing"),
            "always" => L.T("F1–F10 always show the level."),
            _ => L.F($"Esc pulses red below {Get("battery", "low", "20")}%."),
        };
    }

    internal void BatteryLights_Click(object sender, RoutedEventArgs e) => Select("Lighting", "BatteryLights");

    // ---- v1.9.11 re-pair the dongle (docs/protocol.md "Dongle pairing"; the bridge runs it, PAIR START / PAIR GET) ----
    internal async void RepairDongle_Click(object sender, RoutedEventArgs e)
    {
        var s = _last;
        if (s is null || !s.Connected) { Dialog.Info(this, L.T("Pair dongle again"), L.T("The keyboard isn't connected. Plug in the USB cable and the dongle, then try again.")); return; }
        if (s.Usb != "wired" || !s.DonglePresent)
        {
            Dialog.Info(this, L.T("Pair dongle again"), L.T("Plug in both the USB cable and the dongle. When the app shows “Wired · dongle on standby”, try again."));
            return;
        }
        // v1.24.2 (owner, 2026-12-06): check first. The third "lost pairing" was not lost at all: both sides still held the
        // same pairing data and the link was only stuck; reading both sides (PAIR READ: service mode in and out, nothing
        // changed) and then replugging the dongle brought it back. So re-pair only when the two really differ.
        var read = await RunPairAsync("PAIR READ", L.T("Checking the pairing…"));
        if (read is null) return;
        bool same = read.StartsWith("read:same");
        if (read.StartsWith("read:"))
        {
            if (same)
            {
                if (!Dialog.Confirm(this, L.T("Still paired"),
                        L.T("The keyboard and dongle are still paired. They just couldn't connect.\n\n") +
                        L.T("This check often restores the connection. Unplug the USB cable, then unplug the dongle and plug it back in. Press a key.\n\n") +
                        L.T("Pair again only if the keyboard still won't connect."),
                        L.T("Pair anyway"), danger: true)) return;
            }
            else if (!Dialog.Confirm(this, L.T("Pair the keyboard with its dongle again?"),
                    L.T("The keyboard and dongle can't connect because their pairing no longer matches.\n\n") +
                    L.T("This replaces the old pairing on both the keyboard and the dongle (about 3 seconds). ") +
                    L.T("Don't unplug anything during pairing.\n\nIf pairing fails, the keyboard still works over USB, and you can pair it with the dongle using ASUS's Pairing Tool."),
                    L.T("Pair again"), danger: true)) return;
        }
        else if (!Dialog.Confirm(this, L.T("Pair the keyboard with its dongle again?"),
                L.T("Couldn't read the pairing information: ") + read.Replace("error:", "").Replace('_', ' ') + "\n\n" +
                L.T("This replaces the old pairing on both the keyboard and the dongle (about 3 seconds). ") +
                L.T("Don't unplug anything during pairing.\n\nIf pairing fails, the keyboard still works over USB, and you can pair it with the dongle using ASUS's Pairing Tool."),
                L.T("Pair again"), danger: true)) return;
        string? state = await RunPairAsync("PAIR START", L.T("Pairing the dongle…"));
        if (state is null) return;
        if (state == "done")
            Dialog.Info(this, L.T("Pair dongle again"), L.T("Pairing complete. Unplug the USB cable. The keyboard should now connect through the dongle. If it's asleep, press a key to wake it."));
        else
            Dialog.Info(this, L.T("Pair dongle again"), L.T("Pairing didn't finish: ") + state.Replace("error:", "").Replace("cleared_", "").Replace('_', ' ') +
                (state.Contains("cleared_") ? L.T("\n\nThe previous pairing has been removed. Try pairing again or use ASUS's Pairing Tool.") : L.T("\n\nNothing was changed.")));
    }

    // ---- v1.25 (owner): nudge a stuck dongle link: the pairing tool's last RF steps, no new pairing data (PAIR NUDGE) ----
    internal async void NudgeDongle_Click(object sender, RoutedEventArgs e)
    {
        var s = _last;
        // v1.25 (owner): works with the dongle alone (the usual case: the link is stuck), or with the cable + dongle
        if (s is null || !s.Connected || !(s.Usb == "dongle" || (s.Usb == "wired" && s.DonglePresent)))
        {
            Dialog.Info(this, L.T("Retry connection"), L.T("Plug in the dongle first."));
            return;
        }
        string? state = await RunPairAsync("PAIR NUDGE", L.T("Retrying the connection…"));
        if (state is null) return;
        Dialog.Info(this, L.T("Retry connection"),
            state == "dnudged:ok" ? L.T("Done. Press a key. The keyboard should now connect through the dongle.")
            : state.StartsWith("dnudged:") ? L.T("The dongle didn't respond. Unplug it and plug it in again.")
            : state.StartsWith("nudged:") ? L.T("Done. Unplug the USB cable. The keyboard should now connect through the dongle.")
            : state.StartsWith("nudge_skipped:") ? L.T("Connection retry skipped: the keyboard and dongle are no longer paired. Use “Dongle pairing…” on the Device page.")
            : L.T("Couldn't start: ") + state.Replace("error:", "").Replace('_', ' '));
    }

    /// <summary>Starts a PAIR command and waits for its end state (PAIR GET); null = it couldn't start (a dialog said why).</summary>
    async System.Threading.Tasks.Task<string?> RunPairAsync(string cmd, string busy)
    {
        string? r = await _bridge.CommandAsync(cmd);
        if (r != "PAIR started") { Dialog.Info(this, L.T("Pair dongle again"), L.T("Couldn't start: ") + (r ?? L.T("the background service didn't respond")).Replace("PAIR error=", "").Replace('_', ' ')); return null; }
        StatusText.Text = busy;
        string state = "running";
        for (int i = 0; i < 40 && state == "running"; i++)
        {
            await System.Threading.Tasks.Task.Delay(250);
            var g = await _bridge.CommandAsync("PAIR GET");
            if (g is not null && g.StartsWith("PAIR state=")) state = g["PAIR state=".Length..];
        }
        StatusText.Text = "";
        return state;
    }
}
