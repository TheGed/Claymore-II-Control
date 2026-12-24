using System.IO;
using System.IO.Pipes;
using System.Text;

namespace ClaymoreIIControl.Services;

public sealed record BridgeStatus(bool Reachable, bool Connected, string Side, int Battery, int BatteryState, bool Blackout, string Version,
    bool Sync = false, string Base = "")
{
    // read back from the keyboard (-1 = not reported)
    public string Firmware { get; init; } = "";
    /// <summary>v1.9.3: dongle firmware (read while on the dongle, kept after) and numpad firmware; "" = unknown</summary>
    public string DongleFirmware { get; init; } = "";
    public string NumpadFirmware { get; init; } = "";
    /// <summary>v1.24: the numpad byte the keyboard reported (-1 = not read yet): the side is confirmed, not remembered.</summary>
    public int SideRaw { get; init; } = -1;
    public int Profiles { get; init; } = -1;
    public int Profile { get; init; } = -1;
    public int OnboardFx { get; init; } = -1;
    public int Idle { get; init; } = -1;
    public int Saving { get; init; } = -1;
    public int LowLevel { get; init; } = -1;
    public int Indicator { get; init; } = -1;
    public string Onboard { get; init; } = "idle";      // idle | syncing | done:n | error:text
    public bool ShowingOnboard { get; init; }
    public string IndicatorLeds { get; init; } = "auto"; // "auto" (guessed) or the ids found by the indicator test
    public int Slot { get; init; } = -1;
    public bool DonglePresent { get; init; }           // v1.9.2: dongle plugged in too (on standby while the cable is used)
    public bool NoBattery { get; init; }                // v1.9.5: cable in + battery voltage 0 = no battery connected (verified D5)
    public int Mv { get; init; } = -1;                  // battery voltage in mV, -1 = not reported (v1.9.2, meaning unverified)
    public string Usb { get; init; } = "-";             // wired | dongle | - (v1.9.1)
    public int LinkMs { get; init; } = -1;              // v1.9.6: median answer time of the keyboard's status query (ms)
    public int LinkLost { get; init; } = -1;            // v1.9.6: % of the last LinkN queries without an answer
    public int LinkN { get; init; }
    public string LinkState { get; init; } = "";        // v1.9.11: cable | up | wait (settling) | down (keyboard asleep) | unknown | none
    public string Control { get; init; } = "app";       // app | onboard (onboard-memory mode)                 // profile in use now (an app rule can differ from the keyboard's)
    public bool Audio { get; init; }                     // v1.9.4: the sound meter effect is reading the output level
    public bool Released { get; init; }                  // v1.9.4: the bridge let go of the keyboard for a firmware update
    public string App { get; init; } = "";               // program whose app rule is active right now ("" = none)
    // v1.9.18: the sleep timer has the lights off, evening dimming now (100 = none), how lit the last frame was (0..100,
    // -1 unknown), microphone mute (1 muted, 0 not, -1 unknown / no mic key)
    public bool IdlePause { get; init; }
    public int Evening { get; init; } = 100;
    /// <summary>v2.0.7: the dongle brightness in effect now (100 = not dimmed).</summary>
    public int DongleDim { get; init; } = 100;
    public int Lit { get; init; } = -1;
    public int Mic { get; init; } = -1;
    public string Lang { get; init; } = "";              // v1.12 F3: culture name of the input language in front ("" = off / unknown)
}

/// <summary>v1.10 (review D1): talks to ClaymoreIIBridge over its named pipe (this Windows user only; CurrentUserOnly
/// also checks that the pipe really belongs to this user). One request at a time gets one reply line; between replies
/// the bridge pushes "EVENT ..." lines (status changed, preview frame, focus key, profile), raised as the events below
/// on a background thread. A keeper task connects, reads, and tries again every 2 s while the bridge is gone. Never
/// blocks the UI for long: a request while not connected returns null at once.</summary>
public sealed class BridgeClient : IDisposable
{
    /// <summary>The bridge's pipe; the UI test talks to its sandbox bridge (CLAYMORE_PORT = sandbox id, --uitest only).</summary>
    static string PipeName
    {
        get
        {
            string sid = System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value;
            string box = UiTestMode.On && int.TryParse(Environment.GetEnvironmentVariable("CLAYMORE_PORT"), out int p) && p > 1024 ? "-sandbox-" + p : "";
            return "ClaymoreIIControl-" + sid + box;
        }
    }

    readonly SemaphoreSlim _gate = new(1, 1), _write = new(1, 1);
    readonly CancellationTokenSource _stop = new();
    readonly object _lock = new();
    NamedPipeClientStream? _pipe;
    StreamWriter? _w;
    TaskCompletionSource<string?>? _pending;
    int _skip;                     // late replies to drop (a request that timed out still gets its answer later)
    volatile bool _watchFrames;

