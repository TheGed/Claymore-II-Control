<img src="docs/logo.png" alt="Claymore II Control logo: C II" width="96" align="left">

<!-- v1.18 (user): no "#" title here: GitHub draws a line under every h1 / h2, right through the logo row -->
<h3>Claymore II Control</h3>

*Control what you own…*

<br clear="left">

A free, lightweight Armoury Crate alternative for the **ASUS ROG Claymore II** on Windows. Set up the lighting, remap keys, give the numpad wheel a new job, or see how long your battery actually lasts. It works on its own; [OpenRGB](https://openrgb.org) is optional.

**[Download the latest release](https://github.com/TheGed/Claymore-II-Control/releases/latest)** · [Install and verify](#install) · [Explore the app](#explore-the-app) · [Privacy](PRIVACY.md)

In short, compared with Armoury Crate: no admin rights (except Microsoft's one-time .NET install, if your PC lacks it), no Windows services or kernel drivers, a fraction of the memory, and features Armoury lacks: per-key colours and ripples over effects, live and music effects, a numpad wheel with modes, battery history, a focus timer, OpenRGB sync and dongle pairing. [Full comparison](#compared-with-armoury-crate).

**Contents:** [Built for one keyboard](#built-for-one-keyboard) · [Why it's built this way](#why-its-built-this-way) · [Words the app uses](#words-the-app-uses) · [Compared with Armoury Crate](#compared-with-armoury-crate) · [Install](#install) · [Explore the app](#explore-the-app) · [What's new](#whats-new) · [Sync with OpenRGB](#sync-with-openrgb) · [Start with Windows](#start-with-windows) · [Porting to another ASUS keyboard](#porting-to-another-asus-keyboard) · [Known limits](#known-limits) · [Help and project notes](#help-and-project-notes) · [Contributors](#contributors) · [Credits](#credits) · [License](#license)

![Home page showing a rainbow-lit keyboard with the numpad on the left, plus quick switches and battery, macro and timer cards](docs/screenshots/home.png)

*Home: what the keyboard is doing right now. (Screenshots use a simulated keyboard, so the live 80% and the older recorded battery readings don't match.)*

## Built for one keyboard

- **Claymore II only.** The app never controls your fans, RAM or other RGB devices. For a shared effect, it works with standard OpenRGB and its official plugins, without a custom build.
- **No admin rights for normal use.** Setup installs for your Windows user. If your PC doesn't have Microsoft .NET 10 Desktop Runtime yet, Setup downloads it from Microsoft and Windows asks for permission once; the portable ZIP needs nothing. There are no Windows services or kernel drivers.
- **Leave the window closed.** A small background helper (`ClaymoreIIBridge.exe`) keeps the keyboard running. On the test PC it used about 23–36 MB of RAM (working set), about 11 MB in Task Manager, and about 0.05% CPU even with moving effects.
- **Local by default.** No account is needed, and key presses are not logged or uploaded. Battery history and diagnostic logs are local. The app only goes online for optional Google Drive backups or GitHub update checks and downloads you choose. See [Privacy](PRIVACY.md) for what is read and stored.

This is an unofficial project. It is not affiliated with, endorsed by or sponsored by ASUSTeK Computer Inc. or the OpenRGB project. ASUS, ROG, Claymore and Armoury Crate are trademarks of their respective owners.

## Why it's built this way

- **Windows only.** Armoury Crate is a Windows app, so that's where people need a replacement. Building for one system
  let the app go deep instead of wide.
- **The hard part isn't the language.** Talking to the keyboard (USB HID packets) works the same everywhere. Most of
  the work is tied to the operating system: catching key presses for macros and remaps, sleep and wake, starting with
  Windows, the tray icon, the program in front, notifications, the sound level and screen brightness. A cross-platform
  language would still need that code written once per system. On Linux, catching keys needs a root-installed udev
  rule (against our no-admin rule); on macOS, the user has to grant Input Monitoring and Accessibility.
- **C# and .NET.** The background helper uses the .NET Framework that comes with Windows, so it needs no download.
  The settings window is WPF on .NET 10 (Setup downloads it from Microsoft if needed, and the full portable ZIP
  carries it). Close the window after setup and the app gives memory back to Windows.
- **Why not Electron or a web UI?** Electron apps usually use 100–200 MB of RAM. That's the kind of weight this
  project set out to remove.
- **What we'd pick for other systems.** Avalonia (C# on Windows, Linux and macOS) would keep most of the code. Rust
  with Tauri or egui would be the smallest, but it would be a full rewrite. Qt and C++ is what OpenRGB uses. In every
  case, the system-specific parts above would still be separate code.
- **One keyboard, done properly.** Supporting one model means every feature can be checked on the real keyboard. If
  you want another ASUS keyboard or another system, the keyboard protocol is the part worth reusing: see
  [Porting to another ASUS keyboard](#porting-to-another-asus-keyboard).

Why the app behaves the way it does (sleep, battery number, macros, panic keys): see
[Why it works this way](docs/reference.md#why-it-works-this-way).

## Words the app uses

- **Profile:** one of the keyboard's six slots (Fn + 1…5 and Default). A profile has a preset, a key set, a wheel mode
  and battery lights.
- **Preset:** a lighting look (effect or colour, speed, brightness, ripples). Profiles can share one.
- **Key set:** a named set of key jobs (remaps, macros, typed text). Profiles can share one.
- **App rule:** while a program is in front, it gets its own profile.
- **Stored on keyboard:** the six profiles' lighting kept in the keyboard itself, shown when the app isn't running.
- **Battery lights:** the logo and the four light bars at the top left that show the charge or follow the lighting.
- **Features:** tools beyond the keyboard (focus timer, Lock me in, Google Drive backup, notification light), each one
  switched on or off in Settings › Features.
- **Background helper:** the small program that talks to the keyboard while the app's window is closed.

## Compared with Armoury Crate

Armoury Crate is ASUS's official app for the Claymore II (and for many other ASUS devices). In November 2026 I
installed Armoury Crate 6.7.6 in a clean virtual machine, connected my own Claymore II to it (cable and dongle) and
recorded what it sends to the keyboard. Cells marked **(tested)** come from that test; numbers in brackets are
sources listed below the tables.

**Installing and running**

| | Claymore II Control | Armoury Crate |
|---|---|---|
| **Admin rights** | ✅ None for the app (per user); Microsoft's .NET 10 installer asks once if .NET is missing | ❌ Required: the installer asks for administrator rights |
| **What runs in the background** | ✅ One small program for your account. No Windows services, no kernel drivers | ❌ Several Windows services: Armoury Crate (or Lite) Service, ASUS Framework Service, Aura Service, ROG Live Service [1] |
| **Kernel driver** | ✅ None | ❌ AsIO3.sys, which had a privilege-escalation flaw (CVE-2025-3464, fixed June 2025) [3] |
| **Internet and account** | ✅ Never goes online unless you turn on the Google Drive backup or the update check; no account | Needs the internet to install [1]; offers sign-in with an ASUS, Google or Facebook account [1] |
| **Memory and CPU** | ✅ On the Windows 11 test PC, with the window closed to the tray, the helper and tray app together used about 75 MB (working set), or about 25 MB in Task Manager (private working set), across 2 programs. The helper used about 0.05% CPU. The app used about 240–246 MB (165–175 MB private) with the settings window open and gave memory back when it closed. | ⚠️ On the same PC, idle with its window closed and no keyboard attached, Armoury Crate ran 10 programs and services and used about 200 MB of RAM (about 1.2 GB reserved). Users on ASUS's forum report high memory use too [5]. |
| **Download and size** | ✅ Setup.exe about 7 MB, about 35 MB installed; .NET 10 (about 57 MB) comes from Microsoft only if the PC lacks it | Downloads the app and its services during setup [1]; extra features (Aura Sync, macro recording) are further downloads **(tested)** |
| **Source code** | ✅ Open (MIT) | ❌ Not published |
| **Uninstall** | ✅ Windows' Installed apps; asks whether to keep your settings | Each part in Installed apps, or a separate Uninstall Tool, then a restart [1] |

**Keyboard features**

| | Claymore II Control | Armoury Crate |
|---|---|---|
| **Effects** | ✅ 15 live effects (3 follow your music), 1–6 colours each with palettes, finer brightness and speed; plus 9 of the keyboard's built-in effects for its memory | ✅ The keyboard's 10 built-in effects; 5 brightness steps, 3 speeds **(tested)** |
| **Per-key colours that stay over effects** | ✅ Any key, the keyboard logo and the battery bars | ❌ I could never keep single keys in their own colour over an effect |
| **Key-press ripples, lock-key lights, key groups** | ✅ Ripples over any effect; Caps / Num / Scroll Lock lights; WASD, arrows, F keys … and your own groups | ❌ Only a ripple effect of its own, on a black background |
| **Profiles stored on the keyboard** | ✅ All six: edit and sync | ✅ All six **(tested)** |
| **Profiles that follow the game in front** | ✅ Profile, key set and wheel per program; a rule can have its own profile | ✅ "Scenario Profiles" link a profile to a program **(tested)** |
| **Remap and macros** | ✅ Other key, combination, text (with date / time / clipboard fields), program or URL, media key, mouse button, off, recorded macros with waits and repeat. Simple ones can also be **stored on the keyboard** (not yet checked on a real keyboard) | ✅ The same kinds; simple ones are stored on the keyboard, the rest need Armoury running **(tested)**. Recording macros needs an extra download **(tested)**; mine broke after updates (others report it too [4]) |
| **Block Alt + Tab / Alt + F4** | ✅ Per profile | ✅ "Gaming mode" **(tested)** |
| **Numpad wheel and M1–M4** | ✅ Volume, scroll, sideways scroll, zoom, screen brightness or your own macros, per profile; switch modes on the fly | ❌ No wheel options |
| **Battery** | ✅ The keyboard's level, plus voltage, an estimate from your own usage, time left, 90-day chart, charge reminders, a battery bar on the tray icon | ⚠️ Level, a taskbar notification **(tested)** |
| **Low-battery lighting alert** (25 % / 50 % / never) | ✅ Yes | ✅ Yes **(tested)** |
| **Sleep and power saving** | ✅ The keyboard's sleep timer and power saving, plus a separate timer when plugged in, and lights off when the PC sleeps or shuts down | ✅ The keyboard's sleep timer and power saving **(tested)** |
| **Wireless wake-up** | ✅ Waits for the dongle to report the keyboard, then stays quiet a few seconds, like Armoury | ✅ Sends nothing on wake; but when the keyboard switches cable ↔ dongle it rewrites the whole profile, which reset my sleep setting **(tested)** |
| **Dongle pairing** | ✅ A button on Device (tested: unpaired the keyboard on purpose, then paired it again in 3 s) | ❌ Not in Armoury; ASUS has a separate Pairing Tool **(tested)** |
| **Profile files** | ✅ Imports and exports Armoury's `.rog` files (lighting, battery bars, power, Alt + Tab block), plus a full backup to a zip or Google Drive | ✅ `.rog` export / import (without macros) **(tested)** |
| **Sync with your other RGB** | ✅ Through [OpenRGB](https://openrgb.org): free, open source, many brands [6]. Optional | ⚠️ Aura Sync: ASUS and Aura-compatible devices only [2]; an extra download **(tested)** |
| **Firmware updates** | ❌ Shows the versions and links ASUS's own updater | ✅ Checks and installs the keyboard firmware (not the dongle or numpad). One of my checks failed with "Unable to retrieve updates" **(tested)** |
| **Fast charging / USB passthrough (Fn + F12)** | ❌ No (no command found) | ❌ No setting; the keyboard switches it with Fn + F12 [2] |

Sources:
[1] ASUS, [Armoury Crate FAQ](https://www.asus.com/us/support/FAQ/1041654) ·
[2] ASUS, [ROG Claymore II product page](https://rog.asus.com/keyboards/keyboards/aura-rgb/rog-claymore-ii-model) ·
[3] Cisco Talos, [TALOS-2025-2150](https://talosintelligence.com/vulnerability_reports/TALOS-2025-2150) ·
[4] ROG forum, [Armory Crate macro not working](https://rog-forum.asus.com/t5/armoury-crate/armory-crate-macro-not-working-problem/m-p/966122/highlight/true) ·
[5] ROG forum, [ASUS framework uses a lot of RAM](https://rog-forum.asus.com/t5/intel-700-600-series/process-asus-framework-exe-use-a-lot-of-ram/m-p/1066890) ·
[6] [OpenRGB](https://openrgb.org): "Open source RGB lighting control that doesn't depend on manufacturer software".
Our sizes, memory and CPU figures were measured on the test PC. The full test notes are in
[docs/armoury-crate-findings.md](docs/armoury-crate-findings.md).

## Install

**Windows 10 or 11, x64.** Get the files and `SHA256SUMS.txt` from the same [GitHub release](https://github.com/TheGed/Claymore-II-Control/releases/latest).

| Download | How to use it |
| --- | --- |
| **`ClaymoreIIControl-<version>-Setup.exe`** | Installs for your Windows user, without admin rights. If .NET 10 Desktop Runtime is missing, Setup downloads it from Microsoft (about 57 MB; Windows asks for permission once). Setup lets you choose whether lighting starts at sign-in, 30 seconds later, or not at all. Run a newer Setup to update without losing your settings or startup choice. Uninstall from Windows' installed apps list; settings are kept unless you choose to remove them. |
| **`ClaymoreIIControl-<version>-Portable.zip`** | Extract it into a folder under your Windows user account and run `ClaymoreIIControl.exe`. Settings stay in the adjacent `Data` folder. If you enable **Start with Windows**, turn it off before moving or deleting the folder so the sign-in task doesn't point to the old location. Carries .NET: runs on any PC. |
| **`ClaymoreIIControl-<version>-Portable-Small.zip`** | The same portable app without .NET (about 8 MB). Needs Microsoft .NET 10 Desktop Runtime on the PC; without it, Windows shows a message with a download link. |

**Need .NET 10?** Get **.NET Desktop Runtime 10 (Windows x64)** from [Microsoft](https://dotnet.microsoft.com/download/dotnet/10.0), or run `winget install Microsoft.DotNet.DesktopRuntime.10`. Only the Setup and the small portable ZIP need it.

**Verify before running.** Releases are unsigned. In PowerShell, run the following with the actual name of your download, using the ZIP name if you chose portable:

```powershell
Get-FileHash -Algorithm SHA256 -Path '.\ClaymoreIIControl-<version>-Setup.exe'
```

Compare the hash with the entry for that exact file in `SHA256SUMS.txt`. If it doesn't match, don't run or extract the download. If Setup shows **Windows protected your PC**, check the source and checksum first; then you can choose **More info › Run anyway**.

**Scanned:** On VirusTotal, the 2.0.2 [Setup](https://www.virustotal.com/gui/file/76a18fcde5de5c6482ce8a6aa2dc873bcba4fb92885b3ed114389f603d83e798) was flagged by 3 of 67 engines (DeepInstinct, SecureAge and Skyhigh), the [Portable ZIP](https://www.virustotal.com/gui/file/9226ee2557931ade66af3682ea03656f71f3dfaf34b74d171294c382be1ee8dd) by 2 of 62, and the [Portable-Small ZIP](https://www.virustotal.com/gui/file/98a780a494bd786c51b73ae4ac4cd913bdf93c109d511ef422adcf1794e4e47c) by 2 of 66 (DeepInstinct and Elastic flagged both ZIPs). Microsoft, Kaspersky, ESET and Bitdefender found nothing. The Setup, `ClaymoreIIControl.exe` and `ClaymoreIIBridge.exe` were sent to Microsoft for a SmartScreen review.

Connect by USB cable or the 2.4 GHz dongle. You can leave the dongle plugged in while charging: the app prefers the cable when both are connected and returns to the dongle when you unplug the cable. Don't run Armoury Crate or SignalRGB alongside it; they'll compete for the keyboard.

**From source** (needs the .NET 10 SDK)

```powershell
.\build.ps1
powershell -ExecutionPolicy Bypass -File install\install-simple.ps1     # per-user; -Uninstall removes it
```

`.\build.ps1 -Release` builds the installer and both portable zips into `.\release`. It needs
[Inno Setup](https://jrsoftware.org/isinfo.php) 6.7 or newer, which installs per-user with
`winget install JRSoftware.InnoSetup --scope user`. The background helper is compiled with the `csc.exe` that ships
with Windows (.NET Framework 4.8). A release build also needs the Google Drive client file
`app\ClaymoreIIControl\Services\DriveClient.local.cs`, which is not in the repository (see
[docs/google-drive-setup.md](docs/google-drive-setup.md)); a normal `.\build.ps1` works without it.

## Explore the app

[The keyboard map](#the-keyboard-map) · [Home](#home) · [Profiles](#profiles) · [Lighting](#lighting) · [Macros & Wheel](#macros--wheel) · [Apps & Games](#apps--games) · [Focus](#focus) · [Device](#device) · [Settings](#settings)

### The keyboard map

- **Click a key** to change it right there. On Lighting, a small popup offers colour swatches, your recent colours,
  key groups (WASD, arrows, numpad, F keys, …, plus groups you save yourself) and **Follow lighting**, which gives the
  key back to the effect. On Home and Profiles, the popup first asks whether you want to change the colour or the
  macro. **Ctrl-click** or drag to pick several keys at once.
- **Badges** at the bottom corners of a key show what is set, in every keyboard style and theme:
  - a **brush badge** in the key's own colour (bottom-left) = the key has a **per-key colour**;
  - an **M badge** (bottom-right) = the key has a **macro or remap**. M1–M4 show it too.
- The **keyboard logo** (drawn as **C II**: the C is the left logo light, the II the right one) and the four **battery
  bars** next to it have their own lights. Click a bar to colour it; click the logo to choose the left light, the right
  light or both, or to give them back to the lighting (**Follow lighting**). While painting or erasing on Key Colours,
  the C and the II work like keys.
- **M1–M4** and the **numpad wheel** sit above the numpad, as on the keyboard. The wheel shows its current mode.
- The map follows your layout (ISO or ANSI) and your Windows keyboard language for the key labels. It moves the
  numpad to the side where it is attached and shows only the main keys when the numpad is removed.
- The **brush button** at the top left of the map opens Settings › Appearance (keyboard style).
- **From the keyboard:** Tab to the map, move with the arrow keys, Home / End, and press Enter or Space to click a key.

### Home

See the connection, battery and active profile at a glance, then click a key on the live map to change its colour or assignment. The map supports ISO and ANSI layouts, uses Windows keyboard labels, and shows the detachable numpad on the left, on the right or not at all.

Use **Edit Home** to add, move, resize or hide cards for quick switches, battery history, keyboard usage, macros, the focus timer and more. The **Lighting Control** card switches between **App control** and **Onboard memory**. In onboard mode the keyboard draws its own stored lighting; app macros can still run.

### Profiles

Switch between the keyboard's six slots (**1–5** and **Default**) from the app, tray or keyboard. A profile chooses a lighting **preset**, a **key set**, a wheel mode and battery lights. Presets and key sets can be shared: edit one and every profile that uses it gets the change.

- **Keyboard Memory** edits the built-in lighting that plays before sign-in or on a PC without the app. **Sync to keyboard** writes it to the six slots; the app can't read their stored settings back. **Match preset** suggests the nearest built-in effect if the board can't store the original.
- **Travel mode** writes the six lighting slots and attempts to store the active key set's simple assignments. Onboard key assignments (also those written by Travel mode) are **checked on a real Claymore II**: they work with the app closed and stay in the profile they were stored in. Typed text and recorded macros stay in the app.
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

Record a sequence in the macro editor, edit its waits and choose how often it repeats. Recording captures keys only in its own window, and left and right Ctrl, Shift, Alt and Win are recorded as separate keys. Press the macro key again to stop playback, or hold **Pause** for three seconds to turn macros and key assignments off; hold it again to turn them back on. You can also block **Alt + Tab** or **Alt + F4** per profile.

Set the wheel to volume, vertical or horizontal scroll, zoom, screen brightness or custom up/down macros. Use M3 to cycle modes or hold M4 for a temporary mode; both controls can be reassigned. Screen brightness control is **unverified** on supported DDC/CI monitors and laptop displays.

<details>
<summary>See the key assignment editor</summary>

![Macros & Wheel Keys tab showing the shared key-set selector and the Key Assignments list on the right](docs/screenshots/macros.png)

*The Key Assignments list shows what each assigned key does and opens it for editing.*

</details>

### Apps & Games

Give a program its own lighting and controls while it's in front. Choose **Add game or app**, then pick an open program from the list, type its name or browse to it. The rule can switch to one of the six profiles or use a separate app-only profile with its own preset, key set and wheel mode. Your previous profile returns when you leave the program, and the rule doesn't rewrite the keyboard's onboard profiles.

### Focus

Turn the F-row into a Pomodoro countdown without changing the rest of the keyboard. The defaults are 25 minutes of focus, a 5-minute break and a 15-minute break after four sessions; all are adjustable. Pick colours, end-of-phase flashes and sounds, or control the timer from the tray, a Home card, Windows notifications or assigned keys.

The optional session log stays on your PC and can be cleared or disabled. **Lock me in** brings an allowed work app back during a focus session, with an **Allow 5 min** pause when you need it. New installs start with these extras off.

### Device

- **Overview:** See the connection, reported charge, battery lights and firmware versions. Set separate idle lighting timers for cable and wireless use, turn lights off when the PC sleeps or shuts down, use **Dongle pairing…** if the keyboard loses its pairing, and **Retry connection** if the dongle link gets stuck. The app links to ASUS's updater and can release the keyboard while it runs; it does not download or flash firmware itself.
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

- **General:** Start lighting at sign-in, after a 5–60 second delay, or not at all. Choose whether the window closes or minimises to the tray, and whether the tray icon starts at sign-in. **Let go of stuck keys** (on by default) releases a key that stays pressed because the dongle lost its release. Check for updates manually or opt into automatic checks; installation still needs your click.
- **Features:** Enable Focus Timer, Lock Me In, Google Drive Backup or Notification Light as needed. Disabled features don't run in the background. An optional pop-up shows profile changes.
- **Backup:** Save your settings to a local ZIP or restore selected parts of a backup. Optional Google Drive backup uses browser sign-in and only accesses the app's own backup folder. Any Google account can connect; until Google finishes checking the app's branding, its sign-in page may not show the app's name and logo.
- **Appearance:** Choose from seven window themes and five keyboard-map styles. Follow Windows light or dark mode, pick an accent, and choose side or top navigation.
- **Language:** The app comes in **12 languages**: English, Deutsch, Türkçe, Русский, Français, Español, Italiano, Português (Brasil), Polski, 日本語, 한국어 and 中文（简体）. Change it under **Appearance** and restart the app. The AI-assisted translations are being checked; wording fixes are welcome.
- **About:** Find the version (also shown at the bottom of the page list), project links, privacy information and third-party notices.

## What's new

- **1.24:** a cleaner look everywhere (one set of text sizes, calmer cards, new switches and tab strips, **Paper** and
  **Mono** themes); the version always shows at the bottom of the page list; the status card at the bottom left is one
  button with the battery %, a bar and the time left; Home has a fixed board (move cards with a grip or the arrow
  keys, a ⋯ menu per card); redrawn battery charts and Statistics (zoom keeps the gaps); the keyboard map works from
  the keyboard and is one size on every tab; clear outlines on the logo and light bars; a new README.
- **1.23:** new keyboard map styles (Switchyard, Porcelain, Key Atlas, Signal Mosaic and a clearer 3D); a Statistics
  tab and Home card; battery charts that show when there were no readings and why.
- **1.22:** Travel mode, a PC load bar and an evening battery warning.

Older versions: [CHANGELOG.md](CHANGELOG.md).

## Sync with OpenRGB

Skip this section if you only want to light the keyboard. Claymore II Control handles the keyboard; [OpenRGB](https://openrgb.org) handles any other devices you want to sync.

1. Install or unpack **OpenRGB 1.1** from the official site. Its installer asks for admin rights; its portable ZIP does not. Neither is required to use Claymore II Control on its own.
2. In **Lighting › Effects**, choose **Add keyboard to OpenRGB** in the OpenRGB controls. The keyboard appears as an **E1.31** device using a local 21 × 7 grid.
3. Choose **OpenRGB sync** as the lighting mode. To put the keyboard in a shared layout with other devices, use OpenRGB's official **Visual Map** plugin.

For manual setup, use **OpenRGB › Settings › E1.31 Devices**: IP `127.0.0.1`, 147 LEDs, start universe `1`, start channel `1`, universe size `512`, and optionally a 21 × 7 row-major matrix. When OpenRGB stops sending, the keyboard can keep the last colours or fall back to an app effect. The E1.31 listener is local-only; another program on the same PC can send colours to it, but can't read anything back through it.

## Start with Windows

The background helper (`ClaymoreIIBridge.exe`, the small program that drives the keyboard) starts at sign-in
through a per-user scheduled task named **Claymore II Control**. That needs no admin rights and avoids Windows' startup
list, which can delay programs by up to a minute. In **Settings › General › Start keyboard lighting with Windows**, choose
**Off**, **Right after I sign in**, or **After a delay** of 5–60 seconds.

**Also put the Claymore II Control icon in the tray at sign-in** starts the app hidden in the tray. The tray icon is
needed for the battery reminders and the battery bar.

The background helper also handles sleep: the keyboard goes black when the PC sleeps or shuts down (if you want),
and the helper reopens it and re-sends the lighting when the PC wakes up.

**Wake-up on the dongle vs the cable:** on the dongle this works as it should, whatever Windows' wake setting is:
the keyboard links again by itself. On the USB cable, Windows leaves the keyboard suspended after sleep unless
**Allow this device to wake the computer** is on for it (Device Manager › Keyboards › each Claymore II entry ›
Power Management); without it, the keyboard stays dark until the cable is replugged. So if you use the cable and
don't want the keyboard to wake the PC, use the dongle instead.

## Porting to another ASUS keyboard

This app supports only the Claymore II, but many ROG keyboards speak the same command family. To adapt a fork to
yours, [PORTING.md](PORTING.md) lists every place where the Claymore II is built into the code and the path
we took to learn its protocol:

- public sources first: SignalRGB's Claymore II plugin, OpenRGB's ASUS Aura keyboard driver, ASUS's GearLink web
  configurator;
- Armoury Crate in a throwaway VirtualBox VM, with the USB traffic recorded from the host
  (`VBoxManage … usbattach … --capturefile`), one click at a time;
- the keyboard's own reports for the extra keys, and a light finder for LEDs no table lists;
- everything verified on the real keyboard, guesses marked "unverified" ([docs/protocol.md](docs/protocol.md));
- Claude Code (Opus 5.5, medium effort) as the pair programmer for reading sources, decoding captures and the code.

Nothing has been tried on another keyboard yet. Verified notes for other models are welcome as an issue.

## Known limits

- **Keyboard shortcuts and firmware:** The app can't switch **Fn + F12** (fast charging / USB passthrough). Use the keyboard shortcut. Firmware versions are compared with the ASUS versions known when the app was released, not checked online.
- **What runs onboard:** Only built-in lighting effects and simple assignments are intended for onboard use. Onboard assignments work without the app (checked, per stored profile); recorded macros, typed text, program launches and custom wheel actions need the app.
- **Battery readings:** Voltage hasn't been checked against a meter, so the resulting estimates are rough. The keyboard's exact thresholds for its own four-bar battery display are also unverified.
- **Wireless and sleep:** The dongle hasn't been tested as thoroughly as the cable. Its answer rating measures response time and missed replies, not radio signal strength (RSSI). Logs suggest the keyboard's own sleep timer expires under app control, but a timed retest is pending. The screen-off fallback for Modern Standby is also unverified on a Modern Standby laptop. **On the USB cable**, Windows can leave the keyboard suspended after the PC wakes: the lights stay off and keys don't respond until the cable is replugged. To avoid this, check **Allow this device to wake the computer** in Device Manager › Keyboards › each Claymore II entry › Power Management. The dongle doesn't need this setting: the keyboard links again by itself after wake (both checked on the keyboard).

## Help and project notes

- **Something not working?** Use **Settings › General › Save logs for a bug report…** and attach the ZIP to a [GitHub issue](https://github.com/TheGed/Claymore-II-Control/issues). Include what happened and whether you were on cable or dongle. The export excludes pressed keys, macros and typed text, and masks program names from rules and notifications. You can inspect the ZIP before sharing it.
- **Translations:** The app comes in 12 languages translated by AI, so some texts may read oddly. To fix one, open a [Translation fix](https://github.com/TheGed/Claymore-II-Control/issues/new?template=translation.yml) issue with the page, the text you saw and a better one, or edit `app/ClaymoreIIControl/Lang/<code>.json` in a pull request. The [glossary](app/ClaymoreIIControl/Lang/glossary.md) lists the word to use for each main term. Want to add a language? Open a [New language](https://github.com/TheGed/Claymore-II-Control/issues/new?template=new_language.yml) issue or see [CONTRIBUTING.md](CONTRIBUTING.md#translations).
- **Moving from Armoury Crate?** See the [comparison and test notes](docs/armoury-crate-findings.md) for what was observed and how it was checked.
- **Looking under the hood?** See the [reference](docs/reference.md) for settings files and macro syntax, the [porting guide](PORTING.md) for adapting a fork to another keyboard, [what we found out about the Claymore II](CLAYMORE-II-FINDINGS.md) (every command, what it can't do, open questions), and the [changelog](CHANGELOG.md) for release history. No other keyboard model is supported.

## Contributors

- **TheGed**: project owner, keyboard testing.
- **[Kaan88](https://github.com/Kaan88)**: code review fixes and a refreshed app look (dark keycaps, page layout).
- **Claude** (Anthropic's AI assistant, through Claude Code): wrote most of the code and documentation together with the owner.

## Credits

- Protocol knowledge comes from SignalRGB's publicly distributed Claymore II plugin and from OpenRGB's ASUS Aura keyboard driver. This project re-implements it and copies no code.
- [OpenRGB](https://openrgb.org), for the E1.31 device and sync.
- [Asus-pairing-utility-tool](https://github.com/GG-GhostGaming/Asus-pairing-utility-tool) by GG-GhostGaming, which shares ASUS's pairing utility. Watching it pair the Claymore II with its dongle showed us the pairing steps behind **Dongle pairing…** (re-implemented from our own notes; no ASUS code is copied).
- Keycap font: [Chakra Petch](https://fonts.google.com/specimen/Chakra+Petch) (SIL Open Font License).
- Everything shipped with the app and its licences: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## License

[MIT](LICENSE). The software is provided **“as is”, without warranty of any kind**. It does not change or ship firmware. Use it at your own risk; ASUS does not support it. Whether using third-party software affects your hardware warranty is up to ASUS.
