using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.1 Settings › More › "Save logs for a bug report…": one zip for a GitHub issue with the bridge and app
/// logs (cleaned), the settings without keys/macros and a short summary. Never included: keyboard-check.txt,
/// ClaymoreKeys.log, key sets, [keys] / [special] / [macros] — anything that shows pressed keys or typed text.
/// Program names from app rules become app1.exe, app2.exe…; the user folder becomes %USERPROFILE% (user decisions).</summary>
public partial class MainWindow
{
    static readonly string[] LogFiles = { "ClaymoreIIBridge.log", "ClaymoreIIBridge.log.old", "ClaymoreIIControl.log", "ClaymoreIIControl.log.old" };
    static readonly string[] DroppedIniSections = { "keys", "special", "macros", "hold" };

    /// <summary>Lines that could tell which key was pressed are dropped outright (none of today's bridge lines match;
    /// this guards against an older or future log line).</summary>
    static readonly Regex KeyLine = new(@"\b(LEARN|key ?press(es|ed)?|pressed|typed|keystroke|keydown|keyup|vk ?=|scan ?code|Combo|Panic key|Hardware key)\b", RegexOptions.IgnoreCase);

    /// <summary>Hides program names, the user folder, the user and PC name in any text going into the zip.</summary>
    sealed class Scrubber
    {
        readonly Dictionary<string, string> _exe = new(StringComparer.OrdinalIgnoreCase);
        readonly List<(Regex re, string to)> _fixed = new();

