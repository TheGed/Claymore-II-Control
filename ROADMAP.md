# Claymore II Control — Roadmap

## Vision
A lightweight, free Armoury Crate replacement for the **ASUS ROG Claymore II** that works fully on its own
and integrates cleanly with **standard OpenRGB** for people who want their whole PC in sync.

## Principles (non-negotiable)
1. **Keyboard only** — never controls other RGB devices.
2. **No admin rights**, ever — not to install, not to run. One exception (owner, 2026-12-09): when a PC lacks the
   .NET 10 Desktop Runtime, the Setup runs Microsoft's own .NET installer, which asks Windows for admin once.
3. **Vanilla OpenRGB** — sync works with the official OpenRGB and its official plugins; no custom builds or hidden setup.
4. **Light on resources** — near-zero CPU; the app uses memory only while it is open.
5. **Private and local** — key presses are used only on this PC; nothing is logged or sent.

## Milestones

| Milestone | Goal | Done when |
|---|---|---|
| **M1 — OpenRGB integration** | The keyboard is a **visible device in OpenRGB**; a clear switch **"controlled by the app" / "controlled by OpenRGB"**; one effect can travel **keyboard → PC → keyboard** using OpenRGB's Visual Map. | A fresh OpenRGB install + one button in the app is enough to see the keyboard in OpenRGB and run a cross-device effect. |
| **M2 — Everyday use** | Lighting profiles, start-with-Windows toggle, tray quick-switch, modern colour picker, ISO/ANSI layout preview, first-run setup. | A new user can install, pick a look, and forget about it. |
| **M3 — Armoury Crate parity (v1.2)** | Protocol research (Armoury Crate packages, latest Claymore II firmware, ASUS drivers — read-only analysis); **onboard memory**: switch onboard profiles, edit them (RGB + macros) and sync with the app; **battery indicator mode** (Armoury Crate's "battery indicator follows the lighting" instead of the percentage gauge); **Fn+F12 mode** (fast charging / USB hub passthrough) switchable in the app (the user's F12 is broken); hardware macros; verified sleep / power-saving commands. | The main Armoury Crate features work without Armoury Crate, including what is stored on the keyboard. |
| **M4 — Per-key & per-app (v1.3)** | **Permanent key colours**: chosen keys keep a fixed colour that nothing overrides (effects, OpenRGB sync, ripples, battery gauge); **per-game / per-app profiles**: lighting + macro sets that switch automatically with the foreground app; paint per-key colours on the preview; new effects. | A game starts and the keyboard switches by itself; marked keys never change colour. |
| **M5 — Release (v1.5)** | Release builds, README with screenshots, licence, installer polish (private GitHub repo already exists: `TheGed/Claymore-II-Control`, first named `TheGed/ClaymoreControl`). | Someone else can install it from GitHub. |

## Next versions (plan, 2026-11-30 — from the user's answers on the Fable review, docs/review-2026-12-fable.md)
Order rule: safety first, then "lightweight", then words (before new UI is added on top of them), then new features
that share one part of the code, then the big changes that must be done before the repo goes public. Inside one
version the items are built together in one batch (they touch the same files); the versions run one after another.
While a version is being built, the user can do the desk tests of the version before it.

