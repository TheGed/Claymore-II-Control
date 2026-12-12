# Claymore II Control — project notes for Claude

Lightweight Armoury Crate replacement for the **ASUS ROG Claymore II** (USB 0B05:1934 wired, 0B05:196B dongle).
Read `ROADMAP.md` first (vision, principles, milestones, decisions, testing notes), then `docs/DEVELOPER-MAP.md`
(how the code fits together, where new features belong, what is still unverified). User-facing docs: `README.md`.

## Working rules (from the user)
- **Release workflow:** when a release/milestone is complete, start a **new chat** for the next version with a full
  handoff (state, decisions, open items), named after the next version (e.g. "Claymore II Control v1.2 — M3 …").
  The user sets `/autocompact 400k` in each new chat themselves. The new chat starts fully separate (owner 2026-12-03):
  right after starting it, `detach_session` it; never message or notify parent / older chats in this project.
- Ask the user before important decisions; don't decide them alone. Small/low-effort jobs (README edits, research,
  icons) go to cheap subagents (haiku) — always check their work. Be token-efficient.
- Principles (non-negotiable, see ROADMAP): keyboard only (never control other RGB devices), **no admin rights**
  anywhere (one exception, owner 2026-12-09: the Setup runs Microsoft's .NET 10 installer when .NET is missing), vanilla OpenRGB for sync, light on resources, local/private.
- **Every finished version ends with commit + push + GitHub release** (user rule 2026-11-30, no need to ask):
  from v1.25 (owner 2026-12-06: "no work for me") GitHub builds it: push main + tag `v<ver>` →
  `gh workflow run release.yml -f version=v<ver>` → `gh run watch` → the run leaves a DRAFT release with the Setup, the
  portable zip and `SHA256SUMS.txt` (the app's updater needs it) → Claude writes short English notes and publishes it
  (`gh release edit v<ver> --notes-file … --draft=false`). No approval click (reviewer removed). Local
  `.\build.ps1 -Release` + `gh release create` stays the fallback. VirusTotal only for v2.0 or on a report (ask first). Then the next version starts in a new chat (if the app refuses to start it, e.g. a side session under Remote
  Control, leave the handoff in the shared notes folder and tell the user to open the chat in the desktop app). Other commits only when
  the user asks. GitHub repo is **public** (quietly, no announcement yet); v2.0 = the announcement (ROADMAP
  "v2.0 = going public"). **No code signing at all** (owner 2026-12-03, after SignPath Foundation said no): releases
  stay unsigned, `SHA256SUMS.txt` is the check; don't bring signing up again unless the owner does.
- Every important setting must be reachable in the app's UI (not only the .ini).
- Never write a hardware behaviour down as fact unless it was confirmed on the keyboard; mark guesses "unverified"
  and give the user a way to check them (the user is often away from the desk — queue keyboard tests for later).
- Opus does the day-to-day work; a stronger model (Fable) reviews now and then. Keep `docs/DEVELOPER-MAP.md` current.

## Layout
- `bridge/*.cs` — keyboard driver (C# 5, .NET Framework 4.8, built with in-box `csc.exe`, x64). v1.9.10: one partial
  class in 8 files (`ClaymoreIIBridge.cs` entry + `Bridge.Keyboard/Numpad/Settings/Effects/Loop/Hook/Hardware.cs`, see DEVELOPER-MAP 1; v1.9.18 + `Bridge.Layers.cs`, v1.9.19 + `Bridge.Macros.cs`, v2.0.1 + `Bridge.RawInput.cs` = ripples / heat only from the Claymore);
  `--sandbox` = simulated keyboard for the uitest (needs `CLAYMORE_DATA`, port `CLAYMORE_PORT`).
  Runs per-user (sign-in task "Claymore II Control"), HID writes to the keyboard, built-in effects, key-press ripples,
  macros/remap (low-level keyboard hook), battery gauge, black on sleep/shutdown, wake recovery with I/O time limits,
  fixed key colours (`[fixed]`), macro sets (`[macros] set`, files in `Macros`), app rules (`Apps.ini`, foreground-window
  event hook: a rule lays a lighting profile + macro set over the settings while its program is in front),
  battery history (v1.9.3: `battery-history.csv`, one reading a minute, `[battery] history`, shown on Device › Battery; v1.23 + `battery-events.csv` = start/quit/shutdown/sleep/wake for the charts' gap colours).
  Ports (127.0.0.1 only): 5568 E1.31 in (OpenRGB sync). App ↔ bridge (v1.10): named pipe `ClaymoreIIControl-<SID>` (this user only, `bridge/Bridge.Pipe.cs`,
  bridge pushes `EVENT STATUS|FRAME|FOCUSKEY|PROFILE`; scripts use `tools/bridge-pipe.ps1` `Ask-Bridge`); presets / macro sets = `preset-NN.ini` /
  `macros-NN.ini` + `index.ini` names (`Services/NamedIndex.cs`, `bridge/Bridge.Names.cs`). Requests: `STATUS`, `FRAME`,
  `ONBOARD SYNC | SWITCH n | SHOW 1|0`, `IND ROUND n | SHOW ids | OFF` = indicator-light finder,
  `LEARN ON|GET|OFF` = numpad-key learner, `PAUSE 1|0` = macros off while recording, v1.9.4: `FOCUS …` / `FLASH …` (focus timer F-row + flash), `RELEASE 1|0` (let go for ASUS firmware updates), v1.9.13: `NOTIFY SHOW|REMIND|OFF` (notification light on the logo), `KEYS` = counts for the
  Keyboard check window, v1.9.18: `LAYERS`). `[keyboard] control = app|onboard`: onboard = the bridge hands the lighting to the keyboard's
  stored profiles and draws nothing (Fn + number is then the keyboard's own; in app mode the bridge switches on Fn + n). Onboard slots: `Onboard.ini`
  (written by the app, read by the bridge on Sync). **Profiles (v1.4):** the 6 onboard slots; `Slots\<n>.ini` = name +
  app lighting + macro set; the keyboard's active slot decides, `[profiles] active` is the fallback; the old lighting
  profiles are "looks". Numpad M1–M4 + wheel: built-in codes (verified wired), `[special]` overrides.
  Settings: `%LOCALAPPDATA%\ClaymoreIIControl\ClaymoreIIBridge.ini` (re-read live). Log next to it.
- `app/ClaymoreIIControl/` — WPF .NET 10 app (Fluent theme). **v1.6 rebuild in progress** (see ROADMAP "v1.6
  decisions", DEVELOPER-MAP 5e): pages are UserControls in `Pages/`, shell in `MainWindow.Shell.cs`, themes in
  `Services/ThemeManager.cs`, `--shots <folder>` saves page pictures, `--fitcheck <file> [width]` lists wrapping texts (v1.8: no text may wrap at the
  minimum width 1300) and, v1.9.9, `SCROLL` lines: no page or tab may need scrolling at 1360 x 1000 (user rule). v1.8: map badges (lock = fixed colour, M = macro), Lighting › Keys & groups (`MainWindow.Groups.cs`, moved from Keys in v1.9.5), Device ›
  Overview (`MainWindow.Device.cs`). Old page list (pre-v1.6): Home (live preview), Lighting ("controlled by"
  Claymore II Control / OpenRGB + Add/Remove keyboard in OpenRGB), Ripples, Battery (+ keyboard battery indicator),
  Power (shows the keyboard's settings read back), Onboard memory (`MainWindow.Onboard.cs` + OnboardStore: app is the
  master, 6 slots stored locally, "Sync to keyboard" writes them), Macros (+ macro sets, fixed colour per key),
  Apps & games (`MainWindow.Apps.cs` + `Services/RuleStores.cs`; the same file holds fixed-key painting), Settings
  (close to tray/exit, start with Windows off/now/delay, numpad side). Services: BridgeClient, OpenRGBClient
  (SDK: E1.31 device + 21x7 matrix via settings channel), IniFile, StartupManager (Task Scheduler COM + tray Run entry),
  KeyboardLayout (ISO/ANSI, labels from the Windows layout), ProfileStore (lighting profiles in `Profiles\*.ini`).
  v1.9.1: Settings › More › "Save logs for a bug report…" (`MainWindow.LogExport.cs`, cleans logs — no keys, program
  names hidden) + app log `ClaymoreIIControl.log` (`Services/AppLog.cs`, errors/connection changes only).
  v1.9.4: Focus page (Pomodoro: `MainWindow.Focus.cs`, `Services/FocusTimer.cs`), Sound meter effect (bridge reads only the Windows output
  level meter, never a microphone), Google Drive backup (`MainWindow.Drive.cs`, `Services/DriveBackup.cs`; needs the owner's Google client, `docs/google-drive-setup.md`).
  v1.9.5: Focus sounds (`Services/FocusSounds.cs`, calm sounds made in code) + notification-centre toast with buttons
  (`Services/FocusNotification.cs`, per-user link `claymoreii-control:`), Home board (`MasonryPanel.cs`, drag to move /
  edge to resize), one lighting brightness for every source + ripple / per-key / F-row brightness, app updater
  (`Services/Updater.cs`, `MainWindow.Updates.cs`; public GitHub API, v1.20: no `gh`, streamed download; release needs `SHA256SUMS.txt`).
  v1.9.8: one battery number (`BatteryMath.Shown`, voltage estimate + `Services/BatteryLearn.cs`), tray battery ring,
  Lock me in (`MainWindow.Lock.cs`, `Services/ForegroundWatch.cs`), focus auto-start choices + wait, tray icon starts
  with Windows by default (`StartupManager.TrayDefault`), focus mode = keyboard never sleeps (bridge `FOCUS AWAKE`).
  v1.9.13: Lighting › Notification Light (`MainWindow.Notify.cs`, `Services/NotificationWatcher.cs`: reads only which app sent a
  Windows notification; bridge `[logo]` own look + `NOTIFY`).
  v1.9.16: Settings › Extras (`MainWindow.Extras.cs`: Focus / Lock / Drive / Notify on-off, off = nothing runs, "Turn on"
  cards) + profile pop-up (`ProfileToast.cs`, bridge named event `Local\ClaymoreIIControlProfile`); focus keys wake the
  app through `Local\ClaymoreIIControlFocusKey`; `[performance] still_resend` / `device_watch` (ini, off until desk tests P2/P3).
  v1.9.17: Undo for 10 s (`MainWindow.Undo.cs`, ini snapshot), Home tips (`MainWindow.HomeTips.cs`), tray profiles + Lights off,
  UI words (Preset, Battery lights / Light bars, "stored on keyboard", "Macros and key changes"; old "… look" presets renamed once).
  v1.9.18: new lights as layers (`bridge/Bridge.Layers.cs` + `MainWindow.Layers.cs`): `[evening]` dimming, `[levelbar]` wheel
  level on 1–0, `[mic]` mute light + `mic:toggle` / `media:micmute`, Lighting › More Lights + Layers (bridge `LAYERS` = owner per light),
  "Why is my keyboard dark?" (tray, Layers, Home line while dark; STATUS `idlepause` / `evening` / `lit` / `mic`).
  v1.9.19: `text:` fields {date} {time} {clipboard} + recorded step macros `seq:r<n>|+Key|-Key|w<ms>` (`bridge/Bridge.Macros.cs`,
  `MacroRecorderWindow.cs`: records only in its own window, "Record delays", every step editable, repeat, second press stops).
  v1.11: 12 languages — every UI text in code goes through `L.T("…")` / `L.F($"…")` (`Services/Loc.cs`, English text =
  key), XAML is translated by `L.Apply`; translations `app/…/Lang/<code>.json`; `tools/i18n.py keys|check|scan`,
  `tools/fitcheck.ps1 -Lang en,de,tr,ru`; installer texts `install/Languages.iss` (DEVELOPER-MAP "v1.11").
  v1.16: page columns end on one line
  (`FillStack.cs`), Lighting tabs = Effects · Key Colours · Battery · Keyboard Logo · Extra Lights · Overview (Tags unchanged).
  v1.17: no scaling (user: texts stay one size); a wide window gets 3–4 card columns (`CardColumns.cs`, `MainWindow.Wide.cs`).
  v1.18.1: tray icon drawn for its size (`Services/TrayIconArt.cs`, C II + battery bar), Static colour picker in its card
  (`InlineColorPicker.cs`); run `tools/make-icons.ps1` BEFORE building (the exe embeds app.ico).
  v1.18: never glue a translated label into another text or lower-case it (whole sentence = own key); hold time
  (`[macros] hold_ms`) on Macros › Keys; `CONTRIBUTING.md` + `.github/` issue forms; v1.19+ `.github/workflows/release.yml` (manual CI release build, Google client from repo secrets).
  v1.22: travel mode (`MainWindow.Travel.cs`, `[travel] keys` in a key set), PC load bar (`bridge/Bridge.Load.cs`, `[loadbar]`),
  evening battery reminder (`EveningBatteryCheck`); fitcheck also lists cut-off drop-downs (COMBO lines).
  v1.22 text: `App.xaml.cs` Loaded class handlers set Display + ClearType on every window (no Mica, no SemiBold: use
  Bold); fitcheck measures in Display mode and lists LABEL / CLIP lines; proof pictures only via PrintWindow.
  The app targets `net10.0-windows10.0.19041.0` (Windows SDK pack from nuget.org at build time — user decision).
  Code-only windows: ColorPickerWindow (live preview), FirstRunWindow, InputDialog, IndicatorSetupWindow, LearnKeysWindow, KeyboardCheckWindow. Tray menu + `--tray` start in MainWindow/App.
  Do NOT enable InvariantGlobalization (crashes Fluent controls).
- `install/install-simple.ps1` — per-user install to `%LOCALAPPDATA%\Programs\ClaymoreIIControl` (no admin), for source
  builds and the test machine. Releases: `build.ps1 -Release` → `install/ClaymoreIIControl.iss` (Inno Setup 6.7+
  wizard, self-contained, "for me" no-admin default / "for all users") + portable zip (`Portable.txt` → `.\Data`).
  The app's `--startup now|off|keep|<s>` / `--uninstall` command line is used by the installer.
- `build.ps1` — builds bridge + app into `build/` (no NuGet downloads; framework-dependent app).
- `tools/selftest.ps1` (bridge, over the control port, real keyboard) and `tools/uitest.ps1` (app via UI Automation;
  v1.9.10: own data folder + sandbox bridge + app `--uitest` (`Services/UiTestMode.cs`: windows cloaked, never
  activated, file dialogs via `uitest-file.txt`), so it never touches the user's keyboard, profiles or focus; v2.0.0: runs on a second Windows desktop, `-Here` = on yours).
  README pictures: `tools/readme-shots.ps1` (second desktop, app `--shots`).
  Both: independent groups, a failure doesn't stop the run, `-Only a,b` / `-From x` / `-List`. Selftest ~40 s, uitest
  ~90 s. `tools/measure.ps1` = CPU / memory numbers. UI rules + words for new pages: DEVELOPER-MAP 5q.
- `tools/openrgb-wake-fix.ps1` — optional OpenRGB helper (not part of the app): after wake, rescan OpenRGB + re-apply
  a profile (Gigabyte Fusion 2 chip falls back to rainbow after sleep). `-Install` adds a per-user wake task.
- `docs/openrgb-kingston-fury-report.md` — bug report for OpenRGB (Kingston Fury DDR5 ~10 fps limit), user posts it.

## Keyboard protocol (re-implemented from SignalRGB's public plugin)
HID interface 1, usage page 0xFF00, 65-byte reports `00 C0 81 (0x90-0x0F*n) 00` + 15 x (key, R, G, B), 8 packets.
Numpad side: status query `00 12` reply byte 17 (0x00 left, 0x01 right, 0xFF no numpad — verified); events `03 81 04 00 side` on usage page 0xFFC0.
Battery: `00 12 01` reply byte 6 = %. Same direct protocol as OpenRGB's ASUS Aura keyboard driver.
Battery indicator = logo + light bars at the top-left of the keyboard; their LED ids are still unverified
(`[battery] indicator_leds`, found with the app's "Find the indicator lights" test — see `docs/protocol.md`).
Onboard profiles, battery indicator, power settings: `docs/protocol.md` (OpenRGB + ASUS GearLink code for the Azoth,
verified on the keyboard). Research files (outside the repo): `%USERPROFILE%\ClaymoreResearch` (FINDINGS.md, probe).
Never log key-state reports from the 0xFFC0 interface (the learn window may keep them in memory while open — user decision).

## Test PC facts (user's machine)
Gigabyte B650 GAMING X AX V2 (ARGB header 1 = front fan 12 LEDs, header 2 = rear fan 9 LEDs), 2x Kingston Fury DDR5
(LED 1 at the bottom; front stick = "Fury Slot 2"), ISO keyboard, numpad usually left. OpenRGB 1.1 official MSI
(service in Program Files, config in `service_config`); user's OpenRGB window has Effects + Visual Map plugins,
map "PC" = keyboard → front fan → RAM front (top→bottom) → RAM rear (bottom→top) → rear fan.
On the CABLE the keyboard needs "Allow this device to wake the computer" enabled, otherwise it stays suspended after sleep;
the dongle works without it (AD6, 2026-12-06). Owner's PC: wake off for the dongle + both Logitech receivers (only the
power button / Wake-on-LAN wake the PC), the cable entries keep it on.
