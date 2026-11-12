# Claymore Control

Standalone settings and lighting for the ASUS ROG Claymore II keyboard. It works on its own, and can optionally sync with OpenRGB.

Version 1.3.

It is keyboard only. It never controls other RGB devices on your PC.

> Unofficial. Not affiliated with ASUS or the OpenRGB project.

**Nothing in this project needs administrator rights.** Install, run, and settings are all per-user.

## Features

- **Built-in effects:** static, breathing, colour cycle, rainbow wave, two-colour wave, Visor (a beam colour sweeping over a background colour), Gradient (a still blend of two colours, uses no CPU), Aurora (slow soft bands of two colours), Fire (flames rising from the bottom row), and Typing heatmap (keys you use often glow warmer and cool down again; the counts live in memory only while the effect is on and are never saved).
- **Onboard memory:** the keyboard stores 6 profiles. Edit them in the app with the built-in keyboard effects (static, breathing, colour cycle, reactive, wave, ripple, starry night, current, and rain drop), and set their colours, speed, brightness, and direction. Changes are saved in the app only. **Sync to keyboard** writes them to the keyboard's memory, like Armoury Crate. This is one-way: the keyboard can't report what a profile contains, so changes made elsewhere don't come back to the app. Switch the active onboard profile from the page or the tray menu. You can also choose to show the onboard lighting while the page is open. The onboard lighting is what the keyboard shows when Claymore Control isn't running (before sign-in, in BIOS, or on another PC).
- **Key-press ripples:** droplet ripples drawn on top of any lighting, from a built-in effect or from OpenRGB sync.
- **Detachable numpad:** the numpad is detected automatically as left or right, and the app switches live when it is attached or removed.
- **Battery:** battery percentage and an on-key battery gauge. In `low` mode, Esc pulses red at or below the threshold. In `always` mode, F1-F10 show the level. The **Keyboard's battery indicator** setting shows the battery level, or follows the lighting (as in Armoury Crate). The indicator is the logo and the small light bars at the top-left of the keyboard. With "Follows the lighting" those lights join the effects, ripples and OpenRGB sync like the keys. If they keep one fixed colour, run "Find the indicator lights…" on the Battery page once: a short guided test where you click the colours you see, which teaches the app which lights they are.
- **Power:** keyboard sleep timeout and power-saving mode. The page shows what the keyboard reports: sleep time, power saving, and the low-battery level.
- **Software macros and remapping:** remap a key, send a key combo, type text, run a program or URL, send media keys, or disable a key. Named macro sets let you keep several groups of assignments. See [Macro sets](#macro-sets).
- **Fixed key colours:** paint chosen keys with their own colour. Effects, OpenRGB sync, ripples and the battery gauge never change them. See [Fixed key colours](#fixed-key-colours).
- **Apps & games:** rules that switch the lighting profile and/or macro set while a chosen game or program is in front. See [Apps & games](#apps--games).
- **Black on sleep and shutdown:** the keyboard goes dark when the PC sleeps or shuts down.
- **WPF app:** live keyboard preview with a Windows 11 Fluent look. The preview also shows the logo and the battery-indicator light bars.
- **Lighting profiles:** save, switch, rename, and delete named looks. See [Lighting profiles](#lighting-profiles).
- **Colour picker:** colour square, hue bar, hex field, presets, and recent colours. The keyboard shows the colour live while you pick. Cancel restores the old colour.
- **ISO and ANSI layouts:** the preview draws the right Enter and Shift shape, and key labels follow your Windows keyboard language (for example, Turkish Q shows Ğ Ü Ş İ Ö Ç).
- **First-run setup:** a one-page welcome screen on first start (layout, numpad side, start with Windows, tray icon, starting look). Run it again from **Settings > Run first-time setup**.
- **Tray quick-switch:** right-click the tray icon to change profile, effect, or onboard profile, switch to OpenRGB, turn ripples on or off, open the window, or exit.
- **Tray or exit:** close the window to the tray, or exit completely.
- **Sleep resume:** the keyboard comes back reliably after sleep. The bridge (ClaymoreBridge.exe, the small background program that drives the keyboard) reopens it on resume. The app window is only needed to change settings.
- **OpenRGB setup buttons:** Add keyboard to OpenRGB / Remove from OpenRGB buttons in the app add or remove an E1.31 device with a 21 x 7 grid through OpenRGB's local settings channel. No admin rights needed.
- **Lighting switch:** controlled by Claymore Control (effects / static colour) or OpenRGB. Ripples, macros and battery gauge work in every mode.
- **Low resource use:** the bridge uses about 30 MB of RAM. The app runs only while open, and uses about 18 MB when it sits in the tray.

## Requirements

- Windows 10 or 11, x64.
- **.NET 10 Desktop Runtime** for the app.
- The bridge needs only **.NET Framework 4.8**, which is built into Windows.
- No administrator rights.
- OpenRGB is optional.

## Build

```powershell
.\build.ps1
```

The script uses the in-box `csc.exe` (.NET Framework) for the bridge and the .NET 10 SDK for the app. Output goes to `.\build`.

**For developers:** `tools\selftest.ps1` and `tools\uitest.ps1` test an installed copy (effects, fixed keys, app rules, and the app's pages) and restore your settings afterwards.

## Install

Follow these steps once. No administrator rights are needed.

1. Install the free **.NET 10 Desktop Runtime** from https://dotnet.microsoft.com/download/dotnet/10.0, if it is not installed already. To build from source you also need the **.NET 10 SDK**, from the same page.
2. Open PowerShell in the project folder (the folder that contains `build.ps1`). In File Explorer, hold Shift, right-click the folder, and choose "Open PowerShell window here".
3. Run the build script:

   ```powershell
   .\build.ps1
   ```

4. Run the install command:

   ```powershell
   powershell -ExecutionPolicy Bypass -File install\install-simple.ps1
   ```

5. Open **Claymore Control** from the Start menu. A short first-run setup appears.

This is a per-user install. It needs no admin rights, and adds a Start menu shortcut. Files go to `%LOCALAPPDATA%\Programs\ClaymoreControl`.

The bridge starts at sign-in through a per-user Windows sign-in task named **Claymore Control**. This is a Windows scheduled task that starts it when you sign in and runs only for your account, so no admin rights are needed. It does not use the Run registry key. In the app, **Settings > Start keyboard lighting with Windows** lets you choose:

- **Off:** nothing starts at sign-in.
- **Right after sign-in.**
- **After a delay:** 5, 10, 20, 30, or 60 seconds.

A sign-in task is used instead of Windows' normal startup list, because that list can delay apps by up to about a minute.

To have the tray icon at sign-in, turn on **Settings > Also put the Claymore Control icon in the tray at sign-in**. This adds a per-user Run entry that starts the app hidden in the tray (`--tray`), about 18 MB of RAM. It is separate from the bridge's sign-in task.

To uninstall:

```powershell
powershell -ExecutionPolicy Bypass -File install\install-simple.ps1 -Uninstall
```

Uninstalling removes the sign-in task and keeps your settings.

Settings are in `%LOCALAPPDATA%\ClaymoreControl\ClaymoreBridge.ini`. The app edits this file, and changes apply within a second. You can also edit it by hand.

## Lighting profiles

A profile is a saved look. Use **Lighting > Profile** to save the current look as a new profile, switch to one, rename it, or delete it.

A profile holds:

- Who controls the keyboard: Claymore Control effects, static colour, or OpenRGB.
- The effect, its colours, speed, brightness, beam width, and reverse setting.
- The static colour.
- All ripple settings.

Macros, power, battery, and app settings are not part of a profile.

Profiles are small `.ini` files in `%LOCALAPPDATA%\ClaymoreControl\Profiles`. On first start, these starter profiles are created: Ocean wave, Rainbow, Visor, Warm white, Lights off, and Sync with OpenRGB.

## Fixed key colours

On the Lighting page, switch **Paint keys** on, pick a colour, then click or drag over keys in the preview. Painted keys always keep their colour: effects, OpenRGB sync, ripples and the battery gauge never change them. **Eraser** gives a key back to the normal lighting, and **Clear all** removes every painted key. Fixed keys have a gold border in the preview.

The macro editor on the Macros page has the same option, **Fixed colour for this key**, with a colour button, so a macro key can be marked in one step. It applies right away.

Fixed colours are stored in the settings file as the `[fixed]` section.

## Apps & games

The **Apps & games** page holds rules that switch the lighting profile and/or the macro set by themselves while a chosen game or program is the window in front. When you leave it, the app switches back. Fixed key colours stay the same in every program.

Pick the program from the list of running programs, type its file name (for example `game.exe`), or use **Browse**. Only the listed programs are watched. Windows tells the app when the front window changes, so there is no constant checking, no administrator rights are needed, and nothing is logged. Rules are stored in `Apps.ini` next to the settings file.

## Settings file reference

`ClaymoreBridge.ini` is created on first run with these sections:

| Section | Keys | Meaning |
|---|---|---|
| `[keyboard]` | `base` | `effect` (built-in effect), `follow` (OpenRGB colours), or `static` |
| | `base_color` | Colour for `static`, as hex RRGGBB |
| | `numpad` | `auto` (detected from the keyboard), `left`, or `right` |
| | `layout` | `iso` (default) or `ansi`. Sets the key shapes in the preview, and makes the key next to Enter (scan 0x2B) count as `IsoHash` for ripples and macros |
| | `follow_idle` | `hold` (keep the last colours when OpenRGB stops sending; dark after a restart, the default) or `effect` (show the built-in effect instead) |
| `[effect]` | `name` | `static`, `breathing`, `cycle`, `rainbow`, `wave`, `visor`, `gradient`, `aurora`, `fire`, or `heatmap` |
| | `color1`, `color2` | Effect colours, as hex RRGGBB |
| | `speed` | 0.1 to 5 |
| | `brightness` | 0 to 100 |
| | `reverse` | `true` flips the direction |
| | `fps` | 10 to 60 |
| | `beam_width` | Visor beam half-width, 0.03 to 0.6 of the sweep |
| `[ripple]` | `mode` | `auto` (complementary colour of the base under each key), `color`, or `off` |
| | `color` | Ripple colour when `mode = color` |
| | `speed` | Keys per second |
| | `width` | Width in keys |
| | `life` | Seconds |
| | `strength` | 0 to 1 |
| `[power]` | `black_on_sleep` | `true` turns the keyboard black on sleep |
| | `black_on_shutdown` | `true` turns the keyboard black on shutdown or sign-out |
| | `keyboard_sleep` | Keyboard sleep timeout: `default`, `1`, `2`, `3`, `5`, `10`, or `never` (minutes). |
| | `power_saving` | `default`, `off`, `leds_off`, or `dim`. |
| `[battery]` | `gauge` | `off`, `low` (Esc pulses red), or `always` (F1-F10 show the level) |
| | `low` | Threshold percentage for `low` mode |
| | `indicator` | Keyboard's battery indicator: `default` (leave alone), `battery` (shows the level), or `lighting` (follows the lighting, including the logo and top-left light bars) |
| `[macros]` | `enabled` | `true` or `false` to turn `[keys]` actions on or off |
| | `set` | Name of the macro set in use (`Default` by default). Other sets are files in the `Macros` folder next to this file |
| `[keys]` | `<key> = <action>` | Remap or action for a key (see below) |
| `[fixed]` | `<key> = <colour>` | Fixed key colour as hex RRGGBB, for example `Esc = 00FF00` (see [Fixed key colours](#fixed-key-colours)) |

### Key names for `[keys]`

`LogoLeft, LogoRight, Esc, F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12, PrintScreen, ScrollLock, Pause, Backtick, 1, 2, 3, 4, 5, 6, 7, 8, 9, 0, Minus, Equals, Backspace, Insert, Home, PageUp, NumLock, NumDivide, NumMultiply, NumMinus, Tab, Q, W, E, R, T, Y, U, I, O, P, LeftBracket, RightBracket, Backslash, Delete, End, PageDown, Num7, Num8, Num9, NumPlus, CapsLock, A, S, D, F, G, H, J, K, L, Semicolon, Quote, IsoHash, Enter, Num4, Num5, Num6, LeftShift, IsoBackslash, Z, X, C, V, B, N, M, Comma, Period, Slash, RightShift, Up, Num1, Num2, Num3, NumEnter, LeftCtrl, LeftWin, LeftAlt, Space, RightAlt, Fn, Menu, RightCtrl, Left, Down, Right, Num0, NumDecimal`

On ISO keyboards, the key next to Enter (scan code 0x2B) is `IsoHash`. Ripples appear on the key you press, so they follow the layout too.

### Action syntax

```ini
[keys]
CapsLock = key:Ctrl
Esc = key:Ctrl+Shift+Esc
F2 = text:hello
F3 = run:notepad.exe
F4 = media:playpause
F5 = disabled
```

- `key:Ctrl+Shift+Esc` sends a key combo. A single key such as `key:Enter` is a true remap, and holding the key works.
- `text:hello` types text.
- `run:notepad.exe` starts a program or opens a URL.
- `media:playpause`, `next`, `prev`, `stop`, `mute`, `volup`, or `voldown` sends a media key.
- `disabled` turns the key off.

### Macro sets

The Macros page groups key assignments into named **macro sets**. **Default** always exists, and **New...** creates another. The set chosen on the Macros page is the one normally in use. Other sets are stored as files in the `Macros` folder next to the settings file.

## Optional: using with OpenRGB (sync)

Sync mode lets OpenRGB drive the keyboard's colours. OpenRGB 1.1 has no native Claymore II support, so OpenRGB sends its frames to this app as an E1.31 (a standard network lighting protocol; here it only runs inside your PC) device on your own PC.

### 1. Install OpenRGB 1.1

Download OpenRGB 1.1 from [openrgb.org](https://openrgb.org). Either option works:

- **(a) Official installer (.msi):** installs into Program Files. Windows asks for administrator approval once to run OpenRGB's installer. That prompt belongs to OpenRGB, not this project.
- **(b) Portable .zip:** unpack it anywhere in your user folder, for example `%LOCALAPPDATA%\Programs\OpenRGB`. No administrator rights needed.

### 2. Add the E1.31 device

The easiest route is the app's **Add keyboard to OpenRGB** button. It adds the E1.31 device for you, with a 21 x 7 grid, through OpenRGB's local settings channel. OpenRGB must be running with its SDK server (OpenRGB's local control port; in OpenRGB: "SDK Server" tab -> Start Server, if it is not already on), which the official OpenRGB service provides. **Remove from OpenRGB** undoes it.

To do it by hand instead, open **Settings > E1.31 Devices** in OpenRGB and add a device with these values:

- IP: `127.0.0.1`
- LEDs: `147`
- Start universe: `1`
- Start channel: `1`
- Universe size: `512`

Optionally, set the zone as a 21 x 7 matrix, row-major.

### 3. Turn on sync in Claymore Control

Pick **Sync with OpenRGB** in the app.

Optionally, place the keyboard in an OpenRGB **Visual Map** (an official OpenRGB plugin that lays several devices out on one canvas so an effect can travel across them) layout together with other devices. That lets one effect travel across the keyboard and the rest of your PC.

**When OpenRGB isn't sending:** in the OpenRGB card on the Lighting page, choose what the keyboard shows when OpenRGB stops sending colours. **Keep the last colours** is the default (after a restart the keyboard is dark). **Show the built-in effect** shows your chosen effect instead.

### Settings > OpenRGB

The **OpenRGB** card in **Settings** controls how the app finds and starts OpenRGB.

- **Program:** the OpenRGB.exe the app uses. It is found automatically, first from your OpenRGB sign-in task, then from the Start menu shortcut, then from the usual install folders. **Browse…** lets you pick OpenRGB.exe yourself, and **Detect** goes back to automatic. If OpenRGB can't be found, **Open OpenRGB** asks where it is.
- **Start with profile:** the OpenRGB profile loaded when the app starts OpenRGB. **Automatic** uses the same `--profile` as your OpenRGB sign-in task (for example "PC Effects"). You can also pick a profile or "No profile".
- **Open OpenRGB:** if an OpenRGB window is already running (also hidden in the tray), it is brought to the front instead of starting a second copy. Otherwise OpenRGB starts with the profile above. This matters because starting OpenRGB without your profile shows an empty Effects tab, and closing that window loads OpenRGB's exit profile (for example "Off").

### Notes

- RAM and some motherboard lighting need low-level access. The official OpenRGB installer handles this with its Windows service, so you don't run anything as administrator yourself; a portable OpenRGB has to be started as administrator for RAM. Either way it's OpenRGB's business, not required by this project.
- Do not run Armoury Crate or SignalRGB at the same time. They compete with this app for control of the keyboard.

## How it works

**Keyboard protocol** (re-implemented, see Credits):

- The keyboard uses HID interface 1, usage page `0xFF00`.
- Each frame is sent as 8 packets. Each packet is a 65-byte output report: `00 C0 81 (0x90 - 0x0F*n) 00`, followed by 15 entries of `(key index, R, G, B)`.
- Battery is read with the query `00 12 01`. Byte 6 is the battery percentage.
- The numpad side comes from the status query `0x12`. Byte 17 is the reply: `0x00` means left, and `0x01` or `0xFF` means right.
- Live numpad attach and detach events arrive as `03 81 04 00 side` on usage page `0xFFC0`.

More protocol notes are in `docs/protocol.md`.

**Local ports** (both bound to 127.0.0.1 only):

| Port | Purpose |
|---|---|
| 5568 | E1.31 input from OpenRGB |
| 5570 | App control |

**Privacy:** key presses are used only to place ripples and to run macros, and only on this PC. Nothing is logged or sent anywhere.

## Credits

- Protocol knowledge comes from SignalRGB's publicly distributed Claymore II plugin. This project re-implements it and copies no code.
- [OpenRGB](https://openrgb.org) project, for the E1.31 device and sync mode.

## Known limits

- Fn+F12 (fast charging / USB passthrough) can't be switched from the app. ASUS only offers it as a keyboard shortcut.
- Hardware macros stored on the keyboard aren't supported. Macros run in the app.

## Roadmap

- Hardware macros.
- More effects.

See `bridge/TODO.md` for details and the protocol notes behind these items.

## License

TBD
