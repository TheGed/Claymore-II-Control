using System.IO;
using System.Windows;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.11: import / export Armoury Crate profile files (.rog) for the profile shown on the Profiles page.</summary>
public partial class MainWindow
{
    internal void RogImport_Click(object sender, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "Import an Armoury Crate profile", Filter = "Armoury Crate profile (*.rog)|*.rog|All files (*.*)|*.*" };
        if (!UiTestMode.ShowDialog(d, this)) return;
        RogFile.Profile p;
        try { p = RogFile.Read(d.FileName); }
        catch (Exception ex) { Dialog.Info(this, "Import Armoury profile", "Couldn't read that file: " + ex.Message); return; }
        int n = _slot;
        string fx = OnboardStore.Effects.FirstOrDefault(x => x.Tag == p.Lighting.Effect).Label ?? p.Lighting.Effect;
        if (!Dialog.Confirm(this, $"Import “{p.Name}” into profile {SlotStore.Label(n)}?",
                $"Onboard lighting of this profile: {fx}, brightness {p.Lighting.Brightness} %.\n" +
                $"Battery indicator: {(p.Indicator == "battery" ? "shows the battery" : "follows the lighting")}. " +
                $"Gaming mode: Alt + Tab {(p.BlockAltTab ? "blocked" : "allowed")}, Alt + F4 {(p.BlockAltF4 ? "blocked" : "allowed")}.\n" +
                $"Keyboard power (all profiles): sleep {p.Sleep}, power saving {p.Saving.Replace('_', ' ')}, low-battery alert {p.LowAlert}.\n\n" +
                "Armoury's key functions and macros are not taken over. Press “Sync to keyboard” afterwards to store the lighting in the keyboard.",
                "Import")) return;
        FlushPending();
        var slots = OnboardStore.Load();
        if (n - 1 < slots.Length) { slots[n - 1] = p.Lighting; OnboardStore.Save(slots); }
        var si = new IniFile(SlotStore.FileOf(n));
        si.Set("battery", "indicator", p.Indicator);
        si.Set("gaming", "block_alt_tab", p.BlockAltTab ? "true" : "false");
        si.Set("gaming", "block_alt_f4", p.BlockAltF4 ? "true" : "false");
        si.Save();
        _ini.Load();
        if (p.Sleep != "default") _ini.Set("power", "keyboard_sleep", p.Sleep);
        if (p.Saving != "default") _ini.Set("power", "power_saving", p.Saving);
        if (p.LowAlert != "default") _ini.Set("power", "low_alert", p.LowAlert);
        _ini.Save();
        _slotIni = new IniFile(SlotStore.FileOf(_slot));
        LoadValues();
        BuildProfileCards();
        StatusText.Text = $"Imported “{p.Name}” — press Sync to keyboard to store its lighting";
    }

    internal void RogExport_Click(object sender, RoutedEventArgs e)
    {
        FlushPending();
        int n = _slot;
        var d = new Microsoft.Win32.SaveFileDialog { Title = "Export for Armoury Crate", Filter = "Armoury Crate profile (*.rog)|*.rog", FileName = SlotStore.Name(n) + ".rog" };
        if (!UiTestMode.ShowDialog(d, this)) return;
        var slots = OnboardStore.Load();
        var si = new IniFile(SlotStore.FileOf(n));
        bool B(string k) => si.Get("gaming", k) is "true" or "1";
        var p = new RogFile.Profile(SlotStore.Name(n), n - 1 < slots.Length ? slots[n - 1] : new OnboardSlot(),
            si.Get("battery", "indicator") == "battery" ? "battery" : "lighting",
            Get("power", "keyboard_sleep", "default"), Get("power", "low_alert", "default"), Get("power", "power_saving", "default"),
            B("block_alt_tab"), B("block_alt_f4"));
        try { RogFile.Write(d.FileName, p); StatusText.Text = "Exported " + Path.GetFileName(d.FileName) + " (onboard lighting, indicator, power; no key functions)"; }
        catch (Exception ex) { Dialog.Info(this, "Export for Armoury", "Couldn't save: " + ex.Message); }
    }
}
