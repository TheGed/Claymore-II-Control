# Adapting Claymore II Control to another ASUS keyboard

This app is built for one keyboard, the ASUS ROG Claymore II, and this repository stays that way (one device, tested
on the real thing). Many ASUS ROG keyboards speak the same command family, though, so a fork for another keyboard is
a realistic project. This guide shows where the Claymore II is baked into the code and how to find your own
keyboard's values safely.

*Checked against the code of v2.0.1 (December 2026).*

Everything learned about the Claymore II itself (commands, tests, open questions): [CLAYMORE-II-FINDINGS.md](CLAYMORE-II-FINDINGS.md).

**Nothing here has been tried on another keyboard.** Treat every value below as "true for the Claymore II, unknown
for yours" until you have checked it on your device.

## Before you start

- **Is your keyboard already supported elsewhere?** Look at [OpenRGB](https://openrgb.org)'s supported devices
  ("ASUS Aura USB" / "ASUS Aura keyboard") and SignalRGB's public plugins. If either drives your keyboard, its
  source tells you the USB ids, the LED numbers and the packet layout. This project learned the Claymore II that way
  (see [protocol.md](docs/protocol.md), "Where each part came from").
- **Licences:** OpenRGB is GPL-2.0-or-later. Take **facts** (ids, byte values, report layouts) and write your own
  code, as this project did; copying their code would make your fork GPL. This project is MIT.
- **Your device, your risk.** Wrong commands can change stored profiles or settings. Nothing in this project writes
  firmware, and your fork shouldn't either. Most ROG keyboards have a factory reset (on the Claymore II: hold
  Fn + Esc); find yours before you send any setting.
- **No admin rights** is a rule of this project: HID access to the vendor interface works per-user on Windows. Keep
  it that way if you can.

## How we did it (the path we recommend)

The Claymore II protocol was put together from these sources, roughly in this order. Each step gave facts that the
next one checked.

1. **Public plugins and drivers first.** SignalRGB's public Claymore II plugin gave the per-key packet and the LED
   ids; OpenRGB's ASUS Aura keyboard driver gave the queries and settings (`12 00`, `12 01`, `51 38` …). Read them for
   facts, write your own code (licences above).
2. **ASUS's own web configurator.** ASUS GearLink (the browser configurator for the ROG Azoth) ships its JavaScript to
   the browser; reading it showed the same command family with ASUS's names for onboard profiles, power settings and
   the battery indicator. Check whether your model has a web configurator too.
3. **Watch Armoury Crate in a virtual machine.** Install Armoury Crate in a throwaway Windows VM (we used VirtualBox,
   "ArmouryLab"), pass the keyboard through to it, and record the USB traffic from the **host**:
   `VBoxManage controlvm <vm> usbattach <device-uuid> --capturefile session.pcap`
   (USB passthrough needs the VirtualBox Extension Pack). Click one thing at a time in Armoury and write down the
   time of each click (a `timeline.txt`), then open the capture in Wireshark and read the vendor-interface reports
   per step. Your own PC stays free of Armoury and its services. USBPcap inside the VM failed for us after a VM
   power-off; the host-side capture always worked. **Remove key-state reports** from anything you keep or share.
   The same way, run ASUS's own small tools (for us the dongle Pairing Tool) under capture.
4. **Names from ASUS's software, read only.** The command names (`ChangeKey`, `SetPower`, `WriteMacroFlash` …) came
   from looking at Armoury's keyboard driver DLL and the Pairing Tool's .NET code without running or copying them.
   Nothing of it went into our code. Whether this is allowed where you live is your call; it is optional, the
   captures alone are enough.
5. **Read the keyboard's own reports.** Keys the protocol tables don't cover (numpad M1–M4, the wheel, Fn + number)
   were found by pressing them and watching the 0xFFC0 and consumer-control reports in the bridge (the app's
   **Keyboard check** and the numpad-key learner, `LEARN ON|GET|OFF` on the pipe). Never log these reports: they are
   key presses.
6. **Find unknown lights with the finder** (step 2 below): the battery bars had no public LED ids.
7. **Verify everything on the real keyboard, and write down what is only a guess.** Every row in
   [protocol.md](docs/protocol.md) says where it came from and whether it was verified. Things that need someone at the
   keyboard go into a desk-test list ([desk-tests.md](docs/desk-tests.md)) instead of being written down as fact.
