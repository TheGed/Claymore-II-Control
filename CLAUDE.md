# Claymore Control — project notes for Claude

Lightweight Armoury Crate replacement for the **ASUS ROG Claymore II** (USB 0B05:1934 wired, 0B05:196B dongle).
Read `ROADMAP.md` first (vision, principles, milestones, decisions, testing notes). User-facing docs: `README.md`.

## Working rules (from the user)
- **Release workflow:** when a release/milestone is complete, start a **new chat** for the next version with a full
  handoff (state, decisions, open items), named after the next version (e.g. "Claymore Control v1.2 — M3 …").
  The user sets `/autocompact 400k` in each new chat themselves.
- Ask the user before important decisions; don't decide them alone. Small/low-effort jobs (README edits, research,
  icons) go to cheap subagents (haiku) — always check their work. Be token-efficient.
- Principles (non-negotiable, see ROADMAP): keyboard only (never control other RGB devices), **no admin rights**
  anywhere, vanilla OpenRGB for sync, light on resources, local/private.
- Commit only when the user asks. GitHub repo must be **private** when published.
- Every important setting must be reachable in the app's UI (not only the .ini).

## Layout
- `bridge/ClaymoreBridge.cs` — keyboard driver (C# 5, .NET Framework 4.8, built with in-box `csc.exe`, x64).
  Runs per-user (sign-in task "Claymore Control"), HID writes to the keyboard, built-in effects, key-press ripples,
  macros/remap (low-level keyboard hook), battery gauge, black on sleep/shutdown, wake recovery with I/O time limits.
  Ports (127.0.0.1 only): 5568 E1.31 in (OpenRGB sync), 5570 control for the app (`STATUS`, `FRAME`,
  `ONBOARD SYNC | SWITCH n | SHOW 1|0`). Onboard slots: `Onboard.ini` (written by the app, read by the bridge on Sync).
  Settings: `%LOCALAPPDATA%\ClaymoreControl\ClaymoreBridge.ini` (re-read live). Log next to it.
- `app/ClaymoreControl/` — WPF .NET 10 app (Fluent theme). Pages: Home (live preview), Lighting ("controlled by"
  Claymore Control / OpenRGB + Add/Remove keyboard in OpenRGB), Ripples, Battery (+ keyboard battery indicator),
  Power (shows the keyboard's settings read back), Onboard memory (`MainWindow.Onboard.cs` + OnboardStore: app is the
  master, 6 slots stored locally, "Sync to keyboard" writes them), Macros, Settings
  (close to tray/exit, start with Windows off/now/delay, numpad side). Services: BridgeClient, OpenRGBClient
  (SDK: E1.31 device + 21x7 matrix via settings channel), IniFile, StartupManager (Task Scheduler COM + tray Run entry),
  KeyboardLayout (ISO/ANSI, labels from the Windows layout), ProfileStore (lighting profiles in `Profiles\*.ini`).
  Code-only windows: ColorPickerWindow (live preview), FirstRunWindow, InputDialog. Tray menu + `--tray` start in MainWindow/App.
  Do NOT enable InvariantGlobalization (crashes Fluent controls).
- `install/install-simple.ps1` — per-user install to `%LOCALAPPDATA%\Programs\ClaymoreControl` (no admin).
- `build.ps1` — builds bridge + app into `build/` (no NuGet downloads; framework-dependent app).
- `tools/openrgb-wake-fix.ps1` — optional OpenRGB helper (not part of the app): after wake, rescan OpenRGB + re-apply
  a profile (Gigabyte Fusion 2 chip falls back to rainbow after sleep). `-Install` adds a per-user wake task.
- `docs/openrgb-kingston-fury-report.md` — bug report for OpenRGB (Kingston Fury DDR5 ~10 fps limit), user posts it.

## Keyboard protocol (re-implemented from SignalRGB's public plugin)
HID interface 1, usage page 0xFF00, 65-byte reports `00 C0 81 (0x90-0x0F*n) 00` + 15 x (key, R, G, B), 8 packets.
Numpad side: status query `00 12` reply byte 17 (0x00 = left); events `03 81 04 00 side` on usage page 0xFFC0.
Battery: `00 12 01` reply byte 6 = %. Same direct protocol as OpenRGB's ASUS Aura keyboard driver.
Onboard profiles, battery indicator, power settings: `docs/protocol.md` (OpenRGB + ASUS GearLink code for the Azoth,
verified on the keyboard). Research files (outside the repo): `C:\Users\gorke\ClaymoreResearch` (FINDINGS.md, probe).
Never log key-state reports from the 0xFFC0 interface.

## Test PC facts (user's machine)
Gigabyte B650 GAMING X AX V2 (ARGB header 1 = front fan 12 LEDs, header 2 = rear fan 9 LEDs), 2x Kingston Fury DDR5
(LED 1 at the bottom; front stick = "Fury Slot 2"), ISO keyboard, numpad usually left. OpenRGB 1.1 official MSI
(service in Program Files, config in `service_config`); user's OpenRGB window has Effects + Visual Map plugins,
map "PC" = keyboard → front fan → RAM front (top→bottom) → RAM rear (bottom→top) → rear fan.
Keyboard needs "Allow this device to wake the computer" enabled, otherwise it stays suspended after sleep.
