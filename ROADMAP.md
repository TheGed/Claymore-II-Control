# Claymore Control — Roadmap

## Vision
A lightweight, free Armoury Crate replacement for the **ASUS ROG Claymore II** that works fully on its own
and integrates cleanly with **standard OpenRGB** for people who want their whole PC in sync.

## Principles (non-negotiable)
1. **Keyboard only** — never controls other RGB devices.
2. **No admin rights**, ever — not to install, not to run.
3. **Vanilla OpenRGB** — sync works with the official OpenRGB and its official plugins; no custom builds or hidden setup.
4. **Light on resources** — near-zero CPU; the app uses memory only while it is open.
5. **Private and local** — key presses are used only on this PC; nothing is logged or sent.

## Milestones

| Milestone | Goal | Done when |
|---|---|---|
| **M1 — OpenRGB integration** | The keyboard is a **visible device in OpenRGB**; a clear switch **"controlled by the app" / "controlled by OpenRGB"**; one effect can travel **keyboard → PC → keyboard** using OpenRGB's Visual Map. | A fresh OpenRGB install + one button in the app is enough to see the keyboard in OpenRGB and run a cross-device effect. |
| **M2 — Everyday use** | Lighting profiles, start-with-Windows toggle, tray quick-switch, modern colour picker, ISO/ANSI layout preview, first-run setup. | A new user can install, pick a look, and forget about it. |
| **M3 — Armoury Crate parity (v1.2)** | Protocol research (Armoury Crate packages, latest Claymore II firmware, ASUS drivers — read-only analysis); **onboard memory**: switch onboard profiles, edit them (RGB + macros) and sync with the app; **battery indicator mode** (Armoury Crate's "battery indicator follows the lighting" instead of the percentage gauge); **Fn+F12 mode** (fast charging / USB hub passthrough) switchable in the app (the user's F12 is broken); hardware macros; verified sleep / power-saving commands. | The main Armoury Crate features work without Armoury Crate, including what is stored on the keyboard. |
| **M4 — Per-key & per-app (v1.3)** | **Permanent key colours**: chosen keys keep a fixed colour that nothing overrides (effects, OpenRGB sync, ripples, battery gauge); **per-game / per-app profiles**: lighting + macro sets that switch automatically with the foreground app; paint per-key colours on the preview; new effects. | A game starts and the keyboard switches by itself; marked keys never change colour. |
| **M5 — Release (v2.0)** | Release builds, README with screenshots, licence, installer polish (private GitHub repo already exists: `TheGed/ClaymoreControl`). | Someone else can install it from GitHub. |

## Status
- **v1.0 = M1** done 2026-11-12.
- **v1.1 = M2** built 2026-11-12: lighting profiles (Lighting page + tray; .ini files in `%LOCALAPPDATA%\ClaymoreControl\Profiles`,
  six starter looks), tray quick-switch (profile / effect / controlled by OpenRGB / ripples) with an optional tray icon at
  sign-in (`--tray`, ~18 MB), in-app colour picker with live preview (WinForms ColorDialog removed), ISO/ANSI preview with
  key labels from the Windows keyboard language, first-run setup (re-run from Settings). Start-with-Windows was already in v1.0.

### M2 decisions (2026-11-12)
- A profile holds the lighting only: controlled-by (effect/static/OpenRGB), effect + colours + speed/brightness/beam/reverse,
  static colour, ripple settings. Not macros, power, battery, fps or app settings.
- No profile hotkeys in v1.1 (tray + app only). Tray icon is always shown while the app runs.
- Layout is a setting (`[keyboard] layout = iso|ansi`, default ISO — Windows can't detect the physical layout). On ISO the
  bridge maps scan 0x2B to the `IsoHash` key (next to Enter) for ripples and macros; a macro saved on `Backslash` still works.

- **Fix after v1.1:** "Open OpenRGB" started OpenRGB without the user's profile (empty Effects tab, exit profile "Off"
  on close) and could start duplicate copies. Now: Settings → OpenRGB card (program path auto-detected from the OpenRGB
  sign-in task / Start-menu shortcut / usual folders, or Browse; profile = same as the sign-in task by default); an already
  running OpenRGB window is brought to the front instead.

- **v1.2 = M3** built 2026-11-12: Onboard memory page (6 slots edited in the app, Sync to keyboard, switch active
  profile from the page and the tray, "show onboard lighting" preview), battery indicator mode (Battery page), Power page
  reads the keyboard's sleep / power saving / low-battery level back (commands verified), installer keeps the
  start-with-Windows choice (delay / off), the 4 battery-indicator lights above the numpad follow the lighting.
  Tested by the user on the keyboard (6 onboard profiles synced, preview, indicator). Protocol notes: `docs/protocol.md`.

