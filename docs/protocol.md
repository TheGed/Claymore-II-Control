# ROG Claymore II — HID protocol notes

What Claymore II Control sends to the keyboard. Learned from public sources and re-implemented:

- SignalRGB's public Claymore II plugin (per-key lighting)
- OpenRGB's ASUS Aura keyboard driver
- ASUS's own web configurator code for the ROG Azoth (GearLink), which uses the same command family

Every command below was checked on a real Claymore II (firmware 30.93.04, wired, 0B05:1934).

## Where each part came from (provenance)

Only facts (byte values, ids, report layouts) were taken; no code was copied from any source. "Verified" in the
sections below means sent to / read from a real Claymore II by this project.

| Section | Source of the facts |
|---|---|
| Transport, live per-key lighting (`C0 81`), LED ids, wave / rainbow packet | SignalRGB's public Claymore II plugin; checked on the keyboard |
| Numpad side, numpad keys, wheel, Fn + number bits | Own reports read on the keyboard (0xFFC0 / consumer collection) |
| Queries `12 00` / `12 01` / `12 02`, Settings `51 38` / `51 39` / `51 0A` | OpenRGB's ASUS Aura keyboard driver + ASUS GearLink (Azoth, same command family); checked on the keyboard |
| `51 3A`, `51 20` key remap, `53` hardware macros, `43`, dongle link events | Own USB captures of Armoury Crate (2026-11-25) |
| `51 37`, `51 31`, `41`, `43`, `51 18` | Names from Armoury Crate's `AacKbHal_x64.dll` (read only); `51 37` / `51 31` / `41` / `43` tested on the keyboard 2026-12-06 (desk command `RAWSEND`) |
| Onboard profiles | OpenRGB + GearLink, checked on the keyboard |
| Software mode and battery indicator | SignalRGB plugin (hand-back) + own tests |
| Dongle pairing | ASUS's pairing utility run under USB capture |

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
| `12 00` | [5..8] firmware, little-endian (`04 93 30 00` = 30.93.04) · [9] number of onboard profiles (6) · [10] effect of the active profile · [11] active profile (1..6) · [17] numpad side (00 = left, 01 = right, FF = no numpad — verified 2026-11-14, wired). **On the cable (verified 2026-11-25):** [13..16] = 0, [18..21] = numpad firmware (`03 00 02` = 2.00.03). **On the dongle (verified 2026-11-18):** [5..8] = the dongle's firmware (2.00.04), [13..16] = the keyboard's (30.93.04); [18..21] = numpad firmware (2.00.03, numpad on the left). Reply on the dongle: `00 12 00 00 00 04 00 02 00 06 00 01 01 04 93 30 00 00 03 00 02`. (`12 04`, GearLink's keypad-info query, answers `FF AA` = not supported.) |
| `12 01` | [6] battery % · [7] sleep code · [8] power saving · [9] charging (1) · [10] low-battery level % |
| `12 02` | [6] battery indicator: 0 follows the lighting, 1 shows the battery |
| `12 12` | Armoury: **GetMultiLayout**; GearLink (Azoth) reads it as **KeyboardLayoutNation** ([5] 1 = ANSI, 2 = ISO; [6] nation, 4 = UK). **On the Claymore II it is NOT the layout (2026-12-06):** on the cable it read `02 04` while a remap (Pause → F12) was stored on the keyboard and `00 00` after the owner removed it (five reads over a minute); 2026-11-25 Armoury captures (after hardware remaps) also `02 04`. Over the dongle `00 00`. Later the same day `00 00` also with a remap stored, after power switch off / on, a dongle → cable switch, the keyboard drawing its own battery bars and during the charging animation (desk test AD8): not remaps, not the battery. Meaning unknown; not used. A v1.25 "ISO / ANSI from the keyboard" build was taken back out the same day |
| `12 13` | **KeyboardNationId** (GearLink name): all zeros on cable and dongle (not set on this keyboard) |

**Full read-only sweep `12 00`…`12 FF` (v1.25, 2026-12-06, desk command `QUERYRAW`, owner's keyboard, cable then
dongle):** only `12 00`, `01`, `02`, `12`, `13` answer. On the **cable** every other query gets **no reply at all**; over
the **dongle** the dongle answers **`FF AA`** (not supported) for every other one (a few first went silent, all gave
`FF AA` when asked again: dropped replies, not hidden queries). Names from GearLink's query list: 0 BasicInfo,
1 CurrentPower, 2 RGBMode, 3 ConnectionType, 4 KeyPadState, 5 HWInfo, 6 BLEHostLEDState, 7 WindowsLighting,
8 AutonomousModeState, 0x12 KeyboardLayoutNation, 0x13 KeyboardNationId, 0x14 FWInfo, 0x15 PollingRate, 0x16 WDLState;
the Claymore II has only the first three and the two layout ones. **The `12` (Get) family is fully mapped.** Side
facts from the sweep: on the cable `12 01` [11] = [6] again (battery %), [12..13] = voltage; `12 02` [6] = 0 while the
app draws the battery bars.

Reading a profile's stored lighting (`25 0E`) is not supported (`FF AA`). Onboard sync is therefore one-way.

## Settings
| Command | Meaning |
|---|---|
| `51 38 00 00 t` | sleep after: 0 = 1 min, 1 = 2, 2 = 3, 3 = 5, 4 = 10 min, FF = never. Verified 2026-11-19 (cable): any other code (05, 06, 10, 80 tried) is stored as FF = never, so there is no shorter time than 1 min. On the cable the keyboard never sleeps; on the dongle it sleeps once nothing is sent (a key wakes it, our frames don't) |
| `51 39 00 00 m` | power saving: 0 off, 1 lights off, 2 dim |
| `51 0A 00 00 m` | battery indicator: 0 follows the lighting, 1 shows the battery |
| `51 3A 00 00 p` | low-battery lighting alert at p % (0 = never, `19` = 25 %, `32` = 50 % — Armoury's three choices). Verified 2026-11-25 (Armoury capture, cable). Read back in `12 01` [10]. v1.9.11: `[power] low_alert` |
| `51 20 key 00 t1 t2` | **hardware key remap** (ChangeKey), stored on the keyboard after `50 55`. **Verified 2026-11-25 (Armoury captures, cable, F2 = `71`):** Default `FF` · Disable `00` · another key = that key's id (C → `30`) · left mouse button `F0 01` · right mouse button `F1 01` · Volume up `BB` · Mute `B8`. **Desk-tested 2026-12-06 (owner, dongle):** a stored remap (F2 → C) and a stored macro (F3 → Ctrl+A) work with the app and the helper closed; a remap applies **only in the stored profile it was written to** (Fn + 2 left F2 normal). Armoury's software-only actions (Windows shortcut, preset text, open website, launch app) set the key to `00` (disabled) and are done by Armoury. Key ids = the Azoth list below (Esc `6E`, F1–F12 `70`–`7B`, A `1F`, B `32`, C `30`, Fn `9F`, M1–M4 `B4 B5 B7 B8`, numpad `5A`–`6C`) |
| `43 on` | **SwitchKeyLog** (name from Armoury's `AacKbHal_x64.dll`): `43 01` / `43 00`, the keyboard echoes both. Armoury sends `43 00` twice before its profile push. **Tested 2026-12-06 (cable, `RAWSEND`):** with `43 00` the M1–M4 and wheel bits on 0xFFC0 still arrive (owner pressed them, counters rose) and typing works: it changes nothing we use. Left at `00` (as Armoury leaves it) |
| `51 37 …` | Armoury's `SetPower` range; on ASUS mice the whole power config. **Tested 2026-12-06: `FF AA` = not supported on the Claymore II** (sent `51 37 00 00 01 00 32`, `12 01` read back unchanged) |
| `51 31 …` | **SetPollingRate** (Armoury base class). **Tested 2026-12-06: `FF AA` = not supported** |
| `41 v` | **SwitchSync** (Armoury) = OpenRGB's "allow remote control" for the first Claymore (`01` before a mode change, `03` direct mode, `00` after). **Tested 2026-12-06:** the Claymore II echoes `41 00` / `41 01`, answers `FF AA` to `02` / `03`; `41 01` changed nothing visible (our per-key frames went on). Not needed: direct frames work without it. Left at `00` |
| `51 18 mode 00 n` | **ChooseMacroIndex**. Armoury's code maps its repeat string to a mode (`"1"` → `01`, `"0"` → `03`, `"-1"` → `04`, other n → `02` + [4] = n). **On the wire (2026-11-25) the Claymore II always got `51 18 01`**, whatever repeat setting the macro had (Once / Toggle / Shift / Repeatedly 3 all tried) |
| `53 key count cont` + 4 bytes per step | **WriteMacroFlash** = hardware macro in the keyboard. **Verified on the wire 2026-11-25**, see "Hardware macros" |

Command names in bold come from disassembling Armoury's HAL (`AacKbHal_x64.dll`, class `AacMA02Function` →
`AacKbFunction_Support_RF` → `AacKbFunction_Base`, read from its RTTI). Each sends one 64-byte report and waits up to
1.5 s for the echo; `FF AA` = not supported.

All settings above are followed by `50 55` (save) when Armoury sends them.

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

## Dongle link events (verified 2026-11-25, Armoury capture, dongle)
- Over the dongle, `12 00` while the keyboard sleeps or is off: `12 00 00 00 04 00 02 00 00 00 00 FF`. The dongle
  firmware is filled in; the keyboard fields are 0; byte [12] (with report id) is `FF` (no link) vs `01` (linked).
- The dongle sends `03 81 03 00 01` when the keyboard links up (wake, or a switch to 2.4 GHz), and `03 81 03 00 00`
  when the link drops (sleep). A byte search of `dongle-session1.pcap` (2026-11-25) found "up" twice and "down" once,
  with the rest of the report zero. The report starts with `03`, like the numpad event. v1.9.11 acts on it (sends
  nothing while down, waits 6 s after up) and logs each change, which confirms the "down" byte (desk test M1).
- Status queries (`12 00` / `12 01` every ~5 s) do **not** keep the keyboard awake; it slept on time.
- The key press that wakes the keyboard is delivered (its report arrives ~0.2 s before the link-up event).
- Cable: an event `03 81 02 01 pct` came twice (pct `5C`/`5D` = the battery %); meaning unverified.

## Dongle pairing (verified 2026-11-25: ASUS Pairing Tool run under capture, re-paired successfully)
- Needs the keyboard on the **cable** (0B05:1934) and the **dongle** (0B05:196B) plugged in at the same time.
- Both are driven on the vendor interface (usage page `0xFF00`, 65-byte reports, the same one the lighting uses).
- Every command is echoed. `FF AA` = not ready / not supported.
- Order seen (K = keyboard, D = dongle), about 2 s in all:

| # | To | Send | Reply / meaning |
|---|---|---|---|
| 1 | K | `FA 00 D6 A5` | echo — unlock / enter the pairing service mode |
| 2 | D | `FA 00 D6 A5` | echo |
| 3 | K | `FA 20 02` | `FF AA` the first time (not ready yet, harmless) |
| 4 | K | `FA 20 00 00 01` | echo — clear pairing data |
| 5 | D | `FA 20 00 00 01` | echo — clear pairing data |
| 6 | K | `FA 20 01` | echo — make new pairing data |
| 7 | K | `FA 20 02` | `FA 20 02` + 17 bytes of pairing data (read) |
| 8 | D | `FA 20 03` + the same 17 bytes | echo — write pairing data |
| 9 | D | `FA 20 02` | same 17 bytes back (verify) |
| 10 | K | `FA 20 04` | echo (meaning unverified) |
| 11 | D | `FA 20 06` | the 17 bytes again — "check RF connection" (name from the tool) |
| 12 | K | `FA 20 05` | echo (meaning unverified; probably "enter RF mode") |
| 13 | K, D | `FA` | echo — leave the mode |

- **The 17 bytes:** `00 01 03 32 0A 3C 14 46 1E 50 28` + 6 more bytes.
  - The run of 10/60/20/70/30/80/40 looks like a 2.4 GHz channel table (guess).
  - The last 6 bytes are probably the link address; they are not written down here.
- **Gaps between steps:** the tool waits ~150–350 ms between steps.
- **Method names in the tool:** `GetPairingData` (02), `NewPairingData` (01), `ClearPairingData` (00 … 01),
  `WritePairingData` (03), `CheckRFConnection` (06), `EnterRFMode` / `ForceFactoryMode` (04 / 05).
  - The tool also has an `EnablePairingMode` (`FA 20 07 …`, ASCII "EN_PAIR"), which is not used for the Claymore II.
- **Verified with our bridge (2026-11-26, desk test M4):**
  - Steps 1–5 + `FA` alone (clear on both) do **not** unpair: the keyboard still linked over the dongle, also after
    a power cycle.
  - Steps 1–6 + `FA` (the keyboard gets new pairing data, the dongle doesn't) **do** unpair: link down, no typing.
  - The full sequence then paired them again in about 3 s.
  - Read and write the dongle on two handles: on one synchronous handle the write waits behind the pending read.
- **Read-only check (2026-12-06, our bridge `PAIR READ`):** steps 1, 2, `FA 20 02` on K and on D, then `FA` on both.
  After the third "pairing loss" both sides held the same 17 bytes: the pairing was intact, the link was stuck. Cable out
  + dongle replug then linked at once, while a dongle replug before the read had not (seen once - the service-mode visit
  probably resets a stuck link state; unverified).
- **Re-implement from this table only:** the tool is ASUS code (see `docs/armoury-crate-findings.md` section 6).

## Not found / not used
- Fn+F12 (fast charging / USB passthrough): no command found. ASUS documents it only as a keyboard shortcut.
  2026-11-13: the Azoth's key-binding read `25 0D 00 00 <fw key lo hi>` (GearLink) answers `FF AA` (not supported) on
  the Claymore II, so the Azoth-style hardware remap (`51 20`, also allows Fn-layer bindings there) is most likely
  missing too — no way found to reach Fn+F12 without the F12 key.
  **v1.25 research (2026-12-06, nothing sent):** still no command in Armoury's HAL (`SetPower` = `51 37`–`3A` only;
  `37` is most likely the mice-style power config, see Settings), GearLink, SignalRGB or OpenRGB, and ASUS offers no
  firmware outside Armoury. Since then `51 20` was **verified** on the Claymore II (2026-11-25 / 12-06), so two cheap
  desk tests were queued (desk-tests "v1.25"): (1) GearLink names dongle sub-query 3 "PowerChargeMode" →
  read-only `QUERYRAW 12 03` / `12 00 03` — **done 2026-12-06 (cable, keyboard in USB hub mode): `12 03` and `12 04`
  get no answer at all, `12 00 03` returns the normal `12 00` reply; no charge-mode query here**; (2) store a remap
  "spare key → F12" on the keyboard and press **Fn + that key**: if the firmware applies the Fn layer after the remap,
  it toggles fast charging / passthrough (check with a phone on the passthrough port, or `12 01` [9]).
  **Done 2026-12-06, ❌:** the stored Pause → F12 works, Fn + Pause does nothing (a receiver on the passthrough port
  never dropped): the firmware's Fn layer reads the physical key before the remap. **Fn + F12 stays out of reach
  without a working F12 switch.** Side fact: the keyboard's passthrough port and the keyboard itself sit on one
  internal USB hub (Genesys 05E3:0610; keyboard = port 1, passthrough = port 2).
- Battery charge limit: no command in any source (Armoury HAL, GearLink keyboard + mouse code, SignalRGB, OpenRGB).
  GearLink's mice only have "battery type" and a full-charge light. Not available.
- Hardware macro sequences: **exist** (`53` + `51 18`, verified on the wire 2026-11-25), see "Hardware macros" below.
  Hardware key remap `51 20` **exists** (see Settings, verified 2026-11-25 from an Armoury capture); the notes below
  were written before that.

## Hardware macros (verified on the wire 2026-11-25: Armoury + its Macros add-on, cable)
Armoury writes the macro into the keyboard when a macro is assigned to a key. Captured, macro "A down, 381 ms, A up,
779 ms, B down, 278 ms, B up" on F2:
```
51 20 71 00 FF                                  key back to normal first
51 18 01                                        play mode (always 01 for the Claymore II, see Settings)
53 71 05 00  1F 02 7D 01  1F 01 0B 03  32 02 16 01  32 01 00 00  FF 00 00 00
50 55                                           save
```
- `53 key count cont`: [1] key id the macro sits on (F2 = `71`); [2] steps in this packet incl. the end marker;
  [3] 0 = first packet, 1 = following packets. At most 15 steps per packet (from Armoury's code; macros > 14 steps
  not captured).
- Step = `code flags delayLo delayHi`:
  - `code` = the key id (A `1F`, B `32` — the same ids as `51 20`, not HID usages). `FF` = end of the macro.
  - `flags` 02 = press, 01 = release. Mouse codes `E8`, `E9`, `F0`–`F2` get extra bits (from code only).
  - delay = **milliseconds to wait after this step**, 16-bit little-endian (381 = `7D 01`). Verified.
- Removing: assigning anything else to the key sends `51 20 key 00 …` (+ `50 55`); no "erase macro" command was seen.
- Armoury's macro file (`%LOCALAPPDATA%\Packages\B9ECED6F.ArmouryCrate_…\LocalState\MacroFiles\<name>.GMAC`) is
  text: `Press,A,30,65` (key name, scan code, virtual key) / `Delay,381` / `Release,…`, last line = repeat setting
  (`1` Once, `0` Toggle, `-1` Shift, n = Repeatedly n). Fixed / no delay only changes newly recorded steps.
- Limit in Armoury's editor: 100 actions per macro.
- **Not verified yet:** what the keyboard does when the key is pressed (plays once? repeats?), whether it plays with
  no software running, and the mouse-code bits.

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
