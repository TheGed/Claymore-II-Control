using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.5 app updates (user, 2026-11-18): Settings › Updates (on/off, Check now), the tray, at start and once a
/// day when switched on. The latest release comes from GitHub: directly once the repo is public (v2.0), and while it is
/// private through the GitHub CLI (gh) already signed in on this PC (no token is stored in the app). The Setup is only
/// run after its SHA-256 matches the release's SHA256SUMS.txt; the installer is per-user (no admin).</summary>
public static class Updater
{
    public const string Repo = "TheGed/Claymore-II-Control";

    public sealed record Release(Version Version, string Tag, string Name, string Notes, string SetupAsset, string? SetupUrl, string? SumsUrl, bool ViaGh);

    public static Version Current => typeof(Updater).Assembly.GetName().Version is { } v ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new Version(0, 0, 0);

    static readonly HttpClient Http = MakeHttp();
    static HttpClient MakeHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd(L.T("ClaymoreIIControl-updater"));     // GitHub needs a user agent
        h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return h;
    }

    /// <summary>The latest release, or null with a reason ("private and no gh", network error…).</summary>
    public static async Task<(Release? Release, string? Error)> LatestAsync()
    {
        try
        {
            using var resp = await Http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest");
            if (resp.IsSuccessStatusCode) return (Parse(await resp.Content.ReadAsStringAsync(), false), null);
            if ((int)resp.StatusCode != 404) return (null, L.F($"GitHub answered {(int)resp.StatusCode}"));
        }
        catch (Exception ex) { AppLog.Write("Update check (direct): " + ex.Message); }
        // 404 = private repo (until v2.0): ask the GitHub CLI signed in on this PC
        string? gh = GhPath();
        if (gh is null) return (null, L.T("Can't check yet: the app's GitHub page is private until v2.0 (or there's no internet)."));
        var (code, json) = await RunGh(gh, L.F($"release view --repo {Repo} --json tagName,name,body,assets"));
        if (code != 0) return (null, L.T("The GitHub CLI couldn't read the releases (signed in? `gh auth status`)."));
        return (Parse(json, true), null);
    }

    // v1.9.14 (security, Kaan's PR #3): the tag and the asset name become a folder / file name and gh arguments
    internal static readonly System.Text.RegularExpressions.Regex SafeName = new(@"^[A-Za-z0-9][A-Za-z0-9._\-]{0,99}$");

    /// <summary>Direct downloads only come from GitHub over https (the release API names the address).</summary>
    internal static bool IsGitHubUrl(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
        && (u.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) || u.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase));

    static Release? Parse(string json, bool viaGh)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        string tag = (viaGh ? r.GetProperty("tagName") : r.GetProperty("tag_name")).GetString() ?? "";
        if (!SafeName.IsMatch(tag) || !Version.TryParse(tag.TrimStart('v', 'V'), out var v)) return null;
        v = new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        string? setup = null, setupUrl = null, sumsUrl = null;
        foreach (var a in r.GetProperty("assets").EnumerateArray())
        {
            string name = a.GetProperty("name").GetString() ?? "";
            string? url = viaGh ? (a.TryGetProperty("url", out var u) ? u.GetString() : null) : a.GetProperty("browser_download_url").GetString();
            if (name.EndsWith("-Setup.exe", StringComparison.OrdinalIgnoreCase) && SafeName.IsMatch(name)) { setup = name; setupUrl = url; }
            else if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase)) sumsUrl = url;
        }
        if (setup is null) return null;
        return new Release(v, tag, r.GetProperty("name").GetString() ?? tag, r.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "", setup, setupUrl, sumsUrl, viaGh);
    }

    /// <summary>Downloads the Setup into %TEMP%, checks its SHA-256 against SHA256SUMS.txt and returns its path.</summary>
    public static async Task<string> DownloadAsync(Release rel)
    {
        string dir = Path.Combine(Path.GetTempPath(), L.T("ClaymoreIIControl-update"), rel.Tag);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        string setup = Path.Combine(dir, rel.SetupAsset), sums = Path.Combine(dir, "SHA256SUMS.txt");
        if (rel.ViaGh)
        {
            string gh = GhPath() ?? throw new InvalidOperationException(L.T("The GitHub CLI is gone."));
            var (code, _) = await RunGh(gh, $"release download {rel.Tag} --repo {Repo} --dir \"{dir}\" --pattern \"{rel.SetupAsset}\" --pattern SHA256SUMS.txt");
            if (code != 0) throw new InvalidOperationException(L.T("The download through the GitHub CLI failed."));
        }
        else
        {
            if (rel.SetupUrl is null || rel.SumsUrl is null) throw new InvalidOperationException(L.T("The release has no checksum file."));
            if (!IsGitHubUrl(rel.SetupUrl) || !IsGitHubUrl(rel.SumsUrl)) throw new InvalidOperationException(L.T("The release points to a download outside GitHub, so it isn't installed."));
            await File.WriteAllBytesAsync(setup, await Http.GetByteArrayAsync(rel.SetupUrl));
            await File.WriteAllBytesAsync(sums, await Http.GetByteArrayAsync(rel.SumsUrl));
        }
        if (!File.Exists(sums)) throw new InvalidOperationException("The release has no checksum file (SHA256SUMS.txt), so it isn't installed.");
        string want = File.ReadAllLines(sums).Select(l => l.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(p => p.Length >= 2 && p[^1].TrimStart('*').Equals(rel.SetupAsset, StringComparison.OrdinalIgnoreCase))
            .Select(p => p[0]).FirstOrDefault() ?? "";
        string got;
        using (var f = File.OpenRead(setup)) got = Convert.ToHexString(SHA256.HashData(f));
        if (want.Length != 64 || !got.Equals(want, StringComparison.OrdinalIgnoreCase))
        {
            try { File.Delete(setup); } catch { }
            throw new InvalidOperationException(L.T("The download doesn't match its checksum, so it isn't installed."));
        }
        return setup;
    }

    /// <summary>gh.exe on PATH or in its usual folders (per-user and machine installs).</summary>
    static string? GhPath()
    {
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
        dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), L.T("GitHub CLI")));
        dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", L.T("GitHub CLI")));
        foreach (var d in dirs)
        {
            try { string p = Path.Combine(d.Trim(), "gh.exe"); if (File.Exists(p)) return p; } catch { }
        }
        return null;
    }

    static async Task<(int Code, string Out)> RunGh(string gh, string args)
    {
        var psi = new ProcessStartInfo(gh, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using var p = Process.Start(psi)!;
        var outTask = p.StandardOutput.ReadToEndAsync();
        _ = p.StandardError.ReadToEndAsync();
        var done = p.WaitForExitAsync();
        if (await Task.WhenAny(done, Task.Delay(TimeSpan.FromMinutes(3))) != done) { try { p.Kill(true); } catch { } return (-1, ""); }
        return (p.ExitCode, await outTask);
    }
}
