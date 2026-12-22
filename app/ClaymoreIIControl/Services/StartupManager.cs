using System.IO;
using Microsoft.Win32;

namespace ClaymoreIIControl.Services;

/// <summary>
/// "Start with Windows" for the bridge: a per-user scheduled task at sign-in (no admin), optionally delayed.
/// Uses the Task Scheduler COM API; also cleans up the older Run-key entry.
/// </summary>
public static class StartupManager
{
    public const string TaskName = "Claymore II Control";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunValue = "Claymore II Bridge";

    static string User => $"{Environment.UserDomainName}\\{Environment.UserName}";

    public static string? BridgePath()
    {
        string dir = AppContext.BaseDirectory;
        // v1.9.15 (review S12): only next to the app. One folder up was the old build\ layout; a portable copy in
        // Downloads with its own bridge missing would otherwise start any ClaymoreIIBridge.exe lying there.
        string p = Path.Combine(dir, "ClaymoreIIBridge.exe");
#if DEBUG
        if (!File.Exists(p)) p = Path.Combine(dir, "..", "ClaymoreIIBridge.exe");
#endif
        return File.Exists(p) ? Path.GetFullPath(p) : null;
    }

    public static bool BridgeRunning()
    {
        // v1.9.16 (review O4): the bridge holds this mutex while it runs; "Local\" = this sign-in session only, no process list
        // v2.0.4 (Neon review #12): the sandbox bridge's name ends in its id (CLAYMORE_PORT, 5580 when not set)
        string name = !UiTestMode.On ? @"Local\ClaymoreIIBridge"
            : @"Local\ClaymoreIIBridgeSandbox-" + (int.TryParse(Environment.GetEnvironmentVariable("CLAYMORE_PORT"), out int p) && p > 1024 && p != 5570 && p != 5568 ? p : 5580);
        try
        {
            if (!System.Threading.Mutex.TryOpenExisting(name, out var m)) return false;
            m.Dispose(); return true;
        }
        catch (UnauthorizedAccessException) { return true; }        // it exists, only not ours to open
    }

