using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClaymoreIIControl.Services;

/// <summary>
/// Minimal OpenRGB SDK client (127.0.0.1:6742) used only to add/remove the Claymore II as an E1.31 device in
/// the user's OpenRGB and give it a 21 x 7 matrix. It never touches other devices. No admin rights needed:
/// OpenRGB 1.1 accepts settings changes from local clients.
/// </summary>
public sealed class OpenRGBClient : IDisposable
{
    public const string DeviceName = "ASUS ROG Claymore II";
    const int Width = 21, Height = 7;
    readonly TcpClient _tcp = new();
    NetworkStream _s = null!;
    uint _ver;

    public static async Task<OpenRGBClient?> ConnectAsync(uint protocol)
    {
        var c = new OpenRGBClient();
        try
        {
            using var cts = new CancellationTokenSource(1500);
            await c._tcp.ConnectAsync("127.0.0.1", 6742, cts.Token);
            c._s = c._tcp.GetStream(); c._s.ReadTimeout = 5000;
            c.Send(0, 40, BitConverter.GetBytes(protocol));
            c._ver = Math.Min(protocol, BitConverter.ToUInt32(c.Wait(40)));
            c.Send(0, 50, Encoding.ASCII.GetBytes("Claymore II Control\0"));
            if (protocol >= 6)
            {
                c.Send(0, 52, BitConverter.GetBytes((1u << 0) | (1u << 4) | (1u << 16)));   // RGB + settings, local client
                c.Wait(53);
            }
            AppLog.Change("openrgb", "OpenRGB SDK server connected (protocol " + c._ver + ")");
            return c;
        }
        catch (Exception e) { AppLog.Change("openrgb", "OpenRGB SDK server not reachable on 127.0.0.1:6742 (" + e.GetType().Name + ")"); c.Dispose(); return null; }
    }

    void Send(uint dev, uint id, byte[]? data = null)
    {
        data ??= [];
        var b = new byte[16 + data.Length];
        "ORGB"u8.CopyTo(b);
        BitConverter.GetBytes(dev).CopyTo(b, 4); BitConverter.GetBytes(id).CopyTo(b, 8);
        BitConverter.GetBytes((uint)data.Length).CopyTo(b, 12); data.CopyTo(b, 16);
        _s.Write(b);
    }

    byte[] Exact(int n) { var b = new byte[n]; _s.ReadExactly(b); return b; }

    byte[] Wait(uint id)
    {
        for (int tries = 0; ; tries++)
        {
            if (tries > 1000) throw new IOException("OpenRGB didn't answer.");   // v2.0.4 (Neon review #10): no endless other packets
            var h = Exact(16);
            if (h[0] != 'O' || h[1] != 'R' || h[2] != 'G' || h[3] != 'B') throw new IOException("Not an OpenRGB server.");
            uint size = BitConverter.ToUInt32(h, 12);
            // v1.9.14 (Kaan's PR #3): whatever listens on 6742 can't make us allocate gigabytes
            if (size > 16 * 1024 * 1024) throw new IOException("OpenRGB sent an oversized packet.");
            var body = Exact((int)size);
            if (BitConverter.ToUInt32(h, 8) == id) return body;
        }
    }

    JsonNode? GetSettings(string key)
    {
        Send(0, 250, Encoding.UTF8.GetBytes(key + "\0"));
        string s = Encoding.UTF8.GetString(Wait(250)).TrimEnd('\0');
        return string.IsNullOrWhiteSpace(s) ? null : JsonNode.Parse(s);
    }

    /// <summary>Apply a settings section and save it to OpenRGB's config file; returns true once a read-back matches.</summary>
    bool SetSettings(string key, JsonNode value)
    {
        string json = value.ToJsonString();
        var o = new JsonObject { [key] = JsonNode.Parse(json) };
        Send(0, 253, Encoding.UTF8.GetBytes(o.ToJsonString() + "\0"));
        Thread.Sleep(300);                                         // let OpenRGB apply it before saving
        Send(0, 254);                                              // save to disk
        Thread.Sleep(300);
        return GetSettings(key)?.ToJsonString() == json;
    }

    public bool IsConfigured()
    {
        var devs = GetSettings("E131Devices")?["devices"] as JsonArray;
        return devs?.Any(IsOurs) == true;
    }

    /// <summary>v2.0.3 (review M13): the E1.31 entry this app adds: our name, this PC (127.0.0.1), universe 1 and the
    /// keyboard's 147 LEDs. A same-named entry with other values belongs to someone else and is left alone.</summary>
    static bool IsOurs(JsonNode? d)
    {
        try
        {
            return d is JsonObject o && (string?)o["name"] == DeviceName && (string?)o["ip"] == "127.0.0.1"
                && (int?)o["start_universe"] == 1 && (int?)o["num_leds"] == Width * Height;
        }
        catch { return false; }                                   // a value of another type: not ours
    }

