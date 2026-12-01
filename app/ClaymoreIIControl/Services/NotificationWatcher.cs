using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.13 notification light: notices new Windows notifications (toasts).
/// <para>Windows' UserNotificationListener works for this unpackaged app (tested 2026-11-30 on the user's PC: access
/// "Allowed", the list readable), but its NotificationChanged event needs a packaged app. Reading the list costs about
/// 45 ms CPU, so instead of asking every second we look (every 500 ms since v1.9.16, a file-time check, almost free) at Windows'
/// notification store file in %LOCALAPPDATA%\Microsoft\Windows\Notifications and read the list only when it changed
/// (test: new notifications noticed 0.1-0.3 s after they arrived). The store file is only watched, never opened or read.
/// If it isn't there the list is read every 3 s. v1.9.16 (review O6, tested): a FileSystemWatcher on these files is no
/// use - Windows writes them through a mapped view and the events arrive only when the file is closed (12 s+ later).</para>
/// <para>Privacy: only the notification's number and the sending app's id / name are used, never the title or text.
/// The watcher itself writes nothing to disk or the log; the app remembers the senders' ids / names (app.json
/// NotifySeen, for the Per App list), which a bug report replaces with notify1, notify2… (v1.9.15).</para></summary>
public sealed class NotificationWatcher : IDisposable
{
    public sealed record Info(uint Id, string AppId, string AppName, DateTime At);

    /// <summary>A notification that wasn't there before (our own are left out).</summary>
    public event Action<Info>? Arrived;
    /// <summary>Notifications that are no longer in the notification centre (cleared or clicked).</summary>
    public event Action<IReadOnlyCollection<uint>>? Removed;

    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    UserNotificationListener? _listener;
    HashSet<uint>? _known;
    string _sig = "";
    DateTime _lastRead = DateTime.MinValue;
    bool _reading, _changed;
    readonly string _dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Notifications");

    /// <summary>The apps in the notification centre right now (id → name), for the per-app list.</summary>
    public Dictionary<string, string> AppsSeen { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool Running => _timer.IsEnabled;
    public string Access { get; private set; } = "unknown";      // allowed | denied | error

    public NotificationWatcher() { _timer.Tick += async (_, _) => await Tick(); }

    /// <summary>Asks Windows for access (from the UI thread) and starts watching. False = Windows said no.</summary>
    public async Task<bool> StartAsync()
    {
        try
        {
            _listener ??= UserNotificationListener.Current;
            var st = _listener.GetAccessStatus();
            if (st == UserNotificationListenerAccessStatus.Unspecified) st = await _listener.RequestAccessAsync();
            Access = st == UserNotificationListenerAccessStatus.Allowed ? "allowed" : "denied";
            if (Access != "allowed") { Stop(); return false; }
        }
        catch (Exception ex) { Access = "error"; AppLog.Write("Notification light: no access to Windows notifications (" + ex.GetType().Name + ")"); Stop(); return false; }
        _known = null; _sig = Sig(); _changed = true;
        _timer.Start();
        return true;
    }

    public void Stop() { _timer.Stop(); _known = null; }

    string Sig()
    {
        try
        {
            var a = new FileInfo(Path.Combine(_dir, "wpndatabase.db-wal")); var b = new FileInfo(Path.Combine(_dir, "wpndatabase.db"));
            if (!b.Exists) return "";
            return a.LastWriteTimeUtc.Ticks + ":" + (a.Exists ? a.Length : 0) + ":" + b.LastWriteTimeUtc.Ticks;
        }
        catch { return ""; }
    }

    async Task Tick()
    {
        if (_reading || _listener is null) return;
        string s = Sig();
        if (s != _sig) { _sig = s; _changed = true; }
        bool due = _changed || (s.Length == 0 && (DateTime.UtcNow - _lastRead).TotalSeconds >= 3);
        if (!due) return;
        _changed = false; _reading = true; _lastRead = DateTime.UtcNow;
        try
        {
            var list = await _listener.GetNotificationsAsync(NotificationKinds.Toast);
            var now = new HashSet<uint>();
            var fresh = new List<Info>();
            AppsSeen.Clear();
            foreach (var n in list)
            {
                now.Add(n.Id);
                string id = "", name = "";
                try { id = n.AppInfo?.AppUserModelId ?? ""; } catch { }
                try { name = n.AppInfo?.DisplayInfo?.DisplayName ?? ""; } catch { }
                if (name.Length == 0) name = ShortName(id);
                if (id.Length == 0) id = name;
                if (id.Contains(FocusNotification.Aumid, StringComparison.OrdinalIgnoreCase)) continue;   // our own focus toasts
                if (id.Length > 0) AppsSeen[id] = name;
                if (_known is not null && !_known.Contains(n.Id)) fresh.Add(new Info(n.Id, id, name, DateTime.UtcNow));
            }
            var gone = _known is null ? new List<uint>() : _known.Where(k => !now.Contains(k)).ToList();
            _known = now;                                   // the first read only learns what is already there
            foreach (var f in fresh) Arrived?.Invoke(f);
            if (gone.Count > 0) Removed?.Invoke(gone);
        }
        catch (Exception ex) { AppLog.Write("Notification light: couldn't read the notification list (" + ex.GetType().Name + ")"); }
        finally { _reading = false; }
    }

    static string ShortName(string aumid)
    {
        if (aumid.Length == 0) return L.T("Unknown app");
        string s = aumid;
        int bang = s.IndexOf('!'); if (bang > 0) s = s[..bang];
        s = s.Replace('\\', '/'); int slash = s.LastIndexOf('/'); if (slash >= 0) s = s[(slash + 1)..];
        int us = s.IndexOf('_'); if (us > 0) s = s[..us];
        if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s[..^4];
        int dot = s.LastIndexOf('.'); if (dot > 0 && dot < s.Length - 1) s = s[(dot + 1)..];
        return s.Length > 0 ? s : aumid;
    }

    // ---- "quiet": a full-screen game / presentation / Windows quiet hours (SHQueryUserNotificationState) ----
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    /// <summary>True while Windows itself holds notifications back: a full-screen program or game, presentation mode,
    /// quiet hours. Whether Windows 11's "Do not disturb" also reports here is unverified.</summary>
    public static bool Quiet()
    {
        try { return SHQueryUserNotificationState(out int s) == 0 && s is 2 or 3 or 4 or 6 or 7; }
        catch { return false; }
    }

    public void Dispose() => Stop();
}
