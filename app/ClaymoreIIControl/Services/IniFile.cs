using System.IO;

namespace ClaymoreIIControl.Services;

/// <summary>Minimal INI editor that keeps comments and order; used for the shared ClaymoreIIBridge.ini.</summary>
public sealed class IniFile
{
    readonly string _path;
    List<string> _lines = new();

    public IniFile(string path) { _path = path; Load(); }

    public string Path => _path;
    public bool Exists => File.Exists(_path);

    /// <summary>v2.0.6 (review): the file is there but couldn't be read (another program holds it). Such a file is never
    /// taken for an empty one: <see cref="Save"/> refuses until a <see cref="Load"/> worked, so it can't be written over.</summary>
    public bool Unread { get; private set; }
    string _why = "";

    public void Load()
    {
        for (int tryNo = 1; ; tryNo++)
        {
            try { _lines = File.Exists(_path) ? File.ReadAllLines(_path).ToList() : new List<string>(); Unread = false; return; }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { _lines = new List<string>(); Unread = false; return; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (tryNo < 5) { Thread.Sleep(25); continue; }        // the bridge or a virus scanner is at it: a moment later it's free
                Unread = true; _why = e.Message;                       // the lines read before stay (only for showing them)
                return;
            }
        }
    }

    public void Save()
    {
        if (Unread) throw new IOException(L.F($"{System.IO.Path.GetFileName(_path)} couldn't be read, so nothing was changed ({_why})"));
        string tmp = $"{_path}.{Environment.ProcessId}.{Environment.CurrentManagedThreadId}.tmp";   // v2.0.4 (Neon review #8): never the bridge's temporary file
        File.WriteAllLines(tmp, _lines);
        for (int tryNo = 1; ; tryNo++)
        {
            try { File.Move(tmp, _path, overwrite: true); return; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // v2.0.6 (review): the swap fails while the bridge reads the file; that takes a few ms
                if (tryNo < 6) { Thread.Sleep(30); continue; }
                try { File.Delete(tmp); } catch { }
                throw;
            }
        }
    }

    (int start, int end) Section(string name)
    {
        int start = -1;
        for (int i = 0; i < _lines.Count; i++)
        {
            string t = _lines[i].Trim();
            if (!t.StartsWith('[')) continue;
            if (start >= 0) return (start, i);
            if (string.Equals(t.Trim('[', ']').Trim(), name, StringComparison.OrdinalIgnoreCase)) start = i;
        }
        return (start, _lines.Count);
    }

    static bool IsKey(string line, string key, out int eq)
    {
        eq = line.IndexOf('=');
        string t = line.TrimStart();
        return eq > 0 && !t.StartsWith(';') && string.Equals(line[..eq].Trim(), key, StringComparison.OrdinalIgnoreCase);
    }

    public string? Get(string section, string key)
    {
        var (s, e) = Section(section);
        if (s < 0) return null;
        for (int i = s + 1; i < e; i++)
            if (IsKey(_lines[i], key, out int eq)) return _lines[i][(eq + 1)..].Trim();
        return null;
    }

    public void Set(string section, string key, string value)
    {
        // v1.9.14 (Kaan's PR #3): one line per value - a line break inside a value (pasted text) would add keys or sections
        value = value.Replace('\r', ' ').Replace('\n', ' ');
        var (s, e) = Section(section);
        if (s < 0)
        {
            if (_lines.Count > 0 && _lines[^1].Trim().Length > 0) _lines.Add("");
            _lines.Add($"[{section}]");
            _lines.Add($"{key} = {value}");
            return;
        }
        for (int i = s + 1; i < e; i++)
            if (IsKey(_lines[i], key, out _)) { _lines[i] = $"{key} = {value}"; return; }
        int at = e;
        while (at > s + 1 && _lines[at - 1].Trim().Length == 0) at--;
        _lines.Insert(at, $"{key} = {value}");
    }

    public void Remove(string section, string key)
    {
        var (s, e) = Section(section);
        if (s < 0) return;
        for (int i = e - 1; i > s; i--)
            if (IsKey(_lines[i], key, out _)) _lines.RemoveAt(i);
    }

    /// <summary>Section names in file order.</summary>
    public List<string> Sections() =>
        _lines.Select(l => l.Trim()).Where(t => t.StartsWith('[') && t.EndsWith(']')).Select(t => t.Trim('[', ']').Trim()).ToList();

    public void RemoveSection(string section)
    {
        // v1.9.5: a hand-edited file can have the same section twice; remove every copy
        for (int guard = 0; guard < 50; guard++)
        {
            var (s, e) = Section(section);
            if (s < 0) break;
            _lines.RemoveRange(s, e - s);
        }
    }

    public List<KeyValuePair<string, string>> Entries(string section)
    {
        var list = new List<KeyValuePair<string, string>>();
        var (s, e) = Section(section);
        if (s < 0) return list;
        for (int i = s + 1; i < e; i++)
        {
            string t = _lines[i].Trim();
            int eq = t.IndexOf('=');
            if (t.Length == 0 || t.StartsWith(';') || eq <= 0) continue;
            list.Add(new(t[..eq].Trim(), t[(eq + 1)..].Trim()));
        }
        return list;
    }
}
