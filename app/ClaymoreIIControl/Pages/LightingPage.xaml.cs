using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl.Pages;

/// <summary>v1.6 step 1: the page's controls; its logic still lives in MainWindow (handlers forward there).</summary>
public partial class LightingPage : UserControl
{
    public LightingPage() { InitializeComponent(); }

    void Check_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Check_Click(sender, e); }
    void Combo_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Combo_Changed(sender, e); }
    void Effect_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Effect_Changed(sender, e); }
    void Gauge_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Gauge_Changed(sender, e); }
    void IndicatorReset_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.IndicatorReset_Click(sender, e); }
    void IndicatorSetup_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.IndicatorSetup_Click(sender, e); }
    void LookDelete_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookDelete_Click(sender, e); }
    void LookUse_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookUse_Click(sender, e); }
    void LookNew_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookNew_Click(sender, e); }
    void LookDuplicate_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookDuplicate_Click(sender, e); }
    void LookRename_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookRename_Click(sender, e); }
    void OwnBattery_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OwnBattery_Click(sender, e); }
    void BarColor_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BarColor_Click(sender, e); }
    void Look_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Look_Changed(sender, e); }
    void OrgbAdd_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OrgbAdd_Click(sender, e); }
    void OrgbRemove_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OrgbRemove_Click(sender, e); }
    void PaintClear_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.PaintClear_Click(sender, e); }
    void PaintColor_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.PaintColor_Click(sender, e); }
    void Paint_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Paint_Click(sender, e); }
    void PickColor_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.PickColor_Click(sender, e); }
    void RippleMode_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.RippleMode_Changed(sender, e); }
    void Slider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) { if (MainWindow.Ready) MainWindow.Instance.Slider_Changed(sender, e); }
    void Source_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Source_Changed(sender, e); }
    void Tabs_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Tabs_Changed(sender, e); }
    void UseAppControl_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.UseAppControl_Click(sender, e); }
}
