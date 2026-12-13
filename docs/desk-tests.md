# Desk tests — every keyboard check still open

All checks that need someone at the keyboard, in the order to do them so the cables are moved as little as possible.
**How we run it:** the owner says "desk tests" in the chat; Claude gives **one step at a time**, the owner answers
pass / fail / what they saw, and Claude reads the background service's STATUS and log in the meantime where it can.
Results go into `docs/protocol.md` (hardware facts) and ROADMAP; this list is updated (✅ / ❌ + date).

Before starting: app in the tray, OpenRGB closed (or lighting source = Effect), numpad attached on the left.
Time: block A–C ≈ 30–40 min. D needs a full battery drain; E needs a sleep / restart; G (sleep timer +
power saving in every lighting setup) ≈ 30 min, mostly waiting — fits after C while the dongle is in use; H (onboard macros, Fn + arrows, Win lock) ≈ 20 min, cable in.

## ▶ Start here — the short list (v1.22, 2026-12-02)

~190 rows below are open, far too many for one sitting. This list picks the ones that matter, in the order that
moves the cables least. Everything not named here is a **backlog**: do it only when you happen to use that feature,
or when something looks wrong (then say the row id). Rows marked **obsolete** / ✅ are done or no longer apply.

| Step | Setup | Rows | Time |
|---|---|---|---|
| 1 | Cable + dongle, app open, Notepad open | **M5, M6, M7** (stored key jobs — travel mode depends on them), **AC1, AC2, AC3** (travel mode), DT-9, A2, A8 | 20 min |
| 2 | Pull / plug cables | B1, B2, **DT-16** | 5 min |
| 3 | Dongle only | **M1**, M12, Y1, C5, **AC4, AC5** (load bar), DT-13 (text macro) | 15 min |
| 4 | Language Türkçe | DT-11, DT-12, U3 (read the pages), AC8 | 10 min |
| 5 | Key changes | **DT-1**, V5, V7, O1 | 10 min |
| 6 | Screen off / sleep | **DT-14, DT-15**, then **DT-2** (10 × sleep / wake), M2, E2 | 25 min, mostly waiting |
| 7 | Updates and the helper | DT-3 (with the next Setup), DT-5, DT-17, DT-18, DT-8 (slow line, optional) | 15 min |
| 8 | Ini switches, then decide the defaults (review UX-14) | **P2, P3**, **AD3** (OpenRGB port), AD1, AD2, AD5 | 25 min |
| 9 | Over days, no sitting needed | D1–D4, J4, J8, M3, M11, **AC6, AC7** (evening reminder) | passive |
| 10 | Other machines (when at hand) | DT-4 (second account), DT-6 + Z5 (laptop), DT-10 (second PC), Z1, Z2, W7 | — |

## A. Cable + dongle both plugged in (wired is used)

| # | Check | Steps | Expect | Claude checks |
|---|---|---|---|---|
| A1 | Numpad firmware on the cable | Nothing to do | Device › Overview › Firmware shows a numpad version on the cable too | STATUS `numpad_fw=` |
| A2 | Onboard memory with both plugged in | Profiles › Onboard memory: give profiles 1 and 2 different effects › Sync to keyboard; switch to Onboard memory control; press Fn + 1, Fn + 2 | Keyboard shows each stored effect; app header follows | log, STATUS `profile=` · ✅ 2026-12-06 (owner: works) |
| A3 | "Match preset" note | Give profile 3 a Gradient preset, Onboard memory › Match preset › Sync; Fn + 3 | Keyboard shows Static in the preset's colour | — |
| A4 | Back to app control | Lighting control › App control | App lighting comes back at once | STATUS |
| A5 | M1 / M2 "Nothing" | Keys: M1 and M2 = Nothing; press them while music plays | No track change | — |
| A6 | M3 "Keyboard's own" | Keys: M3 = Keyboard's own; press it | Play / pause works | — |
| A7 | Fn-row media keys | While M keys have jobs, press Fn + the F-row media keys | They still work (volume, play, next…) | — |
| A8 | Battery bars per profile | Profile 1 bars = levels, profile 2 = follow lighting; Fn + 1 / Fn + 2 | Bars change with the profile | —  — **✅ 2026-12-06 (cable + dongle):** profile 1 levels, profile 2 follow the lighting, the bars change with Fn + 1 / Fn + 2 |
| A9 | Tray badge | Look at the tray icon while charging | Green bolt (charging) or tick (charged) | STATUS `charging=` |
| A10 | Styles on your screen | Settings › Appearance › Minimal, 3D, 3D soft | Badges readable in Minimal; 3D styles look right | — |

## B. Switching between cable and dongle

| # | Check | Steps | Expect | Claude checks |
|---|---|---|---|---|
| B1 | Cable out | Unplug the USB cable (dongle stays in) | Within ~3 s: status says Wireless, lighting continues | STATUS `usb=dongle`, log · ✅ 2026-12-06 (DT-16: 5 rounds, ~3 s / ~1 s) |
| B2 | Cable back | Plug the cable back in | Within ~3 s: Wired, lighting continues | STATUS `usb=wired` · ✅ 2026-12-06 (DT-16: 5 rounds, ~3 s / ~1 s) |

## C. Dongle only (cable out)

| # | Check | Steps | Expect | Claude checks |
|---|---|---|---|---|
| C1 | Lock-key lights | Caps / Num / Scroll Lock on and off | They light and go out at once — ✅ 2026-11-20 (owner) | — |
| C2 | M keys | Press M1–M4 with a macro on one of them | Macro runs, no media action | `KEYS` counts |
| C3 | Wheel | Wheel in Scroll mode, then Volume | Scrolls / changes volume, nothing doubled — ✅ 2026-11-20 (owner) | `KEYS wheel=` |
| C4 | Battery bars | Look at the 4 bars | Level in your colours — ✅ 2026-11-20 (owner, ~80 %) | — |
| C5 | Numpad sides | Move the numpad right, then remove it, then left again | Map follows: right / "No numpad" / left, no flicker | STATUS `side=`, `sideraw=` · ✅ 2026-12-06 (owner, watched: right / no numpad / left all followed) |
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
| G1 | Sleep 1 min, **cable + dongle** | Do the lights go off after ~1 min on the cable, or does it stay awake (USB power)? — **stays lit** ✅ 2026-11-19: cable + dongle, sleep 1 min, bridge paused 23:45:42–23:48:14 (2½ min, nothing sent), keyboard stayed lit the whole time. On the cable the keyboard's own sleep timer does not run (or not within 2½ min) |
| G2 | Sleep 1 min, **dongle only** | Lights off after ~1 min; a key press wakes it and our lighting comes back within a second or two — ✅ 2026-11-19 (done with G3: dark within ~1 min after the 10 s pause, key press back very quickly) |
| G3 | Our lighting keeps it awake? (v1.9.6 fix, user: "the sleep is broken") | App mode, dongle only, sleep 1 or 3 min: don't touch the PC. After 10 s the bridge log says "PC idle for 10 s: keyboard left alone…" and stops sending; does the keyboard now go dark after its sleep time (so ~n min + 10 s)? Effects freeze during the pause: OK for the user (hidden feature, no setting). A key press must bring it back within a second or two ("Input again: lighting resumed"). Also: does a mouse move alone wake the keyboard (frames resume)? If it still never sleeps, the status queries or the dongle itself keep it awake: note it — **sleeps ✅ 2026-11-19** (v1.9.6 hotfix, dongle, sleep 3 min): bridge paused 14:36:25, nothing sent until 22:03; owner came home to a sleeping keyboard; battery 67 → 66 % over ~9 h. Key press wakes it and the lighting comes back very quickly ✅ (owner). **Mouse alone does NOT wake it** ✅ 2026-11-19 (sleep 1 min: paused 23:34:48, dark before 23:35:44; the mouse move resumed our frames — "Input again" — but the keyboard stayed dark until a key was pressed). So a sleeping keyboard ignores lighting frames over the dongle; only its own keys wake it. Owner keeps the 10 s pause (5 s offered, declined). G3 done ✅ |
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

**v1.9.7 sleep redesign** (Device › Sleep and power: Wireless / Plugged in = our own timer, effects run until then):

