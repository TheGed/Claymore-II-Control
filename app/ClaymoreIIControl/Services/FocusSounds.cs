using System.IO;
using System.Windows.Media;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.5 focus timer sounds (user: "calm sounds", pickable per event). A choice is stored as a string:
/// "off", "calm:&lt;id&gt;" (made here in code: no sound files, nothing to license), "win:&lt;file&gt;" (a sound from
/// C:\Windows\Media) or "file:&lt;path&gt;" (the user's own .wav / .mp3). Played with WPF's MediaPlayer (volume 0–100).</summary>
public static class FocusSounds
{
    public static readonly (string Id, string Label)[] Calm =
    {
        ("bowl", L.T("Singing bowl")), ("bell", L.T("Soft bell")), ("chime", L.T("Wind chime")), ("marimba", L.T("Marimba")), ("drop", L.T("Rain drops")),
    };

    /// <summary>Calm Windows sounds that exist on this PC (file name, label).</summary>
    public static List<(string File, string Label)> WindowsSounds()
    {
        var list = new List<(string, string)>();
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");
        foreach (var (f, l) in new[] { ("chimes.wav", L.T("Chimes")), ("notify.wav", L.T("Notify")), ("tada.wav", L.T("Tada")), ("Windows Notify Calendar.wav", L.T("Calendar")),
                                      ("Windows Notify Email.wav", L.T("Email")), ("Alarm01.wav", L.T("Alarm 1")), ("Alarm02.wav", L.T("Alarm 2")), ("Alarm03.wav", L.T("Alarm 3")),
                                      ("Ring01.wav", L.T("Ring 1")), ("Ring02.wav", L.T("Ring 2")) })
            if (File.Exists(Path.Combine(dir, f))) list.Add((f, l));
        return list;
    }

    public static string Label(string? choice)
    {
        if (string.IsNullOrEmpty(choice) || choice == "off") return L.T("Off");
        if (choice.StartsWith("calm:")) return Calm.FirstOrDefault(c => c.Id == choice[5..]).Label ?? L.T("Soft bell");
        if (choice.StartsWith("win:")) return L.T("Windows: ") + Path.GetFileNameWithoutExtension(choice[4..]);
        if (choice.StartsWith("file:")) return Path.GetFileName(choice[5..]);
        return L.T("Off");
    }

    static MediaPlayer? _player;

    /// <summary>Plays a choice (no-op for "off" or a missing file). Must be called on the UI thread.</summary>
    public static void Play(string? choice, int volume)
    {
        if (UiTestMode.On) return;                 // v1.9.10: the UI test plays nothing
        try
        {
            string? path = PathOf(choice);
            if (path is null) return;
            _player ??= new MediaPlayer();
            _player.Stop();
            _player.Open(new Uri(path));
            _player.Volume = Math.Clamp(volume, 0, 100) / 100.0;
            _player.Play();
        }
        catch (Exception ex) { AppLog.Write("Focus sound: " + ex.Message); }
    }

    /// <summary>v2.0.4 (Neon review #15): a "file:" sound on a network share (\\server\share, //server). A backup can't
    /// bring one in (opening it would sign in to that server); one the user picks here still works.</summary>
    public static bool IsNetworkPath(string? choice)
    {
        if (choice is null || !choice.StartsWith("file:")) return false;
        string p = choice[5..].Trim();
        if (p.StartsWith(@"\\") || p.StartsWith("//")) return true;
        try { return new Uri(Path.GetFullPath(p)).IsUnc; } catch { return true; }
    }