    /// <summary>Pushed by the bridge when its status changed (and once after connecting). Background thread.</summary>
    public event Action<BridgeStatus>? StatusPushed;
    /// <summary>The live frame while <see cref="WatchFrames"/> is on (~15 a second at most). Background thread.</summary>
    public event Action<string, byte[]>? FramePushed;
    /// <summary>A focus-timer key job ran on the keyboard. Background thread.</summary>
    public event Action? FocusKeyPushed;
    /// <summary>The profile in use changed (keyboard key, app rule). Background thread.</summary>
    public event Action? ProfilePushed;
    /// <summary>v2.0.0: Pause held 3 s switched macros and key assignments (true = on). Background thread.</summary>
    public event Action<bool>? PanicPushed;
    /// <summary>true = connected to the bridge, false = the connection ended (bridge stopped / crashed). Background thread.</summary>
    public event Action<bool>? ConnectionChanged;

    public bool IsConnected => _w is not null;

    public BridgeClient() => _ = Task.Run(KeepConnected);

    async Task KeepConnected()
    {
        while (!_stop.IsCancellationRequested)
        {
            var p = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try { await p.ConnectAsync(500, _stop.Token); }
            catch
            {
                p.Dispose();
                try { await Task.Delay(2000, _stop.Token); } catch { return; }
                continue;
            }
            var enc = new UTF8Encoding(false);
            lock (_lock) { _pipe = p; _skip = 0; _w = new StreamWriter(p, enc) { NewLine = "\n", AutoFlush = true }; }
            if (_watchFrames) await WriteAsync("WATCH FRAME 1");
            ConnectionChanged?.Invoke(true);
            try
            {
                using var r = new StreamReader(p, enc);
                while (await r.ReadLineAsync(_stop.Token) is string line) Handle(line);
            }
            catch { }
            TaskCompletionSource<string?>? pend;
            lock (_lock) { _w = null; _pipe = null; pend = _pending; }
            pend?.TrySetResult(null);
            try { p.Dispose(); } catch { }
            if (_stop.IsCancellationRequested) return;
            ConnectionChanged?.Invoke(false);
            try { await Task.Delay(1000, _stop.Token); } catch { return; }
        }
    }

    void Handle(string line)
    {
        if (line.StartsWith("EVENT ", StringComparison.Ordinal))
        {
            string ev = line[6..];
            try
            {
                if (ev.StartsWith("STATUS", StringComparison.Ordinal)) StatusPushed?.Invoke(ParseStatus(ev));
                else if (ev.StartsWith("FRAME ", StringComparison.Ordinal)) { if (ParseFrame(ev) is { } f) FramePushed?.Invoke(f.side, f.rgb); }
                else if (ev == "FOCUSKEY") FocusKeyPushed?.Invoke();
                else if (ev == "PROFILE") ProfilePushed?.Invoke();
                else if (ev.StartsWith("PANIC ", StringComparison.Ordinal)) PanicPushed?.Invoke(ev.EndsWith(" on", StringComparison.Ordinal));
            }
            catch (Exception x) { AppLog.Write("Bridge event failed: " + x.Message); }
            return;
        }
        if (line == "WATCH ok") return;
        TaskCompletionSource<string?>? pend;
        lock (_lock)
        {
            // v1.24: a reply that starts with the asked command's word (STATUS, FRAME, …) is the answer even while an
            // older late reply is still expected - otherwise one slow answer shifted every later STATUS by one and the
            // app said "not answering" for good although the helper answered every time
            bool ours = _pending is not null && _pendingCmd.Length > 0 && line.StartsWith(_pendingCmd, StringComparison.Ordinal);
            if (ours) _skip = 0;
            else if (_skip > 0) { _skip--; return; }
            pend = _pending; _pending = null;
        }
        pend?.TrySetResult(line);
    }

    async Task<bool> WriteAsync(string line)
    {
        var w = _w;
        if (w is null) return false;
        await _write.WaitAsync();
        try { await w.WriteLineAsync(line.Replace('\r', ' ').Replace('\n', ' ')); return true; }
        catch { return false; }
        finally { _write.Release(); }
    }

    string _pendingCmd = "";

