using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ClaymoreControl.Services;

public sealed record BridgeStatus(bool Reachable, bool Connected, string Side, int Battery, int BatteryState, bool Blackout, string Version,
    bool Sync = false, string Base = "");

/// <summary>Talks to ClaymoreBridge on 127.0.0.1:5570 (STATUS / FRAME). Never blocks the UI for long.</summary>
public sealed class BridgeClient : IDisposable
{
    const int Port = 5570;
    readonly UdpClient _udp = new(new IPEndPoint(IPAddress.Loopback, 0));
    readonly IPEndPoint _bridge = new(IPAddress.Loopback, Port);
    readonly SemaphoreSlim _gate = new(1, 1);

    async Task<string?> RequestAsync(string request, int timeoutMs = 400)
    {
        if (!await _gate.WaitAsync(0)) return null;          // a request is already in flight: skip this tick
        try
        {
            while (_udp.Available > 0) _udp.Receive(ref Unsafe.Any);   // drop stale replies
            byte[] b = Encoding.ASCII.GetBytes(request);
            await _udp.SendAsync(b, b.Length, _bridge);
            using var cts = new CancellationTokenSource(timeoutMs);
            var r = await _udp.ReceiveAsync(cts.Token);
            return Encoding.ASCII.GetString(r.Buffer);
        }
        catch (Exception) { return null; }
        finally { _gate.Release(); }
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
                   kv.GetValueOrDefault("version", ""), I("sync") == 1, kv.GetValueOrDefault("base", ""));
    }

    /// <summary>Current key colours in key-table order (R,G,B per key), or null.</summary>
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
