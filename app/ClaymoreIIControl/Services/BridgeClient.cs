using System.Net;
using System.Net.Sockets;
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
    public int Lit { get; init; } = -1;
    public int Mic { get; init; } = -1;
}

/// <summary>Talks to ClaymoreIIBridge on 127.0.0.1:5570 (STATUS / FRAME / ONBOARD). Never blocks the UI for long.</summary>
public sealed class BridgeClient : IDisposable
{
    // v1.9.10: the UI test talks to the sandbox bridge on its own port (CLAYMORE_PORT, only with --uitest)
    static int Port => UiTestMode.On && int.TryParse(Environment.GetEnvironmentVariable("CLAYMORE_PORT"), out int p) && p > 1024 ? p : 5570;
    readonly UdpClient _udp = new(new IPEndPoint(IPAddress.Loopback, 0));
    readonly IPEndPoint _bridge = new(IPAddress.Loopback, Port);
    readonly SemaphoreSlim _gate = new(1, 1);

    async Task<string?> RequestAsync(string request, int timeoutMs = 400, bool wait = false)
    {
        if (!await _gate.WaitAsync(wait ? 1500 : 0)) return null;   // polls skip a tick while a request is in flight
        try
        {
            while (_udp.Available > 0) _udp.Receive(ref Unsafe.Any);   // drop stale replies
            string? key = ControlKey();
            if (key is null) return null;                                // bridge not started yet (or an old one)
            byte[] b = Encoding.ASCII.GetBytes(key + " " + request);
            await _udp.SendAsync(b, b.Length, _bridge);
            using var cts = new CancellationTokenSource(timeoutMs);
            var r = await _udp.ReceiveAsync(cts.Token);
            return Encoding.ASCII.GetString(r.Buffer);
        }
        catch (Exception) { return null; }
        finally { _gate.Release(); }
    }

    /// <summary>The bridge writes a new key to control.key at every start; requests without it are ignored. A run with
    /// CLAYMORE_DATA pointing elsewhere (screenshots) falls back to the normal folder's key.</summary>
    static string? ControlKey()
    {
        string own = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "control.key");
        string std = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaymoreIIControl", "control.key");
        foreach (var path in new[] { own, std })
            try { if (System.IO.File.Exists(path)) return System.IO.File.ReadAllText(path).Trim(); } catch { }
        return null;
    }

    static class Unsafe { public static IPEndPoint Any = new(IPAddress.Any, 0); }

    public async Task<BridgeStatus> StatusAsync()
    {
        string? r = await RequestAsync("STATUS");
        if (r is null || !r.StartsWith("STATUS")) return new(false, false, "right", -1, -1, false, "");
        var kv = r.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1)
                  .Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1]);
        int I(string k) => kv.TryGetValue(k, out var v) && int.TryParse(v, out int n) ? n : -1;
        return new(true, I("connected") == 1, kv.GetValueOrDefault("side", "right"), I("battery"), I("state"), I("blackout") == 1,
                   kv.GetValueOrDefault("version", ""), I("sync") == 1, kv.GetValueOrDefault("base", ""))
        {
            Firmware = kv.GetValueOrDefault("fw", "-") is var fw && fw != "-" ? fw : "",
            DongleFirmware = kv.GetValueOrDefault("dongle_fw", "-") is var dfw && dfw != "-" ? dfw : "",
            NumpadFirmware = kv.GetValueOrDefault("numpad_fw", "-") is var nfw && nfw != "-" ? nfw : "",
            Profiles = I("profiles"), Profile = I("profile"), OnboardFx = I("fx"), Idle = I("idle"), Saving = I("saving"),
            LowLevel = I("lowlevel"), Indicator = I("indicator"), Onboard = kv.GetValueOrDefault("onboard", "idle"),
            ShowingOnboard = I("show") == 1, IndicatorLeds = kv.GetValueOrDefault("indleds", "auto"),
            Usb = kv.GetValueOrDefault("usb", "-"), Mv = I("mv"), NoBattery = I("nobat") == 1, DonglePresent = I("dongle") == 1,
            Slot = I("slot"), Control = kv.GetValueOrDefault("control", "app"), Released = I("released") == 1, Audio = I("audio") == 1,
            App = kv.GetValueOrDefault("app", "-") is var app && app != "-" ? app : "",
            IdlePause = I("idlepause") == 1, Evening = kv.ContainsKey("evening") ? I("evening") : 100, Lit = I("lit"), Mic = I("mic"),
            LinkMs = I("link_ms"), LinkLost = I("link_lost"), LinkN = I("link_n"), LinkState = kv.GetValueOrDefault("link", "")
        };
    }

    /// <summary>Onboard memory: "SYNC", "SWITCH n" or "SHOW 1|0". Returns the bridge's reply, or null.</summary>
    public Task<string?> OnboardAsync(string command) => RequestAsync("ONBOARD " + command, 800, wait: true);

    /// <summary>Any other control command ("PAUSE 1|0", "KEYS"). Returns the bridge's reply, or null.</summary>
    public Task<string?> CommandAsync(string command) => RequestAsync(command, 800, wait: true);
    /// <summary>v1.9.11: a command that writes several reports to the keyboard (hardware key / macro): waits up to 3 s.</summary>
    public Task<string?> SlowCommandAsync(string command) => RequestAsync(command, 3000, wait: true);

    /// <summary>Current colours in key-table order (R,G,B per key), followed by the indicator bars; or null.</summary>
    public async Task<(string side, byte[] rgb)?> FrameAsync()
    {
        string? r = await RequestAsync("FRAME");
        if (r is null || !r.StartsWith("FRAME side=")) return null;
        var parts = r.Split(' ');
        if (parts.Length < 3) return null;
        string side = parts[1][5..];
        try { return (side, Convert.FromHexString(parts[2])); } catch { return null; }
    }

    public void Dispose() => _udp.Dispose();
}
