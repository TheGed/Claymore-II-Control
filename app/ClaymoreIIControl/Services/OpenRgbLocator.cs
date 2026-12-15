using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaymoreIIControl.Services;

/// <summary>
/// Finds the user's real OpenRGB (exe + the profile they start it with) and opens it the same way every time:
/// an already running OpenRGB window is brought to the front instead of starting a second copy.
/// Order: path/profile saved in the app → the user's OpenRGB sign-in task → Start-menu shortcut → usual folders.
/// </summary>
public static class OpenRgbLocator
{
    public static string? FindExe(AppSettings app)
    {
        if (app.OpenRgbPath is { } saved && File.Exists(saved)) return saved;
        if (FromTask().exe is { } t && File.Exists(t)) return t;
        foreach (var lnk in Shortcuts())
            if (ShortcutTarget(lnk) is { } s && File.Exists(s)) return s;
        foreach (var p in new[] {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "OpenRGB", "OpenRGB.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "OpenRGB", "OpenRGB.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OpenRGB", "OpenRGB.exe") })
            if (File.Exists(p)) return p;
        return null;
    }

    /// <summary>Profile to load when starting OpenRGB: saved choice ("" = none), else the one the sign-in task uses.</summary>
    public static string? FindProfile(AppSettings app) =>
        app.OpenRgbProfile is { } p ? (p.Length == 0 ? null : p) : FromTask().profile;

    /// <summary>Profile names OpenRGB knows (service config next to the exe, and the user's config).</summary>
    public static List<string> Profiles(string? exe)
    {
        var dirs = new List<string> { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenRGB", "profiles") };
        if (exe is not null) dirs.Insert(0, Path.Combine(Path.GetDirectoryName(exe)!, "service_config", "profiles"));
        var names = new List<string>();
        foreach (var d in dirs)
        {
            try { if (Directory.Exists(d)) names.AddRange(Directory.GetFiles(d, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!)); }
            catch { }
        }
        return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The first scheduled task (root folder) that runs OpenRGB.exe: its exe and --profile argument.</summary>
    public static (string? exe, string? profile, string? task) FromTask()
    {
        try
        {
            dynamic svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
            svc.Connect();
            foreach (dynamic t in svc.GetFolder("\\").GetTasks(1))       // 1 = include hidden
            {
                foreach (dynamic a in t.Definition.Actions)
                {
                    if ((int)a.Type != 0) continue;
                    string path = Environment.ExpandEnvironmentVariables(((string?)a.Path ?? "").Trim('"'));
                    if (!path.EndsWith("OpenRGB.exe", StringComparison.OrdinalIgnoreCase)) continue;
                    var m = Regex.Match((string?)a.Arguments ?? "", "--profile\\s+(\"([^\"]+)\"|(\\S+))");
                    return (path, m.Success ? (m.Groups[2].Success && m.Groups[2].Length > 0 ? m.Groups[2].Value : m.Groups[3].Value) : null, (string)t.Name);
                }
            }
        }
        catch { }
        return (null, null, null);
    }

    static IEnumerable<string> Shortcuts()
    {
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu) })
        {
            string[] files;
            try { files = Directory.GetFiles(root, "*OpenRGB*.lnk", SearchOption.AllDirectories); } catch { continue; }
            foreach (var f in files) yield return f;
        }
    }

    static string? ShortcutTarget(string lnk)
    {
        try
        {
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            string t = sh.CreateShortcut(lnk).TargetPath;
            return t.EndsWith("OpenRGB.exe", StringComparison.OrdinalIgnoreCase) ? t : null;
        }
        catch { return null; }
    }

    // ---- open ------------------------------------------------------------------------------------
    delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc fn, IntPtr lParam);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);

    /// <summary>v1.25 (owner): what OpenRGB is doing in this Windows session. The OpenRGB service (session 0) doesn't
    /// count: it has no window and runs no effects plugins.</summary>
    public enum RunState { NotRunning, InTray, Open }

    public static RunState State() => Find(out _);

    /// <summary>v1.25 (owner): the profile the running OpenRGB (this session) was started with, from its command line:
    /// a name, "" = started without --profile (OpenRGB's default settings), null = not running / unknown.</summary>
    public static string? RunningProfile()
    {
        try
        {
            int session = Process.GetCurrentProcess().SessionId;
            dynamic loc = Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator")!)!;
            dynamic svc = loc.ConnectServer(".", "root\\cimv2");
            foreach (dynamic p in svc.ExecQuery("SELECT CommandLine, SessionId FROM Win32_Process WHERE Name = 'OpenRGB.exe'"))
            {
                if ((int)(uint)p.SessionId != session) continue;
                string cmd = (string?)p.CommandLine ?? "";
                var m = Regex.Match(cmd, "--profile\\s+(\"([^\"]+)\"|(\\S+))");
                return m.Success ? (m.Groups[2].Success && m.Groups[2].Length > 0 ? m.Groups[2].Value : m.Groups[3].Value) : "";
            }
        }
        catch { }
        return null;
    }

    static RunState Find(out IntPtr window)
    {
        window = IntPtr.Zero;
        int session = Process.GetCurrentProcess().SessionId;
        var procs = Process.GetProcessesByName("OpenRGB");
        HashSet<uint> pids;
        try { pids = procs.Where(p => p.SessionId == session).Select(p => (uint)p.Id).ToHashSet(); }
        finally { foreach (var p in procs) p.Dispose(); }   // v2.0.4 (Neon review #9)
        if (pids.Count == 0) return RunState.NotRunning;
        IntPtr found = MainWindow(pids);
        window = found;
        return found != IntPtr.Zero && IsWindowVisible(found) ? RunState.Open : RunState.InTray;
    }

    static IntPtr MainWindow(HashSet<uint> pids)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out uint pid);
            if (!pids.Contains(pid) || GetWindow(h, 4 /* GW_OWNER */) != IntPtr.Zero) return true;
            // only a real main window: has a title bar, isn't a tool/popup window (drop-down lists, tooltips)
            long style = GetWindowLongPtr(h, -16).ToInt64(), ex = GetWindowLongPtr(h, -20).ToInt64();
            if ((style & 0x00C00000) != 0x00C00000 || (ex & 0x80) != 0) return true;
            var sb = new StringBuilder(64);
            GetWindowText(h, sb, sb.Capacity);
            if (sb.ToString().StartsWith("OpenRGB", StringComparison.Ordinal)) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>Starts OpenRGB or brings its window to the front. Null on success, else an error; InTray = nothing done
    /// (the caller tells the user to open it from its tray icon).
    /// v1.25 (owner: "it breaks OpenRGB, a white window", tested on the owner's PC):
    /// - OpenRGB given only "--profile" runs as a command line tool: it applies the profile once and quits (~40 ms in its
    ///   log), so effects from the Effects plugin froze on their last frame. "--gui" keeps the window app running.
    /// - OpenRGB is NOT single-instance: a second start opens a second copy. So a running one is never started again.
    /// - A window OpenRGB hid in the tray must not be shown with ShowWindow: Qt doesn't know and paints it white.</summary>
    public static string? Open(string exe, string? profile)
    {
        var state = Find(out IntPtr w);
        if (state == RunState.Open)
        {
            if (IsIconic(w)) ShowWindow(w, 9 /* SW_RESTORE */);
            SetForegroundWindow(w);
            return null;
        }
        if (state == RunState.InTray) return null;
        try
        {
            var psi = new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe)! };
            psi.ArgumentList.Add("--gui");
            if (!string.IsNullOrEmpty(profile)) { psi.ArgumentList.Add("--profile"); psi.ArgumentList.Add(profile); }   // v1.9.15 (review S13)
            Process.Start(psi);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }
}
