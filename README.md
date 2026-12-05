<img src="docs/logo.png" alt="Claymore II Control logo: C II" width="96" align="left">

<!-- v1.18 (user): no "#" title here: GitHub draws a line under every h1 / h2, right through the logo row -->
<h3>Claymore II Control</h3>

*Control what you own…*

<br clear="left">

A free, lightweight Armoury Crate alternative for the **ASUS ROG Claymore II** on Windows. Set up the lighting, remap keys, give the numpad wheel a new job, or see how long your battery actually lasts. It works on its own; [OpenRGB](https://openrgb.org) is optional.

**[Download the latest release](https://github.com/TheGed/Claymore-II-Control/releases/latest)** · [Install and verify](#install) · [Explore the app](#explore-the-app) · [Privacy](PRIVACY.md)

![Home page showing a rainbow-lit keyboard with the numpad on the left, plus quick switches and battery, macro and timer cards](docs/screenshots/home.png)

*Home: what the keyboard is doing right now. (Screenshots use a simulated keyboard, so the live 80% and the older recorded battery readings don't match.)*

## Built for one keyboard

- **Claymore II only.** The app never controls your fans, RAM or other RGB devices. For a shared effect, it works with standard OpenRGB and its official plugins, without a custom build.
- **No admin rights for normal use.** Install per user, run the app and change its settings without elevation. There are no Windows services or kernel drivers. Windows asks for admin rights only if you choose the optional all-users install.
- **Leave the window closed.** A small background helper keeps the keyboard running. On the test PC, the helper used about 30–40 MB of RAM and next to no CPU at idle.
- **Local by default.** No account is needed, and key presses are not logged or uploaded. Battery history and diagnostic logs are local. The app only goes online for optional Google Drive backups or GitHub update checks and downloads you choose. See [Privacy](PRIVACY.md) for what is read and stored.

This is an unofficial project. It is not affiliated with, endorsed by or sponsored by ASUSTeK Computer Inc. or the OpenRGB project. ASUS, ROG, Claymore and Armoury Crate are trademarks of their respective owners.

## Install

**Windows 10 or 11, x64.** Both downloads bundle .NET. Get the files and `SHA256SUMS.txt` from the same [GitHub release](https://github.com/TheGed/Claymore-II-Control/releases/latest).

| Download | How to use it |
| --- | --- |
| **`ClaymoreIIControl-<version>-Setup.exe`** | Choose **Install for me only** (the default) for a no-admin install. Setup lets you choose whether lighting starts at sign-in, 30 seconds later, or not at all. Run a newer Setup to update without losing your settings or startup choice. Uninstall from Windows' installed apps list; settings are kept unless you choose to remove them. |
| **`ClaymoreIIControl-<version>-Portable.zip`** | Extract it into a folder under your Windows user account and run `ClaymoreIIControl.exe`. Settings stay in the adjacent `Data` folder. If you enable **Start with Windows**, turn it off before moving or deleting the folder so the sign-in task doesn't point to the old location. |

**Verify before running.** Releases are unsigned. In PowerShell, run the following with the actual name of your download, using the ZIP name if you chose portable:

```powershell
Get-FileHash -Algorithm SHA256 -Path '.\ClaymoreIIControl-<version>-Setup.exe'
```

Compare the hash with the entry for that exact file in `SHA256SUMS.txt`. If it doesn't match, don't run or extract the download. If Setup shows **Windows protected your PC**, check the source and checksum first; then you can choose **More info › Run anyway**.

Connect by USB cable or the 2.4 GHz dongle. You can leave the dongle plugged in while charging: the app prefers the cable when both are connected and returns to the dongle when you unplug the cable. Don't run Armoury Crate or SignalRGB alongside it; they'll compete for the keyboard.

## Explore the app

[Home](#home) · [Profiles](#profiles) · [Lighting](#lighting) · [Macros & Wheel](#macros--wheel) · [Apps & Games](#apps--games) · [Focus](#focus) · [Device](#device) · [Settings](#settings)

### Home

See the connection, battery and active profile at a glance, then click a key on the live map to change its colour or assignment. The map supports ISO and ANSI layouts, uses Windows keyboard labels, and shows the detachable numpad on the left, on the right or not at all.

Use **Edit Home** to add, move, resize or hide cards for quick switches, battery history, keyboard usage, macros, the focus timer and more. The **Lighting Control** card switches between **App control** and **Onboard memory**. In onboard mode the keyboard draws its own stored lighting; app macros can still run.

### Profiles

Switch between the keyboard's six slots (**1–5** and **Default**) from the app, tray or keyboard. A profile chooses a lighting **preset**, a **key set**, a wheel mode and battery lights. Presets and key sets can be shared: edit one and every profile that uses it gets the change.

- **Keyboard Memory** edits the built-in lighting that plays before sign-in or on a PC without the app. **Sync to keyboard** writes it to the six slots; the app can't read their stored settings back. **Match preset** suggests the nearest built-in effect if the board can't store the original.
- **Travel mode** writes the six lighting slots and attempts to store the active key set's simple assignments. Onboard key assignments, including those written by Travel mode, are **not yet verified on a real Claymore II**.
- **Import or export `.rog` files** for Armoury Crate lighting, battery bars, sleep and power settings, and the Alt + Tab block. Key assignments and macros do not transfer.

### Lighting

![Lighting Effects tab showing a rainbow wave, brightness and speed controls, and separate settings for ripples and lock-key lights](docs/screenshots/lighting.png)

*Preview a preset live and tweak the effect without leaving the keyboard map.*

- **Effects:** Choose from 15 live effects, including three that react to audio. Or use a solid colour, OpenRGB sync or turn off the base lighting while keeping layers such as lock-key lights. Use palettes, preview another preset, make a game preset that highlights its controls, or share a preset as a code containing only lighting settings. Music effects use speaker output, never the microphone; no audio is saved.
- **Key Colours:** Paint one key or a whole group, save custom groups, and give painted keys their own brightness. They keep their colours over the base effect, OpenRGB, ripples and the battery key gauge. The brush and **M** badges show painted keys and assignments on the map.
- **Battery and Keyboard Logo:** Use Esc or F1–F10 as a battery gauge, set the four indicator bars to show charge or follow the lighting, and colour the two logo lights separately. Each profile has its own battery light settings.
- **Extra Lights:** Set an evening dimming schedule, show volume or screen brightness on the number row as you turn the wheel, or light a key for PC load, microphone mute or the active typing language. The optional **Notification Light** can use the logo for notifications from apps you select.
- **Overview:** See the layers in priority order and hover over a key to find out which one is colouring it. If everything's dark, **Why is my keyboard dark?** points to the cause and offers a next step.

<details>
<summary>See the lighting layer overview</summary>

![Lighting Overview tab listing the keyboard's lighting layers in priority order](docs/screenshots/lighting-overview.png)

*Use the layer list to find the setting behind a light.*

</details>

### Macros & Wheel

Pick a key on the map, including M1–M4, to remap it, send a shortcut, type text, launch a program or URL, send a media key or mouse click, or disable it. A tap and a hold can do different things. Typed text can include the date, time or clipboard text.

Record a sequence in the macro editor, edit its waits and choose how often it repeats. Recording captures keys only in its own window. Press the macro key again to stop playback, or hold **both Ctrl keys + Esc** for two seconds to stop macros. You can also block **Alt + Tab** or **Alt + F4** per profile.

Set the wheel to volume, vertical or horizontal scroll, zoom, screen brightness or custom up/down macros. Use M3 to cycle modes or hold M4 for a temporary mode; both controls can be reassigned. Screen brightness control is **unverified** on supported DDC/CI monitors and laptop displays.

<details>
<summary>See the key assignment editor</summary>

![Macros and Wheel Keys tab showing the shared key-set selector and a list of changed keys on the right](docs/screenshots/macros.png)

*The Changed Keys list shows what each assignment does and opens it for editing.*

</details>

### Apps & Games

Give a program its own lighting and controls while it's in front. Choose **Add game or app**, then pick an open program from the list, type its name or browse to it. The rule can switch to one of the six profiles or use a separate app-only profile with its own preset, key set and wheel mode. Your previous profile returns when you leave the program, and the rule doesn't rewrite the keyboard's onboard profiles.

### Focus

Turn the F-row into a Pomodoro countdown without changing the rest of the keyboard. The defaults are 25 minutes of focus, a 5-minute break and a 15-minute break after four sessions; all are adjustable. Pick colours, end-of-phase flashes and sounds, or control the timer from the tray, a Home card, Windows notifications or assigned keys.

The optional session log stays on your PC and can be cleared or disabled. **Lock me in** brings an allowed work app back during a focus session, with an **Allow 5 min** pause when you need it. New installs start with these extras off.

### Device

- **Overview:** See the connection, reported charge, battery lights and firmware versions. Set separate idle lighting timers for cable and wireless use, turn lights off when the PC sleeps or shuts down, and use **Re-pair dongle** if the keyboard loses its pairing. The app links to ASUS's updater and can release the keyboard while it runs; it does not download or flash firmware itself.
- **Battery:** Compare level and voltage history over 24 hours, 7 days or 30 days, and zoom in with the mouse wheel. The app can keep one reading per minute locally for up to 90 days. It shows rough estimates of drain and remaining awake time, and can remind you to plug in or unplug. Reminders and the optional tray battery indicator need the app in the tray. There is no known charge-limit command: reminders don't stop charging.
- **Statistics:** See keyboard-on time by day, cable versus dongle use, charging sessions and time spent asleep. Gaps in the battery charts are marked separately from actual readings.
- **Layout:** Choose ISO or ANSI, adjust key labels or override the numpad side. **Keyboard check** helps confirm that profile shortcuts, M1–M4 and the wheel are recognised.

![Device Battery tab with separate charge and voltage charts, sleep gaps, and a charge reminder panel](docs/screenshots/device-battery.png)

*History distinguishes real readings from periods when the keyboard or PC was asleep, the PC was off, or the app was closed.*

<details>
<summary>See keyboard usage statistics</summary>

![Device Statistics tab with daily keyboard-on time split by cable and dongle, plus charging and sleep summaries](docs/screenshots/device-statistics.png)

*See how long the keyboard was on and how you connected it.*

</details>

### Settings

- **General:** Start lighting at sign-in, after a 5–60 second delay, or not at all. Choose whether the window closes or minimises to the tray, and whether the tray icon starts at sign-in. Check for updates manually or opt into automatic checks; installation still needs your click.
- **Features:** Enable Focus Timer, Lock Me In, Google Drive Backup or Notification Light as needed. Disabled features don't run in the background. An optional pop-up shows profile changes.
- **Backup:** Save your settings to a local ZIP or restore selected parts of a backup. Optional Google Drive backup uses browser sign-in and only accesses the app's own backup folder. While Google sign-in is in testing, only invited accounts can connect.
- **Appearance:** Choose from seven window themes and five keyboard-map styles. Follow Windows light or dark mode, pick an accent, and choose side or top navigation.
- **Language:** The app comes in **12 languages**: English, Deutsch, Türkçe, Русский, Français, Español, Italiano, Português (Brasil), Polski, 日本語, 한국어 and 中文（简体）. Change it under **Appearance** and restart the app. The AI-assisted translations are being checked; wording fixes are welcome.
- **About:** Find the version (also shown at the bottom of the page list), project links, privacy information and third-party notices.

## Sync with OpenRGB

Skip this section if you only want to light the keyboard. Claymore II Control handles the keyboard; [OpenRGB](https://openrgb.org) handles any other devices you want to sync.

1. Install or unpack **OpenRGB 1.1** from the official site. Its installer asks for admin rights; its portable ZIP does not. Neither is required to use Claymore II Control on its own.
2. In **Lighting › Effects**, choose **Add keyboard to OpenRGB** in the OpenRGB controls. The keyboard appears as an **E1.31** device using a local 21 × 7 grid.
3. Choose **OpenRGB sync** as the lighting mode. To put the keyboard in a shared layout with other devices, use OpenRGB's official **Visual Map** plugin.

For manual setup, use **OpenRGB › Settings › E1.31 Devices**: IP `127.0.0.1`, 147 LEDs, start universe `1`, start channel `1`, universe size `512`, and optionally a 21 × 7 row-major matrix. When OpenRGB stops sending, the keyboard can keep the last colours or fall back to an app effect. The E1.31 listener is local-only; another program on the same PC can send colours to it, but can't read anything back through it.

## Known limits

- **Keyboard shortcuts and firmware:** The app can't switch **Fn + F12** (fast charging / USB passthrough). Use the keyboard shortcut. Firmware versions are compared with the ASUS versions known when the app was released, not checked online.
- **What runs onboard:** Only built-in lighting effects and simple assignments are intended for onboard use. Onboard assignments are unverified; recorded macros, typed text, program launches and custom wheel actions need the app.
- **Battery readings:** Voltage hasn't been checked against a meter, so the resulting estimates are rough. The keyboard's exact thresholds for its own four-bar battery display are also unverified.
- **Wireless and sleep:** The dongle hasn't been tested as thoroughly as the cable. Its answer rating measures response time and missed replies, not radio signal strength (RSSI). Logs suggest the keyboard's own sleep timer expires under app control, but a timed retest is pending. The screen-off fallback for Modern Standby is also unverified on a Modern Standby laptop. If the keyboard stays asleep after Windows wakes, check **Allow this device to wake the computer** in Device Manager.
- **All-users uninstall:** Turn off **Start with Windows** in each account before uninstalling. The uninstaller can't clean up another user's tray startup entry or settings folder.

## Help and project notes

- **Something not working?** Use **Settings › General › Save logs for a bug report…** and attach the ZIP to a [GitHub issue](https://github.com/TheGed/Claymore-II-Control/issues). Include what happened and whether you were on cable or dongle. The export excludes pressed keys, macros and typed text, and masks program names from rules and notifications. You can inspect the ZIP before sharing it.
- **Moving from Armoury Crate?** See the [comparison and test notes](docs/armoury-crate-findings.md) for what was observed and how it was checked.
- **Looking under the hood?** See the [reference](docs/reference.md) for settings files and macro syntax, the [porting guide](docs/porting.md) for adapting a fork to another keyboard, and the [changelog](CHANGELOG.md) for release history. No other keyboard model is supported.

## Contributors

- **TheGed**: project owner, keyboard testing.
- **[Kaan88](https://github.com/Kaan88)**: code review fixes and a refreshed app look (dark keycaps, page layout).
- **Claude** (Anthropic's AI assistant, through Claude Code): wrote most of the code and documentation together with the owner.

## Credits

- Protocol knowledge comes from SignalRGB's publicly distributed Claymore II plugin and from OpenRGB's ASUS Aura keyboard driver. This project re-implements it and copies no code.
- [OpenRGB](https://openrgb.org), for the E1.31 device and sync.
- [Asus-pairing-utility-tool](https://github.com/GG-GhostGaming/Asus-pairing-utility-tool) by GG-GhostGaming, which shares ASUS's pairing utility. Watching it pair the Claymore II with its dongle showed us the pairing steps behind **Re-pair dongle…** (re-implemented from our own notes; no ASUS code is copied).
- Keycap font: [Chakra Petch](https://fonts.google.com/specimen/Chakra+Petch) (SIL Open Font License).
- Everything shipped with the app and its licences: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## License

[MIT](LICENSE). The software is provided **“as is”, without warranty of any kind**. It does not change or ship firmware. Use it at your own risk; ASUS does not support it. Whether using third-party software affects your hardware warranty is up to ASUS.