8. **An AI pair programmer.** Most of this project's code and research was done with Claude Code (Anthropic), model
   Opus 5.5 at medium effort, with the owner testing on the keyboard; a stronger model (Fable) reviewed it now and
   then, and OpenAI's GPT-6.2 designed the v1.23 / v1.24 look (keyboard styles, layout, charts) and wrote the README; from v2.0.1 it also
   reviews the code and researches questions (Windows Raw Input, the .NET installer) through the Codex command line. It works well for reading plugin / driver sources, decoding captures and keeping notes like protocol.md
   current. Give it this guide, protocol.md and DEVELOPER-MAP.md as a start, and test every command it suggests on
   your own keyboard yourself.

## Step 1: find your keyboard's USB ids and interfaces

1. Device Manager › your keyboard › Details › Hardware Ids gives `VID_0B05&PID_xxxx` (0B05 = ASUS). Note one id per
   connection (cable, 2.4 GHz dongle, Bluetooth usually has no vendor interface).
2. The lighting interface is a HID collection with **usage page 0xFF00, usage 1** and 65-byte output reports on the
   Claymore II. Other ROG keyboards often use the same; some use different report sizes.
3. First start: with your PID swapped in (step 3), build and start the app without effects or settings changes.
   Device › Overview should show "connected" and a firmware version: that comes from the read-only query `12 00`.
   **Start with `[debug] read_only = true`** in `ClaymoreIIBridge.ini` (v1.21, review PUB-9). Without it the first start
   is not read-only: besides lighting frames (not stored in the keyboard), on connect the bridge **writes** the sleep
   timer (`51 38`, always) and may write power saving, the battery indicator and the low-battery alert (`ApplyPower`,
   `bridge/Bridge.Numpad.cs`); on quit it sends the hand-back (`51 2C`, `51 00`, `HandBack` in
   `bridge/Bridge.Keyboard.cs`). With the switch, `HidWrite` sends only lighting frames (`00 C0`) and questions
   (`00 12`); every other command is dropped and named once in the log ("Read-only ([debug] read_only): not sent 51 38").
   Settings shown in the app can then differ from the keyboard: that is expected while the switch is on.
4. **Every write has a time limit** (v1.24.1): the control handle is opened twice, the second time overlapped
   (`OverlappedTwin` in `bridge/Bridge.Keyboard.cs`), and `WriteLimited` cancels a write after 1 s. A keyboard that
   doesn't answer a command (asleep, wrong report size, unsupported command) makes that write fail instead of
   freezing the bridge. Keep this when you change `HidWrite`.

## Step 2: map the LEDs

The bridge draws a 21 x 7 grid and sends each key's colour to an **LED id**:

- Packet: `00 C0 81 (0x90 − 0x0F·n) 00` + 15 × (LED id, R, G, B), 8 packets (n = 0…7) per frame
  (`bridge/Bridge.Keyboard.cs`, the loop near "pkt[1] = 0xC0"). Your keyboard may use another packet count or a
  different header: check OpenRGB / SignalRGB for your model.
- LED ids per key: `KEYS_RIGHT` / `KEYS_LEFT` in `bridge/ClaymoreIIBridge.cs` (two tables because the Claymore II
  numpad can sit on either side). The comment above them gives the key order.
- Grid position per key: `POS_RIGHT` / `POS_LEFT` (x, y pairs in the same order). Effects, ripples and OpenRGB sync
  all use these positions.
- No public table for your LEDs? The bridge has a finder for unknown lights (pipe requests `IND ROUND n` /
  `IND SHOW ids`, handled in `bridge/Bridge.Keyboard.cs`; candidate ids `IND_GUESS` in `bridge/ClaymoreIIBridge.cs`; send
  them with `tools/bridge-pipe.ps1` `Ask-Bridge`): it lights candidate ids one round at a time so you can see which
  LED is which.
  This is how the Claymore II's battery bars were found.

## Step 3: change the device ids

