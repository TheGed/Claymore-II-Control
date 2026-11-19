# Desk tests — every keyboard check still open

All checks that need someone at the keyboard, in the order to do them so the cables are moved as little as possible.
**How we run it:** the owner says "desk tests" in the chat; Claude gives **one step at a time**, the owner answers
pass / fail / what they saw, and Claude reads the background service's STATUS and log in the meantime where it can.
Results go into `docs/protocol.md` (hardware facts) and ROADMAP; this list is updated (✅ / ❌ + date).

Before starting: app in the tray, OpenRGB closed (or lighting source = Effect), numpad attached on the left.
Time: block A–C ≈ 30–40 min. D needs a full battery drain; E needs a sleep / restart; G (sleep timer +
power saving in every lighting setup) ≈ 30 min, mostly waiting — fits after C while the dongle is in use; H (onboard macros, Fn + arrows, Win lock) ≈ 20 min, cable in.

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
| D5 | Battery presence (on hold until the owner says) | Battery unplugged inside the keyboard, cable in: record `12 01` with and without it — ✅ 2026-11-18 (cable): battery in → `[12..13]` = 4.21–4.31 V (charging), battery OUT → `[12..13]` = `00 00` every reading, while `[6]` still said 74 % and `[9]` still said charging. Raw: in `…49 02 01 01 19 49 D9 10`, out `…4A 02 01 01 19 4A 00 00` |

## E. Sleep, shutdown, everyday use (from the v1.5 review list)

| # | Check | Expect |
|---|---|---|
| E1 | Sleep | Keyboard goes black, lighting back after wake |
| E2 | Cancelled shutdown | Start a shutdown, cancel it (an unsaved file blocks it) — keyboard must not stay black |
| E3 | Lock (Win + L) | Effect stands still while locked, moves again after unlock |
| E4 | Ripples | Start at once on a still colour, no lag |
| E5 | Typing | Never stalls, also during an OpenRGB sync with a fast effect |
| E6 | A real game | An app rule switches the profile when the game comes to the front and back when you leave |

## G. Keyboard's own sleep timer and power saving (added 2026-11-18)

Device › Overview › Power (wireless). These are the keyboard's built-in settings (`51 38` / `51 39`, stored in the
keyboard), not a timer of ours. Commands verified; what the keyboard actually does with them is not. For each test:
hands off the keyboard and mouse-only use, then press a key to wake it. Write down the settings you had and set them
back afterwards.

| # | Check | Expect / write down |
|---|---|---|
| G1 | Sleep 1 min, **cable + dongle** | Do the lights go off after ~1 min on the cable, or does it stay awake (USB power)? |
| G2 | Sleep 1 min, **dongle only** | Lights off after ~1 min; a key press wakes it and our lighting comes back within a second or two |
| G3 | Our lighting keeps it awake? | In app mode the bridge sends frames all the time: does the keyboard still sleep, or do the frames count as activity? (G2 answers it; if it never sleeps, note it) |
| G4 | Sleep "Never", dongle only | Stays lit for 15+ min |
| G5 | Read-back | After each change the Power card's read-back line shows the new value (also after unplugging / replugging) |

