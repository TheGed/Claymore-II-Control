# Claymore II bridge — later

Goal: full keyboard control without Armoury Crate (what Armoury Crate offered), on top of the
lighting we already have.

## 1. Battery indicator driven by RGB
Armoury Crate could show the battery level on the keys. Plan: read the battery, then draw it
ourselves (e.g. F1–F10 as a gauge, or numpad tint) on top of the OpenRGB frame.
- Battery query (from SignalRGB plugin): write `00 12 01` on the 0xFF00 collection, reply:
  byte 6 = battery %, byte 9 = charging state (+1 = SignalRGB's state enum).
- Hardware "battery LED mode": `00 51 0A 00 00 01` (0x00 = back to RGB mode) — the keyboard's
  own 4-LED battery display; worth testing too.
- Decide: overlay only while a hotkey is held / on low battery / always on a few keys.

## 2. Profiles
- Armoury Crate stores onboard profiles; find the switch/select command (sniff with USBPcap +
  Wireshark while switching profiles in Armoury Crate on a spare install, or read
  OpenRGB's AsusAuraKeyboard code for related ROG boards).
- Known: `00 50 55` looks like "save/apply" (sent after setting a hardware effect).
- Hardware rainbow effect packet from SignalRGB (good fallback when no software runs):
  `00 51 2C 04 00 48 64 00 00 02 07 0E F5 00 FF 1D 00 06 FF 2B 00 FA FF 39 01 FF 00 48 FF F6 00 56 FF 78 07 64 FF 00 0D`
  then `00 50 55`.

## 3. Macros / key remapping
- `00 51 20 <key> 00 00` per key = "macro exclusive mode" (per SignalRGB comments).
- Macro key events arrive on the 0xFFC0 collection as `03 ...` reports (byte 5 non-zero) — the
  bridge already listens there for numpad attach/detach, so macro handling can hook in.
- Needs: a small config file (key -> action: keystroke, text, app launch, media), and sending
  input via SendInput. Note the bridge runs as SYSTEM in session 0 — keystrokes must be sent
  from a user-session helper (e.g. the tray side), not from the SYSTEM process.

## 4. Other Armoury Crate settings seen in the protocol
- Sleep timeout: `00 51 38 00 00 <v>` (00=1 min, 01=2, 02=3, 03=5, 04=10, FF=never).
- Power saving: `00 51 39 00 00 <v>` (00 off, 01 LEDs off, 02 LEDs dimmed).

All packets above are 65-byte output reports (report id 0) on interface 1, usage page 0xFF00.
Treat everything except lighting/battery-read as untested.
