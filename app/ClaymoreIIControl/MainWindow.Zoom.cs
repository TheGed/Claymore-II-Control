using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace ClaymoreIIControl;

/// <summary>v1.16 (user: "the app looks like its default size when full screen; it should scale, every tab too"):
/// the pages are laid out for the 1360 x 1000 window. A bigger window scales the whole window content by the same
/// factor (the smaller of width / 1360 and height / 1000, so no page starts to scroll), and the extra width of a wide
/// screen goes to the pages (<see cref="PageColumn"/> MaxWidth). Drop-down lists, tooltips and the key pop-up live in
/// their own pop-up windows and are scaled to match.</summary>
public partial class MainWindow
{
    const double DesignW = 1360, DesignH = 1000;
    double _zoom = 1;
    ScaleTransform? _zoomTransform;
    static bool _zoomHooked;

    /// <summary>The transform for pop-ups of this window (identity at 100 %).</summary>
    Transform ZoomTransform => _zoomTransform ?? Transform.Identity;

    void HookZoom()
    {
        SizeChanged += (_, _) => { ApplyZoom(); Dispatcher.BeginInvoke(() => MapBox.MaxHeight = PageMapMax(), System.Windows.Threading.DispatcherPriority.Loaded); };
        StateChanged += (_, _) => Dispatcher.BeginInvoke(ApplyZoom);
        if (_zoomHooked) return;
        _zoomHooked = true;
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.ToolTip), System.Windows.Controls.ToolTip.OpenedEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is System.Windows.Controls.ToolTip tt && Instance is { } w && tt.PlacementTarget is DependencyObject d && Window.GetWindow(d) == w) tt.LayoutTransform = w.ZoomTransform;
        }));
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.ContextMenu), System.Windows.Controls.ContextMenu.OpenedEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is System.Windows.Controls.ContextMenu cm && Instance is { } w && cm.PlacementTarget is DependencyObject d && Window.GetWindow(d) == w) cm.LayoutTransform = w.ZoomTransform;
        }));
        EventManager.RegisterClassHandler(typeof(ComboBox), LoadedEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is not ComboBox cb) return;
            cb.DropDownOpened -= ComboOpened; cb.DropDownOpened += ComboOpened;
        }));
    }

    static void ComboOpened(object? sender, EventArgs e)
    {
        if (sender is not ComboBox cb || Instance is not { } w || Window.GetWindow(cb) != w) return;
        if (cb.Template?.FindName("PART_Popup", cb) is Popup { Child: FrameworkElement child }) child.LayoutTransform = w.ZoomTransform;
    }

    void ApplyZoom()
    {
        if (WindowState == WindowState.Minimized || ActualWidth <= 0 || ActualHeight <= 0) return;
        double s = Math.Clamp(Math.Min(ActualWidth / DesignW, ActualHeight / DesignH), 1, 2.5);
        s = Math.Floor(s * 20) / 20;                 // 5 % steps: dragging the window edge doesn't re-lay out every pixel
        if (Math.Abs(s - _zoom) < 0.001) return;
        _zoom = s;
        _zoomTransform = s == 1 ? null : new ScaleTransform(s, s);
        _zoomTransform?.Freeze();
        RootGrid.LayoutTransform = ZoomTransform;
        CloseKeyPopup();
    }

    /// <summary>The keyboard map's height on the current page. v1.16 (user: "the map is too small for the screen"):
    /// a window taller than the 1360 x 1000 shape (after scaling) gives its extra height to the map, on every tab of a
    /// page the same (v1.9.3 user: one size per page).</summary>
    double PageMapMax()
    {
        double extra = 0;
        if (RootGrid.ActualHeight > 0 && ActualHeight > 0)
        {
            double frame = ActualHeight - RootGrid.ActualHeight * _zoom;      // title bar + borders, in window pixels
            extra = Math.Max(0, RootGrid.ActualHeight - (DesignH - frame));
        }
        return _page switch
        {
            "Home" => HomeMapMax(),
            "Lighting" => Math.Min(198 + extra, 300),   // v1.9.17: 195; v1.16: 198 - the most that lets no tab scroll at 1300 x 1000 in German / Russian
            "Macros" => Math.Min(196 + extra, 300),
            _ => 300
        };
    }
}
