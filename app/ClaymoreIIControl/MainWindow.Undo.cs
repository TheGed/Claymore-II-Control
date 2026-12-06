using System.IO;
using System.Windows;
using System.Windows.Threading;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.17 (review F19): after a delete, reset or restore an "Undo" bar shows for 10 seconds. File actions
/// take a snapshot of every settings .ini first (<see cref="UndoFiles"/>: the main folder + Profiles, Slots, Macros,
/// Games; a few KB); Undo writes them back, removes files the action created and reloads the pages. Actions that only
/// change app.json (Home reset) pass their own undo step.</summary>
public partial class MainWindow
{
    readonly DispatcherTimer _undoTimer = new() { Interval = TimeSpan.FromSeconds(10) };
    Action? _undo;
    bool _undoHooked;

    /// <summary>Takes the snapshot; call before the action. The returned step puts every file back.</summary>
    static Action UndoFiles()
    {
        var snap = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var dirs = new List<string> { DataDir };
        dirs.AddRange(BackupDirs.Select(d => Path.Combine(DataDir, d)));
        foreach (var d in dirs)
            if (Directory.Exists(d))
                foreach (var f in Directory.GetFiles(d, "*.ini"))
                    try { snap[f] = File.ReadAllBytes(f); } catch (Exception ex) { AppLog.Write("Undo snapshot: " + ex.Message); }
        return () =>
        {
            foreach (var d in dirs)
                if (Directory.Exists(d))
                    foreach (var f in Directory.GetFiles(d, "*.ini"))
                        if (!snap.ContainsKey(f)) try { File.Delete(f); } catch { }
            foreach (var (f, bytes) in snap)
                try { Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllBytes(f, bytes); } catch (Exception ex) { AppLog.Write("Undo restore: " + ex.Message); }
        };
    }

    /// <summary>Shows "<paramref name="text"/> · Undo" for 10 seconds; a click runs <paramref name="undo"/> and reloads.</summary>
    void OfferUndo(string text, Action undo)
    {
        if (!_undoHooked)
        {
            _undoHooked = true;
            _undoTimer.Tick += (_, _) => HideUndo();
            UndoBtn.Click += (_, _) => RunUndo();
        }
        _undo = undo;
        UndoText.Text = text;
        UndoBar.Visibility = Visibility.Visible;
        _undoTimer.Stop(); _undoTimer.Start();
    }

    void HideUndo() { _undoTimer.Stop(); _undo = null; UndoBar.Visibility = Visibility.Collapsed; }

    void RunUndo()
    {
        var u = _undo;
        HideUndo();
        if (u is null) return;
        try
        {
            FlushPending();
            u();
            _ini.Load();
            _slotIni = new Services.IniFile(Services.SlotStore.FileOf(_slot));
            EditLook(Services.LookStore.LookOf(_slot));
            LoadValues();
            try { LoadApps(); } catch { }
            try { RenderGroups(); RenderFixedList(); } catch { }
            if (_page == "Home") BuildHome();
            ShowStatusNote(L.T("Undone"));
        }
        catch (Exception ex) { ShowStatusNote(L.T("Couldn't undo: ") + ex.Message); }
    }

    void ShowStatusNote(string text)
    {
        UndoText.Text = text; UndoBtn.Visibility = Visibility.Collapsed; UndoBar.Visibility = Visibility.Visible;
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        t.Tick += (_, _) => { t.Stop(); if (_undo is null) UndoBar.Visibility = Visibility.Collapsed; UndoBtn.Visibility = Visibility.Visible; };
        t.Start();
    }
}
