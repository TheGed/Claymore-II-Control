namespace ClaymoreIIControl.Services;

/// <summary>v1.9.2: the battery voltage the bridge reads (STATUS mv=, 12 01 bytes [12..13]; verified as the voltage in v1.9.5, desk test D5) and a
/// rough level from it. Typical Li-ion resting curve; the keyboard's lighting load pulls it a little lower, so this is
/// "about". No estimate while charging (the charger lifts the voltage).</summary>
public static class BatteryMath
{
    // v1.9.5: the cell is an ASUS C11P1707 (label read by the user): 3.85 V nominal lithium-polymer, full at ~4.35 V
    // (a "high voltage" cell), not a 4.2 V one. Typical 4.35 V resting curve. Check against the keyboard: 3.99-4.03 V
    // on the dongle while the keyboard said 72 % -> about 70 % here (the old 4.2 V table said about 80 %).
    static (int Mv, int Pct)[]? _learned;
    static (int Mv, int Pct)[] Curve => _learned ?? BuiltIn;      // (a field set from BuiltIn here would be null: init order)
    static readonly (int Mv, int Pct)[] BuiltIn =
    {
        (4110, 100), (4070, 85), (4030, 79), (3950, 74), (3920, 69), (3858, 63),
        (3844, 59), (3796, 54), (3774, 49), (3750, 42), (3730, 39),
        (3680, 25), (3600, 12), (3490, 0)
    };
    // v1.9.11 (user, 2026-11-25): the run-down of 11-20 -> 11-23 did NOT end with an empty battery. It ended with a
    // dongle link loss (the pairing was lost) at 3.74 V while the keyboard itself said 39 % and the voltage had been flat
    // for ~10 h. So 3.73 V was never "0 %". The points from that run (4.07 .. 3.73 V) are rescaled from 0-100 % onto the
    // keyboard's own 39-100 % (new = 39 + old x 0.61). Below 3.73 V: a typical lithium-polymer shape down to 3.49 V = 0 %
    // (UNVERIFIED - no real run-down measured yet; the battery learning replaces it once one is recorded).
    // v1.9.8 (user, 2026-11-25: "after the charge there is a sudden drop - the top must be after that drop"): re-made
    // from battery-history.csv. Top: when charging ends the voltage falls from ~4.39 V to ~4.13 V within a minute (seen
    // 2026-11-24 05:06 -> 05:07 on the cable) and a full battery reads 4.10-4.12 V on the dongle -> 100 % = 4.11 V
    // (the old table put 100 % at 4.33 V, so a full battery showed about 81 %). Middle and bottom: the run-down of
    // 2026-11-20 00:07 -> 11-23 23:21 (keyboard switched off), 1584 fresh readings, % = share of awake time left scaled
    // from the keyboard's 81 % at the start; median voltage of 30 readings at each point. One run with an assumed start,
    // so "about"; the battery learning (BatteryLearn) replaces it after a full run-down.

    /// <summary>v1.9.8: where the voltage → % curve comes from ("built-in" or "learned from n run-downs").</summary>
    public static string CurveSource { get; private set; } = "built-in";
    /// <summary>v1.9.8: awake minutes from full to empty, learned (0 = not known).</summary>
    public static double FullMinutes { get; private set; }

    /// <summary>v1.9.8: use a learned model (BatteryLearn, time per voltage band), or null for the built-in curve.</summary>
    public static void UseModel(BatteryLearn.Model? m)
    {
        if (m is { Curve.Length: >= 3 })
        {
            _learned = m.Curve.OrderByDescending(p => p.Mv).ToArray();
            FullMinutes = m.FullMinutes;
            CurveSource = L.F($"based on {(m.Runs == 1 ? L.T("1 run") : L.F($"{m.Runs} runs"))} of use on battery power ({m.LearnedBands} of {BatteryLearn.Bands} voltage ranges measured)");
        }
        else { _learned = null; FullMinutes = 0; CurveSource = "built-in"; }
        _runLow = int.MaxValue;
    }

    /// <summary>v1.9.8: awake time left at this %, from the learned model (% is proportional to minutes left), or null.</summary>
    public static TimeSpan? TimeLeft(int pct) => FullMinutes > 0 && pct >= 0 ? TimeSpan.FromMinutes(FullMinutes * pct / 100.0) : null;

    /// <summary>The built-in curve's % (the learner uses it for bands it hasn't measured).</summary>
    public static int BuiltInEstimate(int mv) => Estimate(BuiltIn, mv);