Power saving: does the keyboard dim / turn its lights off **in every lighting setup**? Run each row twice — once
with **Dim lights**, once with **Lights off** — first dongle only, then cable + dongle (sleep timer on Never so it
doesn't fall asleep first). Note how long until it dims, and whether a key press brings the full lighting back.

| # | Lighting setup | Dim works? | Lights off works? | Cable too? |
|---|---|---|---|---|
| G6 | App, static colour | | | |
| G7 | App, moving effect (wave / aurora) | | | |
| G8 | App, ripples on a still colour | | | |
| G9 | App, fixed per-key colours over an effect | | | |
| G10 | App, battery bars shown (indicator on) — do the bars dim too? | | | |
| G11 | OpenRGB sync (OpenRGB sending a fast effect) | | | |
| G12 | Onboard memory mode (keyboard's own profile, Fn + 1…6) | | | |
| G13 | Each of the 6 onboard profiles' effects (static, breathing, colour cycle, reactive, wave…) — quick pass | | | |
| G14 | Lock keys / indicator lights (Caps Lock on) — do they stay lit while dimmed? | | | |

## H. Keyboard features we don't use yet (added 2026-11-18, see ROADMAP v1.9.4)

Claude watches the bridge log, STATUS and the learn window (0xFFC0 events) during each step. Note what the keyboard
does and whether anything shows up on the PC.

| # | Check | Expect / write down |
|---|---|---|
| H1 | **Onboard macro, recorded on the keyboard** — onboard memory mode (Device), open Notepad: Fn + Left Alt, type `a`, wait ~1 s, `b`, Fn + Left Alt, then press F9 | Does F9 now type `a` … `b` with the pause? Which light shows recording? |
| H2 | Same macro, **app mode** (app draws the lighting) | Does F9 still play it? Does our software macro on F9 (if any) win? |
| H3 | Same macro with the **bridge closed** (tray → Exit, end the bridge) | Plays → stored in the keyboard |
| H4 | Same macro after **Fn + 2, then Fn + 1** | Per onboard profile or the same in every profile? |
| H5 | Same macro **unplugged + power off/on** | Still there after a power cycle? |
| H6 | Same macro on **another device** (other PC / laptop / PS5 if you have it) | Works without any software? |
| H7 | Long macro (~20 keys) | Where does it stop? (size limit) |
| H8 | Clear it: record an empty macro on F9 (Fn + Left Alt twice, F9) | F9 back to normal? |
| H9 | **Fn + ↑ / Fn + ↓** in app mode | Anything changes? Anything in the log / learn window? |
| H10 | **Fn + ← / Fn + →** in app mode | Same |
| H11 | Fn + ↑/↓ and Fn + ←/→ in **onboard mode** | Brightness / effect change (expected); does the app's Power/STATUS see it? |
| H12 | **Fn + Win** (Win lock) in app mode | Win key blocked? Which light shows it? Anything in the log / learn window / STATUS? |
| H13 | Fn + Win again | Unlocks; same questions |
| H14 | **Hardware remap test** (Claude sends it, only while you watch): `51 20 78 00 7A 00` = F9 → F11 (Azoth key ids, a guess) | Reply `FF AA` = not supported, stop. Otherwise: does F9 now act as F11 (Notepad: nothing / browser: full screen)? |
| H15 | Undo H14: `51 20 78 00 78 00` (F9 → F9), if that fails `50 60 00 00` (reset key bindings) | F9 normal again? Other keys unchanged? Lighting unchanged? |
| H16 | After H14/H15: unplug + power off/on | F9 still normal (nothing was saved with `50 55`) |

## I. Focus mode and app rules (added 2026-11-18, v1.9.4)

First: Focus page › Timer keys › **Use M1 + M2**. Times can be set to 1 minute for quicker checks (Reset afterwards).

| # | Check | Expect / write down |
|---|---|---|
| I1 | Focus page: switch **Focus mode** on | All 12 F keys faint red, F1 breathing (every ~3 s); rest of the keyboard unchanged |
| I2 | Tap **M1** | Timer starts: F1–F12 full red, page shows Pause |
| I3 | Tap M1 again | Paused: lit keys dim + slow breathing (~4 s); tap again = resumes |
| I4 | Tap **M2** | Skips to the short break: F keys green |
| I5 | **Press M1 + M2 together** (v1.9.5, replaces "hold M1") | Focus mode off: F keys back to normal lighting, page switch off; neither M1 nor M2 runs its own job. Again = on |
| I6 | Focus mode off, tap M1 | Turns focus mode on **and** starts |
| I7 | Last minute of a phase / end of a phase | F keys pulse in the last minute; the chosen light flashes at the end + Windows notification |
| I8 | Settings › Colours: pick another focus colour | F-row uses it at once (also the ready look) |
| I9 | Home card switch + tray "Focus mode" item | Same on / off as the page |
| I10 | Same as I2–I5 on the **dongle** | Same behaviour (M keys over the dongle unverified) |
| I11 | Re-run `tools\selftest.ps1` with the app closed, without touching the PC | "app rule switches on" + "game profile switches on" PASS (failed on 2026-11-18 only because Character Map could not come to the front while the PC was in use) — ✅ 2026-11-18 (v1.9.5 build, automatic): both PASS with the PC untouched |
| I12 | Sounds (v1.9.5): ▶ next to each sound, then let a 1-minute phase end | Calm and quiet; the right sound per event; volume slider works |
| I13 | Notification (v1.9.5): focus mode on, open the Windows notification centre | One "Claymore II Control" notification: phase, time left, progress bar; Pause / Skip / Focus mode off buttons work; it pops up only at the end of a phase; gone when focus mode is off |
| I14 | Used-up keys + F-row brightness (v1.9.5) | Black / your colour / normal lighting on the passed F keys; the slider dims the F-row |
| I15 | Brightness sliders (v1.9.5): Lighting › Presets › Brightness with Effect, Static colour and OpenRGB; ripple and per-key brightness | Each dims its own part; switching source keeps the value; another preset has its own value |
| I16 | Home board (v1.9.5): Edit Home, drag a card, drag a right edge | Card follows the mouse with a shadow, others glide (not jump) to make room; width snaps to 1/2/3 columns without flicker; no stretched empty cards |
| I17 | Notification click (v1.9.5 fix): focus mode on, open the notification centre, click the notification body, then each button | Body opens the app (no Microsoft Store); Pause / Skip / Focus mode off work — ✅ 2026-11-19 (user: buttons work). Windows still folds the buttons behind the arrow (no way found to stop it); the notification is replaced silently every 10 s so it stays on top (user: keep it) |
| I19 | New effects (2026-11-19): Breathing two colours, Spotlight, Starry night, Rain, Equalizer bars, Bass pulse (play music for the last two); move each slider | Each looks right; every slider does what its line says; Reverse shows only where it works; EQ bars follow the music (bass left) |
| I18 | Lighting › Keys & groups: pick a group, colour it, check "Coloured now", press Follow lighting on a row | The group shows as one row with its colour; Follow lighting gives those keys back |
