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
| **M3 — Armoury Crate parity** | Onboard profiles, hardware macros, battery-LED mode, verified sleep / power-saving commands. | The main Armoury Crate features work without Armoury Crate. |
| **M4 — More lighting** | New effects; paint per-key colours on the preview. | |
| **M5 — Release** | Private GitHub repo, release builds, README with screenshots, licence. | Someone else can install it from GitHub. |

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

## Open questions (decided when the milestone starts)
- **M1 (decided):** the keyboard joins OpenRGB as a built-in **E1.31 device** (21 x 7 grid, 147 LEDs) that the app
  sets up through OpenRGB's settings channel — vanilla OpenRGB, no plugin, no admin. Our bridge keeps driving the
  keyboard (numpad side, ripples, macros). Native OpenRGB support and an OpenRGB plugin were considered and not chosen.
- **M3:** needs protocol research (capturing what Armoury Crate sends to the keyboard).

## Known limits
- OpenRGB 1.1's Kingston Fury DDR5 driver caps RAM animation at ~10 fps (fixed 10 ms waits per register write);
  see `docs/openrgb-kingston-fury-report.md`. Not part of this app, but affects cross-device effects.
