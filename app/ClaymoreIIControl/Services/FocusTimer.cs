using System.Globalization;
using System.IO;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.4 focus timer (Pomodoro). Pure timing + the local session log; MainWindow.Focus.cs ticks it, shows it
/// and tells the bridge what to draw on the F-row. Phases: idle, focus, break (short), long (long break).</summary>
sealed class FocusTimer
{
    readonly AppSettings _app;
    public FocusTimer(AppSettings app) { _app = app; }

    public string Phase { get; private set; } = "idle";
    /// <summary>Focus sessions finished in this cycle (a long break comes after LongBreakEvery of them).</summary>
    public int Done { get; private set; }
    public bool Paused { get; private set; }
    public double TotalSeconds { get; private set; }
    DateTime _endsAt, _phaseStart, _autoAt = DateTime.MinValue;
    double _pausedLeft;

    /// <summary>Focus mode is on (user, 2026-11-18): the F-row belongs to the timer. Off = "idle", the normal lighting.</summary>
    public bool Active => Phase != "idle";
    /// <summary>The current phase has been started (false = focus mode on, waiting for Start: "ready").</summary>
    public bool Started { get; private set; }
    public bool Ready => Active && !Started;
    public bool Running => Active && !Paused;
    public double LeftSeconds => !Active ? 0 : Paused ? _pausedLeft : Math.Max(0, (_endsAt - DateTime.UtcNow).TotalSeconds);
    public DateTime EndsAt => _endsAt.ToLocalTime();   // v2.0.4 (Neon review #2): the timer counts in UTC (a clock change can't move it), shown in local time
    /// <summary>The focus session number in this cycle (1-based) shown as "session n of m".</summary>
    public int Session => Phase == "focus" ? Done + 1 : Math.Max(1, Done);
    /// <summary>v1.9.8: seconds until this ready phase starts by itself (auto-start wait), or -1.</summary>
    public double AutoStartIn => Ready && _autoAt != DateTime.MinValue ? Math.Max(0, (_autoAt - DateTime.UtcNow).TotalSeconds) : -1;

    /// <summary>v1.9.8: does this phase start by itself (Focus page › Start by itself)?</summary>
    bool Auto(string phase) => _app.AutoMode switch
    {
        "all" => true, "breaks" => phase != "focus", "focus" => phase == "focus", _ => false
    };

    double Minutes(string phase) => 60.0 * phase switch
    {
        "focus" => Math.Clamp(_app.FocusMin, 1, 180),
        "long" => Math.Clamp(_app.LongBreakMin, 1, 120),
        _ => Math.Clamp(_app.ShortBreakMin, 1, 60)
    };

    void Begin(string phase, bool paused)
    {
        Phase = phase; TotalSeconds = Minutes(phase); _phaseStart = DateTime.Now;
        Paused = paused; Started = !paused; _pausedLeft = TotalSeconds; _endsAt = DateTime.UtcNow.AddSeconds(TotalSeconds);
        _autoAt = DateTime.MinValue;
    }

    /// <summary>v2.0.6 (review): the minutes changed while a phase waits for Start: it takes the new length.</summary>
    public void RefreshReady() { if (Ready) { TotalSeconds = Minutes(Phase); _pausedLeft = TotalSeconds; } }

    /// <summary>Focus mode on: the first focus session waits for Start.</summary>
    public void TurnOn() { if (Active) return; Done = 0; Begin("focus", true); }

    /// <summary>Focus mode off: the timer stops and the F-row gets the normal lighting back.</summary>
    public void TurnOff()
    {
        if (!Active) return;
        if (Started) Log(Phase, "stopped");
        Phase = "idle"; Paused = false; Started = false; Done = 0;
    }

    /// <summary>Start / pause / resume (the Home card, tray and the "Focus Timer" key all use this). With focus mode off it
    /// turns it on and starts the first session.</summary>
    public void Toggle()
    {
        if (!Active) { Done = 0; Begin("focus", false); return; }
        if (!Started) { StartReady(); return; }
        if (Paused) { Paused = false; _endsAt = DateTime.UtcNow.AddSeconds(_pausedLeft); }
        else { _pausedLeft = LeftSeconds; Paused = true; }
    }

