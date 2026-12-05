# Claymore II Control — post-public review: security, UI / UX, code read, public readiness (Fable, 2026-12-02)

Reviewed: branch `claude/nervous-mclaren-6599b7` at `b0c6d5f` (v1.19.0 + 3 commits). Nothing in the code, the
translations or the other docs was changed; this file is the only output (branch `review/fable-2026-12`).

## Status after v1.20 and v1.21 (Opus, 2026-12-02)

**fixed** = changed in v1.20 / v1.21 (built, bridge self-check + fuzz passed); **partly** = what is left is named; **open** =
not done (reason); **owner** = needs the owner's decision or a repo / account setting. "DT-n" = still needs that desk
test before the fix counts as verified on real hardware.

| ID | State | Note |
|---|---|---|
| SEC-1 | fixed | Allow-list in `IsRiskyJob` (`MainWindow.Backup.cs`): only one-key `key:`/`media:`, `hw:`, `wheel:`, `mouse:`, `focus:`, `mic:`, `disabled`/`own`/`none` pass; everything else is listed unticked; `seq:` shown as "plays n key steps, starting with …". uitest group `restore-risky` (DT-11) runs at the release. |
| SEC-2 | fixed | App parses the kind like the bridge (first `:`, trim, lower case); the bridge refuses a kind with a space or tab in it (`RunAction`). |
| SEC-3 | dropped | No code signing (owner 2026-12-03, SignPath Foundation declined). |
| SEC-4 | fixed | `release.yml`: checkout `refs/tags/<input>`, step fails unless tag, csproj `<Version>` and bridge `VERSION` agree. Protected "release" environment with the owner as reviewer → owner (repo setting). |
| SEC-5 | partly | Actions pinned to commits (re-checked with `git ls-remote`), `choco install innosetup --version=6.7.1` (Chocolatey checks the installer's checksum stored in that package version), `global.json` (SDK 10.0.404, latestPatch), `.github/dependabot.yml`. v1.21: the Windows SDK projection is pinned by name (`WindowsSdkPackageVersion` 10.0.19041.57). A NuGet lock file was tried and records nothing here (the projection and runtime packs are SDK downloads with exact versions, Microsoft-signed, checked by NuGet), so it was not added. Open: an own SHA-256 check of the Inno Setup installer (needs the official file's hash). v1.22: release.yml checks the Authenticode signature (Pyrsys B.V.) of the Inno Setup compiler files after install; the unsigned Setup.e32 stubs remain. |
| SEC-6 | fixed | Deny rule for NETWORK on the pipe. Unverified from a second PC (DT-10). |
| SEC-7 | fixed | E1.31 packets set `dirty` only while `base = follow`; `docs/security-review.md` corrected. (Socket still open from the start: closing it while sync is off was not done.) |
| SEC-8 | fixed | Wake socket bound, `control.Connect(wake socket)`, everything waiting read in one pass. |
| SEC-9 | fixed | Zip over 20 MB or 2,000 entries refused; entries read and written through `CappedStream` (4 MB). |
| SEC-10 | fixed | `gh` path removed from `Updater.cs`; CLAUDE.md updated. |
| SEC-11 | fixed | Bridge's "App rule -> … .exe" line scrubbed whole; other names: any file-name characters before `.exe`. Names with spaces outside that line stay readable (rare). |
| SEC-12 | fixed | Setup / uninstall / `install-simple.ps1` first `taskkill` without `/F` (WM_CLOSE → the bridge quits like the tray's Exit: hand-back + remaps let go), wait ≤ 3 s, then `/F`. Unverified that taskkill reaches the hidden window and what the keyboard shows (DT-3). |
| SEC-13 | partly | (a) secrets checked against `^[A-Za-z0-9._\-]+$`, (b) `retention-days: 7`, (c) "never add triggers" comment. Environment with required reviewer → owner. |
| SEC-14 | fixed | `Portable.txt` and README: unzip inside your own user folder. |
| SEC-15 | fixed | Drive card + both privacy pages: text macros are backed up as typed, no passwords. |
| UX-1 | fixed | `L.T("Skip")`, `L.T("Focus mode off")`. |
| UX-2 | fixed | v1.21: the app writes `BridgeTexts.ini` (panic note, wheel hints, in its language) at every start; the bridge shows those lines, English when missing (`Text()` in `Bridge.Numpad.cs`). |
| UX-3 | fixed | `BackupPart` has an `Id`; "presets" / "profiles" translated; the risky lines are whole translated sentences; the "app options" hint uses the id. |
| UX-4 | fixed | "Connecting…" (grey dot, no Start again) for the first 5 s before the pipe ever answered. |
| UX-5 | fixed | Owner (2026-12-02): **"background helper"** (short: "helper"). 19 UI texts in 12 languages, README, PRIVACY, CONTRIBUTING, both site pages; the promise reads "no Windows services, no kernel drivers". |
| UX-6 | fixed | v1.22: FitCheck measures every drop-down item (COMBO lines); boxes widened and long translations shortened, 12 languages clean at 1300 + 1360. (v1.20: preset box name only, OpenRGB box "Automatic (sign-in task)" + tooltip.) |
| UX-7 | fixed | v1.21: the starting preset is two columns of theme radio buttons, every preset visible (checked with `--dialogshots`). |
| UX-8 | fixed | A preset that several profiles start with is "Standard preset" (new installs; existing data unchanged). |
| UX-9 | fixed | Owner chose "key set": every "macro set" text (22 UI texts, 12 languages), README, PRIVACY, desk tests now say "key set". |
| UX-10 | fixed | Dongle on standby: "shown once it was used wirelessly" (that the dongle's version appears then is unverified, DT-9). |
| UX-11 | fixed | While waiting, the Connect button says "Cancel sign-in" and cancels. |
| UX-12 | fixed | File-dialog filters / titles, StartupManager texts, updater errors, "Vibrant" through `L.T`; 12 languages. |
| UX-13 | fixed | v1.21: Speed / Beam width / Frame rate labels and values sit level with their sliders; colour buttons (Lighting, onboard profile colours) have a 1 px `LineBrush` border, visible on white in light themes (checked with `--shots` in "paper"). |
| UX-14 | open | Waits for desk tests P2 / P3. |
| COD-1 | fixed | `sentDown` table (`Bridge.Hook.cs`): key-up lets go of what was sent, whatever cfg says; everything let go on settings swap, `PAUSE 1`, `LEARN ON`, link drop, quit, fatal exit. Numpad keys too. DT-1. |
| COD-2 | fixed | `OpenE131`: a taken port is logged once, the bridge runs without E1.31 and retries every 30 s. DT-4. |
| COD-3 | fixed | Streamed download, 30 s limit per read (none in total), ≤ 500 MB, "Downloading… n %". DT-8. |
| COD-4 | fixed | v1.24.1: the control handle is an overlapped twin (`OverlappedTwin`), every `HidWrite` waits at most 1 s (`WriteLimited`, then `CancelIoEx`), `CloseKeyboard` cancels a stuck write. Checked: bridge restart with the dongle link down answers STATUS in < 80 ms from the start. |
| COD-5 | fixed | Hook installed again (new first, then the old one removed) on resume, unlock and after a call over 200 ms (at most every 10 s). DT-2. |
| COD-6 | fixed | Worker loop restarts after an error (sockets closed in `finally`); exits only after 5 errors within a minute. Sign-in task: `RestartCount 3`, `PT1M` (app + `install-simple.ps1`; existing tasks get it at the next update via `--startup keep`). Whether Task Scheduler restarts on a non-zero exit code: DT-5. |
| COD-7 | fixed | A failed restore puts the settings from before back (the undo snapshot) and says so. |
| COD-8 | fixed | Bridge `WriteAtomic` (panic keys, battery-history trim); app: Drive state + token through tmp + move; `AppSettings.Save` logs a failure once. |
| COD-9 | fixed | v1.21 (owner: yes): with `black_on_sleep`, display off + no input for 60 s = the same lights-off pause as the sleep timer (`screenDark` in `Bridge.Loop.cs`), back with input / screen on; also on desktops when the monitor turns off. README known limit rewritten. Unverified on a Modern Standby laptop (DT-6). |
| COD-10 | fixed | v1.21: `Publish()` in `Bridge.Keyboard.cs`: the found handle becomes `ctrl` only while the loop still waits (`openWaiting`, under `openLock`); a late open lets go of everything it found and logs it. `LinkProbe` runs after, outside the lock. |
| COD-11 | fixed | Bridge line now "…so none stays down". |
| COD-12 | fixed | `ManualResetEventSlim` disposed after use; status compare without a regular expression. |
| COD-13 | fixed | v1.21: `{space}` field (bridge `ExpandTextFields`, filled in first); the app turns spaces at the start / end of a typed text into `{space}` when saving (`EdgeSpaces`), and **Insert field…** has it. |
| COD-14 | fixed | `DispatcherUnhandledException` handled except out-of-memory and similar. |
| PUB-1 | fixed | Both privacy pages: notification senders are stored (`app.json`, backups). Owner (2026-12-02): the corrected pages are enough, storage unchanged. |
| PUB-2 | fixed | Clipboard, running programs, focus log, OpenRGB task / profile names, Drive zip contents added to both pages. |
| PUB-3 | fixed | Bridge gets product / company / version from the csproj (`build\BridgeInfo.cs`, build fails on a mismatch); app: `<Company>`, no "+commit"; Setup: `VersionInfoProductName/ProductVersion/Company`. |
| PUB-4 | owner | Owner (2026-12-02): already settled in the v1.19 chat (client from repo secrets in the CI build). The one-sentence disclosure on `site/code-signing.html` was not added; add it only if the owner wants. |
| PUB-5 | fixed | The five README lines. |
| PUB-6 | partly | "Stored on the keyboard" in the comparison table marked "not yet checked"; the desk tests themselves remain. |
| PUB-7 | partly | PUB-3, SEC-4/5 done; MFA, release text link, CI-only releases → owner / v2.0. |
| PUB-8 | fixed | v1.21: glossary "Words the app uses", version tags removed from the table and the tour, "What's new" = the last two versions + `CHANGELOG.md` (all versions), Reference / Why / How it works / map logo moved to `docs/reference.md` ("More details" points there). README 821 → about 620 lines. |
| PUB-9 | fixed | `docs/porting.md` step 1.3 corrected (v1.20); v1.21: `[debug] read_only = true` lets `HidWrite` send only frames (`00 C0`) and questions (`00 12`); everything else is dropped and named once in the log. Step 1.3 starts with it. |
| PUB-10 | fixed | `LICENSE.txt` + `THIRD-PARTY-NOTICES.txt` in the install folder and the zip; Windows SDK projection row added. |
| PUB-11 | partly | CLAUDE.md and `docs/security-review.md` updated. `codeql.yml`, SECURITY.md supported versions, repo settings → owner. |
| PUB-12 | closed | Owner: keep as it is (2026-12-02). |

---

**What was run** (all in a sandbox: own data folder in `%TEMP%`, `ClaymoreIIBridge.exe --sandbox`, app `--uitest`;
the owner's keyboard, bridge, app and settings were never touched):

- `.\build.ps1`: bridge + app built, self-check OK, command fuzz "882 bad requests, the bridge kept running".
- `tools\fitcheck.ps1 -Fresh -Lang en,de,tr,ru -Width 1300,1360x1000`: **0 wrap lines, 0 SCROLL lines** in all 8 runs.
- `tools\uitest.ps1 -Dir build\app`: **67 checks in 32 groups, all passed** (112 s).
- `--shots` in `paper` (light) and `graphite` (dark) at 1300 x 1000 and 1360 x 1000 (59 pictures each),
  `--dialogshots` (11 dialogs x 2 themes), `--logexport` on the fresh data folder. I looked at 17 of the pictures:
  Home, Profiles, Lighting › Effects / Extra Lights, Macros › Keys, Apps, Focus › Timer, Device › Overview / Battery,
  Settings › General / Extras / Backup / About, first run (light + dark), tour, macro recorder.
- `tools\i18n.py check`: 12 languages, 1901 entries each, 0 missing, 0 placeholder errors.

**Marks used**

- **read** = found by reading the code, not executed. The sandbox bridge has no key hook, no HID device and no
  E1.31 port, so everything about the hook, real HID I/O, sleep / wake and port 5568 is "read".
- **shot** = seen in a sandbox picture. **run** = result of one of the runs above.
- **unverified** = could not be checked here; the way to check it is in the row or in the desk-test list at the end.
- Severity: high / medium / low, for this app's threat model (a per-user program that sees every key press).
  Effort: S = under an hour, M = a few hours, L = a day or more.

---

## 1) Security (adversarial)

| ID | Sev. | Where | Finding | Why it matters | Fix | Effort |
|---|---|---|---|---|---|---|
| SEC-1 | **high** | `app/…/MainWindow.Backup.cs:167-168` (`RiskyMacros`); runs in `bridge/Bridge.Hook.cs:116`, `bridge/Bridge.Macros.cs:173-225` | The restore dialog "Macros That Open Programs or Type Text" lists only `run:` and `text:`. A recorded macro (`seq:`) and a key combination (`key:Win+R`) are restored without a word. **read** | `seq:` can press Win + R, type any command with key steps (letters, digits, `-`, `.`, `/`, Space, Shift + key; 500 steps) and press Enter. A backup from someone else (a shared "config", or a zip put into the user's Drive folder) that sets `Space = seq:r1\|+LeftWin\|+R\|-R\|-LeftWin\|w400\|…\|+Enter\|-Enter` runs a command on the next Space. `RunAllowed` (`Bridge.Hook.cs:133`) is not in that path at all. The dialog's title tells the user the dangerous ones were shown. | Turn the check round: a short allow-list of harmless jobs (one-key `key:` remap, `disabled`, `own`, `none`, `hw:`, `wheel:`, `mouse:`, `media:`, `focus:`, `mic:`) and **everything else** is listed, unticked: `seq:`, `key:` with `+`, `text:`, `run:`, unknown kinds. Show a `seq:` as "plays n key steps (starts with Win + R …)". Add one uitest group that restores a zip with each kind. | S |
| SEC-2 | **high** | `MainWindow.Backup.cs:167` vs `Bridge.Hook.cs:100-102` | The restore check and the bridge read a job differently. The app tests `v.StartsWith("run:")`; the bridge takes the text before the first `:`, **trims it** and lower-cases it. `Space = run :calc.exe` (a space before the colon) is not listed by the app and is run by the bridge. Same for `text :…`. **read** | Gets round the v1.9.15 fix (old S2) with one character. | Parse in the app exactly as the bridge does (split at the first `:`, `Trim()`, lower case), and in the bridge refuse a kind that has spaces in it. Test cases: `run :x`, `RUN:x`, `run\t:x`. Best fixed together with SEC-1 (allow-list). | S |
| SEC-3 | medium | `app/…/Services/Updater.cs:89-104`; `MainWindow.Updates.cs:75-79` | Still open from the first review (old S4): the Setup is trusted when its SHA-256 equals `SHA256SUMS.txt` **from the same release**. No signature is checked. The checked file then lies in the user-writable `%TEMP%\ClaymoreIIControl-update\<tag>` and is started from there (for an all-users install it then asks for admin). **read** | Whoever can publish a release (stolen GitHub sign-in or token) reaches every PC whose user clicks "Install". After SignPath, a release that is *not* signed must not be installed over a signed one. | Put it into the **first signed version** (v2.0), not after: in `DownloadAsync`, `WinVerifyTrust` on the Setup plus a check that the signer's subject is SignPath Foundation's; an app whose own exe is signed refuses an unsigned or differently signed Setup. Keep `SHA256SUMS.txt` as the download check. | M |
| SEC-4 | medium | `.github/workflows/release.yml:9-13`, `:19-21` | The `version` input ("must match the version in the project") is used only in the artifact's name. `actions/checkout` takes whatever branch the run was started on; nothing compares the input with `<Version>` in the csproj or `VERSION` in `bridge/ClaymoreIIBridge.cs:44`. **read** | With signing this decides *which commit gets the certificate*. A run started on a work branch would produce "release-v2.0.0" from unreviewed code, and SignPath's origin data would show a branch, not the tag. | `with: ref: refs/tags/${{ inputs.version }}`; one step that fails unless tag, csproj `<Version>` and the bridge's `VERSION` agree; or start the workflow from `on: push: tags: ['v*']` inside a protected environment ("release", required reviewer = the owner). | S |
| SEC-5 | medium | `release.yml:19`, `:22`, `:28`, `:56`; `build.ps1:31-32`; `app/…/ClaymoreIIControl.csproj` (no lock file) | The build that will be signed pulls unpinned things: actions on moving tags (`@v4`), `choco install innosetup` without a version, the newest `10.0.x` SDK, NuGet packages (Windows SDK projection, runtime packs) without a lock file. **read** | A moved tag or a bad package becomes a binary signed with SignPath Foundation's certificate. SignPath's terms count build scripts and CI configuration as source code that must be reviewed. Also: Node 20 was removed from GitHub's runners on 2026-09-23 (GitHub changelog, editor's note of 2026-08-25); the `@v4` actions only still run because the runner forces Node 24. | Pin every action to a commit and move to the Node 24 versions (hashes read with `git ls-remote` on 2026-12-02): `actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1` (v7.0.1), `actions/setup-dotnet@0f4a354dd5547a28c70b7853dbd95d5b67886e73` (v6.1.0), `actions/upload-artifact@cf430e030ddbb5b0abf93d22962f4752f3646cd9` (v7.0.2), `signpath/github-action-submit-signing-request@a2c5b60d9c75f073142b653c354b632eedce097b` (v3.2). `choco install innosetup --version=<exact>` and compare `ISCC.exe`'s SHA-256 with a value in the workflow. `global.json` with the exact SDK. `<RestorePackagesWithLockFile>true` + `dotnet publish --locked-mode`. Dependabot for `github-actions`. | S |
| SEC-6 | low–medium | `bridge/Bridge.Pipe.cs:61-63`, `:70` | The pipe's access list has one rule: this user, full control. Nothing refuses **remote** clients. A named pipe can be opened from another PC as `\\<pc>\pipe\ClaymoreIIControl-<SID>` when Windows file sharing is on and the caller signs in as the same account. **read, unverified** (not tried from a second PC) | PRIVACY.md and the README say the app ↔ bridge link is "never reachable from other PCs". Someone who knows the account's password (same Microsoft account on another PC, shared family password) could send `HW …` (write key changes into the keyboard's memory), `ONBOARD SYNC`, `APP QUIT`, and read `STATUS` (which names the program in front, `app=`). | One more rule in `PipeAcceptLoop`: `sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));` | S |
| SEC-7 | low | `bridge/Bridge.Loop.cs:176-179`, `:346-362` | E1.31 on 127.0.0.1:5568 is open from the moment the bridge starts, also with OpenRGB sync off, and every packet sets `dirty` (a new frame is drawn). `docs/security-review.md` says "while OpenRGB sync is on". **read** | Any program of any Windows account on the PC can keep the loop drawing (CPU; on battery laptops that matters). With sync on it can paint the keys (accepted, README "Known limits"). | Open the socket only while `base = follow` (close it otherwise), or at least drop packets without `dirty` unless `cfg.Base == "follow"`. Correct the sentence in `docs/security-review.md`. See also COD-2. | S |
| SEC-8 | low | `bridge/Bridge.Loop.cs:180-183`, `:367-373` | The wake socket (127.0.0.1, random port) takes a datagram from anyone and handles one per loop pass. **read** | A local program that floods the port (it is visible in `netstat`) keeps the worker loop spinning. No data, no commands. | `control.Connect(<the wake socket's own end point>)` so Windows only delivers our own datagrams, and read everything that is waiting in one pass (as the E1.31 branch does). | S |
| SEC-9 | low | `MainWindow.Backup.cs:88`, `:133`, `:147-153` | A zip entry's size is taken from the zip's own directory (`en.Length <= 4 MB`), but reading (`ReadEntryLines`, every entry is read into memory for the macro check) and `ExtractToFile` go on until the compressed data ends. A file restore has no limit on the zip itself or on the number of entries. **read** | A prepared zip fills memory or the disk (the app closes, the settings folder is half written, see COD-7). | Copy through a stream that throws after `MaxBackupEntryBytes`; at most a few hundred entries; refuse a zip over 20 MB (the Drive limit) for files too. | S |
| SEC-10 | low | `Services/Updater.cs:40-45`, `:109-119`, `:81-86` | The GitHub CLI path is dead code since the repo is public, but still there: on a 404 the app runs the first `gh.exe` found in any `PATH` folder and lets it download the Setup. **read** | Only reached if the repo is renamed or removed; then a planted `gh.exe` in a user-writable `PATH` folder is started by the app. Less code in the updater is the gain. | Remove `GhPath`, `RunGh` and `ViaGh`. Update the comments and CLAUDE.md ("via `gh` while the repo is private"). | S |
| SEC-11 | low | `MainWindow.LogExport.cs:67` | The last-resort program-name scrubber is `[A-Za-z0-9_.\-]+\.exe`: ASCII only, no spaces. A program that is no longer in `Apps.ini` (rule deleted, old log lines) and has other letters or a space stays readable: `oyun adı.exe` is not touched, `My Game.exe` becomes `My app3.exe`. **read** (the owner-data check on 2026-12-02 had ASCII names only) | The zip promises "program names are shown as app1.exe…"; the app ships in 12 languages. | `[^\s\\/:*?"<>\|]+\.exe` for single words, and for the bridge's own line replace everything between `App rule -> ` and `.exe`. Simpler still: the bridge logs "App rule -> (program 1)" and never the name. | S |
| SEC-12 | low | `install/ClaymoreIIControl.iss:119-121`, `:173-181`; `install/install-simple.ps1:23` | Update and uninstall end the bridge with `taskkill /F`. It gets no chance to hand the lighting back (`HandBack`, done on a tray Exit) or to let go of keys a macro holds. **read; hardware effect unverified** (DT-3) | After an uninstall the keyboard may keep showing the last frame until it is replugged or a profile is switched; a held remap target stays down (COD-1). | `ClaymoreIIControl.exe --quit-bridge` (sends `APP QUIT`, waits up to 3 s for `Local\ClaymoreIIBridge` to go away) before each `taskkill`; `taskkill` stays as the fallback. | S |
| SEC-13 | low | `release.yml:30-45`, `:56-60` | Secrets handling is sound (values come in through `env:`, nothing is echoed, `persist-credentials: false`, `contents: read`, manual start only). Three small points: (a) the values are pasted into C# source unescaped (`:41`), so a `"` or `\` in a future secret breaks the build or adds code; (b) the artifact (with the client inside, by design) stays downloadable for 90 days by any signed-in GitHub user; (c) nothing stops a later `pull_request` trigger from being added to this file. **read** | Hygiene for the one workflow that will hold the signing token. | (a) write the two values as base64 and decode in the generated file, or check them against `^[A-Za-z0-9._\-]+$` first; (b) `retention-days: 7`; (c) keep the secrets in an Environment ("release") with a required reviewer, and a comment at the top: never add other triggers. | S |
| SEC-14 | low | Portable zip: `bridge/ClaymoreIIBridge.cs:360`, `build.ps1:63-71` | A portable copy keeps macros in `.\Data` next to the exe. Unzipped outside the user folder (`C:\Tools\…`, a second drive, a shared folder), Windows' default rights let other accounts of the PC write there: they can add a `run:` macro or swap the exe. **read** | The usual weakness of portable programs; the bridge runs what the files say. | One line in `Portable.txt` and the README: "Unzip it inside your own user folder." Optional: the bridge logs a warning when the Data folder's owner is not the current user. | S |
| SEC-15 | low (by design) | `Services/DriveBackup.cs:28-32`, `:107-111`; `MainWindow.Backup.cs:14-15` | The Google client id + secret are in every exe (decided, ROADMAP). What goes to Drive is a plain zip: `text:` macros as typed, and `app.json` with the names of apps that sent notifications (PUB-1). A look-alike program that uses the same client and gets one consent click can read those zips (`drive.file` is per Google project). | Users put e-mail addresses, sometimes passwords, into `text:` macros. | A line on the Drive card: "The backup holds your macros as typed. Don't keep passwords in text macros." Optional switch "Leave macro sets out of the Drive backup". Keep watching the project's quota mails (ROADMAP). | S |

**Checked, no finding** (read unless marked):

- **Pipe:** inheritance cut, one allow rule, at most 8 instances; `ReadLineCapped` keeps at most 8,192 characters and
  answers `ERROR too_long`; every handler runs inside `try` (`Bridge.Pipe.cs:198-199`, `Bridge.Loop.cs:96-155`); desk
  commands are off unless `[debug] desk_tests` (`Loop.cs:93-94`); `PREVIEW` goes through `SafeName`; `IND` ≤ 12 ids;
  numbers go through `Fin`. Fuzz **run**: 882 bad requests, no exit. The app connects with `CurrentUserOnly`.
- **Names → paths:** `SafeName` (`Bridge.Settings.cs:378`) on `look`, `[macros] set`, Apps.ini program / profile /
  macros; index ids must be `<word>-<digits>` (`Bridge.Names.cs:44-46`). No way out of the settings folder found.
- **Restore, zip-slip:** entry names must be one of five files or `<dir>/<plain name>.ini`
  (`MainWindow.Backup.cs:37-46`), and the full path is checked again before writing (`:124-125`). `logo.svg` /
  `logo.png`, the Drive token and `drive-state.json` are never part of a backup or a restore.
- **Hook:** no log line contains a key, code or text (`Bridge.Hook.cs`, `Bridge.Macros.cs`, `Bridge.Numpad.cs`);
  `{clipboard}` is read only when the macro runs, 5,000 characters at most, never logged; the heatmap is cleared when
  the effect changes. `run:` refuses network paths and other link types (but see SEC-1 / SEC-2).
- **Drive sign-in:** listener on 127.0.0.1 with a random port, `state` checked before anything else, PKCE S256, 5 s
  limit per silent connection, the new answer page is fixed HTML with encoded texts and a JSON-encoded script string
  (`DriveBackup.cs:245-264`), nothing from the request is echoed. The code stays in the browser's address bar and
  history; it is single-use and bound to the PKCE verifier. Token under DPAPI, user scope.
- **`claymoreii-control:` link:** registered as `"<exe>" "%1"`; when any argument starts with the scheme all other
  arguments are dropped (`App.xaml.cs:19-20`) and only `toggle` / `skip` / `off` are acted on. A web page can, after
  the browser's own "Open Claymore II Control?" question, start the app in the tray or toggle the focus timer.
  Accepted.
- **Logo files:** SVG is read with one regular expression, no XML parser (no external entities); PNG ≤ 1 MB, decoded
  at ≤ 1024 px; both only from the user's own settings folder.
- **Lock me in reopen** (old S7): only a path seen this session or a bare `name.exe` (`MainWindow.Lock.cs:134`).
- **Log export** (**run** on the sandbox data): summary + 2 logs + 2 settings files; `[keys]`, `[special]`,
  `[macros]`, `[hold]` left out; Google client fields hidden; notification apps → `notify1…`.
- **Installer:** per-user by default, every `[Run]` line `runasoriginaluser`, no service, no driver. The all-users
  uninstall limit (old S11) is now in README "Known limits".

### What the SignPath step must look like

From SignPath's GitHub page (`docs.signpath.io/trusted-build-systems/github`) and the action's `action.yml` at v3.2,
read on 2026-12-02; the Inno Setup part is from its help as I remember it — check `[Setup]: SignedUninstaller` first.

- In SignPath: add the trusted build system "GitHub.com" to the organisation and link it to the project; install
  the SignPath GitHub App on the repo. Open-source projects: **every job before the signing request must run on
  GitHub-hosted runners**; re-runs are limited; branch rulesets on `main` can be demanded by the project's policy.
- The file to sign must be a **workflow artifact uploaded with `actions/upload-artifact` v4 or newer** in the same
  run; the action takes that step's `outputs.artifact-id`. An uploaded artifact is a zip, so the artifact
  configuration's root is `<zip-file>`. Known bug on SignPath's page: a second upload with the same file name fails,
  so give each round its own name.
- Job permissions: `actions: read`, `contents: read`. Secret: `SIGNPATH_API_TOKEN` (a submitter user).
- Required inputs: `api-token`, `organization-id`, `project-slug`, `signing-policy-slug`, `github-artifact-id`;
  useful: `artifact-configuration-slug`, `wait-for-completion: true` (default; the wait limit is 600 s and release
  signing needs the owner's click in SignPath, so raise `wait-for-completion-timeout-in-seconds`),
  `output-artifact-directory`.
- **Two rounds**, because the Setup must contain signed programs (already noted in `docs/code-signing.md`):

```yaml
permissions: { contents: read, actions: read }
# … checkout (ref = the tag), SDK, Inno Setup, Google client, icons …
- run: ./build.ps1 -Release -StopBeforeInstaller        # new switch: build\ only
- id: up1
  uses: actions/upload-artifact@cf430e030ddbb5b0abf93d22962f4752f3646cd9   # v7.0.2
  with: { name: unsigned-programs, path: |
      build/ClaymoreIIBridge.exe
      build/app/ClaymoreIIControl.exe
      build/app/ClaymoreIIControl.dll
      build/uninstaller/*.e32 }
- uses: signpath/github-action-submit-signing-request@a2c5b60d9c75f073142b653c354b632eedce097b   # v3.2
  with:
    api-token: ${{ secrets.SIGNPATH_API_TOKEN }}
    organization-id: <from SignPath>
    project-slug: <from SignPath>
    signing-policy-slug: release-signing
    artifact-configuration-slug: programs
    github-artifact-id: ${{ steps.up1.outputs.artifact-id }}
    wait-for-completion-timeout-in-seconds: 3600
    output-artifact-directory: signed-programs
- run: ./build.ps1 -Release -FromSigned signed-programs  # copies them into build\, runs ISCC, makes the zip
- id: up2
  uses: actions/upload-artifact@cf430e030ddbb5b0abf93d22962f4752f3646cd9
  with: { name: unsigned-setup, path: release/*-Setup.exe }
- uses: signpath/github-action-submit-signing-request@a2c5b60d9c75f073142b653c354b632eedce097b
  with: { …same…, artifact-configuration-slug: setup, github-artifact-id: ${{ steps.up2.outputs.artifact-id }},
          output-artifact-directory: release-signed }
- run: |   # SHA256SUMS.txt from the SIGNED Setup + the zip; fail unless every exe verifies
    Get-ChildItem release-signed/*.exe, signed-programs/*.exe | ForEach-Object {
      $s = Get-AuthenticodeSignature $_; if ($s.Status -ne 'Valid') { throw "$_ : $($s.Status)" } }
```

- **Uninstaller:** with `SignedUninstaller=yes` and no `SignTool`, Inno Setup writes the uninstaller stub
  (`uninst-….e32`) into `SignedUninstallerDir` and expects it back signed on the next compile. That stub goes into
  round 1. If this turns out not to work, the uninstaller stays unsigned and `site/code-signing.html` must not say
  "and its uninstaller".
- The release itself is made from `release-signed` + the zip + the new `SHA256SUMS.txt`. Nothing built on the
  owner's PC is uploaded any more (SignPath: "Every release needs manual approval", built "in a verifiable way");
  the release rule in CLAUDE.md (`build.ps1 -Release` → `gh release create`) changes with v2.0.

---

## 2) UI / UX (sandbox only)

The two hard rules hold: no wrapping at 1300, no scrolling at 1360 x 1000, in en, de, tr and ru (**run**). The first
impression is tidy and consistent in both themes. What is left is words, a few cut-off boxes and texts that never
went through `L.T`.

| ID | Sev. | Where | Finding | Why it matters | Fix | Effort |
|---|---|---|---|---|---|---|
| UX-1 | medium | `Services/FocusNotification.cs:80-81` | The focus notification's buttons are written in the code: `content="Skip"`, `content="Focus mode off"`. **read** | Rule: every text through `L.T`. Eleven languages get two English buttons on the one notification that stays all day. | `E(L.T("Skip"))`, `E(L.T("Focus mode off"))`. | S |
| UX-2 | medium | `bridge/Bridge.Hook.cs:183-185`; `bridge/Bridge.Numpad.cs:214-215`, `:231` | Everything the bridge shows on screen is English only: the panic-keys note ("Macros and key changes are off now…") and the wheel hints ("Wheel: Volume (held)"). **read** | The panic note appears exactly when the user is stuck; it should be in their language. | The app writes the ~10 texts into the ini (`[texts]`, in the chosen language) and the bridge shows those, English as the fallback. Or the bridge pushes `EVENT PANIC` and the app shows the note when it runs. | M |
| UX-3 | medium | `MainWindow.Backup.cs:22-23`, `:141`, `:172` | Restore texts outside `L.T`: the short names `"looks"` and `"profiles"` (shown in "Restored: looks, profiles"; "looks" is the word retired in v1.9.17), the words `opens` / `types` in the risky-macro list. And `pt.Short == "app options"` is compared with the **translated** short name, so in every language but English the hint "Some app options apply after a restart" never shows. **read** | Mixed-language sentences in the dialog that asks for the most trust; a lost hint. | Give `BackupPart` an id (`"app"`, `"presets"`…) next to the shown name; `L.T("presets")`, `L.T("profiles")`, `L.T("opens")`, `L.T("types")` as whole lines (5q: no gluing). | S |
| UX-4 | medium | Home at start: `Services/BridgeClient.cs:93-99`, `MainWindow.xaml.cs:85-90` | The first thing Home shows is "Service not running" with a red dot and a "Start again" button, until the pipe has connected. **shot** (`paper-Home`, taken about a second after start with the sandbox bridge running; **unverified** how long a real start shows it) | Every start opens with an error that is not one. | A neutral "Connecting…" for the first 3–5 s (or until the first `ConnectionChanged`); the red state only after that. | S |
| UX-5 | medium | UI, README, PRIVACY, site | One thing has four names: "service" (UI: "Service not running", "background service 1.19.0", "The service saves one a minute"; README "The background service"), "keyboard driver" (PRIVACY.md), "bridge" (file name, logs), while the README's second bullet, CONTRIBUTING and the comparison table say "**No services, no drivers**". **shot + read** | A new reader meets "no services" and "the background service" on the same screen; a careful one stops trusting the rest. | Pick one user word that is neither "service" nor "driver" (for example "background helper" or "lighting engine"), use it in the UI, README, PRIVACY and the site, and write the promise as "no Windows services, no kernel drivers". | M (12 languages) |
| UX-6 | low | Settings › General › OpenRGB; Lighting › Effects › Preset | Cut-off text inside drop-down boxes: "Automatic — same as your sign-in task ("PC Effe" at 1300; "Profile 1 lighting preset · used by 1, 2, ⋮" at 1360. **shot** `--fitcheck` does not measure a ComboBox's shown text. | The no-wrap rule is met on paper, but the user still sees clipped words. | Shorter entries ("Automatic (sign-in task)"); drop "· used by…" from the preset box, the line to its right already says "Shared by 1, 2, 3, 4, 5, Default". Teach `FitCheck` to compare a ComboBox's selected text width with its box. | S |
| UX-7 | low | `FirstRunWindow.cs`, step 4 | The "Starting preset" list shows four rows and scrolls inside the dialog; the note under it explains "Sync with OpenRGB", an entry that is below the fold. In the light theme the list is the old grey list box, unlike everything round it. **shot** | The first window a new user sees. | Size the list to all its entries (there is room), or radio buttons; themed list style. | S |
| UX-8 | low | Fresh data: Profiles, Lighting | A new install has six profiles that all use a preset named "**Profile 1** lighting preset" and the key set "Default". Changing "profile 2's lighting" changes all six. The "Shared with…" notes are there, but the name says it belongs to profile 1. **shot** | The first colour change of a new user has a side effect the name hides (old D3). | Name the starting preset "Standard preset" (new installs only). | S |
| UX-9 | low | Macros › Keys, Profiles, restore dialog, Apps, README | "Key set" (Macros › Keys), "Keys: Default set" (Profiles), but "Macro sets (n)" (restore), "its macro set" (Apps footer, Profile pop-up text), "macro set" (README, PRIVACY). **shot + read** | One word per thing (5q). | Decide for one ("key set" matches the page) and run `tools/i18n.py` over it. | S |
| UX-10 | low | Device › Overview › Firmware | "Dongle plug it in to read" next to "USB cable · dongle on standby" on the same page. **shot** (sandbox: `dongle=1`, `dongle_fw=-`; what the real keyboard reports on standby: **unverified**, DT-9) | Tells the user to do what they have done. | "Dongle: shown after the keyboard was used wirelessly once." | S |
| UX-11 | low | `MainWindow.Drive.cs:48-57`; `Services/DriveBackup.cs:76-77` | "Waiting for Google sign-in in your browser…" cannot be cancelled: `ConnectAsync()` is called without a token and waits 5 minutes; the Connect button stays off. **read** | Closing the browser tab leaves the card stuck for 5 minutes. | A "Cancel" button that cancels a `CancellationTokenSource`. | S |
| UX-12 | low | Updater, startup, file dialogs, palette | More texts outside `L.T`: `Updater.cs:94` (exception text shown in the status line), `StartupManager.cs:49`, `:158`, file-dialog filters and titles (`MainWindow.Backup.cs:67`, `:75`, `MainWindow.LogExport.cs:201`, `MainWindow.xaml.cs:1401` "Where is OpenRGB.exe?"); the palette name "Vibrant" has no translation in any language (the only real word among the 47 lines of `--langmissing`). **read + run** | Small, but they show in every non-English install. | `L.T` for each; add "Vibrant" to the language files. | S |
| UX-13 | low | Lighting › Effects | The labels "Speed" and "Frame rate (fps)" sit a line lower than their sliders (level with the hint); the lock-key colour box is white on a white card in light themes and looks empty. **shot** | Polish. | Align the label with the slider row; a 1 px `LineBrush` border on swatches. | S |
| UX-14 | low | ini-only settings | `[performance] still_resend` and `device_watch` exist only in the ini (off until desk tests P2 / P3). **read** | Rule: important settings are reachable in the UI. Fine while they are experiments; not fine once they pass. | After the desk tests: make them the default or give them a switch, then delete the ini-only state. | S |

**Not looked at:** the other 42 page pictures per size; 8 of the 11 dialogs (confirm, danger, info, choose, input,
colour, game preset, keyboard check); tour steps 2–8 (uitest "app tour walks the pages" passed); the eight other
languages (fitcheck run for en, de, tr, ru only); the installer wizard; the tray menu; the profile pop-up; anything
with a real keyboard connected or with the keyboard missing for longer than the start-up second.
Note for whoever reuses the pictures: Apps › "Running now" and Settings › OpenRGB show the real PC's programs and
sign-in task even in the sandbox (they are read from Windows, not from the data folder).

---

## 3) Code read for correctness

| ID | Sev. | Where | Finding | Why it matters | Fix | Effort |
|---|---|---|---|---|---|---|
| COD-1 | **high** (keys held) | `bridge/Bridge.Hook.cs:331-341`; `bridge/Bridge.Numpad.cs:119-121` | A one-key remap sends the target's key-down on the physical down and its key-up on the physical up, each decided by the settings **at that moment**; nothing remembers what was sent. If the mapping changes or macros turn off while the key is held, the physical up passes as the original key and the target stays down. Triggers: an app rule on Alt + Tab or a game start (`LoadSettings` swaps `cfg`), Fn + number, the recorder's `PAUSE 1`, the learn window, the Macros switch, the panic keys. Same for `mouse:` (button stays down) and the M keys. `ReleaseHeld` (`:151`) only lets go of *physical* keys, on a dongle link drop. **read** (DT-1) | "Keys stay pressed" is the one failure this app must not have. A stuck Ctrl or Shift target turns every later key into a shortcut; in a game the character keeps walking. | A small table in the hook: scan code → what was sent down (vk or mouse button). Key-up: if the scan code is in the table, send that up and remove it, whatever `cfg` says now. Release the whole table when `cfg` is swapped, when macros are paused or turned off, on panic, on `APP QUIT` and on exit. | M |
| COD-2 | medium | `bridge/Bridge.Loop.cs:176-179`; `bridge/ClaymoreIIBridge.cs:381`, `:406` | `e131.Bind(127.0.0.1:5568)` has no `try`. If the port is taken, `BridgeLoop` throws, "Fatal" is logged and the bridge exits — at every start. The port is taken by: a second Windows user of the same PC who is signed in (the single-instance mutex is `Local\`, per session), or any other E1.31 / sACN receiver. **read, unverified** (DT-4) | No lighting, no macros, no battery — because of a feature (OpenRGB sync) the user may not even use. | `try`/`catch` round the bind: log once, run without E1.31, try again every 30 s; or open it only while `base = follow` (SEC-7). | S |
| COD-3 | medium | `Services/Updater.cs:24`, `:91` | The download is `GetByteArrayAsync` on a client with `Timeout = 30 s`. That limit covers the **whole** download; the v1.19 Setup is 55.5 MB (GitHub release asset), so a line under about 15 Mbit/s can never finish, and the whole file sits in memory. Before the repo was public the download went through `gh`; now every user takes this path. **read, unverified** (DT-8) | "Update not installed: the request was cancelled" for a good share of users, with no way round it in the app. | `HttpCompletionOption.ResponseHeadersRead`, copy to the file in chunks with a 30 s limit per read (no total limit), show "Downloading… 37 %". | S |
| COD-4 | medium | `bridge/Bridge.Keyboard.cs:610-634` (`HidWrite`), callers `Bridge.Loop.cs:211-212`, `:243`, `:260`, `:278`, `:294`, `:389`; `Bridge.Keyboard.cs:602-608` | Only frames and the open go through `TimedIo`. Status questions, the link probe, the battery query, `ApplyPower` and the hand-back call `WriteFile` directly on the worker loop, on a handle opened for blocking I/O. The code's own comment says a suspended keyboard "can block a write forever". If one of those writes is the first to meet such a keyboard, the loop stops: no frames, no pipe answers (the app says the service is not running), and the "connected but not answering; reconnecting" check cannot fire because it lives in that loop. `CloseKeyboard` cancels the readers' I/O but not a stuck write on `ctrl`, so `ioStuck` stays set and no reopen is tried until Windows gives the write up. **read, unverified** (DT-2) | The dark-after-wake case the wake code was written for, entered through another door. | Open the control handle with `FILE_FLAG_OVERLAPPED` and give `HidWrite` itself a limit (event wait 500 ms, then `CancelIoEx`), so every caller is covered; add `CancelIoEx(h, 0)` for `ctrl` in `CloseKeyboard`. | M |
| COD-5 | medium | `bridge/ClaymoreIIBridge.cs:392-401`; `Bridge.Hook.cs:213-224` | The low-level key hook is installed once. Windows removes such a hook without telling the program when its callback is too slow (a busy PC right after wake is the usual moment). After that: no macros, no remaps, no ripples, **no panic keys**, until the bridge restarts. `HookTimingLog` only writes a line. **read; not seen in the logs I had** (DT-2) | The safety net (panic keys) depends on the thing that failed. | Install the hook again (unhook + `SetWindowsHookEx`) on resume and on unlock — post a message to the hook thread from `PowerWindow.WndProc` — and when a call over 200 ms was measured. | S |
| COD-6 | medium | `Services/StartupManager.cs:161-176`; `install/install-simple.ps1:55-59`; `ClaymoreIIBridge.cs:406` | Any exception in the worker loop ends the bridge (`Environment.Exit(1)`). The sign-in task has no "restart if it fails". The app restarts the bridge only while the app itself runs (tray), and the tray start can be turned off. **read** (DT-5) | One odd value or one unexpected HID error = dark keyboard and dead macros until the next sign-in. | Task: `def.Settings.RestartCount = 3; def.Settings.RestartInterval = "PT1M";` (PowerShell: `-RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1)`). Loop: `try` round one pass, log and go on; exit only after 5 failures in a minute. | S |
| COD-7 | low | `MainWindow.Backup.cs:116-144` | Restore deletes every `*.ini` of the chosen folders, then extracts. An exception in between (file in use, SEC-9) ends in "Couldn't restore: …" with half the folder gone; the undo snapshot taken at `:116` is not used, the `auto-*.zip` is there but the user has to find it. **read** | Data loss that looks like a failed click. | In the `catch`: put the `undo` snapshot back. Better: extract into `Restore.tmp`, then swap. | S |
| COD-8 | low | `bridge/Bridge.Hook.cs:193-209`; `bridge/ClaymoreIIBridge.cs:218`; `Services/DriveBackup.cs:51`, `:284`; `Services/AppSettings.cs:215` | Files written in place: the panic keys rewrite the main ini (`File.WriteAllLines`), the daily trim rewrites `battery-history.csv` (90 days lost if the PC dies mid-write), Drive state and token. The app's `IniFile.Save` and `AppSettings.Save` already use tmp + move — but `AppSettings.Save` swallows every error without a log line. **read** | A power cut at the wrong moment; a full disk nobody hears about. | One `WriteAtomic(path, lines)` in the bridge (tmp + `File.Replace`); log a failed `Save` once. | S |
| COD-9 | low | `bridge/Bridge.Loop.cs:408`, `:541` | On PCs with Modern Standby there is no `PBT_APMSUSPEND`; the bridge only sees "display off", which pauses the effect but leaves the keys lit until the sleep timer. "Lights off when the PC sleeps" does nothing there. **read, unverified** (needs such a laptop, DT-6) | The owner's desktop sleeps the classic way; many users' laptops do not. | When "When the PC sleeps" is on and the display has been off for a minute with no input, send the black frame; back on display-on. Or say it in "Known limits". | S |
| COD-10 | low | `Bridge.Loop.cs:223`; `Bridge.Keyboard.cs:525-539` | An `OpenKeyboard` that finishes after its 3 s limit still sets `ctrl` and starts reader threads on the I/O thread, while the loop has already counted it as failed: the "just opened" steps (`dirty`, `resendFrame`, `openedAt`, `LinkReset`, hand-back in onboard mode) are skipped and `readers` is changed from two threads. **read** | Rare; would look like "connected but dark until something changes". | A generation number: an open that comes back late closes what it opened. | S |
| COD-11 | low | `MainWindow.LogExport.cs:21`; `Bridge.Hook.cs:160` | The bug-report filter drops every log line with the word "pressed"; the bridge's own line "Released n held key(s) so none stays pressed" is one of them. **read** | The line that proves a stuck-key event never reaches a bug report. | Reword the bridge line ("…so none stays down"), or exempt lines that start with "Released ". | S |
| COD-12 | low | `bridge/Bridge.Pipe.cs:37`, `:132`, `:209` | Each request makes a `ManualResetEvent` that is never disposed; the status compare runs a regular expression with a lambda every 500 ms for as long as a client is connected. **read** | Handles until the next GC; small, steady garbage in a process meant to idle. | `ManualResetEventSlim` + `Dispose`; compare the status with "lit" cut out by `IndexOf`. | S |
| COD-13 | low | `bridge/Bridge.Settings.cs:524`, `:620`; `Bridge.Hook.cs:102` | A value is trimmed twice on its way to `text:`, so typed text can neither start nor end with a space ("Regards, " loses its last space). **read** | Surprising for snippets; no data risk. | Keep the text of `text:` as written after the first colon (trim only the line end), or document `{space}`. | S |
| COD-14 | low | `App.xaml.cs:90` | `DispatcherUnhandledException` logs but does not set `Handled`: any exception in a click handler closes the app. The bridge brings the tray icon back within 30 s (only with the tray start on). **read** | The window disappears in the middle of editing. | `a.Handled = true` for ordinary exceptions, a line in the status bar, and keep closing on out-of-memory and the like. | S |

**Checked, no finding** (read): one worker loop owns frame writes; `cfg` is swapped as a whole; sleep → one black
frame with a 1.5 s wait that never writes from the window thread; resume clears `blackout` and reopens (cable) or waits
for the dongle's link report; the dongle link gate is in `HidWrite` itself; the idle pause sends one black frame and
then nothing; `TimedIo` keeps one I/O thread and never stacks calls; reader threads end when their handle is cancelled
and tell the loop; the hook body does no file or HID I/O and queues slow jobs to the pool; tap / hold releases what
it held on key-up regardless of the settings (`Bridge.Macros.cs:52-71`, the model for COD-1); a playing `seq:`
lets go of its keys in `finally`; the app reloads the ini before every save (`MainWindow.xaml.cs:414-432`), so a
change made by the bridge (panic keys) is not written over; timers stop while the window is hidden; `app.json` is
written through a temporary file and a broken one is kept as `.bad`.

---

## 4) Public readiness

| ID | Sev. | Where | Finding | Why it matters | Fix | Effort |
|---|---|---|---|---|---|---|
| PUB-1 | **high** (a policy that says "No" where the code says "Yes") | `PRIVACY.md` table row 2; `site/privacy.html` same row; code `MainWindow.Notify.cs:261`, `:429`, `Services/AppSettings.cs:126`, `MainWindow.Backup.cs:14` | Both privacy pages say of "Which app sent a Windows notification": **Stored: No**. The app saves every sender's id and name in `app.json` (`NotifySeen`), `app.json` is in every backup zip, and with Drive backup on it goes to Google Drive. (The source comment in `NotificationWatcher.cs:18-19` says so correctly.) **read** | This page is the one Google's brand verification and SignPath's "privacy policy" condition point at. A wrong "No" in it is worse than a long "Yes". | Either correct both pages ("Stored: the names of apps that sent a notification, on this PC in `app.json`, and in your backups") or stop keeping them: remember only the apps the user gave a look to, and leave `NotifySeen` out of backups. | S |
| PUB-2 | medium | `PRIVACY.md`, `site/privacy.html` | Things the app reads or keeps that neither page lists: the **clipboard** (`{clipboard}` in a text macro, `Bridge.Macros.cs:140-148`; the "paste a preset code" dialog looks at it, `MainWindow.Looks.cs:154`); the **list of running programs** (Apps › Running now, Lock me in); the **focus log** (`focus-log.csv`, session times, stored); OpenRGB's sign-in task and profile names; that the Drive zip holds `text:` macros **as typed**. **read** | "What else the app reads on this PC" should be complete; the clipboard is the one a reviewer will look for in a program with a key hook. | Four table rows and one sentence in the Drive paragraph. Change both files together (`site/README.md`). | S |
| PUB-3 | medium | SignPath condition "product name / product version on every signed file" (`signpath.org/terms.html`, artifact configuration); built files | **run:** `ClaymoreIIBridge.exe` has no product name and version 0.0.0.0 (no assembly attributes in `bridge/`); `ClaymoreIIControl.exe` / `.dll` have ProductVersion `1.19.0+<commit hash>` and company `ClaymoreIIControl`. | SignPath enforces these fields through "file metadata restrictions"; today the two programs cannot both match one rule. A program with a key hook and empty file details also looks worse to antivirus and in Task Manager. | Bridge: `[assembly: AssemblyProduct("Claymore II Control")]`, title, company, version and informational version, generated from the csproj `<Version>` by `build.ps1` (this also replaces the hand-kept `VERSION` constant). App: `<IncludeSourceRevisionInInformationalVersion>false`, `<Company>`. Setup: `VersionInfoProductName`, `VersionInfoProductVersion`. A build step that fails when the three differ. | S |
| PUB-4 | medium | `release.yml:30-45`; `site/code-signing.html` ("built by GitHub Actions from the public source code"); SignPath: "Binary artifacts must be built from source code in a verifiable way" | The signed app will contain one file that is not in the public source: `DriveClient.local.cs`, written from two repository secrets. **read** | Small, but it is exactly the kind of thing SignPath's condition is about, and the policy page states the opposite. | Tell SignPath in the application thread, and add one sentence to the policy page: "The Google sign-in client of the Drive backup is added at build time from a repository secret; everything else is the public source." Owner's decision; the alternative is to commit the client (Google does not treat it as a secret) and dismiss GitHub's secret-scanning alert. | S |
| PUB-5 | medium | `README.md:26`, `:693` vs `:701`, `:681-682`, `:705`, `:18` / `:59` | Stale or contradicting lines: "Version 1.18.1."; "It talks to the background service over a local port" (three lines later: a named pipe, no port); "The only optional exception is a backup … Google Drive" (the update check is missing here, present in the intro); "`selftest.ps1` / `uitest.ps1` test an installed copy without anyone at the keyboard and restore your settings" (the selftest drives the real keyboard); "No services" next to "The background service" (UX-5). **read** | The README is the product page now. | Fix the five lines; take the version from one place or drop it from the prose. | S |
| PUB-6 | medium | `README.md:80` vs `:768-770`; `:479-480`; `docs/desk-tests.md` | The comparison table gives "stored on the keyboard" a ✅ against Armoury's "(tested)", while "Known limits" says it is "not yet checked on a real keyboard"; "What's new" 1.19 ships laptop brightness "(not yet tested)". The desk-test list still has open blocks although the repo is public (old D6). **read** | Project rule: never state a hardware behaviour as fact before it was seen on the keyboard. The table is where people will quote from. | "✅ (unverified)" or "🧪" in the table until the desk test passes; one desk-test session before the v2.0 announcement. | S + desk time |
| PUB-7 | low | SignPath conditions against the repo today | Read on 2026-12-02 (the page carries a "draft" banner). **Met:** OSI licence, no closed parts apart from PUB-4, released, described on the download page, own repo, roles and the attribution line on `site/code-signing.html`, "Code signing policy" linked from the home page and README Install, uninstall instructions, privacy sentence. **To do / confirm:** MFA on GitHub *and* SignPath (owner); the words "Code signing policy" + link in every release's text; all release builds from CI only (CLAUDE.md's release rule still says `build.ps1 -Release` on the owner's PC); PUB-3; SEC-4 / SEC-5 (build scripts are reviewed source); the installer's info page names "PRIVACY.md on the GitHub page" without an address — add the URL (their rule "display the policy during installation" applies to software that sends data to places the user did not choose; ours does not, so this is courtesy). The "no hacking tools" rule is about scanners and tools that get round security; a key hook for the user's own macros is not that, but say in one sentence on the policy page what the hook is for. | Each unmet item is a reason for SignPath to say no or to pause signing later. | As listed. | S |
| PUB-8 | low | `README.md` as a whole | 808 lines, about 10,700 words. 50 version tags inside feature text ("(v1.14)", "new in v1.9.11", "(v1.9.5)", "v1.9.6: quick clicks no longer jump back…"). No glossary, though the app has its own nouns (profile, preset, key / macro set, app rule, stored lighting, battery lights, extras). Lines of 470–670 characters (`:79`, `:378`, `:629`). "What's new" covers 11 versions plus a 1.9.11 section (`:475-525`). **run** (counted) | A first-time visitor needs: what it is, is it safe, how to install, one picture per page. | (1) An eight-word glossary after Contents. (2) Delete version tags from the tour and the table. (3) "What's new" = the last two versions + a link to Releases (or a `CHANGELOG.md`, which `site/privacy.html`'s "change history" can then point to). (4) Move Reference, How it works and Why it works this way to `docs/`. (5) Break the three long cells into two sentences. | M |
| PUB-9 | low | `docs/porting.md` | (a) Step 1.3 calls the first start a "read-only check". On connect the bridge **writes** the keyboard's sleep timer (`51 38`, always, `bridge/Bridge.Numpad.cs:510-515`), may write power saving, indicator and low-battery alert (`:517-523`), and on quit sends the hand-back (`51 2C`, `51 00`, `Bridge.Keyboard.cs:488-490`). On another model these are untested setting writes. (b) Wrong file pointers: `IND` and `ONBOARD` are handled in `Bridge.Keyboard.cs` (`:293`, `:399`; `Bridge.Loop.cs` only passes them on); numpad side = `SetSide`, `Bridge.Keyboard.cs:32`; Fn + number = `FnNumbers`, `Bridge.Numpad.cs:80` (not `Bridge.Settings.cs`); battery / sleep / power = `QueryBattery` / `ApplyPower`, `Bridge.Numpad.cs:477` / `:498`. (c) The PID also appears in `Bridge.Hardware.cs:150`, `:169` and `Bridge.Loop.cs:286`. **read** | The guide asks strangers to point this code at other keyboards; "read-only" has to be true. | A switch `[debug] read_only = true` (frames and `12 xx` questions only, no `51 …`, no hand-back) and name it in step 1.3; correct the table. | S |
| PUB-10 | low | `install/ClaymoreIIControl.iss` `[Files]`; `THIRD-PARTY-NOTICES.md` | The installed folder has no `LICENSE` and no third-party notices (the portable zip has `LICENSE.txt`); the app's About links to GitHub for them. The notices file does not list the Windows SDK projection that ships with the app (`Microsoft.Windows.SDK.NET` / `WinRT.Runtime`, MIT) — **unverified** which of the two DLLs are in the release folder. **read** | MIT asks for the notice "in all copies"; an offline user has none. | Ship `LICENSE.txt` and `THIRD-PARTY-NOTICES.txt` in `{app}` and the zip; add the row. | S |
| PUB-11 | low | `CLAUDE.md`, `docs/security-review.md`, `SECURITY.md`, repo settings | Stale: CLAUDE.md ("via `gh` while the repo is private", "no Actions until public", the local release rule); `docs/security-review.md` (E1.31 "while sync is on", SEC-7; pipe "another user can neither connect", SEC-6). `SECURITY.md` is good; it lacks which versions get fixes. The ROADMAP's "CodeQL / OpenSSF Scorecard" has no workflow yet. **Unverified** (repo settings, owner): private vulnerability reporting switched on, a ruleset on `main`, secret scanning with push protection, Actions' default token set to read-only. | Docs that disagree with the code cost the next reader time; the settings are what SECURITY.md promises. | Update the lines; `codeql.yml` for C#; tick the four settings. | S |
| PUB-12 | info | `LICENSE`, About | The licence and Settings › About carry the owner's real name; everything else says "TheGed". | Only to be sure it is a choice: once public, it cannot be taken back. | Nothing, if intended. | — |

---

## 5) The first review's items (2026-11-30): what is still open

| Old ID | State now |
|---|---|
| S1 names → paths | Fixed in the bridge (`SafeName`), numbered files since v1.10. No way round found. |
| S2 `run:` on restore | **Partly.** `run:` / `text:` are listed, but `seq:` and combinations are not, and a space before the colon gets round the list → **SEC-1, SEC-2**. |
| S3 bug-report zip | Fixed (run in the sandbox). Left over: non-ASCII program names → SEC-11. |
| S4 updater trust | **Open** → SEC-3. |
| S5, S6 | Fixed (fuzz in every build; desk commands behind `[debug]`). |
| S7 Lock me in reopen | Fixed. |
| S8, S9, S10, S12, S13, S14 | Fixed. |
| S11 all-users uninstall | Behaviour unchanged, now documented in "Known limits". |
| O1, O4, O5, O7 | Fixed (pushes over the pipe, mutex checks, timers only while needed). |
| O2, O3 | **Open:** built (`[performance] still_resend`, `device_watch`) but off until desk tests P2 / P3 → UX-14. |
| O6 | Tested by the owner's side: not possible; closed. O8: gone with the pipe. |
| U1–U22 | Done in v1.9.17 as far as the pictures show (Manage…, Macros and key changes, Import from Armoury Crate…, Keep the keyboard's setting, Layers, Extras, tips, tray profiles). Left over: "looks" in the restore result (UX-3), the dongle firmware text (UX-10). |
| D1, D2, D4, D5, D7, D8, D9 | Done. D8 (texts) has the gaps UX-1, UX-2, UX-3, UX-12. |
| D3 fewer nouns | Partly → UX-8, UX-9. |
| D6 desk tests before going public | **Open**; the repo is public, the list is not empty → PUB-6. |

---

## 6) Desk tests to queue (owner at the keyboard, or a second PC)

| ID | For | Steps | Expect |
|---|---|---|---|
| DT-1 | COD-1 | Remap A → B (one key). Make an app rule for Notepad with another key set. Hold A in any window, Alt + Tab to Notepad, let go. Then: hold A, hold both Ctrl + Esc for 2 s, let go of all. Then the same with a `mouse:left` key. | Before the fix: B (or the button) stays down until pressed again. After: nothing stays down. |
| DT-2 | COD-4, COD-5 | Sleep and wake the PC 10 times: 5 on the cable, 5 on the dongle; once with "Allow this device to wake the computer" off. After each wake press a remapped key and look at the lights. | Lights back within 10 s; the remap works; the app shows connected; the log has no "not responding" left standing and no "Slowest key hook call". |
| DT-3 | SEC-12 | With an effect running, uninstall (or run the Setup again). | What does the keyboard show after the bridge was killed: the stored profile, or the frozen last frame? |
| DT-4 | COD-2 | Sign a second Windows account in (Switch user) while the first stays signed in; install / start the app there. | Second account's `ClaymoreIIBridge.log`: today "Fatal … address already in use"; after the fix a line and normal running. |
| DT-5 | COD-6 | Tray start off, app closed. End `ClaymoreIIBridge.exe` in Task Manager. | After the fix: back within a minute. |
| DT-6 | COD-9 | On a laptop with Modern Standby (`powercfg /a` lists "Standby (S0 Low Power Idle)"): close the lid with the keyboard on the cable. | Do the lights go off? |
| DT-7 | Drive | Connect Drive in Edge, Chrome and Firefox: does the new answer page close its tab, or change its last line? Cancel the sign-in by closing the tab (UX-11). After 7 days: "Back up now" still works. | As `docs/google-drive-setup.md` section 5 expects. |
| DT-8 | COD-3 | Limit the PC's network to about 5 Mbit/s (router or a traffic shaper) and install an update from the app. | Today: fails after 30 s. After the fix: finishes, with progress. |
| DT-9 | UX-10 | On the cable with the dongle plugged in: Device › Overview › Firmware. | Is the dongle's version shown on standby? |
| DT-10 | SEC-6 | From a second PC signed in with the same account and password: PowerShell, `[IO.Pipes.NamedPipeClientStream]::new('<pc name>', 'ClaymoreIIControl-<SID>', 'InOut').Connect(2000)`, then send `STATUS`. | Today probably an answer (when file sharing is on); after the fix "access denied". |
| DT-11 | SEC-1, SEC-2 | In the sandbox app (`--uitest`): restore a zip whose `Macros\macros-01.ini` has `Space = seq:r1\|+A\|-A`, `Enter = run :notepad.exe`, `Tab = key:Win+R`. | Today: none of the three is listed. After the fix: all three listed, unticked, and left out when not ticked. (No keyboard needed; can be a uitest group.) |
| DT-12 | first signed build | Download the signed Setup with a browser on a clean VM. | SmartScreen names the publisher; the app's updater accepts it and refuses an unsigned copy (SEC-3). |

---

## 7) Fix first

1. **SEC-1 + SEC-2** — the restore check must list every job that is more than a one-key remap, and read jobs the
   way the bridge does. Small change, closes the only way found to run a command through this app.
2. **COD-1** — remember what a remap pressed and always let go of it. The one finding that can leave keys held.
3. **PUB-1 (+ PUB-2)** — make the two privacy pages true (notification senders *are* stored and backed up; clipboard,
   running programs, focus log). Before Google's brand verification is retried and before SignPath reads the page.
4. **SEC-4 + SEC-5 + PUB-3 + PUB-4** — the release workflow before it gets a signing token: build the tag, pin
   everything, same product name and version in all three files, and say on the policy page that the Google client
   comes from a secret. Then add the two-round SignPath step.
5. **SEC-3** — the updater checks the signature, in the same version that is first signed (v2.0).
6. **COD-2, COD-3, COD-6** — three short fixes for "works on the owner's PC": port 5568 taken, slow download, no
   restart after a crash.
7. **COD-4 + COD-5** — time limit inside `HidWrite`, hook installed again after wake; then DT-2.
8. **UX-1, UX-3, UX-4, UX-5** — the English notification buttons, the restore dialog's words, "Connecting…" instead
   of "Service not running" at start, and one word for the background program.
9. **PUB-5, PUB-6, PUB-8** — README: the five wrong lines now; the "(unverified)" marks; the shortening when there
   is time.

## 8) Could not verify

- Nothing was tried on the keyboard, and the real bridge was never started: the hook (SEC-1, SEC-2, COD-1, COD-5),
  real HID timing (COD-4, COD-10), port 5568 (SEC-7, COD-2), sleep / wake and Modern Standby (COD-9) are from reading.
- No network test: the pipe from another PC (SEC-6), the update download (COD-3), the Drive sign-in and its new page
  in a browser (this build has no Google client: "Not set up in this copy of the app").
- The installer was not built or run (no `-Release` build here); the all-users path, the wizard texts and the
  uninstall were read in the script only.
- The SignPath flow was not run. Their conditions and the action's inputs were read from their pages on 2026-12-02
  (the terms page is marked "draft"); the Inno Setup uninstaller route is from memory. The action commit hashes were
  read with `git ls-remote` the same day; the Node 20 dates are from GitHub's changelog entry (marked "retired").
- GitHub repository settings (rulesets, MFA, secret scanning, private vulnerability reports, who may start
  workflows) cannot be seen from the code.
- Languages: fitcheck for en, de, tr, ru; the pictures in English only. The wording of the translations was not read.
