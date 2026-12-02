using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;

namespace ClaymoreIIControl.Services;

/// <summary>v1.11 (D8) languages. The English text is the key: <c>L.T("Save")</c> for a plain text,
/// <c>L.F($"{n} keys")</c> for one with values (the key is the composite format, "{0} keys"). XAML texts are translated
/// once after <c>InitializeComponent</c> with <see cref="Apply"/>. Translations: <c>Lang\&lt;code&gt;.json</c> (embedded,
/// { "English": "translation" }); a missing one shows the English text. <c>tools\i18n.py check</c> lists missing keys.
/// The language is read once at start (Settings › Appearance › Language restarts the app).</summary>
public static class L
{
    /// <summary>The app's languages: code (file name), name in that language.</summary>
    public static readonly (string Code, string Name)[] Languages =
    {
        ("en", "English"), ("tr", "Türkçe"), ("de", "Deutsch"), ("fr", "Français"), ("es", "Español"),
        ("pt-BR", "Português (Brasil)"), ("ru", "Русский"), ("zh-Hans", "中文（简体）"), ("ja", "日本語"),
        ("ko", "한국어"), ("pl", "Polski"), ("it", "Italiano"),
    };

    static Dictionary<string, string>? _map;
    static HashSet<string>? _missing, _done;

    /// <summary>The language in use ("en", "tr", …).</summary>
    public static string Code { get; private set; } = "en";