    async Task<string?> RequestAsync(string request, int timeoutMs = 1000, bool wait = false)
    {
        if (_w is null) return null;                                 // bridge not running (yet)
        if (!await _gate.WaitAsync(wait ? 1500 : 0)) return null;    // status asks skip while a request is in flight
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            lock (_lock) { _pending = tcs; _pendingCmd = request.Split(' ', 2)[0] is var c && c is "STATUS" or "FRAME" or "LAYERS" or "KEYS" ? c : ""; }
            if (!await WriteAsync(request)) return null;
            if (await Task.WhenAny(tcs.Task, Task.Delay(timeoutMs)) == tcs.Task) return tcs.Task.Result;
            lock (_lock) { if (_pending == tcs) { _pending = null; if (_w is not null) _skip++; } }
            return null;
        }
        catch (Exception) { return null; }
        finally { lock (_lock) { if (_pending == tcs) _pending = null; } _gate.Release(); }
    }

    /// <summary>Live preview frames on / off (the bridge pushes them only while on).</summary>
    public void WatchFrames(bool on)
    {
        if (_watchFrames == on) return;
        _watchFrames = on;
        _ = WriteAsync(on ? "WATCH FRAME 1" : "WATCH FRAME 0");
    }

    public async Task<BridgeStatus> StatusAsync()
    {
        string? r = await RequestAsync("STATUS");
        return r is null || !r.StartsWith("STATUS") ? new(false, false, "right", -1, -1, false, "") : ParseStatus(r);
    }

    static BridgeStatus ParseStatus(string r)
    {
        var kv = new Dictionary<string, string>();
        foreach (var p in r.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1))
            if (p.Split('=', 2) is { Length: 2 } a) kv[a[0]] = a[1];
        int I(string k) => kv.TryGetValue(k, out var v) && int.TryParse(v, out int n) ? n : -1;
        return new(true, I("connected") == 1, kv.GetValueOrDefault("side", "right"), I("battery"), I("state"), I("blackout") == 1,
                   kv.GetValueOrDefault("version", ""), I("sync") == 1, kv.GetValueOrDefault("base", ""))
        {
            Firmware = kv.GetValueOrDefault("fw", "-") is var fw && fw != "-" ? fw : "",
            DongleFirmware = kv.GetValueOrDefault("dongle_fw", "-") is var dfw && dfw != "-" ? dfw : "",
            NumpadFirmware = kv.GetValueOrDefault("numpad_fw", "-") is var nfw && nfw != "-" ? nfw : "",
            SideRaw = I("sideraw"), Profiles = I("profiles"), Profile = I("profile"), OnboardFx = I("fx"), Idle = I("idle"), Saving = I("saving"),
            LowLevel = I("lowlevel"), Indicator = I("indicator"), Onboard = kv.GetValueOrDefault("onboard", "idle"),
            ShowingOnboard = I("show") == 1, IndicatorLeds = kv.GetValueOrDefault("indleds", "auto"),
            Usb = kv.GetValueOrDefault("usb", "-"), Mv = I("mv"), NoBattery = I("nobat") == 1, DonglePresent = I("dongle") == 1,
            Slot = I("slot"), Control = kv.GetValueOrDefault("control", "app"), Released = I("released") == 1, Audio = I("audio") == 1,
            App = kv.GetValueOrDefault("app", "-") is var app && app != "-" ? app : "",
            IdlePause = I("idlepause") == 1, Evening = kv.ContainsKey("evening") ? I("evening") : 100, DongleDim = kv.ContainsKey("dongledim") ? I("dongledim") : 100, Lit = I("lit"), Mic = I("mic"), Lang = kv.GetValueOrDefault("lang", "-") is var lg && lg != "-" ? lg : "",
            LinkMs = I("link_ms"), LinkLost = I("link_lost"), LinkN = I("link_n"), LinkState = kv.GetValueOrDefault("link", "")
        };
    }

    /// <summary>Onboard memory: "SYNC", "SWITCH n" or "SHOW 1|0". Returns the bridge's reply, or null.</summary>
    public Task<string?> OnboardAsync(string command) => RequestAsync("ONBOARD " + command, 1500, wait: true);

    /// <summary>Any other control command ("PAUSE 1|0", "KEYS"). Returns the bridge's reply, or null.</summary>
    public Task<string?> CommandAsync(string command) => RequestAsync(command, 1500, wait: true);
    /// <summary>v1.9.11: a command that writes several reports to the keyboard (hardware key / macro): waits up to 3 s.</summary>
    public Task<string?> SlowCommandAsync(string command) => RequestAsync(command, 3000, wait: true);

    /// <summary>Current colours in key-table order (R,G,B per key), followed by the indicator bars; or null.</summary>
    public async Task<(string side, byte[] rgb)?> FrameAsync()
    {
        string? r = await RequestAsync("FRAME");
        return r is null ? null : ParseFrame(r);
    }

    static (string side, byte[] rgb)? ParseFrame(string r)
    {
        if (!r.StartsWith("FRAME side=")) return null;
        var parts = r.Split(' ');
        if (parts.Length < 3) return null;
        try { return (parts[1][5..], Convert.FromHexString(parts[2])); } catch { return null; }
    }

    public void Dispose()
    {
        _stop.Cancel();
        lock (_lock) { try { _pipe?.Dispose(); } catch { } _w = null; }
    }
}