### M3 decisions (2026-11-12)
- Protocol source: ASUS's own WebHID code for the ROG Azoth (GearLink, same command family) + OpenRGB + read-only probes;
  findings outside the repo in `C:\Users\gorke\ClaymoreResearch\FINDINGS.md`, summary in `docs/protocol.md`.
- **Onboard profiles: the app is the master.** 6 slots are edited and stored locally (`Onboard.ini`); nothing reaches
  the keyboard until the user presses **Sync to keyboard** (like Armoury Crate). One-way: changes made on the keyboard
  or elsewhere never flow back (the keyboard can't report a slot's contents, only the active slot and its effect type).
  Only the keyboard's built-in effects can be stored. Switching the active slot is immediate (app + tray).
- Battery indicator mode (follows lighting / shows battery) is a keyboard setting, applied immediately like power settings.
- Power page reads sleep / power saving / charging / low-battery level back from the keyboard (commands verified).
- **Fn+F12 (fast charging / USB passthrough): skipped** — ASUS documents it only as a keyboard shortcut; no command found.
- Hardware key remap (`51 20`) and hardware macro sequences: not in v1.2 (untested / no command found).

## Requested goals (added 2026-11-12)
- **Wake from sleep:** the keyboard must come back reliably after the PC resumes, also when "black on sleep" is
  turned off in the app. *(done: the bridge reopens the keyboard and re-sends the lighting on resume — tested with
  a simulated resume message; a real sleep/wake test is still to do)*
- **Startup timing:** a setting for when Claymore Control starts after sign-in. *(done: Settings → Off / right after
  sign-in / after 5–60 s, via a per-user sign-in task, no admin; installer uses the same task)*
- **Every important setting in the app:** no setting should require editing the settings file. *(done for current
  settings: added numpad side, effect smoothness (fps) and Visor beam width; keep this rule for new settings)*

- **Keyboard after sleep with "wake the computer" disabled** *(future)*: Windows leaves the keyboard suspended
  after waking (dead until replugged; confirmed: enabling wake fixes it). Find a way to make the keyboard reconnect
  by itself — e.g. a USB re-enumeration/reset of the Claymore after resume — and offer it as an **option in the UI**.
  Research first whether this is possible without admin rights (principle 2); if it needs admin, present the
  trade-off. Meanwhile the bridge no longer freezes when the keyboard stays suspended.

## Notes from testing
- OpenRGB's window must start after the OpenRGB service has finished detecting devices (a few seconds after boot),
  otherwise a Visual Map layout can load without the keyboard. On the test PC the OpenRGB sign-in task waits 15 s.
- Settings sent to OpenRGB must be saved and read back (fixed: a removed-then-added keyboard was only in memory).

## Requested goals (added 2026-11-12, after v1.1) — placed in M3/M4 above
- Permanent key RGB that nothing overrides → M4.
- RGB and macro profiles by game/app → M4.
- Onboard memory: switch + edit (macros and RGB) + sync with the keyboard's memory → M3.
- Armoury Crate's battery indicator that follows the RGB setup (not the percentage) → M3.
- Fn+F12 fast-charging / USB-hub mode from the app (the user's F12 key is broken) → M3.
- Examine the latest firmware / drivers freely to find these commands → M3 research.

## Open questions (decided when the milestone starts)
- **M1 (decided):** the keyboard joins OpenRGB as a built-in **E1.31 device** (21 x 7 grid, 147 LEDs) that the app
  sets up through OpenRGB's settings channel — vanilla OpenRGB, no plugin, no admin. Our bridge keeps driving the
  keyboard (numpad side, ripples, macros). Native OpenRGB support and an OpenRGB plugin were considered and not chosen.
- **M3:** needs protocol research (what Armoury Crate sends to the keyboard; onboard memory layout; battery-indicator and
  Fn+F12 mode commands). Allowed: reading/decompiling Armoury Crate packages, firmware images and drivers, OpenRGB/SignalRGB
  sources. Not allowed: anything that needs admin rights on the user's PC (e.g. installing a USB capture driver) without asking
  the user first, and never as part of the app. Firmware is only examined, never flashed, unless the user decides otherwise.
- **M4:** per-app profiles mean macros become part of a profile set (v1.1 decision kept profiles lighting-only) — decide the
  model at M4 start. Foreground-app detection must stay light (event hook, no polling-heavy loop) and local.

## Known limits
- OpenRGB 1.1's Kingston Fury DDR5 driver caps RAM animation at ~10 fps (fixed 10 ms waits per register write);
  see `docs/openrgb-kingston-fury-report.md`. Not part of this app, but affects cross-device effects.
