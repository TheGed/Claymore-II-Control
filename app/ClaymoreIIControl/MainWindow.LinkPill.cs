using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.11 (user, mockup A, then "its own line"): the connection is shown in two parts. The connection itself in
/// words ("2.4 GHz dongle", "USB cable · dongle on standby") and, on the dongle, a Signal line: a coloured rating pill
/// with an ⓘ, then the answer time and the lost answers. Hovering explains the rating (BatteryMath.LinkDetail).</summary>
public partial class MainWindow
{
    /// <summary>True when there is a rating to show (dongle, measured, keyboard linked).</summary>
    static bool HasSignal(BridgeStatus s) => s.Connected && s.Usb == "dongle" && BatteryMath.LinkQuality(s).Length > 0 && BatteryMath.LinkAsleep(s).Length == 0 && s.LinkState != "wait";   // v1.25: no old rating during the settle wait

    /// <summary>"2.4 GHz dongle" / "2.4 GHz dongle · keyboard asleep" / "USB cable · dongle on standby" / "USB cable" / "".</summary>
    static string ConnWords(BridgeStatus s) => !s.Connected ? L.T("Not connected")
        : s.Usb == "wired" ? (s.DonglePresent ? L.T("USB cable · dongle on standby") : L.T("USB cable"))
        : s.Usb == "dongle" ? L.T("2.4 GHz dongle") + (BatteryMath.LinkAsleep(s) is { Length: > 0 } z ? " · " + z : "") : L.T("Connected");

    /// <summary>Fills tb with the rating pill, an ⓘ and "7 ms" (+ " · 25% lost" when long and something was lost).</summary>
    static void SetSignal(TextBlock tb, BridgeStatus s, bool longForm)
    {
        tb.Inlines.Clear();
        if (!HasSignal(s)) return;
        double fs = Math.Max(11, tb.FontSize - 1);
        tb.Inlines.Add(new InlineUIContainer(Pill(s, fs)) { BaselineAlignment = BaselineAlignment.Center });
        tb.Inlines.Add(new Run(" ⓘ ") { FontSize = fs, Foreground = Brushes.Gray });
        tb.Inlines.Add(new Run((longForm ? L.T("Responds in ") : "") + s.LinkMs + " ms" + (longForm && s.LinkLost > 0 ? L.F($" · {s.LinkLost}% of checks got no response") : "")));
        tb.ToolTip = BatteryMath.LinkDetail(s);
    }

    /// <summary>The coloured Good / Fair / Weak pill (same colours everywhere).</summary>
    static Border Pill(BridgeStatus s, double fs)
    {
        string q = BatteryMath.LinkQuality(s);
        Color c = q switch { "Good" => Color.FromRgb(0x5C, 0xC8, 0x6E), "Fair" => Color.FromRgb(0xE8, 0xB3, 0x4A), _ => Color.FromRgb(0xE2, 0x5D, 0x5D) };
        return new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0x38, c.R, c.G, c.B)),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(7, 0, 7, 1),
            Child = new TextBlock { Text = L.T(q), Foreground = new SolidColorBrush(c), FontSize = fs, FontWeight = FontWeights.Normal },
        };
    }

    /// <summary>v1.25 (GPT plan, owner OK): compact places (sidebar, Home strip) show only the pill after the word;
    /// the answer time and the explanation go into the tooltip. Returns false when there is no rating to show.</summary>
    static bool AppendPill(TextBlock tb, BridgeStatus s)
    {
        if (!HasSignal(s)) return false;
        tb.Inlines.Add(new Run(" "));
        tb.Inlines.Add(new InlineUIContainer(Pill(s, Math.Max(11, tb.FontSize - 1))) { BaselineAlignment = BaselineAlignment.Center });
        return true;
    }
}
