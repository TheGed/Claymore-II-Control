using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl;

/// <summary>v1.17 (user: "full screen must not make texts and cards bigger; texts stay the same size and more fits on
/// the screen"): replaces the v1.16 zoom. Nothing is scaled any more; a wider window gives the pages more card columns
/// (<see cref="CardColumns"/>) and a taller one gives the keyboard map more height (<see cref="PageMapMax"/>).</summary>
public partial class MainWindow
{
    const double DesignH = 1000;

    void HookWide()
    {
        SizeChanged += (_, _) => Dispatcher.BeginInvoke(() => MapBox.MaxHeight = PageMapMax(), System.Windows.Threading.DispatcherPriority.Loaded);
        CardColumns.Attach(PageColumn);
    }

    /// <summary>The keyboard map's height on the current page: a window taller than 1000 gives its extra height to
    /// the map, on every tab of a page the same (v1.9.3 user: one size per page).</summary>
    double PageMapMax()
    {
        double extra = ActualHeight > 0 ? Math.Max(0, ActualHeight - DesignH) : 0;
        return _page switch
        {
            "Home" => HomeMapMax(),
            "Lighting" => Math.Min(198 + extra, 300),   // v1.9.17: 195; v1.16: 198 - the most that lets no tab scroll at 1300 x 1000 in German / Russian
            "Macros" => Math.Min(196 + extra, 300),
            _ => 300
        };
    }

    /// <summary>v1.17 (Settings › General cut long OpenRGB paths): the read-only path box scrolls to its end, so the
    /// file name shows, and the whole path is its tooltip.</summary>
    static void ShowPathEnd(TextBox box, string? path)
    {
        box.ToolTip = string.IsNullOrEmpty(path) ? null : path;
        box.Dispatcher.BeginInvoke(() => { box.CaretIndex = box.Text.Length; box.ScrollToHorizontalOffset(double.MaxValue); }, System.Windows.Threading.DispatcherPriority.Loaded);
        if (!box.IsLoaded) box.Loaded += (_, _) => box.ScrollToHorizontalOffset(double.MaxValue);
    }
}
