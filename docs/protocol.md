# ROG Claymore II — HID protocol notes

What Claymore II Control sends to the keyboard. Learned from public sources and re-implemented:

- SignalRGB's public Claymore II plugin (per-key lighting)
- OpenRGB's ASUS Aura keyboard driver
- ASUS's own web configurator code for the ROG Azoth (GearLink), which uses the same command family

Every command below was checked on a real Claymore II (firmware 30.93.04, wired, 0B05:1934).

## Transport
- HID interface 1, usage page `0xFF00`, 65-byte output reports: `00` (report id) `cmd sub argLo argHi data…`.
- Replies come back on the same interface and start with the same `cmd sub`. `FF AA` means the command isn't supported.
- Usage page `0xFFC0` sends events: `03 81 04 00 side` when the numpad moves (side: 00 left, 01 right, FF removed; it bounces between FF and the side for ~1 s while the numpad is attached — verified 2026-11-14, wired). The other reports there are key states;
  they are never logged or stored.
- **Numpad M1–M4 and wheel (verified 2026-11-12, wired):** report `03` on this interface is a bitmap of the pressed
  keys; each of these sets one bit (byte index / mask after the report id byte 0): M1 19/`08`, M2 19/`10`, M3 18/`04`,
  M4 8/`08`, wheel up 7/`04`, wheel down 6/`02`. The wheel has no press. Built into the bridge (`SPECIAL_DEFAULTS`),
  matched per bit with press/release edges. 2.4 GHz dongle: unverified.
  **Wheel steps (verified 2026-11-13, wired):** the 0xFFC0 bits change only now and then (3 edges for ~25 steps).
  Every step arrives on the consumer-control collection (usage page 0x0C, mi_02 col01, opens read-only, no admin):
  `01 00 04 00` = up, `01 00 02 00` = down, then `01 00 00 00`. Windows turns each into VK_VOLUME_UP/DOWN, which the
  low-level hook sees as INJECTED (flags 0x11). The bridge counts steps from the consumer reports and swallows those
  volume keys when the wheel has another mode (verified: scroll/zoom follow every step, volume stays put).
