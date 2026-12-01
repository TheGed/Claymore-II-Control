// Claymore II Control bridge — v1.10 (review D2): presets (Profiles\) and macro sets (Macros\) are numbered files
// (preset-01.ini, macros-01.ini); the names the user gave them are in that folder's index.ini ([names] id = name).
// Settings keep naming a preset / set by its name; NamedFile finds the file. A name the index doesn't know is read as
// the old <name>.ini (before the app moved the files, which it does once at start and after a restore).
// Part of the ClaymoreIIBridge class (see ClaymoreIIBridge.cs).

using System;
using System.Collections.Generic;
using System.IO;

static partial class ClaymoreIIBridge
{
    class NameIndex { public string Stamp; public Dictionary<string, string> ByName; }
    static readonly Dictionary<string, NameIndex> nameIndexes = new Dictionary<string, NameIndex>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The file of preset / macro set <paramref name="name"/> in <paramref name="folder"/> ("Profiles" / "Macros").</summary>
    static string NamedFile(string folder, string name)
    {
        string d = Path.Combine(Path.GetDirectoryName(iniPath), folder);
        string id;
        string old = Path.Combine(d, name + ".ini");    // old file name (name was checked by SafeName when read)
        if (IndexOf(d).TryGetValue(name, out id) && (File.Exists(Path.Combine(d, id + ".ini")) || !File.Exists(old))) return Path.Combine(d, id + ".ini");
        return old;
    }

    static Dictionary<string, string> IndexOf(string folder)
    {
        string path = Path.Combine(folder, "index.ini");
        string st = Stamp(path);
        NameIndex ix;
        lock (nameIndexes)
        {
            if (nameIndexes.TryGetValue(folder, out ix) && ix.Stamp == st) return ix.ByName;
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(path))
                    foreach (string raw in File.ReadAllLines(path))
                    {
                        string t = raw.Trim();
                        if (t.Length == 0 || t[0] == ';' || t[0] == '[') continue;
                        int eq = t.IndexOf('='); if (eq <= 0) continue;
                        string fid = t.Substring(0, eq).Trim(), nm = t.Substring(eq + 1).Trim();
                        // ids are only "<word>-<digits>": nothing in the index can point outside the folder
                        int dash = fid.LastIndexOf('-'), num;
                        if (nm.Length == 0 || dash <= 0 || !int.TryParse(fid.Substring(dash + 1), out num) || fid.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) continue;
                        if (!map.ContainsKey(nm) || !File.Exists(Path.Combine(folder, map[nm] + ".ini"))) map[nm] = fid;
                    }
            }
            catch (Exception e) { Log("Name index " + folder + ": " + e.Message); }
            nameIndexes[folder] = new NameIndex { Stamp = st, ByName = map };
            return map;
        }
    }
}
