using System.IO;
using System.Security;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.5 (user): while focus mode is on, one Windows notification stays quietly in the notification centre
/// (phase, time left, a progress bar, Pause / Skip / Off buttons) and pops up only when a session or break ends.
/// No package and no admin: the app registers its id under HKCU\Software\Classes\AppUserModelId (name + icon) and a
/// per-user link handler (claymoreii-control:) for the buttons; a button click starts the app with the link, and that
/// second copy hands the job to the running one (App.xaml.cs) and closes. <see cref="Unregister"/> removes both.</summary>
public static class FocusNotification
{
    public const string Aumid = "ClaymoreIIControl";
    public const string Scheme = "claymoreii-control";
    const string Tag = "focus", Group = "focus";
    static volatile ToastNotifier? _notifier;   // set by the warm-up thread, read by the window's thread
    static bool _shown;
    static uint _seq;

    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int SetCurrentProcessExplicitAppUserModelID(string id);

    static int _warming;                            // 1 while the background warm-up runs

    /// <summary>v2.0.1 (owner: the app froze for a while the first time focus mode was switched on): getting the
    /// notifier ready (registry, icon file, Start menu link, loading Windows' notification parts) takes seconds the
    /// first time, so it runs on a background thread, never on the window's thread.</summary>
    public static void WarmUp()
    {
        // v2.0.1 (review): never waits for a warm-up that is running (the window's thread must not block), and a
        // failed one can be tried again later
        if (UiTestMode.On || _notifier is not null || System.Threading.Interlocked.CompareExchange(ref _warming, 1, 0) != 0) return;
        System.Threading.Tasks.Task.Run(() =>
        {
            try { Notifier(); }
            finally { System.Threading.Volatile.Write(ref _warming, 0); }
        });
    }

    /// <summary>The notifier once it is ready, or null (and the background warm-up started).</summary>
    static ToastNotifier? Ready()
    {
        if (_notifier is not null) return _notifier;
        WarmUp();
        return null;
    }

    /// <summary>Registers the app id and the link handler for this user (slow the first time; see WarmUp).</summary>
    static ToastNotifier? Notifier()
    {
        if (_notifier is not null) return _notifier;
        try
        {
            string exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "ClaymoreIIControl.exe");
            using (var k = Registry.CurrentUser.CreateSubKey($@"Software\Classes\AppUserModelId\{Aumid}"))
            {
                k.SetValue("DisplayName", "Claymore II Control");
                string icon = Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "notification-icon.png");
                if (!File.Exists(icon))
                    using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(exe))
                    using (var bmp = ic?.ToBitmap())
                        bmp?.Save(icon, System.Drawing.Imaging.ImageFormat.Png);
                if (File.Exists(icon)) k.SetValue("IconUri", icon);
            }
            using (var k = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{Scheme}"))
            {
                k.SetValue("", "URL:Claymore II Control");
                k.SetValue("URL Protocol", "");
                using var c = k.CreateSubKey(@"shell\open\command");
                c.SetValue("", $"\"{exe}\" \"%1\"");
            }
            StartMenuLink.Ensure(Aumid, exe);           // without it a click opens the Microsoft Store (v1.9.5 desk test)
            SetCurrentProcessExplicitAppUserModelID(Aumid);
            _notifier = ToastNotificationManager.CreateToastNotifier(Aumid);
        }
        catch (Exception ex) { AppLog.Write("Focus notification unavailable: " + ex.Message); }
        return _notifier;
    }

    /// <summary>Shows or refreshes the focus notification. <paramref name="popUp"/> = true only when a phase ended.
    /// Between those, only the bound text and the progress bar change (no new toast, nothing pops up).</summary>
    public static bool Show(string title, string body, string phase, double progress, string valueText, string startLabel, bool popUp)
    {
        if (UiTestMode.On) return false;           // v1.9.10: the UI test shows no notification
        var n = Ready();
        if (n is null) return false;               // still getting ready in the background: the caller tries again
        try
        {
            var data = new NotificationData { SequenceNumber = ++_seq };
            data.Values["title"] = title; data.Values["body"] = body; data.Values["phase"] = phase;
            data.Values["value"] = Math.Clamp(progress, 0, 1).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
            data.Values["valueText"] = valueText;
            // user (v1.9.5): buttons visible without the expand arrow. Windows folds older notifications in the notification
            // centre, so instead of updating the same toast in place, every refresh (10 s) silently replaces it with a new
            // one (same tag, SuppressPopup) so it stays the newest. UNVERIFIED that Windows then keeps it open.
            string E(string s) => SecurityElement.Escape(s) ?? "";
            string link(string job) => $"{Scheme}:focus/{job}";
            string bodyLine = "<text>{body}</text>";
            string actions = $"""
                <actions>
                  <action content="{E(startLabel)}" arguments="{link("toggle")}" activationType="protocol"/>
                  <action content="{E(L.T("Skip"))}" arguments="{link("skip")}" activationType="protocol"/>
                  <action content="{E(L.T("Focus mode off"))}" arguments="{link("off")}" activationType="protocol"/>
                </actions>
                """;
            var xml = new XmlDocument();
            xml.LoadXml($"""
                <toast launch="{link("open")}" activationType="protocol">
                  <visual><binding template="ToastGeneric">
                    <text>{"{title}"}</text>
                    {bodyLine}
                    <progress title="{"{phase}"}" value="{"{value}"}" valueStringOverride="{"{valueText}"}" status=""/>
                  </binding></visual>
                  {actions}
                  <audio silent="true"/>
                </toast>
                """);
            var toast = new ToastNotification(xml)
            {
                Tag = Tag, Group = Group, Data = data, SuppressPopup = !popUp,
                ExpirationTime = DateTimeOffset.Now.AddDays(1),
            };
            n.Show(toast);
            _shown = true;
            return true;
        }
        catch (Exception ex) { AppLog.Write("Focus notification: " + ex.Message); _notifier = null; return false; }
    }

    /// <summary>v1.9.8 (user: count down every second): changes the time and the progress bar of the notification that is
    /// up, in place (data binding; nothing pops up, the toast isn't replaced). False when there is none to update.</summary>
    public static bool Update(string title, string body, string phase, double progress, string valueText)
    {
        if (!_shown || _notifier is null) return false;
        try
        {
            var data = new NotificationData { SequenceNumber = ++_seq };
            data.Values["title"] = title; data.Values["body"] = body; data.Values["phase"] = phase;
            data.Values["value"] = Math.Clamp(progress, 0, 1).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
            data.Values["valueText"] = valueText;
            return _notifier.Update(data, Tag, Group) == NotificationUpdateResult.Succeeded;
        }
        catch (Exception ex) { AppLog.Write("Focus notification update: " + ex.Message); return false; }
    }

    /// <summary>Takes the focus notification out of the notification centre (focus mode off).</summary>
    public static void Hide()
    {
        if (!_shown) return;
        _shown = false;
        try { ToastNotificationManager.History.Remove(Tag, Group, Aumid); } catch { }
    }

    /// <summary>Uninstall: removes the app id and the link handler from HKCU.</summary>
    public static void Unregister()
    {
        try { Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\AppUserModelId\{Aumid}", false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{Scheme}", false); } catch { }
        try { ToastNotificationManager.History.Clear(Aumid); } catch { }
    }
}