- **Profile switch on the keyboard:** Fn + 1…5 = profiles 1–5, Fn + 6 = profile 6 (the "default" profile).
  Verified 2026-11-12 (wired): Fn sets byte 1 / `80`; with it, 1…6 set bytes 5…10 / `04 08 10 20 40 80` in the same
  report `03` bitmap. **While per-key colours are being sent (software mode) the keyboard ignores Fn + number** — no
  profile change is reported. So in app-control mode the bridge spots Fn + number itself and sends `51 00 00 00 n`
  (counted in `KEYS fn=`). In onboard-memory mode (no frames, lighting handed back) the keyboard switches by itself
  (UNVERIFIED that it does so after the hand-back — check with the app's Keyboard check). The bridge reads the
  active profile with `12 00` every 3 s (reply byte 11).

## Lighting (live)
- Per-key colours: `C0 81 (0x90 − 0x0F·n) 00` + 15 × (key, R, G, B), 8 packets per frame.

## Queries (read only)
| Send | Reply (byte index includes the report id) |
|---|---|
| `12 00` | [5..8] firmware, little-endian (`04 93 30 00` = 30.93.04) · [9] number of onboard profiles (6) · [10] effect of the active profile · [11] active profile (1..6) · [17] numpad side (00 = left, 01 = right, FF = no numpad — verified 2026-11-14, wired). **On the dongle (verified 2026-11-18):** [5..8] = the dongle's firmware (2.00.04), [13..16] = the keyboard's (30.93.04); [18..21] = numpad firmware (2.00.03, numpad on the left). Reply on the dongle: `00 12 00 00 00 04 00 02 00 06 00 01 01 04 93 30 00 00 03 00 02`. On the cable [13..16] / [18..21]: unverified. (`12 04`, GearLink's keypad-info query, answers `FF AA` = not supported.) |
| `12 01` | [6] battery % · [7] sleep code · [8] power saving · [9] charging (1) · [10] low-battery level % |
| `12 02` | [6] battery indicator: 0 follows the lighting, 1 shows the battery |
| `12 12` | layout code |

Reading a profile's stored lighting (`25 0E`) is not supported (`FF AA`). Onboard sync is therefore one-way.

## Settings
| Command | Meaning |
|---|---|
| `51 38 00 00 t` | sleep after: 0 = 1 min, 1 = 2, 2 = 3, 3 = 5, 4 = 10 min, FF = never. Verified 2026-11-19 (cable): any other code (05, 06, 10, 80 tried) is stored as FF = never, so there is no shorter time than 1 min. On the cable the keyboard never sleeps; on the dongle it sleeps once nothing is sent (a key wakes it, our frames don't) |
| `51 39 00 00 m` | power saving: 0 off, 1 lights off, 2 dim |
| `51 0A 00 00 m` | battery indicator: 0 follows the lighting, 1 shows the battery |

## Onboard profiles
| Command | Meaning |
|---|---|
| `51 00 00 00 n` | switch to profile n (1..6; 0 wraps to 6). Ack echoes the new profile. |
| `51 2C type 00 …` | set the active profile's effect (see below) |
| `50 55` | save the current settings to the active profile (ack `50 55 00`) |

Effect types: 0 static, 1 breathing, 2 colour cycle, 3 reactive, 4 wave, 5 ripple, 6 starry night, 7 quicksand,
8 current, 9 rain drop.

**Single-packet effects** (all except wave, ripple and quicksand):

`51 2C type 00  speed bright flags FF FF  R1 G1 B1  R2 G2 B2  bgR bgG bgB`

- `flags` = (two colours ? 0x10 : 0) | (random ? 1 : 0).
- Brightness is 0..100.
- Speed is a period: bigger is slower. ASUS's 5 presets (slow → fast):

| Effect | Presets |
|---|---|
| breathing | 42 36 30 23 15 |
| colour cycle | 62 46 31 25 18 |
| reactive | 22 19 15 11 8 |
| starry night | 10 12 15 20 25 |
| current | 12 10 8 6 4 |
| rain drop | 27 23 20 17 14 |
| wave | 70 56 21 14 7 |
| ripple | 120 107 100 90 80 |

**Wave / ripple** on the Claymore II take one packet (the format SignalRGB's plugin uses):

`51 2C type 00  speed bright 00 direction 02 count  count × (location 0..100, R, G, B)`

- Up to 7 stops. For the keyboard's own rainbow, send the 7 rainbow stops from SignalRGB's plugin (in the bridge).
- Direction: 0 left→right, 2 top→bottom, 4 right→left, 6 bottom→top.
- ASUS's Azoth uses a 3-packet variant with a background colour; don't use it on the Claymore II.

## Software mode and the battery indicator
- Per-key colours (`C0 81`) put the keyboard into software mode. A profile switch doesn't end it, but any
  `51 2C` effect command does. To show the onboard lighting: send an unsaved effect, then `51 00` with the active
  profile, which reloads its saved effect.
- The battery indicator is the logo and the light bars at the **top-left of the main keyboard** (not on the numpad).
  - With `51 0A … 01` the keyboard draws the battery level on them.
  - With `… 00` they follow the lighting. Under an onboard effect the firmware colours them itself. Under per-key
    colours (software mode) they keep their last colour unless their own LED ids are written.
  - **Confirmed by the user (2026-11-12, numpad left, wired):** with the v1.3 ids below the indicator follows the
    lighting. Which of the 12 ids are the real ones, and their left-to-right order, is still unknown; the
    **Find the indicator lights** test narrows it down.
  - History: v1.2 assumed 0/8/16/24 (numpad left) and 152/160/168/176 (right); that was
    a guess and it was wrong: on the test keyboard the lights stayed on the onboard profile's colour.
  - LED id = matrix column × 8 + row. Keys use rows 0–5; the two logo LEDs are 6 and 14 (row 6, columns 0–1) and
    don't move with the numpad side. v1.3 therefore sends the bar colours to the likeliest ids — row 6 columns 2–7
    (22, 30, 38, 46, 54, 62) and row 7 columns 0–5 (7, 15, 23, 31, 39, 47) — until the app's **Find the indicator
    lights** test (Battery page) has stored the real ones in `[battery] indicator_leds`. Record the result here.
  - A frame has room for 120 LEDs (8 packets × 15): 108 keys + 12 spare slots, used for the indicator.
  - If the test finds no id, plan B (untested): tint the indicator by sending an unsaved static `51 2C` colour
    now and then; this drops software mode for a moment, so check for flicker before using it.

## Not found / not used
- Fn+F12 (fast charging / USB passthrough): no command found. ASUS documents it only as a keyboard shortcut.
  2026-11-13: the Azoth's key-binding read `25 0D 00 00 <fw key lo hi>` (GearLink) answers `FF AA` (not supported) on
  the Claymore II, so the Azoth-style hardware remap (`51 20`, also allows Fn-layer bindings there) is most likely
  missing too — no way found to reach Fn+F12 without the F12 key.
- Hardware macro sequences: no HID command found. Hardware key remap (`51 20 src… tgt…`, from the Azoth) is untested.

## Onboard macros and hardware remap (research 2026-11-18, nothing sent to the keyboard)
Sources: ASUS GearLink (the Azoth's web app) bundle, SignalRGB's Claymore II plugin, OpenRGB. Full notes outside the
repo: `%USERPROFILE%\ClaymoreResearch` + the v1.9.4 session notes. **Everything below is unverified on the Claymore II.**
- **GearLink has no HID macro command.** Its macros are `.GMAC` files kept by ASUS's local helper service (WebSocket
  on 127.0.0.1, ports 8800–8820) and bound to a key through that service (`class_id 50010003`, function `1002` =
  macro). The steps are JSON (`Step`, `Press`/`Release`, key code, delay in ms since the previous step, max 65535).
  Whether the service writes them into the keyboard or plays them on the PC is not visible; the macro modes
  (once / toggle / hold / repeat n) look like playback on the PC.
- **Key remap (Azoth):** `00 51 20 srcLo srcHi tgtLo tgtHi` (firmware key ids, 16-bit little-endian) on the
  **active** profile; no save command is sent with it. Undo: map the key to itself, or `00 50 60 00 00` (reset the
  profile's key bindings). Read: `00 25 0D 00 00 srcLo srcHi` → the Claymore II answers `FF AA` (not supported,
  verified 2026-11-13), so `51 20` is probably missing too.
- **Azoth firmware key ids** (may differ on the Claymore II): Esc 110, F1–F12 = 112–123 (F9 = 120 = `0x78`),
  Digit1–0 = 2–11, Q 17, A 31, Z 46, Space 61, Fn 159, Disabled = 0, Default = 255; Fn layer = `0x9F00 | id`.
- **Don't copy:** SignalRGB's commented-out `macroJunk()` loop sends `51 20 idx 00 00 00` for every key; if target 0
  means "disabled" it would switch keys off.
- **Next step (needs the user's OK):** record what Armoury Crate sends when it saves a macro to the Claymore II
  (Wireshark + USBPcap on a spare PC / VM), or decompile its Claymore II plug-in. First the desk tests H1–H8 and
  H14–H16 (`docs/desk-tests.md`): if the keyboard's own recorded macros survive with the bridge closed, they are
  stored onboard and a write command must exist.
