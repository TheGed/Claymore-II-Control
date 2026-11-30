# Claymore II Control — security, optimisation and UX review (Fable, 2026-11-30)

Read-only review of the tree at `001ef0f` (v1.9.14) plus whatever was in the working folder on 2026-11-30.
Nothing was changed, built or committed; `tools/uitest.ps1` / `tools/selftest.ps1` were not run;
`Services/DriveClient.local.cs` was never opened. Nothing here was tried on the keyboard.

- **unverified** = read in the code, not executed. Every finding is from reading code unless it says "shot".
- "Verify on keyboard?" = does the fix need a desk test with the real keyboard.
- Already fixed in v1.9.14 (Kaan's PR #3) is not repeated.
- UX screenshots: `build\` of 2026-11-30 21:58, sandbox bridge + a copy of the settings (deleted afterwards), 6 pages
  looked at (Home, Lighting › Presets, Macros › Keys, Profiles, Lighting › Notification Light, Device › Overview).

## 1) Security

| # | Severity | Where | Problem | Fix | Verify on keyboard? |
|---|---|---|---|---|---|
| S1 | medium | bridge `Bridge.Settings.cs:395`, `:418`, `:425` (values from `:328`, `:463`); app `Services/LookStore.cs:14`, `Services/ProfileStore.cs:25`, `Services/RuleStores.cs:14`, `:80` | Names read **from inside** settings files become file paths unchecked. The v1.9.14 restore check covers zip entry names only, not `[profile] look = …`, `[macros] set = …`, Apps.ini `profile` / `macros` / section names. (a) A UNC value (`\\host\share\x`) makes `Path.Combine` return the UNC path; bridge and app then `File.Exists` it every 1–10 s, so Windows offers the user's NTLM sign-in to that host (unverified). (b) `..\` lets the app read, write, rename or delete `*.ini` outside the settings folder (`LookStore.Rename` / `Create`, `MacroSetStore.Delete`, `GameStore.Delete`). Reached by restoring a backup someone else made (file or Drive). | One `SafeName(v)`: no `Path.GetInvalidFileNameChars()`, no `..`, not rooted, ≤ 60 chars — as `PREVIEW` already does (`Bridge.Loop.cs:316`). Use it in every `FileOf` (app) and where the bridge takes `look`, `set`, rule `profile` / `macros` (bad value = treated as empty + one log line). `RestoreFromZip` drops such values. | no |
| S2 | medium | `Bridge.Hook.cs:123-125`; `MainWindow.Backup.cs:93` | A macro `run:<anything>` is shell-executed as written (local path, UNC path, any link scheme). A restored backup can put `run:` on Enter / Space; the restore dialog only says "Macro sets (n)". Next key press starts the program. | Restore: list every `run:` (and `text:`) action found in the zip in the confirm dialog, unticked by default ("These keys would open programs: …"). Bridge: `run:` only for an existing local file or an `http(s)://` link; UNC and other schemes refused + logged. | no |
| S3 | medium (privacy) | `MainWindow.LogExport.cs:156-165`; `Services/AppSettings.cs:112`; `MainWindow.Notify.cs:249`, `:412`; comment `Services/NotificationWatcher.cs:16-17` | The bug-report zip promises "program names are shown as app1.exe…", but `app.json` only passes the `*.exe` scrubber. `NotifySeen` / `NotifyApps` hold app ids and display names ("WhatsApp", "Outlook") and go out as they are. The watcher's comment "Nothing is written to disk" is no longer true (`NotifySeen` is saved). | Export: read `app.json` as JSON, replace `NotifySeen` / `NotifyApps` ids and names with `notify1…`, `LockApps` with a count. Correct the comment and the README line of the zip. | no |
| S4 | medium (before v2.0) | `Services/Updater.cs:94-104`; `build.ps1:68-69` | `SHA256SUMS.txt` comes from the same release as the Setup: it catches a broken download, not a swapped release (stolen GitHub login or token). Nothing is signed. | User decision. Cheap option: sign `SHA256SUMS.txt` with an offline ECDSA P-256 key (`SHA256SUMS.txt.sig`), public key built into the app, `ECDsa.VerifyData` before the hashes are trusted. Authenticode if a certificate is ever bought. | no |
| S5 | low | `Bridge.Effects.cs:617-622`; dispatcher `Bridge.Loop.cs:286-359`; `ClaymoreIIBridge.cs:421` | No `try` around the command handlers: an exception ends the bridge (`Environment.Exit(1)`), so lighting and macros stop. Example: `NOTIFY SHOW … NaN …` — `double.TryParse` accepts "NaN", `AddSeconds(NaN)` throws (unverified). Needs the control key, i.e. a program of the same user or a bug in the app. | `try { … } catch (Exception e) { reply = "ERROR " + e.GetType().Name; Log(…); }` around the dispatch; reject `double.IsNaN` / `IsInfinity` in `NOTIFY`, `FOCUS`. | no |
| S6 | low | `Bridge.Loop.cs:299-311` (`POWERRAW`, `KBSLEEP`), `:321` (`FRONT`); `Bridge.Hardware.cs:146` (`PAIR CLEAR` / `PAIR UNPAIR`) | Desk-test commands are in every release and not in the UI. `PAIR UNPAIR` breaks the dongle pairing until it is paired again; `KBSLEEP` writes a raw sleep byte. Any program of this user that reads `control.key` can send them. | Answer them only with `[debug] desk_tests = true` in the ini (or `--sandbox`); otherwise `error=off`. | no |
| S7 | low | `MainWindow.Lock.cs:108-111` | "Lock me in" reopen shell-executes `LockApps[0]` from `app.json` when no path was seen this session; `app.json` comes back with a restore ("App options"). | Reopen only a path seen running this session (`_lockPaths`), or a bare `name.exe` that passes `AppRuleStore.Normalise`; normalise `LockApps` on load. | no |
| S8 | low | `Services/DriveBackup.cs:81-84`; `:155-161` | Sign-in listener takes one connection at a time and waits up to the whole 5 minutes for its first bytes: a browser pre-connect or any local program that connects and says nothing stalls the sign-in. Download reads the whole Drive file into memory, no size limit. | Per-connection read timeout 5 s, skip `n == 0`. Check `DriveFile.Size` ≤ 20 MB before downloading. | no |
| S9 | low (data loss) | `Services/AppSettings.cs:143`, `:152`; `Services/DriveBackup.cs:51` | `app.json` is written in place. A crash or power cut mid-write leaves a half file; the next start silently falls back to defaults and the next save overwrites it. | Write `app.json.tmp`, then `File.Move(tmp, path, true)`. On a parse error keep the file as `app.json.bad` and log it. | no |
| S10 | low | `Services/AppSettings.cs:136`; `MainWindow.Drive.cs:77`; `MainWindow.Backup.cs:54` | A user's own Google client secret is plain text in `app.json` and so in every backup zip (also the ones uploaded to Drive or handed to others). | Store it with DPAPI like the token, or leave both keys out of the backup copy. | no |
| S11 | low | `install/ClaymoreIIControl.iss:88-91`, `:110`, `:191` | "For all users": HKCU keys, `--uninstall` and the "delete your settings?" step run as the elevated account. With a separate admin account they act on the admin's profile; the real user's sign-in task, Run entry and settings stay after uninstall (as do those of other Windows users who started the app). Unverified (not tried with two accounts). | Say so in the README ("installed for all users: each user removes their own startup entry in Settings before uninstalling"), or let the bridge delete its own task when the app's exe is gone. | no |
| S12 | low | `Services/StartupManager.cs:20` | The bridge is also looked for one folder up (`..\ClaymoreIIBridge.exe`, the `build\` layout). In a portable copy unzipped into Downloads with its own bridge missing, any `ClaymoreIIBridge.exe` lying in Downloads would be started. | Keep the `..` fallback for DEBUG builds only. | no |
| S13 | low | `Services/OpenRgbLocator.cs:135` | `--profile "<name>"` built by string. Names come from OpenRGB's profile files (no quote possible in a file name), so not reachable today. | `psi.ArgumentList.Add("--profile"); psi.ArgumentList.Add(profile);` | no |
| S14 | low (by design) | `Bridge.Loop.cs:260-266` | E1.31 on 5568 has no sender check: any local program or other Windows user can paint the keys. Lengths are clamped correctly; only 3 of the 12 id bytes are compared. | Compare the whole `ASC-E1.17\0\0\0` id. One sentence in the README. | no |

**Checked, no finding:** control key (16 random bytes, file ACL = this user only, fails closed when it can't be written,
exclusive UDP socket; the compare is not constant-time, which doesn't matter for a 128-bit key on local UDP); oversized
datagrams are dropped; `IND` ≤ 12 ids and `FRAME_SLOTS` bound the indicator test; `HW` combos ≤ 7 keys; `LEARN` keeps at
most 10 codes of non-typing keys, cleared by `LEARN OFF`, never logged; the hook logs counts only; Drive sign-in binds
127.0.0.1 on a random port, checks `state`, uses PKCE S256, replies with fixed HTML-encoded text, token under DPAPI
(user scope); `gh` arguments pass `SafeName`; the sign-in task runs the bridge with no arguments at least privilege;
`uitest-file.txt` is only read with `--uitest` and its own data folder; installer `[Run]` lines all use
`runasoriginaluser`. Macros typing into admin windows: Windows blocks injected input from a normal process (unverified
here, nothing in the code tries to get around it).

## 2) Optimisation

| # | Severity | Where | Problem | Fix | Verify on keyboard? |
|---|---|---|---|---|---|
| O1 | medium | `MainWindow.Focus.cs:55-56`, `:106-110` | `_focusTimer` runs every second for the app's whole life: with no focus session and the window in the tray it still sends `FOCUS POLL`, waits for the reply, runs `ShowFocus()` and `FocusToast()`. Both processes wake once a second for nothing. | Bridge sets one named event (e.g. `Local\ClaymoreIIControlFocusKey`) in `CountFocus`; the app waits on it (like the events at `App.xaml.cs:50-62`) and polls once. Timer only while a session is active or the Focus page is shown. | yes — M-key focus jobs with the app in the tray |
| O2 | medium | `Bridge.Loop.cs:381`, `:400` | A still picture is sent again every second (8 HID packets), for ever; on the dongle that is radio traffic and keyboard battery. | Unchanged frame: resend every 5–10 s. **Unverified** whether the keyboard keeps our picture without the 1 s frame — desk test: 10 s gap, 5 min on cable and on dongle, and after wake. | yes |
| O3 | medium | `Bridge.Loop.cs:194-198`; `ClaymoreIIBridge.cs:140` | Every status query (3 s on cable, 10 s on dongle) lists all HID interfaces through SetupDi and lowercases every path twice, only to notice a dongle or cable being plugged. | Listen for `WM_DEVICECHANGE` in `PowerWindow` (it already has a message loop) and list then; keep a 60 s safety net. | yes — plug / unplug cable and dongle |
| O4 | low | `Services/StartupManager.cs:28` via `MainWindow.Shell.cs:147-151` (10 s); `Bridge.Loop.cs:56` (30 s) | "Is the other process running" snapshots every process on the PC (`GetProcessesByName`). | `Mutex.TryOpenExisting` on the mutexes both already hold (`Local\ClaymoreIIBridge`, `Local\ClaymoreIIControlApp`): session-local, no snapshot. | no |
| O5 | low | `MainWindow.Lock.cs:61-66` | `_lockPoll` (2 s) never stops; it redraws the state line with "Lock me in" off and the window hidden. | Run it only while `LockOn`; refresh the line when the Focus page is shown. | no |
| O6 | low | `Services/NotificationWatcher.cs:27`, `:61-70` | 4 times a second on the UI thread: two file stats and a string, all day in the tray. | Try a `FileSystemWatcher` on the Notifications folder (`wpndatabase.db*`) to set `_changed`, with a 3 s fallback. Unverified whether Windows raises events for that file; if not, 500 ms is enough. | no |
| O7 | low | `MainWindow.Notify.cs:218`, `:274` | `_remindTimer` (1 s) runs whenever the notification light is on, also with no reminder waiting. | Start it when `_remind` gets its first entry, stop it when empty. | no |
| O8 | low | `Bridge.Loop.cs:282` | `controlKey + " "` is built for every request. | Keep the prefix in a static string. | no |

**Checked, no change needed:** the render loop and HID writes reuse their buffers (`Bridge.Effects.cs:115`,
`Bridge.Keyboard.cs:841-895`: frame data, packet and send delegate are static); only `Hue()` / `Mix()`
(`Bridge.Effects.cs:601-607`) make 2–4 three-byte arrays per frame while the logo animates. The key hook reads its
fields without boxing. `_frameTimer` (66 ms) and `_statusTimer` (2 s) stop when the window is hidden
(`MainWindow.xaml.cs:90-97`). Battery (30 s), Drive (30 min) and update (1 h) timers are fine as they are.

## 3) Usability, structure and wording

Common jobs are all within 2 clicks (lighting 1, macro 1–2 from the Home map, battery 1, profile 1 from the strip, focus 1,
notification light 2). The problems are words and a few empty states.

| # | Page / area | Problem | Suggested text or change | Effort |
|---|---|---|---|---|
| U1 | Home, sidebar card — no keyboard (`MainWindow.xaml.cs:166`, `MainWindow.Shell.cs:118`) | "Not connected" / "Keyboard not connected" and nothing else; the sidebar line is empty. | Under it: "Plug in the USB cable, or switch the keyboard on with the dongle plugged in. Asleep? Press a key." | S |
| U2 | Lighting › OpenRGB (`MainWindow.xaml.cs:520`) | Same text whether OpenRGB is missing or just closed; "SDK server" is jargon; no link in the app. | No exe found: "OpenRGB isn't installed." + **Get OpenRGB**. Found: "OpenRGB isn't running." + **Open OpenRGB**. Hint: "In OpenRGB: SDK Server tab › Start Server." | S |
| U3 | Notification Light — access denied (`MainWindow.Notify.cs:234`) | "…then turn this off and on." | Check again when the window comes back to the front. Text: "Windows doesn't let the app see notifications. Allow it in Settings › Privacy › Notifications." | S |
| U4 | Profiles, Device, Lighting | One thing, five names: "Battery Lights" (tab, button), "Battery bars" (Profiles row), "Indicator bars", "Battery Display" (Device), "battery indicator" (tooltips). | "Battery lights" everywhere (5q); the bars alone = "light bars". | S |
| U5 | Home "Lighting Control", Profiles | "Onboard memory", "Onboard", "Edit onboard", "Edit onboard profiles", "App control" — unexplained. | Home: "This app controls the lights" / "The keyboard's own stored lights". Profiles row "Stored on keyboard", button "Edit stored lighting…", card "Keyboard Memory · shown when the app isn't running". | M |
| U6 | Profiles (shot), Notification Light | Old word "look" in the UI: preset names "Profile 4 look", "Default look"; "The logo has its own look"; "Own look". | Rename the default presets to "… preset" once at start; "The logo has its own colours (presets don't change it)"; "Own colours". | S |
| U7 | Notification Light, Wheel tab (`KeysPage.xaml:215`) | Check boxes for settings that apply at once (5 of them); every other page uses switches. | `SwitchRow` (5q). | S |
| U8 | Notification Light (shot) | Cut-off combo texts: "Colour wave (both colou", Per App "Left and righ". | Wider boxes or shorter items ("Colour wave", "Left, then right"). | S |
| U9 | Lighting › Presets, Macros › Keys | A bare "…" button is the only way to New / Duplicate / Rename / Delete a preset or macro set. | Label it "Manage…", or add a visible "New…" next to it. | S |
| U10 | Macros › Keys | Switch label "Macros and remaps on" carries the state; "Remapped to Tab"; the same hint twice ("or click a key on the map" + "Click a key on the map to change what it does."). | "Macros and key changes"; list: "PageDown → acts as Tab"; keep one hint. Hint at `KeysPage.xaml:218` then reads: Needs "Macros and key changes". | S |
| U11 | Home, Profiles, Macros | Three names for the same page / thing: "Macros & Wheel" (nav), "Edit macros" (Home), "Edit keys" (Profiles), "Keys" (tab), "Changed Keys". | Buttons that open the page: "Edit macros". Profiles buttons in one form: "Edit preset", "Edit macros", "Edit wheel", "Edit battery lights", "Edit stored lighting…". | S |
| U12 | Home | Macros switch twice (Quick Switches and the Macros card); "Lighting from OpenRGB" here but "OpenRGB sync" on Lighting; status "Lighting: Built-in effect" doesn't say which. | Drop the switch from one of the two cards; "OpenRGB sync" in both places; show the effect's name ("Typing heatmap"). | S |
| U13 | Home (shot) | Battery card "80%" next to "Battery, Last 24 Hours … Now 65%". In the shot the live value is simulated and the history is real, so this may be a sandbox artefact (unverified). | Make sure the history card's "Now" uses the same number as the Battery card (`BatteryMath.Shown`). | S |
| U14 | Profiles | "Profile 6 = the keyboard's Default profile" and tooltip "Profiles 1–6" against "1–5 + Default" everywhere else; "Import .rog… / Export .rog…". | "Default is the keyboard's sixth profile."; "Import from Armoury Crate…", "Export for Armoury Crate…". | S |
| U15 | Device › Sleep and Power | "Default (leave as is)", "Power saving: Lights off" (when?), footer "Keyboard's own timer: sleeps 1 minute after the last light change · saving lights off · low at 20%". | Labels "Lights off after (wireless)", "Lights off after (plugged in)", "When the battery is low", "Low-battery warning at" → "Keep the keyboard's setting"; footer starts "The keyboard reports: …". | M |
| U16 | Lighting, Macros, Home tooltips | Jargon and style: "(E1.31, 21 x 7)" (`LightingPage.xaml:159`); "New in v1.9.11 - not yet checked on the keyboard." (`KeysPage.xaml:151`); "Profiles → Onboard memory" (`HomePage.xaml:47`). | Drop "(E1.31, 21 x 7)"; "(unverified)"; "›" as everywhere else. | S |
| U17 | Settings › Backup › Restore | Doesn't say that a backup's macros can open programs (see S2). | List them in the dialog. | S |
| U18 | Device › Firmware | "Up to date as far as reported · list of 18 Nov 2026"; "Dongle not known yet". | "Up to date (our list of 18 Nov 2026)"; "Dongle: plug it in to read". | S |
| U19 | idea | Notification light has no Home switch. | Quick Switches row "Notification light". | S |
| U20 | idea | First run ends on Home with no pointer. | Three dismissible tips on Home: "Pick a colour", "Click a key to give it a job", "Battery lights". | M |
| U21 | idea | Tray menu. | Profile 1–5 / Default and "Lights off" in the tray menu, if not there yet. | S |
| U22 | idea | Per-key fixed colour is set in two places (Lighting › Keys & Groups and the key editor on Macros). | Keep the editor one; on Macros show a link "Colour: set under Lighting › Keys & Groups". | S |

## 4) Reviewer's own view and ideas (opinion, not findings)

Asked for by the user on 2026-11-30. Nothing here is a defect; it is what I would weigh if the app were mine.
Everything keeps the principles (keyboard only, no admin, vanilla OpenRGB, light, local / private). Hardware
behaviour named below is **unverified** unless ROADMAP already says it was seen on the keyboard.

### What is good and should not change

- The principles are written down and the code follows them: no admin anywhere, 127.0.0.1 only, key presses never
  logged, the sound meter reads a level and not a microphone. Few hobby tools are this careful.
- The bridge is small, has no dependencies (in-box `csc`), reuses its buffers and survives sleep, re-plugs and a dead
  dongle link. That part is better than the vendor's software.
- The sandbox bridge + `--uitest` + `--fitcheck` + `--shots`: tests that never touch the user's keyboard. Keep it.
- "Unverified" is used honestly, and every important setting has a place in the UI.

### What I would do differently

| # | Topic | Today | What I would do | Effort |
|---|---|---|---|---|
| D1 | App ↔ bridge link | UDP text on a port, a key file, and the app asking every 1–2 s (status, frame, focus keys). | A named pipe with a this-user-only ACL, and the bridge **pushing** changes (status changed, focus key pressed, frame). No port, no key file, no other-Windows-user question, no polling: O1, O4 and the idle wake-ups disappear together. Already noted in the 2026-11-13 review (ROADMAP line 207); I would do it before v2.0, because a public protocol is hard to change later. | L |
| D2 | Names as file names | Presets, macro sets and game profiles are files named after what the user typed. | Fixed ids as file names (`preset-01.ini`), the name as a value inside. Rename is one line, no file moves, no reserved names, and the whole S1 class cannot exist. | M |
| D3 | Too many nouns | Profile → preset → macro set → wheel mode → stored (onboard) lighting → app rule → game profile. Seven things to learn before the first colour change makes sense. | A profile simply *has* its lighting and its keys. Sharing a preset or macro set between profiles becomes an advanced action ("Use the same lighting as profile 2"). Same files underneath, far less to explain. | M |
| D4 | Who owns a key's light | Effect, ripples, fixed keys, lock lights, battery gauge, focus F-row, notification logo, flash — each set on a different page. "Why is Esc red?" has no single answer in the UI. | One "Layers" card on Lighting (planned for v1.5, ROADMAP lines 202 / 219): the list in priority order with a switch each, and hovering a key on the map names the layer that colours it now. | M |
| D5 | Extras inside a keyboard tool | Focus timer, Lock me in, Drive backup and the notification light grew into the app; each brought timers and Windows hooks that run for everyone. | Group them as "Extras" in Settings, off by default for new installs; an extra that is off creates no timer, hook or watcher. Then "lightweight" is something `tools/measure.ps1` can show. | M |
| D6 | Features ahead of desk tests | Several blocks are built but not yet seen on the keyboard (ROADMAP desk-test lists J, K, M). | One release with no new features: work through `docs/desk-tests.md`, delete or fix what fails, remove "unverified" from the UI texts that pass. I would not go public before that. | M |
| D7 | Bridge commands under test | `selftest.ps1` needs the real keyboard. | A sandbox run in `build.ps1` that sends every control command with empty, huge and wrong arguments and fails the build if the bridge exits. Would have caught S5. | S |
| D8 | UI texts | Written inline in XAML and code. | One resource file (needed anyway for the languages queued in ROADMAP line 1480). It also lets a script list every text, so "one word per thing" (U4–U6) can be checked, not remembered. | L |
| D9 | Home | A board of many cards that repeats switches from other pages. | Home answers three questions at a glance — connected? battery? which profile? — plus the live map. Everything else stays optional cards, off by default. | S |

### New feature ideas

The Claymore II has things most keyboards lack: a wheel, four M keys, a logo and light bars. The best ideas use them.

| # | Idea | What the user gets | Notes | Effort |
|---|---|---|---|---|
| F1 | **"Why is my keyboard dark?"** | One button (tray and Home). The app reads its own state and answers in a sentence with a fix: "Lights went off after 3 minutes without input", "The PC is locked", "The keyboard shows its stored lighting", "Brightness is 0%", "Released for a firmware update". | All of these are states the bridge already knows (`STATUS`). The most useful small feature I can think of. | S |
| F2 | **The wheel shows what it changes** | Turn the wheel: the number row becomes a level bar for a second (volume, brightness, whatever the wheel mode is), then the lighting returns. | Volume level = the Windows meter the bridge already reads, never audio. | M |
| F3 | **Typing-language light** | The logo or the space bar takes a colour per Windows input language (TR / EN). No more typing a sentence in the wrong layout. | Reads only the current layout id. Fits a translator's profile well. | S |
| F4 | **Mute light** | A key the user picks (or M4) glows red while the default microphone is muted; pressing it toggles mute. | Reads the mute flag only, never sound. | M |
| F5 | **Tap and hold** | A key does one thing when tapped and another when held (tap Caps = Esc, hold = Ctrl). | Must stay fast inside the key hook: decide on release or after a fixed 200 ms, never wait in the hook. | M |
| F6 | **A second layer** | Hold an M key and the whole keyboard becomes another macro set (numpad as navigation, letters as snippets); the map shows the layer while held, and those keys light up. | Builds on macro sets as they are. | M |
| F7 | **Macro recorder** | Record a sequence with its pauses, then edit the steps (delay, repeat, stop on second press). | Recording happens only in the app's own window while it is in front, as "PAUSE" already arranges. | L |
| F8 | **Text snippets with fields** | `text:` actions with `{date}`, `{time}`, `{clipboard}`. | Small change in `RunAction`. | S |
| F9 | **Safe start and panic keys** | Holding both Ctrl keys + Esc for 2 seconds turns macros off and shows a note; `--safe` starts with default keys. A bad remap of Enter can no longer lock anyone out. | If something like it exists already I did not find it. Worth having before strangers install the app. | S |
| F10 | **Paint on the map** | Brush, fill and gradient straight on the keyboard picture; "colours from my wallpaper" makes a preset in one click. | Local only: reads the wallpaper file's colours. | M |
| F11 | **Game layout preset** | Pick the keys a game uses (WASD, Q, E, R, 1–5); the rest dims. Saved as that game's profile. | No game SDKs, no other devices. | S |
| F12 | **Evening dimming** | Brightness follows a schedule or Windows' night light: 100% by day, 30% after 23:00. | Scales the one brightness value that exists since v1.9.5. | S |
| F13 | **Preset as a short code** | Copy a preset as one line of text, paste it on another PC or send it to a friend. | Safe by construction: colours and effect only, no names, no macros, no paths (unlike a backup zip, see S1 / S2). | S |
| F14 | **Battery in plain time** | "About 3 days left at this use" in the tray tooltip and on Home; a reminder the evening before it would run out. | From `battery-history.csv` and `BatteryLearn`, both there. | S |
| F15 | **Dongle placement helper** | A live signal bar while the user moves the dongle between USB ports, then "this port was best". | Uses the link numbers already shown in the link pill. | S |
| F16 | **Travel mode** | One click writes the closest stored lighting and the simple key changes into the keyboard, so it behaves the same on a PC without the app. | Stored key changes exist since v1.9.11 but are unverified; desk test first. | M |
| F17 | **Jump to a setting** | Ctrl + K: type "ripple" or "sleep" and land on the right card. | Easy once D8 gives a list of all texts. | M |
| F18 | **Cheat sheet** | Hold an M key for a second: a small overlay lists this profile's macros and what the wheel does now. | The same small window as the wheel-mode note. | S |
| F19 | **Undo** | After delete, reset or restore: a "Undo" link for 10 seconds. | The automatic backup before a restore is already half of it. | S |

### What I would not add

- Accounts, a preset server or anything else online beyond the optional Drive backup.
- Reading what a notification says, or anything from the microphone.
- Other RGB devices: OpenRGB does that, and the "keyboard only" rule is why this app stays small.
- Typing statistics kept on disk. The heatmap that forgets is the right amount.

### If I could pick five

1. **F1** "Why is my keyboard dark?" — answers the most common support question before it is asked.
2. **F9** panic keys / safe start — a safety net before the app goes public.
3. **D1** named pipe with push — removes the port, the key file and all polling in one change.
4. **F2 + F3** wheel level bar and typing-language light — small, visible, and only this keyboard can do them this well.
5. **D3 + D4** fewer nouns and a Layers card — the app gets easier to explain without losing a feature.

## Top 5 to fix first (security + optimisation)

1. **S1** — one `SafeName` check for every name that comes out of a settings file (bridge and app); closes the UNC and `..\` paths left open after the v1.9.14 restore fix.
2. **S2** — restored macro sets: show and untick `run:` actions; bridge refuses UNC and non-web links.
3. **S3** — bug-report zip: hide notification app names from `app.json`, fix the "nothing is written to disk" comment.
4. **S5 + S6** — `try / catch` around the bridge's command dispatch, and desk-test commands off unless `[debug]` says so.
5. **O1** — stop the once-a-second focus poll while no session runs (then **O2 / O3** after their desk tests).

Before v2.0: **S4** (signed checksums) needs a user decision.

## Top 5 UX fixes

1. **U1** — tell the user what to do when the keyboard isn't connected.
2. **U4 + U5 + U6** — one word per thing: "Battery lights", "stored on the keyboard" instead of "onboard", no "look".
3. **U9** — "Manage…" instead of a bare "…" for presets and macro sets.
4. **U7 + U8** — Notification Light: switches instead of check boxes, no cut-off texts.
5. **U2** — OpenRGB missing vs. not running, with a button for each.