| # | Check | Expect / write down |
|---|---|---|
| G15 | Wireless 1 minute, dongle only, a moving effect + a fixed key colour + battery bars; hands off | Effect keeps moving for the full minute, then **everything** goes black at once (fixed key and bars too); log "No input for 1 min: lights off…". Mouse move within the next minute: lighting back. Leave it 2+ min: keyboard asleep, only a key wakes it — **black + mouse wake ✅ 2026-11-20** (dongle: lights off 00:07:00, mouse 00:07:09; owner). Real sleep afterwards not watched (owner: skip; G3 showed the keyboard sleeps once nothing is sent) — check it passively: `battery-history.csv` should drop only ~1 % overnight |
| G16 | Plugged in 1 minute (Custom…: try 2), cable in; hands off | Black after 1 (2) min, mouse move or key brings it back at once; Never = stays lit — **1 minute ✅ 2026-11-20** (cable: setting 00:04:04, lights off 00:05:04, mouse move 00:05:21 brought it back; owner). Custom… and Never not tried yet |
| G17 | Onboard-memory mode, Wireless 3 minutes | Keyboard's own timer: dark after ~3 min (read-back says 3 minutes) |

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
| H14 | **obsolete** (replaced by M5–M7: `51 20` was captured from Armoury on 2026-11-25 and is built in) — **Hardware remap test** (Claude sends it, only while you watch): `51 20 78 00 7A 00` = F9 → F11 (Azoth key ids, a guess) | Reply `FF AA` = not supported, stop. Otherwise: does F9 now act as F11 (Notepad: nothing / browser: full screen)? |
| H15 | **obsolete** (see H14) — Undo H14: `51 20 78 00 78 00` (F9 → F9), if that fails `50 60 00 00` (reset key bindings) | F9 normal again? Other keys unchanged? Lighting unchanged? |
| H16 | **obsolete** (see H14) — After H14/H15: unplug + power off/on | F9 still normal (nothing was saved with `50 55`) |

## J. v1.9.8 checks (added 2026-11-24)

| # | Check | Expect / write down |
|---|---|---|
| J1 | App in the tray only (window closed). Switch the keyboard to a profile whose key set has **no** focus keys and back (Fn + n), or just leave it a while; then tap **M1** / **M2** | Focus timer reacts within ~1 s every time, without opening the window (v1.9.8 fix: the app always polls) — ✅ 2026-11-24 (dongle, owner: M1 start/pause + M2 skip work from the tray) |
| J2 | Focus mode on (dongle), don't touch the keyboard for longer than your sleep time (3 min) + 1 min | F-row timer stays on, the keyboard doesn't go dark or sleep; the bridge log says "sleep=never (focus mode)" |
| J3 | Focus mode off again, leave the keyboard | Sleeps as before (lights off after your time, keyboard 1 min later); log "Keyboard settings applied: sleep=3" |
| J4 | Battery low warning (needs a run-down on the dongle; can go with the overnight / D checks) | One Windows notification at about 20, 15, 10 and 5 % each, **no repeats** after waking the keyboard; the keyboard switches off near 0 % (write down the time + last voltage from Device › Battery) |
| J6 | Link quality (v1.9.8 fix): after the keyboard slept and woke, and after a few profile switches, look at Home / Device | Stays "good" with a few ms near the PC; "weak" only when the dongle really is far / blocked |
| J7 | Battery number (v1.9.8): on the dongle, compare the sidebar, Home, Device › Battery and the tray tooltip | Same "about n %" everywhere; Device › Battery shows "Keyboard says n %" small; the number doesn't jump up after a wake |
| J8 | Battery learning (time per voltage band): Device › Battery, point at the big number; "Left" | Tooltip says "learned from n runs … bands measured"; Left shows "about n h awake" and goes down sensibly while you use the keyboard; after the next full charge + run-down the % should reach about 0 when the keyboard switches off |
| J18 | Battery chart: point the mouse at the line (24 h, 7 days) | A box with time, voltage, about %, state and "Keyboard said n %" follows the mouse; nothing in a gap |
| J9 | ~~Tray icon (v1.9.8)~~ **obsolete** (v1.18 draws a bar under the logo instead of a ring; covered by AC6): on the dongle, then charging, then charged on the cable | Ring round the icon filled to the %, green / yellow / red; bolt badge while charging; no ring when charged; right-click menu starts with "Keyboard battery: about n %" |
| J10 | Focus pause (v1.9.9 look "E"): start a session, press M1 to pause | The lit F keys go dim and a bright spot sweeps over only the lit ones and back (~3 s); used-up keys stay their colour |
| J11 | Focus notification: open the notification centre while a session runs | The time counts down every second; buttons still work; it stays at the top |
| J12 | Start by itself (Focus › Settings): try each of the 4 choices with 1-minute phases and Wait 5 s | Off = every phase waits for Start; Focus and breaks = all start after 5 s (the end flash shows fully); Only breaks / Only focus as named |
| J13 | Focus history: Focus page week chart, ◀ / ▶ | Each day shows its total in h + min; earlier weeks can be opened; a focus under 5 min (stopped) isn't logged |
| J14 | Keys › Changed keys › "A key presses twice?" | The text explains Fn + Esc; the button opens Profiles with the Sync hint. Write down whether Fn + Esc also reset the 6 onboard profiles (unverified) |
| J15 | M1 → "Key for other programs" → F13, Save; bind it in a program (e.g. OBS hotkey or Discord keybind) | The program sees F13 when M1 is pressed; M1 does nothing else |
| J16 | Lock me in: add your editor / Edge, turn it on, start a focus session, then open another program | After ~1.5 s a "Back to work" banner at the top and your program comes back; "Allow 5 min" stops it for 5 min; "Add …" puts the program on the list |
| J17 | Lock me in during a break / pause / with the taskbar, Start menu, Task Manager | Nothing happens (allowed) |
| J5 | Restart the PC (or quit and reopen the app) | The tray icon comes back by itself; Settings › Apps › Startup lists "Claymore II Control (tray)"; turning it off in Settings keeps it off after the next restart |

## K. v1.9.9 checks (added 2026-11-25)

| # | Check | Expect / write down |
|---|---|---|
| K1 | Focus mode on, nothing started (v1.9.9 look "B") | All 12 F keys breathe together in the next phase's colour, faint to full, about every 3 s |
| K2 | Pause a session with 1 key left (or note it when it happens) | That one key breathes (no sweep) |
| K3 | Bridge gone: Task Manager, end `ClaymoreIIBridge.exe` while the app is open | Within ~10 s the sidebar card says "Starting the service…" and the keyboard lighting comes back by itself |
| K4 | Bridge gone with the app closed: end the bridge, then open the app from the tray / Start menu | The bridge starts with the app; the card shows the keyboard |
| K5 | "Start again" button: end the bridge 4 times in a row quickly (so the app stops trying), then press Start again on the card | The bridge comes back |
| K6 | Lock me in, empty list, switch on | Focus page says the list is empty, so nothing is locked |
| K7 | Lock me in: add Edge (`msedge.exe`), switch on, start a focus session, open another program (e.g. Notepad) | Page says "Working now"; after ~1.5–2 s the "Back to work" banner shows and Edge comes back to the front. Also: Notepad already in front when you press Start → same within ~2 s. Next day: is Edge still on the list? |
| K9 | Lock me in with Edge allowed, session running: minimise Edge (empty desktop in front) | Banner "Your program was minimised" and Edge comes back |
| K10 | Same, close Edge | Banner "Your program was closed: opening it again" and Edge opens again (within ~2–4 s) |
| K11 | Same, open File Explorer, drag a file into Edge; use Edge's file-upload dialog | Nothing happens (File Explorer and Edge's own dialogs are allowed) |
| K12 | Lock me in: another program in front during a session | The "Back to work" banner is readable at the top for ~4 s after your program came back; Allow 5 min works from it |
| K13 | Lock me in: our own app window in front | Nothing happens (allowed on purpose) |
| K14 | ✅ checked automatically at every release (`tools/fitcheck.ps1`, 12 languages, 1300 + 1360) — No scrolling (v1.9.9): open every page and tab at the default window size (and maximised) | Nothing needs scrolling; Focus has Timer / Settings tabs, Settings has a Backup tab; nothing looks cramped |
| K8 | Lock me in: pause / break / before Start | Page says "Waiting…"; nothing happens |

