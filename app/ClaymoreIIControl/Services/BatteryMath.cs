namespace ClaymoreIIControl.Services;

/// <summary>v1.9.2: the battery voltage the bridge reads (STATUS mv=, 12 01 bytes [12..13]; verified as the voltage in v1.9.5, desk test D5) and a
/// rough level from it. Typical Li-ion resting curve; the keyboard's lighting load pulls it a little lower, so this is
/// "about". No estimate while charging (the charger lifts the voltage).</summary>
public static class BatteryMath
{
    // v1.9.5: the cell is an ASUS C11P1707 (label read by the user): 3.85 V nominal lithium-polymer, full at ~4.35 V
    // (a "high voltage" cell), not a 4.2 V one. Typical 4.35 V resting curve. Check against the keyboard: 3.99-4.03 V
    // on the dongle while the keyboard said 72 % -> about 70 % here (the old 4.2 V table said about 80 %).
    static readonly (int Mv, int Pct)[] Curve =
    {
        (4330, 100), (4200, 90), (4100, 80), (4000, 70), (3920, 60), (3860, 50),
        (3810, 40), (3780, 30), (3740, 20), (3680, 10), (3500, 5), (3300, 0)
    };

    public static int Estimate(int mv)
    {
        if (mv <= 0) return -1;
        if (mv >= Curve[0].Mv) return 100;
        for (int i = 1; i < Curve.Length; i++)
            if (mv >= Curve[i].Mv)
            {
                var (hiMv, hiP) = Curve[i - 1]; var (loMv, loP) = Curve[i];
                return loP + (hiP - loP) * (mv - loMv) / (hiMv - loMv);
            }
        return 0;
    }

    /// <summary>"Voltage 3.82 V · estimated about 50 %" / "Voltage 4.20 V (charging)" / "" when not reported.</summary>
    public static string Line(BridgeStatus s)
    {
        if (s.Mv <= 0) return "";
        string v = $"Voltage {s.Mv / 1000.0:0.00} V";
        if (s.BatteryState == 1) return v + " (charging)";
        int e = Estimate(s.Mv);
        return $"{v} · estimated about {(e + 2) / 5 * 5} %";
    }

    /// <summary>"USB cable" / "2.4 GHz dongle" / "".</summary>
    public static string Link(BridgeStatus s) => s.Usb == "wired" ? (s.DonglePresent ? "wired (USB cable), dongle on standby" : "wired (USB cable)")
        : s.Usb == "dongle" ? "wireless (2.4 GHz dongle)" + (LinkQuality(s) is { Length: > 0 } q ? $", connection {q.ToLowerInvariant()} ({s.LinkMs} ms)" : "") : "";

    /// <summary>Short form for Home and the sidebar: "Wired" / "Wired · dongle on standby" / "Wireless" / "".</summary>
    public static string LinkShort(BridgeStatus s) => s.Usb == "wired" ? (s.DonglePresent ? "Wired · dongle on standby" : "Wired")
        : s.Usb == "dongle" ? "Wireless" + (LinkQuality(s) is { Length: > 0 } q ? $" · {q.ToLowerInvariant()} ({s.LinkMs} ms)" : "") : "";

    /// <summary>v1.9.6 (user): connection quality from the bridge's own measurement (the keyboard reports no signal
    /// strength we know of): answer time of its status query + how many of the last ~20 (one a 3 s) got no answer.
    /// Our own thresholds: Weak = 20 %+ lost; Fair = 5 %+ lost or 40 ms+; else Good. "" until 3 queries were measured.</summary>
    public static string LinkQuality(BridgeStatus s) =>
        !s.Connected || s.LinkN < 3 || s.LinkMs < 0 ? "" : s.LinkLost >= 20 ? "Weak" : s.LinkLost >= 5 || s.LinkMs >= 40 ? "Fair" : "Good";

    public static string LinkDetail(BridgeStatus s) =>
        LinkQuality(s) is { Length: > 0 } q
            ? $"Connection: {q}. The keyboard answers in {s.LinkMs} ms; {s.LinkLost} % of the last {s.LinkN} checks (one every 3 s) got no answer."
              + (s.Usb == "dongle" ? " Keep the dongle close and in view (a USB extension helps)." : "")
            : "Connection quality: measuring…";

    /// <summary>v1.9.5 (user: one wording everywhere): "Charging" / "Charged · on the cable" / "On battery" /
    /// "No battery · USB power" / "" (unknown). The keyboard's charging flag stays on at 100 % (it means "on USB power",
    /// seen 2026-11-19), so on the cable 100 % counts as charged.</summary>
    public static string State(BridgeStatus s) =>
        !s.Reachable || !s.Connected ? "" : s.NoBattery ? "No battery · USB power" : s.Battery < 0 ? ""
        : s.Usb == "wired" ? (s.Battery >= 100 ? "Charged · on the cable" : s.BatteryState == 1 ? "Charging" : "On the cable")
        : "On battery";

    /// <summary>True while the battery is really taking charge (on the cable, below 100 %).</summary>
    public static bool Charging(BridgeStatus s) => s.Connected && !s.NoBattery && s.Battery is >= 0 and < 100 && s.BatteryState == 1;
}
