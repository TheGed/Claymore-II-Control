# Security self-review: key hook, control pipe, local ports (v1.19, 2026-12-02)

A first pass by the developer (Claude), not an independent review. Goal: what a user, a virus scanner or a reviewer
would worry about in a program that sees every key press. An independent look (community or paid) is still on the
v2.0 list (ROADMAP "v2.0 = going public").

## What was checked (code at commit 273b8ce + v1.19 work)

| Area | Finding | Verdict |
|---|---|---|
| Key hook (`bridge/Bridge.Hook.cs`) | Low-level hook in the user's own session, no admin. Key events are matched against the user's key jobs in memory. No `Log(...)` call writes a key name, key code or typed text: the only hook logs are "macro failed" (exception text), "released n held keys", panic keys and the slowest-call timing. | OK |
| Macro jobs (`run:`) | Only local programs / files and http(s) links (`RunAllowed`); network paths and other link types are refused and logged without the target. The jobs come from the user's own settings files. | OK |
| Typed text (`text:` / `seq:`) | Sent with `SendInput`; `{clipboard}` read only when the job runs, at most 5,000 characters, never logged. | OK |
| Control pipe (`bridge/Bridge.Pipe.cs`) | Name `ClaymoreIIControl-<SID>`; DACL with inheritance cut, one Allow rule for the current user's SID only, and (v1.20, review SEC-6) a Deny rule for NETWORK, so the same account signed in on another PC can't open it (unverified from a second PC: desk test DT-10); the app connects with `PipeOptions.CurrentUserOnly` (checks the pipe's owner, so a pipe made first by another account is refused). Max 8 clients. | OK |
| Pipe input size | Requests over 8,192 characters are answered `ERROR too_long`; since v1.19 `ReadLineCapped` stops keeping characters at the limit and skips to the line end, so a long line is never held in memory. | OK (fixed v1.19) |
| E1.31 (`bridge/Bridge.Loop.cs`) | UDP bound to 127.0.0.1:5568 only: no other PC can reach it. v1.25: the socket is open only while OpenRGB sync is on and closed as soon as it is off (v1.20: a taken port no longer stops the bridge; it retries every 30 s). Any program on this PC (any account) can send frames; they are drawn only while OpenRGB sync is on (v1.20, review SEC-7), and the worst they can do is change the keyboard's colours. | Accepted (low), say so in PRIVACY / README |
| Wake socket | 127.0.0.1, random port, only wakes the loop; carries no commands since v1.10. | OK |
| Tray start (`Bridge.Loop.cs`) | Starts the app only from the user's own `HKCU\…\Run` value, and only if that file exists. | OK |
| Logs / bug-report zip | Checked on a copy of the owner's real data (2026-12-02, `--logexport`): no user name, PC name, program names (app1.exe…), notification apps (notify1…), Google client fields, keys, macros or typed text. User-chosen preset / key-set names stay (they are needed to read the log). | OK |
| Google Drive token | DPAPI (`CryptProtectData`, current user), never in a backup zip; scope `drive.file`. | OK |

## Open
- Independent review (see above).
- Re-run this list for every release that touches the hook, the pipe or the ports.
