using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.5 app updates (user, 2026-11-18): Settings › Updates (on/off, Check now), the tray, at start and once a
/// day when switched on. The latest release comes straight from GitHub's public API (v1.20: the old way through the GitHub
/// CLI for the private repo is gone, review SEC-10). The Setup is only run after its SHA-256 matches the release's
/// SHA256SUMS.txt; the installer is per-user (no admin). v2.0 (review SEC-3): also check its signature.</summary>
public static class Updater
{
    public const string Repo = "TheGed/Claymore-II-Control";

    public sealed record Release(Version Version, string Tag, string Name, string Notes, string SetupAsset, string? SetupUrl, string? SumsUrl);

    public static Version Current => typeof(Updater).Assembly.GetName().Version is { } v ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new Version(0, 0, 0);

    /// <summary>v1.20 (review COD-3): no limit on the whole request (a 55 MB Setup on a slow line takes minutes); each
    /// read has its own limit instead (<see cref="ReadLimit"/>).</summary>
    static readonly HttpClient Http = MakeHttp();
    static readonly TimeSpan ReadLimit = TimeSpan.FromSeconds(30);
    static HttpClient MakeHttp()
    {
        var h = new HttpClient { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("ClaymoreIIControl-updater");     // GitHub needs a user agent
        h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return h;
    }

    /// <summary>The latest release, or null with a reason (network error, GitHub's answer).</summary>
    public static async Task<(Release? Release, string? Error)> LatestAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(ReadLimit);
            using var resp = await Http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest", cts.Token);
            if (resp.IsSuccessStatusCode) return (Parse(await resp.Content.ReadAsStringAsync(cts.Token)), null);
            return (null, L.F($"GitHub returned {(int)resp.StatusCode}"));
        }
        catch (Exception ex)
        {
            AppLog.Write("Update check: " + ex.Message);
            return (null, L.T("Can't check right now: no internet, or GitHub didn't respond."));
        }
    }

    // v1.9.14 (security, Kaan's PR #3): the tag and the asset name become a folder / file name
    internal static readonly System.Text.RegularExpressions.Regex SafeName = new(@"^[A-Za-z0-9][A-Za-z0-9._\-]{0,99}$");

    /// <summary>Direct downloads only come from GitHub over https (the release API names the address).</summary>
    internal static bool IsGitHubUrl(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
        && (u.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) || u.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase));

    static Release? Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        string tag = r.GetProperty("tag_name").GetString() ?? "";
        if (!SafeName.IsMatch(tag) || !Version.TryParse(tag.TrimStart('v', 'V'), out var v)) return null;
        v = new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        string? setup = null, setupUrl = null, sumsUrl = null;
        foreach (var a in r.GetProperty("assets").EnumerateArray())
        {
            string name = a.GetProperty("name").GetString() ?? "";
            string? url = a.GetProperty("browser_download_url").GetString();
            if (name.EndsWith("-Setup.exe", StringComparison.OrdinalIgnoreCase) && SafeName.IsMatch(name)) { setup = name; setupUrl = url; }
            else if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase)) sumsUrl = url;
        }
        if (setup is null) return null;
        return new Release(v, tag, r.GetProperty("name").GetString() ?? tag, r.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "", setup, setupUrl, sumsUrl);
    }

    /// <summary>Downloads the Setup into %TEMP%, checks its SHA-256 against SHA256SUMS.txt and returns its path.
    /// <paramref name="progress"/> gets 0–100 while the Setup comes in (or -1 when its size is unknown).</summary>
    public static async Task<string> DownloadAsync(Release rel, IProgress<int>? progress = null)
    {
        string dir = Path.Combine(Path.GetTempPath(), "ClaymoreIIControl-update", rel.Tag);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        string setup = Path.Combine(dir, rel.SetupAsset), sums = Path.Combine(dir, "SHA256SUMS.txt");
        if (rel.SetupUrl is null || rel.SumsUrl is null) throw new InvalidOperationException(L.T("The update couldn't be verified because its verification file is missing."));
        if (!IsGitHubUrl(rel.SetupUrl) || !IsGitHubUrl(rel.SumsUrl)) throw new InvalidOperationException(L.T("The release points to a download outside GitHub, so it isn't installed."));
        await FetchAsync(rel.SumsUrl, sums, 1024 * 1024, null);
        await FetchAsync(rel.SetupUrl, setup, 500L * 1024 * 1024, progress);
        string want = File.ReadAllLines(sums).Select(l => l.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(p => p.Length >= 2 && p[^1].TrimStart('*').Equals(rel.SetupAsset, StringComparison.OrdinalIgnoreCase))
            .Select(p => p[0]).FirstOrDefault() ?? "";
        string got;
        using (var f = File.OpenRead(setup)) got = Convert.ToHexString(SHA256.HashData(f));
        if (want.Length != 64 || !got.Equals(want, StringComparison.OrdinalIgnoreCase))
        {
            try { File.Delete(setup); } catch { }
            throw new InvalidOperationException(L.T("The downloaded file didn't pass the integrity check, so the update wasn't installed."));
        }
        return setup;
    }

    /// <summary>v1.20 (COD-3): streams one file to disk; every read must bring data within 30 s, the whole download has no
    /// limit; at most <paramref name="max"/> bytes.</summary>
    static async Task FetchAsync(string url, string path, long max, IProgress<int>? progress)
    {
        using var head = new CancellationTokenSource(ReadLimit);
        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, head.Token);
        resp.EnsureSuccessStatusCode();
        long? total = resp.Content.Headers.ContentLength;
        if (total > max) throw new InvalidOperationException(L.T("The download is larger than expected, so it isn't installed."));
        await using var src = await resp.Content.ReadAsStreamAsync(head.Token);
        await using var dst = File.Create(path);
        var buf = new byte[81920];
        long got = 0; int lastPct = -2;
        while (true)
        {
            using var cts = new CancellationTokenSource(ReadLimit);
            int n;
            try { n = await src.ReadAsync(buf, cts.Token); }
            catch (OperationCanceledException) { throw new InvalidOperationException(L.T("The download stopped (nothing downloaded for 30 seconds).")); }
            if (n == 0) break;
            got += n;
            if (got > max) throw new InvalidOperationException(L.T("The download is larger than expected, so it isn't installed."));
            await dst.WriteAsync(buf.AsMemory(0, n));
            int pct = total > 0 ? (int)(got * 100 / total.Value) : -1;
            if (pct != lastPct) { lastPct = pct; progress?.Report(pct); }
        }
    }
}