    /// <summary>"auto" (or empty) = the Windows display language when the app has it, else English.</summary>
    public static string Resolve(string? setting)
    {
        if (!string.IsNullOrEmpty(setting) && setting != "auto" && Languages.Any(l => l.Code == setting)) return setting;
        var ui = CultureInfo.CurrentUICulture;
        if (ui.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return "zh-Hans";
        if (ui.TwoLetterISOLanguageName == "pt") return "pt-BR";
        string two = ui.TwoLetterISOLanguageName;
        return Languages.Any(l => l.Code == two) ? two : "en";
    }

    /// <param name="missingLog">developer check (--langmissing): remember keys that have no translation</param>
    public static void Init(string? setting, bool missingLog = false)
    {
        Code = Resolve(setting);
        _map = null;
        if (missingLog) _missing = new HashSet<string>();
        if (Code == "en") return;
        try
        {
            using var s = typeof(L).Assembly.GetManifestResourceStream("ClaymoreIIControl.Lang." + Code + ".json");
            if (s is null) { Code = "en"; return; }
            _map = JsonSerializer.Deserialize<Dictionary<string, string>>(s);
        }
        catch (Exception ex) { AppLog.Write("Language " + Code + " couldn't be read: " + ex.Message); _map = null; Code = "en"; }
        if (Code != "en") UseLanguageDates();
    }

    /// <summary>v1.22 (owner: Türkçe app on an English Windows showed English day names in the focus sessions): day and
    /// month names follow the app's language. Only the date names / patterns change; numbers, decimal points and the
    /// rest keep the Windows format (ini values are written with the invariant culture anyway).</summary>
    static void UseLanguageDates()
    {
        try
        {
            var cur = CultureInfo.CurrentCulture;
            var lang = CultureInfo.GetCultureInfo(Code);
            if (cur.TwoLetterISOLanguageName == lang.TwoLetterISOLanguageName) return;
            var c = (CultureInfo)cur.Clone();
            c.DateTimeFormat = (DateTimeFormatInfo)CultureInfo.CreateSpecificCulture(Code).DateTimeFormat.Clone();
            CultureInfo.CurrentCulture = c;
            CultureInfo.DefaultThreadCurrentCulture = c;
        }
        catch (CultureNotFoundException) { }
    }

    /// <summary>Translate a plain text.</summary>
    public static string T(string s)
    {
        if (_map is null || string.IsNullOrEmpty(s)) return s;
        if (_map.TryGetValue(s, out var t) && !string.IsNullOrEmpty(t)) return t;
        if (_missing is not null && !(_done ??= new HashSet<string>(_map.Values)).Contains(s)) _missing.Add(s);   // already translated text passed again: not missing
        return s;
    }

    /// <summary>Translate a text with values: the format ("{0} keys") is the key, the values are put back in.</summary>
    public static string F(FormattableString fs)
    {
        if (_map is null) return fs.ToString(CultureInfo.CurrentCulture);
        string fmt = T(fs.Format);
        try { return string.Format(CultureInfo.CurrentCulture, fmt, fs.GetArguments()); }
        catch (FormatException) { return fs.ToString(CultureInfo.CurrentCulture); }
    }

    /// <summary>Never called: lists WPF's own menu words (text box right-click menu) so tools\i18n.py keys has them;
    /// <see cref="Apply"/> translates those menus like any other.</summary>
    static string[] WpfMenuWords() => new[] { L.T("Cut"), L.T("Copy"), L.T("Paste") };

    /// <summary>v1.20 (review UX-12): never called; names that are translated at run time (L.T(name)) but appear nowhere
    /// else as a literal, so tools\i18n.py keys finds them.</summary>
    static string[] RuntimeWords() => new[] { L.T("Vibrant"), L.T("You can close this tab.") };

    /// <summary>Developer check: write the keys asked for that have no translation (one per line, JSON strings).</summary>
    public static void SaveMissing(string file)
    {
        if (_missing is null) return;
        try { File.WriteAllLines(file, _missing.OrderBy(k => k).Select(k => JsonSerializer.Serialize(k, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))); }
        catch { }
    }

    /// <summary>Translate every text set in XAML under <paramref name="root"/> (texts, contents, headers, tool tips,
    /// automation names, context menus). Bound and code-set texts are left alone. Call once after InitializeComponent.</summary>
    public static T Apply<T>(T root) where T : DependencyObject
    {
        if (_map is null && _missing is null) return root;
        Walk(root, 0);
        return root;
    }

    static void Walk(object o, int depth)
    {
        if (depth > 200 || o is not DependencyObject d) return;
        switch (d)
        {
            case TextBox: return;                                       // user input
            case TextBlock tb:
                if (tb.ReadLocalValue(TextBlock.TextProperty) is string s0 && !System.Windows.Data.BindingOperations.IsDataBound(tb, TextBlock.TextProperty))
                {
                    if (tb.Inlines.Count <= 1) tb.Text = T(s0);
                    else Inlines(tb.Inlines);
                }
                else Inlines(tb.Inlines);
                break;
            case HeaderedContentControl hc when hc.Header is string h: hc.Header = T(h); break;
            case HeaderedItemsControl hi when hi.Header is string h2: hi.Header = T(h2); break;
        }
        if (d is ContentControl cc && cc.Content is string c && !System.Windows.Data.BindingOperations.IsDataBound(cc, ContentControl.ContentProperty))
            cc.Content = T(c);
        if (d is Window w && w.ReadLocalValue(Window.TitleProperty) is string wt) w.Title = T(wt);
        if (d is FrameworkElement fe)
        {
            if (fe.ToolTip is string tt) fe.ToolTip = T(tt);
            else if (fe.ToolTip is DependencyObject tto) Walk(tto, depth + 1);
            if (fe.ContextMenu is { } cm) Walk(cm, depth + 1);
        }
        if (d.ReadLocalValue(AutomationProperties.NameProperty) is string an && an.Length > 0)
            AutomationProperties.SetName(d, T(an));
        foreach (var child in LogicalTreeHelper.GetChildren(d).Cast<object>().ToList()) Walk(child, depth + 1);
    }

    static void Inlines(InlineCollection list)
    {
        foreach (var i in list.ToList())   // setting a Run's text changes the collection
        {
            if (i is Run r && r.ReadLocalValue(Run.TextProperty) is string s) r.Text = T(s);
            else if (i is Span sp) Inlines(sp.Inlines);
            else if (i is InlineUIContainer { Child: { } ch }) Walk(ch, 0);
        }
    }
}
