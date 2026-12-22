using System.IO;
using System.Threading;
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
    /// <remarks>v2.0.3 (review H3): a file that can't be read (after 3 tries) stops the action before anything
    /// changes (IOException), so Undo never deletes a file it has no copy of. <paramref name="withApp"/> also keeps
    /// app.json (restore). Undo throws when a file couldn't be put back, so the caller can say so.</remarks>
    static Action UndoFiles(bool withApp = false)
    {
        var snap = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var dirs = new List<string> { DataDir };
        dirs.AddRange(BackupDirs.Select(d => Path.Combine(DataDir, d)));
        var files = dirs.Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.ini")).ToList();
        string appJson = Path.Combine(DataDir, "app.json");
        if (withApp && File.Exists(appJson)) files.Add(appJson);
        foreach (var f in files)
            for (int tryNo = 1; ; tryNo++)
            {
                try { snap[f] = File.ReadAllBytes(f); break; }
                catch (FileNotFoundException) { break; }          // gone meanwhile: nothing to keep
                catch (Exception ex) when (tryNo < 3) { AppLog.Write("Undo snapshot (try " + tryNo + "): " + ex.Message); Thread.Sleep(100); }
                catch (Exception ex) { throw new IOException(L.F($"{Path.GetFileName(f)} couldn't be read, so nothing was changed ({ex.Message})"), ex); }
            }
        bool hadApp = snap.ContainsKey(appJson), frozen = AppSettings.Frozen;     // v2.0.6 (review): already frozen by an earlier restore = stays so
        return () =>
        {
            var failed = new List<string>();
            foreach (var d in dirs)
                if (Directory.Exists(d))
                    foreach (var f in Directory.GetFiles(d, "*.ini"))
                        if (!snap.ContainsKey(f)) try { File.Delete(f); } catch (Exception ex) { failed.Add(Path.GetFileName(f)); AppLog.Write("Undo delete: " + ex.Message); }
            foreach (var (f, bytes) in snap)
                try { Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllBytes(f, bytes); } catch (Exception ex) { failed.Add(Path.GetFileName(f)); AppLog.Write("Undo restore: " + ex.Message); }
            if (hadApp && !failed.Contains("app.json")) AppSettings.Frozen = frozen;   // the window's copy matches the file again
            if (failed.Count > 0) throw new IOException(L.F($"These files couldn't be put back: {string.Join(", ", failed)}"));
        };
    }

    /// <summary>v2.0.3 (review H3): the snapshot for an action; null (and a note) when a file couldn't be read, so the
    /// action stops before it changes anything.</summary>
    Action? TakeUndo()
    {
        try { return UndoFiles(); }
        catch (IOException ex) { ShowStatusNote(ex.Message); AppLog.Write("Undo snapshot: " + ex.Message); return null; }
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
            try { LoadNotify(); } catch { }          // v2.0.6 (review): the Keyboard Logo card too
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
