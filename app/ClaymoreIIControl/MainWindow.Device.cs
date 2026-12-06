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
                if (!Dialog.Confirm(this, L.T("The pairing is fine"),
                        L.T("The keyboard and the dongle still hold the same pairing data, so nothing was lost: the link was only stuck.\n\n") +
                        L.T("This check often frees it. Unplug the USB cable, then unplug the dongle and plug it in again, and press a key.\n\n") +
                        L.T("Re-pair only if the keyboard still doesn't link after that."),
                        L.T("Re-pair anyway"), danger: true)) return;
            }
            else if (!Dialog.Confirm(this, L.T("Re-pair the keyboard with its dongle?"),
                    L.T("The keyboard and the dongle hold different pairing data, so they can't link.\n\n") +
                    L.T("The old pairing is cleared and a new one is written into the keyboard and the dongle (about 3 seconds). ") +
                    L.T("Don't unplug anything meanwhile.\n\nIf it fails, the keyboard still works on the cable, and ASUS's Pairing Tool can pair them again."),
                    L.T("Re-pair"), danger: true)) return;
        }
        else if (!Dialog.Confirm(this, L.T("Re-pair the keyboard with its dongle?"),
                L.T("The pairing data couldn't be read: ") + read.Replace("error:", "").Replace('_', ' ') + "\n\n" +
                L.T("The old pairing is cleared and a new one is written into the keyboard and the dongle (about 3 seconds). ") +
                L.T("Don't unplug anything meanwhile.\n\nIf it fails, the keyboard still works on the cable, and ASUS's Pairing Tool can pair them again."),
                L.T("Re-pair"), danger: true)) return;
        string? state = await RunPairAsync("PAIR START", L.T("Pairing the dongle…"));
        if (state is null) return;
        if (state == "done")
            Dialog.Info(this, L.T("Re-Pair Dongle"), L.T("Pairing completed. Unplug the USB cable: the keyboard should now link over the dongle (press a key if it sleeps)."));
        else
            Dialog.Info(this, L.T("Re-Pair Dongle"), L.T("Pairing didn't finish: ") + state.Replace("error:", "").Replace("cleared_", "").Replace('_', ' ') +
                (state.Contains("cleared_") ? L.T("\n\nThe old pairing was already cleared. Try again, or use ASUS's Pairing Tool.") : L.T("\n\nNothing was changed.")));
    }

    // ---- v1.25 (owner): nudge a stuck dongle link: the pairing tool's last RF steps, no new pairing data (PAIR NUDGE) ----
    internal async void NudgeDongle_Click(object sender, RoutedEventArgs e)
    {
        var s = _last;
        // v1.25 (owner): works with the dongle alone (the usual case: the link is stuck), or with the cable + dongle
        if (s is null || !s.Connected || !(s.Usb == "dongle" || (s.Usb == "wired" && s.DonglePresent)))
        {
            Dialog.Info(this, L.T("Nudge the link"), L.T("Plug in the dongle first."));
            return;
        }
        string? state = await RunPairAsync("PAIR NUDGE", L.T("Nudging the link…"));
        if (state is null) return;
        Dialog.Info(this, L.T("Nudge the link"),
            state == "dnudged:ok" ? L.T("Done: press a key. The keyboard should link over the dongle now.")
            : state.StartsWith("dnudged:") ? L.T("The dongle didn't respond. Unplug it and plug it in again.")
            : state.StartsWith("nudged:") ? L.T("Done: unplug the USB cable now. The keyboard should link over the dongle.")
            : state.StartsWith("nudge_skipped:") ? L.T("Skipped: the keyboard and the dongle hold different pairing data. Use Dongle pairing on the Device page.")
            : L.T("Couldn't start: ") + state.Replace("error:", "").Replace('_', ' '));
    }

    /// <summary>Starts a PAIR command and waits for its end state (PAIR GET); null = it couldn't start (a dialog said why).</summary>
    async System.Threading.Tasks.Task<string?> RunPairAsync(string cmd, string busy)
    {
        string? r = await _bridge.CommandAsync(cmd);
        if (r != "PAIR started") { Dialog.Info(this, L.T("Re-Pair Dongle"), L.T("Couldn't start: ") + (r ?? L.T("no answer from the background helper")).Replace("PAIR error=", "").Replace('_', ' ')); return null; }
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
