# Desk tests — every keyboard check still open

All checks that need someone at the keyboard, in the order to do them so the cables are moved as little as possible.
**How we run it:** the owner says "desk tests" in the chat; Claude gives **one step at a time**, the owner answers
pass / fail / what they saw, and Claude reads the background service's STATUS and log in the meantime where it can.
Results go into `docs/protocol.md` (hardware facts) and ROADMAP; this list is updated (✅ / ❌ + date).

Before starting: app in the tray, OpenRGB closed (or lighting source = Effect), numpad attached on the left.
Time: block A–C ≈ 30–40 min. D needs a full battery drain; E needs a sleep / restart.

## A. Cable + dongle both plugged in (wired is used)

| # | Check | Steps | Expect | Claude checks |
|---|---|---|---|---|
| A1 | Numpad firmware on the cable | Nothing to do | Device › Overview › Firmware shows a numpad version on the cable too | STATUS `numpad_fw=` |
| A2 | Onboard memory with both plugged in | Profiles › Onboard memory: give profiles 1 and 2 different effects › Sync to keyboard; switch to Onboard memory control; press Fn + 1, Fn + 2 | Keyboard shows each stored effect; app header follows | log, STATUS `profile=` |
| A3 | "Match preset" note | Give profile 3 a Gradient preset, Onboard memory › Match preset › Sync; Fn + 3 | Keyboard shows Static in the preset's colour | — |
| A4 | Back to app control | Lighting control › App control | App lighting comes back at once | STATUS |
| A5 | M1 / M2 "Nothing" | Keys: M1 and M2 = Nothing; press them while music plays | No track change | — |
| A6 | M3 "Keyboard's own" | Keys: M3 = Keyboard's own; press it | Play / pause works | — |
| A7 | Fn-row media keys | While M keys have jobs, press Fn + the F-row media keys | They still work (volume, play, next…) | — |
| A8 | Battery bars per profile | Profile 1 bars = levels, profile 2 = follow lighting; Fn + 1 / Fn + 2 | Bars change with the profile | — |
| A9 | Tray badge | Look at the tray icon while charging | Green bolt (charging) or tick (charged) | STATUS `charging=` |
| A10 | Styles on your screen | Settings › Appearance › Minimal, 3D, 3D soft | Badges readable in Minimal; 3D styles look right | — |

## B. Switching between cable and dongle

| # | Check | Steps | Expect | Claude checks |
|---|---|---|---|---|
| B1 | Cable out | Unplug the USB cable (dongle stays in) | Within ~3 s: status says Wireless, lighting continues | STATUS `usb=dongle`, log |
| B2 | Cable back | Plug the cable back in | Within ~3 s: Wired, lighting continues | STATUS `usb=wired` |

## C. Dongle only (cable out)

| # | Check | Steps | Expect | Claude checks |
|---|---|---|---|---|
| C1 | Lock-key lights | Caps / Num / Scroll Lock on and off | They light and go out at once | — |
| C2 | M keys | Press M1–M4 with a macro on one of them | Macro runs, no media action | `KEYS` counts |
| C3 | Wheel | Wheel in Scroll mode, then Volume | Scrolls / changes volume, nothing doubled | `KEYS wheel=` |
| C4 | Battery bars | Look at the 4 bars | Level in your colours | — |
| C5 | Numpad sides | Move the numpad right, then remove it, then left again | Map follows: right / "No numpad" / left, no flicker | STATUS `side=`, `sideraw=` |
| C6 | Onboard memory | Onboard memory control, Fn + 1 / Fn + 2, then App control | Same as A2 over the dongle | log |
| C7 | Selftest restore | Claude runs `tools/selftest.ps1` | Ends on the same profile as before | STATUS `profile=` |

## D. Battery (over days, while using the keyboard normally)

| # | Check | Expect |
|---|---|---|
| D1 | Bars at 3 / 2 / 1 | Below 75 / 50 / 25 % the bars drop one by one, in the level colours |
| D2 | Keyboard's own low warning | Does the keyboard draw its own warning over our bars at low charge? |
| D3 | Low reminder | "Plug in" notification at 20 % (app in the tray) |
| D4 | Battery life | Hours per charge from `battery-history.csv` (running since 2026-11-18 10:05) |
| D5 | Battery presence (on hold until the owner says) | Battery unplugged inside the keyboard, cable in: record `12 01` with and without it |

## E. Sleep, shutdown, everyday use (from the v1.5 review list)

| # | Check | Expect |
|---|---|---|
| E1 | Sleep | Keyboard goes black, lighting back after wake |
| E2 | Cancelled shutdown | Start a shutdown, cancel it (an unsaved file blocks it) — keyboard must not stay black |
| E3 | Lock (Win + L) | Effect stands still while locked, moves again after unlock |
| E4 | Ripples | Start at once on a still colour, no lag |
| E5 | Typing | Never stalls, also during an OpenRGB sync with a fast effect |
| E6 | A real game | An app rule switches the profile when the game comes to the front and back when you leave |

## F. Not testable on this PC

- Wheel "Screen brightness" (needs a DDC/CI monitor).
- Fresh-install wizard pages and migration from an old version (best on another Windows user account).