## L. v1.9.10 checks (added 2026-11-25)

| # | Check | Expect / write down |
|---|---|---|
| L1 | Header profile buttons quickly: 2, 4, 2 (on the real keyboard, cable and dongle) | Profile 2 sticks on the keyboard and in the app, no jump back to 4 (v1.9.10 fix in `SelectProfile`: a quick second click within 5 s always re-sends; found with the sandbox uitest, v1.9.9 item 6) |
| L2 | Everyday use after the bridge was split into 7 files (no behaviour change meant) | Lighting, ripples, macros, wheel, Fn + number, sleep / wake, battery all as before; anything odd → note the time for the log |
| L3 | UI pass look: Device › Overview, Device › Battery, Lighting › Presets, Macros & wheel › Wheel, Apps & games | On/off rows use the same switch on the right; switch text readable (not grey); "80%" everywhere; Apps notes inside the cards; Remove shows only for a saved rule |
| L4 | Run `tools\uitest.ps1` while you work (type, use the mouse) | Nothing pops up, your window keeps the focus, the keyboard's profile / lighting / macros don't change (it uses a simulated keyboard) |

## M. v1.9.11 checks (added 2026-11-26) — Armoury findings

Run them in this order; M1 matters most. The log is Settings › More › "Save logs for a bug report…", or
`%LOCALAPPDATA%\ClaymoreIIControl\ClaymoreIIBridge.log`.

| # | Check | Expect / write down |
|---|---|---|
| M1 | **Dongle sleep / wake.** On the dongle (cable out), leave the keyboard until it sleeps (lights off, then about 1 minute), then press a key | Log: "Dongle link down (dongle event)", then on the key press "Dongle link up (dongle event), lighting again in 1 s, questions in 6 s", then "Dongle link settled". Our lighting comes back about 1 s after the key press (seen 2026-11-26 with the 6 s version: down line present, onboard profile showed for 6 s). Write down: was the "down" line there (it confirms the `03 81 03 00 00` byte)? Did the "status reply" fallback ever show up instead? · ✅ 2026-12-06 (owner: weeks on the dongle, sleep/wake fine, our lighting back ~1 s after the key) |
| M2 | **PC sleep on the dongle:** put the PC to sleep with the keyboard on the dongle, wake it with a key | Log "Resume: waiting for the dongle…" and no "reopening"; the lighting is back within ~6–8 s of linking; profile and numpad side unchanged (not "left" / profile 0) |
| M3 | Over several days on the dongle: does the pairing still get lost? | Note the date if it happens and save the logs right away (the lines just before matter) **Lost again 2026-12-06 04:15** (owner moved the dongle to another USB port; it never relinked, cable works). Log study: dongle USB resets after our re-pair on 26 Nov (02:45, 04:34, 21:37; 30 Nov 19:14) all relinked; 23 / 25 Nov and 6 Dec did not. Only new thing before 6 Dec: ~30 flash saves (`50 55`) over the dongle in the 7 min before (2 onboard syncs, travel-mode hardware keys). The bridge sent no `FA` and nothing while the link was down. **PAIR READ 04:24 (cable + dongle): keyboard and dongle hold the SAME 17 bytes** - neither side forgot; the pairing data is intact, so this is a link that doesn't come up, not a lost pairing. Then: cable out → still no link (04:24:36); dongle out and in again → **linked at once** (04:24:46). But a dongle replug at 04:16:56 (before PAIR READ) had NOT linked, so the service-mode visit (`FA 00 D6 A5` … `FA` on both) probably reset a stuck link state (seen once, unverified). Next time: first replug the dongle alone (cable out); only if that fails, cable in → PAIR READ → cable out → replug the dongle, and save the log |
| M4 | **Re-pair dongle** (only when you have time; ASUS Pairing Tool ready as a fallback): cable + dongle in, Device › Overview › "Re-pair dongle…" | "Pairing completed"; unplug the cable → the keyboard links over the dongle. If it fails: the message says whether the old pairing was cleared. **Passed 2026-11-26:** `PAIR UNPAIR` (test command) broke the pairing (link down, no typing over the dongle), then the button paired again in 3 s and typing over the dongle worked. Found + fixed first: dongle read and write on one handle hung the run; `PAIR CLEAR` alone does **not** unpair (still linked, also after a power cycle) |
| M5 | **Hardware remap:** Keys › F2 → "Key or shortcut" C, tick "Store on the keyboard", Save. Then close the app AND quit the background service (tray › Exit), press F2 in Notepad | Types "c" with no software running (proves the hardware remap and the key ids). Then set F2 back (Remove) — **✅ 2026-12-06 (dongle): F2 typed "c" with the app and helper closed** |
| M6 | Hardware remap of another key (e.g. CapsLock → Esc, Num5 → mouse left), switch onboard profile with Fn + 2 and back | Does the remap stay in all profiles or only the one it was saved in? (the `51 20` scope is unverified) — **✅ 2026-12-06: only in the profile it was saved in (Fn + 2: F2 normal)** |
| M7 | **Hardware macro:** F3 → Key or shortcut "Ctrl+A", Store on the keyboard, everything closed, press F3 in Notepad with text | Selects all text (one press = one macro run? repeats while held?) — on the cable and on the dongle — **✅ 2026-12-06 (dongle): F3 = Ctrl+A with everything closed; holding it shows nothing extra (select-all)** |
| M8 | **Low-battery alert:** Device › Sleep and power › Low-battery alert = At 50 % | The "Keyboard's own timer…" line shows "low at 50%"; when the battery drops under 50 % the keyboard's own alert lighting shows |
| M9 | Mouse action (software): a key → Mouse → Back; Alt + Tab block on in a profile | The key works as the mouse Back button in a browser; Alt + Tab does nothing in that profile, works in others |
| M10 | `.rog`: import `p1.rog` from the research folder into a profile; Export a profile and import it in Armoury (VM) if you ever open it again | Starry night (two colours, red background) appears on the onboard editor; whether Armoury accepts our export (no key list) is unknown |
| M11 | Battery %: everywhere (Home, sidebar, tray) the keyboard's own % shows; Device › Battery also shows "App estimate from usage" on the dongle | At about 3.74 V the estimate says about 40% (it used to say 0–5%). Compare both over a run-down; a real run-down (keyboard dark, no "link down" just before) teaches the true bottom |
| M12 | Switched off vs asleep (dongle, app control): switch the keyboard off with its lights on; later let it sleep (lock the PC or wait for the sleep timer) | Off → Home and the sidebar say "Keyboard switched off"; asleep → "Keyboard asleep" (onboard control: "asleep or off"). The bridge log says which. **Switched off: passed 2026-11-26** (Home said "Keyboard switched off"); asleep still to check — **v1.15 fix:** the log showed "switched off" for a sleeping keyboard (after a mouse move or a bridge start); now a drop counts as asleep when no key was pressed for the sleep setting + 1 min (e.g. 3 min setting → 4 min). Check: let it sleep, move the mouse, wait → "asleep"; type, switch off within a minute → "switched off" |

## N. v1.9.13 checks (added 2026-11-30)

