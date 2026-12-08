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
    /// <summary>v1.24 (R19): tabs where the map is only a picture (no painting, assigning or inspecting there).</summary>
    bool PassiveMap => _page == "Lighting" && CurrentTab is "Looks" or "BatteryLights" or "NotifyLight" or "MoreLights"
                    || _page == "Macros" && CurrentTab == "Wheel";

    double PageMapMax()
    {
        double extra = ActualHeight > 0 ? Math.Max(0, ActualHeight - DesignH) : 0;
        // v1.24 owner: the map is one size on every tab of Lighting and Macros (the R19 small picture on passive tabs
        // made it jump between tabs); passive tabs only stop clicks on it
        return _page switch
        {
            "Home" => HomeMapMax(),
            // v1.18 (user): Lighting and Macros show the map at the same size (was 198 / 196, it jumped between them)
            // v2.0.1: smaller on short screens (MainWindow.Compact.cs), so these pages still fit at 150 % on a laptop
            "Lighting" or "Macros" => Math.Min((_compact ? 146 : 196) + extra, 300),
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
