using System.IO;
using System.Text.RegularExpressions;

namespace ClaymoreIIControl.Services;

/// <summary>
/// v1.10 (review D2): presets (Profiles\) and key sets (Macros\) are numbered files — preset-01.ini, macros-01.ini —
/// and the names the user gave them live in that folder's index.ini ([names] preset-01 = Ocean wave). A name can then
/// hold any character, renaming only changes the index, and no file name ever comes from a settings file.
/// Everything else (profiles, app rules, Games\*.ini, the bridge's [macros] set) keeps naming a preset / set by its name;
/// the bridge finds the file through the same index (bridge/Bridge.Names.cs).
/// Old files named after the preset (Ocean wave.ini) are moved once by <see cref="Migrate"/>: at start and after a restore.
/// Until then a name the index doesn't know is read from its old file.
/// </summary>
public sealed class NamedIndex
{
    readonly string _prefix;
    static readonly object Gate = new();

    public NamedIndex(Func<string> dir, string prefix) { _dirOf = dir; _prefix = prefix; }
    readonly Func<string> _dirOf;
    string D => _dirOf();
    string IndexPath => Path.Combine(D, "index.ini");

    bool IsId(string fileName) => Regex.IsMatch(fileName, "^" + _prefix + @"-\d+$", RegexOptions.IgnoreCase);

    /// <summary>id → name, only entries whose file is there; the first entry wins for a name.</summary>
    /// <remarks>v2.0.6 (review): an index that can't be read right now is not an empty one (writing that back lost every
    /// name): the last good list is used, or <paramref name="write"/> = the list will be saved, so throw instead.</remarks>
    List<(string Id, string Name)> Read(bool write = false) => Read(write, out _);

    List<(string Id, string Name)>? _lastGood;