    void StartReady() { Started = true; Paused = false; _autoAt = DateTime.MinValue; _phaseStart = DateTime.Now; _endsAt = DateTime.UtcNow.AddSeconds(_pausedLeft); }

    /// <summary>Ends the current phase early and goes on to the next (logged as skipped).</summary>
    public void Skip()
    {
        if (!Active) return;
        if (Started) Log(Phase, "skipped");
        Next(wait: false, start: true);    // v1.9.11 (user): Skip starts the next phase at once, whatever auto-start says
    }

    /// <summary>Starts a phase right now ("focus", "break" or "long"); a running phase ends as skipped.</summary>
    public void StartNow(string phase)
    {
        if (Active && Started) Log(Phase, "skipped"); else if (!Active) Done = 0;
        Begin(phase is "break" or "long" ? phase : "focus", false);
    }

    public void Stop() => TurnOff();

    /// <summary>Call about once a second. Returns the phase that just ended ("" when none).</summary>
    public string Tick()
    {
        if (Ready && _autoAt != DateTime.MinValue && DateTime.UtcNow >= _autoAt) { StartReady(); return ""; }   // v1.9.8: the wait is over
        if (!Running || DateTime.UtcNow < _endsAt) return "";
        string ended = Phase;
        Log(ended, "finished");
        Next(wait: true);
        return ended;
    }

    /// <summary>The next phase: started at once, ready for Start, or (v1.9.8, <paramref name="wait"/> after a phase ended)
    /// ready with an automatic start after FocusAutoWait seconds so the end flash can be seen.</summary>
    void Next(bool wait, bool start = false)
    {
        string next;
        if (Phase == "focus") { Done++; next = Done >= Math.Max(1, _app.LongBreakEvery) ? "long" : "break"; }
        else { if (Phase == "long") Done = 0; next = "focus"; }
        bool auto = Auto(next);
        int secs = Math.Clamp(_app.FocusAutoWait, 0, 120);
        Begin(next, paused: !start && (!auto || (wait && secs > 0)));
        if (!start && auto && wait && secs > 0) _autoAt = DateTime.UtcNow.AddSeconds(secs);
    }

    // ---- session log: one line per focus session in focus-log.csv next to the settings; nothing leaves the PC ----
    public static string LogPath => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "focus-log.csv");

    void Log(string phase, string result)
    {
        if (!_app.FocusLog || phase != "focus") return;
        double planned = TotalSeconds / 60, real = (TotalSeconds - LeftSeconds) / 60;
        if (result == "finished") real = planned;
        if (real < 5 && result != "finished") return;                // v1.9.8 (user): only focus of 5 minutes or more counts
        try
        {
            bool fresh = !File.Exists(LogPath);
            using var w = new StreamWriter(LogPath, append: true);
            if (fresh) w.WriteLine("date,start,session,planned_min,real_min,result");
            w.WriteLine(string.Join(",", _phaseStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), _phaseStart.ToString("HH:mm", CultureInfo.InvariantCulture),
                Done + 1, Math.Round(planned).ToString(CultureInfo.InvariantCulture), Math.Round(real).ToString(CultureInfo.InvariantCulture), result));
        }
        catch { }
    }

    public record Entry(DateTime Start, int Session, int Planned, int Real, string Result);

    public static List<Entry> ReadLog()
    {
        var list = new List<Entry>();
        try
        {
            if (!File.Exists(LogPath)) return list;
            foreach (var line in File.ReadLines(LogPath).Skip(1))
            {
                var p = line.Split(',');
                if (p.Length < 6) continue;
                if (!DateTime.TryParseExact(p[0] + " " + p[1], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) continue;
                int.TryParse(p[2], out int s); int.TryParse(p[3], out int pl); int.TryParse(p[4], out int r);
                list.Add(new Entry(d, s, pl, r, p[5].Trim()));
            }
        }
        catch { }
        return list;
    }
}