    // ---- v1.9.8 the one battery number (user decision 2026-11-24: the voltage estimate everywhere) ----------------
    // On battery: the median of the last 3 minutes' voltage readings (one reading jitters by 0.03-0.05 V, and right
    // after a wake it reads low), turned into % and never going up again until the keyboard charges. While charging
    // or on the cable the voltage is lifted by the charger, so there the keyboard's own % is shown (it climbs smoothly).
    static readonly List<(DateTime T, int Mv)> _samples = new();
    static int _runLow = int.MaxValue;

    /// <summary>Every status the app gets goes through here (MainWindow.BatteryWatch).</summary>
    public static void Feed(BridgeStatus s)
    {
        bool onBattery = s.Reachable && s.Connected && !s.NoBattery && s.Usb == "dongle" && s.BatteryState != 1;
        if (!onBattery) { _samples.Clear(); if (s.Reachable && s.Connected) _runLow = int.MaxValue; return; }
        if (s.Mv <= 0) return;
        var now = DateTime.UtcNow;
        if (_samples.Count > 0 && (now - _samples[^1].T).TotalSeconds < 5) return;    // several callers: one sample per 5 s
        _samples.Add((now, s.Mv));
        _samples.RemoveAll(x => (now - x.T).TotalMinutes > 3);
        int est = Estimate(_samples.Select(x => x.Mv).OrderBy(x => x).ElementAt(_samples.Count / 2));
        _runLow = Math.Min(_runLow, est);
    }

    /// <summary>True when the number has at least 4 readings over 1.5 minutes behind it (used for warnings).</summary>
    public static bool Steady => _samples.Count >= 4 && (_samples[^1].T - _samples[0].T).TotalMinutes >= 1.5;

    /// <summary>The battery % to show everywhere, or -1 (unknown / no battery).</summary>
    // v1.9.11 (user, 2026-11-26): "the keyboard's % will probably be right" (its 39 % on 11-23 was a link loss, not an
    // empty battery), so everywhere the keyboard's own % is shown again. The voltage / usage estimate stays only on
    // Device › Battery, labelled "App estimate from usage" (EstimateShown / EstimateText).
    public static int Shown(BridgeStatus? s)
    {
        if (s is null || !s.Reachable || !s.Connected || s.NoBattery) return -1;
        return s.Battery;
    }

    /// <summary>"80%" - the keyboard's own %.</summary>
    public static string ShownText(BridgeStatus? s, bool about = true) => Shown(s) is >= 0 and var p ? p + "%" : "";

    /// <summary>v1.9.8 estimate (Battery page only since v1.9.11): on battery the voltage → % curve (learned or built-in),
    /// never rising during a run; charging / on the cable the keyboard's own %. -1 = not known.</summary>
    public static int EstimateShown(BridgeStatus? s)
    {
        if (s is null || !s.Reachable || !s.Connected || s.NoBattery) return -1;
        bool onBattery = s.Usb == "dongle" && s.BatteryState != 1;
        if (!onBattery || s.Mv <= 0) return -1;
        return _runLow != int.MaxValue ? _runLow : Estimate(s.Mv);
    }

    /// <summary>"about 45%" on battery, "" when there is no estimate (charging / on the cable / no voltage).</summary>
    public static string EstimateText(BridgeStatus? s) => EstimateShown(s) is >= 0 and var p ? L.T("about ") + p + "%" : "";

    public static int Estimate(int mv) => Estimate(Curve, mv);

    static int Estimate((int Mv, int Pct)[] Curve, int mv)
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

    /// <summary>"Voltage 3.82 V · keyboard says 43 %" / "Voltage 4.20 V (charging)" / "" when not reported. v1.9.8: the big
    /// number is the estimate now, so this line gives the keyboard's own % (user: only small, on the side).</summary>
    public static string Line(BridgeStatus s)
    {
        if (s.Mv <= 0) return "";
        string v = L.F($"Voltage {s.Mv / 1000.0:0.00} V");
        return s.BatteryState == 1 ? v + L.T(" (charging)") : v;            // v1.9.11: the big number is the keyboard's % again
    }