    List<(string Id, string Name)> Read(bool write, out int lines)
    {
        var list = new List<(string, string)>();
        lines = 0;
        if (!File.Exists(IndexPath)) return list;
        var ini = new IniFile(IndexPath);
        if (ini.Unread)
        {
            string file = Path.GetFileName(IndexPath);
            if (write) throw new IOException(L.F($"{file} couldn't be read, so nothing was changed ({D})"));
            return _lastGood is { } good ? good.ToList() : list;
        }
        try
        {
            lines = ini.Entries("names").Count;
            foreach (var (id, name) in ini.Entries("names"))
                if (IsId(id) && name.Trim().Length > 0 && !list.Any(e => e.Item2.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)) && File.Exists(Path.Combine(D, id + ".ini")))
                    list.Add((id, name.Trim()));
        }
        catch when (!write) { }
        _lastGood = list.ToList();
        return list;
    }

    void Write(List<(string Id, string Name)> list)
    {
        Directory.CreateDirectory(D);
        var lines = new List<string> { "; Claymore II Control: the names of the files in this folder (written by the app)", "[names]" };
        // v2.0.4 (Neon review): a line break in a name can't start a new line in the file
        lines.AddRange(list.OrderBy(e => e.Id, StringComparer.OrdinalIgnoreCase).Select(e => e.Id + " = " + e.Name.Replace('\r', ' ').Replace('\n', ' ')));
        string tmp = IndexPath + $".{Environment.ProcessId}.tmp";
        File.WriteAllLines(tmp, lines, new System.Text.UTF8Encoding(true));
        File.Move(tmp, IndexPath, true);
    }

    string NextId(List<(string Id, string Name)> list)
    {
        for (int i = 1; ; i++)
        {
            string id = $"{_prefix}-{i:00}";
            if (!list.Any(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) && !File.Exists(Path.Combine(D, id + ".ini"))) return id;
        }
    }

    /// <summary>The file of an existing name (an old name-file before the move; a file that never exists for an unsafe one).</summary>
    public string PathOf(string name)
    {
        lock (Gate)
        {
            var e = Read().FirstOrDefault(x => x.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (e.Id is not null) return Path.Combine(D, e.Id + ".ini");
        }
        return IsId(name) ? SafeNames.FileIn(D, SafeNames.Unsafe) : SafeNames.FileIn(D, name);
    }

    /// <summary>The file for <paramref name="name"/>, given a new number (and an index line) when the name is new.</summary>
    public string NewPathOf(string name)
    {
        name = name.Trim();
        lock (Gate)
        {
            var list = Read(true);
            var e = list.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (e.Id is not null) return Path.Combine(D, e.Id + ".ini");
            string id = NextId(list);
            Directory.CreateDirectory(D);
            File.WriteAllText(Path.Combine(D, id + ".ini"), "");     // claims the number before the index names it
            list.Add((id, name));
            Write(list);
            return Path.Combine(D, id + ".ini");
        }
    }

    public bool Exists(string name) => File.Exists(PathOf(name));

    /// <summary>Every name, plus old name-files not moved yet.</summary>
    public List<string> Names()
    {
        var names = new List<string>();
        try
        {
            if (!Directory.Exists(D)) return names;
            lock (Gate) names.AddRange(Read().Select(e => e.Name));
            foreach (var f in Directory.GetFiles(D, "*.ini"))
            {
                string n = Path.GetFileNameWithoutExtension(f);
                if (!n.Equals("index", StringComparison.OrdinalIgnoreCase) && !IsId(n) && !names.Contains(n, StringComparer.OrdinalIgnoreCase)) names.Add(n);
            }
        }
        catch { }
        return names.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Renames: only the index line changes (an old name-file is moved to a number first).</summary>
    public void Rename(string from, string to)
    {
        to = to.Trim();
        lock (Gate)
        {
            if (!Read().Any(e => e.Name.Equals(from, StringComparison.OrdinalIgnoreCase))) MoveOld(from);
            var list = Read(true);
            if (list.Any(e => e.Name.Equals(to, StringComparison.OrdinalIgnoreCase) && !e.Name.Equals(from, StringComparison.OrdinalIgnoreCase)))
                throw new IOException(L.T("A file with that name already exists."));
            int i = list.FindIndex(e => e.Name.Equals(from, StringComparison.OrdinalIgnoreCase));
            if (i < 0) throw new FileNotFoundException(from);
            list[i] = (list[i].Id, to);
            Write(list);
        }
    }

    public void Delete(string name)
    {
        lock (Gate)
        {
            // the index line goes with the next write when this one fails (Read skips names without a file)
            try
            {
                File.Delete(PathOf(name));
                var list = Read(true);
                if (list.RemoveAll(e => e.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)) > 0 || File.Exists(IndexPath)) Write(list);
            }
            catch (Exception e) { AppLog.Write("Deleting a preset / key set: " + e.Message); }
        }
    }

    void MoveOld(string name)
    {
        string old = SafeNames.FileIn(D, name);
        if (!File.Exists(old) || IsId(name)) return;
        var list = Read(true);
        string id = NextId(list);
        File.Move(old, Path.Combine(D, id + ".ini"));
        list.Add((id, name));
        Write(list);
    }

    /// <summary>Once (cheap when there is nothing to do): old name-files get numbers, index lines without a file go.
    /// A name the index already has keeps its numbered file; the old file of the same name is kept as "name (2)".</summary>
    public void Migrate()
    {
        try
        {
            if (!Directory.Exists(D)) return;
            lock (Gate)
            {
                var list = Read(true, out int lines);
                bool changed = lines != list.Count;
                var moved = new List<string>();
                foreach (var f in Directory.GetFiles(D, "*.ini"))
                {
                    string n = Path.GetFileNameWithoutExtension(f);
                    if (n.Equals("index", StringComparison.OrdinalIgnoreCase) || IsId(n)) continue;
                    string name = n;
                    for (int i = 2; list.Any(e => e.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); i++) name = $"{n} ({i})";
                    string id = NextId(list);
                    // copied first, the old file goes after the index names the copy: the bridge always finds one of them
                    try { File.Copy(f, Path.Combine(D, id + ".ini"), true); list.Add((id, name)); moved.Add(f); changed = true; }
                    catch (Exception e) { AppLog.Write("Couldn't number " + f + ": " + e.Message); }
                }
                if (changed) Write(list);
                foreach (var f in moved) try { File.Delete(f); } catch { }
            }
        }
        catch (Exception e) { AppLog.Write("Name index " + D + ": " + e.Message); }
    }
}
