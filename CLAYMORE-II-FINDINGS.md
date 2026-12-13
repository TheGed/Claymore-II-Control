# ASUS ROG Claymore II — what we found out

Everything this project learned about the ROG Claymore II (USB `0B05:1934` on the cable, `0B05:196B` for the 2.4 GHz
dongle): how it talks, what each command does, what it can't do, what is still a guess, and how each fact was tested.
It is written for anyone who wants to build their own tool for this keyboard (or a close relative), and for owners who
want to know what their keyboard really does.

- Byte-level detail: [docs/protocol.md](docs/protocol.md). Adapting the code to another ASUS keyboard: [PORTING.md](PORTING.md).
- Firmware tested: keyboard 30.93.04, dongle 2.00.04, numpad 2.00.03. One keyboard (the owner's, ISO with Turkish
  keycaps). Other units or firmware may differ.
- This is an unofficial project, not affiliated with ASUS. Nothing here writes or ships firmware.

**Status words used below:** **Verified** = sent to / read from the real keyboard and the effect seen. **Tested, no
effect** = the keyboard accepts it, nothing we use changes. **Not supported** = the keyboard answers `FF AA` or nothing.
**Unverified** = read in a source or seen once, not proven. **Not found** = searched for, doesn't exist as far as we can tell.

## Where the facts came from

Only facts (ids, byte values, report layouts) were taken; no code was copied.

| Source | What it gave |
|---|---|
| SignalRGB's public Claymore II plugin | Per-key lighting packets, LED ids, the wave / rainbow packet |
| OpenRGB's ASUS Aura keyboard driver | Status / power queries and settings (`12 xx`, `51 38`, `51 39`, `51 0A`), the first Claymore's `41` |
| ASUS GearLink (the browser configurator for the ROG Azoth, same command family) | Names for queries, power settings, onboard profiles, the battery indicator |
| Armoury Crate in a throwaway virtual machine, USB traffic recorded from the host | `51 3A`, hardware remap `51 20`, hardware macros `53`, dongle link events |
| Armoury's keyboard driver `AacKbHal_x64.dll`, read with a disassembler | The full list of command names Armoury knows for this keyboard |
| ASUS's dongle Pairing Tool, run under USB capture | The pairing sequence |
| Our own reads on the keyboard | Numpad side, M1–M4, wheel, Fn + number, every test in this file |

## How the keyboard shows up in Windows

| What | Ids / place | Used for |
|---|---|---|
| Keyboard on the cable | `0B05:1934`, USB composite device with interfaces MI_00–MI_03 | Everything below |
| Dongle | `0B05:196B`, same interface layout | The same commands, relayed to the keyboard over 2.4 GHz |
| Vendor interface | Interface 1, usage page `0xFF00`, 65-byte reports | All commands and their replies |
| Event collection | Usage page `0xFFC0` | Numpad side events, M1–M4 / wheel / Fn bits, dongle link events |
| Consumer collection | Usage page `0x0C` (MI_02 COL01), opens read-only without admin rights | Every wheel step (as volume up / down) |
| Keyboard's own USB hub | Genesys `05E3:0610`: port 1 = the keyboard, port 2 = the USB passthrough port on top | Fn + F12 picks fast charging or passthrough for that port (ASUS manual); the passthrough port only works in passthrough mode |

No admin rights are needed for any of it: Windows lets the signed-in user open these HID collections.

## Commands and what they do

Commands go out as `00` (report id) + `command sub args…`; the keyboard echoes the command when it accepts it and
answers `FF AA` when it doesn't.

### Lighting
| Command | What it does | Status |
|---|---|---|
| `C0 81 …` (8 packets × 15 keys) | Per-key colours, live. Puts the keyboard into "software mode" | Verified |
| `51 2C type …` | One of the keyboard's 10 built-in effects on the active profile | Verified |
| `51 00 00 00 n` | Switch to stored profile n (1–6) | Verified |
| `50 55` | Save the current settings into the active profile | Verified |
| Reading a profile's stored lighting (`25 0E`) | | Not supported: syncing profiles is one-way |

### Reading (the `12` family) — fully mapped
All 256 queries `12 00` … `12 FF` were sent on the cable and over the dongle (2026-12-06). Only five exist:

