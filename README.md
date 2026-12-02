<img src="docs/logo.png" alt="Claymore II Control logo: C II" width="96" align="left">

<!-- v1.18 (user): no "#" title here: GitHub draws a line under every h1 / h2, right through the logo row -->
<h3>Claymore II Control</h3>

*Control what you own…*

<br clear="left">

A small, free replacement for Armoury Crate for the **ASUS ROG Claymore II** keyboard. It handles lighting, macros,
profiles, battery and power, and the detachable numpad. It works on its own and can also sync with
[OpenRGB](https://openrgb.org), so the keyboard joins the rest of your PC's lighting.

![Home: the keyboard map with its live lighting and what the keyboard is doing right now](docs/screenshots/home.png)

- **Keyboard only.** It never controls your other RGB devices itself; if you want them in sync, OpenRGB does that
  part (optional).
- **No administrator rights.** Installing, running and every setting are per-user. No Windows services, no kernel drivers.
- **Light.** The background helper uses about 30–40 MB of RAM and next to no CPU (measured on our test PC). You only
  need the window to change settings.
- **Private.** Key presses stay on this PC and are used only for ripples and macros. Nothing is logged or sent
  anywhere, and the app never connects to the internet, unless you turn on the optional Google Drive backup
  (then it talks only to Google, and sees only its own backup folder) or the optional update check (then it asks
  GitHub for the latest release).

In short, compared with Armoury Crate: no admin rights, no Windows services or kernel drivers, a fraction of the
memory, and features Armoury lacks: per-key colours over effects, ripples, live and music effects, a numpad wheel
with modes, battery history, a focus timer, OpenRGB sync and re-pairing the dongle. [Full comparison](#compared-with-armoury-crate).

> Unofficial. Not affiliated with, endorsed by or sponsored by ASUSTeK Computer Inc. or the OpenRGB project. ASUS, ROG,
> Claymore and Armoury Crate are trademarks of their owners and are used here only to say which keyboard this app
> works with. Use at your own risk: see [License and warranty](#license). What the app reads and sends: [Privacy](PRIVACY.md).

## Contents

- [Words the app uses](#words-the-app-uses)
- [Compared with Armoury Crate](#compared-with-armoury-crate)
- [Install](#install)
- [A tour of the app](#a-tour-of-the-app)
- [What's new](#whats-new)
- [Using it with OpenRGB](#using-it-with-openrgb)
- [Start with Windows](#start-with-windows)
- [More details: settings files, key names, macro syntax, how it works](#more-details)
- [Reporting a problem](#reporting-a-problem)
- [Porting to another ASUS keyboard](#porting-to-another-asus-keyboard)
- [Known limits](#known-limits) · [Contributors and credits](#contributors) · [License](#license)

## Words the app uses

- **Profile:** one of the keyboard's six slots (Fn + 1…5 and Default). A profile has a preset, a key set, a wheel mode
  and battery lights.
- **Preset:** a lighting look (effect or colour, speed, brightness, ripples). Profiles can share one.
- **Key set:** a named set of key jobs (remaps, macros, typed text). Profiles can share one.
- **App rule:** while a program is in front, it gets its own profile.
- **Stored on keyboard:** the six profiles' lighting kept in the keyboard itself, shown when the app isn't running.
- **Battery lights:** the logo and the four light bars at the top left that show the charge or follow the lighting.
- **Extras:** tools beyond the keyboard (focus timer, Lock me in, Google Drive backup, notification light), each one
  switched on or off in Settings › Extras.
- **Background helper:** the small program that talks to the keyboard while the app's window is closed.

## Compared with Armoury Crate

Armoury Crate is ASUS's official app for the Claymore II (and for many other ASUS devices). In November 2026 I
installed Armoury Crate 6.7.6 in a clean virtual machine, connected my own Claymore II to it (cable and dongle) and
recorded what it sends to the keyboard. Cells marked **(tested)** come from that test; numbers in brackets are
sources listed under the table.

**Installing and running**

| | Claymore II Control | Armoury Crate |
|---|---|---|
| **Admin rights** | ✅ None (per-user; "for all users" is optional) | ❌ Required: the installer asks for administrator rights |
| **What runs in the background** | ✅ One small program for your account. No Windows services, no kernel drivers | ❌ Several Windows services: Armoury Crate (or Lite) Service, ASUS Framework Service, Aura Service, ROG Live Service [1] |
| **Kernel driver** | ✅ None | ❌ AsIO3.sys, which had a privilege-escalation flaw (CVE-2025-3464, fixed June 2025) [3] |
| **Internet and account** | ✅ Never goes online unless you turn on the Google Drive backup or the update check; no account | Needs the internet to install [1]; offers sign-in with an ASUS, Google or Facebook account [1] |
| **Memory and CPU** | ✅ About 30–40 MB of RAM and next to no CPU; the tray icon is optional (about 40 MB) | ⚠️ In our Windows 11 test machine, idle with its window closed and no keyboard attached: 10 programs and services, about 200 MB of RAM in use (about 1.2 GB reserved); ours on the same machine: 2 programs, about 65 MB. Users on ASUS's forum report high memory use too [5] |
| **Download and size** | ✅ Setup.exe about 52 MB, about 160 MB installed (.NET included) | Downloads the app and its services during setup [1]; extra features (Aura Sync, macro recording) are further downloads **(tested)** |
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
| **Re-pair the dongle** | ✅ A button on Device (tested: unpaired the keyboard on purpose, then paired it again in 3 s) | ❌ Not in Armoury; ASUS has a separate Pairing Tool **(tested)** |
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

You need Windows 10 or 11 (x64). Nothing else: the installer and the portable zip bring their own .NET.

**Installer: `ClaymoreIIControl-<version>-Setup.exe`** (recommended)

1. Choose **Install for me only** (the default: no admin rights, goes to `%LOCALAPPDATA%\Programs\ClaymoreIIControl`) or
   **for all users** (Program Files; Windows asks for admin once). You can change the folder.
2. Choose when the keyboard lighting starts with Windows: right after sign-in, 30 seconds later, or not at all. Add a
   desktop shortcut if you like.
3. The last page has a short note on OpenRGB (optional) and on the keyboard's wake setting, and opens the app.

**"Windows protected your PC"?** The Setup isn't code-signed yet, so Windows SmartScreen may stop a downloaded copy.
Download it only from this project's GitHub releases page and check it first: in PowerShell,
`Get-FileHash .\ClaymoreIIControl-<version>-Setup.exe` must print the same number as `SHA256SUMS.txt` from the same
release. Then click **More info › Run anyway**.
Code signing is on its way through the SignPath Foundation's free program for open-source projects:
[Code signing policy](https://theged.github.io/Claymore-II-Control/code-signing.html).

To update, run the newer Setup.exe. Your settings and your Start with Windows choice stay as they are.
To uninstall, go to **Windows Settings › Apps › Installed apps › Claymore II Control**. It asks whether to delete your
settings too (by default it keeps them).

**Portable: `ClaymoreIIControl-<version>-Portable.zip`** (nothing installed)

Unzip it inside your own user folder (Documents, Downloads…) and run `ClaymoreIIControl.exe`; in a folder such as
`C:\Tools` other Windows accounts of the PC may be able to change its files and macros. Everything is kept in the
`Data` folder next to it, so you can move or copy the folder. **Settings › Start with Windows** adds a sign-in task that points at that folder. Turn it off
before you delete the folder.

**From source** (needs the .NET 10 SDK)

```powershell
.\build.ps1
powershell -ExecutionPolicy Bypass -File install\install-simple.ps1     # per-user; -Uninstall removes it
```

`.\build.ps1 -Release` builds the installer and the portable zip into `.\release`. It needs
[Inno Setup](https://jrsoftware.org/isinfo.php) 6.7 or newer, which installs per-user with
`winget install JRSoftware.InnoSetup --scope user`. The background helper is compiled with the `csc.exe` that ships
with Windows (.NET Framework 4.8).

> **Tip:** in Device Manager, open the keyboard's entry and turn on **Allow this device to wake the computer**.
> Without it, Windows can leave the keyboard asleep after the PC wakes up, until you replug it.

**Cable and dongle:** you can leave the 2.4 GHz dongle plugged in. When the USB cable is also connected (for example
for charging), the app uses the cable, and it goes back to the dongle when you unplug the cable.

## A tour of the app

The app has eight pages. Home, Profiles, Lighting and Macros & wheel show the same **keyboard map** with the live
lighting. The **Active profile** buttons at the top right (**1 … 5, Default**) switch the keyboard's profile. The card
at the bottom left always shows the connection (wired or wireless) and the battery.
The window can be any size from 1300 x 640 up. Texts stay one size; a wider window gives the pages more columns.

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
- The **brush button** at the top left of the map opens Settings › Appearance.

![Lighting › Per-key colours: brush badges in each key's colour, M badges on keys with a macro](docs/screenshots/lighting-per-key-colours.png)

### Home

Three questions at a glance: **At a Glance** shows whether the keyboard is connected (wired, wireless with how
good the link is, or not connected), the battery and the profile in use (with its preset, or the app rule in effect);
click one to open its page. Under it is the live keyboard map. Everything else is an optional card you add with
**Edit Home › + Add card**: the keyboard's details (numpad, lighting, app rule), the keyboard's six profiles
(**All profiles**, **Keyboard check…**), quick switches, the current preset, the battery (level and voltage), battery
history, macros, the focus timer and **Lighting control**, which decides who runs the keyboard:

- **App control** (default): the app draws the lighting (effects, ripples, OpenRGB sync, per-key colours).
  Fn + 1…5 / Default switch the app's profiles.
- **Onboard memory**: the keyboard shows only the lighting stored on it, and Fn + 1…5 / Default switch its stored
  profiles. Macros keep working.

**Edit Home** lets you arrange the cards on a three-column board where each card keeps its own height: drag
a card to move it, drag its right edge to make it one, two or three columns wide (the map card too), hide it with ✕,
add cards back with **+ Add card**, choose which **quick switches** you see (ripples, lock-key lights, macros, OpenRGB
sync, battery level on the indicator bars) or **Reset** to the standard layout. Cards from older
versions are kept: **Edit Home › My old cards** brings them back.

### Profiles

![Profiles: six cards, and every setting of the active profile below them](docs/screenshots/profiles.png)

The keyboard has six profiles: 1–5 and **Default** (the name printed on the keyboard). Claymore II Control uses those
same six. Each one is a card that shows its preset, key set, wheel mode and app rules. Click a card to switch to it.

**Edit the active profile** holds everything that belongs to one profile: its name (**Rename…**), its **preset** (all of
its lighting, see Lighting), its **key set** (see Macros & wheel), its **wheel** mode, what the four **battery bars**
show, and the effect stored in the keyboard's memory for it.

Switch profiles with the **Active profile** buttons at the top of every page, from the tray menu or with Fn + 1…5 /
Default on the keyboard. The app follows the keyboard within a few seconds. A switch the keyboard
misses while it is still loading the last one is sent again.

**Keyboard Memory** (card) edits what each profile shows when Claymore II Control isn't running: before sign-in, in the
BIOS or on another PC. It offers the keyboard's built-in effects (static, breathing, colour cycle, reactive, wave,
ripple, starry night, current, rain drop) with their colours, speed, brightness and direction. **Sync to keyboard**
writes them into the keyboard's memory. The keyboard can't report what it has stored, so changes only go from the app
to the keyboard. **Match preset** picks the nearest effect the keyboard can store for that profile's preset and
leaves a note when the preset itself can't be stored (for example a gradient).

**Travel mode…** (same card) gets the keyboard ready for a PC without the app: each profile's lighting is stored
in the keyboard, and the active key set's simple jobs (a key, a short combination, a mouse button, volume, mute or
"disabled") are written into the keyboard's own memory. Macros, typed texts and programs can't be stored there and
stay in the app. Run it again to write once more or to give the keys back to the app. (Not yet tested on the keyboard.)

**Import .rog… / Export .rog…** read and write Armoury Crate's profile files: the lighting goes into the
keyboard's memory for the active profile, together with the battery bars, sleep and power settings and the Alt + Tab
block. Armoury's key jobs and macros are not taken over (Armoury doesn't export macros either).

### Lighting

![Lighting › Effects: a preset holds all lighting and can be shared by several profiles](docs/screenshots/lighting.png)

A **preset** holds all the lighting: where it comes from, the effect, colours, ripples, per-key colours, lock-key
lights. Profiles pick a preset, so several profiles can share one, and
editing a preset changes every profile that uses it. Make new presets with **New…** or **Duplicate…**; **Rename…** and
**Delete** are there too. **New game preset…** keeps the keys a game uses (W A S D, Q E R F, 1–5, …) bright in one
colour and dims the rest. **Copy as code** turns a preset into one line of text you can send to a friend or paste on
another PC with **Paste code…**; a code holds only colours and effect settings, never names, macros or programs. The page has six tabs:
**Effects**, **Key Colours**, **Battery**, **Keyboard Logo**, **Extra Lights** and **Overview**:

- **Effects:**
  - **Lighting mode:** an **effect**, a **solid colour**, **OpenRGB sync** (with your PC) or **Off** (all
    keys dark, but per-key colours, lock-key lights, ripples and the battery bars still light up). Ripples, macros
    and the battery gauge work with all of them. The **Brightness** slider right under it is saved in the preset.
  - **Preview:** picking another preset in the list shows it on the keyboard right away, with a banner
    ("Previewing … · Back to …"). Your profile's own preset comes back when you leave the page or the tab.
  - **Colours:** effects take 1–6 colours (**+** / **−**), plus a background colour where it fits (Visor,
    Spotlight, Starry night, Rain). **Palettes…** sets all colours at once from ready-made sets of 2, 3 or 4+
    colours, and rainbow / colour cycle can use **all colours** or just yours.
  - **Effects:** breathing (one or two colours), colour cycle, rainbow wave, two-colour wave, Visor (a beam sweeping
    over a background), Spotlight (a soft spot wandering over the keys), Gradient (a still blend of two colours, no
    CPU), Aurora (slow soft bands), Fire (flames rising from the bottom row), Starry night (keys twinkling on a dim
    sky), Rain (drops falling down the columns with a trail) and Typing heatmap (keys you use often glow warmer; the
    counts stay in memory only while the effect runs and are never saved). A single colour is the **Static colour**
    source, not an effect.
  - **Music effects:** Sound meter (the lights spread from the middle as loud as your speakers play; it reads only the
    volume meter Windows shows), Equalizer bars (one bar per column, bass on the left, treble on the right, with
    falling peak dots) and Bass pulse (a glow from the middle that grows with the bass). The equalizer and bass pulse
    listen to what your speakers play, the way OBS records desktop audio: never the microphone, nothing is recorded
    or saved, and only while the effect is on.
  - Under each effect setting the app says what it does for that effect (for example "How fast the bars fall back").
    Settings an effect doesn't use are hidden, and **Reverse direction** shows only where there is a direction.
  - **Ripples:** a ring spreads from every key you press, in a colour of your choice or one that contrasts with the
    lighting, with its own speed, width, fade time, strength and brightness. Its settings fold away while ripples are
    off.
  - **Lock-key lights:** Caps, Num and Scroll Lock light up in a colour of your choice while they are on.
- **Keys & groups** (per-key colours and key groups on one tab): keys that keep their colour whatever happens: effects, OpenRGB sync, ripples and the battery
  gauge never change them; they have their own **Brightness**. Turn on **Paint keys** and click or drag over the map, or use the key popup. **Eraser** and
  **Clear all** give keys back to the lighting. Per-key colours belong to the preset.
  **Groups:** every key group as a chip (WASD, arrows, F keys, numbers, letters, numpad, modifiers, battery bars, all
  keys, and your own). Pick one and its keys are outlined on the map; click keys on the map to add or remove them.
  Then colour them all at once, give them back to the lighting, or save the pick as a group of your own (you can
  rename and delete your own groups). **Coloured now** lists what has a per-key colour: whole groups first, then the
  other keys by colour, each with **Pick** and **Follow lighting**.

  ![Lighting › Keys & groups: paint keys, key groups and what is coloured now](docs/screenshots/keys-groups.png)
- **Battery lights:** the battery level on the keys (Esc pulses red when low, or F1–F10 always show the level), and
  the keyboard's own **battery indicator** (the four bars next to the keyboard logo). It can:
  - **Show the battery level** the keyboard's own way (4 bars over 75 %, 3 bars 75–51 %, 2 bars 50–26 %, 1 bar
    25 % or less; these steps aren't published by ASUS and are still to be checked on the keyboard).
  - **Follow the lighting**, optionally with **Also show the charge**: the bars keep the lighting's colours, but only
    as many light up as the battery has.
  - Show the level **in my colours**: one colour each for 4, 3, 2 and 1 bars, with six **colour presets** (traffic
    light, classic, cool to hot, neon, pastel, colour-blind safe).
  - Be **off** (the bars stay dark).

  The steps (for example 75 / 50 / 25 %) can be changed for "follow the lighting + charge" and "in my colours".
  **Every profile has its own battery lights**.

![Battery indicator in my colours: changeable steps and colour presets](docs/screenshots/battery-indicator.png)

The **colour picker** has a colour square, hue bar, hex and RGB fields, recent colours, **colour sets** (vibrant,
neon, pastel, matte, warm, cool, earth, whites) and, for effects, **palettes**. A **★ Recommended** colour
goes with the colours you already have (for a background, a deep shade; for the Focus used-up keys, a dim colour
whose hue is far from your focus and break colours). The keyboard shows the colour live while you pick, Cancel puts
the old one back, and a double-click picks a colour at once.

![Colour picker: recommended colour, colour sets and palettes](docs/screenshots/colour-picker.png)

**Extra Lights**:
- **Evening dimming:** pick the hours (for example 23:00 until 07:00) and how bright the keyboard is then (30 % by
  default). It fades over 10 minutes at both ends and dims every light. Off by default.
- **Wheel level bar:** while you turn the numpad wheel in the Volume or Screen brightness mode, keys 1–0 show the
  level for a second (volume green to red, brightness white). It reads the Windows volume number, never sound.
- **PC load bar:** keys 1–0 (or F1–F12) show how busy the processor or how full the memory is, once a second.
  It reads only the Windows totals, never which programs run. Off by default.
- **Mic mute light:** pick a key; it glows red while the default microphone is muted, and pressing it turns the mute
  on and off. "Microphone mute on / off" is also a job for any key under Macros & wheel. It reads only the mute flag.
- **Typing language light**: a key or the keyboard logo shows which keyboard language you type in, one colour
  per language installed in Windows. It reads only the language of the window in front, never what you type.

**Overview**: every light layer in the order it is drawn (top wins): focus flash, logo / notification light,
focus timer, mic light, wheel level bar, PC load bar, lock-key lights, painted keys, light bars, battery key gauge, ripples and the
lighting itself, each with what it does now and an Edit button. Point at a key in the preview and it names the layer
that colours that key.

**Why is my keyboard dark?** (tray menu and Lighting › Overview): one sentence on the reason (sleep timer,
Lights off, brightness 0 %, evening dimming, the keyboard's stored lights, released for a firmware update, not
connected…) with a button that fixes it. Home shows the line by itself while the keyboard is dark.

### Macros & wheel

![Macros & wheel: pick a key, and the changed keys of this key set in words](docs/screenshots/keys.png)

Click a key on the map (or pick it from the list) and give it a new job. M1–M4 can have one too:

- **remap** it to another key (holding works like the real key),
- send a **key combination**, type **text**, **run** a program or open a URL,
- play a **recorded macro**: several keys with the waits between them,
- send a **media key** or a **mouse button**, or **turn the key off**.

**Store on the keyboard** writes simple jobs into the keyboard itself: another key, a mouse button, a media
key, off, or a short key combination. They then work without the app, even on another PC (not yet checked on a real
keyboard, see [Known limits](#known-limits)). **Block Alt + Tab** and
**Block Alt + F4** (per profile) keep games from being minimised or closed by accident.

**Text** can hold fields that are filled in each time the key types it: `{date}`, `{time}` (in your
Windows format), `{clipboard}` (the text you copied, up to 5,000 characters) and `{space}` (a space at the start or
end, which the settings file would otherwise drop; the app adds it for you when your text starts or ends with a space).
**Insert field…** puts one in.

**Recorded macro**: **Record or edit steps…** opens a small window. Choose **Record delays** (on = the
pauses between your presses are kept, off = the keys follow each other at once), click **Record**, press the keys and
click **Stop**. Only key presses in that window are recorded, never in other programs. Every step can then be deleted
and every wait changed; **Add a wait** adds one. **Plays** = once, 2–10 times, or again and again until the key is
pressed again. Pressing the key while the macro plays always stops it, and keys it still holds are let go. Holding
both Ctrl keys + Esc for 2 s (panic keys) stops it too.

**When held** gives a key a second job: a short tap does the normal job, holding it (200 ms by default) does
the other one, for example Caps Lock tapped = Caps Lock, held = Ctrl.

**Record** captures a key combination as you press it (Esc cancels), and **Pick a key…** lists every key, including
F13–F24 and the media keys. **Per-key colour for this key** gives a macro key a per-key colour in the same step.
**Changed keys** lists every key of the key set in words ("PageDown → remapped to Tab"); click one to edit it.

M1–M4 do nothing unless you give them a job. One of the choices is **Keyboard's own**, which keeps their media
function (previous track, next track, play/pause, mute).

- **Key sets** (at the top of the Keys tab): named sets of key jobs. Each profile uses one, and profiles can share a
  set. The **⋯** menu has **New…**, **Duplicate…** (a copy to change, for example for a second game), **Rename…**
  (profiles and app rules follow), **Reset all keys…** (every key of the set back to normal, after a warning) and
  **Delete…**. **Macros and remaps on** switches them all off at once.
- **Wheel:** per profile, the numpad wheel does Volume (the keyboard's own), Scroll, Sideways scroll, Zoom, Screen
  brightness (the monitor under the mouse over DDC/CI, or a laptop's own screen; neither tested on a screen that supports it yet) or your own up/down macros. A next-mode key
  (M3) and a hold key (M4) switch modes on the fly; both can be moved to other keys. A small note near the mouse can
  show the new mode.

### Apps & games

![Apps & games: your rules, the programs running now, and a new rule](docs/screenshots/apps.png)

Rules that switch to another profile while a game or program is in front, and back when you leave it. **Your games and
apps** lists the rules. Add one with **+ Add game or app**, from **Running now** (the programs that are open, without
Windows' own windows) or with **Browse for a program…**. Only the listed programs are watched: Windows tells the app
when the front window changes, so nothing is checked all the time and nothing is logged.

A rule can use one of the six profiles or **its own profile**: a copy of the current profile with its own preset,
key set and wheel mode, edited right in the rule. Own profiles live in the app only, so the profiles stored on the
keyboard don't change.

### Device

![Device › Overview: battery, how it is shown on the keyboard, power and firmware](docs/screenshots/device.png)

- **Overview:** the charge as the keyboard reports it, on battery or charging, cable or dongle, and the battery voltage.
  **Low-battery alert** sets the keyboard's own light warning (25 %, 50 % or never). **Re-pair dongle…**
  pairs the keyboard with its dongle again; plug in the cable and the dongle first. **Battery display** draws the keyboard logo and the four bars as on the keyboard, with their
  live colours, and says what the keys show. **Turn lights off** when the PC sleeps, shuts down or you sign out, and
  pause effects while the PC is locked or the screen is off. **Sleep and power**: lights off after a time without
  keyboard or mouse input — one time for wireless (1, 2, 3, 5 or 10 min or never; the keyboard then really sleeps 1
  minute later and only a key press wakes it) and one for plugged in (any number of minutes or never; on the cable
  the keyboard never sleeps by itself). Effects run normally until then. Power saving is stored in the keyboard and
  read back from it. **Connection** on the
  dongle: how long the keyboard takes to answer (ms) and how many answers got lost, as good / fair / weak. **Firmware**: the versions of the keyboard,
  the dongle and the numpad, compared with the latest versions ASUS had when this app version came out (no online
  check). **How to update** lists ASUS's steps, opens ASUS's forum post with the standalone update (no Armoury
  Crate needed) and lets the background helper let go of the keyboard for 30 minutes while ASUS's updater runs (the
  app never installs firmware itself). Also the keyboard's own **factory reset** (hold Fn + Esc).
- **Battery:** the level, voltage, the **app's estimate from your usage** (the only place it is shown), how fast it
  drops and the time left. **Charge reminder**: tell me to
  unplug the cable at 80 %, 90 % or full (or off), remind me to plug in at 20 %, **warn me the evening before it runs
  out** (from the hour you pick, once a day, when the time left looks shorter than a usual day), warn me if the
  charging voltage is high, and show the battery on the tray icon (a bar under the logo, as long as the real %: green, yellow below 50 %,
  red below 20 %, cyan while charging, amber at a high charging voltage). A **voltage
  chart** for 24 hours, 7 or 30 days and a list of **charges** (one row each time the cable comes out). **Record
  battery readings** lets the background helper save one reading a minute (kept 90 days, no key data); switch it off
  if you like. The reminders need the app in the tray.
- **Layout & checks:** numpad side (automatic, left or right), ISO or ANSI, key labels. **Keyboard check…** shows live
  whether Fn + 1…5 / Default, M1–M4 and the wheel are recognised.

The voltage reading hasn't been checked with a meter yet, so the estimates are rough. No command to limit charging
was found, which is why the app reminds you to unplug instead.

![Device › Battery: level and estimate, charge reminder, voltage chart and charges](docs/screenshots/device-battery.png)

### Focus

![Focus: the timer, timer keys and settings with colour presets](docs/screenshots/focus.png)

A Pomodoro timer: 25 minutes of focus, a 5-minute break, and a 15-minute break after every 4
sessions, all changeable. **Focus mode** is a switch: on, F1–F12 belong to the timer; off, they show your normal
lighting again and the timer stops (the rest of the keyboard never changes). Just switched on, all twelve keys breathe
slowly in the next phase's colour ("press Start"). While it runs, **F1–F12 count down** (F12 goes out
first, the last minute pulses); paused, the lit keys go dim and a bright spot sweeps over them and back. Colours are yours to pick (default red
focus, green break, blue long break), or one of the **colour presets**. At the end, a light of your choice **flashes** (Esc, the keyboard logo, the battery
bars, the F-row, the whole keyboard, or off) and a calm **sound** plays (singing bowl, soft bell, wind chime,
marimba or rain drops made by the app, a Windows sound or your own file; one for the end of a session, one for the
end of a break, an optional one a minute before the end, and a volume). While focus mode is on, a **Windows
notification** waits quietly in the notification centre with the time left, a progress bar and **Pause / Skip /
Focus mode off** buttons; it pops up only when a session or break ends. The **used-up keys** can be black, a colour
of your own (the picker recommends one that stands apart from your three phase colours) or your normal lighting, and the F-row has its own **brightness**. **Start the next session or break by
itself** is off by default. Focus mode, start / pause and skip also from a **Home card** (add it with Edit Home), the
**tray menu** and keys: **Timer keys** gives each job a key (start / pause, skip, short break now, long break now,
focus session now, focus mode on / off, focus mode off); **Use M1 + M2** sets the suggested pair: **M1** = start /
pause (with focus mode off it turns it on and starts), **M2** = skip, and **M1 + M2 pressed together** = focus mode
on / off (any two numpad M keys with timer jobs).
Any key can also get the job **Focus timer** in Macros & wheel. A **session log** (on this PC
only, `focus-log.csv`; can be switched off or cleared) shows this week's minutes per day and the last sessions.
**Lock me in** (Focus › Timer; it also catches minimising and closing): list the programs you work in;
while a focus session runs, another program in front, your program minimised or closed brings a "Back to work"
banner and your program comes back (opened again if it was closed). **Allow 5 min** lets it be. File Explorer, the
taskbar, Start, search and Task Manager always work; breaks and pauses are never locked. The page says whether it is
working right now. Durations and "start by itself" sit under the timer; looks, sounds, flash and the timer keys are on **Focus › Settings**.

### Settings

![Settings › Appearance: window themes and keyboard styles on the live map](docs/screenshots/settings-appearance.png)

- **General:**
  - **Start keyboard lighting with Windows:** see [Start with Windows](#start-with-windows), plus **Also put the
    Claymore II Control icon in the tray at sign-in**.
  - **When I close this window:** exit the app (the lighting keeps running) or minimise to the tray. The tray menu
    switches profile, effect and onboard profile, turns OpenRGB sync and ripples on or off, and opens the window.
  - **Battery care:** a link to Device › Battery.
  - **OpenRGB:** which OpenRGB.exe to use and which profile it starts with (see below).
  - **Updates** (off unless you or the installer turn it on): **Check for updates** at start and once
    a day, **Check now**, and **Install** when a new version is out (the setup is downloaded, its SHA-256 checked
    against the release's checksum file, then the per-user installer opens; nothing installs without your click). The
    tray menu has **Check for updates** too.
  - **More:** open the settings file or the log folder, **Save logs for a bug report…** (see
    [Reporting a problem](#reporting-a-problem)) and **Run first-time setup** again (layout, numpad side, start with
    Windows, tray icon, starting preset) and **Show the app tour** (a short walk through every page; it also opens
    once after the first-time setup).
- **Extras**: switch the tools beyond the keyboard on or off — **Focus Timer**, **Lock Me In**, **Google
  Drive Backup**, **Notification Light**. An extra that is off runs nothing in the background (no timer, hook or
  watcher); its page stays and shows a **Turn on** button. New installs start with them off; an update keeps what you
  had. **Profile Pop-up:** a see-through card at the top of the screen for 2.5 s when the profile changes (Fn + number
  or the tray): the profile, its lighting and key set, in your theme's colours. It never takes the focus or your
  clicks. Optional: also when an app rule switches the profile. Over games in exclusive fullscreen it may not show.
- **Backup**:
  - **Backup:** one zip with everything (presets, profiles, key sets, app rules, settings). **Restore…** asks which
    parts to take and saves a backup of your current settings first. **Google Drive** (optional, off
    until you connect): sign in with Google in your browser; **Back up now**, **Restore from Drive…** and **Back up
    once a day** (only when something changed, keeps the last 10). The app can see only its own folder "Claymore II
    Control backups" in your Drive, the access is stored encrypted for your Windows account, and **Disconnect**
    removes it. *While the project's Google sign-in is still in Google's testing stage, only invited Google accounts
    can connect.*
- **Appearance:** seven **window themes** (Windows, which follows dark/light mode and your accent colour; Graphite,
  Midnight, Ember, Aurora, Paper, Mono) and five **keyboard styles** for the map (3D, Neon line, Glass, Ink,
  Minimal), shown on your real map with its live lighting. Also the accent colour, the page list (side or
  top) and the tab style.
- **Language** (Settings › Appearance): English, Türkçe, Deutsch, Français, Español, Português (Brasil),
  Русский, 中文（简体）, 日本語, 한국어, Polski, Italiano. By default the app follows the Windows display language (English
  when Windows uses another one); **Restart now** switches. The installer follows the Windows language too (its wizard
  has no Chinese, so it is in English there). The translations were made by AI and are being checked: wording fixes
  are welcome.
- **About**: why the app exists, what it stands for, links to the GitHub page, the privacy note, the
  licence, the third-party notices and the issue list, and the version numbers with the "unofficial" line.

## What's new

- **1.22:** **Travel mode** writes each profile's lighting and the simple key jobs into the keyboard for PCs
  without the app; a **PC load bar** on 1–0 or F1–F12; a warning **the evening before the battery runs out**; sharper,
  even text everywhere (the two strokes of "II" are the same now); bigger, centred labels on the keyboard map (numpad
  numbers in the middle, their second job below, a larger wheel label); long battery times as "6 d 23 h"; labels that
  were cut off in Turkish fixed; new screenshots.
- **1.21:** the background helper's own notes (panic keys, wheel hints) in your language; a typed text can start or
  end with a space (`{space}`, added for you); a keyboard connection that finishes too late no longer leaves the lights
  half set up; `[debug] read_only` for trying the code on another keyboard; with "When the PC sleeps" on, the keys also go dark
  when the screen has been off for a minute (for laptops that never report sleep); every preset shows at once on the
  first-run window; a shorter README with a glossary, the
  full history in `CHANGELOG.md` and the details in `docs/reference.md`.
- **1.20:** fixes from a full review after going public: restoring a backup lists every key that opens a program,
  types text, plays recorded steps or presses a key combination (all unticked); a remapped key never stays held down
  (settings change, sleep, pause); the background helper restarts its work after an error and puts its key hook back
  after sleep (not yet tested on the keyboard); updates download without GitHub tools and show how far they are;
  "Connecting…" instead of "not running" while the app starts; "macro set" is now **key set**; the bridge is called
  the **background helper**; privacy pages list everything that is stored.

Older versions: [CHANGELOG.md](CHANGELOG.md).

## Using it with OpenRGB

OpenRGB is optional. With it, one effect can travel across the keyboard and the rest of your PC (fans, RAM,
motherboard). OpenRGB 1.1 has no Claymore II driver, so the keyboard joins OpenRGB as an **E1.31 device** (a standard
lighting protocol; here it never leaves your PC) and Claymore II Control passes the colours on to the keyboard.

1. **Install OpenRGB 1.1** from [openrgb.org](https://openrgb.org). The official installer asks for admin once; that
   prompt belongs to OpenRGB's installer, not to this project. The portable zip needs none.
2. **Lighting › Effects › OpenRGB › Add keyboard to OpenRGB.** This adds the device (21 x 7 grid, 147 LEDs) through
   OpenRGB's local SDK server, which the official OpenRGB service runs. **Remove from OpenRGB** undoes it.
   By hand: OpenRGB **Settings › E1.31 Devices**, IP `127.0.0.1`, LEDs `147`, start universe `1`, start channel `1`,
   universe size `512`, optionally a 21 x 7 matrix, row-major.
3. **Lighting source › OpenRGB (sync with your PC).** Optionally, put the keyboard into an OpenRGB **Visual Map**
   layout (an official plugin) with your other devices.

**When OpenRGB isn't sending**, the keyboard keeps the last colours (dark after a restart) or shows your effect.

**Settings › OpenRGB:** the app finds OpenRGB.exe by itself (from your OpenRGB sign-in task, the Start menu or the
usual folders); **Browse…** lets you pick it yourself. **Start with profile** loads the same profile as your OpenRGB
sign-in task, so **Open OpenRGB** never opens an empty Effects tab. If OpenRGB is already running, even hidden in the
tray, it is brought to the front instead of starting twice.

Don't run Armoury Crate or SignalRGB at the same time: they fight over the keyboard.

## Start with Windows

The background helper (`ClaymoreIIBridge.exe`, the small program that drives the keyboard) starts at sign-in
through a per-user scheduled task named **Claymore II Control**. That needs no admin rights and avoids Windows' startup
list, which can delay programs by up to a minute. In **Settings › Start keyboard lighting with Windows**, choose
**Off**, **Right after I sign in**, or **After a delay** of 5–60 seconds.

**Also put the Claymore II Control icon in the tray at sign-in** starts the app hidden in the tray. The tray icon is
needed for the battery reminders and the battery bar.

The background helper also handles sleep: the keyboard goes black when the PC sleeps or shuts down (if you want),
and the helper reopens it and re-sends the lighting when the PC wakes up.

## More details

[docs/reference.md](docs/reference.md) has the settings files, key names and macro syntax, why the app works the way it does, how it works inside (the background helper, ports, files), and how to put your own logo on the keyboard map.

## Reporting a problem

Open **Settings › General › More › Save logs for a bug report…**, save the zip and attach it to a
[GitHub issue](https://github.com/TheGed/Claymore-II-Control/issues) with a few words on what happened.

The zip holds a short summary (app and service version, Windows version, cable or dongle, firmware, numpad side, app
or onboard control), the logs of the background helper and the app, and your settings. It never holds pressed keys, macros,
typed text or the keyboard check. Program names from your app rules are shown as `app1.exe`, `app2.exe`…, apps that sent notifications as
`notify1`, `notify2`… and your user
folder as `%USERPROFILE%`. You can open the zip and read every file before you send it.

## Porting to another ASUS keyboard

This app supports only the Claymore II, but many ROG keyboards speak the same command family. To adapt a fork to
yours, [docs/porting.md](docs/porting.md) lists every place where the Claymore II is built into the code and the path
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

- Fn + F12 (fast charging / USB passthrough) can't be switched from the app; ASUS only offers it as a keyboard
  shortcut.
- Only simple key jobs can be stored on the keyboard (one key, a mouse button, a media key, off, a short
  combination); text, programs and the wheel run in the app. Storing on the keyboard is not yet
  checked on a real keyboard.
- No command to limit charging is known; the app can only remind you to unplug.
- The battery voltage and the estimates from it are not yet checked with a meter.
- The 2.4 GHz dongle hasn't been tested as thoroughly as the cable yet.
- The keyboard reports no signal strength (RSSI); the connection quality is the answer time and lost answers of the
  app's status questions, with thresholds of our own.
- Whether the keyboard's own sleep timer now runs out while the app is in control: the logs point to yes, a timed
  test on the keyboard is still to do.
- Laptops with Modern Standby (most new ones) don't tell programs that they go to sleep, only that the screen went
  off. So with Device › Lights Off › "When the PC sleeps" on, the keys also go dark once the screen has been off for a
  minute with no input (on a desktop too, whenever the monitor turns itself off), and light up again with the screen.
  Not yet checked on a Modern Standby laptop.
- The Setup isn't code-signed yet (see Install).
- Installed "for all users": the uninstaller runs as the administrator, so it can't remove another Windows user's
  tray startup entry or settings folder. Turn off Settings › Start with Windows in each account before uninstalling
  (a leftover entry only points to a missing file and does nothing).
- Any program on this PC can send colours to the OpenRGB port (5568, E1.31 has no sign-in). The port listens on this
  PC only (127.0.0.1), nothing is read back through it, and all it can do is paint the keys.
- Only the Claymore II is supported (see [Porting to another ASUS keyboard](#porting-to-another-asus-keyboard)).

## Contributors

- **TheGed**: project owner, keyboard testing.
- **[Kaan88](https://github.com/Kaan88)**: code review fixes and a refreshed app look (dark keycaps, page layout).
- **Claude** (Anthropic's AI assistant, through Claude Code): wrote most of the code and documentation together with
  the owner.

## Credits

- Protocol knowledge comes from SignalRGB's publicly distributed Claymore II plugin and from OpenRGB's ASUS Aura
  keyboard driver. This project re-implements it and copies no code.
- [OpenRGB](https://openrgb.org), for the E1.31 device and sync.
- [Asus-pairing-utility-tool](https://github.com/GG-GhostGaming/Asus-pairing-utility-tool) by GG-GhostGaming, which
  shares ASUS's pairing utility. Watching it pair the Claymore II with its dongle showed us the pairing steps behind
  **Re-pair dongle…** (re-implemented from our own notes; no ASUS code is copied).
- Keycap font: [Chakra Petch](https://fonts.google.com/specimen/Chakra+Petch) (SIL Open Font License).
- Everything shipped with the app and its licences: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## License

MIT, see [LICENSE](LICENSE). The software is provided **"as is", without warranty of any kind**. It never changes or
ships firmware; what it stores on the keyboard (onboard profiles, key changes, power settings) can be changed back in
the app. Still: you use it at your own risk, and it is not supported by ASUS. Whether using third-party software affects your warranty is ASUS's call, not ours.