    /// <summary>v1.9.9: start the bridge when it isn't running (app start, "Start again" button, auto-restart).
    /// Through the sign-in task when there is one, so the bridge is not a child of whatever started the app;
    /// otherwise the exe next to the app. Returns an error message or null.</summary>
    public static string? StartBridge()
    {
        if (BridgeRunning()) return null;
        string? exe = BridgePath();
        // v2.0.6 (review): only a task that starts THIS copy's bridge. A portable copy used to start the installed one,
        // which reads other settings, so nothing changed in the app had an effect.
        try { if (exe is null || TaskExe() is { } t && SamePath(t, exe)) { Folder().GetTask(TaskName).Run(null); return null; } } catch { }
        if (exe is null) return L.T("The app couldn't find ClaymoreIIBridge.exe in its folder.");
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = true })?.Dispose();
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }

    /// <summary>The program the sign-in task starts, or null when there is no task.</summary>
    static string? TaskExe()
    {
        try { return ((string)Folder().GetTask(TaskName).Definition.Actions.Item(1).Path).Trim('"'); } catch { return null; }
    }
    static bool SamePath(string a, string b)
    {
        try { return Path.GetFullPath(a).Equals(Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); } catch { return false; }
    }

    static dynamic Folder()
    {
        dynamic svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        svc.Connect();
        return svc.GetFolder("\\");
    }

    /// <summary>Current setting: null = off, otherwise the delay in seconds (0 = right away).</summary>
    public static int? GetDelaySeconds() => GetDelaySeconds(TaskName);

    static int? GetDelaySeconds(string name)
    {
        try
        {
            dynamic task = Folder().GetTask(name);
            dynamic trig = task.Definition.Triggers.Item(1);
            string delay = (string)(trig.Delay ?? "");
            return string.IsNullOrEmpty(delay) ? 0 : (int)System.Xml.XmlConvert.ToTimeSpan(delay).TotalSeconds;
        }
        catch
        {
            if (name != TaskName) return null;
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(RunValue) is null ? null : 0;   // legacy Run entry counts as "on"
        }
    }

    const string TrayValue = "Claymore II Control (tray)";

    /// <summary>Whether the app itself starts hidden in the tray at sign-in (per-user Run entry, no admin).</summary>
    public static bool TrayAtSignIn
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue(TrayValue) is not null; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (value) k.SetValue(TrayValue, $"\"{Environment.ProcessPath}\" --tray");
            else k.DeleteValue(TrayValue, false);
        }
    }

    /// <summary>v1.9.8 (user, 2026-11-20): the tray icon comes back after a restart by default - the app adds its own
    /// per-user Run entry (shows in Settings › Apps › Startup; the bridge's sign-in task doesn't) once: on a new install,
    /// on the first start, and once for existing installs, while the keyboard lighting starts with Windows (or the
    /// first-time setup hasn't run yet). Switched off later in Settings it stays off. Not for the portable zip.</summary>
    public static void TrayDefault(AppSettings app)
    {
        if (app.TrayStartDefaultDone || AppSettings.IsPortable) return;
        try
        {
            if (GetDelaySeconds() is not null || !app.FirstRunDone) TrayAtSignIn = true;
            app.TrayStartDefaultDone = true;
            app.Save();
        }
        catch { }
    }

    /// <summary>The installer's command line (ClaymoreIIControl.exe --startup now|off|keep|&lt;seconds&gt;, --uninstall):
    /// "keep" (updates) re-registers the current choice so it points at
    /// this copy of the bridge; nothing set = stays off. Returns the process exit code.</summary>
    public static int Command(string what)
    {
        string? err;
        switch (what.ToLowerInvariant())
        {
            case "off":
                err = Set(null);
                // v2.0.3 (review M10): the Setup's "don't start with Windows" also keeps the tray icon from being added by
                // the first start's default
                { var a = AppSettings.Load(); if (!a.TrayStartDefaultDone) { a.TrayStartDefaultDone = true; a.Save(); } }
                break;
            case "now": err = Set(0); if (err is null) TrayDefault(AppSettings.Load()); break;
            case "keep":
                int? d = GetDelaySeconds(TaskName);
                err = d is null ? null : Set(d);
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    if (k?.GetValue(TrayValue) is not null) TrayAtSignIn = true;   // re-point it here
                TrayDefault(AppSettings.Load());     // v1.9.8: once for existing installs
                break;
            case "uninstall":
                // v2.0.6 (review): not the task / tray entry of another copy (a portable one) that is still there
                err = TaskExe() is { } te && File.Exists(te) && BridgePath() is { } mine && !SamePath(te, mine) ? null : Set(null);
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    if (!(k?.GetValue(TrayValue) is string tv && tv.Split('"') is { Length: > 2 } q && File.Exists(q[1]) && !SamePath(q[1], Environment.ProcessPath!))) TrayAtSignIn = false;
                FocusNotification.Unregister();      // v1.9.5: notification id + link handler in HKCU
                break;
            default:
                err = int.TryParse(what, out int s) && s >= 0 ? Set(s) : "unknown --startup value";
                if (err is null) TrayDefault(AppSettings.Load());
                break;
        }
        return err is null ? 0 : 1;
    }

    /// <summary>Turn on (delaySeconds >= 0) or off (null). Returns an error message or null.</summary>
    public static string? Set(int? delaySeconds)
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)) k?.DeleteValue(RunValue, false);
            dynamic folder = Folder();
            if (delaySeconds is null)
            {
                try { folder.DeleteTask(TaskName, 0); } catch { }
                return null;
            }
            string? exe = BridgePath();
            if (exe is null) return L.T("The app couldn't find ClaymoreIIBridge.exe in its folder.");
            dynamic svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
            svc.Connect();
            dynamic def = svc.NewTask(0);
            def.RegistrationInfo.Description = "Claymore II keyboard lighting (per-user, starts at sign-in).";
            def.Principal.UserId = User;
            def.Principal.LogonType = 3;                 // interactive token
            def.Principal.RunLevel = 0;                  // least privilege (no admin)
            def.Settings.DisallowStartIfOnBatteries = false;
            def.Settings.StopIfGoingOnBatteries = false;
            def.Settings.ExecutionTimeLimit = "PT0S";
            def.Settings.MultipleInstances = 2;          // ignore new if already running
            def.Settings.RestartCount = 3;               // v1.20 (review COD-6): the bridge ended with an error: start it again
            def.Settings.RestartInterval = "PT1M";
            dynamic trig = def.Triggers.Create(9);       // at logon
            trig.UserId = User;
            if (delaySeconds > 0) trig.Delay = $"PT{delaySeconds}S";
            dynamic act = def.Actions.Create(0);
            act.Path = exe;
            act.WorkingDirectory = Path.GetDirectoryName(exe);
            svc.GetFolder("\\").RegisterTaskDefinition(TaskName, def, 6, null, null, 3);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }
}