    static string? PathOf(string? choice)
    {
        if (string.IsNullOrEmpty(choice) || choice == "off") return null;
        if (choice.StartsWith("win:"))
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", Path.GetFileName(choice[4..]));
            return File.Exists(p) ? p : null;
        }
        if (choice.StartsWith("file:")) return File.Exists(choice[5..]) ? choice[5..] : null;
        if (choice.StartsWith("calm:"))
        {
            string id = Calm.Any(c => c.Id == choice[5..]) ? choice[5..] : "bell";
            string dir = Path.Combine(Path.GetTempPath(), "ClaymoreIIControl-sounds");
            string p = Path.Combine(dir, id + "-1.wav");          // -1 = version of the sound; bump when it changes
            if (!File.Exists(p)) { Directory.CreateDirectory(dir); File.WriteAllBytes(p, Wav(Make(id))); }
            return p;
        }
        return null;
    }

    // ---- synthesis: soft attack, slow decays, no hard edges -------------------------------------------------
    const int Rate = 44100;

    static float[] Make(string id)
    {
        switch (id)
        {
            case "bowl":
            {
                // singing bowl: low partials (inharmonic ratios) with a slow beat, long decay
                var s = new float[Rate * 5];
                Partial(s, 0, 220, 1.0, 3.2, 0.06); Partial(s, 0, 221.6, 0.8, 3.0, 0.06);
                Partial(s, 0, 220 * 2.71, 0.45, 2.2, 0.05); Partial(s, 0, 220 * 2.73, 0.35, 2.0, 0.05);
                Partial(s, 0, 220 * 5.15, 0.15, 1.2, 0.04);
                return Finish(s);
            }
            case "chime":
            {
                // wind chime: a few pentatonic bell notes, staggered
                var s = new float[Rate * 4];
                double[] notes = { 1046.5, 1396.9, 1174.7, 1568.0, 1318.5 };
                for (int i = 0; i < notes.Length; i++) Bell(s, (int)(Rate * (0.05 + i * 0.28)), notes[i], 0.6, 1.4);
                return Finish(s);
            }
            case "marimba":
            {
                // marimba: soft wooden notes C5 E5 G5 C6 (fundamental + 4th partial, short decay)
                var s = new float[Rate * 3];
                double[] notes = { 523.25, 659.25, 783.99, 1046.5 };
                for (int i = 0; i < notes.Length; i++)
                {
                    int at = (int)(Rate * (0.02 + i * 0.2));
                    Partial(s, at, notes[i], 1.0, 0.55, 0.004); Partial(s, at, notes[i] * 3.93, 0.18, 0.12, 0.002);
                }
                return Finish(s);
            }
            case "drop":
            {
                // rain drops: short sines that glide down a little
                var s = new float[Rate * 2];
                double[] f = { 1250, 980, 1120 };
                for (int i = 0; i < f.Length; i++)
                {
                    int at = (int)(Rate * (0.03 + i * 0.32));
                    for (int n = 0; n < Rate * 0.35 && at + n < s.Length; n++)
                    {
                        double t = n / (double)Rate;
                        double freq = f[i] * (1 - 0.25 * Math.Min(1, t / 0.08));
                        double env = Math.Min(1, t / 0.003) * Math.Exp(-t / 0.07);
                        s[at + n] += (float)(Math.Sin(2 * Math.PI * freq * t) * env * 0.8);
                    }
                }
                return Finish(s);
            }
            default:
            {
                // soft bell: two notes a fifth apart
                var s = new float[Rate * 4];
                Bell(s, 0, 659.25, 0.8, 2.2); Bell(s, (int)(Rate * 0.35), 987.77, 0.55, 2.0);
                return Finish(s);
            }
        }
    }

    static void Bell(float[] s, int at, double f, double amp, double decay)
    {
        Partial(s, at, f, amp, decay, 0.006);
        Partial(s, at, f * 2.0, amp * 0.35, decay * 0.6, 0.004);
        Partial(s, at, f * 2.76, amp * 0.18, decay * 0.4, 0.003);
        Partial(s, at, f * 5.4, amp * 0.06, decay * 0.2, 0.002);
    }

    /// <summary>Adds one sine with a short attack and an exponential decay (seconds to 1/e).</summary>
    static void Partial(float[] s, int at, double f, double amp, double decay, double attack)
    {
        for (int n = 0; at + n < s.Length; n++)
        {
            double t = n / (double)Rate;
            double env = Math.Min(1, t / attack) * Math.Exp(-t / decay);
            if (env < 0.0005 && t > attack) break;
            s[at + n] += (float)(Math.Sin(2 * Math.PI * f * t) * amp * env);
        }
    }

    /// <summary>Peak 0.7 and a 0.3 s fade at the end.</summary>
    static float[] Finish(float[] s)
    {
        float peak = 0.0001f;
        foreach (var v in s) peak = Math.Max(peak, Math.Abs(v));
        int fade = (int)(Rate * 0.3);
        for (int i = 0; i < s.Length; i++)
        {
            double k = 0.7 / peak;
            if (i > s.Length - fade) k *= (s.Length - i) / (double)fade;
            s[i] = (float)(s[i] * k);
        }
        return s;
    }

    static byte[] Wav(float[] s)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        int bytes = s.Length * 2;
        w.Write("RIFF"u8.ToArray()); w.Write(36 + bytes); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(bytes);
        foreach (var v in s) w.Write((short)Math.Clamp(v * 32767, -32768, 32767));
        w.Flush();
        return ms.ToArray();
    }
}
