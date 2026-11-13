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
    // names used up to v1.6 ("Claymore Control"); removed whenever the new ones are written (the installer does it too)
    const string OldTaskName = "Claymore Control", OldTrayValue = "Claymore Control (tray)";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunValue = "Claymore II Bridge";

    static string User => $"{Environment.UserDomainName}\\{Environment.UserName}";

    public static string? BridgePath()
    {
        string dir = AppContext.BaseDirectory;
        foreach (var p in new[] { Path.Combine(dir, "ClaymoreIIBridge.exe"), Path.Combine(dir, "..", "ClaymoreIIBridge.exe") })
            if (File.Exists(p)) return Path.GetFullPath(p);
        return null;
    }

    static dynamic Folder()
    {
        dynamic svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        svc.Connect();
        return svc.GetFolder("\\");
    }

    /// <summary>Current setting: null = off, otherwise the delay in seconds (0 = right away).</summary>
    public static int? GetDelaySeconds()
    {
        try
        {
            dynamic task = Folder().GetTask(TaskName);
            dynamic trig = task.Definition.Triggers.Item(1);
            string delay = (string)(trig.Delay ?? "");
            return string.IsNullOrEmpty(delay) ? 0 : (int)System.Xml.XmlConvert.ToTimeSpan(delay).TotalSeconds;
        }
        catch
        {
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
            k.DeleteValue(OldTrayValue, false);
            if (value) k.SetValue(TrayValue, $"\"{Environment.ProcessPath}\" --tray");
            else k.DeleteValue(TrayValue, false);
        }
    }

    /// <summary>Turn on (delaySeconds >= 0) or off (null). Returns an error message or null.</summary>
    public static string? Set(int? delaySeconds)
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)) k?.DeleteValue(RunValue, false);
            dynamic folder = Folder();
            try { folder.DeleteTask(OldTaskName, 0); } catch { }
            if (delaySeconds is null)
            {
                try { folder.DeleteTask(TaskName, 0); } catch { }
                return null;
            }
            string? exe = BridgePath();
            if (exe is null) return "ClaymoreIIBridge.exe wasn't found next to the app.";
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