        public Scrubber()
        {
            // program names from the app rules first (they may contain spaces), then any other *.exe seen in the text
            try
            {
                foreach (var l in File.ReadAllLines(Path.Combine(DataDir, "Apps.ini")))
                    if (l.TrimStart().StartsWith('[') && l.Contains(']')) Exe(l.Trim().TrimStart('[').Split(']')[0].Trim());
            }
            catch { }
            string prof = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (prof.Length > 3)
            {
                _fixed.Add((new Regex(Regex.Escape(prof), RegexOptions.IgnoreCase), "%USERPROFILE%"));
                _fixed.Add((new Regex(Regex.Escape(prof.Replace(@"\", @"\\")), RegexOptions.IgnoreCase), "%USERPROFILE%"));   // as written in app.json
            }
            _fixed.Add((new Regex(@"(?<=\\Users\\)[^\\/\s""']+", RegexOptions.IgnoreCase), "<user>"));   // any other C:\Users\<name>
            if (Environment.UserName.Length >= 3) _fixed.Add((new Regex(@"\b" + Regex.Escape(Environment.UserName) + @"\b", RegexOptions.IgnoreCase), "<user>"));
            if (Environment.MachineName.Length >= 3) _fixed.Add((new Regex(@"\b" + Regex.Escape(Environment.MachineName) + @"\b", RegexOptions.IgnoreCase), "<pc>"));
        }

        string Exe(string name)
        {
            if (name.Length == 0 || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return name;
            if (name.StartsWith("Claymore", StringComparison.OrdinalIgnoreCase) || name.StartsWith("OpenRGB", StringComparison.OrdinalIgnoreCase)
                || (_exe.ContainsValue(name.ToLowerInvariant()))) return name;   // ours, or already hidden (app1.exe…)
            if (!_exe.TryGetValue(name, out var to)) _exe[name] = to = $"app{_exe.Count + 1}.exe";
            return to;
        }

        public string Clean(string text)
        {
            foreach (var (re, to) in _fixed) text = re.Replace(text, to);
            foreach (var name in _exe.Keys.OrderByDescending(k => k.Length).ToList())
            {
                text = Regex.Replace(text, Regex.Escape(name), _exe[name], RegexOptions.IgnoreCase);
                string stem = name[..^4];   // "<Exe> look", Games\<exe>.ini
                if (stem.Length >= 3) text = Regex.Replace(text, @"(?<![\w])" + Regex.Escape(stem) + @"(?![\w])", _exe[name][..^4], RegexOptions.IgnoreCase);
            }
            // v1.20 (review SEC-11): the bridge's "App rule -> <name>.exe" line may hold spaces and any letters; elsewhere
            // any run of file-name characters before ".exe" (not only ASCII: "oyun_adı.exe")
            text = Regex.Replace(text, @"(?<=App rule -> ).+?\.exe\b", m => Exe(m.Value), RegexOptions.IgnoreCase);
            return Regex.Replace(text, @"[^\s\\/:*?""<>|()\[\]=,;']+\.exe\b", m => Exe(m.Value), RegexOptions.IgnoreCase);
        }
    }

    /// <summary>A bridge or app log, cleaned: key lines dropped, Fn + number reworded, macro errors without details,
    /// device paths cut to vendor/product.</summary>
    static string CleanLog(string text, Scrubber s)
    {
        var sb = new StringBuilder();
        foreach (var raw in text.Split('\n'))
        {
            string l = raw.TrimEnd('\r');
            if (l.Length == 0 || KeyLine.IsMatch(l)) continue;
            l = Regex.Replace(l, @"Fn \+ \d+: profile -> (\d+)", "Profile -> $1 (switched on the keyboard)");
            l = Regex.Replace(l, @"Macro failed:.*$", "Macro failed (details left out)");
            l = Regex.Replace(l, @"Pairing data: keyboard .*?(\((same|DIFFERENT)\))?$", "Pairing data: (hidden) $1");   // v2.0.4 (Neon review #14): the dongle's RF pairing bytes stay out
            l = Regex.Replace(l, @"(hid#vid_[0-9a-f]{4}&pid_[0-9a-f]{4}(&mi_[0-9a-f]{2})?(&col[0-9a-f]{2})?)#\S*", "$1#…", RegexOptions.IgnoreCase);
            sb.Append(s.Clean(l)).Append("\r\n");
        }
        return sb.ToString();
    }

    /// <summary>The settings file without the sections that hold keys, macros and special-key actions.</summary>
    static string CleanIni(string text, Scrubber s)
    {
        var sb = new StringBuilder(); bool skip = false;
        foreach (var raw in text.Split('\n'))
        {
            string l = raw.TrimEnd('\r'), t = l.Trim();
            if (t.StartsWith('[') && t.Contains(']'))
            {
                skip = DroppedIniSections.Contains(t[1..t.IndexOf(']')].Trim().ToLowerInvariant());
                if (skip) { sb.Append(t).Append("\r\n; (left out: keys and macros)\r\n"); continue; }
            }
            if (!skip) sb.Append(s.Clean(l)).Append("\r\n");
        }
        return sb.ToString();
    }

    static string ReadShared(string path)
    {
        using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var r = new StreamReader(f);
        return r.ReadToEnd();
    }

    static string WindowsVersion()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            string name = k?.GetValue("ProductName") as string ?? "Windows";
            int build = int.TryParse(k?.GetValue("CurrentBuild") as string, out int b) ? b : Environment.OSVersion.Version.Build;
            if (build >= 22000) name = name.Replace("Windows 10", "Windows 11");   // the registry still says 10 on 11
            return $"{name} {k?.GetValue("DisplayVersion")} (build {build}.{k?.GetValue("UBR")})";
        }
        catch { return Environment.OSVersion.VersionString; }
    }

    internal async Task WriteLogExport(string zipPath)
    {
        FlushPending();
        var st = await _bridge.StatusAsync();
        var s = new Scrubber();
        var head = new StringBuilder();
        head.Append("Claymore II Control: logs for a bug report\r\n");
        head.Append($"Saved:     {DateTime.Now:yyyy-MM-dd HH:mm}\r\n");
        head.Append($"App:       {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}{(AppSettings.IsPortable ? " (portable)" : "")}\r\n");
        head.Append($"Bridge:    {(st.Reachable ? st.Version : "not answering")}\r\n");
        head.Append($"Windows:   {WindowsVersion()}\r\n");
        head.Append($"Keyboard:  {(!st.Reachable ? "unknown" : st.Connected ? "connected, " + (st.Usb == "-" ? "wired or dongle unknown" : st.Usb) : "not found")}" +
                    $"{(st.Firmware.Length > 0 ? ", firmware " + st.Firmware : "")}\r\n");
        head.Append($"Numpad:    {(st.Reachable ? st.Side : "unknown")}\r\n");
        head.Append($"Control:   {(st.Reachable ? st.Control : "unknown")}{(st.Reachable && st.Control == "app" ? ", lighting " + st.Base : "")}\r\n");
        head.Append("\r\nNot included: pressed keys, macros, typed text, the keyboard check, key sets.\r\n");
        head.Append("Program names are shown as app1.exe, app2.exe…, apps that sent notifications as notify1, notify2…; your user folder as %USERPROFILE%.\r\n");

        string tmp = zipPath + ".tmp";
        File.Delete(tmp);
        using (var z = ZipFile.Open(tmp, ZipArchiveMode.Create))
        {
            void Add(string name, string text) { using var w = new StreamWriter(z.CreateEntry(name).Open(), new UTF8Encoding(false)); w.Write(text); }
            var files = new StringBuilder();
            foreach (var f in LogFiles)
            {
                string p = Path.Combine(DataDir, f);
                if (!File.Exists(p)) continue;
                try { Add("logs/" + f, CleanLog(ReadShared(p), s)); files.Append("  logs/" + f + "\r\n"); }
                catch (Exception e) { files.Append($"  logs/{f}: couldn't read ({e.GetType().Name})\r\n"); }
            }
            foreach (var (f, ini) in new[] { ("ClaymoreIIBridge.ini", true), ("app.json", false) })
            {
                string p = Path.Combine(DataDir, f);
                if (!File.Exists(p)) continue;
                try
                {
                    string t = ReadShared(p);
                    // v1.9.4: a user's own Google client (Drive backup) stays out of bug reports
                    if (!ini) t = System.Text.RegularExpressions.Regex.Replace(t, "\"(DriveClientId|DriveClientSecret|DriveClientSecretEnc)\":\"[^\"]*\"", "\"$1\":\"(hidden)\"");
                    if (!ini) t = HideAppNames(t);   // v1.9.15 (review S3)
                    Add("settings/" + f, ini ? CleanIni(t, s) : s.Clean(t)); files.Append("  settings/" + f + "\r\n");
                }
                catch (Exception e) { files.Append($"  settings/{f}: couldn't read ({e.GetType().Name})\r\n"); }
            }
            Add("README.txt", head + "\r\nFiles:\r\n" + files);
        }
        File.Move(tmp, zipPath, true);
    }

    /// <summary>v1.9.15 (review S3): app.json holds the names of apps that sent notifications (NotifySeen / NotifyApps)
    /// and the Lock me in programs; in a bug report they become notify1, notify2… and a count.</summary>
    static string HideAppNames(string json)
    {
        try
        {
            if (System.Text.Json.Nodes.JsonNode.Parse(json) is not System.Text.Json.Nodes.JsonObject o) return json;
            // v2.0.4 (Neon review #16): the user's own Google client, whatever the spacing of the file
            foreach (var key in new[] { "DriveClientId", "DriveClientSecret", "DriveClientSecretEnc" })
                if (o[key] is not null) o[key] = "(hidden)";
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string Alias(string? v) { v ??= ""; if (!map.TryGetValue(v, out var a)) map[v] = a = "notify" + (map.Count + 1); return a; }
            if (o["NotifySeen"] is System.Text.Json.Nodes.JsonObject seen)
            {
                var n = new System.Text.Json.Nodes.JsonObject();
                foreach (var kv in seen) { string a = Alias(kv.Key); n[a] = a; }
                o["NotifySeen"] = n;
            }
            if (o["NotifyApps"] is System.Text.Json.Nodes.JsonArray apps)
                foreach (var a in apps.OfType<System.Text.Json.Nodes.JsonObject>())
                { string al = Alias(a["Id"]?.ToString()); a["Id"] = al; a["Name"] = al; }
            if (o["LockApps"] is System.Text.Json.Nodes.JsonArray lk) o["LockApps"] = $"({lk.Count} programs)";
            return o.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        }
        catch { return "(app.json could not be read and was left out)"; }
    }

    internal async void SaveLogs_Click(object sender, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.SaveFileDialog { Filter = L.T("ZIP file") + " (*.zip)|*.zip", FileName = $"ClaymoreIIControl-logs-{DateTime.Now:yyyy-MM-dd}.zip" };
        if (!UiTestMode.ShowDialog(d, this)) return;
        try { await WriteLogExport(d.FileName); LogsInfo.Text = L.T("Saved ") + Path.GetFileName(d.FileName) + L.T(". Attach it to your GitHub issue."); }
        catch (Exception ex) { LogsInfo.Text = L.T("Couldn't save the logs: ") + ex.Message; AppLog.Write("Log export failed: " + ex); }
    }
}