| Query | GearLink name | What it returns | Status |
|---|---|---|---|
| `12 00` | BasicInfo | Firmware (keyboard; over the dongle also dongle + numpad), number of profiles, active profile and its effect, numpad side, dongle link byte | Verified |
| `12 01` | CurrentPower | Battery %, sleep code, power saving, charging flag, low-battery alert level, battery voltage (mV) | Verified (voltage not checked against a meter) |
| `12 02` | RGBMode | Battery indicator mode: 0 follows the lighting, 1 shows the battery | Verified |
| `12 12` | KeyboardLayoutNation (Armoury: GetMultiLayout) | `02 04` twice (Armoury captures 11-25, and once on 12-06), `00 00` ever since. **Not the layout** on this keyboard, whatever GearLink says | Unverified meaning |
| `12 13` | KeyboardNationId | Always zero | Tested, no effect |

Every other `12 xx` gets no reply on the cable and `FF AA` from the dongle.

### Settings
| Command | What it does | Status |
|---|---|---|
| `51 38 00 00 t` | Keyboard sleep timer: 0 = 1 min, 1 = 2, 2 = 3, 3 = 5, 4 = 10 min, FF = never (any other value = never) | Verified |
| `51 39 00 00 m` | Power saving: 0 off, 1 lights off, 2 dim | Verified |
| `51 0A 00 00 m` | Battery indicator: 0 follows the lighting, 1 shows the battery | Verified |
| `51 3A 00 00 p` | Low-battery lighting alert at p % (0 never, 25, 50) | Verified |
| `51 20 key 00 target` | Remap a key **in the keyboard** (works with no software, only in the profile it was written to) | Verified |
| `51 18 01` + `53 …` | Store a macro in the keyboard (key presses with delays) | Verified on the wire; playback on the keyboard verified for a simple one |
| `43 00` / `43 01` | Armoury: SwitchKeyLog. Accepted; with `00` the M keys, wheel and typing still work | Tested, no effect |
| `41 00` / `41 01` | Armoury: SwitchSync (the first Claymore's "allow remote control"). Accepted, `02` / `03` not supported; per-key lighting works without it | Tested, no effect |
| `51 37 …` | Armoury: SetPower (on ASUS mice, the whole power config) | Not supported |
| `51 31 …` | Armoury: SetPollingRate | Not supported |

### Events the keyboard sends by itself
| Report | Meaning | Status |
|---|---|---|
| `03 81 04 00 side` | Numpad moved: 00 left, 01 right, FF removed (bounces for ~1 s while attaching) | Verified |
| `03 …` bitmap | Pressed M1–M4, Fn + 1…6, wheel bits (one bit each) | Verified on the cable |
| Consumer `01 00 04 00` / `01 00 02 00` | One wheel step up / down (~18 steps a full turn, no speed-up) | Verified |
| `03 81 03 00 01` / `… 00` | Dongle: keyboard linked / link lost | Verified |
| `03 81 02 01 pct` | Seen twice on the cable, `pct` = battery % | Unverified |

### Dongle pairing
Unlock both (`FA 00 D6 A5`), clear, make new pairing data on the keyboard (`FA 20 01`), read it (`FA 20 02`, 17
bytes), write it into the dongle (`FA 20 03`), check, leave (`FA`). Needs the cable **and** the dongle plugged in.
Clearing alone does not unpair; new data on one side only does. Verified (re-paired in ~3 s). `FA 20 04` / `05`
("RF mode") and `06` ("check RF connection") come from the tool's names; what they do inside is unverified.

## What the keyboard can't do (as far as we can tell)

- **Fn + F12** (fast charging ↔ USB passthrough) has no command. Tried: every `12 xx` query (no "charge mode" read),
  all of Armoury's write commands, GearLink, OpenRGB, SignalRGB. A key remapped to F12 inside the keyboard doesn't help:
  Fn + that key does nothing (tested with a receiver on the passthrough port, 2026-12-06). It needs a working F12 key.
- **Battery charge limit:** no command in any source.
- **Reading stored lighting back** (`25 0E`): not supported.
- **Firmware:** through Armoury Crate, or ASUS's own stand-alone tool from an ASUS forum post ("MA02 FW update": keyboard 30.93.04, numpad 2.00.03, dongle 2.00.04, all files signed by ASUSTeK; the keyboard switches to `0B05:1935` to be flashed). The owner re-flashed all three with it on 2026-12-06 (result 255 = success each). This app never flashes.
- **Polling rate** and the mice-style power command: not supported.
- **Waking without Windows' wake permission** (2026-12-06, permission off on every entry, PC woken with the mouse):
  on the cable the keyboard stays suspended after wake, every write times out until the cable is replugged; on the
  dongle it links again at once. Keep "Allow this device to wake the computer" on for the cable entries; an app
  without admin rights can't fix it.

## Open questions and suspicions

| Question | What we know | How to settle it |
|---|---|---|
| What is `12 12`? | `02 04` seen twice, `00 00` since. Ruled out (2026-12-06): stored remaps, the battery level, the keyboard drawing its own battery bars, the charging animation, the power switch, a dongle → cable switch | Note the keyboard's state the next time it reads `02 04` |
| Which LED ids are the battery light bars? | 12 candidate ids; the app uses 22, 30, 38, 46 and the bars follow the lighting, but which ids are real and their order is unverified | The app's "Find the indicator lights" test |
| The dongle link sometimes stays down after the cable is pulled | Seen 4 times; pairing data stays identical on both sides; replugging the dongle fixes it. **Owner, 2026-12-06:** in every port, a fully inserted dongle links only by luck, pulled out a quarter it links every time, while Windows sees it either way: most likely the antenna next to the metal port and USB 3.0's 2.4 GHz noise, or a crack inside the dongle | A USB 2.0 port, or a USB extension cable with the dongle fully in, away from metal. If it still drops fully inserted in the extension, the dongle itself is faulty. The app's "Nudge the link" (RF steps without new pairing data) runs but did not help here. **Later the same day:** the same on a USB 2.0 port at the back; fully inserted, the dongle wakes the keyboard once, then the keyboard doesn't type and the dongle drops off USB now and then (log: read error 1167, re-enumerated); a little out, all normal. Points to the dongle itself (its connector, its board, or its design: the owner thinks design, since it never worked better), not to the port or the radio. Seen on one dongle only. **Solved (owner, 2026-12-06):** contact cleaner sprayed into the dongle's plug, and it now works fully inserted. Opened up, the plug is not a normal USB plug: there is no hollow plastic tongue, and the board itself, including the area under the contact pins, carries the circuit, so dirt or a poor fit in the port's standard tongue shorts or breaks contacts. A dongle design quirk, not a fault in the keyboard, the port or our code |
| What do `FA 20 04` / `05` do? | Part of the pairing tool's closing steps | Same as above |
| Is `03 81 02 01 pct` a battery event? | Two sightings | Watch for it while charging |
| Does the battery voltage match a meter? | Readings are plausible for a Li-ion cell, except around charging: up to 4.50 V while charging, and 4.87 V (raw `07 13`) on the dongle for hours after a full charge (2026-12-13), which no cell reaches | Needs the keyboard opened; dropped (the app shows the keyboard's own %) |
| Can the power switch be read? | On the cable: no, nothing changes and the keyboard keeps running on USB power (2026-12-06). On the dongle the link simply drops | — |

## How the tests were done

- **Captures:** Armoury Crate in a VirtualBox VM, the keyboard passed through, USB traffic recorded on the host
  (`VBoxManage controlvm <vm> usbattach <uuid> --capturefile …`), one click in Armoury at a time.
- **On the keyboard:** desk commands in our background helper, off unless `[debug] desk_tests = true`:
  `QUERYRAW 12 xx` (read-only queries only) and `RAWSEND` (only `43`, `41`, `51 31`, `51 37`). Every reply and every
  change was written into [docs/protocol.md](docs/protocol.md) with the date.
- **Recovery:** holding Fn + Esc for 10–15 s resets the keyboard to factory settings (clears the stored profiles; the
  app's "Sync to keyboard" puts them back). It was never needed during these tests.
- **Rules we kept:** nothing is written as a fact until it was seen on the keyboard; key presses are never logged
  (only M-key / wheel counts); no admin rights; no firmware writes.

The full list of keyboard checks, open and done, is in [docs/desk-tests.md](docs/desk-tests.md).
