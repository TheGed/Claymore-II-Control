# Claymore Control — developer map

A guide for whoever continues this project (normally Claude Opus; a stronger model reviews once in a while).
Read `CLAUDE.md` (rules), `ROADMAP.md` (goals, decisions) and this file before changing code.

## 1. How the pieces fit

```
OpenRGB (optional) --E1.31 UDP 5568--> ClaymoreBridge.exe --HID--> keyboard
Claymore Control app --UDP 5570 (STATUS / FRAME / ONBOARD / IND)--> bridge
app --writes--> ClaymoreBridge.ini, Onboard.ini, Apps.ini, Profiles\*.ini, Macros\*.ini --re-read every second--> bridge
```

- **The bridge is the product.** It runs all the time, owns the keyboard and renders every frame.
  The app is only a settings editor and preview; closing it changes nothing.
- **Settings travel through the .ini file**, not through the control port. The app debounces writes
  (`Set` → `FlushPending`), the bridge picks them up within a second (`LoadSettings`, by file time).
  The control port is for live things only: status, the preview frame, onboard actions, the indicator test.
- **Two modes, one render path.** `base = effect | static` is standalone; `base = follow` uses the last
  21 × 7 grid OpenRGB sent. Everything else (ripples, battery gauge, indicator bars) is drawn on top in
  `Render()`, so every feature must work in both modes. Test both before calling something done.

## 2. Frame pipeline (bridge, `Render()` then `SendKeys()`)

1. Base colour per light: OpenRGB grid cell, static colour, or `EffectColor(x, y, t)`.
2. Ripples blended over it.
3. Battery gauge (F1–F10 or Esc) overwrites its keys.
4. Fixed key colours (`[fixed]`) overwrite everything: the last layer.
5. `SendKeys`: 108 keys + up to 12 extra LED ids in one 120-slot frame (8 HID packets).

"Lights" = the key table (108 entries, order of `KEY_NAMES`) followed by `BARS` indicator bars. Positions come
from `Positions()`. The same order is used by `FRAME` and the app's preview (`KeyboardLayout.Names`, then
`IndicatorBars`). **If you add a light, change both sides.**

How the effective settings are built (`LoadSettings`, once a second and when the front program changes):
main ini -> if an app rule is active, its lighting profile is parsed over it (`ParseIni` mode 1: lighting keys only)
-> the active macro set replaces `[keys]` (mode 2). Nothing is written back, so leaving the program restores
everything. A signature of file times + active rule decides whether anything needs re-reading.

App rules: `ForegroundChanged` (WinEvent hook, main thread) only records the program name if it has a rule;
the worker applies it after 300 ms. While a rule is active the worker also checks the front window once a second,
because closing a program doesn't always raise an event.

Adding things:
- **A new effect:** a `case` in `EffectColor` (2-D effects) or `EffectColorAt` (1-D), then the app's `EffectBox`
  (XAML), `TrayEffects`, the labels in `UpdateLightingCards`, the names in `DEFAULT_INI`/README, and a line in
  `tools/selftest.ps1`. Decide whether it animates (`effectAnimates` in `Render`).
- **A new setting:** `Settings` field + `ParseIni` + `DEFAULT_INI` in the bridge; a control in the app (most
  controls only need a `Tag="section:key"` and one of the generic handlers); README table.

## 3. Rules that are easy to break

- **Never state hardware facts you haven't seen confirmed.** v1.2 shipped a guess as fact (the battery indicator
  "is the 4 lights above the numpad, LED ids 0/8/16/24") and it was wrong. If something can't be checked without
  the user looking at the keyboard, say "unverified", build a way for the user to check it, and write the result
  into `docs/protocol.md`.
- The user can't always be at the keyboard. Things you *can* check alone: build, `STATUS` / `FRAME` / `IND` over
  UDP 5570 (see `C:\Users\gorke\ClaymoreResearch\probe\udp.ps1`), the bridge log. Things you can't: what the LEDs show.
- C# 5 only in the bridge (in-box `csc.exe`): no `$""`, no `?.`, no `out var`, no expression-bodied members.
- No admin, no extra downloads, no logging of key presses or foreground app names (only rule switches).
- Keep the bridge cheap: no polling loops, no per-frame work that isn't needed. (Known wart: `TimedIo` starts a
  thread per frame; replacing it with one long-lived writer thread is a safe future clean-up.)
- Every setting needs a control in the app and a line in `DEFAULT_INI`.
- `install\install-simple.ps1` stops the bridge **and the app**; restart the app with `--tray` afterwards if it was
  running.

## 4. Testing without the user

- `tools/selftest.ps1`: bridge over the control port (effects, fixed keys, app rules, indicator finder).
- `tools/uitest.ps1`: the app through UI Automation (all pages, effect list, fixed colour in the macro editor,
  saving/removing an app rule). UI Automation toggles a CheckBox without raising `Click`, so new check boxes that
  must be testable (and usable with assistive tools) should use `Checked`/`Unchecked` with a guard flag.
- Both restore `ClaymoreBridge.ini`. The app-rule "switches on" check fails when the PC is locked (nothing can
  come to the front); that is expected.
- Add a check to these scripts for every new feature. They don't replace the user looking at the keyboard.

## 5. State after v1.3 (2026-11-12)

Done and verified without the keyboard (build, install, control port):
- Indicator bars are rendered as lights 108–111 at grid row 0, right of the logo; they follow effects, ripples
  and OpenRGB (cells are part of the 21 × 7 OpenRGB matrix, no OpenRGB change needed).
- `IND ROUND n [found] | IND SHOW ids | IND OFF` and `[battery] indicator_leds` in the bridge.
- App: Battery page → **Find the indicator lights…** (`IndicatorSetupWindow.cs`), preview draws logo + bars.

**Not verified — needs the user at the keyboard:**
1. Confirmed by the user: the indicator follows the lighting with the built-in guess (numpad left, wired).
   Not checked: numpad right, the 2.4 GHz dongle, and whether each bar shows the colour of its own position.
2. Optional: run the test once to learn the exact ids and order; write them into `docs/protocol.md` and make them
   the default (`IND_GUESS`).
3. Open items from v1.1/v1.2 in `ROADMAP.md` (ISO ripple key, tray menu, dark at power-on, real onboard profiles).

v1.3 (M4) is built: fixed key colours, macro sets, Apps & games, four effects, the OpenRGB-idle option. The
decisions were taken as recommended while the user was away (`ROADMAP.md`, "M4 decisions"); if the user disagrees
with one, change it. Still to be looked at by the user: the new effects on the keyboard, painting with the mouse,
a real game switching a rule.

## 6. Next: M5 = v2.0 "Release"

Goal (ROADMAP): someone else can install it from GitHub. Release builds, README with screenshots, licence,
installer polish. Ask the user before deciding: which licence; whether the repo becomes public (the standing rule
is private); self-contained app vs. needing the .NET 10 Desktop Runtime; whether a downloadable release (zip) with
a one-click installer replaces "build it yourself". Don't add features in M5 unless the user asks.

## 7. Release checklist

Build (`.\build.ps1`) → install → check `STATUS` shows the new version → user tests on the keyboard → update
`ROADMAP.md` status + decisions, `README.md`, `CLAUDE.md` → commit, tag `vX.Y`, push to private
`TheGed/ClaymoreControl` (only when the user asks) → hand-off note for the next chat.