| Version | Theme | Items | Desk tests |
|---|---|---|---|
| **v1.9.15** (released 2026-11-30) | Security + safety net — no new pages | S1 safe names, S2 + U17 restore shows `run:` / `text:` macros (unticked) + bridge `run:` only local files / http(s), S3 bug-report zip hides notification app names, S5 commands can't end the bridge, S6 desk-test commands only with `[debug] desk_tests`, S7 Lock me in reopens only seen paths, S8 Drive sign-in timeout + 20 MB limit, S9 `app.json` safe write, S10 own Google secret under DPAPI + not in backups, S11 bridge removes its own startup entries when the app is gone + README line, S12 no `..\` bridge outside DEBUG, S13 OpenRGB argument list, S14 full E1.31 id + README line, O8, **D7** sandbox bad-argument run in `build.ps1` (proves S5), **F9** panic keys (both Ctrl + Esc 2 s = macros off) + `--safe` start | F9 panic keys; restore dialog with a `run:` macro |
| **v1.9.16** (released 2026-11-30) | Lightweight — nothing runs that isn't needed (+ user: profile pop-up) | O1 focus poll only on a bridge signal, O4 mutex check instead of process lists, O5 / O7 timers only while needed, O6 notification watcher, **D5** Settings › Extras (Focus, Lock me in, Drive, Notification Light; off for NEW installs only; an off extra runs no timer / hook / watcher; its page stays with "Turn on"), O2 still frame every 5-10 s + O3 device-change instead of HID lists (both behind an ini switch, default changes only after the desk test). D5 goes here because it uses the same timers as O1 / O5 / O6 / O7. Check with `tools/measure.ps1` before / after. | O1 M-key focus with the app in the tray; O2 10 s gap on cable / dongle / after wake; O3 plug / unplug cable and dongle |
| **v1.9.17** (released 2026-12-01) | Words and small UI fixes | U1 no-keyboard hint, U2 OpenRGB missing / not running, U3 notification access re-check, U4 "Battery lights", U5 "stored on keyboard", U6 no "look" (default presets renamed once), U7 switches, U8 cut-off texts, U9 "Manage…", U10, U11 "Edit …" buttons, U12 (macros switch only on the Macros card, "OpenRGB sync", effect name in the status), U13 one battery number, U14, U15 Sleep and Power labels, U16, U18, U22 fixed colour only on Keys & Groups, U19 Home switch "Notification light", U21 tray profiles + Lights off, **F19** Undo for 10 s, then **U20** three Home tips last (they use the final words). Fitcheck 1300 + no-scroll 1360 x 1000. | none (wording); U21 tray profile switch on the keyboard |
| **v1.9.18** (released 2026-12-01) | New lights — all are layers in the bridge's drawing | **F12** evening dimming, **F2** wheel level bar on the number row, **F4** mic-mute light + `mic:toggle`, then **D4** Layers card on Lighting (lists every layer in priority order incl. the new ones, hover a key = which layer colours it), then **F1** "Why is my keyboard dark?" (tray + Home; reads the same layer / state list). | F2, F4, F12, D4 hover names |
| **v1.9.19** (released 2026-12-01) | Macros | **F8** `text:` fields {date} {time} {clipboard}, **F7** macro recorder + step editor (records only in the app's own window). | F7 playback in a few programs |
| **after v1.15** (was v1.9.20, then v1.11.1) | Battery (after the user's full run-down) | Voltage decision A / B / C from `battery-history.csv`, then **F14** time left + evening reminder. | the run-down itself |
| **v1.10** (released 2026-12-01) | Before going public: the base | **D1** named pipe + push instead of UDP + key file + polling (public protocol is hard to change later), suggested together with **D2** fixed-id file names (also a format change; ask the user). | full selftest + uitest |
| **v1.11** (released 2026-12-01) | Languages | **D8** all texts in resource files, then the language option (most-spoken languages + Turkish, list decided with the user). Comes after v1.9.17 so the texts move once, already in their final words. | fitcheck per language |
| **v1.12** (released 2026-12-01) | Leftovers + words + two small features | v1.11 leftovers (group names translated, Looks / Home fit in fr / es / pt-BR, `fitcheck -Shots`), **D3** fewer nouns, **F3** typing-language light, **F5** tap / hold keys. | V1-V9 (in v1.15) |
| **v1.13** (released 2026-12-01) | Presets | **F11** game layout preset, **F13** preset as a short code (both in Lighting › Presets › Manage…). | W1-W7 (in v1.15) |
| **v1.14** (released 2026-12-01) | Home | **D9** simpler Home. | X1-X4 (in v1.15) |
| **v1.15** (released 2026-12-01, desk tests postponed) | Desk-test release (D6) → keyboard map release | No new features: every open desk test in `docs/desk-tests.md` (N1-N11, O-V, no battery tests), combo-lag test, `[performance]` defaults from P2 / P3, F16 travel mode only after the stored key-change test. Fix or remove what fails, drop "unverified" from texts that pass. Then stop for the user (v2.0). | all |
| **v1.16** (released 2026-12-01, desk tests postponed) | Bug fixes (user's list) | Home cards (black texts, Keyboard card spread), numpad side remembered, stuck lights after wake, window scales with its size, bigger map, tidy card columns, Lighting tab names. | Y1-Y4 |
| **v1.17** (released 2026-12-02) | Wide windows + v2.0 decisions | Fixed text size, 3–4 card columns, Settings › About, own "C II" map logo, new icon, installer info page, LICENSE holder. | C / II clicks, tray icon, wizard look |
| **v1.22** (released 2026-12-03, desk tests postponed) | Owner's picks: new features, own tests, then desk tests | **F16** travel mode, PC load bar (CPU / memory on 1–0 or F1–F12), **F14** evening battery reminder; UX-6 drop-down fit check, Inno Setup signature check, Focus labels translated, desk-test short list. | AC1-AC8 + the short list |
| **v1.20** (released 2026-12-02) | Fixes from the post-public review | Safer restore (risky keys listed), remaps never stuck, helper restarts + re-hooks, updater without gh, "background helper" + "key set" words, privacy pages true, release workflow pinned. | DT-1…DT-10 (desk-tests AA) |
| **v1.19** (released 2026-12-02) | Finish v1.18.1 + going public | Macros key selection, one dialog look, laptop brightness (WMI), pipe line cap, fresh-data texts, repo public, Pages site, Google sign-in in production, porting guide, signing prepared (SignPath). | Z1-Z5, Drive sign-in with a non-test account |
| **v1.18.1** (built 2026-12-02, NOT released: owner says not fixed yet, v1.19 finishes it) | Owner fixes | Logo click chooser back, thick II everywhere, tray icon redrawn with a battery bar, Static picker in its card, equal map size, ClearType. | tray icon + logo clicks on the real PC |
| **v1.18** (released 2026-12-02, without the owner) | Review + docs | Review fixes of the v1.17 parts, hold time in the UI, README "What's new", CONTRIBUTING + issue forms. | none new |
| **v1.25** (released 2026-12-06) | Everything left before v2.0 | Releases built on GitHub (done: draft-release job, reviewer removed); README "Why it's built this way" (done); dongle gentle "repair link" (service mode in / out); OpenRGB contribution prep for the Claymore II (0x1934 is not in OpenRGB; sending it is the owner's call); E1.31 port closed while OpenRGB sync is off - only if OpenRGB's effect still starts cleanly; research: Fn + F12 command (owner's F12 key is broken), battery charge limit (battery is new: fitted after the first weeks), firmware source other than Armoury (only if one exists); `[performance]` defaults, combo lag, wheel after sleep, slow bridge start; empty `catch` review. **Dropped:** Lock me in for websites (Edge extension). | power switch / cable indicator recording, wake without "Allow this device to wake", the short list |
| **v2.0.0** (released 2026-12-06) | Going public | See "v2.0 = going public" below (no code signing: owner 2026-12-03), Google Drive out of "Testing" (done 2026-12-06: In production; branding verification pending), ~~Google token server on Cloudflare Workers~~ **dropped (owner, 2026-12-06)**: Google treats a desktop client secret as not secret, the flow is PKCE + loopback, and a server would break "local / private". | |

**v1.9.16 notes:** O6 FileSystemWatcher tested and not usable (events only when Windows closes the store file,
12 s+ late) → 500 ms check. O2 / O3 are in, behind `[performance] still_resend` / `device_watch` (ini, off) until desk
tests P2 / P3. Added by the user: the profile pop-up (Settings › Extras › Profile Pop-up; desk tests P4 / P5).
Tray app CPU 0.21 % → 0.08 % (measure.ps1). Fitcheck: no new lines; Home (your layout) and Macros › Keys scroll by a
few px, the same in v1.9.15 → for v1.9.17 (UI fixes).
**v1.9.17 notes:** all U items + F19 + U20 in. Device label kept as "Battery saving" (when it starts is unverified,
so no "When the battery is low"). Home / Macros scrolling and the cut Home texts fixed; with fresh data Lighting ›
Presets scrolled with ripples on (+157 px) → fixed. The two old uitest failures (paint, home-edit) were test drift.
O2 / O3 switches get UI only after desk tests P2 / P3. New desk tests Q1–Q4.
**v1.9.18 notes:** user picks (2026-12-01): evening dimming = time range + level chosen by the user (default off,
23:00-07:00, 30 %, 10-min fade); level bar for Volume + Screen brightness, on by default; mic light key picked by the
user (none by default), red while muted, normal light otherwise, the key toggles the mute; Layers = read-only list
with Edit links (no second set of switches); "Why dark?" always in the tray, on Home only while the keyboard is dark.
New tabs Lighting › More Lights and Layers. New desk tests R1-R7.
**Overnight plan (user, 2026-12-01):** build v1.9.19, v1.10 and v1.11 one after another without the user (each its
own chat, release and handoff); v1.9.20 (needs the run-down) and v1.12 (desk tests) wait for the user. Picks:
F7 recorder has a "Record delays" on/off checkbox before recording, and every delay can be edited or deleted in the
step editor afterwards. v1.10 = D1 named pipe + push AND D2 fixed-id file names together (old files moved once,
automatically). v1.11 languages: EN, TR, DE, FR, ES, PT-BR, RU, ZH-Hans, JA, KO, PL, IT (Claude translates, the user
checks the wording later).
**v1.9.19 notes (built overnight, decisions taken alone):** step macros are a new action `seq:` (`r<n>|+Key|-Key|w<ms>`,
r0 = until pressed again), played by the bridge one step at a time; pressing the same key again stops it; keys it
still holds are let go after each round; panic keys stop it too. "Record delays" is on by default; recording stops
when the recorder window loses focus; at most ~480 steps, waits 0–60 s. "Plays" offers once / 2 / 3 / 5 / 10 times /
until pressed again. Text fields use the Windows date / time format ("d" / "t"), the clipboard at most 5,000
characters, line breaks typed as Enter, tabs as Tab; fields stay unchanged if not one of the three. Neither a
recorded macro nor a text / run job can be stored on the keyboard (the checkbox hides). New desk tests S1–S6.
**v1.10 notes (built overnight, decisions taken alone):** D1 = named pipe `ClaymoreIIControl-<SID>` for this
Windows user only, the bridge pushes status / frames / focus keys / profile switches (no UDP control port, no
`control.key`, no polling for those; the Layers tab and the Keyboard check window still ask while open). D2 =
numbered files with the names in a per-folder `index.ini` instead of "the name inside the file", so the bridge
finds a preset by name with one small file read; Games\<exe>.ini stays named after the program. The user's files
were moved once automatically (copy kept in `Backups\pre-v1.10-files`); old backups still restore. Battery work is
renumbered v1.11.1 (a v1.9.20 after v1.10 would look older to the updater). Sandbox bridges get their own pipe /
mutex per id, so test runs in several checkouts don't collide. New desk tests T1–T7.
**v1.11 notes (built 2026-12-01, decisions taken alone):** D8 = the English text is the key (no resource ids): code
uses `L.T("…")` / `L.F($"…")` (Services/Loc.cs, the composite format "{0} keys" is the key), XAML texts are translated
by a walker after `InitializeComponent`, translations are `Lang\<code>.json` embedded in the exe. So a reworded English
text simply needs its new translation (`tools\i18n.py check` lists what is missing; until then the English shows).
Language = Settings › Appearance › Language, "Windows language" by default (zh-* → zh-Hans, pt-* → pt-BR), applied
after **Restart now** (the app restarts itself). UI tests always run in English (`--uitest` forces it; `--lang <code>`
overrides for fitcheck). Not translated on purpose: the bridge's own few texts, log lines, the bug-report README,
key names (Ctrl, Esc, …), built-in key-group names (they are also ids), palette proper names. Translations by Claude
(Sonnet subagents, one per language, glossary in the brief), Turkish checked by Opus; the user checks wording later.
Installer: Inno's own wizard languages + our texts in `install/Languages.iss` (no official Chinese .isl → English).
Battery work moved out of the chain to after v1.12 (user, 2026-12-01; branch `claude/battery-f14-d73640`).
D3 fewer nouns left to v1.12 (with English-as-key the "texts move once" reason is gone).
Plurals: never an English "s" suffix as a value — write the singular and plural texts in full (`n == 1 ? L.T("1 key") :
L.F($"{n} keys")`). Texts were shortened per language until fitcheck shows no wrap at 1300 / 1360 in all 12 languages
and no scroll at 1360 for en / de / tr / ru; fr / es / pt-BR still scroll 4–11 px on Home and Lighting › Looks (left
for v1.12). Home's Keyboard card falls back to 2 columns when its last column gets narrower than 150 px (long
translations). Release checks: uitest passed (English); the selftest found the keyboard asleep (only status / version
ran) → rerun in the v1.15 desk tests.
**Chain plan (user, 2026-12-01):** v1.11 → v1.15 one after another, each its own chat with a handoff; every desk
test moves to v1.15, which stops for the user. No battery work or tests in v1.11-v1.15.
**v1.12 notes (built 2026-12-01, decisions taken alone):** D3 = a profile *has* its lighting and its keys (Profiles:
"Lighting" / "Keys", "Edit lighting" / "Edit keys"; cards "Lighting: X", "Keys: X"); the preset / key-set names stay
in the lists, and "shared" / "Shared with …" appears only when another profile really uses the same; Macros ›
Keys says "Key set" instead of "Macro set". F3 = a layer (`[langlight]` on / target logo or a key name /
`<culture> = RRGGBB`), the bridge reads only the keyboard layout of the window in front (no typing), checked after
every key-up and by a short poll; colours default to one per installed input language when switched on; the logo
target gives way to the notification light while it plays. F5 = `[hold]` in the macro set (`<key> = <action>`),
"When held" on Macros › Keys (Same as a tap / Ctrl / Shift / Alt / Win / Esc / Play-pause / Mic toggle / any key or
shortcut); held = longer than 200 ms (`[macros] hold_ms`, ini only, 100-1000) **or** another key pressed meanwhile
(the other key is then sent after the hold key goes down, so Caps-as-Ctrl + C works). Keys typed by other programs
are never treated as holds. Not testable automatically (injected keys are skipped) → desk tests V5-V7.
**v1.13 notes (built 2026-12-01, decisions taken alone — please check):** both live in the preset **Manage…** menu
(no new card, so the page keeps fitting). F11 "New game preset…" = a dialog with key sets as toggles (W A S D, Q E R F,
1–5, Space/Shift/Ctrl on; Tab/Esc, Z X C V, G T, 6–0, F1–F4, Arrows off), one key colour (red FF3B30), "Rest of the
keyboard" 0–60 % (15 %) and a name; it copies the preset being edited, sets its brightness to the dim level, per-key
colour brightness to 100 % and writes the keys into `[fixed]` — no bridge change (per-key colours already beat the
effect and have their own brightness). "Saved as that game's profile" = a hint to add the game in Apps & Games
(an app rule can use the preset); no automatic rule. F13 = `CL2P1.` + base64url(deflate of `section.key=value` lines):
only the lighting keys of a preset (keyboard base / colour / per-key brightness, effect incl. per-effect speed,
ripples, `[fixed]` colours for real key names, `[locks]`), every value checked by type (hex colour, number 0–1000,
true/false, short lower-case word); a code holds no name, macro, program or path. "Paste code…" fills in a code from
the clipboard, then asks for a name ("Shared preset"); the new preset shows as a preview until "Use for this profile".
Also fixed: the ripple labels on Presets wrapped / the tab scrolled in ru / fr / es / pt-BR / it / pl with ripples on
(label column now grows with the text). Left for v1.14 (Home): Home scrolls 11 px at 1360 in es / pt-BR with the
user's current data (same in v1.12).
**v1.14 notes (built 2026-12-01, decisions taken alone — please check):** D9 only (user: no battery work in v1.14; the
F14 branch stays parked). New Home standard = **At a Glance** (one wide card: Keyboard = Wired / Wireless / Not
connected + cable / dongle / signal line, Battery = the one battery number + bar + state, Profile = the profile in use +
its preset, or the app rule in effect / "Stored on keyboard") + the **live map**. Every other card (Keyboard details,
Lighting Control, Profiles, Preset, Battery, Quick Switches, Battery History, Macros, Focus) stays, off by default,
under Edit Home › + Add card. Each glance item is a button that opens its page (Device, Device › Battery, Profiles).
**Every existing Home was switched to the new standard once** (also custom layouts — the user's own had 10 cards);
the old layout is kept in `app.json` `HomeCardsOld`, and Edit Home shows **"My old cards"** (with Undo) until it is used.
Reset = the new standard. The es / pt-BR scroll on Home at 1360 is gone with the shorter standard Home.
**v1.18 notes (2026-12-02, built without the owner):** review pass over the v1.17 parts (logo texts as whole translation keys, safer own-logo files, About disclaimer before the first status, third-party link), hold time for "When held" in the UI, README "What's new" per version, CONTRIBUTING + issue forms + PR template, publishing-research §6 ticks. Details: DEVELOPER-MAP "v1.18". Still waiting for the owner: see the v1.19 handoff list (signing, Drive "Testing", VirusTotal / Defender uploads, lawyer checks, git-history decision, desk tests, battery run-down, Cloudflare).
**v1.17 notes (released 2026-12-02):** user: full screen keeps text sizes and fits more instead of zooming → no
scaling, wide windows get 3–4 card columns (`CardColumns.cs`); Backup tab two cards; OpenRGB path shows its end.
Checked with sandbox pictures at 1360x1000, 1920x1040, 2560x1400. Not released yet (user: commit, push, install only).
Then: Solid colour card, Ink badges, M badges on every page from the start (user); v2.0 checklist items that need no
decision (privacy / notices / security files, disclaimers, provenance, licence checks; `docs/publishing-research.md` §6).
**v2.0 decisions (user, 2026-12-02):** name stays with the disclaimer; motto "Control what you own…" (app rail,
Settings › About, README, GitHub description); Settings › About with the story (draft: user edits) ; own map logo, the
official one only as the user's own `logo.svg` (README "The logo on the keyboard map"); LICENSE "Görkem Demir"; git
history paths stay; installer info page (no accept click, fresh installs only); Actions + CodeQL when public.
**Still waiting for the user** (v2.0): About story edits, signing, Drive "Testing" exit, VirusTotal / Defender uploads,
lawyer checks, desk tests.

**v1.16 notes (2026-12-01):** bug-fix release from the user's list, built and checked without the user ("fix everything,
test without me, release and stop"). Fixed: At a Glance texts were black (the button template got no theme colour);
the Keyboard card's items now spread over the card; the map shows the **last numpad side** until the keyboard answers
(app `LastSide`, bridge `numpad-side.txt`) - the same cause made **lights stick after wake**: the bridge started while
the keyboard slept, assumed "right" and drew the right-side layout for ~17 s (log 2026-12-01 13:20); the **whole
window scales** with its size (min of width / 1360 and height / 1000, pop-ups too), pages get up to 1640 px on wide
screens, map 198 px on Lighting (+ any extra height); page columns end on one line (`FillStack`); Lighting tabs
renamed (my pick while the user was away): **Effects, Key Colours, Battery, ROG Logo, Extra Lights, Overview**; Extra
Lights 2 x 2. uitest 67/67, fitcheck en/de/tr/ru 1300/1360 clean (Home scrolls only with the user's own 10 cards).
Desk checks Y1-Y4 wait with the rest.
**v1.15 notes (2026-12-01):** before the desk tests the user asked for the keyboard map to be redone (approved draft:
5 looks **3D, Neon line, Glass, Ink, Minimal** instead of 7; legends centred, shifted sign small above; font **Chakra
Petch**; M1-M4 never lit; logo, battery bars, wheel unchanged; lock / M badges flush in the bottom corners, bigger,
never overlapping). Built without waiting (user order), every look and every badge checked one by one with the new
`--mapshots` pictures in 3 themes. Fixed on the way: Neon / 3D legends vanished on dark keys and on light caps, deep
blue legends too dark, Glass colours muddy, numpad second lines and two-line legends too close to the badges, Minimal
badges over the colour bar. Old saved style names move to the nearest new look (glow / 3d soft / real → 3D, outline →
Neon line, fill → Glass). Then (user): the fixed-colour badge shows a **brush** instead of a lock; a dongle drop
counts as **asleep** (not "off or out of range") when no key was pressed for the sleep setting + 1 min (the log showed
wrong "off" after a mouse move and after a bridge start while the keyboard slept). **The user postponed every desk
test "until I say so" and had v1.15 released untested** (no uitest either); the next chat fixes bugs. The whole
desk-test list (N-X, combo lag, P2/P3 defaults, F16 after M5) is still open in `docs/desk-tests.md`.
**Later (no version yet, ask the user when the chain is done):** ~~F16 travel mode~~ (built in v1.22, owner 2026-12-02; desk tests M5–M7 + AC1–AC3), combo-lag test (Ctrl + arrow with a static colour vs Type heat) — both in v1.15.
**v1.9.15 note (S11):** "the bridge removes its own startup entries when the app is gone" can't work: the uninstaller
deletes the bridge too, so nothing is left to clean up. Built instead: a README "Known limits" line (turn off Start
with Windows in each account first; a leftover entry points to a missing file and does nothing). The "all users"
uninstaller already removes the sign-in task by name (tasks are machine-wide; unverified with two accounts).
**Not doing (user, 2026-11-30):** F6 second layer, F10 paint on the map, F15 dongle placement helper, F17 Ctrl+K
jump, F18 cheat sheet.

## Status
- **v1.0 = M1** done 2026-11-12.
- **v1.1 = M2** built 2026-11-12: lighting profiles (Lighting page + tray; .ini files in `%LOCALAPPDATA%\ClaymoreIIControl\Profiles`,
  six starter looks), tray quick-switch (profile / effect / controlled by OpenRGB / ripples) with an optional tray icon at
  sign-in (`--tray`, ~18 MB), in-app colour picker with live preview (WinForms ColorDialog removed), ISO/ANSI preview with
  key labels from the Windows keyboard language, first-run setup (re-run from Settings). Start-with-Windows was already in v1.0.

### M2 decisions (2026-11-12)
- A profile holds the lighting only: controlled-by (effect/static/OpenRGB), effect + colours + speed/brightness/beam/reverse,
  static colour, ripple settings. Not macros, power, battery, fps or app settings.
- No profile hotkeys in v1.1 (tray + app only). Tray icon is always shown while the app runs.
- Layout is a setting (`[keyboard] layout = iso|ansi`, default ISO — Windows can't detect the physical layout). On ISO the
  bridge maps scan 0x2B to the `IsoHash` key (next to Enter) for ripples and macros; a macro saved on `Backslash` still works.

- **Fix after v1.1:** "Open OpenRGB" started OpenRGB without the user's profile (empty Effects tab, exit profile "Off"
  on close) and could start duplicate copies. Now: Settings → OpenRGB card (program path auto-detected from the OpenRGB
  sign-in task / Start-menu shortcut / usual folders, or Browse; profile = same as the sign-in task by default); an already
  running OpenRGB window is brought to the front instead.

- **v1.2 = M3** built 2026-11-12: Onboard memory page (6 slots edited in the app, Sync to keyboard, switch active
  profile from the page and the tray, "show onboard lighting" preview), battery indicator mode (Battery page), Power page
  reads the keyboard's sleep / power saving / low-battery level back (commands verified), installer keeps the
  start-with-Windows choice (delay / off).
  Tested by the user on the keyboard (6 onboard profiles synced, preview, indicator). Protocol notes: `docs/protocol.md`.

### M3 decisions (2026-11-12)
- Protocol source: ASUS's own WebHID code for the ROG Azoth (GearLink, same command family) + OpenRGB + read-only probes;
  findings outside the repo in `%USERPROFILE%\ClaymoreResearch\FINDINGS.md`, summary in `docs/protocol.md`.
- **Onboard profiles: the app is the master.** 6 slots are edited and stored locally (`Onboard.ini`); nothing reaches
  the keyboard until the user presses **Sync to keyboard** (like Armoury Crate). One-way: changes made on the keyboard
  or elsewhere never flow back (the keyboard can't report a slot's contents, only the active slot and its effect type).
  Only the keyboard's built-in effects can be stored. Switching the active slot is immediate (app + tray).
- Battery indicator mode (follows lighting / shows battery) is a keyboard setting, applied immediately like power settings.
- Power page reads sleep / power saving / charging / low-battery level back from the keyboard (commands verified).
- **Fn+F12 (fast charging / USB passthrough): skipped** — ASUS documents it only as a keyboard shortcut; no command found.
- Hardware key remap (`51 20`) and hardware macro sequences: not in v1.2 (untested / no command found).

- **v1.3 = M4** built 2026-11-12 (after the review below): fixed key colours (painted on the preview or set from
  the macro editor), macro sets, the Apps & games page (lighting profile + macro set per foreground program),
  four new effects (gradient, aurora, fire, typing heatmap), "when OpenRGB isn't sending" option, preview shows the
  logo and indicator bars. Tested without the user: `tools/selftest.ps1` (bridge) and `tools/uitest.ps1` (app) pass.
  **Not yet seen by the user on the keyboard:** how the new effects look, painting by mouse, and a real game
  switching a rule (the PC was locked during the tests, so no program could come to the front; the log shows the
  rule engaging on the foreground event and ending when the program wasn't in front).

### M4 decisions (2026-11-12 — taken as recommended while the user was away; change them if the user disagrees)
- **Macros join per-app rules as macro sets**, not as part of a lighting profile: profiles stay lighting-only
  (M2 decision kept). An app rule = program file name -> lighting profile and/or macro set; either can be "keep normal".
  Rules overlay the normal settings while the program is in front; nothing is written back, so leaving restores everything.
- **Fixed key colours are one global set** (`[fixed]`), the same in every profile and program. They are the last
  layer: they beat effects, OpenRGB, ripples **and the battery gauge** (a fixed Esc hides the low-battery pulse).
  They can't show while the keyboard plays its own onboard lighting, and blackout (sleep/shutdown) still wins.
  The macro editor has the same option per key (user request).
- **Foreground detection:** `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` in the bridge, 300 ms debounce; plus one
  check per second *only while a rule is active* (closing a program doesn't always raise an event). Only names of
  programs that have a rule are kept; only rule switches are logged.
- **Effects:** gradient, aurora, fire, typing heatmap (heat lives in memory only while that effect is on). No audio
  visualizer (heavier; not requested).
- **OpenRGB mode while OpenRGB isn't sending:** new option, default unchanged ("keep the last colours").
- Dropped from M4: setting the low-battery warning level; keyboard reconnect after sleep without "wake the computer"
  (stays a future item).

- **v1.3 review (2026-11-12):** a full code review found one real mistake: v1.2 treated the battery
  indicator as "4 lights above the numpad" with guessed LED ids. The indicator is the logo + light bars at the
  top-left of the keyboard, and the guessed ids did nothing (the lights stayed on the onboard profile's colour).
  Now: the bars are rendered like keys (effects, ripples, OpenRGB grid row 0), sent to the likeliest LED ids, and the
  Battery page has a guided **Find the indicator lights** test that stores the real ids. The user confirmed the indicator
  now follows the lighting (numpad left, wired). New `docs/DEVELOPER-MAP.md` explains the code and the working rules for whoever continues.

- **v1.4 "Profiles, numpad & wheel" (2026-11-12/13, asked by the user before M5):** built and tested without the user
  (`selftest` 17/17, `uitest` 15/15):
  - **Profiles = the 6 onboard profiles.** Each has a name, the app lighting (Lighting page), a macro set and the
    lighting stored on the keyboard (Onboard page). The keyboard's active profile decides (app, tray and the
    keyboard's own key switch all of it); `[profiles] active` is the fallback. The old lighting profiles are now
    **looks** (load into a profile / save as look). App rules pick a profile.
  - **Numpad M1–M4 + wheel (up/down, no press):** learned once on the user's keyboard (one bit each in the numpad's
    key-state report) and built in, so other users need no setup; macros like any key. The "Learn the numpad keys"
    window stays for keyboards that send something else. Fn + 1…6 switch profiles 1–6 on the keyboard.
  - **Who runs the keyboard (like the onboard-memory switch of gaming mice):** `[keyboard] control = app | onboard`,
    switchable on Home, the Onboard page and the tray. *App*: Claymore II Control draws the lighting and switches the
    app's profile when it sees Fn + number (the keyboard ignores Fn + number in software mode). *Onboard*: the bridge
    stops drawing and hands the lighting back to the keyboard's stored profiles; Fn + number is the keyboard's own.
    Macros keep working in both modes (my choice — ask the user if that should change).
  - **Preview (2026-11-13):** M1–M4 and the wheel drawn above the numpad (no light, click = their macro); the
    four battery bars drawn as stacked slanted stripes like on the keyboard (Bar1 bottom … Bar4 top); clicking the
    logo or a bar opens the macro editor in a colour-only form (no macro rows) for that light.
  - **Fn+F12 (user's F12 is broken):** looked again — the keyboard answers "not supported" to ASUS's key-binding
    read, so no software way found. Tests 1–5 of the v1.4 check passed on the keyboard (user, 2026-11-13); dongle
    skipped for now.
  - **Numpad wheel modes (2026-11-13, user):** per profile `[wheel] mode` = volume (keyboard's own, default) |
    scroll | zoom | brightness (monitor under the mouse, DDC/CI — untested, the test PC can't check it) | macros
    (WheelUp/WheelDown). In every mode but volume the bridge holds back the keyboard's volume keys (they used to run
    together with the wheel macros) and lets volume keys through again when no wheel step was seen around them.
    Steps are read from the keyboard's consumer-control interface (every step; verified with the user: scroll and
    zoom work "flawlessly", volume stays put). Wheel = one item on the preview and in the macro editor.
  - **Macro editor:** a key without a setting shows "Default"; hovering a key on the preview shows its macro.
  - **Keyboard check** window (Macros + Onboard pages): Fn + 1…6 tiles, the profile the keyboard reports, M1–M4 /
    wheel tiles with their macro, optional raw codes; "Save the list" writes `keyboard-check.txt` only on request.
  - **Macro editor:** Record a key / combo (macros paused meanwhile, bridge `PAUSE`) + a list of every key name.
  - **Paint the logo and the battery-indicator bars** (`[fixed] Bar1..Bar4`).

### v1.4 profile decisions (2026-11-12, user)
- Versions (2026-11-13, user): this batch of pre-release fixes is **v1.4**; M5 "Release" becomes **v1.5**, later
  versions follow as 1.6, 1.7, ….
- One profile = both: the keyboard's 6 onboard slots are the profiles (lighting in the app + stored lighting + macro set).
- Macros run in the app only ("synced to the board" = the keyboard's active slot picks the macro set); storing macro
  sequences on the keyboard is not pursued.
- Learning the numpad keys may read the keyboard's event reports while the learn window is open (in memory only,
  never logged) — the one exception to "never read key-state reports".
- App rules pick just a profile (no separate macro-set override).
- Learned numpad-key codes become built-in defaults once confirmed, so other users need no setup.

- **v1.5 = M5 "Release"** (in progress 2026-11-13, not committed yet; installed on the test PC):
  - Version 1.5; MIT `LICENSE`; `build.ps1 -Release` = self-contained app (no .NET install, no admin) + release zip
    (`Install.cmd` / `Uninstall.cmd`, per-user, listed in Windows' Installed apps).
  - Layouts: only ANSI and ISO Claymore II models were found (US + Nordic confirmed; no JIS/KR/ABNT found — unverified).
    Macro editor shows the printed key ("Ş (Semicolon)"); Settings → Key labels picks the label language.
  - Wheel: sideways scroll, shortcut pairs (presets), next-mode key (M3) and hold key (M4) with their modes, on-screen
    note; both keys movable on Profiles → Wheel. **User confirmed the wheel works** (2026-11-13).
  - Pages: 6 (Home, Profiles [Lighting | Ripples | Stored on keyboard | Wheel], Keys & macros, Apps & games,
    Keyboard [Battery | Power | Layout & checks], Settings). `uitest` 22/22, `selftest` 20/20 after the merge below
    (the heatmap motion check failed whenever someone typed during the test: now it only checks that it lights).
  - Still open in M5: UI decision (below), README + screenshots (`tools/screenshots.ps1`), keyboard tests.

### v1.5 decisions (2026-11-13, user)
- MIT licence; repo stays private; self-contained app; release zip with a double-click installer; Claude takes the
  README screenshots. Every Claymore II layout + a per-program wheel joined v1.5 (release waits for them).
- App rules keep switching between the 6 profiles; the wheel belongs to the profile (no separate per-rule wheel).
- M3 = next wheel mode, M4 = hold for the second mode by default, both changeable. No "standard dial" (Surface Dial)
  emulation: it needs a driver = admin.
- 6 pages with tabs inside; preview on Home, Lighting (and Ripples) and Keys & macros.

### Review by Fable + fork by Kaan88 (2026-11-13) — input for the next steps
Source: review page https://claude.ai/artifact/VhyQChKCtVshznvXkuLgkN (written against v1.4, re-checked on the 1.5
working copy). Fixes are in the fork **`Kaan88/ClaymoreControl`**: branch `claude/review-fixes` (code) and
`claude/ui-refresh` (UI on top). Builds of both: `ClaymoreControl-1.5-fixes-win-x64.zip`,
`ClaymoreControl-1.5-fixes-ui-win-x64.zip` (+ unpacked `Desktop\ClaymoreControl-1.5-fixes-ui`). They compile, and a new
device-free `--selfcheck` says every effect renders the same — **but neither branch has been run on Windows or on the
keyboard yet.**
**Merged (user decision, 2026-11-13):** `main` was fast-forwarded to `claude/ui-refresh` (87647b0, which contains
`claude/review-fixes`); the fork's base commit was exactly the v1.5 working copy, so nothing conflicted. Not pushed.
On Windows: `build.ps1` + `--selfcheck` OK, installed, `selftest` 20/20, `uitest` 22/22 (two test checks fixed:
the M1 check expected a value box for a "Default" key; the heatmap check above). **Still to check on the keyboard:**
ripples start at once and don't lag; effects freeze while the PC is locked / screen off and come back; sleep, shutdown
and a cancelled shutdown (keyboard must not stay black); OpenRGB sync smooth; the new preview look (dark keycaps,
macro dots, profiles in the header); typing never stalls.

**Bugs (status in the fork):**
| Sev | Bug | Fork |
|---|---|---|
| High | Blocking keyboard writes (blackout on sleep/shutdown) run on the thread of the global key hook → typing can stall, Windows may drop the hook | Done (hook on its own thread, worker sends the black frame) |
| High | A cancelled shutdown (`WM_QUERYENDSESSION`) leaves the keyboard black | Done (black only when the session really ends) |
| High | A new OS thread per frame for the write timeout (30/s while animating) | Done (one I/O thread) |
| High | A key press can't wake the render loop → ripples up to 250 ms late, 4 idle wake-ups/s | Done (~1 idle wake-up/s) |
| High | Animation never pauses (also when locked / screen off) | Done: new `[power] pause_locked` (default on, check box on Power) |
| High | Tray keeps a whole WPF process alive; "18 MB" is only the trimmed working set | Open (proposal: bridge owns the tray, app exits) |
| Medium | `specialDown` / `fnDown` changed from several reader threads without a lock | Done |
| Medium | Frames can interleave with other commands (lock per packet, not per frame; sync while rendering) | Partly (frame written as one unit; rendering not paused during onboard sync) |
| Medium | Main loop sleeps 1–3 s while reconnecting (control port unreachable, OpenRGB packets pile up) | Open (needs keyboard test) |
| Medium | Garbage per frame; string compares per key per frame | Done / Partly |
| Medium | OpenRGB sync has no rate limit and can lag | Partly (drain to newest, skip identical frames; no fps cap) |
| Medium | Settings polled every second | Done (folder watcher + 10 s safety check) |
| Medium | Same frame re-sent every second; full 8-packet frames | Open / Partly — needs keyboard test (keep-alive? partial frames?) |
| Medium | Installer doesn't check for the .NET 10 Desktop Runtime (everyday build) | Done (warning + download link) |
| Medium | 19 empty `catch` blocks hide failures | Open |
| Medium | Tests need the installed app + keyboard | Done (`ClaymoreIIBridge.exe --selfcheck`, run by `build.ps1`) |
| Low | Log deleted whole at 1 MB | Partly (kept as `.old`) |
| Low | Control port (UDP) open to other local users; key hook installed even when unused; status query every 3 s; frame pacing drifts; preview frames as hex text; work inside the hook | Open (hook work: Done) |
| Low | Personal details (user path, PC hardware) in `CLAUDE.md` / `docs/DEVELOPER-MAP.md` | Partly (path removed; hardware list is the user's call) |
| Low | One 1,961-line C# 5 class; version number in four places; 1,100-line code-behind wired by tag strings | Open |
Also fixed in the fork: with ripples off every key press still sent frames for ~1 s; a key press during a frame send
lost its ripple.

**UI (from the review's mockups; `claude/ui-refresh` has part of it):**
- Done there: dark keycaps with the light as an under-glow (legends stay readable), label-left rows on Lighting /
  Ripples, macro editor directly under the preview, shorter text.
- Proposed, not built: a dot on keys with a macro; Keys & macros dims the lighting and marks assigned keys; profiles
  in the page header; icon navigation; Ripples folded into Lighting and Battery + Power as "Device"; one combined
  "who runs the keyboard / controlled by" switch; a layers card (effect → ripples → gauge → fixed keys); editor
  beside the keyboard (needs a wider window); one reusable setting-row style instead of 28 cards / 43 hint paragraphs.
- Tray menu hosted by the bridge (profiles, lighting, ripples, pause, battery, open, exit) so the WPF app can exit.
- The reviewer's view on the open UI question: **don't move to WinUI 3** (full rewrite, not lighter); fix the layout
  in WPF. Other optional ideas: build the bridge with the .NET SDK (still .NET Framework 4.8, modern C#); hand simple
  effects to the keyboard's own memory when nothing is layered on top (unverified); named pipe instead of UDP.

### v1.5 plan (user decision, 2026-11-13)
Order: **(1) the review's UI + every known bug fixed**, then (2) installer research → (3) publishing research →
(4) README rewrite + screenshots → (5) release. Nothing else joins v1.5.
1. **UI = the review's direction** (review page above, its mockups), merged with the user's page wishes:
   - inner tabs at the top of the page; the keyboard map always visible on Profiles and Keys & macros (stays put
     while switching tabs);
   - Ripples folded into Lighting, with a clear "saved in profile n" (ripples stay per profile);
   - Battery + Power (+ layout & checks) become one page with a fitting name (review: "Device"); the battery
     indicator also shows on Profiles; one-off tools (learn numpad keys, keyboard check) behind an overflow button;
   - one source switch ("who runs the keyboard": Claymore II Control / OpenRGB / stored on keyboard) instead of two;
   - a Layers card (effect → ripples → battery gauge → fixed keys); clicking a key on the map picks it (no Key
     drop-down needed).
   Each item is shown to the user before it is built; details may change.
   Bugs: the user-found ones below (M-key default, macro type switch — both built) plus anything found on the way.
2. **Installer:** research per-user, no-admin options (Inno Setup .exe, WiX .msi, MSIX, signing / SmartScreen),
   then the user picks; the release zip with Install.cmd stays as the portable option.
3. **Review leftovers → v1.6:** tray menu hosted by the bridge, logging in the 19 empty catches, reconnect sleep,
   keyboard tests for the 1 s keep-alive / partial frames / 3 s status query.

   **Mockups:** clickable prototype (phone-friendly) + layouts + themes + "lessons from users" on
   https://claude.ai/artifact/TTMkAVqALE7siQEEcyQw5u (private). Mockup only — no code for these yet.
   **User decisions from the prototype (2026-11-13):**
   - Profile 6 is called **Default** (the keyboard's own name for it).
   - **Game profiles:** an app rule either uses one of the 6 profiles or gets its **own profile** — app only (not on
     the keyboard), created as a copy of a profile, then edited (lighting, macros, wheel); active while the game is in front.
   - **Lock-key lights** (Num / Caps / Scroll in a colour while on): **per profile**, saved with the profile; beats
     every other layer. On the Lighting tab.
   - **Battery indicator lights** setting also on the Lighting tab (stays on Device › Battery too).
   - **Key groups** (WASD, arrows, F keys, number row, numpad, Ins/Home block, Win keys, M keys + custom): used to
     give fixed colours, to select keys quickly, and to turn a whole group off. No per-group effects for now.
   - **Backup / restore** in Settings: one file with everything; Restore shows check boxes of what to restore and
     backs up the current state first.
   - Themes: the presets stay, plus a **Windows** theme (Windows dark/light + accent) and "Windows accent" as an
     accent choice. Keyboard looks stay, plus a **realistic** look (drawn by us — no ASUS product photos, they're
     copyrighted).
   - The status card (connection + battery) must stay visible on every page.
   **Second round (2026-11-13) — clearer page split** (prototype updated; the user still has to approve it):
   - **Lighting** page = how it looks: **saved looks** (effect, speed, brightness, ripples on/off + colour; New,
     Duplicate, "used by" list), **Fixed keys** (tap keys or a group; global, the same in every look — planned, ask
     the user if unsure), **Battery lights**. Ripples now live inside a look (so still per profile via its look).
   - **Profiles** only *pick*: a look, a macro set, a wheel mode, lock-key lights on/off. Stored-on-keyboard tab
     writes each slot's look (built-in effects only). Game profiles pick the same things.
   - **Keys & macros** = only what keys do: Keys, Groups (select / turn a group off / save a group), Macro sets, Wheel.
   - **Battery lights colours per level**, defaults: 4 bars and 3 bars green, 2 bars yellow, 1 bar red; changeable.
     The keyboard has **4 bars stacked on top of each other** next to the logo (user, 2026-11-13).
     **Unverified:** the exact % per bar (planned 25 % steps), which bar goes out first, and whether the keyboard
     lets us recolour its own battery display — if not, the app draws the bars itself. Keyboard test queued.
   - Keyboard map: ROG eye logo light (drawn like the real one, user's wish) + the 4 stacked bars at the top left,
     numpad wheel drawn as a knurled roller with end caps; key labels use **Oxanium** (Google Fonts, OFL — the
     closest free match to the keycap font; the real font is ASUS's own). Logo use is fine for the private build;
     check ASUS trademark rules before a public release.
   - **Editable Home:** cards (active profile, health, quick switches, battery, current look, lighting source,
     keyboard map) with sizes S / M / L, move, remove, add from a list, reset; the Quick switches card lets the
     user pick its switches (ripples, **lock-key lights**, macros, pause lighting, OpenRGB sync, battery indicator).
     Layout saved on this PC and in the backup.

### v1.6 (planned)
Lock-key lights, keyboard look (view styles, maybe a 3D view of the real device), app theme, key groups, the review
leftovers above.

**v1.6 decisions (user, 2026-11-13, building the approved mockup):**
- Build order: (1) app shell (side/top nav, 7 pages, status card on every page, themes + accent) → (2) keyboard map
  → (3) Lighting (looks, source switch, fixed keys, battery lights) → (4) Profiles + Stored on keyboard + game
  profiles → (5) Keys & macros → (6) Apps & games + Device → (7) editable Home cards → (8) Settings + backup/restore
  → (9) bridge: lock-key lights + battery colours per level. Each step: build, selftest + uitest, show the user.
- New main window, **one UserControl per page**; existing logic is moved over page by page.
- **A profile names its look** (`Slots\<n>.ini` stores the look's name, the bridge reads that look's file). Editing a
  look changes every profile using it, game profiles too. Existing slots become looks once on first start.
- **Fixed keys are part of the look** (not global): each look has its own fixed key colours. Lock-key lights still
  beat them while on.
- **Settings split (user, 2026-11-13):** LOOK = every lighting setting: effect, colours, speed, brightness,
  ripples, fixed keys, lock-key lights (on/off + colour; a new look starts **on, white**), OpenRGB sync vs own
  effect. PROFILE = name, which look, macro set, wheel mode (game profiles the same). PC-WIDE = keyboard-memory
  mode, numpad side, ISO/ANSI, power/sleep, indicator LED ids.
- **Battery lights** (gauge F1–F10 / Esc, logo + 4 bars, colour per level) = **PC-wide, and a look can tick "Own
  battery lights"** to override them (off by default).
- **Profile 6's default name is "Default"** (only its starting name, like "Profile 1"–"Profile 5" for the others;
  it is an ordinary profile and can be renamed). Wherever the app shows an unnamed profile 6 (or one still called
  "Profile 6"), it shows "Default" (user, 2026-11-13). Reason: the keyboard's own legend for slot 6 reads
  **"Default", not "6"** — so the app never labels slot 6 as "6": slot tags are 1–5 and "Default" (e.g. "2 · Work",
  "Default · Movie"; just "Default" while its name is still Default).
- Fresh-install defaults: theme **Windows** (dark/light + Windows accent), page list **side**, key style **3D** (v1.15; was Glow).
- Sync to keyboard with a look the keyboard can't store (Aurora, Fire, ripples, …): the slot gets the **closest
  built-in effect + colours**, and Stored on keyboard says so ("stored as Wave — Aurora isn't possible on the keyboard").
- First v1.6 start: each profile's current lighting becomes a look named **"<profile name> look"**; profiles with
  identical lighting share one look.
- Keyboard map logo (v1.17: own design `Services/MapLogo.cs`, or the user's `logo.svg`; the ASUS svg left the repo), split into **left / right halves** = LogoLeft / LogoRight,
  each clickable and coloured by its own LED. Which LED lights which part on the keyboard is **unverified** (test queued).
- Wheel drawing stays; to show it is clickable: **hover glow + hand cursor** and a **mode badge** (current wheel mode
  with an up/down icon).

**v1.6 status (2026-11-13, branch `v1.6`, built while the user was away; see DEVELOPER-MAP 5e/5f):** done: shell +
themes, keyboard map (5 key styles, ROG logo halves, clickable wheel, light-grey map in light themes), looks (all
lighting incl. fixed keys + lock-key lights, own battery lights, migration), battery bars per level, Profiles › look
picker, Settings › backup/restore. Deferred: Keys › Groups, game profiles, Home cards, per-part backup, sync-closest note.
Light/dark accent for the "lighting" accent option still falls back to the theme accent (v1.9: the option was removed, user).
**Keyboard tests queued (unverified):** which logo half is LogoLeft/LogoRight; battery bars per level (75/50/25 %
steps, bar 1 = bottom, does the keyboard draw its own bars over "levels"?); lock-key lights follow Caps/Num/Scroll
reliably (also after sleep and with the dongle); look switch on Fn + 1…5 / Default shows the right look.

### v1.7 — real-life test fixes (started 2026-11-13)
- `main` on GitHub fast-forwarded to v1.6 (8fc8f48) so the repo's front page shows v1.6 (user, 2026-11-13).
- **Release goal (user, 2026-11-13):** v1.7 ships with a real installer (.exe or .msi, per-user, no admin) **and** a
  standalone (portable) zip. **Done (2026-11-13).** Decisions (user): **Inno Setup 6.7 wizard .exe**
  (`install/ClaymoreIIControl.iss`, built by `build.ps1 -Release`); **.NET bundled** (self-contained, nothing else
  to install, no admin); first page **"for me only"** (default, `%LOCALAPPDATA%\Programs\ClaymoreIIControl`, no
  admin) or **"for all users"** (Program Files, UAC once); folder changeable; pages: Start with Windows (right after
  sign-in / 30 s / off — skipped on updates, the choice is kept), desktop shortcut; no separate OpenRGB page (user:
  removed, a short note on the finish page instead, says whether OpenRGB was found); finish page: open the app, **"Go to the OpenRGB download page"** (openrgb.org/releases.html,
  wording says whether OpenRGB is installed) and **"Visit the Claymore II Control page on GitHub"** — both always
  shown, **unticked by default** (user) — and the keyboard-wake tip. Dark mode needs its own image directives
  (`Wizard*ImageFileDynamicDark`), else Inno's default box picture shows (found by the user). Uninstall asks "Also delete your settings…?"
  (default No). **Portable zip:** a `Portable.txt` next to the exe keeps everything in `.\Data`; the app starts the
  bridge itself. Checked on the user's PC (silent): upgrade over the script install (task + settings kept, old
  Installed-apps entry replaced), uninstall (task / files / shortcut gone, settings kept), fresh install, portable
  run. **Wizard look and the interactive pages: user to check.**
- **Name (user, 2026-11-13): "Claymore II Control"**, everywhere. GitHub repo renamed to
  `TheGed/Claymore-II-Control` (old URL redirects). **Renamed everywhere (2026-11-13):** `ClaymoreIIControl.exe`,
  `ClaymoreIIBridge.exe` / `.ini` / `.log`, namespace + folder `app/ClaymoreIIControl`, `bridge/ClaymoreIIBridge.cs`,
  `%LOCALAPPDATA%\ClaymoreIIControl` (settings), `%LOCALAPPDATA%\Programs\ClaymoreIIControl`, sign-in task
  "Claymore II Control". Upgrade from v1.6 confirmed on the user's PC: settings copied over on first start (old folder
  kept with MOVED.txt), old task / program folder / shortcut / Installed-apps entry removed by the installer.
  Old backups (`ClaymoreBridge.ini` inside) still restore. Also checked: release zip `ClaymoreIIControl-1.6-win-x64.zip`
  (names inside), uninstall (removes program / task / shortcut / ARP entry, keeps settings), install from the zip.
  README screenshots retaken from the v1.6 pages. The local repo folder is still `Desktop\ClaymoreControl`.
- Kaan88 on GitHub's Contributors list: dropped (user, 2026-11-13). The README credits them.
- Keyboard test results (wired, 2026-11-13):
  - **ROG logo — confirmed:** LogoLeft lights the left half, LogoRight the right half; the colour picker changes the
    logo live on the keyboard. "Follow lighting" gives both halves back to the effect; the popup reads well in light
    and dark themes.
  - **Battery bars — confirmed:** Bar1 is the bottom bar, Bar4 the top (fixed colours on Bar1 / Bar4). "Battery level
    in my colours" (indicator mode 0) at 100 % while charging: all 4 bars steady in our colour, the keyboard draws
    nothing over them. **Still unverified:** 3 / 2 / 1 bars at lower charge, and whether the keyboard's own low-battery
    warning shows over our bars (needs a real battery drain; the 75/50/25 % steps are our own choice, not the keyboard's).
  - **Lock-key lights — confirmed (wired):** Caps / Num / Scroll Lock light white while on and go back when off, with
    no noticeable delay. Fn layers don't disturb them. After sleep + wake, Caps stays lit and still follows the key
    (bridge log: keyboard reopened 3 s after resume). OpenRGB's window seemed to crash over that sleep (no Windows
    error logged; OpenRGB was running again afterwards) — not caused by us (we don't touch OpenRGB), noted only.
  - **Looks per profile — confirmed:** Fn + 1…5 / Default switch the profile and each shows its own look; the
    app's header follows. Two profiles sharing a look both change when it is edited; fixed keys stay with their look;
    Delete is blocked while a profile uses the look.
  - **Bug (user) — fixed:** Paint / Eraser stayed on after leaving Lighting › Fixed keys, so clicks on the map kept
    painting on other tabs. Now both switch off on any other tab or page (uitest `eraser off after a tab switch`).
  - **Bug (user) — fixed:** confirmation pop-ups (e.g. "Clear all") were the old Windows message box. All 9 now use
    the app's own themed dialog (`Dialog.cs`) with buttons that say what they do. Both checked by the user.
  - **Wish (user):** on Lighting, clicking a key on the map must not jump to Keys & macros; it should let you colour
    the key right there. Design together with key groups — suggestions given 2026-11-13, user to choose.
    User (2026-11-13): on Home / Profiles a key click asks in a popup (colour or macro); **every popup looks like the
    ROG logo popup**. Mockups shown: Lighting key popup (swatches, group chips, Follow lighting, "Macro for this key"),
    group / multi-key popup, Home/Profiles "what do you want to change?" popup. **Built as shown (2026-11-13)**, plus
    key groups (built-in + "Save as group…") and the same card look for every dialog and the colour picker. Waiting
    for the user's check. User: Home/Profiles choice popup, M keys and the new dialog look — OK.
  - **Wish (user, 2026-11-13):** Settings › Appearance shows how each keyboard look looks. After several mockups:
    **Window skin** tiles (themes), then **Keyboard skin**: a row of skin names (Glow / Real / Fill / Outline /
    Minimal) over the app's real map, moved into the card on Settings (live lighting, not clickable there, a Live badge and a link to Lighting); clicking a name switches the skin
    everywhere. The Keyboard look dropdown is removed. Tried and dropped: screenshots (layouts/languages differ) and
    five live tiles with a zoom (laggy, lighting sometimes missing), one copy of the map (not live on Settings). **Built (2026-11-13)**, installed, waiting for
    the user's check. Also fixed: the Pills tab style turned page text black.
  - **Bug (found by the user's popup test) — fixed:** colours picked in the key popup were saved but the keyboard
    didn't change. Cause in the bridge: when a profile's look file was missing for a moment (here: uitest restoring
    the settings), the bridge fell back to the profile's old lighting and dropped the look from its change check, so
    every later edit of that look was ignored until another settings file changed. A real user hits this after
    Restore from backup. Now a missing look stays watched and is used again as soon as it is back (selftest
    `look back after going missing`).
  - **Queued for when the new battery arrives (user ordered one):** everything on the 2.4 GHz dongle (0B05:196B) —
    lock-key lights, M keys, wheel, battery bars — plus the 3 / 2 / 1 battery bar levels.

### v1.8 — map markers and UI polish (started 2026-11-13)
Goals (user, 2026-11-13). Mockups first; the user picks every design.
1. **Main: better markers on the keyboard map** for keys with a **fixed colour** (today a gold border,
   `ResetKeyBorders`) and keys with a **macro or remap** (today a small white dot, `_keyDots` / `UpdateKeyTips`).
   They must read well in all five key skins (Glow / Real / Fill / Outline / Minimal) and in every theme (light and
   dark). Known problems today: the gold border clashes with the Outline skin's coloured outline and with yellow light
   in Fill; the white dot disappears on white light in Fill and looks like Minimal's light dot; M1–M4 never show a dot.
2. **Other UI optimizations** so the app looks good — proposed by Claude, mockups, the user picks.
3. **Some deferred roadmap goals** — the user picks which. Candidates: Keys › Groups tab (key groups exist since
   v1.7), game profiles, editable Home cards, per-part backup / restore, "sync a look the keyboard can't store →
   closest built-in + note", the "lighting" accent colour option (still falls back to the theme accent), remove or
   reuse the unused `DrawMap(…, live:false)`, a GitHub Release with the v1.7 installer + portable zip (publishing:
   ask first). Waiting for hardware: dongle tests, battery bars at 3/2/1, charge-limit research (new battery).

**Markers — decided (user, 2026-11-14) and built:** after two mockups (today / badges / corner + tab / colour pin /
notches, then badge colour schemes) the user picked **badges with scheme 3 "key colour + neutral M"**: a **lock
badge** filled with the key's fixed colour (lock glyph black or white for contrast) and a neutral **"M" badge** (map
ink colour) for a macro or remap — "M" because it reads as macro everywhere. Lock icon = the mockup default. First
built overlapping the key corners; the user saw badges of neighbouring keys overlap (Home's lock on End's M), so
(user) they now sit **inside the key, across from each other on the bottom edge: lock bottom-left, M bottom-right**
(top-right hid narrow labels like "PgUp"); the Glow strip runs between them and the Minimal dot hides under a lock
badge (the badge shows the colour). M1–M4 get the M badge; logo and battery bars get none. Gold border and white dot
removed. **User to check on the keyboard PC:** badges in their own Minimal skin.

**UI fixes — decided (user, 2026-11-14, mockup with two options each) and built:**
- **1B Keys › Groups tab:** every group as a chip (+ "New group"); the pick gets the accent outline on the map; map
  clicks add / take away keys; Colour these keys… / Follow lighting (active profile's look) / Save as group… /
  Save to "<group>" / Rename… / Delete (own groups). Replaces the stale "comes in step 5" text.
- **2B Device › Overview:** Battery and Power tabs merged (two columns); "On the keyboard" shows the ROG logo + 4 bars
  **drawn as on the keyboard / the map, with live colours** (user), plus what the keys show and a link to Lighting ›
  Battery lights. The status card opens Overview.
- **3A Apps & games empty state:** an invitation (gamepad icon, "Switch profiles by game", what a rule does) instead
  of the hint and an empty grey list, until the first rule exists.
- **4A Fill skin:** labels always white (with the dark shadow), in light themes too.
- **Window size (user):** opens at 1360 x 880 and can't shrink below 1300 x 640 — 1300 is the narrowest width where
  no text wraps on any page / tab (measured with the new `--fitcheck`; first wrap at ~1281). Five long hints were
  shortened so they fit. Smaller screens: clamped to the work area.

**v1.8 released 2026-11-14** (installer + portable zip, tag `v1.8`). selftest 22/22, uitest 26/26.
Not picked in v1.8 (carry over): game profiles, editable Home cards, per-part backup, sync-closest note, "lighting"
accent option, GitHub Release with the files (publishing: ask first).

### v1.9 (started 2026-11-14)
Goals (user, 2026-11-14). Mockups first for any UI work.
- **App:** game profiles; editable Home cards; per-part backup / restore; syncing a look the keyboard can't store →
  closest built-in effect + a note; ~~the "lighting" accent colour option~~ **removed instead (user, 2026-11-15)**; remove the unused `DrawMap(…, live:false)`.
- **Bridge (review leftovers):** log the empty `catch` blocks; no 1–3 s sleep while reconnecting (needs a keyboard
  test); lighter bridge (control port, key hook only when needed, fewer status queries, smaller frames — the
  frame parts need keyboard tests).
- **Remove the finder tools (user):** all lights and keys are found, so the indicator-light finder and the numpad-key
  learner are no longer needed — **taken out of the UI only; the bridge keeps its `IND` / `LEARN` commands** (user).
  The bridge's key hook stays (ripples + macros need it).
- **Order (user):** bridge cleanup first, then the UI work (mockups), then README / research / release.
- **Numpad positions + no numpad (user, 2026-11-14: focus on this):** tested with the user on the keyboard (wired):
  status/event byte 0x00 = left, 0x01 = right, **0xFF = removed**; lights OK in all three. The bridge used to treat
  "removed" as right; now it reports `none`. App (mockup, user picked option C): the map shows the main keys only,
  centred, with a "No numpad" chip; Home says "Not attached". **Checked live by the user.** Still to test: the same
  with the dongle.

**Built so far (2026-11-14):** empty catches logged / explained; no sleep while reconnecting; control port only for
this Windows user (`control.key`, user asked for it); finder + learner gone from the UI; indicator bars default to the
found ids 22, 30, 38, 46; numpad left / right / none. Key hook left as it is (already idle when ripples + macros are
off). Status query stays every 3 s (whether the keyboard sends an event for Fn + number is unverified).
**UI picks built (2026-11-15, user picked "1A 2A 3B 4A" from the mockups; all checked by `tools/uitest.ps1`):**
- **1A game profiles:** an app rule can pick "Own profile for this program" — on first save it copies the current
  profile into `Games\<exe>.ini` with its own look ("<Exe> look"); look, macro set and wheel mode are edited right in
  the rule. App only: the keyboard's stored slot stays as it is. Removing the rule deletes the game file, the look stays.
- **2A editable Home:** "Edit Home" → each card gets S / M / L, move up / down, remove; "+ Add card", "Reset", and the
  quick switches card lets the user choose which switches it shows (ripples, lock keys, macros, OpenRGB, battery bars).
- **3B backup / restore:** backup is always everything (now incl. `Games`); restore asks which parts to take.
- **4A sync note:** Profiles › Stored on the keyboard › "Closest to its look" picks the nearest effect the keyboard can
  store and keeps a note on the slot ("Stored as Static: Gradient isn't possible on the keyboard."). On the keyboard
  itself this is **unverified** until the user syncs one.
- `DrawMap(…, live:false)` removed. Bridge reloads a file when its time **or size** changes (a file read mid-write
  could keep the old stamp).
- **Released as v1.9 (2026-11-15).** Not done in v1.9 (moved on): README comparison table (needs the user),
  publishing + wake research, dongle tests.

- **README:** a comparison table "Claymore II Control vs Armoury Crate" (ticks / crosses + a short explanation); ask
  the user where Armoury Crate's abilities are unsure — the user knows them.
- **Research:** publishing (trademarks, licences, warranty wording, key-hook privacy; repo stays private); keyboard
  reconnect after sleep without "Allow this device to wake the computer" (no admin).
- **Release:** GitHub Release v1.8 with the installer + portable zip — **done 2026-11-14** (user asked).
- **Not wanted (user):** tray menu in the bridge — the app uses ~9.5 MB in the background, the bridge ~11 MB, the open
  app up to ~65 MB; that's fine.
- **Later (after v1.9):** firmware updates from the app — ASUS posts separate firmware installers for this keyboard
  on its forums; check for an update and run the installer. Firmware is only installed when the user decides.

Keyboard checks still queued (user at the keyboard): badges in the user's Minimal skin, Groups tab + Device
overview on the user's PC; dongle (lock-key lights, M keys, wheel, battery bars); battery bars at 3/2/1 and
charge-limit research (new battery); M1/M2 "Nothing" and "Keyboard's own"; Fn-row media keys; migration check;
fresh-install wizard pages.

### v1.9.1 (started 2026-11-15)
- **Save logs for a bug report (user):** one button that saves a zip with the app's and the bridge's logs for a GitHub
  issue — **never any key press**. Found: `ClaymoreIIBridge.log` (+ `.log.old`); `keyboard-check.txt` and the old
  `ClaymoreKeys.log` hold pressed keys → never included; the app itself keeps no log yet. Bridge lines that tell a
  key was pressed ("Fn + n: profile -> n") are reworded; the user folder becomes `%USERPROFILE%`. Header: app +
  bridge version, Windows version, wired/dongle, numpad side, control mode. Mockup + questions to the user first.
  **User picked (2026-11-15):** button in Settings › More; program names hidden (app1.exe…); settings included
  without `[keys]` / `[special]` / `[macros]`; a new small app log (crashes, bridge/OpenRGB connection changes).
  **Built:** see DEVELOPER-MAP 5l; README "Reporting a problem". Bridge STATUS now says `usb=wired|dongle`
  (dongle: **unverified**, from the product id 196B). selftest 24/24, uitest 38/0, fitcheck 1300 extra 0.

### v1.9.2 (planned 2026-11-18, user) — log export + battery voltage / level fix
v1.9.1 was never released: its log export (built, tested, not committed) ships in v1.9.2.
- **New battery test (2026-11-18):** the user fitted a replacement battery made in 2023 (old stock, the only one
  available). The keyboard reports **100 %** on the cable *and* on the dongle, which is wrong. Raw `12 01` reply:
  `00 12 01 00 00 00 64 02 01 01 19 64 48 0F` — [6] = 100 %, [9] = charging, [10] = low level 25 %, **[11] = 0x64
  (unknown)**, **[12..13] little-endian = 3912 → battery voltage in mV (unverified, but it fits: 3.89–3.95 V while
  charging, dropped to 3.66–3.80 V the moment the cable was unplugged).** A full Li-ion cell is ~4.2 V.
- **Battery fix (to build, mockup first):** read the voltage in the bridge (STATUS `mv=`), show it in the app and
  estimate the real level from it (Li-ion curve, resting vs charging) next to / instead of the keyboard's number;
  ask the user how to show it. Verify first: voltage climbs to ~4.15–4.2 V when full and falls slowly on battery.
- **Dongle detection verified (2026-11-18):** `usb=dongle` from `pid_196b`. On the dongle the numpad byte bounced
  00 ↔ FF (left / none) — look at it.
- Logging: `tools/battery-log.ps1` (+ research `Probe.exe`) writes `battery-log.csv` in the data folder every minute.
- **Done so far (2026-11-18, not committed):** versions 1.9.2; bridge STATUS `mv=` ([12..13] LE, -1 when outside
  2.5–4.5 V; the logger now reads it from STATUS, so it also works on the dongle). After ~2 h on the cable it read
  **4204 mV** (fits a full Li-ion cell; mV meaning still unverified until the resting voltage is seen on the dongle).
  [11] has always equalled [6]. Battery card UI: mockup A (keyboard % big, voltage + estimate below) or B (estimate
  big) shown; **user picked A (2026-11-18), built:** Device › Overview battery card = keyboard % big, then
  "Charging / Not charging / On battery · USB cable / 2.4 GHz dongle", "Voltage x.xx V · estimated about n %" (no
  estimate while charging) + "Estimate from the voltage (unverified)". Home battery card has the same short lines;
  Home status "Keyboard" = Cable / "Both · using cable" / Dongle; sidebar "bridge 1.9.2 · using cable"; Device
  "cable and dongle both plugged in, using the USB cable" when both are plugged in (user asked to show that too; STATUS `dongle=1`).
- **Overcharge (user, 2026-11-18):** the first battery swelled after months always on the cable. No charge-control
  command is known (docs/protocol.md "Not found": Fn+F12 fast charging / USB passthrough has no HID command). Seen:
  **4.25 V while still flagged charging after ~3 h on the cable** (normal Li-ion end is 4.20 V ±1 %; reading accuracy
  unknown). Logger records `mv` every minute — watch whether the charging flag ever drops and what the voltage does.
  **Built (user: "add both", 2026-11-18):** Settings › Battery care — notifications "Keyboard charged" (charging and
  >= 4.15 V, or on the cable and not charging), "battery low" (<= 20 % by voltage on battery), "charging voltage is
  high" (>= 4.26 V for 5 min while charging); each switchable; tray icon badge (green bolt charging, green tick
  charged, red "!" low, amber "!" high voltage) + tooltip with the level. Needs the app in the tray.
  **Seen 05:28–05:47: 4.29–4.33 V while still flagged charging after ~3 h** → told the user to unplug. To verify the
  reading: the resting voltage right after unplugging (a cell really charged past 4.2 V stays above 4.2 V).
- **Wording pass (user: "rethink wordings, use keyboard-software terms, decide yourself", 2026-11-18):** sonnet audit
  (notes folder `wording-audit.md`) applied: "Look" → "Preset" everywhere in the UI (code/ini keys unchanged), "Fixed
  keys" → "Per-key colours", "Stored on keyboard" → "Onboard memory", mode "Claymore II Control" → "App control",
  "Bridge" → "Service" for users, connection = Wired / Wireless / "Wired (both plugged in)", Home "Keyboard
  connection", Device "Turn lights off", "Sleep timer", "Battery display", Settings "Window theme" / "Keyboard style",
  no "Claude" in the Keyboard check window. "Keys & macros" kept.
- **UX review (notes folder `ux-review.md`, 15 items):** done now: Settings "Live" pill no longer covers "No numpad"
  (moved into the caption), Device battery bar has a track and turns amber <= 40 %, red <= 20 %. Bigger items (map
  height per page, Keys "click a key first" flow, Apps rule list, profile cards, Settings order, one profile picker)
  wait for mockups.
- **New keyboard styles "3D" and "3D soft"** (research: `claymore-looks.md`, brushed-aluminium plate, matte black
  caps): plate per module with a lit bevel and brushed streaks, drop shadow, side walls + inset top face, legend lit
  in the key colour over a faint grey copy (readable when dark); "3D" glows around the cap, "3D soft" only leaks
  light under it. Legend font/position on the real caps is unconfirmed.
- **Cable wins over the dongle (user, 2026-11-18):** the dongle stays plugged in; the cable is plugged in for charging
  or by choice. The bridge used to open both devices (status replies from both readers) and kept the dongle after the
  cable came in → numpad 00/FF bounce (the dongle answering, numpad really unplugged) and onboard memory broken.
  Now `OpenKeyboard` opens only 0B05:1934 when it is present, else 0B05:196B, and every 3 s on the dongle it checks for
  the cable and moves over. **User to verify:** onboard memory (Profiles › Stored on keyboard, Sync, Fn + n) with both
  plugged in; unplug the cable → the bridge goes to the dongle; plug it back → back to the cable.
- **Home quick switches:** they set `Style = TryFindResource("ToggleSwitchLike")` (a style that doesn't exist → null →
  the old Windows checkboxes); now the Fluent default. Card title no longer sits 18 px low. Home onboard hint shortened
  (fitcheck with the user's card sizes).
- **Logo + battery bars like the real keyboard (user photo, 2026-11-18):** in every style the ROG logo starts half-way
  over Esc and the four bars are long flat parallelograms slanted ~45°, one stack from above F1 to above F2's right
  edge, with a margin above and below (they touched the top of the 3D plate).
- **Resting voltage seen (2026-11-18 10:05, user unplugged):** 4.11–4.15 V on the dongle, keyboard 95–97 % → the
  charge ended normally; the 4.29–4.33 V seen while charging was most likely the charge current lifting the reading.
  From ~07:00 the voltage had already fallen to 4.10–4.17 V while still flagged charging. mV meaning still not
  checked with a meter. **Battery-life test running (user):** brightness unchanged on purpose; the logger keeps
  recording until the battery is low → hours per charge. The keyboard's % should settle after 1–2 full cycles.
- **UX mockups (user: "build all five", 2026-11-18):** (1) Home: map 220 px tall (Lighting 240, its Per-key colours
  tab 300, Keys 260, Profiles none), the header row is labelled "Active profile" and is the only profile picker
  (Home's second row of 1–6 buttons removed; Home card has "All profiles" + "Keyboard check…"); the header row is
  hidden on Profiles, Apps and Settings; new standard Home order status, battery, preset, quick, control, profiles.
  (2) Keys: the editor shows after a key is picked (map or list), "Changed keys" on the right in words ("PageDown →
  remapped to Tab"), "Saved ✓" after Save. (3) Apps: "Your games and apps" rows (name, profile, remove button) +
  "+ Add game or app", a "Running now" list (Windows' own windows left out, programs with a rule marked) + Browse,
  the rule editor below. (4) Profiles: six cards (preset, macro set, wheel, app rules), active outlined, click =
  switch; "Edit the active profile" below; Onboard memory stays a tab. (5) Settings: Startup, Close, Battery care,
  then Appearance (smaller map), OpenRGB, Backup, More. Not done from the mockups: Action as chips (the combo box stays).
- **Seen while testing:** after a selftest run on the dongle the keyboard stayed on onboard profile 2 (the test had
  switched back to 1) → set back by hand. Look at the selftest's profile restore on the dongle (v1.9.3).
- **Released as v1.9.2 (2026-11-18).**
- **After the release (built, installed, not committed; goes into the first v1.9.3 commit):** Profiles › "Edit the
  active profile" holds every profile-bound setting: Preset, Macro set (+ "Edit keys"), Wheel (+ "Wheel settings"),
  Onboard line (the slot's stored effect, + "Edit onboard"). fitcheck 1300 extra 0, selftest 24/24, uitest 38/38.

### v2.0 = going public (user decision, 2026-11-18)
- **The repo goes public with v2.0.** Every open goal in this roadmap is done (or dropped by the user) before that;
  until then the repo and releases stay private.
- **Legal research before going public:** ASUS / ROG / Claymore / Armoury Crate trademarks (name, icon, logo drawing,
  docs wording, "not affiliated with ASUS"), the protocol re-implemented from public SignalRGB / OpenRGB / ASUS
  GearLink code and their licences (what we may copy, what credit is owed), our own licence, warranty / liability
  wording, firmware (never shipped or flashed by us). Ask the user before deciding any of it.
- **Owner picks (2026-12-02):** git history stays as it is (the only personal detail is the Windows folder name in
  file paths of 6 old commits). Name: owner suggests **"Klaymore II Control"** and wants "ASUS ROG Claymore II" in the
  README and texts for search. Open: Claude's note that a one-letter respelling sounds the same as the mark, so it
  likely doesn't lower the trademark risk. Owner's final word (same day): **the name stays "Claymore II Control"**, no
  lawyer (a small GitHub tool); keep the "not affiliated with ASUS" notes and "ASUS ROG Claymore II" in the texts.
- ~~Code signing before the public release (owner, 2026-12-02): SignPath Foundation~~ — **dropped (owner,
  2026-12-03):** SignPath Foundation turned the application down (not enough public visibility yet: stars, forks,
  outside mentions). Owner: no code signing at all, no paid certificate, no Certum; people who download from GitHub
  get past SmartScreen themselves. Releases stay unsigned; `SHA256SUMS.txt` stays the check. S4 / SEC-3 (signature
  check in the updater) are dropped with it. `docs/code-signing.md` kept only as history.
- **Quiet public before v2.0, announcement at v2.0 (owner, 2026-12-02):** the repo is made public before v2.0 with
  no announcement, so SignPath (and GitHub Pages for `site/`, Google verification) can start; v2.0 is then the first
  signed release and the public announcement. Checked before the switch: no keys / tokens / passwords in the git
  history (2026-12-02, only the variable names `client_id` / `client_secret`); history kept as it is (owner). The
  owner flips the switch (Settings › General › Change visibility); Claude doesn't.
- **Announcement post (owner, 2026-12-06):** v1.25 does every open item, then v2.0. One shared English post for most
  places, saying openly that it was built with Claude. Draft + Reddit / forum research in the v1.25 chat's shared
  notes (`v2.0-announcement-final.md`, `v2.0-announcement-research.md`). Not on the ASUS forum; not on r/opensource
  (bans AI-made projects since Oct 2026). The battery run-down test moves to after v2.0 (owner, 2026-12-06).
  Owner (same day): put porting to other ASUS keyboards up front ("I want people to use our code"): the post has a
  "Have a different ASUS keyboard?" part (owner meant the posts; no repo change asked).
- **One Fable review before the quiet public switch (owner, 2026-12-02):** security (hook, pipe, ports, installer,
  updater), UI / UX (every page and dialog, words, languages) and a code read; fix what it finds, then go public.
- **Done 2026-12-06 (owner said yes to each upload):** v1.24.1 scanned on VirusTotal: `Setup.exe` **0/66**
  (https://www.virustotal.com/gui/file/efabe116caa3c9482ad97160f434c86ab7ae903cfa978ec2bedca890ac988766),
  `Portable.zip` **2/64** (Elastic ML "moderate confidence", Zillya "Tool.KDU.Win64" - false positives, the same files
  are clean inside the Setup; https://www.virustotal.com/gui/file/9b53fa628d6940408fffc870c9e92bd73be9418344e97e0b980ab5e9a20d2f6a).
  Microsoft file submission (Software developer, product: Microsoft Defender SmartScreen, "Incorrect detection"):
  Setup.exe, **Submission ID 433fb088-0d9d-4ee0-95c3-03f98cb15b2b**, submitted 2026-12-06 03:55, status Submitted -
  check the analyst comment later at https://www.microsoft.com/en-us/wdsi/submission/433fb088-0d9d-4ee0-95c3-03f98cb15b2b
  (owner's Microsoft account). GitHub: secret scanning + push protection, Dependabot, CodeQL on.
- **Proof that it is safe to install (no keylogger):** research and pick with the user, e.g.
  - code signing (free for open source via SignPath Foundation, or Azure Trusted Signing) so Windows SmartScreen
    and antivirus trust the installer;
  - scan the installer / zip on VirusTotal and submit it to Microsoft Defender's file analysis (uploading makes the
    file public: ask the user each time);
  - open code + build from GitHub Actions (anyone can see the release is built from the public code), CodeQL /
    OpenSSF Scorecard on the repo;
  - an independent review of the key hook and everything that reads key presses (the community, or a paid
    security review), plus a plain "Privacy" page: what the key hook does, that nothing is logged or sent.
- **Google Drive sign-in: leave "Testing" and get the app approved (user, 2026-11-30: must be done for v2.0).**
  Today (v1.9.13) the Google app "Claymore II Control" is in Testing: only test users the owner adds can sign in and
  their sign-in expires after 7 days. For everyone to just click "Connect Google Drive…" and sign in:
  1. A public home page and privacy policy (e.g. GitHub Pages of the public repo, `<owner>.github.io/...`, or an own
     domain) with the Drive part of the Privacy page: only the app's own backup folder (`drive.file`), the token
     encrypted on the PC, nothing else read or sent.
  2. Prove ownership of that domain in Google Search Console; add it under Branding › Authorized domains, fill home
     page + privacy policy (+ terms if wanted), optionally the 120x120 logo.
  3. Audience › **Publish app** (In production), then Verification Center: submit brand verification (needed for the
     app name / logo on the consent screen; `drive.file` is a non-sensitive scope, so no security review is expected -
     check what the Verification Center asks for, rules change).
  4. Test with a fresh Google account that is not a test user: no "unverified app" / access_denied screen, the sign-in
     survives more than 7 days.
- **Google client secret when the repo is public (decided 2026-11-30):** it never goes into git (git-ignored
  `Services/DriveClient.local.cs`; GitHub's secret scanning would also flag it). It is inside every released exe,
  which Google accepts for desktop apps (the secret is "not treated as a secret"; PKCE + the 127.0.0.1 redirect
  protect each sign-in). Remaining risk: someone could reuse our client id in their own program, show our app name
  and, if a user signs in there, reach the backups our app made (`drive.file` is per Google project) or burn our API
  quota. Watch the project's quota / abuse mails; if it is ever abused, make a new client (old one deleted) and ship a
  release. A token server holding the secret was rejected: a server, cost, and against "local / private".

### v1.9.3 (started 2026-11-18, user) — battery health + charge care
- **Battery health (user picked suggestion 1 + the mockup, 2026-11-18) — built:** Device › **Battery** tab: "Now"
  (keyboard %, voltage, estimate, drop rate, time left), "Charge reminder" (unplug at 80 % / 90 % / Full / Off +
  plug-in at 20 %, high-voltage warning, tray badge — moved here from Settings, whose Battery care card now links
  here), voltage chart 24 h / 7 / 30 days (amber charging, blue battery, 7-reading median), "Charges" (one row per
  time the cable came out). The **bridge records** one reading a minute in `battery-history.csv` (kept 90 days),
  switch "Record battery readings" on the tab (`[battery] history`, user: on by default, user can turn it off).
  Today's test log was copied in once. Unplug levels while charging are rough (80 % ≈ 4.05 V, 90 % ≈ 4.15 V,
  Full = not charging or 4.20 V for 30 min) — **unverified**. The voltage-based drop rate on the flat top of the
  curve reads low (1.7 %/h while the keyboard's own % fell ~8 %/h): judge after a full discharge.
  selftest 24/24, uitest 38/38, fitcheck 1300 extra 0.
- **Firmware (user asked, 2026-11-18):** ASUS's battery-longevity firmware (ROG forum post, standalone
  `MA02_FW_Update.zip` → `FW_Update_Tool_KB.exe`) lists Dongle 2.00.04, Keyboard 30.93.04, Keypad 2.00.03. The
  user's keyboard reports **30.93.04** → the fix is already installed. ASUS's post is dated 2023-12-07 (edited
  2024-07-30, change not stated) and has no version history, so the first fixed version is unknown.
- **Dongle + numpad firmware (built, verified on the dongle 2026-11-18):** `12 00` on the dongle carries the dongle's
  version at [5..8] (2.00.04) and the keyboard's at [13..16]; [18..21] = numpad (2.00.03). All match ASUS's list.
  Bridge STATUS `fw=` (keyboard — before this it showed the dongle's number while on the dongle), `dongle_fw=`,
  `numpad_fw=`; Device › Overview › Firmware card. **To check on the cable:** numpad bytes there.
  Committed so far: `94bc57b` (battery tab + profile card).
- **Map size (user, 2026-11-18):** one size per page, no jump between tabs: Lighting 260 on every tab (was 240 /
  300 on Per-key colours), Keys 260. **Home map is a Home card** ("Keyboard map": S / M / L = 180 / 240 / 300 px
  high, move up / down, hide, + Add card). Saved Home layouts get the map on top once (`HomeMapCard`).
  uitest 38/38, fitcheck 1300 extra 0. selftest 22–23/24: the app-rule checks failed because the test program
  (charmap) couldn't come to the front (`charmapInFront=False`, the user was probably using the PC); the rule code
  didn't change — rerun when the PC is idle (rerun later: 24/24).
- **Home / UI fixes (user, 2026-11-18, built):** map card L = 260 (same as Lighting / Keys; M 220, S 180); Quick
  switches "Choose switches…" on its own row (it sat under the card's edit tools); Keyboard profiles text wraps to two
  lines, then "…" (fitcheck skips texts with `Tag="wrap"`); **Settings has tabs General / Appearance**; **brush
  button** on the map's top-left ("Change keyboard appearance" → Settings › Appearance; hidden on Settings).
- **Battery bars per profile (user, 2026-11-18, built):** `[battery] indicator` now belongs to the profile
  (Slots\<n>.ini; a preset with its own battery lights still wins; a profile without it uses the main setting).
  Profiles › Edit the active profile has a "Battery bars" row (+ "Battery lights" button). The Home quick switch
  "Battery level on the indicator bars" counts "battery" and "levels" as on, and switching it on brings back the
  profile's choice (`[battery] indicator_on`, saved when it is switched off or picked in a combo) instead of always
  the keyboard's own level.
- **Fixed: selftest profile restore (open item from v1.9.2):** right after the bridge restarts the keyboard hasn't
  reported its profile yet (STATUS `profile=0`), so the test skipped the switch back (and the status line's
  `.Substring(0, 60)` could throw). Now it waits up to 10 s for `profile=1..6`, falls back to the ini's `active`,
  and switches back once more at the very end. Checked right after an install: 24/24, profile restored.
- **Macro sets: Duplicate… and Rename… (user, 2026-11-18, built):** Duplicate copies a set (Default = the main
  `[keys]`) under a new name and gives it to the active profile; Rename moves the file and updates Slots, Games and
  app rules. uitest checks both through the name dialog (39/39). selftest 24/24, fitcheck 1300 extra 0.
- **Released as v1.9.3 (2026-11-18).**
- **Charge care (suggestion 2):** v1.9.2 already notifies "charged" at a fixed 4.15 V while charging (~90 %, voltage
  meaning unverified). Now: the user picks the unplug level.
  **Research (2026-11-18, notes folder `charge-limit-research.md`):** no charge-limit command or setting found for the
  Claymore II or its siblings (protocol.md, FINDINGS, GearLink JS, SignalRGB, OpenRGB, decompiled installer). GearLink
  mouse code has `fullChargingEffect` (a "charged" light, not a limit). **ASUS posted a Claymore II firmware update "to
  prolong battery health"** that changes charging while the keyboard is kept topped up (ROG forum; version not found).
  The user's keyboard runs **30.93.04** (STATUS `fw=`); whether that already has the fix is unknown. Seen in today's
  log: at ~06:55 the voltage fell 4.33 → 4.12 V while still flagged charging → the keyboard probably ends the charge
  itself (unverified). Never flash firmware unless the user decides.
- **Armoury Crate for research (if needed):** only the installer is decompiled (`ClaymoreResearch\decomp\acinst`);
  the Claymore II device plugin / firmware package comes only through Armoury Crate. If the research needs it:
  install Armoury Crate on a spare PC / VM (or let it download the package without installing, if the installer
  allows it), examine the plugin read-only, then uninstall. Ask the user first (it installs services and drivers).
  The installer fetches device packages from ASUS's live service (signed-in token, encrypted), so there is no
  read-only shortcut. Armoury Crate is also the only way to see the latest firmware version and its notes.
- **Moved to later (user, 2026-11-18), not in v1.9.3:**
  - selftest leaves the keyboard on onboard profile 2 on the dongle (restore the active profile reliably).
  - UX mockup leftovers: Keys "Action" as chips, Onboard memory as a footer card on Profiles, Home quick switches as
    toggle switches + status line, header "Switched to n" feedback, `ux-review.md` items 4, 6, 11, 12, 14.
  - Feature ideas (suggested 2026-11-18, not decided): **notification flash** (a key / the logo blinks on a Windows
    notification from chosen apps, local only); **timer / focus lighting** (F-row countdown); **audio-reactive
    effect** (WASAPI loopback, no admin, off by default — costs some CPU); **firmware update check** (already listed
    under "Later (after v1.9)").
  - Still open from earlier: wake reconnect without "Allow this device to wake the computer" (research, no admin);
    README comparison table vs Armoury Crate (needs the user); publishing research; code health (19 empty `catch`
    blocks, the one large bridge class, version number in four places); Fn+F12 and hardware macros/remap (no
    command found, see M3 decisions).

### v1.9.4 (started 2026-11-18)
- **Built while the user was away (2026-11-18), each tested with selftest + uitest + fitcheck and pushed:**
  the 9 UX mockups with tabs A; firmware checker (Device › Overview: built-in latest versions, ASUS steps, "let go of
  the keyboard" = bridge `RELEASE 1|0`, factory-reset tip); **Focus page** (Pomodoro, F-row countdown, flash per event,
  Home card, tray, key job `focus:toggle|skip|stop`, local log); **Sound meter** effect (reads only the Windows output
  level meter, `IAudioMeterInformation` — no loopback recording at all, simpler than the WASAPI plan; verified the app
  never appears in Windows' microphone privacy list and that the lights react to a played sound); onboard macro
  research written up (`docs/protocol.md`, desk tests H14–H16); **Google Drive backup** (browser sign-in + PKCE,
  `drive.file`, daily keep 10, off by default) — **not testable until the owner makes the Google client**
  (`docs/google-drive-setup.md`); publishing research reviewed (`docs/publishing-research.md`).
- **New goal (user, 2026-11-18): built-in updater — later.** Only if the user opts in: a "Check for updates" choice in
  the installer and in Settings (on/off + **Check now**), and **Check for updates** in the tray menu. Every update
  button lives in Settings. Notes: the repo is private until v2.0, so a GitHub-release check only works once it is
  public; download over HTTPS, check the SHA-256 (and the signature once signed, v2.0), run the per-user installer
  (no admin), nothing goes online unless switched on. Plan for v2.0.
- **Done (user, 2026-11-18): Focus key jobs** (start/pause, skip, short / long break now, focus now, stop) with
  suggested keys M1 = start/pause, M2 = skip / break early; and a **first-launch tour** that can be replayed from
  Settings (see DEVELOPER-MAP 5o).
- **Done (user, 2026-11-18): Focus mode on / off** ("stop" meant this): on = the F-row is the timer, off = normal
  lighting. User picks: ready = all 12 keys faint in the next phase's colour + F1 breathing; paused = dim + slow
  breathing; M1 tap = start / pause (turns focus mode on when off), hold M1 1 s = focus mode off, M2 = skip; the rest
  of the keyboard stays as it is; phase colours pickable. **Unverified on the keyboard:** the hold timing and the
  looks (selftest checks frames only) — desk test: switch focus mode on, tap M1, hold M1.
- **Still needs the user / the desk:** the Google client for Drive backup (then its test list); keyboard checks of the
  F-row countdown + flash (selftest checks the frames only); desk tests G and H; the Windows-notification flash waits
  for code signing (v2.0).
- **README (user, 2026-11-18) — done:** every v1.9.x setting and the current UI words, 10 fresh screenshots (taken from
  a demo copy of the settings; running-program names in the Apps shot replaced), and a **comparison table with Armoury
  Crate** ordered by importance. Armoury Crate cells come from linked sources, this project's own check (installer
  manifest asks for admin) or the owner's use ("owner": no per-key colours over effects, no lock-key lights, no key
  groups, no wheel options, ripples only as an effect on black, macros broke after updates, no Fn + F12, no battery
  voltage/health, no game profiles for the keyboard).
- **Old name gone (user, 2026-11-18):** the upgrade code for v1.6 and older ("Claymore Control": settings move, old
  task/tray/shortcut/folder clean-up, pre-v1.7 backups) was removed from the bridge, app, installer and
  install-simple.ps1. Upgrading straight from v1.6 or older is no longer supported (install fresh).
- **Keyboard features we skipped (research 2026-11-18; sources: ASUS Claymore II manual on manuals.plus, ASUS FAQ
  1051040, TechPowerUp review p.6). Keyboard tests: `docs/desk-tests.md` block H.**
  - **Onboard macros — wanted most (user, 2026-11-18).** The keyboard records macros itself: Fn + Left Alt starts,
    Fn + Left Alt stops, then press the key to hold it (any key except Fn, Num/Caps/Scroll Lock, Windows, Left Alt).
    ASUS calls these "device hardware macros" (work without Armoury Crate). They keep the real timing (delays as
    pressed). **Goal:** edit and write onboard macros from the app (keys + delays, per onboard profile) so they work
    with the app and bridge closed and on other devices (PS5, another PC). Unknown: the write command (protocol.md:
    "no HID command found"; Armoury Crate must have one), how many macros / steps fit, per profile or global, and
    whether they can be read back. Research route: first the H tests; then Armoury Crate's Claymore II plugin on a
    spare PC / VM (ask the user first, see "Armoury Crate for research"). App macros (software) stay for what the
    keyboard can't store.
  - **Fn + arrows (user wants them):** the keyboard's own Fn + ↑/↓ = brightness, Fn + ←/→ = effect. Unknown whether
    they do anything while the app draws the lighting. Goal: make them work in app mode too (app brightness up/down,
    next/previous look or effect) if the bridge can see them (0xFFC0 events or a status change).
  - **Win lock (Fn + Win):** the keyboard has a Win-lock indicator. Goal (user): when Win lock is on, the Windows key
    lights red (and the indicator if we draw it). Needs: does Fn + Win send anything we can read (event / status
    byte)? Unknown.
  - **Hardware key remap / M1–M4 stored on the keyboard:** Armoury Crate remaps keys and M1–M4; ours is software
    only. The Azoth remap command `51 20` is untested on the Claymore II (`25 0D` read = not supported).
  - **Onboard macro research done (2026-11-18, `docs/protocol.md` "Onboard macros and hardware remap"):** no public
    source has a HID command to write macros (ASUS GearLink keeps them in a local ASUS service). Nothing was sent
    to the keyboard. Next: desk tests H1–H8 and H14–H16, then (only with the user's OK) a USB capture of Armoury
    Crate saving a macro on a spare PC / VM.
  - **Keyboard's own low-battery warning:** manual: below 25 % in wireless mode the logo breathes red and all other
    key lights turn off (fits desk test D2).
  - **Factory reset** (hold Fn + Esc 10–15 s): keyboard only; no command known. Could be shown as a tip on Device.
- **Idea (user, 2026-11-18, for later):** can the bridge see the keyboard's power switch position (on / off) and
  the cable being plugged into the keyboard, and show it as an indicator? Unverified: check whether `12 01` / `12 00`
  or an event on 0xFFC0 changes when the switch moves with the cable in (record with POWERRAW like D5).
- **Battery presence verified (desk test D5, 2026-11-18, on the cable):** with the battery disconnected inside the
  keyboard, the `12 01` voltage bytes `[12..13]` read `00 00` every time, while the battery % (`[6]`, 74 %) and the
  charging flag (`[9]` = 1) carried on as if a battery were there. With the battery in: 4.21–4.31 V while charging.
  So `[12..13]` is the battery voltage (verified, no longer a guess) and voltage 0 on the cable = no battery; the
  % and charging flag must not be trusted then. Bridge `POWERRAW` returns the raw reply (used for this test).
  **Built (user):** `STATUS nobat=1` (wired + 0 V) → the bridge reports no level / charging, never turns on the
  keyboard's own battery display, logs "No battery" / "Battery found again" (both seen on the keyboard 2026-11-18);
  the app says "No battery · USB power" / "Runs on USB power · no battery". The keyboard's own charging lights still
  show without a battery (firmware; no command known). Device › Battery has a "Replacing the battery" card (4000 mAh
  per ASUS, match label / size / plug, iFixit guide). Battery label (read by the user, 2026-11-18): **ASUS C11P1707**, 4000 mAh (= Zenfone Max M1 ZB555KL cell; sellers list 3.85 V Li-polymer, part 0B200-02880000). A 3.85 V cell charges to ~4.35 V, which explains the 4.29–4.33 V seen while charging; **re-scaled (user OK, 2026-11-19):** the voltage-to-% table now tops out at 4.33 V (3.99–4.03 V on the dongle at the keyboard's 72 % → ~70 %, the old table said ~80 %); charge reminder 80 % / 90 % / full = 4.15 / 4.25 / 4.33 V, "charging voltage is high" warning above 4.41 V (was 4.26 V, which would have warned wrongly), graph full line at 4.35 V. Still rough, unverified per level. **Seen charging (2026-11-18 23:25 → 2026-11-19 00:49, cable):** 74 → 100 % in ~85 min; from ~81 % the voltage read 4.33–4.42 V (charger pushing), so the charge reminder now uses the keyboard's own % (80 / 90 / 100) instead of voltage. At 100 % the reading dropped to ~4.15 V within a minute (charger stopped) while the charging flag stayed 1 — **the flag means "on USB power", not "charging"** (also seen with no battery). **Watched after full (2026-11-19, `battery-history.csv`):** both full charges (18th 06:53, 19th 00:48) end with a one-minute step from ~4.33–4.42 V to ~4.15 V; then the reading stays flat at 4.07–4.19 V (avg ~4.13 V) for 3 h and 5 h on the cable, with no drift down and no top-up saw-tooth, so the battery is not being re-charged in cycles. Healthy pattern (it rests ~0.2 V below the 4.35 V end voltage instead of being held there). Unverified why it reads 4.13 V rather than a rested ~4.3 V (keyboard may run from USB with the battery disconnected or float-charged; the gauge may measure a rail). Note: on the 18th the keyboard already said 100 % ~1 h 50 min before the charger stopped (plugged in at 98 %). Single readings up to 4.42 V happen while charging; the high-voltage warning needs 5 min above 4.41 V, so they don't trigger it. To do: a way to fake 0 V
  for testing without opening the case.
- **(Done, see above)** battery presence from the voltage reading (keyboard test queued). Seen while
  taking the shots: the dongle now reports a voltage (4.05 V), so the `mv=-1` in the handover was probably only early
  readings.
- **Built (2026-11-18, see above): Google Drive backup option.** Settings › Backup can also save the backup zip to the
  user's Google Drive (and restore from it). Off by default; nothing goes online unless the user turns it on. Still to
  decide with the user: how to connect without admin and without shipping secrets (e.g. Google sign-in in the browser
  vs. simply saving into the local Google Drive for desktop folder), automatic or only on request, how many backups to
  keep. **When it is built, change the README** ("Private" bullet, comparison table "Internet and account") from
  "never connects to the internet" to "never connects to the internet unless you turn on Google Drive backup".

- **Desk tests (user, 2026-11-18):** every open keyboard check grouped in `docs/desk-tests.md` (A cable+dongle,
  B switching, C dongle only, D battery over days, E sleep/shutdown, F not testable here). Run them one step at a time
  with the user when they say "desk tests".
- **UX leftovers:** 9 phone-sized mockups shown (Action chips, Onboard footer card, Home toggles + status, "Switched
  to n", Lighting compact preset card, Apps save feedback, Device balance + Keyboard check card, sidebar wording, one
  tab position A/B) — waiting for the user's pick.
- **Feature ideas (user, 2026-11-18):**
  - **Windows notification flash: wanted.** Needs `UserNotificationListener` = package identity (capability in a
    manifest) → a signed sparse package; without admin that needs real code signing (v2.0 plan). Windows asks the user
    for access and it can be revoked in Settings. **User: wait for code signing (v2.0).**
  - **Focus timer = Pomodoro (user, 2026-11-18): wanted.** Classic defaults (25 min focus, 5 min short break, 15 min
    long break after 4 sessions), every time changeable (focus, break, sessions before a long break, long break) and a
    **session log** (local file, can be switched off / cleared). Mockup (phone page, 2026-11-18):
    https://claude.ai/artifact/UVzASeERCYfoRLr2QqQcRJ — F-row countdown (red focus / green break / blue long break,
    last minute pulses, flash at the end), Home card + tray + a "Focus timer" key job, Windows notification at the
    end, settings, log with a week chart.
  - **Decided (user, 2026-11-18): build all 9 UX mockups, tabs = A (under the page title, map below), Pomodoro =
    own "Focus" page (A) + Home card + tray + key job.** End / alert flash: **the user picks which light flashes for
    which event** (Pomodoro end, Windows notification, maybe per app); defaults **Esc = Pomodoro finished, ROG logo =
    Windows notifications**. Choices per event: Esc, logo, battery bars, F-row, whole keyboard, off.
  - **Audio-reactive effect:** only if users can't suspect listening. Proposal: WASAPI loopback of the speaker output
    only (never a microphone), levels per band in memory only, off by default, visible "Reacting to what's playing"
    note in app + tray, README section. **User: go ahead on these terms.** **To verify first:** Windows' microphone
    privacy page never lists the app.
  - **Firmware check (user decision):** no flasher in the app. Device › Firmware compares the keyboard / dongle /
    numpad versions with a **built-in list of the latest ASUS versions, updated with each app release — no live
    checks**; shows ASUS's download link and the steps (wired mode, cable + dongle plugged in, numpad attached, close
    other RGB software); a button lets the background service release the keyboard while ASUS's tool runs, "Done"
    takes it back. Latest known today: keyboard 30.93.04, dongle 2.00.04, numpad 2.00.03.

### v1.9.5 (started 2026-11-18) — user's fixes before the desk tests
User asked for these before going on with the desk tests, then: run the UI + bridge tests and release 1.9.5.
- **Keys:** the Macro sets tab is gone; the macro set picker sits at the top of the Keys tab with a **⋯** menu like
  the lighting presets (New, Duplicate, Rename, **Reset all keys…** with a warning, Delete).
- **Focus:** **calm sounds** made by the app (singing bowl, soft bell, wind chime, marimba, rain drops; also Windows
  sounds and an own file) for "session ends", "break ends" and an optional "one minute left", with a volume (user
  picks: per event + own file; made by the app). **Used-up keys**: black / a colour / normal lighting; **F-row
  brightness**. **M1 + M2 together = focus mode on / off** (any two numpad M keys with timer jobs), replaces "hold M1".
  **Windows notification** (user: not on screen all the time): while focus mode is on, one notification waits in the
  notification centre (phase, time left, progress bar, Pause / Skip / Focus mode off buttons) and pops up only when a
  phase ends. Needs Windows' toast API → the app now targets `net10.0-windows10.0.19041.0` (Microsoft's Windows SDK
  reference pack, one NuGet download at build time; **user decision, changes the "no NuGet downloads" build rule**).
  Buttons work without admin through a per-user link handler (`claymoreii-control:`), removed on uninstall.
- **Home:** a 3-column board where each card keeps its own height (no stretching to the tallest card in a row);
  in Edit Home drag a card to move it, drag its right edge for 1 / 2 / 3 columns, ✕ hides; soft card shadows, a card
  lifts while dragged (user pick: "Columns + drag").
- **Brightness (user: "we don't have a static colour and OpenRGB brightness bar"):** one Brightness slider right
  under Source on Lighting › Presets, for effect, static colour and OpenRGB alike, saved in the preset
  (`[effect] brightness`, now applied to every source). User: ripples, per-key colours and the focus row have their
  own brightness: `[ripple] brightness`, `[keyboard] fixed_brightness` (both in the preset), Focus page › F-row
  brightness. Lock-key lights and battery bars stay at full brightness.
- **Firmware link:** Device › Firmware opens ASUS's ROG forum post with the standalone update ("MA02 FW update.zip")
  instead of the product page (which only offers Armoury Crate).
- **App updates (built-in updater, moved up from v2.0 by the user):** Settings › Updates: "Check for updates" (at
  start and once a day; off unless the user or the installer's new "Check for app updates" box turns it on), Check
  now, Install (downloads the Setup, checks its SHA-256 against the release's `SHA256SUMS.txt`, opens the per-user
  installer); tray "Check for updates" / "Install update x.y.z". While the repo is private it asks the GitHub CLI
  signed in on this PC (user pick; no token in the app); once public (v2.0) it reads GitHub directly.
  `build.ps1 -Release` writes `SHA256SUMS.txt` — **attach it to every GitHub release from now on**.
- **Unverified on the keyboard:** M1 + M2 chord, the sounds, the notification and its buttons, the brightness
  sliders' look, Home drag and drop by mouse (uitest covers the rest). Desk tests continue after the release.
- **After the release (user, 2026-11-18):** Home cards glide to their new place (220 ms) and resizing follows the
  mouse with a dead zone (no more flicker); the notification is shown expanded in the notification centre and the
  app's Start-menu shortcut now carries its app id (clicking a notification opened the Microsoft Store and the
  buttons did nothing); Keys › Groups moved to **Lighting › Keys & groups** next to the paint tools, with a
  **Coloured now** list. Effects (user, 2026-11-19): "Static" is no longer an effect (only the Static colour source; a preset that used it
  becomes Source = Static colour, `MigrateStaticEffect`); Reverse shows only for rainbow, wave, gradient, rain, EQ; every
  effect slider has a line saying what it does for that effect (`MainWindow.Effects.cs`), unused ones are hidden;
  speed now works for every moving effect (heatmap cool-down, sound meter fall); ripple settings fold away when off.
  New: Breathing two colours, Spotlight, Starry night, Rain, and music effects Equalizer bars + Bass pulse. **User
  decision: the music effects read the speaker output by WASAPI loopback** (never the microphone, nothing saved, only
  while the effect is on); selftest: both report audio=1, react to a played sound, no microphone entry, released after.
  Unverified on the keyboard: how they look; whether Windows lists loopback anywhere under privacy.
Wording (user picks, 2026-11-19): "dongle on standby" (cable + dongle both in), battery states from one helper
  `BatteryMath.State` = Charging / Charged · on the cable (100 % on the cable; the flag stays on there) / On battery /
  No battery · USB power, "per-key colour" (not "fixed colour"), "lighting preset" instead of "look" in labels and new
  auto names (user suggested "light preset"; Lighting page already says "Lighting presets"). Notification (2026-11-19): click + buttons work (user, from the Start-menu copy of the app). Windows folds the buttons behind the arrow in the notification centre whatever we do (tried: reminder scenario, a button-less copy, replacing it to stay newest); the user kept "replace every 10 s, stays on top". Firmware: a broad search found nothing newer than ASUS's forum post (keyboard 30.93.04,
  dongle 2.00.04, numpad 2.00.03). Armoury Crate in a VM for firmware / forgotten features: open question for the user.

### v1.9.6 (2026-11-19) — colours, battery lights per profile, fixes from the desk tests
Changelog (user asks during the desk tests; details in DEVELOPER-MAP "v1.9.6 …"):
- **Colours:** effects take 1–6 colours (+ / −) and a background where it fits; **Palettes…** (2 / 3 / 4+ colours)
  sets them all at once; rainbow / colour cycle with all colours or only yours. The colour picker has a
  **★ Recommended** colour, recent colours, colour sets and palettes; per-key and group colours get a recommendation
  too. Focus has colour presets, and the used-up keys' "A colour" recommends a dim hue far from the 3 phase colours.
- **Lighting mode Off** (keys dark; per-key colours, lock keys, ripples and battery bars still on top). "Source" is
  now called "Lighting mode".
- **Preset preview:** picking another preset on Lighting › Presets shows it on the keyboard with a banner; leaving
  the page / tab goes back to the profile's preset.
- **Battery indicator:** "Follows the lighting" + **Also show the charge** (lit bars = charge), **in my colours** with
  six 4-colour presets, **changeable steps** (default 75 / 50 / 25 %, ranges shown high to low "75–51 %"), each mode
  described with its bars and percents, "Leave as it is" removed. **Battery lights are per profile** (the "This preset
  has its own battery lights" box is gone; values were moved into each profile once, backup `.v196-backup`).
  The keyboard's own 4-bar steps aren't published: 75 / 50 / 25 is assumed (desk test I25).
- **Fixes:** header profile buttons sometimes jumped back or lagged (the keyboard drops a switch while it still loads
  the last one: the bridge re-sends it; the app waits for the asked-for profile); ending a preset preview took up to
  10 s; the keyboard's indicator setting could be lost with a profile switch (now re-sent when the read-back differs);
  **keyboard sleep** (user: "the sleep is broken"): the bridge leaves the keyboard alone after 10 s without input (user; first 1 min)
  so its own sleep timer can run (unverified, desk test G3).
- **Connection quality** on the dongle: answer time (ms) and lost answers of the status query, shown as
  "Wireless · good (7 ms)" on Home, Device › Overview and Device › Battery (the keyboard reports no RSSI).
- **Window** opens taller (1000 px). **Tests:** selftest (~30 s) and uitest (~85 s) wait for events instead of fixed
  sleeps and cover the new features; README screenshots renewed.
- **Hotfix (same version, new build, 2026-11-19):** the idle pause starts after 10 s, not 1 min (user; no setting,
  hidden), and app orders / settings changes count as activity; the app tour describes the v1.9.6 features (and no
  longer says "hold M1 = off" or puts Groups under Macros).
### v1.9.7 (2026-11-20) — own sleep timer, plugged-in sleep, desk tests

- **Sleep verified on the keyboard (G3 ✅ 2026-11-19, dongle):** with the 10 s pause the keyboard's own sleep timer
  runs out and it goes dark (overnight: 67 → 66 % in ~9 h); a key press wakes it quickly; a mouse move alone does
  NOT (our frames resume but a sleeping keyboard ignores them). User keeps 10 s (5 s offered, declined).
- **v1.9.7 fix (user, 2026-11-19):** plugging the cable in showed "No battery" for ~30 s: the first `12 01` reading
  after plug-in has voltage 00 00 with the battery in. Now only 3 zero readings in a row (~1 min) mean no battery.
- **v1.9.7 (G1 ✅ 2026-11-19):** on the cable the keyboard never sleeps (sleep 1 min, 2½ min untouched, stayed lit),
  so the 10 s idle pause now only runs on the dongle (user decision); on the cable effects keep moving.
- **v1.9.7 sleep redesign (user, 2026-11-20; replaces the 10 s pause — "new users will hate frozen effects"):** the
  keyboard only takes 1/2/3/5/10 min or never (any other `51 38` code is stored as never, tested). So the time in the
  app is now **our own timer**: effects run normally until it, then one all-black frame (fixed keys, bars, lock lights
  too) and no more writes; the keyboard is always set to 1 min, so on the dongle it really sleeps 1 min after the lights
  went off. New **Plugged in** setting (`cable_sleep`, any minutes 1–240 or never, default never): same black frame on
  the cable (the keyboard never sleeps there). Onboard-memory mode keeps the real keyboard timer. Any input brings the
  lighting back (after the real sleep only a key). Desk tests G15–G17.
- **Desk tests passed (2026-11-19/20):** G1, G2, G3, G15, G16 (1 min), I27, C1, C3, C4, I21–I23, I1–I6, I10.

### v1.9.8 (2026-11-25) — one battery number, Lock me in, focus polish

Released 2026-11-25. Summary (details in the plan and notes below, DEVELOPER-MAP "v1.9.8 …"):
- One battery number everywhere (voltage estimate on battery, learned from use: time per 20 mV voltage band), "time
  left" on Device › Battery, hover box on the battery chart, low warning once per step (20/15/10/5 %).
- Tray icon: battery ring (green / yellow / red) + "Keyboard battery" line in the menu; tray icon starts with Windows.
- Focus: M1/M2 work while the app is in the tray (J1 ✅), keyboard never sleeps in focus mode, smooth pause pulse,
  notification counts down each second, 4 auto-start choices + wait, history in h + min with earlier weeks.
- Lock me in (Focus page): allowed programs; another program in front → banner + your program comes back.
- Keys: "Key for other programs (F13–F24)" action; "A key presses twice?" help (Fn + Esc). Ripple "Cover" slider.
- Link quality no longer counts wake-ups / profile switches as losses (unverified, J6).
- Not checked on the keyboard yet: J2–J18, overnight sleep check. Release tests: selftest all passed; uitest all passed
  (a first run right after the selftest failed "header: profile switch" + a null error once; rerun clean - watch it).

#### v1.9.8 work notes (user notes from 2026-11-20 on)

#### v1.9.8 plan — work order (written 2026-11-24 from all the notes below; user asked for one ordered roadmap)
Order rule: first what annoys every day and is small, then the things that need measuring on the keyboard (so the
user can test while the next steps are built), then features, the biggest one (Lock me in) last. Each step: build →
selftest → keyboard check queued in `docs/desk-tests.md` → tick it here. Details of each item are in the notes below.

**Step 1 — daily annoyances, small fixes (no design questions left)**
1. ✅ (built 2026-11-24, desk test J1) M1 / M2 focus keys dead / slow in the tray → always `FOCUS POLL` (cause found, see below).
2. ✅ (built 2026-11-24, J2–J3) Focus mode on = keyboard never sleeps (our timer + keyboard code FF while on, back to 1 min
   after). Also with the F-row timer switched off (new `FOCUS AWAKE`).
3. Battery notifications (user, 2026-11-24, new): no more repeats. Today the low warning judges by the **voltage
   estimate** (`MainWindow.Battery.cs` `Level()`), which reads low right after wake and then higher, so it re-arms
   and warns again. New: judge by the **keyboard's own %** (steady); warn **once each at 20, 15, 10, 5 %**; maybe one
   reminder after an app restart while still low (ask the user). Only a solid reading counts (e.g. same level twice /
   not in the first minute after wake).
   ✅ (built 2026-11-24, J4) **Changed after a finding:** the keyboard ran flat on 2026-11-23 23:21 (dongle) while
   **its own % still said 39 %**, voltage steady ~3.73 V (lowest single reading 3.69 V); after that it started
   charging at "39 %". So the keyboard's % can't be used for "low". User decision 2026-11-24: keep the keyboard's % only
   if it is still learning; it showed no sign of learning (same % at the same voltage as on 11-18, unverified that it
   never learns) → the warning uses the **voltage estimate**, steady = 5-min median, only going down in a discharge,
   once each at 20 / 15 / 10 / 5 %; **one reminder after an app restart** while still low (user: yes, once). User:
   "0 % = the lowest voltage" → `BatteryMath` curve low end 3.81 V 40 % → 3.73 V 0 % (one run; item 9 refines it).
   Also seen: `battery-history.csv` keeps writing the last reading while the keyboard sleeps (flat rows for hours, e.g.
   43 % / 3778 mV 05:21–13:41) - those rows are not fresh readings; fix with item 9 (battery learning must skip them).
4. ✅ (built 2026-11-24, J5) Tray icon after restart: the app adds itself to Windows startup by default (HKCU Run; installer + first run +
   one-time for existing installs), still switchable in Settings. Not in the portable copy.

**Step 2 — measure on the keyboard first (lag), then fix**
5. Dongle feels laggy overall (dongle 10 cm away): A/B test bridge normal / `RELEASE 1` / bridge stopped. If ours →
   fewer writes on the dongle (only changed packets, lower fps).
   **Tested 2026-11-24 (owner, dongle, v1.9.8 build, heatmap effect):** (a) bridge normal: no lag, wheel fine;
   (b) `RELEASE 1`: the same. Not reproduced → nothing changed. If it comes back, note when (right after a wake? which
   effect? OpenRGB sync on?) and repeat (a)/(b) at that moment.
6. ⏸ (user 2026-11-24: "skip it for now"; a log line "Keyboard answers again n s after input came back" is in the
   bridge for when it is looked at) After sleep: wheel needs ~20 s, profile lighting comes back laggy — one investigation (log timestamps wake →
   first wheel event / first full frame).
7. ✅ (built 2026-11-24, desk test J6) Link quality (ms + weak / good) is broken — user (2026-11-24): "it said weak at
   6 ms" (doesn't remember more). Cause (code reading): "lost" counted the first unanswered status queries after a
   wake / reconnect and during profile switches; 4 of 20 = 20 % = Weak. Fix: losses only count after the keyboard
   answered once since it was opened / woke (`linkAnswered`, `LinkAfterSleep`), not inside a profile switch.
8. ✖ dropped for now (user 2026-11-24 doesn't remember what was meant; current words stay) Status words (confirm reading): dongle in → "Keyboard on / off"; no dongle → "Keyboard plugged in / not plugged in".

**Step 3 — battery look + estimate consistency**
9. ✅ (built 2026-11-25, J7–J8) Battery numbers differ between places (user, 2026-11-24): one rule for which number is shown where (keyboard %
   vs voltage estimate), labelled clearly. Battery learning (user asks "how is it best"): learn the voltage → % curve
   from full discharge runs in `battery-history.csv` (keyboard % + mV pairs) instead of the fixed table; until it
   has learned enough, show the keyboard's %. Propose to the user before building.
   Built as decided (round 2): `BatteryMath.Shown` = one number everywhere (sidebar, Home, Device, tray, warnings):
   on battery the 3-min median voltage estimate, never rising in a discharge; charging / cable = keyboard's %.
   `Services/BatteryLearn.cs` learns the curve from full run-downs (95 %+ after a charge → flat), last 3 averaged; the
   bridge's history now has fresh readings only (and keeps reading on the cable while idle). No full run-down in the
   history yet (the 11-20 run started at 81 %), so the built-in curve is used until the next one.
   **Correction (user, 2026-11-25):** "after charging there is a sudden drop - the top must be after it". Confirmed in the
   history: charging ends → 4.39 V falls to ~4.13 V within a minute (11-24 05:06 → 05:07), a full battery reads 4.10–4.12 V
   on the dongle; the old table had 100 % = 4.33 V, so full showed ~81 %. New built-in curve from the data: 100 % = 4.11 V,
   middle/bottom from the 11-20 → 11-23 run-down (share of awake time left, start scaled to the keyboard's 81 %):
   4.07=75, 4.03=65, 3.95=57, 3.92=49, 3.86=40, 3.84=32, 3.80=24, 3.77=16, 3.75=5, 3.73=0. The learner takes 100 % from
   minutes 5–20 of a run. Unverified beyond this one run (J7/J8).
   **Learning by time (user, 2026-11-25: "the % must come from time; the learning must know which voltages drop fast
   and which last long; we need an algorithm"):** `BatteryLearn` rewritten: 20 mV bands from 3.73 V (empty) to 4.11 V
   (full); every run on battery (smoothed, never rising) adds the awake minutes it spent in each band it fully crossed
   (the last band too when the keyboard ran flat) - partial runs teach too; per band the average; % at a voltage =
   minutes left below it ÷ minutes full → empty; bands never crossed take the built-in curve's share. Also gives
   "time left" (Device › Battery › Left, awake time). First result from the real history (2026-11-25 00:27): 4 runs,
   19/19 bands, full ≈ 23 h awake; 4.11→3.97 V is only ~22 % (falls fast), 3.95→3.79 V lasts long. Now 3.97 V ≈ 78 %
   (keyboard said 74 %). Also new: pointing at the Device › Battery chart shows that reading (time, V, %, state,
   keyboard's %) - user ask 2026-11-25.
10. ✅ (built 2026-11-25, J9) Tray icon battery ring + battery % at the top of the right-click menu (questions in the note below).

**Step 4 — focus polish (decided 2026-11-20)**
11. ✅ (built, J10) Pause look = smooth pulse (almost off ↔ nearly full, 1.2 s, squared).
12. ✅ (built, J11) Notification counts down every second (keep "stays on top"): `FocusNotification.Update` (data
    binding) every second, still replaced every 10 s.
13. ✅ (built, J12) Auto-start: 4 choices (Off / Focus and breaks / Only breaks / Only focus) + **changeable wait before the next
    phase (default 5 s)** so the end flash shows.
14. ✅ (built, J13) Focus history: log focuses ≥ 5 min, daily total in h + min, browse back weeks.

**Step 5 — keys and macros**
15. ✅ (help built, J14; clear-macros command still to research) Macro conflicts (user, 2026-11-24, new): the M keys' / keys' **built-in functions clash with user macros**.
    Either prevent the clash (a key with a user macro never also fires its built-in code — see the KeyHook hold-back in
    the bridge around "its built-in media key is held back") or give the user a "reset built-in macros" button. Find
    the exact clash with the user first (which key, what happens twice).
16. ✅ (built, J15) M keys usable by other apps (e.g. send F13–F24) — remap could already send F13–F24 (the key
    picker had them); now its own action "Key for other programs (F13–F24)" for every key.

**Step 6 — small settings + docs**
17. ✅ (built) Ripple sliders renamed: "Cover" (was strength) + "Brightness", one-line hint each.
18. ✅ (written) README "Why it works this way".

**Step 7 — Lock me in (programs first)**
19. ✅ (built, J16–J17) Allowed-program list; during a focus phase another program in front → "back to work" banner + allowed program
    brought back (foreground watch). Edge extension for sites later, own version.

**Step 8 — finish**
    Also found (not ours to fix now): `--fitcheck` at 1300 lists 3 texts on Device › Overview that already wrapped in
    v1.9.7 ("Lights go off after this long…", "Keyboard's own timer…", "Follows the lighting, lit bars = charge.").
20. Remaining desk tests (list at the end of this section) + overnight sleep check (`battery-history.csv`, ~1 % per
    night), uitest, release when the user asks, next version's chat with a full handoff.

- **v1.9.8 decisions, round 2 (user, 2026-11-24/25):**
  - **Way of working:** build the rest in batches without per-item questions or desk tests; the user says when to test.
  - **Item 9 battery number:** the voltage estimate everywhere ("about n %"), learned from full run-downs (fresh
    readings only); the keyboard's own % only small on Device › Battery ("the keyboard says n %").
  - **Item 10 tray ring:** tray icon only; ring filled to the %; green > 50, yellow 20–50, red < 20; charging = ring +
    bolt badge; no ring when charged on the cable or with no battery; right-click menu starts with "Keyboard battery:
    about n %".
  - **Item 15 macro clash (found by the user):** PageUp / PageDown in profile 1 had our macros AND macros stored in the
    keyboard's own memory → double presses; Fn + Esc (factory reset) fixed it. No known command to clear the
    keyboard's macros. Decision: a help on Macros ("A key presses twice?") that explains Fn + Esc, then the app puts the
    6 onboard profiles back (Sync); plus look for a clear-macros command in the protocol (needs a keyboard test).
  - **Item 16 M keys for other apps:** an option per M key "Key for other programs (F13–F24)"; default unchanged.
  - **Item 19 Lock me in:** banner "back to work" + the last allowed program comes back by itself; the banner has
    "Allow 5 min"; focus phases only (not breaks).
- **Idea (user, 2026-11-20): "Lock me in" for focus mode** — during a focus phase only allowed programs (e.g. Edge)
  or only certain sites / an Edge tab group. No-admin options: (a) foreground-window watch (the bridge already has
  the event hook for app rules) that puts the allowed program back in front / shows a "back to work" banner; (b) an
  Edge extension (developer-mode load, per-user) for sites / tab groups, talking to the app over localhost.
  User decision 2026-11-20: **inside this app**. Not started (user: "don't do anything now"); scope (programs
  first, Edge extension later?) still to agree.
- **Bug (user, 2026-11-20, not looked at yet):** M1 / M2 (focus timer keys) are **sometimes slow to react, and
  sometimes don't work at all until the app window is opened**. Unverified guesses to check: the app in the tray gets
  throttled (Windows efficiency mode / timers paused while hidden) so it misses or delays the bridge's M-key events;
  or the first key press after the keyboard's own sleep (v1.9.7) only wakes it. Look at the bridge log + `KEYS`
  counts when it happens.
- **User note (2026-11-20, later): README "Why it works this way"** — explain the design choices for users, e.g. why
  sleep works as it does (keyboard only knows 1/2/3/5/10 min, our timer + black frame, mouse can't wake a sleeping
  keyboard, cable never sleeps), and other choices (no admin, keyboard only, OpenRGB for sync, …).
- **User note (2026-11-20, later): tray icon after a restart.** The bridge comes back at sign-in (task "Claymore II
  Control"), but the app's tray icon doesn't. Checked 2026-11-20: on this PC there is no tray Run entry, so the app's
  "Start with Windows" is off. Wanted: the tray icon starts with Windows **by default** (installer + first run), still
  switchable in Settings. The app must **add itself** to the Windows startup list (HKCU Run entry, no admin — that is
  what shows in Settings › Apps › Startup / Task Manager › Startup apps; the bridge's scheduled task doesn't show
  there), without the user doing anything.
- **User note (2026-11-20, later): focus history** — log every focus of **5 minutes or more** too (check the current
  minimum in `FocusTimer` / `focus-log.csv`); the graph shows the **daily total in hours and minutes**; graph and log
  can be **browsed back weeks** (not only the recent days).
- **User note (2026-11-20, later):** the focus **pause look** (lit F keys dim + slow breathing) isn't noticeable
  enough — make it a clearer, smooth flash / pulse so "paused" is obvious at a glance.
- **User note (2026-11-20, later):** the focus **auto-start** setting should have three options: start focus and
  breaks automatically / only breaks / only focus (check what the current setting does first).
- **User note (2026-11-20, later):** while **focus mode is on, the keyboard must not sleep** (the F-row timer has to
  stay visible). Idea: the bridge's sleep timer (`SleepLimit`) returns "never" while focus mode is on and sets the
  keyboard's own timer to never (FF) for that time, back to 1 min when focus mode ends.
- **User note (2026-11-20, later):** the focus notification should count down **every second** (now it is
  replaced every 10 s). Idea: toast data binding (`NotificationData` + `ToastNotifier.Update`) updates time and
  progress in place without popping it up again — check it keeps the "stays on top" behaviour the user wanted (I17).
- **User note (2026-11-20, to look at later, nothing changed yet):** the ripple settings' **strength** and
  **brightness** sliders seem to do the same thing — one is probably redundant. Check what each does, then ask
  the user before merging or removing one.
- **v1.9.8 decisions (user, 2026-11-20; work paused by the user right after, nothing built yet except the version
  bump to 1.9.8 in csproj / bridge VERSION / .iss):**
  - **Lock me in:** programs first (allowed-program list; during a focus phase another program in front → "back to
    work" banner + the allowed program brought back, via the foreground watch). Edge extension for sites / tab groups
    later, in its own version.
  - **Auto-start:** 4 choices in a dropdown: Off (start every phase yourself) / Focus and breaks / Only breaks /
    Only focus. Today's checkbox maps to Off or "Focus and breaks".
  - **Ripples:** keep both sliders, clearer names: "Cover" (= today's strength: how much the ripple covers the
    lighting under it) and "Brightness" (the ripple colour's own brightness), with a one-line hint each.
  - **Focus = no sleep (user, 2026-11-20, again: "in this version"):** must be in v1.9.8 — while focus mode is on,
    neither our sleep timer nor the keyboard's own timer may put the keyboard to sleep.
  - **Focus pause look:** smooth pulse — the lit F keys fade smoothly from full to almost off and back, ~once a second.
  - Not asked (already the user's own wording): startup entry by default, never sleep in focus mode, per-second
    toast countdown, focus history (≥ 5 min, h + min, browse weeks), README "Why it works this way".
- **M1 / M2 bug — cause found (code reading, not yet confirmed on the keyboard):** the app only polls the bridge for
  focus-key presses (`FOCUS POLL`, `MainWindow.Focus.cs` `FocusBridge`) when the macro set it has loaded (`KeysIni()` →
  `_setIni`) has a `focus:` key. While the window is hidden the status timer is stopped, so the app doesn't follow a
  profile switch (Fn + n) or an app rule, and its loaded set can be a set without focus keys (here only the
  "Translation" set of slot 1 has M1/M2 = focus) → no polling → presses are lost until the window opens (LoadValues
  reloads the set; the first poll only sets the baseline). Planned fix: always send `FOCUS POLL` while the bridge is
  reachable (one localhost packet a second). "Slow" may be the 1 s poll + request queue, or the first key after the
  keyboard's sleep only waking it — check on the keyboard after the fix.
- **Bug (user, 2026-11-20, seen on the keyboard, not looked at yet):** after the keyboard's sleep the **wheel takes
  at least ~20 s to respond**. Unverified guesses: the wheel's events come from the numpad / 0xFFC0 side, which may
  wake later than the main keys; or the bridge's wake recovery / reconnect only notices the keyboard after a status
  poll. Check the bridge log timestamps (wake → first wheel event) and whether a key press first makes it faster.
- **User note (2026-11-20, for later):** connection status in plain words — user's wording: "make statuses keyboard
  on or off when dongle in, when not make status keyboard plugged in or not". Reading (confirm with the user before
  building): with the dongle in → "Keyboard on" / "Keyboard off" (asleep or switched off); without the dongle →
  "Keyboard plugged in" / "Keyboard not plugged in". Affects the sidebar status + Home "Connection" card.
- **Bug (user, 2026-11-20, for later):** the v1.9.6 **link quality** display is broken — the ms number and the
  weak / good rating don't make sense ("ms thing and what is weak what is good is broken"). Look at
  `BatteryMath.LinkShort` / `LinkDetail` and the bridge's `link_ms` / `link_lost` (median answer time of the status
  query, which may measure the keyboard's reply delay rather than radio quality, and may include sleep/wake); ask the
  user what they saw (numbers, when) before changing the thresholds or removing it.
- **Bug (user, 2026-11-20, for later):** after the keyboard wakes from sleep, **applying the profile is laggy** (the
  lighting comes back slowly / in steps). Probably the same root as the slow wheel after sleep (above) — look at both
  together: bridge log timestamps from wake to the first full frame, wake recovery / reconnect timing, and whether
  the bridge waits for a status poll before redrawing. Ask the user how long it takes and what it looks like.
- **To test (user, 2026-11-20, for later):** on the dongle the keyboard **feels laggy overall** (dongle ~10 cm away,
  nothing in between). Find out whether it is our app or the keyboard's normal self. Test idea: same typing /
  wheel / M-key test with (a) the bridge running as usual, (b) bridge paused with `RELEASE 1` (no lighting writes),
  (c) bridge stopped; compare by feel and, if possible, with a key-latency check. Suspect: our ~15 fps lighting frames
  share the 2.4 GHz link with key reports — if (b)/(c) feel better, try fewer writes (only changed packets, lower fps
  on the dongle).
- **User note (2026-11-20, for later): auto-start gap.** With auto-start on, wait **5 s** before the next break /
  focus starts, so the end-of-phase flash (e.g. Esc) has time to show. Today the next phase starts at once and the
  Esc flash only shows **briefly** in auto mode (user correction: it does flash, just too short). The wait must be
  **changeable** in the app (setting on the Focus page, default 5 s). (Fits the new 4-choice auto-start setting.)
- **User note (2026-11-21, for later): battery on the taskbar icon.** The icon gets an **outer ring that shows the
  battery level** (ring filled to the %), and **right-click shows the battery percentage** (a line at the top of the
  menu). Confirm with the user: tray icon (notification area, likely) and/or the taskbar button while the window is
  open; ring colours (e.g. green / yellow / red at low, charging look); what the ring shows on the cable / with no
  battery.
- **User note (2026-11-21, for later): M keys usable by other apps.** M1–M4 (numpad) should be bindable in other
  programs (games, OBS, AutoHotkey, Discord…). Reading (confirm with the user): an M key can send a normal key code
  that other apps see and can bind — e.g. F13–F24, which no real key uses — chosen per key in Macros & wheel, maybe as
  a default for M keys without a job. Check first what the macro/remap code can already send (a remap to F13 may
  already work) and whether the M keys reach other apps at all today.
- **Still to test on the keyboard (v1.9.8 chat):** I7–I9, I12–I16, I18, I20, I24–I26, I28; G4–G14, G16 Custom/Never,
  G17; blocks A, B, C2/C5–C7, E, H; D over days; overnight battery check that the v1.9.7 sleep really sleeps.

### v1.9.9 (2026-11-25) — bridge restarts itself, Lock me in that really locks, no scrolling

Released 2026-11-25. Summary (details in the items below):
- The bridge (keyboard driver) is started by the app whenever it isn't running, "Start again" on the sidebar card,
  and restarted by itself; it is always started through the sign-in task (the 01:45 "crash" was a tool shell closing).
- Lock me in: the banner stays readable, minimising or closing your program counts too (closed = opened again),
  File Explorer always allowed, the Focus page says whether it is working.
- F-row: focus mode on = all 12 keys breathe; paused = a light sweeps over the lit keys.
- No page scrolls at 1360 x 1000: Focus (Timer / Settings tabs), Settings (+ Backup tab), Device › Battery, Lighting
  pages in two columns; `--fitcheck` reports `SCROLL`.
- Not checked on the keyboard yet: K1–K14, J2–J18, overnight sleep check. Release tests: selftest all passed;
  uitest all passed after fixing the test script for the new tabs.

### v1.9.10 (planned, user 2026-11-25) — code clean-up, then a general UI pass
User: "a general code optimisation for app and bridge, no bloat, delete needless and conflicting lines, a smoother,
faster, trouble-free app; then a general UI pass". Plan (agreed 2026-11-25):
0. **Rework the uitest first** (user, 2026-11-25: "it must not affect my use of the PC or the keyboard, and must not
   start from the beginning every time: when a check fails, go on to the next one"). Goals:
   - No focus stealing: today it calls `SetFocus` (3x, battery steps), opens real file dialogs (backup, restore, log
     export) and popup menus that come to the front. Use only UI Automation patterns (Invoke / Value / Toggle /
     Selection) on the off-screen window; give the app test-only ways round file dialogs (e.g. a `--uitest` path
     instead of the dialog) so nothing pops up.
   - The keyboard stays usable: today the test switches the real keyboard's profiles, macro sets and lighting while
     it runs (the user types with it). Run the test against its own data folder and a bridge that doesn't take over
     the keyboard (a test/dry-run mode that writes no HID reports and installs no key hook), or at least never touch
     macros / profiles the user is typing with.
   - Every check on its own: one failure (or exception) is recorded and the test goes on to the next check; the
     summary lists all failures. `-Only <names>` / `-From <name>` to rerun just the failed checks.
   - Same rules for the selftest where it touches the keyboard (it already runs without a window).
1. Measure first (baseline): app start time, app memory (window open / tray), bridge CPU idle / effect / sync,
   bridge memory. Write the numbers here.
2. Clean-up without changing behaviour: dead code, duplicates, conflicting / overlapping logic, old v1.x leftovers,
   timers that run when nothing needs them; maybe split `bridge/ClaymoreIIBridge.cs` (3,544 lines) into parts.
   App: 34 C# files + pages, ~14,000 lines with XAML.
3. selftest after each step, uitest once at the end (user: no repeated full runs - it blocks the PC); keyboard
   checks queued in `docs/desk-tests.md`. Measure again and compare.
4. A Fable review of the result (CLAUDE.md rule).
5. Then the general UI pass (its own plan with the user).
Still open from v1.9.9 (carry over): items 2–7 below, desk tests, item 14 (Dropping 13.5 %/h).

### v1.9.10 work log (2026-11-25, overnight; user asleep, asked for all 3 tasks done by morning)

**Decisions (user, 2026-11-25):** the uitest runs against a **simulated keyboard** (sandbox bridge); hardware checks may
stay wherever they don't touch typing or Windows focus; the **selftest stays on the real keyboard**.

0. **uitest rework (done).**
   - Bridge `--sandbox` (needs `CLAYMORE_DATA`, refuses the user's own folder; port from `CLAYMORE_PORT`, default 5580):
     a simulated HID keyboard (`Sandbox` class answers status / battery / profile / power queries in memory), no key
     hook, no foreground hook, no E1.31 port, no wake / sleep window work, no on-screen notes.
   - App `--uitest` (also needs `CLAYMORE_DATA`): `Services/UiTestMode.cs` cloaks every top-level window (DWM) and
     refuses activation (thread CBT hook), so nothing comes to the front; file dialogs read the path from
     `uitest-file.txt`; no tray, no bridge start, no first run, no updates, no sounds / toasts.
   - `tools/uitest.ps1` rewritten: 28 independent groups (56 checks), a failure doesn't stop the run, `-Only` / `-From` /
     `-List`, prints the rerun line. ~88 s. Your app and bridge keep running.
   - `tools/selftest.ps1`: 17 independent groups with `-Only` / `-From` / `-List` (still the real keyboard, ~40 s).
   - **Bug found and fixed:** header profile clicks 2, 4, 2 quickly could stick on 4 (v1.9.9 item 6): the second
     click on 2 was skipped because the last STATUS still said 2. `SelectProfile` now always sends within 5 s of the
     previous click. Desk test L1.
1. Version 1.9.10 (bridge, csproj, installer).
2. **Clean-up (done, no behaviour change).**
   - `bridge/ClaymoreIIBridge.cs` (3,600 lines) split into `ClaymoreIIBridge.cs` (entry, tables, HID, log, Main) +
     `Bridge.Keyboard.cs`, `Bridge.Numpad.cs`, `Bridge.Settings.cs`, `Bridge.Effects.cs`, `Bridge.Loop.cs`,
     `Bridge.Hook.cs` (one `static partial class`; `build.ps1` compiles `bridge\*.cs`). Cross-file static initialiser
     order checked (none depend on another file).
   - Removed unused code: bridge `LookHasOwnBattery`, `PIDS`; app `KeyNames.IsModifier`, `KeyboardLayout.LightName`,
     `FocusNotification._lastButtons/_lastPopUp`, unused locals (analyzer).
   - Keyboard map: `RefreshFrame` skips identical frames and only touches changed keys.
   - New `tools/measure.ps1` (CPU / memory of your bridge and tray app, sandbox bridge per effect, app start).
   - **Numbers (12 cores, % of the whole PC):** app start ~0.9 s; app window open 0.23 % CPU, ~135 MB private; tray app
     0.07 %, 56 MB; bridge 0.00–0.02 %, ~25–30 MB. Before and after the clean-up the same within noise (it was already
     light; the clean-up is about readability).
3. **UI pass (done).** One language and one look:
   - Every setting that applies at once on its own row = `SwitchRow` (text left, switch right; App.xaml). Plain check
     boxes stay only for options inside a form or a list (effect options, onboard editor, wheel steps, restore dialog).
   - "80%" everywhere (no space), "…" for every button that opens a dialog.
   - Card titles are short names, not sentences: "Key ripples", "Numpad wheel", "Wheel modes", "Start with Windows",
     "Closing the window", "Active profile", "Lights off", "Idle".
   - At most one accent button per card, for the action that commits (Save, Start, Sync, Add, Use); "Open OpenRGB" is
     a normal button.
   - Page notes live inside cards (Apps), the Home note shares the row with "Edit Home".
   - Apps: Remove shows only for a saved rule. Device: tab "Layout" (was "Layout & checks"; the check moved to Overview
     in v1.9.4), page subtitles follow the tab order. Power combos widened (no "Default (3 minute…").
   - New presets get "<profile> preset" (was "… look"); existing names are the user's and stay.
   - `--fitcheck`: no wrap at 1300 and no SCROLL at 1360 x 1000.
4. Tests at the end: selftest 17/17 (40 s), uitest 56 checks: 54 + 2 fixed (one expected "80 %", one timing) → all pass.
5. Next: a **Fable review** of v1.9.10 (bridge split, sandbox, UiTestMode, UI rules); desk tests L1–L4.
6. **Dongle link lost (2026-11-23 and 2026-11-25):** the dongle stayed plugged in but the keyboard stopped talking to it;
   replugging the dongle, switching the keyboard off/on and Fn + Esc (held 10-15 s) did not help, only the cable did.
   Both times the dongle first dropped off USB (HID error 1167) while the keyboard slept - never in 86 other wakes.
   23 Nov the battery was low (3.73 V), 25 Nov it was not (3.92 V), so the battery alone does not explain it; the
   battery model's "0% = 3.73 V" came from the 23 Nov run and may be wrong. **User, 2026-11-25: the battery was probably not empty on 23 Nov - the keyboard kept going dark because the
   link was lost.** History agrees: at 23:21 it read 3.74 V and the keyboard's own % said 39 %, and the voltage had stayed
   flat at 3.73-3.79 V for ~10 h before (no end-of-charge plunge). So `BatteryMath`/`BatteryLearn` `Empty` = 3730 is
   most likely too high and the 23 Nov "run ended with the keyboard switching off" must not teach the last band. To do
   (implementation phase): drop that run from learning, lower/unset the 0 % point until a real run-down is seen
   (keyboard dark **and** no `03 81 03 00 00` link-down / no link loss logged). Bridge now logs link diagnostics (dongle's
   device-info reply when it changes, no battery answer over the dongle for 90 s, dongle plugged in / removed). Next:
   check firmware and re-pair in Armoury Crate inside a VirtualBox VM (keeps the PC clean).
   **Re-pair tool (user, 2026-11-25):** https://github.com/GG-GhostGaming/Asus-pairing-utility-tool - said to be tested
   on a Claymore II. **Verified 2026-11-25: it re-paired the user's keyboard and dongle.** Its exe shows an ASUS-style
   window, so it may be ASUS's own pairing utility repackaged (unverified - maybe a tool ASUS once shipped / dropped
   from Armoury Crate). Next: port its pairing commands natively into the app (Device page "Re-pair dongle"): capture
   the tool's HID traffic with USBPcap in the ArmouryLab VM (keeps the PC clean), check the repo's licence / whether
   the exe is ASUS code we may not copy - re-implement from the captured protocol only, like the rest of the driver.
   **Firmware (user, 2026-11-25, for later):** Armoury Crate in the VM found no new firmware, but the user suspects it
   did not check thoroughly, and thinks the firmware date ASUS shows is wrong. Later: compare with the ASUS support page
   for the Claymore II (firmware downloads) and with what our app reads (keyboard 30.93.04, dongle 2.00.04, numpad
   2.00.03); recheck in the VM with the dongle attached too.
   **Done 2026-11-25 (Armoury Crate VM session, details in `docs/armoury-crate-findings.md`):**
   - **Pairing tool:**
     - `PairingTool.exe` carries a valid ASUSTeK signature, so it is ASUS's own tool. The repo has no licence, so we
       don't copy or ship it.
     - It was run under USB capture with the cable and dongle in the VM: "Pairing completed", and the keyboard linked
       over the dongle afterwards.
     - The protocol (`FA 00 D6 A5` unlock, `FA 20 00/01/02/03/04/05/06`, `FA`) is in `docs/protocol.md` → "Dongle
       pairing".
     - Reference: https://github.com/GG-GhostGaming/Asus-pairing-utility-tool (ASUS Pairing Tool 1.2.0.0, UI 1.00.12).
   - **Firmware:**
     - Armoury shows keyboard 30.93.04, keypad 2.00.03 and dongle 2.00.04 (dongle only in 2.4 GHz mode).
     - Update Center lists **only** "Device Firmware 30.93.04 (2023/01/03)", with no dongle or numpad row, and says
       "up to date". One of two online checks failed ("Unable to retrieve updates").
     - The 2026 dates there are Armoury's module install dates.
     - ASUS offers no stand-alone firmware download; updates go only through Armoury Crate, on the cable.
     - Nothing was flashed.
   - **Proposed, needs the user's OK (not built):** Device page "Re-pair dongle…" — cable + dongle plugged in, our own
     HID code runs the captured sequence.

### Armoury Crate parity — missing features (found 2026-11-25, `docs/armoury-crate-findings.md` section 4)
Armoury's driver DLL + captures (2026-11-25, `docs/armoury-crate-findings.md` sections 4 and 7): **hardware macros with
per-step delays (ms) are written into the keyboard** (`53`, verified on the wire; Armoury always sends play mode
`51 18 01`); hardware remap targets verified: key, mouse left/right, media; Windows shortcut / text / website / app are
software (key disabled). `43` = key-event report on/off; `51 37` = unknown fourth power setting. Queued desk test:
press a key with a hardware macro with no software running.
Each needs the user's decision before it is built:
1. **Hardware key remap on the keyboard** (`51 20 key 00 target` + `50 55`, verified for Disable/Default).
   - It works without our app and on other PCs.
   - Today we remap in software only.
   - Next: try key → other key targets on the cable (desk test).
2. **Re-pair dongle** (protocol verified, see above).
3. **Low-battery lighting alert level** (`51 3A`, Never / 25 % / 50 %, verified). It was dropped in M4 because no
   command was known.
4. **Import an Armoury `.rog` profile** (format verified: base64 of URL-encoded JSON; lighting / indicator / power map
   directly). Export to `.rog` only if wanted.
5. **Mouse buttons as a key action** (Armoury "Mouse function"; ours has key / combo / media / text / run / disabled).
6. **Block Alt + Tab / Alt + F4** while gaming (Armoury "Gaming mode"; no HID command seen, so it is software — our hook
   could do it).
7. **Wake handling idea (bug "wheel / profile laggy after wake"):**
   - Over the dongle, Armoury listens for the link-up event `03 81 03 00 01`, starts querying ~6 s later and sends
     nothing on wake.
   - Status queries don't keep the keyboard awake.
   - Try: wait for that event, and don't push frames / settings in the first seconds. Unverified with our bridge.
8. Not planned: firmware flashing (risk; Armoury only), Aura Sync (we use OpenRGB), Armoury macros (stored on the PC).

### v1.9.11 (started 2026-11-25) — implement the Armoury Crate findings
User: "Implement everything we found. Where our way is better it can stay. Especially the dongle wake code must be
replaced by Armoury's way — maybe ours breaks the connection." Honest status: **not proven** that our traffic caused
the two pairing losses (23 / 25 Nov; both began with the dongle dropping off USB while the keyboard slept, never in 86
other wakes; we never send `FA`). Copying Armoury is still the safest change.
1. **Dongle link handling like Armoury (priority):** listen for the dongle's `03 81 03 00 01` (link up) / `03 81 03 00 00`
   (link down, byte unverified, logged) on the vendor interface; while down send nothing (no queries, frames, settings,
   reconnect loop); after link-up wait ~6 s before querying / drawing; nothing extra on wake. `12 00` reply byte [12]
   (`FF` / `01`) stays as a fallback. Link diagnostics logging stays.
2. **Re-pair dongle** button (Device page), from `docs/protocol.md` "Dongle pairing" only; cable + dongle plugged in.
3. **Hardware key remap** `51 20 key 00 t1 t2` + `50 55`.
4. **Hardware macros** `53` + `51 18 01` + `50 55` (simple press / release + delay macros; ours stay for the rest).
5. **Low-battery lighting alert** `51 3A 00 00 p` (Never / 25 % / 50 %) as a UI setting.
6. **Mouse buttons as a key action** (software).
7. `.rog` import (user decision).
8. Gaming mode: block Alt + Tab / Alt + F4 via our hook (user decision).
9. **Battery 0 % point:** 23 Nov was a link loss (3.74 V, keyboard said 39 %), not an empty battery. `Empty = 3730` is
   too high; drop that run from learning; only a real run-down (keyboard dark, no link loss logged) counts.
10. Not planned: firmware flashing, `51 37`, `51 31`, `41`.

**User decisions (2026-11-25):**
- Hardware remap / macros: **per-key toggle**. Software stays the default. A key gets "Store on the keyboard (works
  without the app)" when its action fits: one key, mouse L/R, media, disable, or a simple press / release + delay macro.
- Re-pair dongle: **build it**, with a warning and a confirm step. It is not run on the real keyboard until the user
  tests it at the desk.
- `.rog`: **import + export**.
- Alt + Tab / Alt + F4 block: **yes, per profile / app rule** (two checkboxes).

**Status (2026-11-26):** all of items 1–9 are built (`docs/DEVELOPER-MAP.md` 5r). Desk tests M1–M11 are queued in
`docs/desk-tests.md`. M1 (dongle sleep / wake) is the most important; M4 (re-pair) only with the ASUS tool at hand.

**Pcap check (2026-11-25):** `dongle-session1.pcap` has `03 81 03 00 01` (up) twice and `03 81 03 00 00` (down) once.
So the "down" byte is `00`, seen once. The rest of the report is zeros, and it starts with `03` like the numpad event.

### v1.9.9 work log (started 2026-11-25)

Open items carried over from v1.9.8 (handoff). Work in batches; the user says when to run desk tests.
1. **Desk tests J2–J18** (`docs/desk-tests.md` block J) + the **overnight sleep check** (`battery-history.csv`, expect
   about 1 % per night). Not yet seen on the keyboard / screen: J6 link quality, J8 battery learning, J16–J17 Lock me
   in, J18 chart hover.
2. **Wake lag (v1.9.8 item 6, paused):** after sleep the wheel needs ~20 s and the lighting comes back laggy. The
   bridge log line "Keyboard answers again n s after input came back" measures it - collect a few values first.
3. **Clear the keyboard's stored macros by command (research):** find a command in ASUS / OpenRGB code so users don't
   need Fn + Esc for the "a key presses twice" case. Unverified until tried on the keyboard.
4. **Fitcheck:** 3 pre-existing wraps on Device › Overview at 1300 px (v1.9.8 item 19 note).
5. **Battery drain rate:** the last charge went ~2x faster per awake hour (likely the testing). Check Device › Battery
   "Dropping" on a normal day and whether the learned model (4 runs, 23 h awake) holds.
6. **uitest flake:** once, right after the selftest, "header: profile switch applies + sticks" failed (clicked 2,4,2 ->
   keyboard stayed 4) and a null error was thrown at `tools/uitest.ps1` line 54; rerun was clean.
7. **Lag on the dongle (v1.9.8 item 5):** not reproduced; only if it comes back - note when and A/B with `RELEASE 1`.

#### v1.9.9 work notes (user notes from 2026-11-25 on)
8. ✅ (built 2026-11-25, K3–K5) **Bridge crashed 2026-11-25 ~01:45** (user). Found: no crash or error in the bridge log
   or Windows' logs; its last line was 01:45:58 and at 01:46:19 the Claude desktop app updated itself (its ssh.exe hung
   and was closed). The bridge had been started at 00:28 by `install-simple.ps1` from a Claude tool shell, so it was in
   that app's process tree and was closed with it - not a bridge bug. Fixes (user): the app starts the bridge whenever
   it isn't running (every app start, also from the tray); "Start again" button next to "Service not running" on the
   sidebar card; the app also restarts it by itself (only when no bridge process runs; 3 tries, 30 s apart).
   `install-simple.ps1` now starts the bridge through the sign-in task. Bridge/app started via the task = not a child.
9. ✅ (built 2026-11-25, K1–K2, J10) **F-row looks** (user picked from a preview): focus mode on, nothing started = all 12
   keys breathe together (3 s, "B"); paused = the lit keys dim and a bright spot sweeps over only the still-lit keys
   and back (3 s, "E"; one lit key breathes).
10. ✅ (built 2026-11-25, K6–K8) **Lock me in "does nothing" in Edge** (user). Found on the test PC: Lock me in was on but
   the list was **empty** (`LockApps: []`), which locks nothing, and it only locks during a running focus session.
   Fixes: a state line on the Focus page (off / list empty / waiting for a running session / working now); a 2 s check
   so a program already in front at Start is caught too; bringing the allowed program back joins the front window's
   input when Windows refuses (no admin); an allowed window is searched when none was in front yet. User: Edge was the
   **allowed** program. The app log shows one "back to work" at 01:04:58 (so the list was not empty then); why the list
   is empty now is unknown (no code path found that clears it) - watch for it. Possible causes of "nothing happens"
   that v1.9.9 covers: another program already in front at Start (only changes were watched), Windows refusing to
   bring Edge back from the background, no Edge window remembered yet. Desk test K7 with Edge (`msedge.exe`) allowed.
   User (2026-11-25): they removed Edge themselves because no banner showed. Wanted: with Edge allowed, **minimising**
   or **closing** Edge must warn too and bring Edge back. Built (K9–K11): the empty desktop (explorer `Progman` /
   `WorkerW`), no window in front or a minimised window in front = away; all allowed programs closed = start the last
   one seen again (full path remembered, else the name via App Paths), at most every 20 s. explorer.exe otherwise stays
   allowed (user: File Explorer for dragging / uploading files; Edge's file picker belongs to Edge anyway).
12. ✅ (built 2026-11-25, K12–K13) **Lock me in banner never showed** (user: "only Edge comes back"): it hid the moment the
   allowed program came back. Now it stays 4 s after that (8 s otherwise). The app itself is allowed on purpose (user: ok).
13. ✅ (built 2026-11-25, K14) **No scrolling anywhere at the default window size** (user: Lock me in was hidden at the
   bottom of Focus; "we shouldn't use scroll for anything, fit the default height"). `--fitcheck` now also lists
   pages / tabs taller than the window (`SCROLL` lines, window 1360 x 1000). Found 7: Focus +453, Settings › General
   +664, Device › Battery +279, Lighting › Presets +206, Keys & groups +62, Battery lights +69, Macros › Keys +34.
   Changes: Focus = 2 tabs (Timer: timer + durations / auto-start | Lock me in + history; Settings: look and alerts |
   sounds + flash + timer keys - user moved durations and timer keys, 2026-11-25);
   Settings = General in 2 columns + a new **Backup** tab (backup + Google Drive); Device › Battery = Now + Charges |
   reminder + replacing, chart below (150 px), Charges list newest 4; Lighting › Presets = effect | ripples + lock-key
   lights; Keys & groups = Groups | Coloured now side by side; Battery lights = gauge | indicator; the map on Lighting
   and Macros 260 -> 205 px high (still the same on every tab). Result: no SCROLL line at 1360 and 1300 wide.
   Paragraph hints in the new narrower columns wrap on purpose (`Tag="wrap"`, also `Ui.Sub` / `Ui.Foot`); only the 3
   old Device › Overview wraps are left (item 4). uitest follows Backup to its tab.
14. **Seen on Device › Battery (2026-11-25 05:xx):** "Dropping ~13.5 % / h" while the charges list says ~1–2 % / h -
   probably a short window after a jump in the voltage estimate; watch it with item 5.
11. uitest/selftest flake seen again: a selftest run right after install + app start failed 14 checks; rerun all passed
   (same pattern as v1.9.8 item 6 in the handoff list: give the bridge / app a few seconds after a restart).

### Found by the user on the keyboard (2026-11-13, after the wheel test)
Target in brackets (confirmed by the user 2026-11-13, see the v1.5 plan).
- **Bug (big) [v1.5]:** M1–M4 still run their built-in media functions (mute, play/pause, …) as well as their macro
  / default job. The keyboard's own consumer keys must be held back for M keys that have a job, like the wheel's
  volume keys. **Fixed and verified on the keyboard (wired, 2026-11-13):** M1 = previous track, M2 = next track,
  M3 = play/pause, M4 = mute; held, the keyboard repeats them. While any M key has a job, media keys (VK 0xAD–0xB7)
  not sent by the bridge are held ~100 ms and dropped when an M key with a job was pressed within 150 ms or is still
  held; otherwise sent on. Tested: M1 / M2 macros, M3, M4 pressed and held → no media action; M2 without a macro →
  next track.
  Still to test: dongle; Fn-row media keys.
- **M keys' default job [v1.5, user decision 2026-11-13]:** an M key without a macro must do NOTHING (no media
  function) unless the user picks it: the app offers "Keyboard's own (previous track / next track / play-pause /
  mute)" as a choice per key, and shows the key's real state instead of "Default".
  **Built (not committed):** bridge treats M1–M4 without an entry as `none` (media key dropped), `M1 = own` lets the
  keyboard's function through; editor shows "Nothing (no macro)" / "Default (next wheel mode)" / "Keyboard's own (…)".
  selftest 20/20, uitest 23/23. With "Macros and remaps" off the M keys are stock again. **Keyboard test queued:**
  M1/M2 without a macro → nothing; one M key set to "Keyboard's own" → its media function.
- **Bug [v1.5]:** switching the macro action type (e.g. text → key, key → text) keeps the old text in the value box;
  it should be empty or show that key's current value for the chosen type. **Fixed (not committed):** the box shows
  the saved value of the picked type, else empty.
- **Bug / check [v1.5]:** the ripple setting is stuck to the profile (ripples are part of a profile's lighting since
  v1.4) — **User decision 2026-11-13: stays per profile**, with a clearer UI (to be designed with the UI choices).
- **Pages [v1.5]:** a left-side page either always shows the keyboard map or never — no map coming and going when
  switching inner tabs. Follow-up from the user: the inner tabs go at the top of the page, and the keyboard map is
  always visible on Profiles and Keys & macros (it stays put while switching tabs).
- **Better keyboard map [v1.6; rename + battery on Profiles: v1.5]:** a better-looking map, maybe a 3D view of the real device. Rename the "Keyboard" page to fit its content (battery, power, layout, checks). The battery
  indicator stays on the battery tab but also appears on the Profiles page.
- **Lock-key lights [v1.6]:** option to light Num Lock / Caps Lock / Scroll Lock in a chosen colour while they are
  on. It overrides every lighting layer, fixed key colours included; while it's on, those keys can't get a fixed colour.
- **Keyboard preview look [v1.6]:** a nicer keyboard view, with a few view styles offered as an option (see the
  review's dark keycaps with under-glow).
- **Key groups [v1.6]:** split the keys into groups — WASD, numpad, Ins/Home/PgUp block, number row, F keys, arrows,
  … — each a separate group, plus custom groups. Groups can be used by fixed colours (single keys or whole groups) or
  as a separate feature; design to be decided.
- **Installer [v1.5]:** a real installer (.exe or .msi, whichever fits a per-user, no-admin install — research) and a
  standalone working zip (portable). **Done in v1.7** (Inno Setup wizard + portable zip, see v1.7).
- **App theme [v1.6]:** follow Windows, always dark, and a few nice colour presets.
- **Battery charging limit [later, after the user buys a new battery]:** check whether the firmware has a charge
  limit (e.g. stop at 80 %). Research/probe only; never flash firmware.
- **Publishing [v1.5 research]:** research the ethical and legal side of publishing to the public (trademarks "ASUS" /
  "ROG" / "Claymore" / "Armoury Crate" in the name and docs, protocol re-implemented from public SignalRGB / OpenRGB /
  ASUS WebHID code and their licences, warranty / liability wording, privacy of the key hook). The repo stays private
  until the user decides.

**Decided (2026-11-13):** the fork was merged (above); the UI stays WPF and follows the review's mockups; open
review items go to v1.6 — see "v1.5 plan" above.

## Requested goals (added 2026-11-12)
- **Wake from sleep:** the keyboard must come back reliably after the PC resumes, also when "black on sleep" is
  turned off in the app. *(done: the bridge reopens the keyboard and re-sends the lighting on resume — tested with
  a simulated resume message; a real sleep/wake test is still to do)*
- **Startup timing:** a setting for when Claymore II Control starts after sign-in. *(done: Settings → Off / right after
  sign-in / after 5–60 s, via a per-user sign-in task, no admin; installer uses the same task)*
- **Every important setting in the app:** no setting should require editing the settings file. *(done for current
  settings: added numpad side, effect smoothness (fps) and Visor beam width; keep this rule for new settings)*

- **Keyboard after sleep with "wake the computer" disabled** *(future)*: Windows leaves the keyboard suspended
  after waking (dead until replugged; confirmed: enabling wake fixes it). Find a way to make the keyboard reconnect
  by itself — e.g. a USB re-enumeration/reset of the Claymore after resume — and offer it as an **option in the UI**.
  Research first whether this is possible without admin rights (principle 2); if it needs admin, present the
  trade-off. Meanwhile the bridge no longer freezes when the keyboard stays suspended.
  **2026-12-06 (AD6):** only the cable is affected; on the dongle the keyboard links again by itself with wake off.
  Written in README (sleep section + Known limits) and CLAYMORE-II-FINDINGS.md.

## Notes from testing
- OpenRGB's window must start after the OpenRGB service has finished detecting devices (a few seconds after boot),
  otherwise a Visual Map layout can load without the keyboard. On the test PC the OpenRGB sign-in task waits 15 s.
- Settings sent to OpenRGB must be saved and read back (fixed: a removed-then-added keyboard was only in memory).

## Requested goals (added 2026-11-12, after v1.1) — placed in M3/M4 above
- Permanent key RGB that nothing overrides → M4.
- RGB and macro profiles by game/app → M4.
- Onboard memory: switch + edit (macros and RGB) + sync with the keyboard's memory → M3.
- Armoury Crate's battery indicator that follows the RGB setup (not the percentage) → M3.
- Fn+F12 fast-charging / USB-hub mode from the app (the user's F12 key is broken) → M3.
- Examine the latest firmware / drivers freely to find these commands → M3 research.

## Requested for M4 (added 2026-11-12, during the v1.3 review)
- **Fixed colour from the macro editor:** when creating or editing a macro for a key, the Macros page must also
  offer "fixed colour for this key" (enable it and pick the colour there), so a macro key can be marked in one
  step. It uses the same permanent-key-colour store as painting on the preview.

## Open questions (decided when the milestone starts)
- **M1 (decided):** the keyboard joins OpenRGB as a built-in **E1.31 device** (21 x 7 grid, 147 LEDs) that the app
  sets up through OpenRGB's settings channel — vanilla OpenRGB, no plugin, no admin. Our bridge keeps driving the
  keyboard (numpad side, ripples, macros). Native OpenRGB support and an OpenRGB plugin were considered and not chosen.
- **M3:** needs protocol research (what Armoury Crate sends to the keyboard; onboard memory layout; battery-indicator and
  Fn+F12 mode commands). Allowed: reading/decompiling Armoury Crate packages, firmware images and drivers, OpenRGB/SignalRGB
  sources. Not allowed: anything that needs admin rights on the user's PC (e.g. installing a USB capture driver) without asking
  the user first, and never as part of the app. Firmware is only examined, never flashed, unless the user decides otherwise.
- **M4:** per-app profiles mean macros become part of a profile set (v1.1 decision kept profiles lighting-only) — decide the
  model at M4 start. Foreground-app detection must stay light (event hook, no polling-heavy loop) and local.

## Known limits
- OpenRGB 1.1's Kingston Fury DDR5 driver caps RAM animation at ~10 fps (fixed 10 ms waits per register write);
  see `docs/openrgb-kingston-fury-report.md`. Not part of this app, but affects cross-device effects.

## Queued user notes
- 2026-11-26 (user): clicking a Home card's title opens its page / tab (Battery → Device › Battery, Macros → Macros & Wheel, Focus Timer → Focus, …), and it must be easy to notice that titles are clickable (e.g. a › after the title, hover underline / accent colour, hand cursor).

- **Measured 2026-12-06: the keyboard does NOT accelerate** (~18 steps a turn at any speed); v1.24.2 dropped our multiplier (see DEVELOPER-MAP "Wheel steps").
- 2026-11-26 (user): numpad wheel acceleration. The keyboard's own default wheel speeds up (a fast turn changes the volume in bigger steps); our wheel modes only do a fixed step per notch. Add speed-dependent steps (e.g. by time between notches) to our wheel actions. Check first on the keyboard how the built-in behaviour feels (unverified how it works).
- 2026-11-26 (user): Focus history: pick any date / date range (not only this week / last week), and show the minutes actually focused (e.g. "23 min") instead of "23 of 25".
- 2026-11-26 (user): Windows notification light: a keyboard light (flash) when a Windows notification arrives.
- 2026-11-26 (user): Google Drive backup natively, with only a browser sign-in (no Google Cloud / API client setup for the user; today it needs the owner's Google client, docs/google-drive-setup.md). Research how to do this without shipping secrets; ask the user before deciding.
- 2026-11-26 (user, bug): after boot the app opens its window; it should start in the tray only (check the sign-in start entry passes --tray: StartupManager tray Run entry / task).
- 2026-11-26 21:35 (user, bug): lights stuttered / went and came back, pressed keys stayed stuck; only unplugging and replugging the dongle fixed it. Log: from 21:24 the radio link was bad (link_lost 35-60 % of status checks, the dongle's device-info flapped between keyboard fw 30.93.04 and empty every few seconds), then a link drop at 21:35:23 (logged as 'switched off', wrong here: a lost signal looks the same). Unverified causes: (1) radio interference / distance / dongle in a USB 3 port (stuck keys = lost key-up reports); (2) our own traffic over a weak link (a frame every 1 s + a status query every 3 s) making it worse; (3) the bridge's keyboard hook (macros) stalling. To check: dongle on a USB 2 port / extension near the keyboard; when link_lost > 20 % the bridge sends fewer frames (send only on change, fewer queries); log the hook's slowest callback; 'switched off' wording should become 'switched off or signal lost'. In use at the time: focus mode (keyboard never sleeps), macros on, profile 1 with the Type heat effect (a new frame on every key press = most radio traffic exactly while typing; supports cause 2). Test: same typing with a static colour vs Type heat, watch link_lost. Setup (user): the dongle sits 5 cm from the keyboard on ASUS's own boxed USB-C cable + USB-C-to-A adapter, so distance / a bad extension is ruled out; cause 2 (our traffic: frames on every key press with Type heat + queries) is now the main suspect, cause 3 next.
- 2026-11-26 (user): exiting the app from the tray must also stop the bridge - no bridge quietly running in the background after the user quits (today 'App closed by the user' leaves the bridge running). Decide with the user: Exit = app + bridge off (lights handed back to the keyboard's onboard profile) until the next sign-in or app start.
- 2026-11-26 (user, privacy): turning on Type heat showed keys already lit from before. Code check: the hook adds heat only while the effect is heatmap (Bridge.Hook.cs ~181) and ripples only while ripples are on, but the heat values (heatVal/heatTime, memory only, one number per key position, no order, never on disk) are not cleared when the effect is switched off, so heat from the last time it was on shows again (slow speed = slow cooling). Fix: clear heat (and ripples) whenever the effect / ripple mode changes or the effect is turned off; check that nothing else keeps per-key counts while no effect needs them (KEYS for the Keyboard check window only while that window is open).
- **P1 (user, 2026-11-26): the stuck-keys / lost-link incident must never happen again - code-side safeguards first thing next session:**
  1. Dongle traffic cap: frames over the dongle at most ~15/s (reactive effects like Type heat / ripples batched), no resend of an unchanged frame more often than needed to keep the keyboard awake; status queries every 10 s instead of 3 s while typing.
  2. Back-off on a weak link: link_lost > 20 % or the device-info reply flapping -> frames down to ~2/s and queries paused until it is clean for 30 s; log it.
  3. Stuck-key guard: on dongle link down / link back up / reconnect, send key-up (SendInput) for every key our hook still sees held, so Windows never keeps a key pressed.
  4. Hook watchdog: measure the hook callback time; nothing slow may run inside it (queue work to another thread); log the slowest.
  5. Desk test afterwards: 10 min typing with Type heat + focus mode + macros on the dongle, link_lost must stay < 5 %.
- 2026-11-26 (user doubts the link is that bad - agreed): 'link_lost' is NOT a radio measurement. It counts a status query (any 00 12 .. write) as lost when no 00 12 reply came before the next query >= 1 s later. It can't tell a weak radio from the keyboard dropping our question while busy with our light packets, or the dongle answering for the keyboard (keyboard fw empty in the reply). The keyboard reports no signal strength. To do: (a) static-colour vs Type heat test of link_lost; (b) pause frames ~100 ms around each status query and count only queries sent with no frame in flight; (c) log which query (00 12 00 / 01 / 02) goes unanswered; (d) rename the UI rating to 'answer rate' unless it proves to be radio quality. The P1 key release now runs only on real dongle link down / up events (not on a reply with empty keyboard fw).
- **Result 2026-11-26 22:08 (desk test, dongle 5 cm away):** static colour, focus off, normal typing for 5 min -> link_lost 0 % of 20, link_ms 8. Type heat (with the 15 fps cap) the same way -> 21-40 %. So the 'lost' answers are our own light traffic colliding with the status questions (the keyboard drops them while busy), NOT the radio. Likely the same overload made the keyboard lose key-up reports in the 21:35 incident (unverified). Next: (1) on the dongle, reactive effects (Type heat, ripples, focus F-row) at ~8-10 fps and no frame within ~150 ms of a status query; (2) count a query as lost only when no frame was in flight; (3) weak-link back-off then only on real link events; (4) rename the UI rating to 'answer rate' or drop it.
- **Done 2026-11-26 (late v1.9.11):** dongle traffic cap 15 frames/s; 150 ms without frames after each status question and questions wait for a quiet 100 ms (max 5 s) -> Type heat 5 % unanswered (was 21-40 %), static 0 %; no slowdown on unanswered questions (they were our own traffic, user saw no missing lights); held keys released on real dongle link down / up; slowest hook call logged; second '--tray' copy no longer opens the window at sign-in; tray Exit stops the bridge too (APP QUIT: keyboard gets its onboard lighting back). Still open from the notes above: heat / ripple memory cleared on effect change, 'switched off or signal lost' wording, the link rating label.
- 2026-11-26 22:35 (user: our voltage estimate and the keyboard's % differ a lot again): keyboard 89 % on the dongle while the voltage reads 4.20-4.28 V for hours (our curve puts 100 % at 4.11 V -> shows 100 %). battery-history.csv (6730 dongle readings on battery): the same keyboard % reads very different voltages (89 %: 4.07-4.38 V; 99 %: median 4.34 V), lower % stay ordered (80 % ~4.05, 70 % ~3.95, 56 % ~3.81, 43 % ~3.78 V). Likely cause (unverified): the voltage is measured UNDER LOAD and the load is our lighting - tonight Type heat leaves most keys dark (little current -> high voltage), on earlier days bright effects pulled it to ~4.11 V when full. So no single 'full' voltage fits. Options to decide with the user: (A) move 100 % back up (~4.30 V) - bright effects then show a full battery as ~80 % again; (B) log the frame's average LED brightness with every history row and correct the voltage for the load (needs a few days of data); (C) trust the keyboard's % and show the voltage estimate only as a rough extra or drop it.
  - Plan (user, 2026-11-26): do this after the weekly limit reset. The user will drain the battery once fully (for our battery learning and the keyboard's own). Before that run, add (B)'s brightness logging to battery-history.csv so the run-down records voltage, keyboard % AND lighting load together; then decide A/B/C from that data.
- 2026-11-26 (user): lag on key combos (e.g. Ctrl + arrow), not on single keys, on the dongle with Type heat. Checked: the hook logged no slow call (>= 15 ms) and Ctrl / arrows are not macros (Translation set: PageUp/Down, Home, End, Insert, M1, M2), so not our key handling. Suspects: our light traffic (each press = a Type heat frame) or the program itself. Test later: same combo with a static colour, and in Notepad. If it's our traffic: no frames while a modifier (Ctrl/Shift/Alt/Win) is held, or a lower frame cap while typing.
- 2026-11-27 (user): Focus: pressing Skip (M2 = focus:skip) should start the next phase right away, whatever the auto-start option says (the option only covers phases that end on their own).
- **Done 2026-11-30 (late v1.9.11, after the limit reset):** Home card titles are links (› after the title, hand cursor, accent + underline on hover, tooltip "Open …"; not while editing Home); wheel acceleration for scroll / sideways scroll / brightness (notches < 45 ms apart = 3 steps, < 100 ms = 2; zoom and Shortcuts stay one per notch; unverified against the keyboard's own volume feel); Focus history: date picker + click a day on the chart for its sessions, sessions show "23 min"; Skip starts the next phase at once; Type heat memory cleared as soon as another effect is chosen; no key release on link up (the wake key is really held); link wording "keyboard off or out of range"; rating renamed "Answers" (Good < 15 % / Fair / Weak >= 40 % unanswered, explained as not a signal reading); battery-history.csv gets a "light" column (average lighting 0-100, -1 = onboard) for the run-down. Still open: Windows notification light, Drive with browser sign-in only, combo-lag test, voltage A/B/C after the run-down.
- **Done 2026-11-30 (v1.9.13):** Windows notification light (user: "customizable in any way", may own the logo, use both logo LEDs, own tab). Research: the unpackaged app CAN read Windows' notification list (access Allowed, tested), only the change event needs a package, so the app watches the notification store's file time and reads the list on change (~0 CPU, 0.1-0.3 s delay). User decided: detection runs in the app (tray), not the bridge. Lighting › Notification Light: 9 effects for the 2 logo LEDs (two-colour ones use left / right), colours, speed, brightness, duration, Try it; reminder (off / until I use the PC again / until cleared in Windows) with its own effect; stay dark in full-screen games / presentations; optional wake from the sleep timer; per-app Normal / Own look / No light; ROG Logo "own look" (the lighting never shows on the logo). Only the sending app's name is used, never the text. Unverified on the keyboard: both logo LEDs / left-right order, Do not disturb detection (desk tests N1-N8).
- 2026-11-30 (user decision): Google Drive backup stays "owner's Google client + browser sign-in for users" (option chosen over the Google-Drive-for-desktop folder). Google requires a registered client for any Drive access; the owner creates it once (docs/google-drive-setup.md) and it ships in the app. To do with the user: create the client, put it into `DriveBackup.cs`, run the test list.
- **Done 2026-11-30 (v1.9.13):** the owner's Google client is built into releases from the git-ignored `Services/DriveClient.local.cs` (user: no secret in git); Connect + Back up now passed on the owner's PC. The app stays in Google "Testing" (owner = test user, sign-in lasts 7 days) until v2.0 gives it a public home page + privacy policy for Publish. Notification light colour rows follow the effect (1 / 2 / none colours, two-colour presets) + reminder Try it.
- **Done 2026-11-30 (v1.9.14):** Kaan's open PR #3 (security hardening, from 2026-11-24, no longer mergeable after the bridge split) applied by hand: link launch ignores other switches, safe backup restore, updater name / URL / checksum checks, one-line ini values, OpenRGB packet cap, exclusive bridge ports (DEVELOPER-MAP v1.9.14). PR closed with a note.
- **Done 2026-11-30 (v1.9.14):** Notification Light is opt-in per app: by default no app lights the logo; only apps the user turns on by hand in the Per App list do (today every notification lights it unless the app is set to No light). Built: seen apps are remembered, Add App… picks from the Start menu (desk test N11).
- **Done 2026-11-30 (v1.9.14):** when an app in the Per App list has its own look, give that row its own Try it button (like the main Try it).
- ~~2026-11-30 (user decision): the Google token server will run on Cloudflare Workers (free plan, `*.workers.dev` HTTPS address, no DuckDNS needed); the secret lives only in the Worker's secret variable. Not built yet; needs the user's Cloudflare sign-in.~~ **Dropped (owner, 2026-12-06)** after checking Google's desktop-app guidance: no token server.
- 2026-11-30 (user): Fable review for more holes like PR #3 + general optimization, read-only, report in docs/review-2026-12-fable.md (prompt given in chat; the user opens the Fable chat).
- **2026-11-30 (user decisions on the Fable review, asked one by one):** all answers are in "Next versions" at the top (versions v1.9.15 - v2.0, later, not doing).
- 2026-11-30 (user, future; planned as v1.11, see "Next versions"): language option in the app (Settings) + translations: the most widely spoken languages and Turkish. Exact language list to decide with the user (candidates: English, Chinese, Hindi, Spanish, French, Arabic, Bengali, Portuguese, Russian, Japanese, German + Turkish). Needs all UI texts moved to resource files first; check that translated texts still fit at 1300 (fitcheck) and the tray / toast / installer texts too.
