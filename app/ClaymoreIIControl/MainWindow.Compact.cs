using System.Windows;

namespace ClaymoreIIControl;

/// <summary>v2.0.1 (owner's laptop at 150 %: 2160 x 1440 = 1440 x 960 DIP, the window barely fit): when the window is
/// shorter than the 1000 px the pages are designed for, spacing gets smaller - card padding and gaps, the page margins,
/// Home's map - so the pages still fit. Text keeps its size (owner, v1.17: no scaling). Still too short = the page
/// scrolls, as before.</summary>
public partial class MainWindow
{
    const double CompactBelow = 1000;
    bool _compact;

    void InitCompact()
    {
        SizeChanged += (_, e) => { if (e.HeightChanged) ApplyCompact(); };
        StateChanged += (_, _) => ApplyCompact();
        ApplyCompact();
    }

    void ApplyCompact()
    {
        // the laid-out height (also when maximized: the monitor it is on, not the primary one - v2.0.1 review)
        double h = ActualHeight > 0 ? ActualHeight : WindowState == WindowState.Maximized ? SystemParameters.WorkArea.Height : Height;
        bool compact = h < CompactBelow - 1;
        if (compact == _compact && IsLoaded) return;
        _compact = compact;
        var r = Application.Current.Resources;
        r["CardPad"] = new Thickness(compact ? 11 : 15);
        r["CardGap"] = new Thickness(0, 0, 0, compact ? 8 : 12);
        PageScroll.Padding = compact ? new Thickness(24, 12, 24, 10) : new Thickness(28, 20, 28, 18);
        PageHeader.Margin = new Thickness(0, 0, 0, compact ? 8 : 12);
        HP.CardMap.Height = compact ? 220 : 264;
        MapBox.MaxHeight = PageMapMax();
    }
}
