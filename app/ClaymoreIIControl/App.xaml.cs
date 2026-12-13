using System.Threading;
using System.Windows;

namespace ClaymoreIIControl;

public partial class App : Application
{
    /// <summary>v1.11: start the app again after it has closed (Settings › Appearance › Language › Restart now).</summary>
    public static bool RestartOnExit;
    string? _missingFile;
    Mutex? _single;
    EventWaitHandle? _show;

    protected override void OnStartup(StartupEventArgs e)
    {
        // v1.22 (owner: "the texts are never sharp, as if filtered"): WPF's default "Ideal" text layout places letters at
        // sub-pixel positions, so small texts look soft and the two strokes of "II" differ. "Display" snaps them to the
        // pixel grid like Windows' own texts, with ClearType (owner compared six ways side by side 2026-12-03 and picked
        // "pixel-snapped + ClearType"). It must be a real value on each window: a changed default (OverrideMetadata, the
        // first try) stays on the Window itself and never reaches the texts inside (measured: they stayed "Ideal").
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is not Window w) return;
            w.UseLayoutRounding = true;   // whole-pixel positions: card edges and lines stay one sharp pixel (Microsoft's text tips)
            // without the Mica backdrop (csproj switch) a Fluent window has nothing behind its content: paint the theme's
            // background, or the title bar and the window edge come out black (measured)
            if (!w.AllowsTransparency && w.Background is null or System.Windows.Media.SolidColorBrush { Color.A: 0 })
                w.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "BgBrush");
            System.Windows.Media.TextOptions.SetTextFormattingMode(w, System.Windows.Media.TextFormattingMode.Display);
            System.Windows.Media.TextOptions.SetTextRenderingMode(w, System.Windows.Media.TextRenderingMode.ClearType);
            // A Fluent window draws on a see-through surface, where WPF falls back to grey smoothing (measured: R = G = B).
            // ClearType comes back only when asked for on a root that paints an opaque background of its own.
            if (!w.AllowsTransparency && w.Content is UIElement root && (root as System.Windows.Controls.Panel)?.Background is System.Windows.Media.SolidColorBrush { Color.A: 255, Opacity: 1 })
                System.Windows.Media.RenderOptions.SetClearTypeHint(root, System.Windows.Media.ClearTypeHint.Enabled);
        }));
        // ... and again under every scrolling area of such a window: a scroll viewer clips, and below a clip WPF drops
        // back to grey (measured: the side rail was ClearType, the page next to it grey).
        // v1.24 (GPT spec A §4.18): one themed focus ring on every control that shows one (also code-built ones); a control
        // that turned it off (null) stays without
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.Control), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is not System.Windows.Controls.Control c || c.FocusVisualStyle is null) return;
            // owner: after Alt+Tab WPF showed the ring around the whole page (a scroll area / page / tab body had the
            // focus). Containers never show a ring, only the controls a person works with.
            if (c is System.Windows.Controls.ScrollViewer or System.Windows.Controls.UserControl or System.Windows.Controls.TabControl
                  or Window or System.Windows.Controls.ListBox or System.Windows.Controls.ListView
                || c.GetType() == typeof(System.Windows.Controls.ContentControl))
            { c.FocusVisualStyle = null; return; }
            if (Current.TryFindResource("AppFocus") is Style f && c.FocusVisualStyle != f) c.FocusVisualStyle = f;
        }));
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.ScrollViewer), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is System.Windows.Controls.ScrollViewer { Content: UIElement inner } sv
                && PresentationSource.FromVisual(sv)?.RootVisual is Window { Content: UIElement root }
                && System.Windows.Media.RenderOptions.GetClearTypeHint(root) == System.Windows.Media.ClearTypeHint.Enabled)
                System.Windows.Media.RenderOptions.SetClearTypeHint(inner, System.Windows.Media.ClearTypeHint.Enabled);
        }));
        // v1.9.14 (security, from Kaan's PR #3): a launch through the claymoreii-control: link (notification buttons - but
        // any web page or document can open such a link too) may only do a focus job: every other argument is dropped, so
        // a crafted link like claymoreii-control:x" --uninstall can't reach the installer / developer switches below.
        string? link = e.Args.FirstOrDefault(a => a.StartsWith(Services.FocusNotification.Scheme + ":", StringComparison.OrdinalIgnoreCase));
        string[] args = link is null ? e.Args : Array.Empty<string>();
        // installer command line: --startup now|off|keep|<seconds> and --uninstall (sign-in task + tray entry), then exit
        int st = Array.FindIndex(args, a => a.Equals("--startup", StringComparison.OrdinalIgnoreCase));
        if (st >= 0 || args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            Shutdown(Services.StartupManager.Command(st >= 0 && st + 1 < args.Length ? args[st + 1] : "uninstall"));
            return;
        }
        // v1.9.5 installer: --updates on|off (the "Check for app updates" choice), then exit
        int up = Array.FindIndex(args, a => a.Equals("--updates", StringComparison.OrdinalIgnoreCase));
        if (up >= 0)
        {
            var cfg = Services.AppSettings.Load();
            cfg.UpdateCheck = up + 1 < args.Length && args[up + 1].Equals("on", StringComparison.OrdinalIgnoreCase);
            cfg.Save();
            Shutdown(0); return;
        }
        // v1.9.10 tools/uitest.ps1: a test copy next to the user's own one (Services/UiTestMode.cs)
        bool uitest = args.Any(a => a.Equals("--uitest", StringComparison.OrdinalIgnoreCase));
        if (uitest)
        {
            string std = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaymoreIIControl", "ClaymoreIIBridge.ini");
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CLAYMORE_DATA")) || string.Equals(System.IO.Path.GetFullPath(Services.AppSettings.BridgeIniPath()), std, StringComparison.OrdinalIgnoreCase))
            { Shutdown(2); return; }                       // never on the user's own settings
            Services.UiTestMode.Start();
        }
        // v1.11 (D8): the language is chosen once, before any window is made. UI tests run in English (they find some
        // controls by their English names) unless "--lang <code>" asks for another one (fitcheck per language);
        // "--langmissing <file>" writes the texts that had no translation when the app exits.
        int lg = Array.FindIndex(args, a => a.Equals("--lang", StringComparison.OrdinalIgnoreCase));
        int lm = Array.FindIndex(args, a => a.Equals("--langmissing", StringComparison.OrdinalIgnoreCase));
        _missingFile = lm >= 0 && lm + 1 < args.Length ? args[lm + 1] : null;
        Services.L.Init(lg >= 0 && lg + 1 < args.Length ? args[lg + 1] : uitest ? "en" : Services.AppSettings.Load().Language, _missingFile is not null);
        // single instance: a second launch just brings the existing window to the front
        // v1.10: the UI-test copy is single per sandbox id (CLAYMORE_PORT), so test runs of other checkouts can run beside it
        string box = uitest ? "UiTest-" + Environment.GetEnvironmentVariable("CLAYMORE_PORT") : "";
        _single = new Mutex(true, "Local\\ClaymoreIIControlApp" + box, out bool first);
        _show = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\ClaymoreIIControlApp" + box + "Show");
        // v1.9.5: a focus-notification button starts the app with "claymoreii-control:focus/<job>"; the running copy does the job
        string job = link is null ? "" : link[(link.LastIndexOf('/') + 1)..].Trim().ToLowerInvariant();
        if (!first)
        {
            if (job is "toggle" or "skip" or "off") { using var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ClaymoreIIControlFocus_" + job); ev.Set(); }
            // v1.9.11 (user: "the app opens its window after boot"): at sign-in the bridge may start the tray icon before
            // Windows runs the Run entry; that second "--tray" copy used to ask the first one to show its window
            else if (!args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase))) _show.Set();
            Shutdown(); return;
        }
        Services.BridgeTexts.Write();      // v1.21 (UX-2): the helper's own notes in the app's language
        foreach (var j in uitest ? Array.Empty<string>() : new[] { "toggle", "skip", "off" })
        {
            string jj = j;
            var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ClaymoreIIControlFocus_" + jj);
            new Thread(() =>
            {
                while (ev.WaitOne())
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (MainWindow is not MainWindow w) return;
                        if (jj == "toggle") w.FocusToggle(); else if (jj == "skip") w.FocusSkip(); else w.FocusStop();
                    });
            }) { IsBackground = true }.Start();
        }
        // v1.9.9 (user): the app starts the bridge (the keyboard driver) whenever it isn't running - after a crash, or
        // in the portable zip without a sign-in task. Through the sign-in task when there is one (StartBridge).
        if (!uitest)
        {
            // v2.0.3 (review M10): the sign-in copy (--tray) leaves a chosen start delay to the sign-in task; it only
            // starts the bridge itself if that hasn't happened shortly after the delay
            int delay = args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase)) ? Services.StartupManager.GetDelaySeconds() ?? 0 : 0;
            if (delay > 0)
                _ = System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(delay + 15)).ContinueWith(_ =>
                {
                    string? e2 = Services.StartupManager.StartBridge();
                    if (e2 is not null) Services.AppLog.Write("Couldn't start the bridge: " + e2);
                });
            else
            {
                string? err = Services.StartupManager.StartBridge();
                if (err is not null) Services.AppLog.Write("Couldn't start the bridge: " + err);
            }
        }
        // v1.9.1: crashes go to the app log (Settings › Save logs for a bug report)
        // v1.20 (review COD-14): an error in a click handler no longer closes the window in the middle of editing; only
        // errors that leave the process in a bad state (out of memory and the like) still end it
        DispatcherUnhandledException += (_, a) =>
        {
            Services.AppLog.Write("Error (UI): " + a.Exception);
            a.Handled = a.Exception is not (OutOfMemoryException or InsufficientExecutionStackException or AccessViolationException or System.Runtime.InteropServices.SEHException);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, a) => Services.AppLog.Write("Fatal: " + a.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, a) => Services.AppLog.Write("Error (task): " + a.Exception);
        Services.AppLog.Write("Started " + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3));
        var t = new Thread(() =>
        {
            while (_show.WaitOne())
                Dispatcher.BeginInvoke(() => (MainWindow as MainWindow)?.ShowFromTray());
        }) { IsBackground = true };
        t.Start();
        base.OnStartup(e);
        // "--tray" (sign-in entry): only the tray icon, the window opens when you click it
        var w = new MainWindow();
        MainWindow = w;
        int shots = Array.FindIndex(args, a => a.Equals("--shots", StringComparison.OrdinalIgnoreCase));
        if (shots >= 0 && shots + 1 < args.Length)
        {
            // developer check: pictures of every page, then exit ("--shots <folder> [theme,theme,…]")
            string[] themes = shots + 2 < args.Length ? args[shots + 2].Split(',') : new[] { w.CurrentTheme };
            // v1.9.6: off the screen, no front, no taskbar button (pictures are rendered, not screen-captured)
            w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -6000; w.Top = 0; w.ShowActivated = false; w.ShowInTaskbar = false;
            // v1.16: CLAYMORE_SHOTSIZE="W,H" takes the pictures at another window size (e.g. a full-screen window)
            if (Environment.GetEnvironmentVariable("CLAYMORE_SHOTSIZE")?.Split(',') is [var sw, var sh] && double.TryParse(sw, out var ww) && double.TryParse(sh, out var wh)) { w.Width = ww; w.Height = wh; }
            w.Show();
            _ = w.SaveShots(args[shots + 1], themes);
        }
        else if (Array.FindIndex(args, a => a.Equals("--mapshots", StringComparison.OrdinalIgnoreCase)) is int ms and >= 0 && ms + 1 < args.Length)
        {
            // v1.15 developer check: the keyboard map in every key look with demo badges ("--mapshots <folder> [theme,…]")
            string[] themes = ms + 2 < args.Length ? args[ms + 2].Split(',') : new[] { w.CurrentTheme };
            w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -6000; w.Top = 0; w.ShowActivated = false; w.ShowInTaskbar = false;
            w.Show();
            _ = w.SaveMapShots(args[ms + 1], themes);
        }
        else if (Array.FindIndex(args, a => a.Equals("--logexport", StringComparison.OrdinalIgnoreCase)) is int le and >= 0 && le + 1 < args.Length)
        {
            // v1.19 developer check: the "Save logs for a bug report" zip of the current data folder, then exit
            w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -6000; w.Top = 0; w.ShowActivated = false; w.ShowInTaskbar = false;
            w.Show();
            string zip = args[le + 1];
            _ = w.Dispatcher.InvokeAsync(async () => { await Task.Delay(1500); await w.WriteLogExport(zip); Shutdown(); });
        }
        else if (Array.FindIndex(args, a => a.Equals("--dialogshots", StringComparison.OrdinalIgnoreCase)) is int ds and >= 0 && ds + 1 < args.Length)
        {
            // v1.19 developer check: every kind of dialog in each theme ("--dialogshots <folder> [theme,…]")
            string[] themes = ds + 2 < args.Length ? args[ds + 2].Split(',') : new[] { w.CurrentTheme };
            w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -6000; w.Top = 0; w.ShowActivated = false; w.ShowInTaskbar = false;
            w.Show();
            _ = w.SaveDialogShots(args[ds + 1], themes);
        }
        else if (Array.FindIndex(args, a => a.Equals("--fitcheck", StringComparison.OrdinalIgnoreCase)) is int fc and >= 0 && fc + 1 < args.Length)
        {
            // developer check: which texts wrap on which page at a window width ("--fitcheck <file> [width]")
            w.Show();
            _ = w.FitCheck(args[fc + 1], fc + 2 < args.Length && double.TryParse(args[fc + 2], out var fw) ? fw : 0,
                fc + 3 < args.Length && double.TryParse(args[fc + 3], out var fh) ? fh : 0);
        }
        else if (uitest || args.Any(a => a.Equals("--offscreen", StringComparison.OrdinalIgnoreCase)))
        {
            // v1.9.5 tools/uitest.ps1: the window (and dialogs centred on it) stays off the screen, takes no front, no taskbar button
            w.WindowStartupLocation = WindowStartupLocation.Manual;   // one pixel left on the screen: drop-down lists only fill in then
            w.Left = SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 1; w.Top = SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 1;
            w.ShowActivated = false; w.ShowInTaskbar = false; w.Show();
        }
        else if (!args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase)) && link is null) w.Show();
        else Dispatcher.BeginInvoke(new Action(() => { ClaymoreIIControl.MainWindow.TrimMemory(); w.TrimWhileHidden(); }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_missingFile is not null) Services.L.SaveMissing(_missingFile);
        if (RestartOnExit)
        {
            // let go of the single-instance mutex first, or the new copy would only wake this one
            try { _single?.ReleaseMutex(); _single?.Dispose(); _single = null; } catch { }
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false }); } catch { }
        }
        base.OnExit(e);
    }
}
