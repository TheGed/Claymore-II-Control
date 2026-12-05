using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl.Pages;

/// <summary>v1.6 step 1: the page's controls; its logic still lives in MainWindow (handlers forward there).</summary>
public partial class LightingPage : UserControl
{
    public LightingPage() { InitializeComponent(); Services.L.Apply(this); }

    void Check_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Check_Click(sender, e); }
    void Combo_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Combo_Changed(sender, e); }
    void Effect_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Effect_Changed(sender, e); }
    void Gauge_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Gauge_Changed(sender, e); }
    void LookDelete_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookDelete_Click(sender, e); }
    void LookUse_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookUse_Click(sender, e); }
    void LookNew_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookNew_Click(sender, e); }
    void LookDuplicate_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookDuplicate_Click(sender, e); }
    void LookRename_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookRename_Click(sender, e); }
    void LookGame_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookGame_Click(sender, e); }
    void LookCopyCode_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookCopyCode_Click(sender, e); }
    void LookPasteCode_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LookPasteCode_Click(sender, e); }
    void IndicatorLevels_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.IndicatorLevels_Click(sender, e); }
    void BarStep_LostFocus(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BarSteps_Commit(); }
    // v1.9.10: the UI test sets the value without focus (it never takes the front), so it commits on every change
    void BarStep_TextChanged(object sender, TextChangedEventArgs e) { if (Services.UiTestMode.On && MainWindow.Ready && ((TextBox)sender).IsLoaded) MainWindow.Instance.BarSteps_Commit(); }
    void BarStep_KeyDown(object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter && MainWindow.Ready) MainWindow.Instance.BarSteps_Commit(); }
    void BarStepsReset_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BarStepsReset_Click(); }
    void BarColor_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BarColor_Click(sender, e); }
    void Look_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Look_Changed(sender, e); }
    void OrgbAdd_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OrgbAdd_Click(sender, e); }
    void OrgbRemove_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OrgbRemove_Click(sender, e); }
    void OrgbOpen_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OrgbOpen_Click(sender, e); }
    void PaintClear_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.PaintClear_Click(sender, e); }
    void PaintColor_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.PaintColor_Click(sender, e); }
    void Paint_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Paint_Click(sender, e); }
    void PickColor_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.PickColor_Click(sender, e); }
    void AllColours_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AllColours_Click(sender, e); }
    void RippleSuggest_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.RippleSuggest_Click(sender, e); }
    void BgSuggest_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BgSuggest_Click(sender, e); }
    void Palettes_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Palettes_Click(sender, e); }
    void PreviewBack_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.PreviewBack_Click(sender, e); }
    void AddColor_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AddColor_Click(sender, e); }
    void RemoveColor_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.RemoveColor_Click(sender, e); }
    void RippleMode_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.RippleMode_Changed(sender, e); }
    void Slider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) { if (MainWindow.Ready) MainWindow.Instance.Slider_Changed(sender, e); }
    void Source_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Source_Changed(sender, e); }
    void Tabs_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Tabs_Changed(sender, e); }
    void UseAppControl_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.UseAppControl_Click(sender, e); }

    // v1.9.13 notification light (MainWindow.Notify.cs)
    void Notify_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Notify_Changed(); }
    void NotifyCombo_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Notify_Changed(); }
    void NotifySlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) { if (MainWindow.Ready) MainWindow.Instance.Notify_Changed(); }
    void NotifyColor_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.NotifyColor_Click((Button)sender); }
    void NotifyTry_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.NotifyTry(); }
    void NotifyTryRemind_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.NotifyTryRemind(); }
    void NotifyAccess_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.NotifyAccess_Click(); }
    void NotifyAddApp_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.NotifyAddApp(); }

    // v1.9.18 more lights + layers (MainWindow.Layers.cs)
    void NewLights_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.NewLights_Changed(sender); }
    void NewLightsCombo_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.NewLights_Changed(sender); }
    void LayerKey_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LayerKeyPicked(); }   // v1.24
    void WhyDark_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.WhyDark_Click(); }

    // v1.9.4: the ⋯ button opens its menu on a normal click
    void LookMore_Click(object sender, RoutedEventArgs e) { if (sender is Button { ContextMenu: { } m } b) { m.PlacementTarget = b; m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; m.IsOpen = true; } }
}
