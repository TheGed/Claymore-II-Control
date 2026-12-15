namespace ClaymoreIIControl.Services;

/// <summary>v1.9.8 battery learning by time (user, 2026-11-25: "the % must come from time; the learning has to know which
/// voltages drop fast and which last long"). The keyboard's own % was doubted after 2026-11-23 (39 %, then dark: it
/// turned out to be a loose dongle, not an empty battery; owner 2026-12-14), and a plain voltage table can't tell how long each voltage lasts. So:
/// <list type="number">
/// <item>battery-history.csv has one fresh reading per minute while the keyboard is awake (bridge v1.9.8; older files
///   repeat the last reading while it slept - runs of 3+ equal rows are dropped). Each row = one awake minute.</item>
/// <item>Each run on the dongle is smoothed (median of 15 readings, then never rising: the voltage jitters by
///   0.03-0.05 V and reads low right after a wake).</item>
/// <item>The voltage range 3.49 V (empty, v1.9.11; was 3.73 V) … 4.11 V (full, after the drop when charging ends) is cut into 20 mV bands.
///   For every band a run went fully through, the awake minutes it spent there are counted ("dwell"). A run that ended
///   with the keyboard switching off also counts its last band. Any run teaches the bands it crossed - no full
///   run-down needed.</item>
/// <item>Per band the average dwell over all runs is used (a band no run has crossed yet takes the built-in curve's
///   share of a typical charge). Minutes left at a voltage = the dwell of all bands below it; % = minutes left ÷
///   minutes from full to empty. So bands that last long get many %, bands the voltage falls through quickly get few.</item>
/// </list>
/// The lighting load changes how fast the battery drains, so "minutes" are an average of how it was used.</summary>
public static class BatteryLearn
{
    public readonly record struct Row(DateTime T, int Pct, int State, int Mv, string Usb)
    {
        public bool OnBattery => Usb == "dongle" && State != 1;
    }

    // v1.9.11: Empty was 3730 - taken from the 11-23 run that ended in a dongle link loss at 3.74 V (keyboard said 39 %),
    // not an empty battery. Now 3490 (typical lithium-polymer end, unverified). That run can no longer count as "ran
    // flat": a run only counts its last band when it ends within 60 mV of Empty with the keyboard gone (a real
    // run-down). The bands it really crossed (4.11 .. 3.74 V) still teach their dwell times.
    public const int Empty = 3490, Full = 4110, Band = 20;
    public static int Bands => (Full - Empty) / Band;            // 31

    public sealed record Model((int Mv, int Pct)[] Curve, double FullMinutes, int Runs, int LearnedBands, double[] Dwell, int[] Seen);

    /// <summary>The learned model, or null when no run on battery crossed a band yet.</summary>
    public static Model? Learn(IReadOnlyList<Row> all, Func<int, int> builtInPct, double typicalFullMinutes = 3770)   // v1.9.11: 1584 awake min took the keyboard from 81 % to 39 % (was 1950 = 81 % to "0")
    {
        var rows = DropStale(all);
        int nb = Bands;
        var sum = new double[nb]; var seen = new int[nb];
        int runs = 0;
        int k = 0;
        while (k < rows.Count)
        {
            if (!rows[k].OnBattery || rows[k].Mv <= 0) { k++; continue; }
            int start = k;
            // v2.0.4 (Neon review #11): a run also ends where the voltage came back 60 mV+ higher after a gap (charged
            // somewhere else); gaps alone are normal (no rows while the keyboard sleeps)
            while (k < rows.Count && rows[k].OnBattery && rows[k].Mv > 0
                   && (k == start || (rows[k].T - rows[k - 1].T).TotalMinutes <= 2 || rows[k].Mv < rows[k - 1].Mv + 60)) k++;
            int end = k - 1, n = end - start + 1;
            if (n < 30) continue;
            // smoothed, never rising
            var sm = new int[n];
            int low = int.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var w = new List<int>();
                for (int j = Math.Max(0, i - 7); j <= Math.Min(n - 1, i + 7); j++) w.Add(rows[start + j].Mv);
                w.Sort();
                low = Math.Min(low, w[w.Count / 2]);
                sm[i] = low;
            }
            bool flat = sm[n - 1] <= Empty + 60 && (k >= rows.Count ? (DateTime.Now - rows[end].T).TotalMinutes > 30 : !rows[k].OnBattery);
            int BandOf(int mv) => mv >= Full ? nb : mv < Empty ? -1 : (mv - Empty) / Band;
            int firstBand = BandOf(sm[0]), lastBand = BandOf(sm[n - 1]);
            var dwell = new int[nb];
            for (int i = 0; i < n; i++) { int b = BandOf(sm[i]); if (b >= 0 && b < nb) dwell[b]++; }
            bool any = false;
            for (int b = 0; b < nb; b++)
            {
                // fully crossed: entered from above (not the band the run started in) and left below (or the end = empty)
                bool crossed = b < firstBand && (b > lastBand || (flat && b == lastBand));
                if (!crossed) continue;
                sum[b] += dwell[b]; seen[b]++; any = true;
            }
            if (any) runs++;
        }
        if (runs == 0) return null;
        // per band: learned average, else the built-in curve's share of a typical charge
        var dw = new double[nb];
        int learned = 0;
        for (int b = 0; b < nb; b++)
        {
            if (seen[b] > 0) { dw[b] = sum[b] / seen[b]; learned++; }
            else dw[b] = Math.Max(0, builtInPct(Empty + (b + 1) * Band) - builtInPct(Empty + b * Band)) / 100.0 * typicalFullMinutes;
        }
        double total = dw.Sum();
        if (total < 60) return null;
        var curve = new List<(int Mv, int Pct)>();
        double left = total;
        for (int b = nb; b >= 0; b--)
        {
            curve.Add((Empty + b * Band, (int)Math.Round(100 * left / total)));
            if (b > 0) left -= dw[b - 1];
        }
        return new Model(curve.ToArray(), total, runs, learned, dw, seen);
    }

    /// <summary>v2.0.4 (Neon review #11): bridge v1.9.8 (2026-11-25) logs only fresh readings; rows from this day on are
    /// all kept (the owner's file: 14 % of the newer rows on battery were equal 3+ times in a row and were dropped).</summary>
    static readonly DateTime FreshFrom = new(2026, 11, 26);

    /// <summary>Rows from bridges before v1.9.8 repeat the last reading while the keyboard slept: runs of 3+ equal rows go.</summary>
    static List<Row> DropStale(IReadOnlyList<Row> all)
    {
        var rows = new List<Row>(all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].T >= FreshFrom) { rows.Add(all[i]); continue; }
            bool Same(int j) => j >= 0 && j < all.Count && all[j].T < FreshFrom && all[j].Mv == all[i].Mv && all[j].Pct == all[i].Pct && all[j].Usb == all[i].Usb;
            int n = 1; for (int j = i - 1; Same(j); j--) n++; for (int j = i + 1; Same(j); j++) n++;
            if (n < 3) rows.Add(all[i]);
        }
        return rows;
    }
}
