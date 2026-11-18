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
    DateTime _endsAt, _phaseStart;
    double _pausedLeft;

    /// <summary>Focus mode is on (user, 2026-11-18): the F-row belongs to the timer. Off = "idle", the normal lighting.</summary>
    public bool Active => Phase != "idle";
    /// <summary>The current phase has been started (false = focus mode on, waiting for Start: "ready").</summary>
    public bool Started { get; private set; }
    public bool Ready => Active && !Started;
    public bool Running => Active && !Paused;
    public double LeftSeconds => !Active ? 0 : Paused ? _pausedLeft : Math.Max(0, (_endsAt - DateTime.Now).TotalSeconds);
    public DateTime EndsAt => _endsAt;
    /// <summary>The focus session number in this cycle (1-based) shown as "session n of m".</summary>
    public int Session => Phase == "focus" ? Done + 1 : Math.Max(1, Done);

    double Minutes(string phase) => 60.0 * phase switch
    {
        "focus" => Math.Clamp(_app.FocusMin, 1, 180),
        "long" => Math.Clamp(_app.LongBreakMin, 1, 120),
        _ => Math.Clamp(_app.ShortBreakMin, 1, 60)
    };

    void Begin(string phase, bool paused)
    {
        Phase = phase; TotalSeconds = Minutes(phase); _phaseStart = DateTime.Now;
        Paused = paused; Started = !paused; _pausedLeft = TotalSeconds; _endsAt = DateTime.Now.AddSeconds(TotalSeconds);
    }

    /// <summary>Focus mode on: the first focus session waits for Start.</summary>
    public void TurnOn() { if (Active) return; Done = 0; Begin("focus", true); }

    /// <summary>Focus mode off: the timer stops and the F-row gets the normal lighting back.</summary>
    public void TurnOff()
    {
        if (!Active) return;
        if (Started) Log(Phase, "stopped");
        Phase = "idle"; Paused = false; Started = false; Done = 0;
    }

    /// <summary>Start / pause / resume (the Home card, tray and the "Focus timer" key all use this). With focus mode off it
    /// turns it on and starts the first session.</summary>
    public void Toggle()
    {
        if (!Active) { Done = 0; Begin("focus", false); return; }
        if (!Started) { Started = true; Paused = false; _phaseStart = DateTime.Now; _endsAt = DateTime.Now.AddSeconds(_pausedLeft); return; }
        if (Paused) { Paused = false; _endsAt = DateTime.Now.AddSeconds(_pausedLeft); }
        else { _pausedLeft = LeftSeconds; Paused = true; }
    }

    /// <summary>Ends the current phase early and goes on to the next (logged as skipped).</summary>
    public void Skip()
    {
        if (!Active) return;
        if (Started) Log(Phase, "skipped");
        Next(paused: !_app.FocusAutoNext);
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
        if (!Running || DateTime.Now < _endsAt) return "";
        string ended = Phase;
        Log(ended, "finished");
        Next(paused: !_app.FocusAutoNext);
        return ended;
    }

    void Next(bool paused)
    {
        if (Phase == "focus")
        {
            Done++;
            Begin(Done >= Math.Max(1, _app.LongBreakEvery) ? "long" : "break", paused);
        }
        else
        {
            if (Phase == "long") Done = 0;
            Begin("focus", paused);
        }
    }

    // ---- session log: one line per focus session in focus-log.csv next to the settings; nothing leaves the PC ----
    public static string LogPath => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "focus-log.csv");

    void Log(string phase, string result)
    {
        if (!_app.FocusLog || phase != "focus") return;
        double planned = TotalSeconds / 60, real = (TotalSeconds - LeftSeconds) / 60;
        if (result == "finished") real = planned;
        if (real < 0.5 && result != "finished") return;              // a start that was stopped at once isn't a session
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
