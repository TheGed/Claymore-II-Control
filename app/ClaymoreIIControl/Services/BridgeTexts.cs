using System.IO;
using System.Text;

namespace ClaymoreIIControl.Services;

/// <summary>v1.21 (review UX-2): the background helper shows a few texts of its own (the panic-keys note, the wheel
/// hints near the mouse). It has no translations, so the app writes them in the chosen language to
/// <c>BridgeTexts.ini</c> next to the helper's settings (one <c>key = text</c> per line); the helper reads that file
/// when it shows one and falls back to English when the file or a line is missing.</summary>
public static class BridgeTexts
{
    public const string FileName = "BridgeTexts.ini";

    /// <summary>Writes the file when its content changed (called once at start, after the language is known).</summary>
    public static void Write()
    {
        try
        {
            string dir = Path.GetDirectoryName(AppSettings.BridgeIniPath())!;
            if (!Directory.Exists(dir)) return;
            var sb = new StringBuilder();
            sb.Append("; Written by Claymore II Control in the app's language (").Append(L.Code).Append("); the background helper shows these.\r\n");
            sb.Append("; Changes here are overwritten at the next start of the app.\r\n");
            void Line(string key, string text) => sb.Append(key).Append(" = ").Append(text.Replace("\r", " ").Replace("\n", " ")).Append("\r\n");
            foreach (var (mode, name) in new[] { ("volume", L.T("Volume")), ("scroll", L.T("Scroll")), ("hscroll", L.T("Scroll sideways")),
                                                 ("zoom", L.T("Zoom")), ("brightness", L.T("Screen brightness")), ("macros", L.T("Shortcuts")) })
            {
                Line("wheel_" + mode, L.F($"Wheel: {name}"));
                Line("wheel_" + mode + "_held", L.F($"Wheel: {name} (held)"));
            }
            Line("panic_1", L.T("Macros and key assignments are off now (you held both Ctrl keys + Esc)."));
            Line("panic_2", L.T("Turn them on again in Claymore II Control › Macros & Wheel."));
            string path = Path.Combine(dir, FileName), text = sb.ToString();
            if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == text) return;
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            File.Move(tmp, path, true);
        }
        catch (Exception ex) { AppLog.Write("Helper texts not written: " + ex.Message); }
    }
}
