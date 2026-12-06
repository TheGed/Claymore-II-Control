using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl.Pages;

/// <summary>v1.6 step 1: the page's controls; its logic still lives in MainWindow (handlers forward there).</summary>
public partial class DevicePage : UserControl
{
    public DevicePage() { InitializeComponent(); Services.L.Apply(this); }

    void Check_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Check_Click(sender, e); }
    void BatteryGuide_Click(object sender, RoutedEventArgs e)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://www.ifixit.com/Guide/Asus+ROG+Claymore+II+Battery+Replacement/181741") { UseShellExecute = true }); } catch { }
    }
    void BatteryLights_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BatteryLights_Click(sender, e); }
    void Combo_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Combo_Changed(sender, e); }
    void CableSleep_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.CableSleep_Changed(sender, e); }
    void KeyboardCheck_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.KeyboardCheck_Click(sender, e); }
    void RepairDongle_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.RepairDongle_Click(sender, e); }
    void NudgeDongle_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.NudgeDongle_Click(sender, e); }
    void Labels_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Labels_Changed(sender, e); }
    void Layout_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Layout_Changed(sender, e); }
    void BatteryCare_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BatteryCare_Click(sender, e); }
    void EveningBatteryHour_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.EveningBatteryHour_Changed(); }
    void Unplug_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Unplug_Changed(sender, e); }
    void BhRange_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BhRange_Changed(sender, e); }
    void BhChart_SizeChanged(object sender, SizeChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BhChart_SizeChanged(sender, e); }
    void BhChart_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!MainWindow.Ready) return;
        var p = e.GetPosition((IInputElement)sender);
        if (MainWindow.Instance.BhDragging) MainWindow.Instance.BhChartDrag(p.X);
        else MainWindow.Instance.BhChartHover(p);
    }
    // v1.23 (owner): wheel zoom + drag on the voltage chart, Reset zoom button
    void BhChart_MouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    { if (MainWindow.Ready) { MainWindow.Instance.BhChartWheel(e.GetPosition((IInputElement)sender).X, e.Delta); e.Handled = true; } }
    void BhChart_Down(object sender, System.Windows.Input.MouseButtonEventArgs e)
    { if (MainWindow.Ready) { ((UIElement)sender).CaptureMouse(); MainWindow.Instance.BhChartDrag(e.GetPosition((IInputElement)sender).X); } }
    void BhChart_Up(object sender, System.Windows.Input.MouseButtonEventArgs e)
    { ((UIElement)sender).ReleaseMouseCapture(); if (MainWindow.Ready) MainWindow.Instance.BhChartDrag(null); }
    void StDays_SizeChanged(object sender, SizeChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.DrawStatsDays(); }   // v1.23
    void StPrev_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.StatsStep(-1); }     // v1.24
    void StNext_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.StatsStep(1); }
    void StPlot_KeyDown(object sender, System.Windows.Input.KeyEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.StatsKey(e); }
    void StatsOpen_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.StatsOpen(); }
    void BhZoomReset_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BhZoomReset_Click(sender, e); }
    void BhChart_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BhChartHover(null); }
    void BatHistory_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BatHistory_Click(sender, e); }
    void FwAsus_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FwAsus_Click(sender, e); }
    void FwRelease_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FwRelease_Click(sender, e); }
    void Tabs_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Tabs_Changed(sender, e); }
}
