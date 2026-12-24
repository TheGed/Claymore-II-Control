# Reference

The details behind [the README](../README.md): settings files, key names and macro syntax, why the app works the way it does, how it works inside, and how to use your own logo on the keyboard map.

- [Settings files, key names, macro syntax](#reference-1)
- [Why it works this way](#why-it-works-this-way)
- [How it works](#how-it-works)
- [The logo on the keyboard map](#the-logo-on-the-keyboard-map)

## Reference

All settings live in `%LOCALAPPDATA%\ClaymoreIIControl` (portable: `Data`). The app writes these files and the
background helper picks up changes within a second. You can edit them by hand, but every setting is also in the app.
In the files, a preset is still called a "look" and a per-key colour a "fixed" key.

| File | Holds |
|---|---|
| `ClaymoreIIBridge.ini` | PC-wide settings: who runs the keyboard, layout, numpad side, power, macros (`[keys]`), numpad key codes |
| `Profiles\<preset>.ini` | One preset: lighting, ripples, per-key colours, lock-key lights |
| `Slots\1.ini` … `6.ini` | The six profiles: name, preset, key set, wheel mode, battery lights (6 = Default) |
| `Games\<program>.ini` | An app rule's own profile (same format as a profile in `Slots`) |
| `Macros\<set>.ini` | Key sets other than Default |
| `Apps.ini`, `Groups.ini`, `Onboard.ini` | App rules, your key groups, the lighting stored on the keyboard |
| `battery-history.csv` | One battery reading a minute (time, level, charging, voltage, cable/dongle, average light, lighting updates sent), kept 90 days |
| `battery-events.csv` | v1.23: when the background helper started / quit and the PC shut down / slept / woke (time, event), kept 90 days; the battery charts colour their gaps with it |
| `focus-log.csv` | One line per focus session (Focus page); stays on this PC |
| `app.json` | The window's own settings: theme, keyboard style, Home cards, reminders |

<details>
<summary><b>Settings by section</b></summary>

| Section | Key | Meaning |
|---|---|---|
| `[keyboard]` | `control` | `app` (Claymore II Control draws the lighting) or `onboard` (the keyboard's stored profiles) |
| | `base` | Lighting mode: `effect`, `static`, `follow` (OpenRGB colours) or `off` (dark, layers on top still light) |
| | `base_color` | Colour for `static`, hex RRGGBB |
| | `numpad` | `auto`, `left` or `right` |
| | `layout` | `iso` (default) or `ansi` |
| | `follow_idle` | `hold` (keep the last OpenRGB colours) or `effect` |
| | `fixed_brightness` | Brightness of the per-key colours, 0–100 |
| `[effect]` | `name` | `breathing`, `cycle`, `rainbow`, `wave`, `visor`, `spot`, `gradient`, `aurora`, `fire`, `starry`, `rain`, `heatmap`, `audio` (sound meter), `eq`, `bass` |
| | `colors` | 1–6 colours, hex RRGGBB, comma-separated (`color1`, `color2` are written too) |
| | `background` | Background colour for visor, spotlight, starry night |
| | `all_colours` | `true`: rainbow / colour cycle use every colour; `false`: only yours |
| | `speed` / `brightness` / `fps` | 0.1–5 / 0–100 (every lighting source) / 10–60 |
| | `reverse`, `beam_width` | Direction; Visor beam half-width 0.03–0.6 |
| `[ripple]` | `mode` | `auto` (contrasts with the lighting), `color` or `off` |
| | `color`, `speed`, `width`, `life`, `strength`, `brightness` | Colour, keys per second, width in keys, seconds, 0–1, 0–100 |
| `[fixed]` | `<key> = RRGGBB` | Per-key colour (in the preset). Also `LogoLeft`, `LogoRight`, `Bar1`–`Bar4` |
| `[locks]` | `on`, `color` | Lock-key lights (in the preset) |
| `[battery]` | `gauge`, `low` | `off`, `low` (Esc pulses red below `low` %) or `always` (F1–F10) |
| | `indicator` | Keyboard's indicator bars: `battery`, `lighting`, `lighting_levels` (lighting colours, lit bars = charge), `levels` (4 bars in your colours) or `off`; per profile (like all `[battery]` light keys) |
| | `indicator_on` | The profile's choice that the Home quick switch brings back |
| | `bar_colors` | Colours for 4, 3, 2 and 1 bars, comma-separated |
| | `bar_steps` | % above which 4, 3 and 2 bars light (default `75,50,25`) |
| | `indicator_leds` | `auto` (22, 30, 38, 46) or the LED ids of the four bars |
| | `history` | `true` / `false`: record `battery-history.csv` (and `battery-events.csv`) |
| `[power]` | `black_on_sleep`, `black_on_shutdown`, `pause_locked` | `true` / `false` |
| | `keyboard_sleep` | Wireless: lights off after `default` (3), `1`, `2`, `3`, `5`, `10` minutes or `never` |
| | `cable_sleep` | Plugged in: lights off after `1`–`240` minutes or `never` |
| | `power_saving` | `default`, `off`, `leds_off` or `dim` |
| `[dongle]` | `dim`, `level` | `true` / `false`: dim every profile while the keyboard runs on the dongle; to this % (5–100, default 50) |
| `[macros]` | `enabled`, `set` | Macros on/off; the profile's key set |
| `[keys]` | `<key> = <action>` | A key's job (see below) |
| `[profiles]` | `active` | The profile used while the keyboard hasn't reported its own yet |
| `[profile]` | `name`, `look` | In `Slots\<n>.ini`: the profile's name and preset |
| `[wheel]` | `mode` | `volume`, `scroll`, `hscroll`, `zoom`, `brightness` or `macros` |
| | `cycle`, `hold` | Modes the next-mode key steps through; the mode while the hold key is held |
| | `cycle_key`, `hold_key`, `hint` | Keys for those jobs (M3 / M4 by default, or `none`); `1` = show a note near the mouse |
| `[special]` | `M1`–`M4`, `WheelUp`, `WheelDown` | Only if your keyboard sends other codes: `hid:<hex>` or `vk:<hex>` |

</details>

<details>
<summary><b>Key names</b></summary>

`LogoLeft, LogoRight, Esc, F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12, PrintScreen, ScrollLock, Pause, Backtick, 1, 2, 3, 4, 5, 6, 7, 8, 9, 0, Minus, Equals, Backspace, Insert, Home, PageUp, NumLock, NumDivide, NumMultiply, NumMinus, Tab, Q, W, E, R, T, Y, U, I, O, P, LeftBracket, RightBracket, Backslash, Delete, End, PageDown, Num7, Num8, Num9, NumPlus, CapsLock, A, S, D, F, G, H, J, K, L, Semicolon, Quote, IsoHash, Enter, Num4, Num5, Num6, LeftShift, IsoBackslash, Z, X, C, V, B, N, M, Comma, Period, Slash, RightShift, Up, Num1, Num2, Num3, NumEnter, LeftCtrl, LeftWin, LeftAlt, Space, RightAlt, Fn, Menu, RightCtrl, Left, Down, Right, Num0, NumDecimal`,
plus `M1`–`M4`, `WheelUp`, `WheelDown`, and the battery bars `Bar1` (bottom) to `Bar4` (top).

On ISO keyboards the key next to Enter (scan code 0x2B) is `IsoHash`.

</details>

<details>
<summary><b>Macro syntax</b></summary>

```ini
[keys]
CapsLock = key:Ctrl          ; a single key is a true remap, holding works
Esc = key:Ctrl+Shift+Esc     ; a key combination
F2 = text:hello              ; types text
F6 = text:Seen {date} {time}  ; fields: {date} {time} {clipboard} {space}, filled in when it types
F7 = seq:r1|+Ctrl|+C|w50|-C|-Ctrl   ; recorded steps: +key down, -key up, w = wait in ms; r<n> = plays n times, r0 = until pressed again
F3 = run:notepad.exe         ; starts a program or opens a URL
F4 = media:playpause         ; playpause, next, prev, stop, mute, volup, voldown
F5 = disabled                ; turns the key off
M1 = own                     ; M1-M4 only: keep the keyboard's own media function
M2 = none                    ; M1-M4 only: do nothing (the same as no entry)
```

</details>

## Why it works this way

Some choices look odd until you know what the keyboard can and can't do. In short:

- **Sleep.** The keyboard's own sleep timer only knows 1, 2, 3, 5 and 10 minutes (or never). So the app keeps
  its own timer: after the time you pick without any input, it sends one
  all-black frame and stops writing; the keyboard (set to its shortest time) really goes to sleep one minute later.
  On the dongle a sleeping keyboard wakes only with a key press - moving the mouse brings the lighting back on the
  PC's side, but the keyboard stays asleep until you press a key. On the USB cable the keyboard never sleeps; the
  lights just stay off until you use the PC again.
- **Focus mode keeps the keyboard awake.** The F-row is your timer, so while focus mode is on neither our timer nor the
  keyboard's own timer puts it to sleep. It goes back to normal when focus mode is off.
- **The battery number is the keyboard's own.** Everywhere in the app (tray, Home, Device) you see the percentage the
  keyboard reports. Device › Battery also shows an **app estimate from your usage**: it reads the battery voltage and
  learns how long your battery stays at each voltage, so it can say how much time is left. Low-battery warnings come
  once at about 20 % and once at 5 %.
- **No admin rights.** Everything is installed and started for your Windows account only (a sign-in task and a startup
  entry), so the app never asks for administrator rights and can't change anything outside your account.
- **Keyboard only.** The app never controls other RGB devices. To light the whole PC together, use OpenRGB, unmodified:
  the keyboard then takes its colours from OpenRGB.
- **Macros live in the app, not in the keyboard.** The app's macros run on the PC, so they can type text, open programs
  and follow the program in front. The keyboard can also keep macros in its own memory (made elsewhere); a key with
  both runs both. Fn + Esc resets the keyboard and clears its own macros (see Macros › "A key presses twice?").
- **Panic key.** If a key change ever gets in your way (say Enter was remapped), hold **Pause** for 3 seconds: macros
  and key assignments turn off at once; hold it again (or use the switch on Macros & Wheel) to turn them back on.
  Keys stored in the keyboard itself are not touched.
- **Private.** Nothing leaves your PC: settings, logs, the battery history and the focus log are local files. The
  only optional exceptions are a backup you start yourself to your own Google Drive and the update check (off until
  you turn it on).

## How it works

Two programs:

- **The background helper** (`ClaymoreIIBridge.exe`, C# on the .NET Framework built into Windows) runs for your
  account. It draws every frame (effect or OpenRGB colours, then ripples, battery lights, per-key colours and lock-key
  lights on top), runs the macros through a low-level keyboard hook, watches the front window for app rules, records
  the battery readings, and sends each frame to the keyboard over HID.
- **The app** (`ClaymoreIIControl.exe`, WPF on .NET 10) is only the settings window and the tray icon. It talks to the
  background helper over a named pipe (no network port) and edits the settings files.

**Keyboard protocol**, re-implemented from public sources (see Credits): HID interface 1, usage page `0xFF00`. A frame
is 8 packets of 65-byte reports, `00 C0 81 (0x90 - 0x0F*n) 00` followed by 15 × (key, R, G, B). The battery query
`00 12 01` returns the charge in byte 6; the status query `0x12` returns the numpad side in byte 17; numpad
attach/detach events arrive as `03 81 04 00 side` on usage page `0xFFC0`. Onboard profiles, the battery indicator,
the power settings and the firmware versions are in [`docs/protocol.md`](protocol.md).

**Local connections:** 5568 = E1.31 colours from OpenRGB (127.0.0.1 only, open only while OpenRGB sync is on). The app talks to the bridge
through a named pipe that only your own Windows account can open (no network port).

For developers: [`docs/ARCHITECTURE.md`](ARCHITECTURE.md) explains how the code fits together, and
`tools\uitest.ps1` tests the app with a simulated keyboard and its own settings folder (it never touches yours);
`tools\selftest.ps1` drives the real keyboard through the running bridge and puts your settings back afterwards.

## The logo on the keyboard map

The keyboard has a lit logo at the top left. The app's map draws it with **its own design**, "C II": the C (in the keycap
font, Chakra Petch) lights with the left logo light, the slanted II with the right one. The app does not ship the ASUS ROG logo, which is an ASUS trademark.

If you'd rather see the official logo (or any other), you can add it yourself:

1. Get the logo as an SVG or PNG file, for example from ASUS's own press material.
2. Save it as `logo.svg` or `logo.png` in the settings folder, `%LOCALAPPDATA%\ClaymoreIIControl` (Settings ›
   Appearance › **Open settings folder**).
3. Restart the app. Settings › Appearance then says "Logo on the map: your own logo.svg" (or .png).

What the app accepts:

| | `logo.svg` | `logo.png` |
|---|---|---|
| What is drawn | every path (`<path d="…">`) in the file | every pixel that isn't transparent |
| Ignored | other shapes (`rect`, `circle`, text), transforms, colours, gradients | the pixels' colours (only their transparency counts) |
| Background | none needed | **must be transparent**, or the whole box lights up |
| Size | any shape size (it is scaled); the file up to **1 MB** | about **2:1**, for example **400 x 200 px**; up to **1 MB**; larger than 1024 px is read at 1024 px on its longer side |

- The logo is fitted into a 2:1 box (about 46 x 23 points on the map), keeping its own proportions.
- It is painted in the colours its two lights really show: for your own file, the left half of the box is the left
  light and the right half the right light.
- If both files are there, `logo.svg` is used. If it can't be read (or is over 1 MB), `logo.png` is tried, then the app's
  own logo is shown. Delete the file to get the app's own logo back.
- Simple, flat logos work best: an SVG made of plain paths, or a white shape on a transparent PNG.
- The file stays on your PC and is not part of a backup.
