using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl.Pages;

/// <summary>v1.6 step 1: the page's controls; its logic still lives in MainWindow (handlers forward there).</summary>
public partial class KeysPage : UserControl
{
    public KeysPage() { InitializeComponent(); Services.L.Apply(this); }

    void MacroColourLink_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Select("Lighting", "Fixed"); }
    void MacroKey_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroKey_Changed(sender, e); }
    void MacroList_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroList_Changed(sender, e); }
    void MacroPick_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroPick_Changed(sender, e); }
    void MacroSteps_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroSteps_Click(sender, e); }
    void MacroHold_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroHold_Changed(sender, e); }
    void MacroHoldMs_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroHoldMs_Changed(); }
    void MacroField_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroField_Changed(sender, e); }
    void MacroRecord_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroRecord_Click(sender, e); }
    void MacroRemove_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroRemove_Click(sender, e); }
    void MacroKeyClear_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroKeyClear_Click(sender, e); }   // v1.23
    void MacroSave_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroSave_Click(sender, e); }
    void MacroSetDuplicate_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroSetDuplicate_Click(sender, e); }
    void MacroSetRename_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroSetRename_Click(sender, e); }
    void MacroSetDelete_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroSetDelete_Click(sender, e); }
    void MacroSetReset_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroSetReset_Click(sender, e); }
    void MacroSetMore_Click(object sender, RoutedEventArgs e) { if (sender is Button { ContextMenu: { } m } b) { m.PlacementTarget = b; m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; m.IsOpen = true; } }
    void MacroSetNew_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroSetNew_Click(sender, e); }
    void MacroSet_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroSet_Changed(sender, e); }
    void MacroTypeChips_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroTypeChips_Changed(sender, e); }
    void MacroType_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroType_Changed(sender, e); }
    void MacrosEnabled_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacrosEnabled_Click(sender, e); }
    void Check_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Check_Click(sender, e); }
    void Tabs_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Tabs_Changed(sender, e); }
    void WheelDir_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.WheelDir_Changed(sender, e); }
    void WheelEditKeys_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.WheelEditKeys_Click(sender, e); }
    void WheelHintBox_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.WheelHintBox_Click(sender, e); }
    void WheelHold_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.WheelHold_Changed(sender, e); }
    void WheelKeyBox_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.WheelKeyBox_Changed(sender, e); }
    void WheelMode_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.WheelMode_Changed(sender, e); }
    void WheelPreset_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.WheelPreset_Changed(sender, e); }
    void WheelSettings_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.WheelSettings_Click(sender, e); }
    void MacroResetHelp_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.MacroResetHelp(); }
}
