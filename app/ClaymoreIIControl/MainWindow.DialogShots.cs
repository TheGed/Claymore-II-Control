using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.19 developer check (user: "confirmation windows have different colours in places"):
/// "--dialogshots &lt;folder&gt; [theme,…]" opens every kind of dialog off-screen in each theme and saves a picture of the
/// whole window (title bar included, PrintWindow), so they can be compared side by side. Nothing is saved or run; the sample texts are
/// English only (developer check, not translated).</summary>
public partial class MainWindow
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

    internal async Task SaveDialogShots(string dir, string[] themes)
    {
        System.IO.Directory.CreateDirectory(dir);
        await Task.Delay(1200);
        foreach (var theme in themes)
        {
            ThemeManager.Apply(theme, _app.Accent);
            var list = new (string Name, Func<Window> Make)[]
            {
                ("confirm", () => Dialog.Preview(this, "Delete preset", "Delete the preset “Gaming”? This can't be undone.", new[] { "Delete", "Cancel" }, false)),
                ("confirm-danger", () => Dialog.Preview(this, "Clear all", "Take the colour off every key?", new[] { "Clear all", "Cancel" }, true)),
                ("info", () => Dialog.Preview(this, "New Group", "Click the keys you want on the map first, then press “Save as group…”.", new[] { "OK" }, false)),
                ("choose", () => Dialog.Preview(this, "Close Claymore II Control", "Keep the lighting running in the tray?", new[] { "Keep in tray", "Exit", "Cancel" }, false)),
                ("input", () => new InputDialog("Save as group", "A name for these keys, e.g. “Gaming keys”:", "WASD", _ => null) { Owner = this }),
                ("colour", () => new ColorPickerWindow(Colors.OrangeRed, _app.RecentColors, "Colour 1") { Owner = this }),
                ("game-preset", () => new GamePresetWindow("", _app.RecentColors) { Owner = this }),
                ("recorder", () => new MacroRecorderWindow("A", "", _ => Task.CompletedTask) { Owner = this }),
                ("first-run", () => new FirstRunWindow(_ini, _app) { Owner = this }),
                ("keyboard-check", () => new KeyboardCheckWindow(_bridge, _ => null) { Owner = this }),
                ("tour", () => new TourWindow(this, _ => { })),
            };
            foreach (var (name, make) in list)
            {
                Window d;
                try { d = make(); } catch (Exception ex) { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, $"{theme}-{name}.error.txt"), ex.ToString()); continue; }
                d.WindowStartupLocation = WindowStartupLocation.Manual; d.Left = -5000; d.Top = 0; d.ShowActivated = false; d.ShowInTaskbar = false;
                d.Show();
                await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                await Task.Delay(700);
                try { SaveWindowPicture(d, System.IO.Path.Combine(dir, $"{theme}-{name}.png")); }
                catch (Exception ex) { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, $"{theme}-{name}.error.txt"), ex.ToString()); }
                d.Close();
            }
        }
        Application.Current.Shutdown();
    }

    static void SaveWindowPicture(Window w, string file)
    {
        var h = new WindowInteropHelper(w).Handle;
        int width = (int)Math.Ceiling(w.ActualWidth), height = (int)Math.Ceiling(w.ActualHeight);
        using var bmp = new System.Drawing.Bitmap(width, height);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            var dc = g.GetHdc();
            PrintWindow(h, dc, 2);      // PW_RENDERFULLCONTENT: the DWM title bar and WPF content
            g.ReleaseHdc(dc);
        }
        bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
    }
}
