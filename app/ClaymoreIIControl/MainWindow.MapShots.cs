using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.15 developer check (user: "test every key look and every badge one by one"): "--mapshots &lt;folder&gt;
/// [theme,theme,…]" (with --uitest, so the sandbox data folder is used) saves the keyboard map in every key look with a
/// rainbow and demo badges (fixed colours, macros, both on one key, a black fixed colour, the two-piece Enter, M keys)
/// as &lt;theme&gt;-&lt;look&gt;.png (2x) plus 4x crops of the badge keys (-badges.png) and the numpad (-numpad.png). Nothing
/// is saved: the look and the badges are set in memory only.</summary>
public partial class MainWindow
{
    static readonly (string Key, string? Fix, bool Mac)[] DemoBadges =
    {
        ("Esc", "000000", false), ("Q", "FFD400", true), ("W", "FF2D55", false), ("A", "FF2D55", false), ("S", "FF2D55", false),
        ("D", "FF2D55", false), ("G", "FFFFFF", true), ("F7", null, true), ("Tab", "3D7BFF", true), ("LeftShift", null, true),
        ("Enter", null, true), ("Space", "00E5FF", true), ("1", "7CFF4F", true), ("Num5", "7B45FF", true), ("Num8", null, true), ("Num7", "FF8A00", true), ("Num0", null, true),
        ("Num3", "FFFFFF", true), ("8", "202020", true), ("0", null, true), ("Backspace", "FF2D55", true), ("PageUp", null, true), ("Up", "FFFFFF", true),
        ("M2", null, true), ("M4", null, true),
    };

    internal async Task SaveMapShots(string dir, string[] themes)
    {
        System.IO.Directory.CreateDirectory(dir);
        await Task.Delay(1500);
        string keep = _app.KeyStyle;
        Nav.SelectedItem = Nav.Items.Cast<ListBoxItem>().FirstOrDefault(i => (string)i.Tag == "Lighting");
        foreach (var theme in themes)
        {
            ThemeManager.Apply(theme, _app.Accent);
            foreach (var look in KeyStyles.Select(s => s.Tag))
            {
                _app.KeyStyle = look;
                BuildKeys("left");
                // a rainbow from left to right, as a frame (so Ink's legend contrast runs too)
                var rgb = new byte[(_keys.Keys.DefaultIfEmpty(0).Max() + 1) * 3];
                for (int i = 0; i < rgb.Length / 3; i++)
                    if (_keys.TryGetValue(i, out var kk))
                    {
                        double x = (Canvas.GetLeft(kk.border) + kk.border.Width / 2) / KeyCanvas.Width;
                        if (double.IsNaN(x)) x = 0.1;
                        var c = Hue(330 + x * 300);
                        rgb[i * 3] = c.R; rgb[i * 3 + 1] = c.G; rgb[i * 3 + 2] = c.B;
                    }
                foreach (var (key, fix, _) in DemoBadges)
                    if (fix is not null && KeyboardLayout.LightIndex(key) is int li and >= 0 && li * 3 + 2 < rgb.Length)
                    {
                        rgb[li * 3] = Convert.ToByte(fix[..2], 16); rgb[li * 3 + 1] = Convert.ToByte(fix[2..4], 16); rgb[li * 3 + 2] = Convert.ToByte(fix[4..], 16);
                    }
                ShowFrame("left", rgb);
                foreach (var (key, fix, mac) in DemoBadges)
                {
                    ShowFixedBadge(key, fix);
                    if (_badges.TryGetValue(key, out var bd)) bd.mac.Visibility = mac ? Visibility.Visible : Visibility.Collapsed;
                }
                await Idle();
                string name = $"{theme}-{look}";
                Render(KeyCanvas, new Rect(0, 0, 900, 300), 2, System.IO.Path.Combine(dir, name + ".png"));
                // the badge keys (Esc … H) and the numpad with M1-M4, 4x
                Render(KeyCanvas, new Rect(4.25 * Unit - 4, 0, 7.5 * Unit, 300), 4, System.IO.Path.Combine(dir, name + "-badges.png"));
                Render(KeyCanvas, new Rect(0, 0, 4.25 * Unit, 300), 4, System.IO.Path.Combine(dir, name + "-numpad.png"));
                Render(KeyCanvas, new Rect(15 * Unit, 0, 7.5 * Unit, 300), 4, System.IO.Path.Combine(dir, name + "-right.png"));
            }
        }
        _app.KeyStyle = keep;
        Application.Current.Shutdown();

        async Task Idle()
        {
            await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            await Task.Delay(250);
        }
    }

    static Color Hue(double h)
    {
        h = (h % 360 + 360) % 360 / 60;
        double x = 1 - Math.Abs(h % 2 - 1);
        (double r, double g, double b) = (int)h switch { 0 => (1d, x, 0d), 1 => (x, 1d, 0d), 2 => (0d, 1d, x), 3 => (0d, x, 1d), 4 => (x, 0d, 1d), _ => (1d, 0d, x) };
        return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
    }

    static void Render(FrameworkElement el, Rect area, double scale, string file)
    {
        var vb = new VisualBrush(el) { Viewbox = area, ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill };
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x20, 0x22, 0x27)), null, new Rect(0, 0, area.Width * scale, area.Height * scale));
            dc.DrawRectangle(vb, null, new Rect(0, 0, area.Width * scale, area.Height * scale));
        }
        var bmp = new RenderTargetBitmap((int)(area.Width * scale), (int)(area.Height * scale), 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var f = System.IO.File.Create(file);
        enc.Save(f);
    }
}
