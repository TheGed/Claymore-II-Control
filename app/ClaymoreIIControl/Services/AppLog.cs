using System.IO;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.1: the app's own small log (ClaymoreIIControl.log next to the bridge log), for bug reports. Errors and
/// connection changes only — never keys, macros or typed text. 1 MB, then the previous megabyte moves to .log.old.</summary>
public static class AppLog
{
    static readonly object Gate = new();
    static readonly Dictionary<string, string> Last = new();

    public static string FilePath => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "ClaymoreIIControl.log");

    public static void Write(string msg)
    {
        try
        {
            lock (Gate)
            {
                string p = FilePath;
                var fi = new FileInfo(p);
                if (fi.Exists && fi.Length > 1_000_000) { try { File.Delete(p + ".old"); File.Move(p, p + ".old"); } catch { fi.Delete(); } }
                File.AppendAllText(p, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}{Environment.NewLine}");
            }
        }
        catch { }   // a log that can't be written must never stop the app
    }

    /// <summary>Writes only when the state named <paramref name="key"/> changes (e.g. "bridge", "openrgb"), so a polling
    /// loop doesn't fill the log.</summary>
    public static void Change(string key, string state)
    {
        lock (Gate) { if (Last.TryGetValue(key, out var old) && old == state) return; Last[key] = state; }
        Write(state);
    }
}