| What | Where |
|---|---|
| Wired / dongle PID (`1934`, `196b`) | `bridge/Bridge.Keyboard.cs`: `WiredPresent` and the `pid_` choice when opening; also `Bridge.Hardware.cs` (pairing), `Bridge.Loop.cs` (device watch) and `Bridge.RawInput.cs` (`IsClaymoreDevice`: which keyboard's presses make ripples, v2.0.1): search for `1934` / `196b` |
| Dongle interface (pairing, link events) | `bridge/Bridge.Hardware.cs` (dongle open) |
| Device name shown to the user | app texts ("Claymore II"), `install/ClaymoreIIControl.iss`, README; rename your fork |
| Key table and positions | `bridge/ClaymoreIIBridge.cs` (step 2) |
| Map drawn in the app | `app/ClaymoreIIControl/Services/KeyboardLayout.cs` (rows of keys with widths, ISO / ANSI, numpad side); the drawing itself in `MainWindow.Map.cs` (logo + light bars in `BuildLogoAndBars`, the wheel, the case), `MainWindow.MapSkins.cs` (the five keyboard styles) and `MainWindow.MapIso.cs` (the two-piece ISO Enter) |
| Logo on the map | `app/ClaymoreIIControl/Services/MapLogo.cs` (the app's own "C II"; users can drop in a `logo.svg` / `logo.png`) |
| OpenRGB device (21 x 7 matrix, 147 LEDs) | `app/ClaymoreIIControl/Services/OpenRGBClient.cs`; change the matrix if your grid differs |

## Step 4: decide what your keyboard has

Turn off or remove what your keyboard lacks. Each feature lives mostly in one place:

| Feature | Code | Claymore II facts in |
|---|---|---|
| Detachable numpad, side detection | `bridge/Bridge.Numpad.cs`, `12 00` reply byte 17 | protocol.md "Transport", "Queries" |
| Numpad side | `SetSide` in `bridge/Bridge.Keyboard.cs` | protocol.md "Queries" |
| M1–M4 keys, volume wheel | `bridge/Bridge.Settings.cs` (`SPECIAL_DEFAULTS`), `Bridge.Numpad.cs` | protocol.md "Transport" |
| Battery, sleep, power saving | `QueryBattery` / `ApplyPower` in `bridge/Bridge.Numpad.cs`, queries `12 01` | protocol.md "Queries", "Settings" |
| Battery indicator lights | `IND_FOUND` in `bridge/ClaymoreIIBridge.cs` | protocol.md "Software mode and the battery indicator" |
| Onboard profiles (6 slots) | `bridge/Bridge.Keyboard.cs`, pipe `ONBOARD …` handled in `Bridge.Keyboard.cs` (`Bridge.Loop.cs` passes it on), app `MainWindow.Onboard.cs` | protocol.md "Onboard profiles" |
| Key remap / macros stored in the keyboard | `bridge/Bridge.Hardware.cs` (`HW_IDS`, `51 20`, `53`) | protocol.md "Hardware macros" |
| Dongle re-pairing | `bridge/Bridge.Hardware.cs` | protocol.md "Dongle pairing" |
| Fn + number profile switch | `FnNumbers` in `bridge/Bridge.Numpad.cs` (report `03` bitmap) | protocol.md "Transport" |

A keyboard answers `FF AA` to a command it doesn't support: ask with a **query** (`12 xx`) first; only then try the
matching setting.

## Step 5: test without risk

- `.\build.ps1`, then run the app with `--uitest` and the bridge with `--sandbox` (simulated keyboard, see
  `tools/uitest.ps1`): the UI works without any device.
- On the real keyboard: start with lighting only (frames are not stored in the keyboard; unplugging resets them).
  Then the read-only queries. Settings and onboard writes last, one at a time, with the factory reset at hand.
- The app's **Keyboard check** window (Device page) shows which keys, M keys and wheel steps arrive.
- `tools/selftest.ps1` exercises the bridge over its pipe against a real keyboard.

## Step 6: share what you learn

- Name your fork after your keyboard (and say it is unofficial and not affiliated with ASUS).
- Protocol facts you verified are welcome here as an issue ("Protocol notes for <model>"), so other forks can find
  them. This repository itself will keep supporting only the Claymore II.
- Never post key-state reports or USB captures that contain what you typed.

See also: [DEVELOPER-MAP.md](docs/DEVELOPER-MAP.md) (how the code fits together), [protocol.md](docs/protocol.md) (every
command, with its source), [CONTRIBUTING.md](CONTRIBUTING.md).
