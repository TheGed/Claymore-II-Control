# Armoury Crate vs. Claymore II Control — findings (2026-11-25)

How Armoury Crate drives the ROG Claymore II, recorded in the **ArmouryLab** VirtualBox VM so the user's PC stays
clean. Armoury Crate 6.7.6.0, framework service 4.2.6.0, "KB plugin" 1.3.13, Device SDK 3.00.99, keyboard firmware
30.93.04, numpad 2.00.03, dongle 2.00.04. No ASUS account was used.

Raw data (outside the repo): `%USERPROFILE%\ClaymoreResearch\armoury\`
- `wired-session1.pcap`, `dongle-session1.pcap`: USB captures made by VirtualBox (`usbattach --capturefile`).
  USBPcap inside the VM failed with "Couldn't open device - 2" after the VM had been powered off.
- `timeline.txt`: what was clicked and when (same clock as the captures).
- `decoded\*.txt`: the vendor-interface traffic per step. Key-state reports were removed. The pcaps still hold the two
  wake key presses of the sleep test.
- `p1.rog` / `p1.json`: an exported Armoury profile. `screens\`: screenshots of each page.

"Verified" below means seen in the capture or on screen on the user's keyboard on 2026-11-25.

## 1. Armoury Crate features for the Claymore II (verified on screen)

| Armoury page | What it offers | Claymore II Control |
|---|---|---|
| **Profile list** | Default + Profile 1–5 (the 6 onboard slots); Duplicate, Export, Rename, Create new, Import, Sync all profiles, Reset all profiles | 6 slots, names, sync ✔. Export/import of a profile file: see section 3 |
| **Keys** | Per key: Default, Keyboard function, Mouse function, Macro, Launch an application, Open website, Multimedia, Windows shortcut, Preset input text, Disable. Also the numpad and "Media Keys" M01–M04 | Software remap / macros through the low-level hook (see section 4) |
| **Keys › Gaming mode preference** | Disable Alt + Tab, Disable Alt + F4 | see section 4 |
| **RGB Indicator** | Sync with keyboard lighting / Battery Mode | ✔ (`51 0A`) |
| **Lighting** | On/off, Static, Breathing, Color cycle, Rainbow, Reactive, Ripple, Starry Night, Quicksand, Current, Raindrop, Aura Sync (needs the "Feature Library" add-on); background Single/Off; effect colour Single/Double/Random; brightness 0/25/50/75/100 %; speed Slow/Normal/Fast | ✔ (all onboard effects, finer brightness / speed) |
| **Power** | Battery % + charging, battery notification in the taskbar, **lighting alert when the battery reaches Never / 25 % / 50 %**, sleep after 1/2/3/5/10 min / Never, power saving on/off with "turn off LEDs" or "dim LEDs" | battery, tray ring, sleep, power saving ✔; low-battery alert level: see section 4 |
| **Firmware Update** | Shows the keyboard, keypad and (on the dongle) dongle versions + "Check Update" | versions shown ✔, no updating |
| **Scenario Profiles** (header icon) | Link a profile to a program | Apps & games rules ✔ |
| **Settings › Update Center** | Armoury modules + "Device Firmware" | — |

## 2. Firmware

- **On screen:** the cable shows *Keyboard 30.93.04, Keypad 2.00.03*. The dongle shows the same two plus
  *Dongle 2.00.04*. These are the same numbers our app reads.
- **Update Center, both modes:** one row for the keyboard, "Device Firmware 30.93.04 — 2023/01/03", and *Up to date*.
  - The other dates there (2026/11/25 etc.) are the install dates of Armoury's own modules, not firmware dates.
  - **There is no row for the dongle or the numpad**, so Armoury's online check only covers the main keyboard
    firmware. Whether ASUS has newer dongle or numpad firmware at all is unknown.
- **Online check:** the first check over the dongle said "Unable to retrieve updates"; the retry said *Up to date*.
  So the user's doubt was fair: one check can fail without anyone noticing.
- **ASUS support page:** [ROG Claymore II helpdesk](https://rog.asus.com/keyboards/keyboards/aura-rgb/rog-claymore-ii-model/helpdesk/).
  - No stand-alone firmware download was found. ASUS's forum moderators say firmware comes only through Armoury Crate.
  - Forum threads say the update needs the cable (wired mode).
  - One forum report says Fn + F12 (USB passthrough) stopped working after a firmware update.
- **Nothing was flashed.**

## 3. Profile export / import (`.rog`)

- **Verified format:** "Export" writes `<name>.rog`, which is `base64( urlencode( JSON ) )`; there is no encryption
  or signature. Example: `p1.json` (33 kB → 14.6 kB JSON).
- Top level: `deviceType "2"`, `modelName "MA02"`, `swProfileName`, `buttons`, `lighting`, `indicator`, `power`.
  - `buttons.keyList.keyfunction_<col>_<row>`: `{selectedmode, defaultKey, keydata_1..3}`. There are 109 keys, and
    `defaultKey` is a key code of Armoury's own. `buttons.gammingMode`: `{alttab, altf4, fan}`.
  - `lighting`: `switchStatus` + `previousSetting` per effect id: `effectID, colorType, backgroundType,
    backgroundColor{r,g,b}, brightness (0–4), speed (0–2), direction, pattern{colors…, separates[location, r,g,b]}`.
  - `indicator.effectMode` (1 = battery). `power`: `timeToSleep` (minutes), `lowPowerMode` (25), `powerSaving`,
    `powerSavingMode` (1 = LEDs off), plus read-only values (`powerStatus` = battery %, `chargingStatus`).
- Armoury warns that macros and "launch an application" targets are **not** in the file.
- **Can we use it?**
  - **Import: yes, easily.** The lighting, indicator and power parts map one-to-one to what we already store.
  - Key functions would need a mapping from Armoury's key codes to ours.
  - **Export:** possible too. It is only worth doing if users want to go back to Armoury; it needs the user's decision.

## 4. What Armoury can do that we cannot (yet)

1. **Hardware key remap, stored on the keyboard: `51 20 key 00 target` + `50 55`.** Verified on the cable
   (2026-11-25, F1 and F2):
   - Default `FF`, Disable `00`, another key = that key's id (F2 → C sent `51 20 71 00 30`), left / right mouse
     button `F0 01` / `F1 01`, Volume up `BB`, Mute `B8`.
   - Stored on the keyboard (saved with `50 55`), so it should work with no software running and on other PCs —
     not yet tested with all software closed (desk test, section 8).
   - Our app remaps in software (low-level hook) only.
   - Not tried: an Fn-layer target, and whether `25 0D` / `50 60` exist.
2. **Pairing a dongle** ("re-pair") — Armoury itself has no button for it; ASUS's separate Pairing Tool does it
   (section 6).
3. **Low-battery lighting alert level** `51 3A 00 00 pct` (0 = never, 0x19 = 25 %, 0x32 = 50 %), verified.
   - Read back in `12 01` byte [10].
   - Our app only reads it. Setting it was dropped in M4 because no command was known; now we know it.
   - Our own "Battery gauge: warn when low" on the F-keys is a separate, software feature.
4b. **Profile file:** we already back up / restore all settings as a `.zip` of our `.ini` files. Armoury's `.rog`
   is the only missing piece (import from Armoury).
4. **Profile file import/export** (section 3).
5. **Firmware update** — we only show versions. Flashing is out of scope unless the user decides otherwise.
6. **Gaming mode "Disable Alt+Tab / Alt+F4":**
   - Toggling it sent **only `50 55`** (save), no other command. So it is very likely done in software by Armoury
     (unverified).
   - We could offer the same with our hook.
7. **Which Armoury key actions live in the keyboard (verified 2026-11-25 on the wire):**
   - In the keyboard: Default, Disable, Keyboard function (one key), Mouse function (left / right button),
     Multimedia, Macro.
   - Software only: Windows shortcut, Preset input text, Open website, Launch an application. For these Armoury sets
     the key to **disabled** (`51 20 key 00 00`) and does the action itself, so they need Armoury running.
   - Our hook already covers most of the software ones: `disabled`, `key:` (single key or combo), `media:`, `text:`,
     `run:` (program or URL), `wheel:` and `focus:`.
   - **Missing in our app:** mouse buttons as a key action, and anything stored in the keyboard.
8. **Macros — stored in the keyboard (verified on the wire 2026-11-25).**
   - With the "Assistant" feature library installed, Armoury records macros (key press / release + delays, up to
     100 actions). When a macro is put on a key, Armoury writes it into the keyboard: `51 20 key 00 FF`, `51 18 01`,
     `53 key count 00` + 4 bytes per step (key id, 02 press / 01 release, delay in ms after the step), end marker `FF`,
     then `50 55`.
   - The recorded delays (381 / 779 / 278 ms) arrived exactly in the packet.
   - Armoury's repeat settings (Once / Toggle / Shift / Repeatedly n) are saved in its `.GMAC` file but **were not
     sent**: the Claymore II got `51 18 01` every time.
   - Not verified: what pressing the key does (plays once?), and that it plays with no software running.
   - Details: `docs/protocol.md` → "Hardware macros".

What we do that Armoury does not: per-key live lighting and effects (ripples, sound meter, focus timer), OpenRGB sync,
app rules for macros, battery history and learned battery model, link-quality display, no admin rights.

## 5. Sleep and wake over the dongle (verified 2026-11-25, sleep set to 3 min)

- **Queries don't keep the keyboard awake.**
  - Armoury polled `12 00` / `12 01` / `12 12` about every 5 s, but the keyboard still went to sleep: 21:32:22,
    3.5 min after the last write.
  - Earlier we saw "our frames don't wake it"; this adds that status queries don't hold it awake either.
- **The dongle reports the link itself.**
  - On the vendor interface (input report on interface 1) it sends `03 81 03 00 01` when the keyboard links up (wake,
    switch to 2.4 GHz) and `03 81 03 …` when the link drops (sleep).
  - Our bridge finds this out by polling. Listening to this event would be cheaper and faster.
  - Only seen twice each way, so the exact byte that means "down" is unverified.
- **`12 00` over the dongle while the keyboard sleeps:** `12 00 00 00 04 00 02 00 00 00 00 FF` — the dongle firmware is
  still filled in, and the keyboard's fields are 0.
  - Byte [12] (with the report id) = `FF` asleep / `01` linked.
  - Right after the link comes up there is a short `… 00 00 00 01` reply with the other keyboard fields still 0.
- **Armoury's own behaviour:**
  - While the keyboard is gone it stops polling. With the cable plugged in, the dongle saw no keyboard and Armoury
    polled every 30 ms instead.
  - It starts querying again about **6 s** after the link-up event.
  - It **sends nothing on wake.** The keyboard just keeps its onboard profile.
- **When the keyboard (re)appears after a mode change** (cable → 2.4 GHz, and when the cable keyboard was attached),
  Armoury pushes its whole stored profile and saves it (`50 55`):
  - `43` (unknown, twice) → `51 00` profile → 109 × `51 20 key 00 FF` (all keys default) → `51 2C` effect → `51 0A`
    → `51 38` → `51 3A` → `51 39`.
  - This overwrote the keyboard's sleep setting (1 min → 3 min). It was set back to 1 min at the end.
- **The key press that wakes the keyboard is delivered**: the first key report arrives about 0.2 s *before* the
  link-up event.
- **For our open items:**
  - The "wheel needs ~20 s / laggy profile after wake" problem is not caused by the keyboard dropping input.
  - Things to try:
    1. Wait for the link-up event.
    2. Don't send per-key frames or settings during the first seconds.
    3. Check whether the keyboard also needs ~6 s before it answers queries — we only know Armoury waits that long.
  - Unverified until tried with our bridge.

## 6. ASUS Pairing Tool (re-pair a keyboard with its dongle)

Source: https://github.com/GG-GhostGaming/Asus-pairing-utility-tool (local copy: `Asus-pairing-utility-tool-main\`,
not committed).

**What it is**
- `PairingTool.exe` 1.2.0.0 ("ASUS Pairing Tool", UI version 1.00.12, © 2021).
  - It carries a valid **Authenticode signature of ASUSTeK COMPUTER INC.** (checked 2026-11-25), so it is ASUS's own
    utility repackaged.
  - .NET Framework WPF app.
- `InterruptTransfer.dll` (unsigned, "Copyright 2017", no company) does the HID I/O.
- `Device.ini` lists 19 mice / keyboards; the Claymore II entry: `PID 0x1934`, `PID_DG 0x196B`, usage page `0xFF00`,
  usage 1.

**Licence**
- The repo has no licence file.
- Its README says "This utility is originally from ASUS".
- So it is ASUS code we may not copy or ship. We re-implement from the captured protocol only, like the rest of the
  driver.

**Run under capture in the VM (2026-11-25):**
- Cable and dongle were both attached. "Pair" → "Pairing completed" in ~2 s.
- Afterwards, with the cable unplugged, the keyboard linked over the dongle and Armoury showed all three firmware
  versions.

The full protocol is in `docs/protocol.md` → "Dongle pairing". In short:
- Both devices get `FA 00 D6 A5` (unlock).
- The keyboard makes new pairing data (`FA 20 01`), which is read back (`FA 20 02`, 16 bytes).
- That data is written into the dongle (`FA 20 03` + data), verified (`FA 20 02`) and checked (`FA 20 06`).
- The keyboard gets `FA 20 04` / `FA 20 05`; both devices get a closing `FA`.

**Proposal (needs the user's OK, not built):**
- A Device page button "Re-pair dongle…" that runs this sequence over our own HID code.
- Precondition: keyboard on the cable *and* dongle plugged in. No admin rights are needed (same HID interface as
  lighting).
- Risks:
  - A wrong sequence can leave the keyboard unpaired; the cable still works, and the ASUS tool can repair it.
  - The meaning of `FA 20 04/05` is unverified.

## 7. Read from Armoury's driver DLL (static, 2026-11-25)

`C:\Program Files\ASUS\Aac_Keyboard\AacKbHal_x64.dll` (ASUSTeK-signed) holds every keyboard command. Read with a
disassembler only (nothing copied into our code):
- Class chain from RTTI: `AacMA02` (the Claymore II device) uses `AacMA02Function` → `AacKbFunction_Support_RF` →
  `AacKbFunction_Base`. The `…_Remake` / `…_BLE` classes (with `12 03`, interface-3 events, `KB_ALIVE`) are for other
  models; this matches the captures (Armoury never sent `12 03`).
- Exact names: `43` = SwitchKeyLog (`43 00` off / `43 01` on), `41` = SwitchSync, `51 20` = ChangeKey, `51 18` =
  ChooseMacroIndex (play mode), `53` = WriteMacroFlash, `51 31` = SetPollingRate, `51 37`–`51 3A` = SetPower (only
  these four), `51 0A` = SetRgbIndicator, `12 00` = GetDeviceInfo / connection status, `12 01` = GetPowerInfo,
  `12 12` = GetMultiLayout, `51 90` / `52 90` = Set/GetFrame, `50 55` = save (SetProfile).
- Every command waits up to 1.5 s for the keyboard's echo; `FF AA` = not supported.
- Static only: `51 37`, `51 31`, `41` were never sent in our captures; their effect is unverified. `51 18` and `53`
  were later captured (section 4, item 8).

## 8. Still unverified / queued for the keyboard
- `12 12` reply `12 12 00 00 02 04` — Armoury calls the command GetMultiLayout; value unchanged in every read.
- Interrupt event `03 81 02 01 <pct>` on the cable (seen twice, `5C` = 92, `5D` = 93) — looks like a battery /
  charging report.
- Hardware remap targets other than Disable/Default; whether `51 20` changes survive a profile switch (per profile?).
- Pairing: the tool's code calls `EnterRFMode(true)` = `FA 20 04`, `CheckRFConnection` = `FA 20 06`,
  `EnterRFMode(false)` = `FA 20 05` (call order read from its IL and matched to the capture). What "RF mode" does inside
  the keyboard is not visible.
- `51 37 00 00 v` (fourth power setting): meaning unknown. Test: read `12 01` before/after, cable only.
- **Macro playback (desk test, user at the keyboard):** put a 2-key macro on a spare key with `53` (or Armoury in the
  VM), close all software, press the key in Notepad: does it type once, with the delays? Does it work on the dongle?
  Undo = `51 20 key 00 FF` + `50 55`.
- The wake timing probe (how soon the keyboard answers after a dongle link-up) was not done: it needs the dongle in
  the VM and the keyboard asleep.