| # | Check | Expect / write down |
|---|---|---|
| N1 | **Notification light:** Lighting › Notification Light, tick "Light the ROG logo…", press Try it; then send yourself a notification (e.g. a chat message, or Focus ends) | Both logo LEDs play the effect for the chosen seconds (left = colour 1, right = colour 2 for the two-colour effects), then the lighting comes back. Write down: do both logo LEDs light at all (ids 6 / 14 come from SignalRGB, unverified here)? Is the left / right order right? |
| N2 | Every effect once (Double blink, Flash, Breathe, Heartbeat, Left and right in turn, Colour wave, Rainbow, Solid, Left / right colour) and the Speed slider; click a two-colour preset; Reminder › Try it with each reminder effect | Each looks as its name says; nothing on the keyboard except the logo changes; a preset plays at once; the reminder plays 8 s then the logo goes back |
| N3 | Reminder "Glow until I use the PC again": walk away before a notification arrives, come back, press a key | The logo breathes after the notification; it keeps going ~8 s after you start typing, then stops. With "until I clear it in Windows": stops when you clear it in the notification centre |
| N4 | Per App: give one app "No light", another "Own look" with other colours | That app's notifications don't light the logo / light it in its own colours |
| N5 | ROG Logo › "own look" with Solid / Rainbow / Off | The logo never shows the lighting effect, only this look; a notification still plays on top |
| N6 | Stay dark in full-screen games: a notification while a full-screen game runs; then with Windows 11 Do not disturb on | Game: no light. Do not disturb: write down whether it stays dark (unverified) |
| N7 | Sleep timer: on the cable with a sleep time set, let the keys go dark, then a notification with "Turn the lighting back on…" ticked / not ticked | Ticked: the lighting comes back and the logo plays. Not ticked: stays dark. On the dongle a sleeping keyboard can't be woken by us (expected) |
| N8 | CPU: Task Manager with the notification light on | The app stays near 0 % (it only reads the notification list when Windows' notification store changes) |
| N9 | After the next sign-in: the app starts in the tray (no window); tray › Exit → the keyboard shows its own onboard lighting and the background service is gone | (from v1.9.11, still to check) |
| N10 | Wheel acceleration (v1.9.12): turn the wheel slowly and fast in scroll / brightness mode, compare with the keyboard's own volume wheel | Fast turns move 2–3 steps a notch; does it feel like the volume wheel? (thresholds 45 / 100 ms are a guess) **v1.24.2: measure first** - Device › Overview › Keyboard check… › "3. Wheel speed" › Start measuring (the app lets go of the wheel), one full turn slowly, one fast, same start / stop spot; note the steps of each turn and the result line → we copy the keyboard's own curve into scroll / brightness **Measured 2026-12-06 (owner, 14 turns at 25–154 steps/s): ~18 steps a full turn at every speed - the keyboard does NOT speed up.** v1.24.2: multiplier removed, brightness 2 % a step. Feel check after the update: scroll / brightness should now feel like the volume wheel |
| N11 | Notification Light opt-in (v1.9.14): with the light on, send a notification from an app NOT turned on in Per App, then Add App… → pick it (e.g. Discord) → send again; set it to Own look and press its Try | Nothing for the first; the logo lights after adding; Try shows the app's own look |

## O. v1.9.15 checks (added 2026-11-30)
| # | Check | Expect / write down |
|---|---|---|
| O1 | **Panic keys:** with macros on, hold **both Ctrl keys + Esc** for 2 seconds | A note "Macros and key changes are off now…"; your macros stop; Macros & Wheel shows the macros switch off; turning it on again works. Holding only one Ctrl + Esc does nothing |
| O2 | Restore a backup that has a key with **Open** (run:) or **Text** (e.g. make one, back up, restore) | A second window lists those keys, unticked; unticked ones are missing after the restore, ticked ones work |
| O3 | A key set to Open `\somepc\share\x.exe` (any network path) | Nothing opens; the bridge log says "refused to open a network path…". Normal programs, files on C:\ and https links still open |
| O4 | Lighting from OpenRGB (sync) still works after the update | Keyboard follows OpenRGB as before (E1.31 id check is stricter now) |

## P. v1.9.16 checks (added 2026-11-30)
| # | Check | Expect / write down |
|---|---|---|
| P1 | App only in the tray (window closed), focus keys set (M1 / M2): tap **M1**, then **M2**, then **M1 + M2** | Each acts within about a second, as before (the app no longer asks every second; the bridge wakes it) |
| P2 | Ini `[performance] still_resend = 10`, a **static** colour: leave the keyboard 5 min on the **cable**, then 5 min on the **dongle**, then sleep + wake the PC | Lighting stays (doesn't fall back to the keyboard's own effect or go dark). If it holds everywhere the default becomes 5-10 s |
| P3 | Ini `[performance] device_watch = true`: plug / unplug the **cable** while on the dongle, and plug / unplug the **dongle** while on the cable | Moves to the cable at once; Device shows "dongle on standby" / removed as before (bridge log: "USB cable plugged in…", "Dongle plugged in / removed") |
| P4 | **Profile pop-up:** Fn + 1…6 on the keyboard (app in the tray), then the tray profile menu | A see-through card at the top of the screen with the profile, lighting and key set; it doesn't steal the focus (typing goes on) and clicks go through it |
| P5 | Same in a game in **exclusive fullscreen** and in **borderless window** mode | Unverified whether Windows lets the card show over exclusive fullscreen; borderless should show it |
| P6 | Settings › Extras: turn **Focus Timer** off, then press a focus key / open the Focus page | Nothing happens on the key; the page shows "Focus Timer is off" + Turn on; Turn on brings the page back |

## Q. v1.9.17 checks (added 2026-12-01)
| # | Check | Expect / write down |
|---|---|---|
| Q1 | **Tray:** right-click the tray icon, pick profile 3, then 1 | The keyboard switches (lighting follows, Fn + number shows the same slot), the pop-up shows it |
| Q2 | **Tray › Lights off**, then click it again | Keyboard dark (as Lighting mode › Off); the second click brings back the mode you had (effect / colour / OpenRGB) |
| Q3 | Windows Settings › Privacy › Notifications: turn app access **off**, open the app (Lighting › Notification Light), turn it **on** again, switch back to the app | The "Windows doesn't let the app see notifications" note goes away by itself when you come back; a test notification lights the logo |
| Q4 | Macros & Wheel: remove a macro, press **Undo** within 10 s | The macro is back and works on the keyboard again |

## R. v1.9.18 checks (added 2026-12-01)
| # | Do this | Expect |
|---|---|---|
| R1 | **Evening dimming (F12):** Lighting › More Lights, turn it on, set From = a half hour that has just started (e.g. now 21:10 → From 21:00), Until = 2 h later, Brightness 30 % | Within ~10 min the whole keyboard (effect, painted keys, lock lights, logo) fades to 30 %; at "Until" it fades back. Not while "Keyboard's stored lights" is on (bridge FRAME already checked in the sandbox: 30 % of every colour) |
| R2 | **Wheel level bar (F2):** wheel mode Volume, turn the wheel up and down; then mode Screen brightness (a DDC/CI monitor) | Keys 1–0 show the Windows volume (green → red, grey while muted) / the monitor brightness (white) for about a second after the last notch, then the lighting returns. Unverified how fast Windows applies the keyboard's own volume step: the bar may lag one notch |
| R3 | **Level bar off:** turn "Show the wheel's level on keys 1–0" (v1.22 wording) off, turn the wheel | Nothing shows on 1–0 |
| R4 | **Mic mute light (F4):** More Lights › Mic Mute Light, Key = e.g. F9 (or Pause), toggle on; press the key, then mute / unmute in Windows (Settings › Sound or a call app) | The key turns red within a second while the default microphone is muted, normal again when not; pressing it mutes / unmutes; the key's normal job doesn't happen while the toggle is on. Which microphone a call app (Teams / Discord) uses may differ from Windows' default — unverified |
| R5 | **Mic mute from a macro:** Macros & Wheel › any key › Media › "Microphone mute on / off" | Same toggle on that key (also works on M1–M4, which have no light) |
| R6 | **Layers card (D4):** Lighting › Layers, point at Esc, a painted key, a lock key with Caps on, a number key while turning the wheel, the logo, a battery bar | "Pointing at" names the right layer (Painted keys, Lock-key lights, Wheel level bar, Lighting · effect…); the list shows "Colours n lights now" for the layers that draw something |
| R7 | **Why is my keyboard dark? (F1):** try each: tray › Lights off; brightness 0 %; the sleep timer (1 min, then wait); "Keyboard's stored lights"; each time use the tray item / the Layers button | Each gives one sentence with the right reason and a working fix button; Home shows the line only while the keyboard is really dark (Lights off / brightness 0 / sleep timer), not when it is lit |

## S. v1.9.19 checks (added 2026-12-01) — macros
| # | Do this | Expect |
|---|---|---|
| S1 | **Text fields (F8):** Macros & Wheel › a free key (e.g. F7) › Text, type `Today {date}, {time}: ` then Insert field… › Clipboard text; Save. Copy a word somewhere, open Notepad, press the key | Notepad gets "Today 01.12.2026, 23:15: <the copied word>" in your Windows date / time format; a copied text with line breaks types them as Enter |
| S2 | **Recorder (F7):** another key › Recorded › Record or edit steps…, Record delays on, Record, type `hi` with a pause, Stop | The list shows Press H, Wait …, Release H, … with the real pauses; Record delays off = no waits. Change one wait, delete one step, OK, Save |
| S3 | **Playback in a few programs:** press that key in Notepad, a browser text field, Word / a chat app and a game (if any) | The same keys arrive in each, with the waits; nothing stays pressed. Programs running as administrator get nothing (Windows rule) — expected |
| S4 | **Shortcuts:** record Ctrl + C in the recorder (hold Ctrl, tap C, let go), play it in Notepad with text selected | Copies like the real shortcut |
| S5 | **Repeat + stop:** set Plays = "Again and again until the key is pressed again", Save, press the key in Notepad, then press it again | It keeps typing until the second press, then stops at once; both Ctrl + Esc held 2 s also stops it (and turns macros off, as before) |
| S6 | **3 times:** Plays = 3 times | Plays exactly three rounds |

## T. v1.10 checks (added 2026-12-01) — app ↔ bridge link, file names

| # | Check | Expect / write down |
|---|---|---|
| T1 | ✅ checked automatically 2026-12-01 — Open the app after the update; look at Home and Device | Connected, battery and profile shown as before (the new bridge answers over the pipe on the owner's PC) |
| T2 | Home with a moving effect (e.g. wave) | The live map moves smoothly as before (the bridge now sends at most ~15 pictures a second, only while the map is visible) |
| T3 | Switch profile with Fn + number on the keyboard | The app's header follows within about half a second (no 1–2 s delay any more) |
| T4 | Focus keys (M1 / M2) with the app window closed (tray only) | Focus starts / pauses as before |
| T5 | Lighting › Presets: rename a preset, delete one, make a new one; Macros: rename / duplicate a set | Works as before; the files in `%LOCALAPPDATA%\ClaymoreIIControl\Profiles` are `preset-NN.ini` + `index.ini` (names) — moved once automatically 2026-12-01, a copy of the old files is in `Backups\pre-v1.10-files` |
| T6 | Settings › Restore a backup made before v1.10 | Presets and key sets come back under their names (the old file names are numbered at once) |
| T7 | Close the bridge (tray › Exit / Task Manager), wait, start it again | The app shows "not connected", then connects again by itself within ~2 s |

## U. v1.11 checks (added 2026-12-01) — languages

| # | Check | Expect / write down |
|---|---|---|
| U1 | Run `tools\selftest.ps1` once with the keyboard awake (press a key first) | All groups pass (on 2026-12-01 the keyboard was asleep: only status / version ran) |
| U2 | Settings › Appearance › Language: pick Türkçe, press Restart now; then back to "Windows language" | The app restarts in Turkish, every page translated; back in English after the second restart |
| U3 | Read the Turkish pages (Home, Lighting, Macros, Focus, Device, Settings) | Note any wording that sounds wrong or too long (translations are by Claude) |
| U4 | Run the v1.11 Setup and pick Türkçe on its first page | The wizard and the app's own setup texts (startup, tray) are in Turkish |
| U5 | Right-click in a text box (e.g. a preset name) in Turkish | Kes / Kopyala / Yapıştır |

## V. v1.12 checks (added 2026-12-01) — typing-language light, tap / hold keys, words

| # | Check | Expect / write down |
|---|---|---|
| V1 | Lighting › More Lights › Typing Language Light on, target Logo; switch the input language (Win + Space) in Notepad | The logo changes to the colour of the new language within about a quarter of a second; "Language in front now" follows |
| V2 | Same with the target set to a key (e.g. CapsLock) | Only that key changes colour; the rest shows the lighting |
| V3 | Click into a console window (Windows Terminal / cmd) and switch the language there | Write down whether the colour follows (console windows may report the language late or not at all — unverified) |
| V4 | Typing Language Light off | Logo / key show the lighting again; Lighting › Layers has no "Typing language" owner |
| V5 | Macros › Keys: CapsLock = Esc, When held = Ctrl. Tap CapsLock; hold CapsLock + C in Notepad | Tap = Esc; hold + C = Ctrl+C (copies). Nothing typed twice, no stuck Ctrl afterwards |
| V6 | A key with only "When held" = Shift (tap = same as a tap): type fast with it | Fast taps type the key normally; a hold of more than ~0.2 s gives Shift. Write down if fast typing ever gives a wrong letter |
| V7 | Hold a tap / hold key, then press panic keys (both Ctrl + Esc 2 s) | Macros go off and nothing stays held |
| V8 | Read Profiles, Macros › Keys and Lighting › Presets (English and Türkçe) | "Lighting" / "Keys" of a profile; "shared" shown only when two profiles use the same; note any wording that is unclear |
| V9 | Lighting › Keys & groups in Türkçe / Deutsch | Built-in group names (Letters, Arrows, …) are translated, and they still work |

## W. v1.13 checks (added 2026-12-01) — game preset, preset code

| # | Check | Expect / write down |
|---|---|---|
| W1 | Lighting › Presets › Manage… › New game preset…, keep the default keys, Create | The new preset shows as a preview: W A S D, Q E R F, 1–5, Space, Left Shift, Left Ctrl red at full light, the rest of the keyboard at about 15 % of the effect |
| W2 | Same with "Rest of the keyboard" at 0 % | Only the game keys are lit (ripples / battery lights / lock keys still show if on) |
| W3 | "Use for this profile", then switch a game rule to it in Apps & Games and bring the game to the front | The keyboard switches to the game preset while the game is in front and back afterwards |
| W4 | Manage… › Copy as code, paste the text into Notepad | One line starting with `CL2P1.`; no preset name, program or macro readable in it |
| W5 | Manage… › Paste code… with that line (it is filled in from the clipboard) and a name | A new preset with the same effect, colours, ripples and per-key colours shows as a preview |
| W6 | Paste code… with a broken code (delete a few characters in the middle) | "This isn't a preset code …"; nothing is added |
| W7 | Copy a code on another PC (or another Windows account) and paste it here | Same look as on the other PC; write down anything that differs |

## X. v1.14 checks (added 2026-12-01) — simpler Home

| # | Check | Expect / write down |
|---|---|---|
| X1 | Open the app after the update | Home shows only "At a Glance" (Keyboard, Battery, Profile) and the keyboard map |
| X2 | Compare At a Glance with the keyboard: cable in / dongle only / keyboard off | Keyboard says Wired / Wireless / Not connected within a few seconds; on the dongle the signal line shows; Battery = the same % as Device › Battery |
| X3 | Switch the profile with Fn + 1…6, then bring a program with an app rule to the front | Profile follows the keyboard; with the rule's program in front the second line says "App rule: <program>" |
| X4 | Edit Home › "My old cards", then Undo; later "My old cards" again and Done | Your old 10 cards come back (Undo returns to the simpler Home); after the second time the button is gone |

## Y. v1.16 checks (added 2026-12-01) — bug fixes

| # | Check | Expect / write down |
|---|---|---|
| Y1 | Dongle, numpad on the left: let the keyboard sleep, sign out and in (or restart the PC) so the background service starts while it sleeps, then wake it with a key | Every key gets its colour at once: no keys stuck in an old colour. The log says "Dongle link up" and no "Numpad side -> left" 15 s later (the service already knew the side; cause of the user's stuck lights: it drew the right-side numpad layout until it asked) |
| Y2 | Start the app while the keyboard is off or asleep, numpad left | The map shows the numpad on the left from the start (last side seen, `numpad-side.txt` / app setting `LastSide`) |
| Y3 | **obsolete** (v1.17: no scaling, wide windows get more card columns) — Maximise the window on the big screen; open every page and tab | ~~Everything is bigger (scaled to the screen)~~, nothing scrolls; drop-down lists, tooltips and the key pop-up are as big as the page |
| Y4 | Lighting tabs: Effects · Key Colours · Battery · Keyboard Logo · Extra Lights · Overview | The names read well; the cards of a row end on one line on every tab |

## Z. Before going public (v2.0, added 2026-12-02)

| # | Check | Expect / write down |
|---|---|---|
| Z1 | **Fresh install on the owner's laptop** (never had the app, no source build): download the release Setup from GitHub like a stranger would, install "for me", go through the wizard and First run, plug in the keyboard (cable, then dongle), try each page once, then uninstall | No admin prompt; SmartScreen / Defender messages written down word for word; the app finds the keyboard on its own; nothing left in `%LOCALAPPDATA%` / Start menu / sign-in tasks after uninstall (except what uninstall says it keeps) |
| Z2 | Same laptop: the portable zip in a folder of its own | Runs without installing; settings stay in `.\Data`; nothing written to `%LOCALAPPDATA%\ClaymoreIIControl` |
| Z3 | v1.19 Macros: click a key on Macros › Keys, switch tab / page, come back | The key has an outline while picked; after the switch no outline and "Click a key on the map" (✅ 2026-12-02 on the installed app via UI Automation, keyboard asleep) |
| Z4 | v1.19 dialogs: open First run (Settings › More), Keyboard check, a delete confirmation and the colour picker in a dark and a light theme | All four have the same card look and colours as the main window |
| Z5 | v1.19 laptop screen brightness: on the laptop, Macros › Wheel (or Profiles) › wheel mode **Screen brightness**, turn the numpad wheel both ways | The laptop screen gets brighter / darker in steps; the bridge log has no "Brightness … failed" line. On a desktop monitor without DDC/CI, one log line, no change |

## AA. v1.20 checks (added 2026-12-02) — fixes from the post-public review

Steps in detail: `docs/review-2026-12-fable-public.md` section 6 (same DT numbers).

| # | Check | Expect / write down |
|---|---|---|
| DT-1 | Held remap + profile change: remap A → B, an app rule for Notepad with another key set; hold A, Alt + Tab to Notepad, let go. Then hold A + both Ctrl + Esc for 2 s. Then the same with a `mouse:left` key, and an M key remapped to a key | Nothing stays down (no B repeating, no held mouse button); the log has "Let go of n remapped key(s)" |
| DT-2 | Sleep / wake 10 times (5 cable, 5 dongle), after each wake press a remapped key | Lights back within 10 s; the remap works; the log has "Key hook installed again (resume)" and no "Slowest key hook call" over 200 ms left standing |
| DT-3 | With an effect running, run the v1.20 Setup again (update), then uninstall | Bridge log ends with "Stopped: asked to close (Setup or uninstall)"; the keyboard shows its stored lighting, not a frozen frame |
| DT-4 | Second Windows account signed in (Switch user), app installed there too | Its bridge log: "OpenRGB input: port 5568 is in use … running without it"; lighting and macros work in both accounts |
| DT-5 | Tray start off, app closed; end `ClaymoreIIBridge.exe` in Task Manager | Is it back within a minute (task restart)? Write down yes / no (Task Scheduler may not count "ended" as failed) |
| DT-6 | Laptop with Modern Standby (`powercfg /a`): close the lid, keyboard on the cable | Do the lights go off within about a minute (v1.21 COD-9), and come back on opening? |
| DT-7 | Drive: connect in Edge / Chrome / Firefox; once press "Cancel sign-in" while the browser waits | Answer page closes or changes its last line; Cancel shows "Sign-in cancelled." at once |
| DT-8 | Update over a slow line (~5 Mbit/s) from Settings › Updates | "Downloading… n %" counts up, the installer starts |
| DT-9 | Cable + dongle plugged in: Device › Overview › Firmware | Dongle version shown, or "not known yet" (tooltip explains); after one dongle session, is the version there on the cable?  — **✅ 2026-12-06:** shown on the cable after a dongle session; v1.25: "plug it in to read" when the dongle is out, "unplug the cable to read" when on the cable and not read yet (owner) |
| DT-10 | From a second PC with the same account: `[IO.Pipes.NamedPipeClientStream]::new('<pc>', 'ClaymoreIIControl-<SID>', 'InOut').Connect(2000)` | Access denied |

## AB. v1.21 checks (added 2026-12-02) — review leftovers

| # | Check | Expect / write down |
|---|---|---|
| DT-11 | App in Türkçe; hold both Ctrl + Esc for 2 s | The note is in Turkish ("Makrolar ve tuş değişiklikleri artık kapalı…"); turn macros on again afterwards |
| DT-12 | App in Türkçe, wheel hints on; switch the wheel mode and hold the wheel-hold key | "Tekerlek: Ses" / "Tekerlek: … (basılı)" near the mouse |
| DT-13 | Macros › Keys: a Text job "Merhaba, " (space at the end), save, open Notepad, press the key twice | "Merhaba, Merhaba, " (the space is kept); the value shows `Merhaba,{space}` · ✅ 2026-12-06 (the space was kept) |
| DT-14 | Desktop, Device › Lights Off › "When the PC sleeps" on; let the monitor turn off by its Windows timer (or Win + L and wait) | About a minute after the screen goes off the keys go dark; a key press / mouse move brings screen and lights back; log "Screen off for a minute …" |
| DT-15 | Same with "When the PC sleeps" off | The keys stay lit while the screen is off (the effect only pauses with "pause while locked") |
| DT-16 | Unplug and replug the cable 10 times quickly, then the dongle the same | Lights always come back; if the log ever says "Keyboard found after the open's time limit", the next line reconnects. **2026-12-06 ✅** (after the contact-cleaner fix): cable 5× with the dongle in = wired in ~1 s, back on the dongle in ~3 s every time; dongle 5× with the cable out = linked again in 3–5 s every time; no time-limit lines. Side note: STATUS `dongle=1` stays 1 while the dongle is out (usb stays `dongle`) |
| DT-17 | `[debug] read_only = true` in the ini, restart the helper (tray › Exit, start the app) | Lighting works; the log lists "Read-only … not sent 51 38" once; Device › Power changes don't reach the keyboard. Set it back to false |
| DT-18 | First start with a fresh settings folder (portable zip in a new folder) | The welcome window lists every starting preset in two columns, no scrolling |

## AC. v1.22 checks (added 2026-12-02) — travel mode, load bar, evening battery reminder

| # | Check | Expect / write down |
|---|---|---|
| AC1 | **Travel mode** (after M5–M7): Macros › Keys: A → B, F3 → Ctrl+A, one Text key. Profiles › Keyboard Memory › **Travel mode…** › Write to keyboard | The dialog lists the text key under "stay in the app"; then "lighting stored, n key change(s) in the keyboard"; on Macros the two keys now show as stored on the keyboard — **✅ 2026-12-06: 6 profiles stored (3 and Default skipped: OpenRGB sync), 6 key changes in the keyboard; a key whose value was text typed as "Key or shortcut" was refused (message should say why)** |
| AC2 | Same, then tray › Exit (app and helper closed), press A / F3 in Notepad; plug into a second PC if at hand | A types b, F3 selects all; the keyboard shows the stored effect closest to each profile's preset. Write down whether the keys still work after Fn + 2 (per-profile scope of `51 20` is unverified) — **✅ 2026-12-06: A → v and F3 → Ctrl+A work with everything closed; stored lighting close to the preset (colour / red background right) but the brightness seemed not to follow - maybe the keyboard's own Fn + arrow brightness wins (unverified)** |
| AC3 | Start the app again, Travel mode… › **Back to the app** | "Travel mode off: the keys are back in the app"; A → B now comes from the app again (works, nothing doubled); the stored lighting stays — **✅ 2026-12-06: Back to the app set every moved key back to default in the keyboard and kept it as an app job (log: 5 × "-> default")** |
| AC4 | **Load bar:** Lighting › Extra Lights › Level Bars › "Show how busy the PC is", Processor on Keys 1–0; start something heavy (a game, a big zip) | Keys 1–0 fill green → red with the CPU load about once a second; the wheel's level bar still shows over it while turning the wheel · ✅ 2026-12-06 (OCCT: keys 1–0 followed the load) |
| AC5 | Same with Memory on F1–F12; then switch it off | F1–F12 show the memory use; off = the lighting is back on the row; Lighting › Overview lists "PC load bar" · ✅ 2026-12-06 (owner; CPU = overall time-based usage stays, owner OK) |
| AC6 | **Evening reminder:** Device › Battery › "Warn me the evening before it runs out", time = the next full hour; on the dongle with a lowish battery (< 35 % or less time left than a usual day) | At that hour one Windows notification "Charge the keyboard tonight" with the time left and a usual day; the logo breathes orange for a minute; nothing more that day (also after restarting the app) |
| AC7 | Same with a full battery | No reminder |
| AC8 | Türkçe: Focus › Settings key rows | "Başlat / duraklat" and "Odak modu açık / kapalı" are in Turkish (v1.22 fix; they were English before) |

## AD. v1.25 checks (added 2026-12-06) — Fn + F12 hunt, OpenRGB port, link nudge, power switch

Desk commands need `[debug] desk_tests = true` in `ClaymoreIIBridge.ini`; send them with
`. .\tools\bridge-pipe.ps1; Ask-Bridge '<command>'`. Turn `desk_tests` off again afterwards.

| # | Check | Expect / write down |
|---|---|---|
| AD1 | **Fn + F12 hunt, read only:** cable in. `QUERYRAW 12 03`, then `QUERYRAW 12 00 03` (GearLink calls sub-query 3 "PowerChargeMode") | Write down both replies. `FF AA` = not supported. `12 00 03` may just echo the normal `12 00` status: compare with `POWERRAW` / STATUS — **❌ 2026-12-06 (cable, USB hub mode, run by Claude):** `12 03` and `12 04` get no answer at all (not even `FF AA`); `12 00 03` = the normal `12 00` reply (the third byte is ignored). No charge-mode query on the Claymore II |
| AD2 | **Fn + F12 through a stored remap:** Macros › Keys: a spare key (e.g. Pause) → F12, "Store on the keyboard". Close the app (tray › Exit). Plug a phone into the keyboard's USB port, press **Fn + Pause** a few times | If the phone's charging stops / starts (passthrough on / off), Fn + F12 is reachable without the F12 key. Then undo the remap — **❌ 2026-12-06 (owner + Claude, cable, USB hub mode, app and helper closed):** Pause → F12 stored on the keyboard works (Pause opens a browser's DevTools), but Fn + Pause does nothing: a Logitech receiver on the keyboard's USB port (same internal hub 05E3:0610 as the keyboard) never dropped. The Fn layer reads the physical key, before the remap |
| AD3 | **OpenRGB port only while sync is on:** sync off → log "sync is off, port 5568 closed"; OpenRGB open with an effect on the keyboard, switch sync on | Log "sync is on, listening"; the OpenRGB effect shows within a few seconds. Switch off / on 3 times; OpenRGB shows no error and the effect always comes back  — **✅ 2026-12-06:** Fn + 1 / Fn + 3 three times (profile 3 = sync): log "port 5568 closed" / "listening" each time, OpenRGB colours back at once (`sync=1`) |
| AD4 | **Link nudge** (only when the dongle link is stuck again: keyboard doesn't link over the dongle; **first** check the owner's finding of 2026-12-06: fully inserted the dongle links by luck, a quarter out it always links - try a USB 2.0 port / an extension cable): cable + dongle in, `PAIR NUDGE`, `PAIR GET`, then cable out | `nudged:same…` and the keyboard links over the dongle without replugging the dongle? Save the log. If it links: the nudge goes into the Dongle pairing dialog — **2026-12-06 (owner):** the button (Device › Nudge the link, dongle alone or cable + dongle) runs and answers "Done" / "no answer" depending on how the dongle sits, but it doesn't free the link: the dongle itself links by luck when fully inserted, a quarter out it always links. Kept. Same on a USB 2.0 port. **Solved:** contact cleaner in the dongle's plug fixed it (the dongle's board carries the circuit right under the contact pins, with no plastic tongue); fully inserted works now ✅ |
| AD5 | **Power switch / cable indicator (idea 2026-11-18):** cable in, `POWERRAW`; move the keyboard's power switch to off, `POWERRAW`; back on, `POWERRAW` | Do any bytes change with the switch? If yes, the app can show "switched off" vs "asleep"  — **❌ 2026-12-06 (cable):** switch off and on with the cable in: `12 00` / `12 01` / `12 02` identical, the keyboard keeps running on USB power. The switch is not visible on the cable |
| AD7 | **"Keyboard charged" only when charged** (v1.25 fix): plug the cable in at a low level (e.g. 40 %); later leave it on the cable until 100 % | No "Keyboard charged" at plug-in (before the fix it came at 38 %, 2026-12-06 14:04). One notification when it is really full (100 %, or the "unplug at" level)  — **✅ 2026-12-06:** cable in at 51 %: no notification (full-charge part still open) |
| AD8 | **What `12 12` means** (`[debug] desk_tests`): cable in, no stored key changes: `QUERYRAW 12 12` (expect `00 00`). Store one remap on the keyboard (Macros › Keys › Store on the keyboard), ask again; store a second one, ask again; remove both, ask again | If the bytes follow the stored changes (e.g. `02 04` with one), it is about stored remaps, not the layout. Write down every reply  — **2026-12-06:** `00 00` with one remap stored, with the power switch off / on, after a dongle → cable switch, with the keyboard drawing its own battery bars, and through 20 s of the charging animation. `02 04` seen only at 14:15 that day and in the 11-25 Armoury captures: not remaps, not the battery. Meaning unknown, not used |
| AD6 | **Wake without "Allow this device to wake the computer":** Device Manager › the keyboard / dongle › Power Management, untick it (needs your admin rights once); dongle only, sleep the PC, wake it with the power button | Does the keyboard link and light up again by itself? Write down what happens; tick it again afterwards. **2026-12-06 ✅ on the dongle:** wake off on the dongle's 3 wake entries (MI_00, MI_02 Col04, MI_03, set by Claude through WMI `MSPower_DeviceWakeEnable` with the owner's UAC OK), PC woken with the mouse: link up at once (16:53:02), keyboard typed. Turned back on afterwards. **Cable ❌ (confirmed, 16:55):** wake off on all 7 cable entries + the dongle's, cable + dongle in, woken with the mouse: the cable reopens but every write times out (device suspended) until the cable is replugged (16:55:38), then the dongle and the cable work again. So the cable needs "Allow this device to wake the computer"; the dongle doesn't. Everything turned back on (cable 7, dongle 3 entries as before) |

## AE. v2.0.1 checks (added 2026-12-12) - M key combos, Focus switch, laptop, small Setup, other keyboards

| # | Check | Expect / write down |
|---|---|---|
| AE1 | **M key combos, cable:** Focus on (M1 start / pause, M2 skip, M1 + M2 focus mode by default). Tap M1, tap M2, press M1 + M2 together, hold M1 | Taps run their own job (about 0.2 s later than before); M1 + M2 together = focus mode on / off, neither key runs its own job; nothing stays held |
| AE2 | Same as AE1 on the **dongle**; also M2 + M3 / M3 + M4 with a macro each (Macros › Keys) | Same. Write down if a together-press is sometimes missed (the 200 ms window may need changing) |
| AE3 | **M1 tap latency:** does the 0.2 s wait of a combo key feel slow? | Owner's call: keep, shorten, or no wait when no combo has a job (that is already so) |
| AE4 | **Focus page:** the switch in the Timer card header; card faded while off; pick Short break while idle | 05:00 shows at once; while a timer queues the next phase ("Starting in 10 s") the picker shows that phase |
| AE5 | **Home top line:** a tip and "Why is my keyboard dark?" (Lights off) | Both at the top of Home, one line each |
| AE6 | **Laptop at 150 %:** open every page | Tighter spacing, nothing cut off; a page that still doesn't fit scrolls |
| AE7 | **Small Setup on a PC without .NET 10** (laptop, if it has none: Settings > Apps, "Microsoft Windows Desktop Runtime 10") | The Ready page says .NET will be downloaded (about 57 MB); Windows asks for permission once; the app starts afterwards. Cancel the permission once: Setup stops with the download link |
| AE8 | **Other keyboards (Raw Input):** ripples on, type on another keyboard (laptop's own, or a second USB keyboard), then on the Claymore | Other keyboard: no ripples / heat on the Claymore. Claymore: ripples as before, no visible delay (they wait up to 50 ms). Bridge log: "Raw input: Claymore keyboard found" |
| AE9 | Same on the **dongle**, and the **numpad** keys (numbers) | Claymore keys ripple, the other keyboard's don't |
| AE10 | A Claymore key **with a macro** (e.g. Macros › Keys › F5 = a shortcut): press it | Ripple still shows (the hook swallows the key; Raw Input never sees it, so nothing cancels it) |
| AE11 | Settings › General › Other Keyboards: switch **off**, type on the other keyboard | Its keys make ripples again (the old behaviour) |
| AE12 | Battery at or below the low level (Esc pulses red), then plug in the cable | Esc stops pulsing within a few seconds; unplug: it pulses again (v2.0.3; seen once 2026-12-13: it kept pulsing while charging) |
| AE13 | Battery below 25 % in app mode (keyboard's own low alert = 25 %): watch the keyboard | Unverified: the keyboard's own low-battery lighting alert did not show on 2026-12-13, maybe because the app draws every frame. Try once in Onboard mode to see what the alert looks like |
| AE14 | Other Keyboards on: give a letter a macro (Macros › Keys), press it on the laptop keyboard | The Claymore ripples for it (expected: a key the hook takes for a macro never reaches Raw Input, so its keyboard can't be told; the Settings hint says so) |
| AE15 | Other Keyboards on: hold a letter on the laptop until it repeats, let go, then within a second press the same letter on the Claymore | The Claymore ripples (v2.0.3: the laptop's repeats and release no longer cancel it) |

## I. Focus mode and app rules (added 2026-11-18, v1.9.4)

First: Focus page › Timer keys › **Use M1 + M2**. Times can be set to 1 minute for quicker checks (Reset afterwards).

| # | Check | Expect / write down |
|---|---|---|
| I1 | Focus page: switch **Focus mode** on | All 12 F keys faint red, F1 breathing (every ~3 s); rest of the keyboard unchanged — ✅ 2026-11-20 (dongle, owner) |
| I2 | Tap **M1** | Timer starts: F1–F12 full red, page shows Pause — ✅ 2026-11-20 (dongle, owner) |
| I3 | Tap M1 again | Paused: lit keys dim + slow breathing (~4 s); tap again = resumes — ✅ 2026-11-20 (dongle, owner) |
| I4 | Tap **M2** | Skips to the short break: F keys green — ✅ 2026-11-20 (dongle, owner) |
| I5 | **Press M1 + M2 together** (v1.9.5, replaces "hold M1") | Focus mode off: F keys back to normal lighting, page switch off; neither M1 nor M2 runs its own job. Again = on — ✅ 2026-11-20 (dongle, owner) |
| I6 | Focus mode off, tap M1 | Turns focus mode on **and** starts — ✅ 2026-11-20 (dongle, owner) |
| I7 | Last minute of a phase / end of a phase | F keys pulse in the last minute; the chosen light flashes at the end + Windows notification |
| I8 | Settings › Colours: pick another focus colour | F-row uses it at once (also the ready look) |
| I9 | Home card switch + tray "Focus mode" item | Same on / off as the page |
| I10 | Same as I2–I5 on the **dongle** | Same behaviour (M keys over the dongle unverified) — ✅ 2026-11-20 (dongle, owner) |
| I11 | Re-run `tools\selftest.ps1` with the app closed, without touching the PC | "app rule switches on" + "game profile switches on" PASS (failed on 2026-11-18 only because Character Map could not come to the front while the PC was in use) — ✅ 2026-11-18 (v1.9.5 build, automatic): both PASS with the PC untouched |
| I12 | Sounds (v1.9.5): ▶ next to each sound, then let a 1-minute phase end | Calm and quiet; the right sound per event; volume slider works |
| I13 | Notification (v1.9.5): focus mode on, open the Windows notification centre | One "Claymore II Control" notification: phase, time left, progress bar; Pause / Skip / Focus mode off buttons work; it pops up only at the end of a phase; gone when focus mode is off |
| I14 | Used-up keys + F-row brightness (v1.9.5) | Black / your colour / normal lighting on the passed F keys; the slider dims the F-row |
| I15 | Brightness sliders (v1.9.5): Lighting › Presets › Brightness with Effect, Static colour and OpenRGB; ripple and per-key brightness | Each dims its own part; switching source keeps the value; another preset has its own value |
| I16 | Home board (v1.9.5): Edit Home, drag a card, drag a right edge | Card follows the mouse with a shadow, others glide (not jump) to make room; width snaps to 1/2/3 columns without flicker; no stretched empty cards |
| I17 | Notification click (v1.9.5 fix): focus mode on, open the notification centre, click the notification body, then each button | Body opens the app (no Microsoft Store); Pause / Skip / Focus mode off work — ✅ 2026-11-19 (user: buttons work). Windows still folds the buttons behind the arrow (no way found to stop it); the notification is replaced silently every 10 s so it stays on top (user: keep it) |
| I19 | New effects (2026-11-19): Breathing two colours, Spotlight, Starry night, Rain, Equalizer bars, Bass pulse (play music for the last two); move each slider | Each looks right; every slider does what its line says; Reverse shows only where it works; EQ bars follow the music (bass left) — ✅ 2026-11-19 (user: all six pass, EQ + bass tested with music the night before). User asked: speed / size / reverse saved per effect (done v1.9.6), colours + fps shared; colour palettes + any number of colours per effect (v1.9.6, in work) |
| I20 | Colours (v1.9.6): 1–6 colours per effect (+ / −), palettes in the colour picker, Background + "Use" suggestion, ripple suggestion, recommended colour in the picker, colour sets | Every effect uses the whole list; palettes fill the list; suggestions look good — first round ✅ 2026-11-19 (user: "they work"); new picker + background suggestion still to check |
| I21 | Lights off (v1.9.6): Source › Off, then Battery lights › Off (bars dark) | Keyboard dark except per-key colours, lock-key lights, ripples; with the second, the 4 battery bars dark too (checked in the bridge's frame 2026-11-19) — ✅ 2026-11-20 on the keyboard (owner) |
| I23 | Battery bars follow the lighting + charge (v1.9.6): Lighting › Battery lights › "Follows the lighting", tick "Also show the charge" | The bars show the lighting's colours, but only as many as the charge (69 % = 3 bars; checked in the bridge's frame 2026-11-19, not yet looked at on the keyboard) — ✅ 2026-11-20 on the keyboard (owner) |
| I25 | Keyboard's own bar steps (v1.9.6): Battery lights › "Shows the battery level"; note the bars and the % in the app at a few charges (e.g. ~80, ~70, ~45, ~20 %) | Tells us the firmware's steps (assumed 75 / 50 / 25, not published by ASUS); if different, the app's default steps get changed to match |
| I26 | Changeable steps (v1.9.6): "In my colours" or "Follows the lighting" + charge, set Steps to e.g. 80 / 70 / 60 | Bars drop at the new %; colour labels follow (FRAME check 2026-11-19 at 68 %: 2 bars) |
| I27 | Profile switch (v1.9.6 fix): click the header's profile buttons quickly (e.g. 2, 4, 2), also Fn + 1…6 | The last one sticks on the keyboard and in the app, no jump back after a few seconds, lighting follows at once (UI test 2026-11-19: passes with the bridge re-sending a dropped switch) — **✅ 2026-11-20** (dongle, owner: header clicks and Fn + number, no jump back on the keyboard or in the app; the log shows the keyboard dropped 3 of ~14 quick switches and the bridge's re-send fixed each) |
| I28 | Connection quality (v1.9.6): Home and Device show "Wireless · good (n ms)"; move the dongle far away / behind the PC | The ms rise or it turns "fair" / "weak" when the link gets worse (thresholds are our own guess; 7–18 ms, 0 % lost measured near the PC) |
| I24 | Focus used-up keys colour (v1.9.6): Focus › Used-up keys › A colour | The picker shows a recommended colour (dim, a different hue from the 3 phase colours); on the keyboard the used-up F keys can't be mistaken for the keys still left |
| I22 | Preset preview (v1.9.6): Lighting › Presets, pick another preset in the list, then press Back / Use for this profile / go to another page | Keyboard shows the picked preset at once with a banner; Back or leaving the page puts the profile's preset back; "Use" keeps it (checked through UI Automation + bridge log 2026-11-19; not yet looked at on the keyboard) — ✅ 2026-11-20 on the keyboard (owner) |
| I18 | Lighting › Keys & groups: pick a group, colour it, check "Coloured now", press Follow lighting on a row | The group shows as one row with its colour; Follow lighting gives those keys back |
