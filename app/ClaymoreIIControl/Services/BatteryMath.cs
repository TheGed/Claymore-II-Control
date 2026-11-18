namespace ClaymoreIIControl.Services;

/// <summary>v1.9.2: the battery voltage the bridge reads (STATUS mv=, 12 01 bytes [12..13]; meaning UNVERIFIED) and a
/// rough level from it. Typical Li-ion resting curve; the keyboard's lighting load pulls it a little lower, so this is
/// "about". No estimate while charging (the charger lifts the voltage).</summary>
public static class BatteryMath
{
    static readonly (int Mv, int Pct)[] Curve =
    {
        (4200, 100), (4100, 90), (4000, 80), (3920, 70), (3870, 60), (3820, 50),
        (3790, 40), (3770, 30), (3740, 20), (3680, 10), (3450, 5), (3300, 0)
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
    public static string Link(BridgeStatus s) => s.Usb == "wired" ? (s.DonglePresent ? "wired: USB cable and dongle both plugged in, the cable is used" : "wired (USB cable)")
        : s.Usb == "dongle" ? "wireless (2.4 GHz dongle)" : "";

    /// <summary>Short form for Home and the sidebar: "Wired" / "Wired (both plugged in)" / "Wireless" / "".</summary>
    public static string LinkShort(BridgeStatus s) => s.Usb == "wired" ? (s.DonglePresent ? "Wired (both plugged in)" : "Wired") : s.Usb == "dongle" ? "Wireless" : "";
}
