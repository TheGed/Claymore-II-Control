# Claymore II Control

A small, free replacement for Armoury Crate for the **ASUS ROG Claymore II** keyboard. It handles lighting, macros,
profiles, battery and power, and the detachable numpad. It runs on its own and, if you like, syncs with
[OpenRGB](https://openrgb.org) so the keyboard joins the rest of your PC's lighting.

![Home: the live keyboard map and what the keyboard is doing right now](docs/screenshots/home.png)

- **Keyboard only.** It never touches your other RGB devices.
- **No administrator rights.** Installing, running and every setting are per-user.
- **Light.** The background driver uses about 30 MB of RAM and next to no CPU. The window is only needed to change
  settings.
- **Private.** Key presses are used only on this PC, for ripples and macros. Nothing is logged or sent anywhere.

Version 1.9.

> Unofficial. Not affiliated with ASUS or the OpenRGB project.

## Contents

- [Install](#install)
- [A tour of the app](#a-tour-of-the-app)
- [Using it with OpenRGB](#using-it-with-openrgb)
- [Start with Windows](#start-with-windows)
- [Reference: settings files, key names, macro syntax](#reference)
- [How it works](#how-it-works)
- [Reporting a problem](#reporting-a-problem)
- [Known limits](#known-limits) · [Contributors and credits](#contributors) · [License](#license)

## Install

You need Windows 10 or 11 (x64). Nothing else: the installer and the portable zip bring their own .NET.

**Installer: `ClaymoreIIControl-1.9-Setup.exe`** (recommended)

1. Choose **Install for me only** (the default: no admin rights, goes to `%LOCALAPPDATA%\Programs\ClaymoreIIControl`) or
   **for all users** (Program Files; Windows asks for admin once). You can change the folder.
2. Choose when the keyboard lighting starts with Windows: right after sign-in, 30 seconds later, or not at all. Add a
   desktop shortcut if you like.
3. The last page has a short note on OpenRGB (optional) and on the keyboard's wake setting, and opens the app.

To update, run the newer Setup.exe. Your settings and your Start-with-Windows choice stay as they are.
To uninstall, use **Windows Settings › Apps › Installed apps › Claymore II Control**. It asks whether to delete your
settings too (by default it keeps them).

**Portable: `ClaymoreIIControl-1.9-Portable.zip`** (nothing installed)

Unzip it anywhere and run `ClaymoreIIControl.exe`. Everything is kept in the `Data` folder next to it, so you can move
or copy the folder. **Settings › Start with Windows** adds a sign-in task that points at that folder. Turn it off
before you delete the folder.

**From source** (needs the .NET 10 SDK)

```powershell
.\build.ps1
powershell -ExecutionPolicy Bypass -File install\install-simple.ps1     # per-user; -Uninstall removes it
```

`.\build.ps1 -Release` builds the installer and the portable zip into `.\release`. It needs
[Inno Setup](https://jrsoftware.org/isinfo.php) 6.7+, which installs per-user with
`winget install JRSoftware.InnoSetup --scope user`. The bridge is compiled with the `csc.exe` that ships with
Windows (.NET Framework 4.8).

> **Tip:** in Device Manager, open the keyboard's entry and turn on **Allow this device to wake the computer**.
> Without it, Windows can leave the keyboard asleep after the PC wakes up, until you replug it.

## A tour of the app

The app has seven pages. Every page shows the same **keyboard map** with the live lighting, so you always see what the
keyboard shows. The buttons at the top right (**1 … 5, Default**) switch the keyboard's active profile.

### The keyboard map

- **Click a key** to change it right there. On Lighting, a small popup offers colour swatches, your recent colours,
  key groups (WASD, arrows, numpad, F keys, …, plus groups you save yourself) and **Follow lighting**, which gives the
  key back to the effect. On Home and Profiles, the popup first asks whether you want to change the colour or the
  macro. **Ctrl-click** or drag to pick several keys at once.
- **Badges** at the bottom corners of a key show what is set, in every key skin and theme:
  - a **lock badge** in the key's own colour (bottom-left) = the key has a **fixed colour**;
  - an **M badge** (bottom-right) = the key has a **macro or remap**. M1–M4 show it too.
- The **ROG logo** and the four **battery bars** next to it are lights of their own. Click them to colour them.
- **M1–M4** and the **numpad wheel** sit above the numpad, as on the keyboard. The wheel shows its current mode.
- The map follows your layout (ISO or ANSI) and your Windows keyboard language for the key labels, and it moves the
  numpad to the side where it is attached.

![Lighting › Fixed keys: lock badges in each key's colour, M badges on keys with a macro](docs/screenshots/lighting-fixed-keys.png)

### Home

What the keyboard is doing right now: the active profile, connection, numpad side, battery and lighting. Here you also
choose **who runs the keyboard**:

- **Claymore II Control** (default): the app draws the lighting (effects, ripples, OpenRGB sync, fixed keys).
  Fn + 1…5 / Default switch the app's profiles.
- **Onboard memory**: the keyboard shows only the lighting stored on it, and Fn + 1…5 / Default switch its stored
  profiles. Macros keep working.

**Edit Home** lets you arrange the cards: make each one small, medium or large, move or remove it, add cards back,
choose which quick switches you see, or reset to the standard layout.

### Profiles

![Profiles: each profile picks a look, a macro set and a wheel mode](docs/screenshots/profiles.png)

The keyboard has six profiles: 1–5 and **Default** (the name printed on the keyboard). Claymore II Control uses those
same six. Each profile has a name and picks:

- a **look**: all of its lighting (see Lighting);
- a **macro set** (see Keys & macros);
- a **wheel mode** for the numpad wheel.

Switch profiles in the app, from the tray menu or with Fn + 1…5 / Default on the keyboard. The app follows the
keyboard within a few seconds.

**Stored on keyboard** edits what each profile shows when Claymore II Control isn't running: before sign-in, in the
BIOS or on another PC. It offers the keyboard's built-in effects (static, breathing, colour cycle, reactive, wave,
ripple, starry night, current, rain drop) with their colours, speed, brightness and direction. **Sync to keyboard**
writes them into the keyboard's memory. The keyboard can't report what it has stored, so changes go one way, from the
app to the keyboard. **Closest to its look** picks the nearest effect the keyboard can store for that profile's look
and leaves a note on the slot when the look itself can't be stored (for example a gradient).

### Lighting

![Lighting › Looks: a look holds all lighting and can be shared by several profiles](docs/screenshots/lighting.png)

A **look** holds all the lighting: where it comes from, effect, colours, ripples, fixed keys, lock-key lights and
(optionally) battery lights. Profiles name their look, so several profiles can share one. Editing a look changes
every profile that uses it. Make new looks with **New…** or **Duplicate…**.

- **Lighting comes from:** an **effect**, **one colour**, or **OpenRGB** (sync with your PC). Ripples, macros and the
  battery gauge work with all three.
- **Effects:** static, breathing, colour cycle, rainbow wave, two-colour wave, Visor (a beam sweeping over a
  background), Gradient (a still blend of two colours, no CPU), Aurora (slow soft bands), Fire (flames rising from the
  bottom row) and Typing heatmap (keys you use often glow warmer; the counts stay in memory only while the effect runs
  and are never saved). Each has colours, speed, brightness, smoothness and direction.
- **Ripples:** a ring spreads from every key you press, in one colour or the opposite colour of the lighting.
- **Lock-key lights:** Caps, Num and Scroll Lock light up in a colour of your choice while they are on.
- **Fixed keys:** keys that keep their colour whatever happens: effects, OpenRGB sync, ripples and the battery gauge
  never change them. Paint them by clicking or dragging over the map, or use the key popup. **Eraser** and **Clear all**
  give keys back to the lighting. Fixed keys belong to the look, so each look has its own.
- **Battery lights:** the battery level on the keys (Esc pulses red when low, or F1–F10 always show the level), and
  the keyboard's own **battery indicator** (the four bars next to the logo) can show the level in your colours or
  follow the lighting. What the four bars show is chosen per profile (also on Profiles › Edit the active profile);
  the gauge and colours are PC-wide, and a look can tick **This look has its own battery lights**.

The **colour picker** has a colour square, hue bar, hex field, presets and recent colours. The keyboard shows the
colour live while you pick, and Cancel puts the old one back.

### Keys & macros

![Keys & macros: the macro editor under the map](docs/screenshots/keys.png)

Give any key, M1–M4 included, a new job:

- **remap** it to another key (holding works like the real key),
- send a **key combination**, type **text**, **run** a program or open a URL,
- send a **media key**, or **turn the key off**.

**Record** captures a key combination as you press it (Esc cancels); **Pick a key…** lists every key, including
F13–F24 and the media keys. **Fixed colour for this key** marks a macro key in the same step.

M1–M4 do nothing unless you give them a job. One of the choices is **Keyboard's own**, which keeps their media
function (previous track, next track, play/pause, mute).

- **Groups:** every key group as a chip (WASD, arrows, F-keys, numbers, letters, numpad, modifiers, battery bars, all
  keys, and your own). Pick one and its keys light up on the map; click keys on the map to add or take them away. Then
  colour them all at once, give them back to the lighting, or save the pick as a group of your own (rename and delete
  work for your groups).
- **Macro sets:** named groups of key jobs. Each profile uses one, and profiles can share a set. **New**,
  **Duplicate** (a copy to change, e.g. for a second game), **Rename** (profiles and app rules follow) and **Delete**.
  **Macros and remaps enabled** switches them all off at once.
- **Wheel:** per profile, the numpad wheel does Volume (the keyboard's own), Scroll, Sideways scroll, Zoom, Screen
  brightness (the monitor under the mouse, over DDC/CI; not tested yet) or your own up/down macros. A next-mode key or
  a hold key can switch modes on the fly.

![Keys & macros › Groups: pick a group, its keys light up on the map](docs/screenshots/keys-groups.png)

### Apps & games

![Apps & games: profiles that switch with the program in front](docs/screenshots/apps.png)

Rules that switch to another profile while a game or program is in front, and back when you leave it. Pick a running
program, type its file name (for example `game.exe`) or browse for it. Only the listed programs are watched. Windows
tells the app when the front window changes, so there is no constant checking and nothing is logged.

A rule can use one of the six profiles or **its own profile**: a copy of the current profile with its own look, macro
set and wheel mode, edited right in the rule. Own profiles live in the app only; the keyboard's stored profiles don't
change.

### Device

![Device › Overview: battery, how it is shown on the keyboard, and power](docs/screenshots/device.png)

- **Overview:** the charge as the keyboard reports it, and how the battery is shown: the ROG logo and the four bars
  drawn as on the keyboard with their live colours, and what the keys show. Next to it, power: turn the lights black when the PC sleeps, shuts down, or while nobody is looking (PC locked or screen
  off), and the keyboard's own sleep timer and power saving (wireless), which are stored in the keyboard itself.
- **Battery:** the level, the battery voltage and an estimate from it, how fast it drops and the time left; a
  reminder to unplug the cable at 80 %, 90 % or full (or off) and to plug it in at 20 %; a voltage chart for 24 hours,
  7 or 30 days and a list of charges. The background service records one reading a minute (switch it off on the tab;
  kept 90 days, no key data). The voltage meaning is not yet checked with a meter, so estimates are rough.
  Overview also shows the **firmware** of the keyboard, the dongle and the numpad.
- **Layout & checks:** numpad side (automatic, left or right), ISO or ANSI, key labels. **Keyboard check…** shows live
  whether Fn + 1…5 / Default, M1–M4 and the wheel are recognised. With the numpad removed, the map shows the main
  keys only.

### Settings

![Settings › Appearance: window skins and keyboard skins over the live map](docs/screenshots/settings.png)

- Two tabs: **General** (startup, closing, OpenRGB, backup, logs) and **Appearance**. The brush button on every map
  opens Appearance.
- **Appearance:** seven **window skins** (Windows, which follows dark/light mode and your accent colour; Graphite,
  Midnight, Ember, Aurora, Paper, Mono) and five **keyboard skins** for the map (Glow, Real, Fill, Outline, Minimal),
  shown on your real map with its live lighting. Also the accent colour, page list (side or top) and tab style.
- **Closing the window:** exit the app (the lighting keeps running) or minimise to the tray. The tray menu switches
  profile, effect and onboard profile, turns OpenRGB sync and ripples on or off, and opens the window.
- **Start keyboard lighting with Windows:** see [Start with Windows](#start-with-windows).
- **OpenRGB:** which OpenRGB.exe to use and which profile it starts with (see below).
- **Backup:** one zip with everything (looks, profiles, macro sets, app rules, settings). **Restore** asks which
  parts to take and saves an automatic backup of your current settings first.
- **Save logs for a bug report…:** one zip to attach to an issue, see [Reporting a problem](#reporting-a-problem).
- **Run first-time setup** again: layout, numpad side, start with Windows, tray icon, starting look.

## Using it with OpenRGB

OpenRGB is optional. With it, one effect can travel across the keyboard and the rest of your PC (fans, RAM,
motherboard). OpenRGB 1.1 has no Claymore II driver, so the keyboard joins OpenRGB as an **E1.31 device** (a standard
lighting protocol; here it never leaves your PC) and Claymore II Control passes the colours on to the keyboard.

1. **Install OpenRGB 1.1** from [openrgb.org](https://openrgb.org). The official installer asks for admin once; that
   prompt belongs to OpenRGB's installer, not to this project. The portable zip needs none.
2. **Lighting › OpenRGB › Add keyboard to OpenRGB.** This adds the device (21 x 7 grid, 147 LEDs) through OpenRGB's
   local SDK server, which the official OpenRGB service runs. **Remove from OpenRGB** undoes it.
   By hand: OpenRGB **Settings › E1.31 Devices**, IP `127.0.0.1`, LEDs `147`, start universe `1`, start channel `1`,
   universe size `512`, optionally a 21 x 7 matrix, row-major.
3. **Lighting comes from › OpenRGB.** Optionally, put the keyboard into an OpenRGB **Visual Map** layout (an official
   plugin) with your other devices.

**When OpenRGB isn't sending**, the keyboard keeps the last colours (dark after a restart) or shows your effect.

**Settings › OpenRGB:** the app finds OpenRGB.exe by itself (from your OpenRGB sign-in task, the Start menu or the
usual folders); **Browse…** picks it yourself. **Start with profile** loads the same profile as your OpenRGB sign-in
task, so **Open OpenRGB** never opens an empty Effects tab. If OpenRGB is already running, even hidden in the tray, it
is brought to the front instead of starting twice.

Don't run Armoury Crate or SignalRGB at the same time: they fight over the keyboard.

## Start with Windows

The keyboard driver (`ClaymoreIIBridge.exe`, the small background program that drives the keyboard) starts at
sign-in through a per-user scheduled task named **Claymore II Control**. That needs no admin rights and avoids
Windows' startup list, which can delay programs by up to a minute. In **Settings › Start keyboard lighting with
Windows**, choose **Off**, **Right after I sign in**, or **After a delay** of 5–60 seconds.

**Also put the Claymore II Control icon in the tray at sign-in** starts the app hidden in the tray (about 18 MB of RAM).

The bridge also handles sleep: the keyboard goes black when the PC sleeps or shuts down (if you want), and the bridge
reopens it and re-sends the lighting when the PC wakes up.

## Reference

All settings live in `%LOCALAPPDATA%\ClaymoreIIControl` (portable: `Data`). The app writes these files and the bridge
picks up changes within a second. You can edit them by hand, but every setting is also in the app.

| File | Holds |
|---|---|
| `ClaymoreIIBridge.ini` | PC-wide settings: who runs the keyboard, layout, numpad side, power, battery lights, macros (`[keys]`), numpad key codes |
| `Profiles\<look>.ini` | One look: lighting, ripples, fixed keys, lock-key lights, optionally its own battery lights |
| `Slots\1.ini` … `6.ini` | The six profiles: name, look, macro set, wheel mode, battery bars (6 = Default) |
| `battery-history.csv` | One battery reading a minute (time, level, charging, voltage, cable/dongle), kept 90 days |
| `Games\<program>.ini` | An app rule's own profile (same format as a profile in `Slots`) |
| `Macros\<set>.ini` | Macro sets other than Default |
| `Apps.ini`, `Groups.ini`, `Onboard.ini` | App rules, your key groups, the lighting stored on the keyboard |

<details>
<summary><b>Settings by section</b></summary>

| Section | Key | Meaning |
|---|---|---|
| `[keyboard]` | `control` | `app` (Claymore II Control draws the lighting) or `onboard` (the keyboard's stored profiles) |
| | `base` | Look: `effect`, `static` or `follow` (OpenRGB colours) |
| | `base_color` | Colour for `static`, hex RRGGBB |
| | `numpad` | `auto`, `left` or `right` |
| | `layout` | `iso` (default) or `ansi` |
| | `follow_idle` | `hold` (keep the last OpenRGB colours) or `effect` |
| `[effect]` | `name` | `static`, `breathing`, `cycle`, `rainbow`, `wave`, `visor`, `gradient`, `aurora`, `fire`, `heatmap` |
| | `color1`, `color2` | Hex RRGGBB |
| | `speed` / `brightness` / `fps` | 0.1–5 / 0–100 / 10–60 |
| | `reverse`, `beam_width` | Direction; Visor beam half-width 0.03–0.6 |
| `[ripple]` | `mode` | `auto` (opposite colour of the lighting), `color` or `off` |
| | `color`, `speed`, `width`, `life`, `strength` | Colour, keys per second, width in keys, seconds, 0–1 |
| `[fixed]` | `<key> = RRGGBB` | Fixed key colour (in the look). Also `LogoLeft`, `LogoRight`, `Bar1`–`Bar4` |
| `[locks]` | `on`, `color` | Lock-key lights (in the look) |
| `[battery]` | `gauge`, `low` | `off`, `low` (Esc pulses red below `low` %) or `always` (F1–F10) |
| | `indicator` | Keyboard's indicator: `default`, `battery`, `lighting` or `levels` (4 bars in your colours) |
| | `bar_colors` | Colours for 4, 3, 2 and 1 bars, comma-separated |
| | `own` | In a look: `true` = the look has its own battery lights |
| `[power]` | `black_on_sleep`, `black_on_shutdown`, `pause_locked` | `true` / `false` |
| | `keyboard_sleep` | `default`, `1`, `2`, `3`, `5`, `10` or `never` (minutes) |
| | `power_saving` | `default`, `off`, `leds_off` or `dim` |
| `[macros]` | `enabled`, `set` | Macros on/off; the profile's macro set |
| `[keys]` | `<key> = <action>` | A key's job (see below) |
| `[profile]` | `name`, `look` | In `Slots\<n>.ini` |
| `[wheel]` | `mode` | `volume`, `scroll`, `hscroll`, `zoom`, `brightness` or `macros` |
| `[special]` | `M1`–`M4`, `WheelUp`, `WheelDown` | Only if your keyboard sends other codes: `hid:<hex>` or `vk:<hex>` |

</details>

<details>
<summary><b>Key names</b></summary>

`LogoLeft, LogoRight, Esc, F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12, PrintScreen, ScrollLock, Pause, Backtick, 1, 2, 3, 4, 5, 6, 7, 8, 9, 0, Minus, Equals, Backspace, Insert, Home, PageUp, NumLock, NumDivide, NumMultiply, NumMinus, Tab, Q, W, E, R, T, Y, U, I, O, P, LeftBracket, RightBracket, Backslash, Delete, End, PageDown, Num7, Num8, Num9, NumPlus, CapsLock, A, S, D, F, G, H, J, K, L, Semicolon, Quote, IsoHash, Enter, Num4, Num5, Num6, LeftShift, IsoBackslash, Z, X, C, V, B, N, M, Comma, Period, Slash, RightShift, Up, Num1, Num2, Num3, NumEnter, LeftCtrl, LeftWin, LeftAlt, Space, RightAlt, Fn, Menu, RightCtrl, Left, Down, Right, Num0, NumDecimal`,
plus `M1`–`M4`, `WheelUp`, `WheelDown`.

On ISO keyboards the key next to Enter (scan code 0x2B) is `IsoHash`.

</details>

<details>
<summary><b>Macro syntax</b></summary>

```ini
[keys]
CapsLock = key:Ctrl          ; a single key is a true remap, holding works
Esc = key:Ctrl+Shift+Esc     ; a key combination
F2 = text:hello              ; types text
F3 = run:notepad.exe         ; starts a program or opens a URL
F4 = media:playpause         ; playpause, next, prev, stop, mute, volup, voldown
F5 = disabled                ; turns the key off
M1 = own                     ; M1-M4 only: keep the keyboard's own media function
```

</details>

## How it works

Two programs:

- **The bridge** (`ClaymoreIIBridge.exe`, C# on the .NET Framework built into Windows) runs in the background for your
  account. It draws every frame (effect or OpenRGB colours, then ripples, battery lights, fixed keys and lock-key
  lights on top), runs the macros through a low-level keyboard hook, watches the front window for app rules, and sends each frame to the
  keyboard over HID.
- **The app** (`ClaymoreIIControl.exe`, WPF on .NET 10) is only the settings window and the tray icon. It talks to the
  bridge over a local port and edits the settings files.

**Keyboard protocol**, re-implemented from public sources (see Credits): HID interface 1, usage page `0xFF00`. A frame
is 8 packets of 65-byte reports, `00 C0 81 (0x90 - 0x0F*n) 00` followed by 15 × (key, R, G, B). The battery query
`00 12 01` returns the charge in byte 6; the status query `0x12` returns the numpad side in byte 17; numpad
attach/detach events arrive as `03 81 04 00 side` on usage page `0xFFC0`. Onboard profiles, the battery indicator and
the power settings are in [`docs/protocol.md`](docs/protocol.md).

**Local ports** (127.0.0.1 only): 5568 = E1.31 colours from OpenRGB, 5570 = the app's control channel.

For developers: [`docs/DEVELOPER-MAP.md`](docs/DEVELOPER-MAP.md) explains how the code fits together, and
`tools\selftest.ps1` / `tools\uitest.ps1` test an installed copy without anyone at the keyboard and restore your
settings afterwards.

## Reporting a problem

Open **Settings › More › Save logs for a bug report…**, save the zip and attach it to a
[GitHub issue](https://github.com/TheGed/Claymore-II-Control/issues) with a few words on what happened.

The zip holds a short summary (app and bridge version, Windows version, cable or dongle, numpad side, app or onboard
control), the bridge and app logs and your settings. It never holds pressed keys, macros, typed text or the
keyboard check; program names from your app rules are shown as `app1.exe`, `app2.exe`… and your user folder as
`%USERPROFILE%`. You can open the zip and read every file before you send it.

## Known limits

- Fn + F12 (fast charging / USB passthrough) can't be switched from the app; ASUS only offers it as a keyboard
  shortcut.
- Macros run in the app, not on the keyboard (hardware macros aren't supported).
- The 2.4 GHz dongle hasn't been tested as thoroughly as the cable yet.

## Contributors

- **TheGed**: project owner, keyboard testing.
- **[Kaan88](https://github.com/Kaan88)**: code review fixes and a refreshed app look (dark keycaps, page layout).
- **Claude** (Anthropic's AI assistant, through Claude Code): wrote most of the code and documentation together with
  the owner.

## Credits

- Protocol knowledge comes from SignalRGB's publicly distributed Claymore II plugin and from OpenRGB's ASUS Aura
  keyboard driver. This project re-implements it and copies no code.
- [OpenRGB](https://openrgb.org), for the E1.31 device and sync.
- Keycap font: [Oxanium](https://fonts.google.com/specimen/Oxanium) (SIL Open Font License).

## License

MIT, see [LICENSE](LICENSE).
