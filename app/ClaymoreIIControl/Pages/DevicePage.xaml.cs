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
    void Labels_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Labels_Changed(sender, e); }
    void Layout_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Layout_Changed(sender, e); }
    void BatteryCare_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BatteryCare_Click(sender, e); }
    void EveningBatteryHour_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.EveningBatteryHour_Changed(); }
    void Unplug_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Unplug_Changed(sender, e); }
    void BhRange_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BhRange_Changed(sender, e); }
    void BhChart_SizeChanged(object sender, SizeChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BhChart_SizeChanged(sender, e); }
    void BhChart_MouseMove(object sender, System.Windows.Input.MouseEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BhChartHover(e.GetPosition((IInputElement)sender)); }
    void BhChart_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BhChartHover(null); }
    void BatHistory_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BatHistory_Click(sender, e); }
    void FwAsus_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FwAsus_Click(sender, e); }
    void FwRelease_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FwRelease_Click(sender, e); }
    void Tabs_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Tabs_Changed(sender, e); }
}