    /// <summary>"USB cable" / "2.4 GHz dongle" / "". v1.9.11 (user, option A): the rating and the answer time are
    /// separate (the app draws the rating as a pill); withQuality = false leaves both out.</summary>
    public static string Link(BridgeStatus s, bool withQuality = true) => s.Usb == "wired" ? (s.DonglePresent ? L.T("wired (USB cable), dongle on standby") : L.T("wired (USB cable)"))
        : s.Usb == "dongle" ? L.T("wireless (2.4 GHz dongle)") + (LinkAsleep(s) is { Length: > 0 } z ? ", " + z : withQuality && LinkQuality(s) is { Length: > 0 } q ? L.F($", connection {q.ToLowerInvariant()}, response time {s.LinkMs} ms") : "") : "";

    /// <summary>v1.9.11: the dongle's own link report: "keyboard asleep" (link down) / "linking…" (settling) / "".</summary>
    /// v1.9.11 (user): "off" = the link dropped while our lights were on (app control resends them every second, so the
    /// keyboard doesn't sleep then: switched off or out of range, UNVERIFIED desk test M12); "lost" = onboard mode, can't tell.
    public static string LinkAsleep(BridgeStatus s) => s.Usb != "dongle" ? "" : s.LinkState switch
    {
        "down" => L.T("keyboard asleep"), "off" => L.T("keyboard off or out of range"), "lost" => L.T("keyboard asleep or off"),
        "unknown" => L.T("linking…"), _ => ""   // v1.25 (owner): "wait" = linked, only our 6 s settle; it types already, so no "linking…"
    };

    /// <summary>Short form for Home and the sidebar: "Wired" / "Wired · dongle on standby" / "Wireless" / "".</summary>
    public static string LinkShort(BridgeStatus s, bool withQuality = true) => s.Usb == "wired" ? (s.DonglePresent ? L.T("USB cable · dongle on standby") : L.T("Cable"))
        : s.Usb == "dongle" ? L.T("Wireless") + (LinkAsleep(s) is { Length: > 0 } z ? " · " + z : withQuality && LinkQuality(s) is { Length: > 0 } q ? L.F($" · {q} · {s.LinkMs} ms") : "") : "";

    /// <summary>v1.9.6 (user): connection quality from the bridge's own measurement (the keyboard reports no signal
    /// strength we know of): answer time of its status query + how many of the last ~20 (one a 3 s) got no answer.
    /// Our own thresholds: Weak = 20 %+ lost; Fair = 5 %+ lost or 40 ms+; else Good. "" until 3 queries were measured.</summary>
    public static string LinkQuality(BridgeStatus s) =>
        !s.Connected || s.LinkN < 3 || s.LinkMs < 0 ? "" : s.LinkLost >= 40 ? "Weak" : s.LinkLost >= 15 || s.LinkMs >= 40 ? "Fair" : "Good";   // v1.9.11: limits raised, see LinkDetail

    public static string LinkDetail(BridgeStatus s) =>
        LinkQuality(s) is { Length: > 0 } q
            ? L.F($"Connection: {q}. The keyboard didn't respond to {s.LinkLost}% of the last {s.LinkN} status checks. Response time: {s.LinkMs} ms.")
              + L.T("\n\nThe keyboard doesn't report signal strength. Effects such as Typing heatmap can cause the keyboard to miss a few status checks even while the lights work normally.")
              + L.T("\n\nHow the app rates the connection:\nGood: under 15% of checks get no response and response time is under 40 ms\nFair: 15% to under 40% of checks get no response, or response time is 40 ms or more\nWeak: 40% or more of checks get no response, regardless of response time")
              + (s.Usb == "dongle" ? L.T("\n\nIf the connection still shows Weak with a simple effect, move the dongle closer to the keyboard.") : "")
            : L.T("Checking connection…");

    /// <summary>v1.9.5 (user: one wording everywhere): "Charging" / "Charged · on the cable" / "On battery" /
    /// "No battery · USB power" / "" (unknown). The keyboard's charging flag stays on at 100 % (it means "on USB power",
    /// seen 2026-11-19), so on the cable 100 % counts as charged.</summary>
    public static string State(BridgeStatus s) =>
        !s.Reachable || !s.Connected ? "" : s.NoBattery ? L.T("No battery · USB power") : s.Battery < 0 ? ""
        : s.Usb == "wired" ? (s.Battery >= 100 ? L.T("Charged · USB cable connected") : s.BatteryState == 1 ? L.T("Charging") : L.T("On the cable"))
        : L.T("On battery");

    /// <summary>True while the battery is really taking charge (on the cable, below 100 %).</summary>
    public static bool Charging(BridgeStatus s) => s.Connected && !s.NoBattery && s.Battery is >= 0 and < 100 && s.BatteryState == 1;
}
