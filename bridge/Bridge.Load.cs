// Claymore II Control bridge — v1.22 system load light (owner 2026-12-02): the number row (1..0) or the F-row
// (F1..F12) shows how busy the PC is as a bar, green -> yellow -> red, like the wheel's level bar.
// CPU = GetSystemTimes (the share of time not idle since the last reading); memory = GlobalMemoryStatusEx's
// dwMemoryLoad. Both are plain Windows numbers any user may read (no admin, no performance counters, no other
// devices). Read once a second only while [loadbar] on = true; the bar is drawn under the wheel's level bar, focus and
// flash, over the effect, painted keys and lock lights.
// Part of the ClaymoreIIBridge class (see ClaymoreIIBridge.cs).

using System;
using System.Runtime.InteropServices;

static partial class ClaymoreIIBridge
{
    [StructLayout(LayoutKind.Sequential)] struct FILETIME64 { public uint Low, High; public ulong V { get { return ((ulong)High << 32) | Low; } } }
    [StructLayout(LayoutKind.Sequential)]
    struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out FILETIME64 idle, out FILETIME64 kernel, out FILETIME64 user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

    static DateTime loadReadAt = DateTime.MinValue;
    static ulong loadIdle, loadTotal;                    // last GetSystemTimes reading (kernel time includes idle)
    static double loadLevel = -1;                        // 0..1 shown; -1 = not known yet
    static string loadKind = "";                         // source of loadLevel, to start fresh after a change

    static void PollLoad(DateTime now)
    {
        var s = cfg;
        if (!s.LoadOn) { if (loadLevel >= 0) { loadLevel = -1; loadKind = ""; dirty = true; } return; }
        if ((now - loadReadAt).TotalSeconds < 1) return;
        loadReadAt = now;
        double v = -1;
        try
        {
            if (s.LoadSource == "ram")
            {
                var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
                if (GlobalMemoryStatusEx(ref m)) v = m.dwMemoryLoad / 100.0;
            }
            else
            {
                FILETIME64 idle, kernel, user;
                if (GetSystemTimes(out idle, out kernel, out user))
                {
                    ulong total = kernel.V + user.V, dTotal = total - loadTotal, dIdle = idle.V - loadIdle;
                    bool first = loadTotal == 0 || loadKind != "cpu";
                    loadIdle = idle.V; loadTotal = total;
                    if (!first && dTotal > 0) v = 1.0 - Math.Min(1.0, (double)dIdle / dTotal);
                }
            }
        }
        catch { v = -1; }
        if (loadKind != s.LoadSource) { loadKind = s.LoadSource; loadLevel = -1; }
        if (v < 0) return;
        double next = loadLevel < 0 ? v : loadLevel * 0.5 + v * 0.5;   // a little smoothing, so one spike doesn't flicker
        if (loadLevel < 0 || Math.Abs(next - loadLevel) >= 0.01) { loadLevel = next; dirty = true; Wake(); }
    }

    static void DrawLoadBar(byte[] rgb, Settings s, int n)
    {
        double v = loadLevel;
        if (!s.LoadOn || v < 0) return;
        string[] row = s.LoadRow == "frow" ? FROW : NUM_ROW;
        double lit = Math.Max(0, Math.Min(1, v)) * row.Length;
        for (int k = 0; k < row.Length; k++)
        {
            double part = Math.Max(0, Math.Min(1, lit - k));
            double t = row.Length > 1 ? k / (double)(row.Length - 1) : 0;
            byte r = (byte)(t < 0.5 ? 510 * t : 255), g = (byte)(t < 0.5 ? 255 : 255 - 510 * (t - 0.5)), b = 0;   // green -> yellow -> red
            if (part <= 0) { r = g = b = 14; part = 1; }                 // the empty part of the bar: a faint grey
            Put(rgb, KeyIdx(row[k]), n, (byte)(r * part), (byte)(g * part), (byte)(b * part));
        }
    }
}
