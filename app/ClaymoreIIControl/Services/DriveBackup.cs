using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.4 Google Drive backup (user, 2026-11-18: one Google Cloud project made by the owner, users only sign in;
/// automatic once a day when something changed, keeps the last 10; off by default).
/// <para>Sign-in: Google's "installed app" flow in the user's browser: a one-off listener on 127.0.0.1 (a random port,
/// no admin rights) receives the code, PKCE protects it. Scope <c>drive.file</c>: the app sees only the files it made
/// itself (its backup folder), nothing else in the user's Drive. The refresh token is encrypted with Windows (DPAPI,
/// this user on this PC) in drive-token.bin next to the settings; it is never part of a backup zip.</para>
/// <para>Nothing goes online unless the user connects; the only hosts are accounts.google.com, oauth2.googleapis.com
/// and www.googleapis.com.</para></summary>
sealed partial class DriveBackup
{
    // The owner's Google Cloud project (docs/google-drive-setup.md). Google calls a desktop app's secret "not treated as
    // a secret" (it ships in every copy); PKCE is what protects the sign-in. v1.9.13 (user): the values are NOT in git -
    // they live in the git-ignored DriveClient.local.cs (partial method below) and get built into the release.
    // Without that file the app says "not set up yet".
    static partial void BuiltInClient(ref string id, ref string secret);
    static readonly (string Id, string Secret) BuiltIn = Load();
    static (string, string) Load() { string id = "", secret = ""; BuiltInClient(ref id, ref secret); return (id, secret); }
    static string BuiltInClientId => BuiltIn.Id;
    static string BuiltInClientSecret => BuiltIn.Secret;
    public const string FolderName = "Claymore II Control backups";
    public const int Keep = 10;

    readonly AppSettings _app;
    public DriveBackup(AppSettings app) { _app = app; }

    string ClientId => !string.IsNullOrWhiteSpace(_app.DriveClientId) ? _app.DriveClientId!.Trim() : BuiltInClientId;
    string ClientSecret => !string.IsNullOrWhiteSpace(_app.DriveClientId) ? (_app.DriveClientSecret ?? "").Trim() : BuiltInClientSecret;

    /// <summary>False until the owner has put a client ID into the app (or the user entered their own).</summary>
    public bool SetUp => ClientId.Length > 0;
    public bool Connected => SetUp && File.Exists(TokenPath);

    /// <summary>Kept apart from app.json so it never goes into a backup (and doesn't make every backup look "changed").</summary>
    public sealed class State { public string? FolderId { get; set; } public DateTime LastUpload { get; set; } public string? LastHash { get; set; } public string? LastError { get; set; } }
    public State St { get; } = LoadState();
    static string StatePath => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "drive-state.json");
    static State LoadState() { try { return JsonSerializer.Deserialize<State>(File.ReadAllText(StatePath)) ?? new(); } catch { return new(); } }
    public void SaveState()     // v1.20 (COD-8): through a temporary file
    {
        try { string tmp = StatePath + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(St)); File.Move(tmp, StatePath, true); }
        catch (Exception e) { AppLog.Write("Drive state couldn't be saved: " + e.Message); }
    }

    static string TokenPath => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "drive-token.bin");
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };
    string? _access; DateTime _accessUntil;

    // ---- sign-in ------------------------------------------------------------------------------------------
    /// <summary>Opens Google's sign-in page and waits (up to 5 minutes) for the answer. Returns null on success, else why not.</summary>
    public async Task<string?> ConnectAsync(CancellationToken ct = default)
    {
        if (!SetUp) return L.T("Google Drive backup isn't set up in this copy of the app yet.");
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            string redirect = $"http://127.0.0.1:{port}/";
            string verifier = B64Url(RandomNumberGenerator.GetBytes(32)), state = B64Url(RandomNumberGenerator.GetBytes(16));
            string challenge = B64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
            string url = "https://accounts.google.com/o/oauth2/v2/auth?response_type=code&access_type=offline&prompt=consent" +
                         "&client_id=" + Uri.EscapeDataString(ClientId) + "&redirect_uri=" + Uri.EscapeDataString(redirect) +
                         "&scope=" + Uri.EscapeDataString("https://www.googleapis.com/auth/drive.file") +
                         "&code_challenge=" + challenge + "&code_challenge_method=S256&state=" + state;
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            string? code = null, error = null;
            while (code is null && error is null)
            {
                using var client = await listener.AcceptTcpClientAsync(timeout.Token);
                using var stream = client.GetStream();
                var buf = new byte[8192];
                // v1.9.15 (review S8): a connection that says nothing (a browser's pre-connect, another local program)
                // gets 5 s, then the next one is taken; before, it could hold the sign-in for the whole 5 minutes
                int n;
                using (var one = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token))
                {
                    one.CancelAfter(TimeSpan.FromSeconds(5));
                    try { n = await stream.ReadAsync(buf, one.Token); }
                    catch (OperationCanceledException) when (!timeout.IsCancellationRequested) { continue; }
                }
                if (n == 0) continue;
                string first = Encoding.ASCII.GetString(buf, 0, n).Split('\n')[0];          // GET /?code=...&state=... HTTP/1.1
                var parts = first.Split(' ');
                if (parts.Length < 2 || !parts[1].StartsWith("/?")) { await Reply(stream, 404, L.T("Not found")); continue; }   // e.g. /favicon.ico
                var q = Query(parts[1][2..]);
                if (q.GetValueOrDefault("state") != state) { await Reply(stream, 400, L.T("This sign-in request doesn't match the one from Claymore II Control. You can close this tab.")); continue; }
                q.TryGetValue("code", out code);
                if (code is null) error = q.GetValueOrDefault("error") is "access_denied" ? L.T("You didn't allow access.") : L.T("Google didn't sign you in (") + q.GetValueOrDefault("error", L.T("no code")) + ").";
                // v1.19: a finished page that closes itself (browsers may refuse; then it says so)
                if (code is not null) await Reply(stream, 200, L.T("Connected to Google Drive"), L.T("You can close this tab."), true, true);
                else await Reply(stream, 200, L.T("Not connected"), L.T("You can close this tab and try again in the app."), false, true);
            }
            if (error is not null) return error;

            var tok = await PostForm("https://oauth2.googleapis.com/token", new()
            {
                ["code"] = code!, ["client_id"] = ClientId, ["client_secret"] = ClientSecret, ["redirect_uri"] = redirect,
                ["grant_type"] = "authorization_code", ["code_verifier"] = verifier,
            });
            if (!tok.TryGetProperty("refresh_token", out var rt)) return L.T("The app couldn't keep access to Google Drive. Please try connecting again.");
            SaveToken(rt.GetString()!);
            _access = tok.GetProperty("access_token").GetString(); _accessUntil = DateTime.UtcNow.AddSeconds(tok.GetProperty("expires_in").GetInt32() - 60);
            return null;
        }
        catch (OperationCanceledException) { return L.T("Google didn't respond within 5 minutes."); }
        catch (Exception ex) { AppLog.Write("Drive connect: " + ex.Message); return L.T("Couldn't connect: ") + ex.Message; }
        finally { listener.Stop(); }
    }

    /// <summary>Forgets the access on this PC and tells Google to revoke it.</summary>
    public async Task DisconnectAsync()
    {
        string? rt = LoadToken();
        try { File.Delete(TokenPath); } catch { }
        _access = null; St.FolderId = null; St.LastHash = null; SaveState();
        if (rt is null) return;
        try { await Http.PostAsync("https://oauth2.googleapis.com/revoke", new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = rt })); } catch { }
    }

    // ---- Drive calls ------------------------------------------------------------------------------------------
    public sealed record DriveFile(string Id, string Name, DateTime Created, long Size);

    /// <summary>Uploads a backup zip into the app's folder and deletes the oldest beyond <see cref="Keep"/>.</summary>
    public async Task UploadAsync(string zipPath, string name)
    {
        string folder = await FolderAsync();
        var meta = JsonSerializer.Serialize(new { name, parents = new[] { folder }, mimeType = "application/zip" });
        using var content = new MultipartContent("related");
        content.Add(new StringContent(meta, Encoding.UTF8, "application/json"));
        var file = new ByteArrayContent(await File.ReadAllBytesAsync(zipPath));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        content.Add(file);
        await Send(HttpMethod.Post, "https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart&fields=id", content);
        var list = await ListAsync();
        foreach (var old in list.Skip(Keep))
            try { await Send(HttpMethod.Delete, "https://www.googleapis.com/drive/v3/files/" + old.Id, null); } catch { }
    }

    /// <summary>The backups in the app's folder, newest first.</summary>
    public async Task<List<DriveFile>> ListAsync()
    {
        string folder = await FolderAsync();
        string q = Uri.EscapeDataString($"'{folder}' in parents and trashed=false");
        var doc = await Send(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files?q={q}&orderBy=createdTime%20desc&pageSize=100&fields=files(id,name,createdTime,size)", null);
        var list = new List<DriveFile>();
        foreach (var f in doc.GetProperty("files").EnumerateArray())
            list.Add(new DriveFile(f.GetProperty("id").GetString()!, f.GetProperty("name").GetString()!,
                f.TryGetProperty("createdTime", out var c) ? c.GetDateTime().ToLocalTime() : DateTime.MinValue,
                f.TryGetProperty("size", out var s) && long.TryParse(s.GetString(), out long sz) ? sz : 0));
        return list;
    }

    public async Task DownloadAsync(string id, string toPath)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{id}?alt=media");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await AccessAsync());
        using var res = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
        res.EnsureSuccessStatusCode();
        // v1.9.15 (review S8): a backup is a few KB; never read more than 20 MB into memory
        const long Max = 20L * 1024 * 1024;
        if (res.Content.Headers.ContentLength > Max) throw new IOException(L.T("That file is too big to be a Claymore II Control backup."));
        await using var src = await res.Content.ReadAsStreamAsync();
        using var mem = new MemoryStream();
        var b = new byte[81920];
        for (int r; (r = await src.ReadAsync(b)) > 0;)
        {
            mem.Write(b, 0, r);
            if (mem.Length > Max) throw new IOException(L.T("That file is too big to be a Claymore II Control backup."));
        }
        await File.WriteAllBytesAsync(toPath, mem.ToArray());
    }

    async Task<string> FolderAsync()
    {
        if (!string.IsNullOrEmpty(St.FolderId))
        {
            // v2.0.6 (review): a folder the user put into Drive's trash still takes uploads, and goes for good after 30 days
            try
            {
                var f = await Send(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{St.FolderId}?fields=trashed", null);
                if (!(f.TryGetProperty("trashed", out var t) && t.ValueKind == JsonValueKind.True)) return St.FolderId!;
                St.FolderId = null;
            }
            catch (IOException) when (St.FolderId is null) { }        // deleted: Send forgot it
        }
        string q = Uri.EscapeDataString($"name='{FolderName}' and mimeType='application/vnd.google-apps.folder' and trashed=false");
        var doc = await Send(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files?q={q}&fields=files(id)", null);
        string? id = doc.GetProperty("files").EnumerateArray().Select(f => f.GetProperty("id").GetString()).FirstOrDefault();
        if (id is null)
        {
            var body = new StringContent(JsonSerializer.Serialize(new { name = FolderName, mimeType = "application/vnd.google-apps.folder" }), Encoding.UTF8, "application/json");
            id = (await Send(HttpMethod.Post, "https://www.googleapis.com/drive/v3/files?fields=id", body)).GetProperty("id").GetString();
        }
        St.FolderId = id; SaveState();
        return id!;
    }

    async Task<JsonElement> Send(HttpMethod method, string url, HttpContent? content)
    {
        using var req = new HttpRequestMessage(method, url) { Content = content };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await AccessAsync());
        using var res = await Http.SendAsync(req);
        if (res.StatusCode == HttpStatusCode.NotFound && St.FolderId is not null) { St.FolderId = null; SaveState(); }   // folder deleted in Drive: found / made again next time
        string text = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new IOException(L.F($"Google Drive error {(int)res.StatusCode}: {Short(text)}"));
        if (text.Length == 0) return default;
        using var doc = JsonDocument.Parse(text);        // v2.0.4 (Neon review #9): the document goes back to its pool
        return doc.RootElement.Clone();
    }

    async Task<string> AccessAsync()
    {
        if (_access is not null && DateTime.UtcNow < _accessUntil) return _access;
        string rt = LoadToken() ?? throw new IOException(L.T("Not connected to Google Drive."));
        JsonElement tok;
        try
        {
            tok = await PostForm("https://oauth2.googleapis.com/token", new()
            { ["refresh_token"] = rt, ["client_id"] = ClientId, ["client_secret"] = ClientSecret, ["grant_type"] = "refresh_token" });
        }
        catch (IOException ex) when (ex.Message.Contains("invalid_grant"))
        {
            try { File.Delete(TokenPath); } catch { }                     // revoked in the Google account: connect again
            throw new IOException(L.T("Google Drive access was removed; please connect again."));
        }
        _access = tok.GetProperty("access_token").GetString(); _accessUntil = DateTime.UtcNow.AddSeconds(tok.GetProperty("expires_in").GetInt32() - 60);
        return _access!;
    }

    static async Task<JsonElement> PostForm(string url, Dictionary<string, string> form)
    {
        using var res = await Http.PostAsync(url, new FormUrlEncodedContent(form));
        string text = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new IOException(L.F($"Google error {(int)res.StatusCode}: {Short(text)}"));
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }

    static string Short(string s) { s = s.Replace("\n", " ").Replace("\r", ""); return s.Length > 160 ? s[..160] + "…" : s; }

    static Task Reply(NetworkStream s, int code, string text) => Reply(s, code, "Claymore II Control", text, false, false);

    /// <summary>The page the browser shows after Google's answer: a small card in the app's colours (light or dark like the
    /// browser), with <paramref name="autoClose"/> a round mark. v2.0.1: no auto-close try any more (browsers block
    /// window.close for this tab, owner's laptop test): the page just says the tab can be closed.</summary>
    static async Task Reply(NetworkStream s, int code, string title, string text, bool ok, bool autoClose)
    {
        string E(string t) => WebUtility.HtmlEncode(t);
        string icon = ok ? "<path d='M7 12.5l3.2 3.2L17 9' fill='none' stroke='#fff' stroke-width='2.4' stroke-linecap='round' stroke-linejoin='round'/>"
                         : "<path d='M8.5 8.5l7 7M15.5 8.5l-7 7' fill='none' stroke='#fff' stroke-width='2.4' stroke-linecap='round'/>";
        string mark = autoClose ? $"<svg width=56 height=56 viewBox='0 0 24 24'><circle cx=12 cy=12 r=12 fill='{(ok ? "#6b8e23" : "#c0392b")}'/>{icon}</svg>" : "";
        string html = "<!doctype html><html><head><meta charset=utf-8><meta name=viewport content='width=device-width'><title>" + E(title) + " · Claymore II Control</title>" +
            "<style>:root{color-scheme:light dark}body{margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;" +
            "font:15px 'Segoe UI Variable','Segoe UI',sans-serif;background:#f3f3f3;color:#1b1b1b}" +
            ".k{background:#fff;border-radius:12px;padding:36px 44px;text-align:center;box-shadow:0 8px 28px rgba(0,0,0,.12);max-width:420px}" +
            ".b{font-size:13px;letter-spacing:.3px;opacity:.65;margin:0 0 18px}h1{font-size:22px;font-weight:600;margin:16px 0 8px}p{margin:0;line-height:1.45}" +
            ".s{margin-top:18px;font-size:13px;opacity:.6}@media(prefers-color-scheme:dark){body{background:#1c1c1c;color:#f0f0f0}.k{background:#2b2b2b;box-shadow:none}}</style></head>" +
            $"<body><div class=k><p class=b>Claymore II Control</p>{mark}<h1>{E(title)}</h1><p>{E(text)}</p></div></body></html>";
        byte[] body = Encoding.UTF8.GetBytes(html);
        byte[] head = Encoding.ASCII.GetBytes($"HTTP/1.1 {code} {(code == 200 ? "OK" : "Error")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
        await s.WriteAsync(head); await s.WriteAsync(body);
    }

    static Dictionary<string, string> Query(string q)
    {
        var d = new Dictionary<string, string>();
        foreach (var kv in q.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int i = kv.IndexOf('=');
            if (i > 0) d[Uri.UnescapeDataString(kv[..i])] = Uri.UnescapeDataString(kv[(i + 1)..].Replace('+', ' '));
        }
        return d;
    }

    static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    // ---- the refresh token, encrypted for this Windows user (DPAPI via crypt32; no extra packages) ----------------
    static void SaveToken(string token)
    {
        byte[] enc = Dpapi(Encoding.UTF8.GetBytes(token), protect: true);
        Directory.CreateDirectory(Path.GetDirectoryName(TokenPath)!);
        File.WriteAllBytes(TokenPath + ".tmp", enc); File.Move(TokenPath + ".tmp", TokenPath, true);   // v1.20 (COD-8)
    }

    static string? LoadToken()
    {
        try { return File.Exists(TokenPath) ? Encoding.UTF8.GetString(Dpapi(File.ReadAllBytes(TokenPath), protect: false)) : null; }
        catch { return null; }
    }

    [StructLayout(LayoutKind.Sequential)] struct Blob { public int Size; public IntPtr Data; }
    [DllImport("crypt32.dll", SetLastError = true)] static extern bool CryptProtectData(ref Blob input, string? desc, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
    [DllImport("crypt32.dll", SetLastError = true)] static extern bool CryptUnprotectData(ref Blob input, IntPtr desc, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

    internal static byte[] Dpapi(byte[] data, bool protect)
    {
        var h = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            var input = new Blob { Size = data.Length, Data = h.AddrOfPinnedObject() };
            bool ok = protect ? CryptProtectData(ref input, "Claymore II Control", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1 /* UI_FORBIDDEN */, out var output)
                              : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output);
            if (!ok) throw new IOException((protect ? L.T("Windows couldn't securely save the Google Drive sign-in details.") : L.T("Windows couldn't read the saved Google Drive sign-in details.")));
            var result = new byte[output.Size];
            Marshal.Copy(output.Data, result, 0, output.Size);
            LocalFree(output.Data);
            return result;
        }
        finally { h.Free(); }
    }
}
