using System.IO;
using System.Windows;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.11: import / export Armoury Crate profile files (.rog) for the profile shown on the Profiles page.</summary>
public partial class MainWindow
{
    internal void RogImport_Click(object sender, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = L.T("Import an Armoury Crate Profile"), Filter = L.T("Armoury Crate profile") + " (*.rog)|*.rog|" + L.T("All files") + " (*.*)|*.*" };
        if (!UiTestMode.ShowDialog(d, this)) return;
        RogFile.Profile p;
        try { p = RogFile.Read(d.FileName); }
        catch (Exception ex) { Dialog.Info(this, L.T("Import an Armoury Crate Profile"), L.T("Couldn't read that file: ") + ex.Message); return; }
        int n = _slot;
        string fx = OnboardStore.Effects.FirstOrDefault(x => x.Tag == p.Lighting.Effect).Label ?? p.Lighting.Effect;
        if (!Dialog.Confirm(this, L.F($"Import “{p.Name}” into profile {SlotStore.Label(n)}?"),
                L.F($"Lighting stored for this profile: {fx}, brightness {p.Lighting.Brightness}%.\n") +
                L.F($"Battery lights: {(p.Indicator == "battery" ? L.T("shows the battery") : L.T("follows the lighting"))}. ") +
                L.F($"Gaming mode: Alt + Tab {(p.BlockAltTab ? "blocked" : "allowed")}, Alt + F4 {(p.BlockAltF4 ? "blocked" : "allowed")}.\n") +
                L.F($"Keyboard power (all profiles): sleep {p.Sleep}, battery saving {p.Saving.Replace('_', ' ')}, low-battery warning {p.LowAlert}.\n\n") +
                L.T("Key assignments and macros from Armoury Crate aren't imported. After importing, select “Sync to keyboard” to save the lighting on the keyboard."),
                L.T("Import"))) return;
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
        StatusText.Text = L.F($"Imported “{p.Name}” — press Sync to keyboard to store its lighting");
    }

    internal void RogExport_Click(object sender, RoutedEventArgs e)
    {
        FlushPending();
        int n = _slot;
        var d = new Microsoft.Win32.SaveFileDialog { Title = L.T("Export for Armoury Crate"), Filter = L.T("Armoury Crate profile") + " (*.rog)|*.rog", FileName = SlotStore.Name(n) + ".rog" };
        if (!UiTestMode.ShowDialog(d, this)) return;
        var slots = OnboardStore.Load();
        var si = new IniFile(SlotStore.FileOf(n));
        bool B(string k) => si.Get("gaming", k) is "true" or "1";
        var p = new RogFile.Profile(SlotStore.Name(n), n - 1 < slots.Length ? slots[n - 1] : new OnboardSlot(),
            si.Get("battery", "indicator") == "battery" ? "battery" : "lighting",
            Get("power", "keyboard_sleep", "default"), Get("power", "low_alert", "default"), Get("power", "power_saving", "default"),
            B("block_alt_tab"), B("block_alt_f4"));
        try { RogFile.Write(d.FileName, p); StatusText.Text = L.T("Exported ") + Path.GetFileName(d.FileName) + L.T(" (keyboard lighting, indicator and power settings only; no key assignments)"); }
        catch (Exception ex) { Dialog.Info(this, L.T("Export for Armoury Crate"), L.T("Couldn't save: ") + ex.Message); }
    }
}
