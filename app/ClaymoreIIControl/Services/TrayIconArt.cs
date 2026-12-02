using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D = System.Drawing;

namespace ClaymoreIIControl.Services;

/// <summary>v1.18 (user: "the tray logo is hard to read"): the tray icon drawn for its exact size instead of the app icon
/// scaled down. Microsoft's notification-area guidance: a small icon made for its size, transparent background. The
/// C II mark (same shape as the map logo) is half the icon tall, placed on whole pixels so the straight edges stay
/// sharp; under it an optional battery bar. 16 px tray (100 %): mark 14 x 8, bar 14 x 2.</summary>
public static class TrayIconArt
{
    static readonly Color From = Color.FromRgb(0x22, 0xD3, 0xEE), To = Color.FromRgb(0xE5, 0x19, 0x9B);   // app icon colours

    /// <summary>The colours the bar fills with.</summary>
    public enum Bar { None, Green, Yellow, Red, Charging, Warning }

    /// <param name="n">Icon size in pixels (the tray's small-icon size).</param>
    /// <param name="level">Battery % for the bar's length (ignored when <paramref name="bar"/> is None).</param>
    public static D.Bitmap Draw(int n, Bar bar, int level)
    {
        var parts = MapLogo.OwnMarkParts();
        Rect b = Rect.Union(parts[0].Bounds, parts[1].Bounds);
        int h = n / 2;                                           // 16 → 8, 20 → 10, 24 → 12, 32 → 16
        double k = h / b.Height, w = b.Width * k;
        int barH = bar == Bar.None ? 0 : Math.Max(2, (int)Math.Round(n / 8.0)), gap = bar == Bar.None ? 0 : Math.Max(2, n / 8);
        int top = (n - (h + gap + barH)) / 2, left = (int)Math.Round((n - w) / 2);

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var grad = new LinearGradientBrush(From, To, new Point(b.Left, 0), new Point(b.Right, 0)) { MappingMode = BrushMappingMode.Absolute };
            dc.PushTransform(new MatrixTransform(k, 0, 0, k, left - b.Left * k, top - b.Top * k));
            foreach (var p in parts) dc.DrawGeometry(grad, null, p);
            dc.Pop();
            if (bar != Bar.None)
            {
                int y = top + h + gap, bw = n - 2;
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x5C)), null, new Rect(1, y, bw, barH));
                // the real %: the bar's length is bw x level / 100, the last pixel lit only partly (16 px: 1 px = about 7 %)
                double fill = Math.Max(bw * Math.Clamp(level, 0, 100) / 100.0, level > 0 ? 1 : 0);
                var col = bar switch
                {
                    Bar.Green => Color.FromRgb(0x22, 0xC5, 0x5E), Bar.Yellow => Color.FromRgb(0xEA, 0xB3, 0x08),
                    Bar.Red => Color.FromRgb(0xEF, 0x44, 0x44), Bar.Warning => Color.FromRgb(0xF5, 0x9E, 0x0B), _ => From
                };
                if (fill > 0) dc.DrawRectangle(new SolidColorBrush(col), null, new Rect(1, y, fill, barH));
            }
        }
        var rtb = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        var px = new byte[n * n * 4];
        rtb.CopyPixels(px, n * 4, 0);
        var bmp = new D.Bitmap(n, n, D.Imaging.PixelFormat.Format32bppPArgb);
        var data = bmp.LockBits(new D.Rectangle(0, 0, n, n), D.Imaging.ImageLockMode.WriteOnly, D.Imaging.PixelFormat.Format32bppPArgb);
        for (int r = 0; r < n; r++) System.Runtime.InteropServices.Marshal.Copy(px, r * n * 4, data.Scan0 + r * data.Stride, n * 4);
        bmp.UnlockBits(data);
        return bmp;
    }
}