    /// <summary>Adds the E1.31 device (if missing) and rescans. Returns true if it was added.</summary>
    public bool AddDevice()
    {
        var cfg = GetSettings("E131Devices") as JsonObject ?? new JsonObject();
        if (cfg["devices"] is not JsonArray devs) { devs = new JsonArray(); cfg["devices"] = devs; }
        if (devs.Any(IsOurs)) return false;
        devs.Add(new JsonObject
        {
            ["name"] = DeviceName, ["ip"] = "127.0.0.1", ["num_leds"] = Width * Height, ["start_universe"] = 1,
            ["start_channel"] = 1, ["universe_size"] = 512, ["keepalive_time"] = 1000
        });
        SetSettings("E131Devices", cfg);
        Send(0, 140);                                              // rescan
        return true;
    }

    public bool RemoveDevice()
    {
        var cfg = GetSettings("E131Devices") as JsonObject;
        if (cfg?["devices"] is not JsonArray devs) return false;
        var hit = devs.Where(IsOurs).ToList();   // v2.0.3 (review M13): only the entry this app made, never another device with the same name
        if (hit.Count == 0) return false;
        foreach (var h in hit) devs.Remove(h);
        SetSettings("E131Devices", cfg);
        Send(0, 140);
        return true;
    }

    /// <summary>Index and protocol-5 controller blob of the Claymore device, or (-1, null).</summary>
    (int, byte[]?) Find()
    {
        Send(0, 0); uint n = BitConverter.ToUInt32(Wait(0));
        for (uint i = 0; i < n; i++)
        {
            Send(i, 1, BitConverter.GetBytes(_ver));
            var d = Wait(1);
            if (d.Length < 10) throw new IOException("OpenRGB sent a short device packet.");   // v2.0.4 (Neon review #10)
            int l = BitConverter.ToUInt16(d, 8);
            if (l >= 1 && 10 + l - 1 <= d.Length && Encoding.UTF8.GetString(d, 10, l - 1) == DeviceName) return ((int)i, d);
        }
        return (-1, null);
    }

    public bool DeviceVisible() => Find().Item1 >= 0;

    /// <summary>Gives zone 0 a 21 x 7 matrix (row-major, LED i at cell i). Needs a protocol-5 connection.</summary>
    public bool ConfigureMatrix()
    {
        // v2.0.4 (Neon review #10): a device packet shorter than its own fields say is "not ours", not a crash
        try { return ConfigureMatrixCore(); }
        catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException) { return false; }
    }

    bool ConfigureMatrixCore()
    {
        var (idx, d) = Find();
        if (idx < 0 || d is null) return false;
        int o = 8;
        int U16() { int v = BitConverter.ToUInt16(d, o); o += 2; return v; }
        void Str() { int n = U16(); o += n; }
        for (int i = 0; i < 6; i++) Str();
        int modes = U16(); o += 4;
        for (int m = 0; m < modes; m++) { Str(); o += 48; int nc = U16(); o += 4 * nc; }
        U16();                                                    // zone count
        int nameStart = o; int nl = U16(); var zname = d[(nameStart + 2)..(nameStart + 2 + nl)]; o = nameStart + 2 + nl;
        int type = BitConverter.ToInt32(d, o); uint min = BitConverter.ToUInt32(d, o + 4), max = BitConverter.ToUInt32(d, o + 8), count = BitConverter.ToUInt32(d, o + 12);
        o += 16; int ml = U16(); o += ml;
        int segs = U16(); for (int sg = 0; sg < segs; sg++) { Str(); o += 12; }
        uint flags = BitConverter.ToUInt32(d, o);
        if ((flags & (1u << 4)) == 0) return false;               // zone doesn't allow a manual matrix
        if (count != Width * Height) return false;                // v2.0.3 (review M13): not our 147-LED device
        if (type == 2 && ml > 0) return true;                     // already a matrix

        using var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        w.Write(0);                                              // zone index
        w.Write((ushort)zname.Length); w.Write(zname);
        w.Write(2); w.Write(min); w.Write(max); w.Write(count);  // type = matrix
        w.Write((ushort)(8 + 4 * Width * Height)); w.Write((uint)Height); w.Write((uint)Width);
        for (uint i = 0; i < Width * Height; i++) w.Write(i);
        w.Write((ushort)0);                                      // no segments
        w.Write(flags | (1u << 14) | (1u << 15));                // configured type + matrix map
        var body = ms.ToArray();
        var payload = new byte[4 + body.Length];
        BitConverter.GetBytes((uint)payload.Length).CopyTo(payload, 0); body.CopyTo(payload, 4);
        Send((uint)idx, 1003, payload);
        return true;
    }

    public void Dispose() { try { _tcp.Dispose(); } catch { } }
}
