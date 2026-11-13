using System.Threading;
using System.Windows;

namespace ClaymoreIIControl;

public partial class App : Application
{
    Mutex? _single;
    EventWaitHandle? _show;

    protected override void OnStartup(StartupEventArgs e)
    {
        // single instance: a second launch just brings the existing window to the front
        _single = new Mutex(true, "Local\\ClaymoreIIControlApp", out bool first);
        _show = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\ClaymoreIIControlAppShow");
        if (!first) { _show.Set(); Shutdown(); return; }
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
        int shots = Array.FindIndex(e.Args, a => a.Equals("--shots", StringComparison.OrdinalIgnoreCase));
        if (shots >= 0 && shots + 1 < e.Args.Length)
        {
            // developer check: pictures of every page, then exit ("--shots <folder> [theme,theme,…]")
            string[] themes = shots + 2 < e.Args.Length ? e.Args[shots + 2].Split(',') : new[] { w.CurrentTheme };
            w.Show();
            _ = w.SaveShots(e.Args[shots + 1], themes);
        }
        else if (!e.Args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase))) w.Show();
        else Dispatcher.BeginInvoke(new Action(ClaymoreIIControl.MainWindow.TrimMemory), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }
}
