# Claymore II Control — developer map

A guide for whoever continues this project (normally Claude Opus; a stronger model reviews once in a while).
Read `CLAUDE.md` (rules), `ROADMAP.md` (goals, decisions) and this file before changing code.

## 1. How the pieces fit

```
OpenRGB (optional) --E1.31 UDP 5568--> ClaymoreIIBridge.exe --HID--> keyboard
Claymore II Control app <--named pipe ClaymoreIIControl-<SID> (requests + EVENT pushes, v1.10)--> bridge
app --writes--> ClaymoreIIBridge.ini, Onboard.ini, Apps.ini, Profiles\preset-NN.ini, Macros\macros-NN.ini (+ index.ini) --watched--> bridge
```

- **Bridge files (v1.9.10):** one `static partial class ClaymoreIIBridge` in 8 files (v1.9.11): `ClaymoreIIBridge.cs` (entry,
  key tables, Win32 HID, log, battery history, Main), `Bridge.Keyboard.cs` (reports in, onboard, indicator finder,
  open / write with time limits, the `Sandbox` keyboard, link quality), `Bridge.Numpad.cs` (learner, wheel, notes,
  key counts, power queries), `Bridge.Settings.cs` (ini, profiles, looks, app rules), `Bridge.Effects.cs` (everything
  that draws), `Bridge.Loop.cs` (main loop, control port, E1.31, power window), `Bridge.Hook.cs` (key hook, macros), v1.9.11 `Bridge.Hardware.cs` (hardware key jobs, dongle re-pairing).
  Build with `csc … bridge\*.cs` (build.ps1). Static fields with initialisers must not read a field of another file.
- **The bridge is the product.** It runs all the time, owns the keyboard and renders every frame.
  The app is only a settings editor and preview; closing it changes nothing.
- **Settings travel through the .ini file**, not through the control port. The app debounces writes
  (`Set` → `FlushPending`), the bridge picks them up within a second (`LoadSettings`, by file time).
  The control port is for live things only: status, the preview frame, onboard actions, the indicator test.
- **Two modes, one render path.** `base = effect | static` is standalone; `base = follow` uses the last
  21 × 7 grid OpenRGB sent. Everything else (ripples, battery gauge, indicator bars) is drawn on top in
  `Render()`, so every feature must work in both modes. Test both before calling something done.

## 2. Frame pipeline (bridge, `Render()` then `SendKeys()`)

1. Base colour per light: OpenRGB grid cell, static colour, or `EffectColor(x, y, t)`.
2. Ripples blended over it.
3. Battery gauge (F1–F10 or Esc) overwrites its keys.
4. Fixed key colours (`[fixed]`) overwrite everything: the last layer.
5. `SendKeys`: 108 keys + up to 12 extra LED ids in one 120-slot frame (8 HID packets).

"Lights" = the key table (108 entries, order of `KEY_NAMES`) followed by `BARS` indicator bars. Positions come
from `Positions()`. The same order is used by `FRAME` and the app's preview (`KeyboardLayout.Names`, then
`IndicatorBars`). **If you add a light, change both sides.**

How the effective settings are built (`LoadSettings`, once a second, when the front program changes and when the
keyboard reports another active profile): main ini (mode 0) -> the profile in use, `Slots\<n>.ini` (mode 3: lighting
keys + `[macros] set`) -> for a v1.3-style rule its look (mode 1) -> the macro set replaces `[keys]` (mode 2).
Profile in use = the app rule's `slot`, else the keyboard's active profile (`12 00` byte 11, queried every 3 s),
else `[profiles] active`. No `Slots` folder = v1.3 behaviour (main ini only). Nothing is written back. A signature
of file times + rule + profile decides whether anything needs re-reading.

**Profiles (v1.4):** profile n = `Slots\<n>.ini` (name, app lighting, macro set) + `slot<n>` in `Onboard.ini` (what
the keyboard stores). The app shows and edits the active profile: `MainWindow.Get/Set/FlushPending` send every key
for which `SlotStore.IsProfileKey` is true to `_slotIni`, everything else to the main ini. `SelectProfile(n)`
writes `[profiles] active`, sends `ONBOARD SWITCH n` and reloads; `RefreshStatus` follows a switch made on the
keyboard. `SlotStore.EnsureCreated` makes the six files from the current settings on first start. Looks
(`Profiles\*.ini`, `ProfileStore`) are only templates now.

**Numpad M1–M4 and wheel (v1.4):** no lights; names in `SPECIAL_NAMES` (bridge) / `KeyboardLayout.SpecialKeys` (app).
Codes come from `SPECIAL_DEFAULTS` (verified on the user's wired keyboard: one bit each in the 0xFFC0 key-state
bitmap, see `docs/protocol.md`), overridden by `[special]`. A learned report with exactly one bit set becomes a
`SpecialBit` (press/release edges, works while other keys are held; a single-key remap is held like a real key);
anything else is matched as the whole report, `vk:<hex>` in `KeyHook`. `LEARN ON|GET|OFF` keeps the
last 10 unknown events in memory (reports within 150 ms of an ordinary key are dropped), `LearnKeysWindow` stores
them. `PAUSE 1|0` lets keys through untouched while the macro editor records a combo.

**Preview extras (v1.4):** `BuildKeys` also draws the logo, the bars (skewed Borders, Bar1 bottom → Bar4 top) and
`BuildSpecialKeys` (wheel halves + M1–M4 above the numpad, `_specialTiles`, no colour). All of them call `Key_Click`
→ Macros page. `KeyboardLayout.LightOnly` (logo + bars) are listed last in `MacroKey`; selecting one hides the macro
rows (`MacroActionLabel/ValueRow/Buttons`) and shows `MacroLightNote`, leaving only the fixed colour.
`KeyboardLayout.LightIndex(name)` maps a light name to its frame index.

**Numpad wheel (v1.4):** `[wheel] mode` (profile setting: `SlotStore.IsProfileKey`, bridge parse mode 3).
`ConsumerReader` (consumer-control collection, read-only handle) turns every `01 00 04/02 00` report into a step →
`WheelTurn` (scroll / zoom via `SendInput` mouse wheel, brightness via dxva2 DDC/CI on a worker that adds up steps,
macros = `[keys] WheelUp/WheelDown`); the 0xFFC0 wheel bits are ignored (too few edges). Windows injects VK
0xAF/0xAE for each step: `KeyHook` checks them BEFORE its "skip injected keys" line, swallows them while
`WheelTakesOver()`, and re-sends one after 80 ms unless a wheel step was seen within 150 ms (`lastWheelTicks`), so
other devices' volume keys still work. Everything the bridge sends carries `dwExtraInfo = INJECT_MARK`.
The M keys' own media keys get the same treatment: while `MKeysTakeOver()` (any M1–M4 has a job), every media VK
0xAD–0xB7 is held 100 ms and dropped if `SpecialKey` saw an M key with a job within 150 ms (`lastMJobTicks`) or one
is still held (`mJobHeldSince`, the keyboard repeats the media key while an M key is down). Verified wired:
M1 = prev track, M2 = next track, M3 = play/pause, M4 = mute.
`KEYS` reports `wheel=`. App: `WheelModeBox` / `ShowWheelHint` / `UpdateKeyTips` (preview tooltips = each key's
macro, refreshed with the macro list); `MacroType` has a "default" item (= no entry; Save removes the macro).

**Control mode (v1.4):** `[keyboard] control = app|onboard` (main ini). In `onboard` the worker sets `onboardMode`,
calls `HandBack()` (again after reconnect / wake) and skips rendering; `ONBOARD SHOW` was removed from the app.
`FnNumbers()` (in `SpecialReport`) counts Fn + 1…6 edges and, in app mode, sends `51 00 00 00 n` because the keyboard
ignores Fn + number while it gets per-key frames. `KEYS` returns `profile= slot= control= counts=M1:n,… fn=c1,…,c6`
for `KeyboardCheckWindow` (polls every 300 ms). App: `ShowControl` / `SetControl` (MainWindow.xaml.cs), mode cards
`CtlApp*/CtlOnboard*` on Home and Onboard, `LightingModeNote` on the Lighting page, tray toggle.

App rules: `ForegroundChanged` (WinEvent hook, main thread) only records the program name if it has a rule;
the worker applies it after 300 ms. While a rule is active the worker also checks the front window once a second,
because closing a program doesn't always raise an event.

Adding things:
- **A new effect:** a `case` in `EffectColor` (2-D effects) or `EffectColorAt` (1-D), then the app's `EffectBox`
  (XAML), `TrayEffects`, the labels in `UpdateLightingCards`, the names in `DEFAULT_INI`/README, and a line in
  `tools/selftest.ps1`. Decide whether it animates (`effectAnimates` in `Render`).
- **A new setting:** `Settings` field + `ParseIni` + `DEFAULT_INI` in the bridge; a control in the app (most
  controls only need a `Tag="section:key"` and one of the generic handlers); README table.

## 3. Rules that are easy to break

- **Never state hardware facts you haven't seen confirmed.** v1.2 shipped a guess as fact (the battery indicator
  "is the 4 lights above the numpad, LED ids 0/8/16/24") and it was wrong. If something can't be checked without
  the user looking at the keyboard, say "unverified", build a way for the user to check it, and write the result
  into `docs/protocol.md`.
- **How Armoury Crate does it** (commands, pairing, sleep/wake over the dongle, `.rog` profile files):
  `docs/armoury-crate-findings.md`. Captures are in `%USERPROFILE%\ClaymoreResearch\armoury`. The ArmouryLab
  VirtualBox VM can capture any USB device with `VBoxManage controlvm <vm> usbattach <uuid> --capturefile <file>`;
  USBPcap inside the VM was unreliable.
- The user can't always be at the keyboard. Things you *can* check alone: build, `STATUS` / `FRAME` / `IND` over
  the bridge's pipe (v1.10: `. tools\bridge-pipe.ps1; Ask-Bridge 'STATUS'`, `-Sandbox <id>` for a sandbox bridge), the bridge log. Things you can't: what the LEDs show.
- C# 5 only in the bridge (in-box `csc.exe`): no `$""`, no `?.`, no `out var`, no expression-bodied members.
- No admin, no extra downloads, no logging of key presses or foreground app names (only rule switches).
- Keep the bridge cheap: no polling loops, no per-frame work that isn't needed, no allocations per frame (the
  frame, packet and ripple buffers are reused: see `frameBuf`, `frameData`, `liveRipples`).
- **Only the worker loop writes lighting to the keyboard**, through `TimedIo` on the one keyboard I/O thread. Other
  threads set a flag and call `Wake()`. Never write to the keyboard from the key-hook thread or the hidden window.
- **The key hook has its own thread** and must stay free of anything that can block: every key press on the PC
  waits for it.
- Every setting needs a control in the app and a line in `DEFAULT_INI`.
- `install\install-simple.ps1` stops the bridge **and the app**; restart the app with `--tray` afterwards if it was
  running.

## 4. Testing without the user

**v1.9.10 (user decision): the uitest never touches the user's keyboard or focus.**
- Bridge `--sandbox`: needs `CLAYMORE_DATA` (refuses the user's own folder), sandbox id `CLAYMORE_PORT` (default 5580;
  v1.10: names the pipe `ClaymoreIIControl-<SID>-sandbox-<id>` and the mutex, so test runs of several checkouts can run side by side). `HidWrite` goes to `Sandbox.Write` (answers `00 12 00/01/02` queries, keeps `51 00`
  profile and `51 38/39/0A` power settings in memory, replies through `HandleReport` on the thread pool). No key
  hook, no foreground hook, E1.31 bound to port 0, the power window ignores messages, `ShowHint` / `SleepLimit` off.
- App `--uitest`: needs `CLAYMORE_DATA`; `UiTestMode.Start()` installs a thread CBT hook: new top-level windows are
  DWM-cloaked, activation is refused (UI Automation still sees them). `UiTestMode.ShowDialog` replaces every file
  dialog (path from `<data>\uitest-file.txt`, missing = cancelled). No tray, bridge start / watch, first run,
  updates, sounds, toasts; `BridgeClient.Port` follows `CLAYMORE_PORT`. New file dialogs must go through
  `UiTestMode.ShowDialog`; new windows / popups are covered by the hook.
- `tools/uitest.ps1`: fresh `%TEMP%\ClaymoreUiTest`, 28 groups in `$tests` (ordered), each on its own (goes to its page
  itself, `Calm` closes leftovers, the app restarts if it died). `-Only a,b*` / `-From x` / `-List` / `-Dir` / `-Keep`.
  Only UI Automation patterns (no SetFocus, no mouse, no keys). Add a group for every new feature.
- `tools/selftest.ps1`: 17 groups, same `-Only` / `-From` / `-List`; still on the real keyboard (user decision).
- `tools/measure.ps1`: CPU / memory of your bridge and tray app, a sandbox bridge per effect (port 5581), app start.
- `--shots <dir>` and `--fitcheck <file> [width]` also work with `--uitest` + a sandbox bridge (copy your data folder).

Older notes:

- `tools/selftest.ps1`: bridge over the control port (effects, fixed keys, app rules, indicator finder).
  v1.9.5 background run: app rules via `FRONT <exe>` (bridge pretends that program is in front, 2 min at most,
  `FRONT -` ends it; `FrontExe()` wraps every foreground lookup), sound checks only with `-Sound`, a real Character Map
  window only with `-Foreground`.
- App `--offscreen` (for uitest): window parked one pixel inside the bottom-right screen corner (fully off-screen,
  WPF combo boxes don't fill their drop-down), no taskbar button, not activated. uitest finds it by process id through
  UI Automation (no `MainWindowHandle` without a taskbar button); `SelectItem` falls back to `ItemContainerPattern`.
  A hidden desktop (`CreateDesktop`) was tried: the app runs there but UI Automation can't read its windows.
- `tools/uitest.ps1`: the app through UI Automation (all pages, effect list, fixed colour in the macro editor,
  saving/removing an app rule). UI Automation toggles a CheckBox without raising `Click`, so new check boxes that
  must be testable (and usable with assistive tools) should use `Checked`/`Unchecked` with a guard flag.
- Both restore `ClaymoreIIBridge.ini`. The app-rule "switches on" check fails when the PC is locked (nothing can
  come to the front); that is expected.
- Add a check to these scripts for every new feature. They don't replace the user looking at the keyboard.

## 5. State after v1.3 (2026-11-12)

Done and verified without the keyboard (build, install, control port):
- Indicator bars are rendered as lights 108–111 at grid row 0, right of the logo; they follow effects, ripples
  and OpenRGB (cells are part of the 21 × 7 OpenRGB matrix, no OpenRGB change needed).
- `IND ROUND n [found] | IND SHOW ids | IND OFF` and `[battery] indicator_leds` in the bridge.
- App: Battery page → **Find the indicator lights…** (`IndicatorSetupWindow.cs`), preview draws logo + bars.

**Not verified — needs the user at the keyboard:**
1. Confirmed by the user: the indicator follows the lighting with the built-in guess (numpad left, wired).
   Not checked: numpad right, the 2.4 GHz dongle, and whether each bar shows the colour of its own position.
2. Optional: run the test once to learn the exact ids and order; write them into `docs/protocol.md` and make them
   the default (`IND_GUESS`).
3. Open items from v1.1/v1.2 in `ROADMAP.md` (ISO ripple key, tray menu, dark at power-on, real onboard profiles).

v1.3 (M4) is built: fixed key colours, macro sets, Apps & games, four effects, the OpenRGB-idle option. The
decisions were taken as recommended while the user was away (`ROADMAP.md`, "M4 decisions"); if the user disagrees
with one, change it. Still to be looked at by the user: the new effects on the keyboard, painting with the mouse,
a real game switching a rule.

## 5b. State after v1.4 "Profiles, numpad & wheel" (2026-11-12)

Built, installed, `selftest` 17/17 and `uitest` 15/15 (profile 1/2 switching was tested on the real keyboard over
the control port). The user learned M1–M4 + wheel once; the codes are now built in. **Not verified — needs the
user:** a macro on M1–M4 / the wheel actually running (and whether the wheel also changes the volume by itself),
Fn + 1…6 in both control modes (Keyboard check window), recording combos in the macro editor, the six profiles in
daily use, the 2.4 GHz dongle. Later the same day: control-mode switch added; `selftest` 19/19, `uitest` 15/15. 2026-11-13: user confirmed
Fn + 1…6 in both modes, M-key macros, combo recording; preview extras added (`uitest` 16/16). Then wheel modes, "Default" action, key tooltips: `selftest` 20/20,
`uitest` 18/18. Wheel fixed after a capture (`ClaymoreResearch\probe\WheelProbe.exe`): user confirmed scroll + zoom follow every
step with the volume untouched. **Unverified:** brightness (no DDC/CI test possible on the test PC), own-macros mode.

## 5c. Review pass on top of v1.5 (2026-11-13, branch `claude/review-fixes`)

Written and compile-checked on Linux; rendering was compared frame by frame with the old renderer through
`--selfcheck`. **Nothing here was run on Windows or seen on the keyboard yet** - run `selftest.ps1`, `uitest.ps1` and
the checks below before merging.

Threads now: main (hidden `PowerWindow`: sleep / shutdown / lock / screen notifications, foreground events, the
on-screen note), **key hook** (only the hook), **worker** (`BridgeLoop`: settings, render, sockets), **keyboard I/O**
(`IoLoop`: runs what `TimedIo` hands it), one reader per HID collection, thread pool for macros.

- `Wake()` sends one empty datagram to the control port to end the loop's `Socket.Select` wait. The idle loop waits
  until the next once-a-second frame is due (250 ms while something is pending, see `pending` in `BridgeLoop`).
- `Blackout()` only asks: the worker sends the black frame and sets `blackSent`; the caller waits up to 1.5 s.
  Black on shutdown happens on `WM_ENDSESSION` (not `WM_QUERYENDSESSION`, which can still be cancelled).
- A frame equal to the last sent one is skipped unless `resendFrame` is set (reconnect, settings / profile change,
  onboard lighting ended) or a second has passed. Set `resendFrame` wherever the keyboard may show something else.
- `Settings.FxId / BaseId / RippleId` are the numeric forms of `Effect / Base / RippleMode` (set in `BuildSpecial`).
  A new effect needs a `FX_` constant and a name in `APP_FX_NAMES` (same order).
- `WatchSettings()`: `FileSystemWatcher` on the settings folder sets `settingsTouched`; the files are otherwise only
  checked every 10 s (every second while an app rule is active, after a failed read, or without a watcher).
- `[power] pause_locked`: `sessionLocked` / `displayOff` come from `WM_WTSSESSION_CHANGE` and the console display
  state power setting; the loop then drops to the once-a-second frame unless a ripple or the low-battery pulse plays.
- `ClaymoreIIBridge.exe --selfcheck [file]` (run by `build.ps1`): renders everything without a keyboard. Extend
  `SelfCheck()` when adding an effect or a layer.

**To check on the keyboard (unverified):** ripples start at once on a still colour; black on sleep and on shutdown;
a cancelled shutdown keeps the lighting; lighting returns after wake and after replugging; effect stands still when
locked (Win + L) and resumes on unlock; a settings change in the app applies at once; OpenRGB sync with a fast
effect; onboard-memory mode and "show onboard lighting" still hand over and come back; Fn + 1...6; macros on M1-M4.

## 5d. UI pass (2026-11-13, branch `claude/ui-refresh`, on top of 5c)

Written without seeing the app: it compiles and `tools/uitest.ps1`'s ids and names are unchanged, but **nobody has
looked at it yet**. Check every page in both themes before merging.

- Preview keys (`BuildKeys` / `KeyFace`): a dark keycap; the light is a tint plus a strip along the bottom edge, both
  using the key's brush, so `RefreshFrame` still only sets `brush.Color`. `_keyDots` (replaced by badges in v1.8, see 5j) = a white dot per key with a
  macro (set in `UpdateKeyTips`). The preview card is always dark.
- `HeaderProfiles` (page header, every page): six toggle buttons built in `UpdateHeaderProfiles()`, called from
  `LoadProfiles` and `UseSlot`. `ProfileBox` on the Profiles page stays.
- Navigation items hold an icon + text; their name for the page title and for UI Automation is
  `AutomationProperties.Name`.
- Settings rows: a `Grid` with label / control / value columns and the `RowLabel` / `RowValue` styles (`App.xaml`);
  the number next to a slider is bound to the slider's value. Used on the Lighting and Ripples tabs so far.
- Keys & macros: editor first (under the preview), then macro set + enable, assigned keys, fixed key colours.
- Not done from the mockups: one combined "lighting comes from" switch (app effect / OpenRGB / onboard memory are
  still two settings), the layers card, the tray icon moving into the bridge.

## 5e. v1.6 rebuild, step 1: app shell (2026-11-13)

Decisions: `ROADMAP.md` → "v1.6 decisions". Mockup: shared notes `v1.6-mockup\Proto.dc.html`.
- **Pages are UserControls** in `app/ClaymoreIIControl/Pages/` (Home, Profiles, Lighting, Keys (x:Name `MacrosPage`,
  nav tag `Macros`), Apps, Device, Settings). In step 1 they only hold the old controls, regrouped; the logic is
  still in `MainWindow*.cs`:
  - `MainWindow.Controls.cs` (GENERATED) forwards every named control (`EffectBox => LightingPage.EffectBox`).
  - Each page's `.xaml.cs` forwards its events to `MainWindow.Instance` (handlers are `internal`), but only once
    `MainWindow.Ready` is set (after `InitializeComponent`): events raised while the pages are being built are
    dropped, `LoadValues` fills the controls afterwards.
  - When a page gets its own logic (steps 3–8), move its handlers into the page and delete its forwards.
- **Shell** (`MainWindow.xaml` + `MainWindow.Shell.cs`): one `Nav` ListBox and one `StatusCard`, moved by
  `ApplyNavPlacement` into the side rail or the top bar (`AppSettings.Nav`). Page header = `PageTitle`,
  `PageSubtitle` (`SubtitleOf`), `HeaderProfiles` (slot 6 reads **Default**: `SlotStore.Tag/Label/DefaultName`).
  `PreviewCard` (old map) shows on Home, Profiles, Lighting, Keys. `TabsOf(page)` / `CurrentTab` / `Select(page, tab)`.
  Painting fixed colours now belongs to Lighting › Fixed keys (`Painting` checks `_page == "Lighting"`).
- **Themes** (`Services/ThemeManager.cs`): palettes from the mockup + Windows (follows app mode and accent,
  re-applied on `UserPreferenceChanged`). Our XAML uses `BgBrush, PanelBrush, SurfBrush, Surf2Brush, LineBrush,
  TextBrush, MutedBrush, AccentBrush, AccentInkBrush` (DynamicResource). Fluent controls: `ThemeMode` Light/Dark +
  overridden `SystemColors.AccentColor*Key` resources and Fluent's accent brushes (also inside its merged
  dictionaries). Fluent controls already drawn keep the old accent after a live switch (header buttons are rebuilt).
  The window background is on the root Grid (Fluent draws the backdrop behind `Window.Background`).
- Tab styles: `TabUnderline / TabPills / TabSegmented` in `App.xaml`, made the implicit `TabItem` style.
- Settings › Appearance: theme tiles, accent (theme / Windows / lighting — lighting = theme accent until looks exist),
  page list side/top, tab style, keyboard look (stored only; used by the step-2 map). All in `app.json`.
- **`ClaymoreIIControl.exe --shots <folder> [theme,theme]`** saves a PNG of every page per theme and exits: use it to
  look at the UI without screen access (close the running app first: single instance).
- `tools/selftest.ps1` `SetIni` retries while the bridge reads the file (was flaky).

## 5f. v1.6 steps 2–3 + extras: keyboard map, looks, backup (2026-11-13, branch `v1.6`)

- **Map** (`MainWindow.Map.cs`): key styles — since v1.15 see "v1.15" below (`AppSettings.KeyStyle`), key font
  Chakra Petch since v1.15 (`Fonts/`, SIL OFL), map brushes `MapBedBrush, MapCapBrush, MapInkBrush, MapEdgeBrush` (light grey in light
  themes). Logo = `Services/MapLogo.cs` (v1.17: own design, or the user's `logo.svg` from the settings folder) drawn as two clipped halves = LogoLeft / LogoRight
  (**which half is which LED: unverified**), no border. v1.17: the C and the II are separate click targets (split at `MapLogo.SplitX`): click = colour picker for that light, right-click = the chooser below. Before v1.17 the logo was ONE click target (`MainWindow.Logo.cs`): a popup offers
  Left light / Right light / Both (logo pictures, live colours), colour picker live on the keyboard, "Follow lighting" resets;
  colours are fixed colours of the edited look. Wheel: knurled roller, hand cursor, hover glow, mode badge
  (`UpdateWheelBadge`), click → Keys › Wheel.
- **Looks** (`Services/LookStore.cs`, `MainWindow.Looks.cs`): `Profiles\<name>.ini` holds ALL lighting: effect,
  colours, ripples, `[keyboard] base`, `[fixed]`, `[locks] on/color` (battery lights: per profile since v1.9.6; `[battery] own` in a look is ignored).
  A profile names it: `Slots\<n>.ini [profile] look`. `FileFor(section,key)` routes every setting: look keys →
  `_lookIni` (the look being edited, `EditLook`), profile keys (look, macro set, wheel) → `_slotIni`, rest → `_ini`.
  Editing a look changes every profile using it (`LookStore.UsedBy`). Delete is blocked while a profile uses it.
  `LookStore.Migrate` (first v1.6 start): each profile's old lighting becomes "<profile name> look" (identical lighting
  shared), main `[fixed]` copied into each look and removed from the main file, backup `ClaymoreIIBridge.ini.v15-backup`.
  Old slot files keep their lighting keys (ignored once a look is named; the bridge falls back to them without a look).
- **Bridge**: ParseIni mode 3 reads `[profile] look`; mode 4 = look (mode 5 / `LookHasOwnBattery` unused since v1.9.6). Layers:
  gauge → battery bars (`[battery] indicator = levels`, `bar_colors` = 4,3,2,1 bars) → fixed keys → lock-key lights
  (`GetKeyState`, loop polls 4×/s while `[locks] on`). `LOCK_KEYS` is a lazy property (KEY_NAMES is declared later:
  a static initialiser crashed the bridge). Level steps 75/50/25 % and "levels" = keyboard mode 0 are **unverified**.
- **Profiles page**: `ProfileLookBox` picks the active profile's look (`ApplyLook`), "Edit look" → Lighting › Looks.
- **Settings › Backup** (`MainWindow.Backup.cs`): zip of ClaymoreIIBridge.ini, Apps.ini, Onboard.ini, app.json,
  Profiles/Slots/Macros `*.ini`. Restore accepts only those names, saves `Backups\auto-*.zip` first.
- Not done yet (deferred): Keys › Groups (placeholder), game profiles, per-part backup checkboxes, Home cards redesign,
  "Sync a look the keyboard can't store → closest built-in + note" (the old "Closest match" button still exists).
- Tests: selftest `profile uses its look`; uitest checks looks/lock controls, `ProfileLookBox`, reads the effect and
  fixed keys from the active look (`LookText`), and backs up/restores `Profiles\` too.

## 5g. v1.7: rename to "Claymore II Control" (2026-11-13)

- Names: display "Claymore II Control"; identifiers `ClaymoreIIControl` (app exe, namespace, project folder, settings
  folder `%LOCALAPPDATA%\ClaymoreIIControl`, program folder `%LOCALAPPDATA%\Programs\ClaymoreIIControl`, app mutex,
  Installed-apps key) and `ClaymoreIIBridge` (bridge exe/source/class, `ClaymoreIIBridge.ini` / `.log`). Sign-in task
  "Claymore II Control", tray Run value "Claymore II Control (tray)". Unchanged on purpose: bridge mutex
  `Local\ClaymoreIIBridge` (old and new bridge never run together), Run value "Claymore II Bridge" (legacy),
  `ClaymoreKeys.log`, `CLAYMORE_DATA`, the OpenRGB device name "ASUS ROG Claymore II" (keeps users' OpenRGB setups).
- **Upgrade from v1.6 or older: no longer supported** (removed in v1.9.4, user decision 2026-11-18). The settings
  move from `%LOCALAPPDATA%\ClaymoreControl`, the old task / tray value / shortcut / program-folder clean-up and
  restoring pre-v1.7 backups are gone; such users install fresh (or v1.9.3 first, then update).
- Verified on the user's PC (2026-11-13): v1.6 install upgraded, settings identical; release zip, uninstall (settings
  kept) and install from the zip; selftest 21/21, uitest 25/25. `tools/screenshots.ps1` now shoots the 7 v1.6 pages.

## 5h. v1.7 test fixes (2026-11-13)

- **Never use `MessageBox.Show`**: `Dialog.cs` is the app's message box (theme brushes, Fluent buttons):
  `Dialog.Confirm(owner, title, text, action, danger)`, `Dialog.Info`, `Dialog.Choose` (two choices + Cancel).
  The last button is Cancel (Esc / close = Cancel).
- **One popup look** (`Ui.cs`): `Ui.Card` (SurfBrush card, LineBrush edge, shadow, radius 10) + `Title/Sub/Body/Foot/Link/
  TitleRow`. Map popups put a card in a WPF `Popup`; dialogs (`Dialog`, `InputDialog`, `ColorPickerWindow`) are
  chromeless card windows via `Ui.MakeCardWindow` (dragged by the card, Esc = Cancel). New popups must use these.
- **Key popup** (`MainWindow.KeyPopup.cs`): `Key_Click` on Lighting / Home / Profiles → `KeyPopupClick`; Keys & macros
  keeps the macro editor. Lighting: colour popup for `_sel` (swatches = recent + defaults, More colours… =
  `PickFixedColour`, group chips, Save as group…, Follow lighting, "Macro for this key →"). Ctrl-click / drag picks
  several (`SelectDown/SelectEnter` from `Key_PaintDown/Key_PaintEnter` when not painting). Home / Profiles: "Colour"
  / "Macro or remap" tiles; Colour switches the edited look to the active profile's (`EditActiveLook`). M1–M4 / wheel:
  no-light popup with a link. The popup is `StaysOpen=true`; closed by Esc, ×, a click outside the map keys, page / tab
  change, window move / deactivate. Selected keys get an accent outline in `ResetKeyBorders`.
- **Settings › Appearance skins** (`MainWindow.KeyLook.cs`, user mockup 2026-11-13): "Window skin" = the theme tiles
  (`BuildThemeList`); "Keyboard skin" = a row of skin names (`BuildKeySkinList`, segmented radio buttons,
  `SegmentTemplate`) over **the app's real map**: `PlaceMap()` (called from `PageShown`) moves `PreviewCard` into
  `KeySkinHost` on Settings (hit-test off = not clickable, margin 0, a "Live" badge on top) and back to its old place in
  the main StackPanel on any other page. The frame timer runs because the map is visible, so the lighting is live at no
  extra cost. A skin change keeps the current colours over `BuildKeys` (no dark flash). The old Keyboard look dropdown
  is gone. Tried and dropped (user, 2026-11-13): screenshots (layouts/languages differ), five live copies (laggy), one
  copy (no frames on Settings → not live, dark after a skin change). `DrawMap(canvas, side, live:false)` (look-only
  copy) is left from that attempt and is currently unused.
- **Key groups** (`Services/KeyGroups.cs`): built-in list + "All keys" + the user's groups in `Groups.ini`
  (`[groups] name = Key,Key`, PC-wide, in backups). Groups only select keys; colours stay per key in `[fixed]`.
- Bridge `LoadSettings`: a named look stays in the settings signature even while its file is missing (stamp =
  MinValue), so it is re-read the moment it comes back; until then the slot's own old lighting is used and the log
  says "Look … not found". (It used to drop the path and ignore the look until another file changed.)
- Painting fixed colours only while Lighting › Fixed keys is open: `OnFixedKeys`; `PageShown` (runs on every page and
  tab change) calls `StopPainting` everywhere else.

## 5i. v1.7 installer and portable zip (2026-11-13)

- `build.ps1 -Release`: self-contained app (runtime packs from the NuGet cache / nuget.org), then
  `install/ClaymoreIIControl.iss` via ISCC (Inno Setup 6.7+, per-user install of the tool) → `release\ClaymoreIIControl-
  <ver>-Setup.exe`, and `release\ClaymoreIIControl-<ver>-Portable.zip`. The old Install.cmd zip is gone;
  `install/install-simple.ps1` stays for installs from source (and the test machine).
- **Installer** (`.iss`, decisions in ROADMAP v1.7): `PrivilegesRequired=lowest` + `PrivilegesRequiredOverridesAllowed=
  dialog` ("for me" / "for all users"), `{autopf}\ClaymoreIIControl`, `WizardStyle=modern dynamic` (follows dark
  mode), images `install/wizard-*.bmp` (made from app.ico). AppId `{6F0C2D41-…}` — never change it (updates rely on
  it). Start with Windows is done by the app itself: **`ClaymoreIIControl.exe --startup now|off|keep|<seconds>`** and
  **`--uninstall`** (`StartupManager.Command`, exits without UI). `keep` (updates, `IsFreshInstall` false) re-registers
  the current task pointing at this copy, and re-points the tray entry.
  v1.9.8: the tray icon's own Run entry (`Claymore II Control (tray)`, `--tray`) is on **by default**:
  `StartupManager.TrayDefault(app)` switches it on once (`AppSettings.TrayStartDefaultDone`) from `--startup now|<s>|keep`
  and from the MainWindow constructor, when the bridge starts with Windows or the first-time setup hasn't run; never in
  a portable copy. Turned off in Settings afterwards it stays off. `install-simple.ps1` only re-points an existing entry.
  `PrepareToInstall` kills the app and bridge; `ssPostInstall` removes the script install's Installed-apps entry.
  Uninstall: kill app → `--uninstall` → kill bridge →
  files; then asks whether to delete `%LOCALAPPDATA%\ClaymoreIIControl` (default No, never when silent).
- **Portable:** `Portable.txt` next to the exe → data dir `.\Data` (bridge `Main` and `AppSettings.BridgeIniPath`,
  same rule; `CLAYMORE_DATA` still wins). `App.OnStartup` starts `ClaymoreIIBridge.exe` when portable and no bridge
  runs. Start with Windows in a portable copy makes a task pointing at that folder.
- Testing tip: `Start-Process -Wait` on Setup.exe hangs, because it waits for the bridge Setup starts; wait for the
  bridge process instead.

## 5j. v1.8 map badges, Groups tab, Device overview, window size (2026-11-14)

- **Badges** (`MainWindow.Map.cs`, user choice in ROADMAP v1.8): `_badges` (key name → `(fix, mac)` Borders, 14 x 14,
  radius 4, 1.5 px `MapBedBrush` edge, `IsHitTestVisible = false`), made by `AddBadges` while `DrawMap` draws the live
  map, **inside the cap on the bottom edge**: lock bottom-left (`Segoe Fluent Icons` U+E72E, MDL2 fallback), M
  bottom-right. Added to the canvas after all keys. `ShowFixedBadge` (from `ResetKeyBorders`) fills the brush badge with the
  fixed colour (glyph black/white by luminance); `UpdateKeyTips` shows the M from `[keys]`. `MakeRoomForBadge` moves
  the Glow strip's ends (`_lightMarks`, margins 19 px) and hides the Minimal dot under a lock (`_hasFix`). M1–M4 tiles
  get badges in `BuildSpecialKeys`. Logo / bars: none. Theme / skin changes rebuild everything (`BuildKeys`).
- **Fill skin** labels are always white (`KeyFace`).
- **Keys › Groups** (`MainWindow.Groups.cs`, host `GroupsHost` in KeysPage.xaml; v1.9.5: moved to Lighting › Keys & groups): chips from `Groups()` (KeyPopup),
  selection = the shared `_sel` (accent outline), `_groupMode` drops it when the tab is left (`GroupsShown` from
  `PageShown`). `Key_Click` → `GroupKeyClick` while the tab is open. Colours go to the active profile's look
  (`EditActiveLook`). Rename = delete + save in `Groups.ini`.
- **Device › Overview** (`MainWindow.Device.cs`): Battery + Power in one tab. `BuildBatteryMini` puts
  `BuildLogoAndBars(canvas, "right", live:false)` in a Viewbox — the look-only copy shares the real map's brushes, so
  it's live; rebuilt at the end of `BuildKeys`. `UpdateTimers` keeps the frame timer running on this tab
  (`OnDeviceOverview`). `UpdateBatteryShows` writes the two lines. uitest checks tabs Overview / Layout & checks.
- **Apps empty state**: `AppEmpty` panel in AppsPage.xaml, toggled in `LoadApps` (hides hint, Rules title, list, AppNow).
- **Window size**: XAML 1360 x 880, Min 1300 x 640, clamped to `SystemParameters.WorkArea` in the constructor.
  **Developer check `--fitcheck <file> [width]`** (`MainWindow.Shell.cs`): visits every page / tab, lists each visible
  wrapping TextBlock (no MaxWidth) whose one-line width (FormattedText) is wider than its space, and the widest extra.
  Run it after adding text: at 1300 it must report "widest extra 0". Keep hints short (≈ 950 px content width).
  v1.9.9 (user): it sets the window to 1000 high and adds a `SCROLL` line for every page / tab taller than the window -
  **no page may scroll at 1360 x 1000 or 1300 x 1000**. Most pages are now two columns (a column is ≈ 465 px wide at
  1300), so paragraph hints there may wrap: give them `Tag="wrap"` (`Ui.Sub` / `Ui.Foot` already have it).
- Screenshot recipe without touching the user's data: copy `%LOCALAPPDATA%\ClaymoreIIControl` (no logs) to a temp
  folder, edit the copy (static look, demo macros, `KeyStyle`), stop app + bridge, start the installed bridge with
  `CLAYMORE_DATA=<copy>`, run `tools/screenshots.ps1` (or the app's `--shots <dir> theme:skin,…`), then stop both and
  restart the real bridge + `--tray` app without the variable.

## 5k. v1.9 bridge cleanup, control key, no-numpad map, UI picks (2026-11-14/15, released)

- **Control key:** at every start the bridge writes a random 32-hex key to `control.key` in its data folder
  (`WriteControlKey`, file ACL = this user only, no inherited rules). Every control-port request must be
  `<key> <command>`; others are ignored (the 1-byte `Wake()` datagram excepted). App: `BridgeClient.ControlKey()` reads
  the file per request (own data folder first, then `%LOCALAPPDATA%\ClaymoreIIControl` — so a `CLAYMORE_DATA` run
  still reaches the normal bridge). `tools/selftest.ps1` / `uitest.ps1` read `$data\control.key`. A manual
  `ONBOARD SWITCH 1` after selftest needs the key too.
- **No sleeping while reconnecting:** `BridgeLoop` keeps `retryAt`; with no keyboard it waits in `Socket.Select` until
  the next open try (control + E1.31 still served) and `continue`s before drawing. The old `Thread.Sleep(1000/2000/3000)`
  calls on the reconnect paths are gone.
- **Status queries:** `QueryBattery` / `QuerySide` failures go to the log once (`LogQueryFailure`, cleared on success).
  The remaining empty catches have a comment saying why.
- **Numpad side (verified wired 2026-11-14):** byte 0x00 left, 0x01 right, 0xFF removed (bounces FF ↔ side ~1 s while
  attaching). `SetSide` logs every raw change (`sideRaw`, also `sideraw=` in STATUS) and maps FF → `"none"`; "none"
  draws with the right-side key ids. App: `KeyboardLayout.Keys(side:"none")` skips numpad keys and shifts the main keys
  by `NoNumpadShift` (2.125 units, centred); logo/bars follow, `BuildSpecialKeys` draws no M keys / wheel;
  `NoNumpadChip` (top-right of the map card) shows; Home says "Not attached" (user's option C, checked live).
- **Indicator bars default:** `indicator_leds = auto` now means `IND_FOUND` = 22, 30, 38, 46 (found by the finder on
  the user's keyboard). The finder (`IND`) and learner (`LEARN`) stay in the bridge but their app windows
  (`IndicatorSetupWindow`, `LearnKeysWindow`) and buttons were removed (user).
- **Game profiles (1A):** `Apps.ini [exe] slot = 0, own = true`; the profile is `Games\<exe>.ini`, same format as
  `Slots\<n>.ini`. Bridge: `AppRule.Own` → `LoadSettings` uses the game file as `slotPath` (rule's own look/macros
  ignored). App: `RuleStores.GameStore` (Create copies the current slot + its look as "<Exe> look", Delete),
  `MainWindow.Apps.cs` `ShowOwnPanel` / `AppOwn_Changed` / `AppOwnEditLook_Click`, `AppsPage.xaml` `AppOwnPanel`.
- **Editable Home (2A):** `MainWindow.Home.cs`. Cards live hidden in `HomeCardStore` and are placed into `HomeGrid`
  (3 columns, S = 1, M = 2, L = 3) by `BuildHome` from `AppSettings.HomeCards` ("status:L,profiles:M,…");
  `QuickSwitches` picks the quick-switch list; toggles write the bridge .ini via `TrayWrite`.
- **Restore parts (3B):** `Dialog.Pick` (tick list); `MainWindow.Backup.cs` `BackupPart` list maps zip entries to
  parts; backup always writes everything (`Games` added).
- **Sync note (4A):** `OnboardSlot.Note` (`note` in `Onboard.ini`); `OnbCopyLook_Click` maps the slot's look effect
  to the nearest stored effect; manual edits clear the note.
- **Bridge file stamps:** `Stamp()` = write time + size (a file read mid-write kept the same time before).
- **Tests:** both scripts back up and restore `Apps.ini` / `app.json` / `Onboard.ini` / `Groups.ini`, retry while
  the bridge holds a file, and never move a backup into a left-over folder. uitest fills the Windows file dialog
  with window messages (`W.Dlg.Fill`: WM_SETTEXT + BM_CLICK), no real input.

## 5l. v1.9.1 log export for bug reports (2026-11-15)

- **Button:** Settings › More › "Save logs for a bug report…" (`SettingsPage.xaml`, status in `LogsInfo`) →
  `MainWindow.LogExport.cs` `SaveLogs_Click` / `WriteLogExport(zip)`. User decisions: More card; program names hidden;
  settings included without keys/macros; a new app log.
- **Zip:** `README.txt` (app + bridge version, Windows name/build from the registry, keyboard wired/dongle + firmware,
  numpad side, control mode), `logs/ClaymoreIIBridge.log(.old)`, `logs/ClaymoreIIControl.log(.old)`,
  `settings/ClaymoreIIBridge.ini` (`[keys]`, `[special]`, `[macros]` replaced by a "left out" note), `settings/app.json`.
  **Never:** `keyboard-check.txt`, `ClaymoreKeys.log` (old), `Macros\*`, `Apps.ini`, `Slots`, `Games`.
- **Cleaning (`CleanLog` + `Scrubber`):** lines matching `KeyLine` (LEARN, pressed, typed, keydown, vk=, …) dropped;
  "Fn + n: profile -> n" → "Profile -> n (switched on the keyboard)"; "Macro failed: …" loses its details; HID paths cut
  after vid/pid/mi; user profile path (also JSON-escaped) → `%USERPROFILE%`, other `\Users\<name>` + user name →
  `<user>`, PC name → `<pc>`; every `*.exe` except Claymore*/OpenRGB* → `app1.exe`… (names from `Apps.ini` first, also
  their stems for "<Exe> look"). **A new bridge `Log()` line that names a key must be added to `KeyLine` or reworded.**
- **App log (`Services/AppLog.cs`):** `ClaymoreIIControl.log` next to the bridge log, 1 MB then `.old`. `Write` for
  crashes (`App.xaml.cs`: dispatcher, AppDomain, unobserved tasks) and "Started x.y.z"; `Change(key, state)` only on a
  change: bridge reachable/connected (`RefreshStatus`), OpenRGB SDK reachable (`OpenRGBClient.ConnectAsync`).
- **Bridge:** `VERSION` 1.9.1; STATUS has `usb=wired|dongle|-` (`usbKind`, from `pid_196b` in the opened path) →
  `BridgeStatus.Usb`.
- **Tests:** uitest "log export" checks (zip + README + bridge log, no key lines incl. an injected `LEARN pressed`
  probe in the app log, which is removed again, no `[keys]` content, no user folder, no foreign `*.exe`, one hidden
  name per program). `CLAYMORE_KEEP_LOGZIP=<path>` keeps a copy of the test zip to read. selftest 24/24, uitest 38/0,
  fitcheck 1300 extra 0 (2026-11-15).

## 5m. v1.9.2 battery voltage + cable first, battery care, 3D styles, UX mockups (2026-11-18, released)

- **Bridge:** `VERSION` 1.9.2. `Reader`: `12 01` [12..13] LE → `batteryMv` (2500–4500, else -1) → STATUS `mv=`
  (meaning unverified; 4204 after a full charge on the cable). `OpenKeyboard` collects `HidPaths()` once and opens
  only one device: `pid_1934` (cable) when `WiredPresent`, else `pid_196b` (dongle). Worker loop: every 3 s while
  `usbKind == "dongle"` it checks `WiredPresent(HidPaths())` and reconnects to the cable.
- **App:** `MainWindow.Home.cs` quick switches = plain Fluent `CheckBox` (never set `Style` from a `TryFindResource`
  that may return null: that removes the implicit Fluent style). `Services/BatteryMath.cs`: `Estimate(mv)` (Li-ion
  resting curve, linear between points), `Line(s)` ("Voltage … · estimated about n %", rounded to 5, none while
  charging), `Link(s)` / `LinkShort(s)` (both plugged in → "using the cable"). `BridgeStatus.Mv`, `.DonglePresent` (STATUS
  `dongle=1`, refreshed by the 3-s check in the worker loop). Device card `BatVolt`/`BatVoltHint` (`MainWindow.xaml.cs` RefreshStatus),
  Home `HomeBatVolt` + `HomeConn` Cable/Dongle, sidebar `StatusText` "· cable|dongle".
- `tools/battery-log.ps1` takes `mv` from STATUS; Probe.exe only as a fallback.
- **Battery care** `MainWindow.Battery.cs`: `BatteryWatch(s)` (from RefreshStatus, and a 30 s `_batteryTimer` while
  the window is hidden): thresholds `FullMv` 4150 / `HighMv` 4260 (5 min) / `LowPct` 20; one notification per state
  (`_fullTold/_highTold`, re-armed when the state ends) via `_tray.ShowBalloonTip` + AppLog line. **v1.9.8 low
  warning:** `SteadyLevel` = voltage estimate of the 5-min median (≥ 4 readings, ≥ 1.5 min, on battery only), `_lowLevel`
  only goes down until the keyboard charges / is on the cable, one warning per step in `LowSteps` 20/15/10/5
  (`_lowToldAt`); after an app restart the steps start over (= one reminder, user decision). Not the keyboard's own %:
  it said 39 % when the battery ran flat (2026-11-23). `BatteryMath.BuiltIn` (v1.9.8, from the history): 100 % = 4.11 V (after the drop when charging ends) … 0 % = 3.73 V. Tray badge
  drawn with GDI+ over the app icon (`SetTrayBadge`: charging/full/low/high). Settings: `AppSettings.ChargeNotify`,
  `VoltageWarn`, `TrayBatteryIcon` (Settings › Battery care, `BatteryCare_Click`).
- **3D styles** `MainWindow.Map.cs`: `KeyStyle` "3d" / "3dsoft"; `Draw3dUnder` adds plates (`PlateSheen` +
  `PlateStreaks`), shadows and glow under the keys before they are drawn; the glow reuses the key's live brush, created
  early in `_pending3dBrush` and picked up by `DrawMap`. Key face: `Skirt3d` border + inset `Top3d` + two legends.
- Logo + battery bars (`BuildLogoAndBars`, every style and Device's mini): sizes and places measured from the user's
  photo of the keyboard at 90 %: logo 46x23 from half-way over Esc, 4 flat bars 32x6.2 skewed -45°, pitch 7.4, one
  slanted stack from above F1 to above F2's right edge, 7 px from the top of the strip.
- UX mockups 1–5 (user picked all): `PageShown` sets `MapBox.MaxHeight` per page and hides `HeaderProfileBar` ("Active
  profile" + `HeaderProfiles`) on Profiles / Apps / Settings; Home's `OnbSwitchPanel` stays but is collapsed.
  Profiles cards: `MainWindow.ProfileCards.cs` (`BuildProfileCards`, also called from `UpdateHeaderProfiles` while on
  Profiles). Keys: `MacroEmpty` / `MacroEditRows` toggled in `ShowMacro`; `MacroList` rows are ListBoxItems with the
  key name in `Tag` (`DescribeAction` words them); `ShowSaved`. Apps: `FillRunning` / `AppRunning_Changed` /
  `AppAdd_Click` / `ShowEditTitle` in `MainWindow.Apps.cs`, rule rows with a remove button ("Remove rule for <exe>").
  Settings card order changed in `SettingsPage.xaml` only.
- Wording: the UI says "preset" for a look (code, files and ini keys still say look), "per-key colours" for fixed
  keys, "App control" / "Onboard memory", "Wired" / "Wireless". uitest uses the new tab names.

## 5n. v1.9.3 battery health, firmware, Home map card, per-profile battery bars (2026-11-18, released)

- **Profiles card (after v1.9.2):** "Edit the active profile" holds Preset, Macro set (`ProfileMacroBox`), Wheel
  (`ProfileWheelBox`) and the Onboard line (`ProfileOnbText`); `FillProfileSettings` in `MainWindow.ProfileCards.cs`.
  Changes go through the Keys page's `MacroSetBox` / `WheelModeBox` so saving stays in one place.
- **Bridge:** `VERSION` 1.9.3. `WriteHistory()` (worker loop, every 60 s while connected and `cfg.BatteryHistory`):
  appends `time,percent,charging,mv,usb` (local `yyyy-MM-dd HH:mm`) to `battery-history.csv` next to the ini; once a
  day rows older than 90 days are dropped. `[battery] history = true|false`.
- **App:** `MainWindow.BatteryHealth.cs` — Device › Battery tab (`DevicePage.xaml`, Tag "Battery"). `ReadHistory`
  (shared read), `UpdateBatteryHealth` (from `PageShown` forced, from `RefreshStatus` at most once a minute),
  `FillNow`, `CurrentRun` / `DropRate` / `AvgRate` (estimate % per hour from `BatteryMath.Estimate`), `DrawBhChart`
  (Canvas, 7-reading median, gaps > 10 min break the line), `FillCharges` (runs = rows on the dongle, not charging,
  ≥ 5 min). Reminders: `AppSettings.UnplugAt` (80/90/100/0, -1 = take from the old `ChargeNotify`), `LowNotify`;
  `MainWindow.Battery.cs` `UnplugMv` + `_fullSince` (Full = 4.20 V for 30 min or charging stopped). The Battery
  care checkboxes moved from Settings to this tab (`MainWindow.Controls.cs` forwards to `DevicePage`); Settings keeps
  a link button (`OpenBatteryTab_Click` → `Select("Device", "Battery")`). Toggle-button chips = `RadioButton` with
  `Style="{StaticResource {x:Type ToggleButton}}"`.
- uitest visits the Battery tab.
- **Map:** `PageShown` MaxHeight Lighting / Macros 260 on every tab; Home = `HomeMapMax()` by the map card's size.
  Home card "map" = `HomePage.CardMap` (an empty transparent Border); `PlaceMap` (MainWindow.KeyLook.cs) moves the
  one `PreviewCard` into `KeySkinHost` (Settings) or `CardMap` (Home, when the card is shown) and back to its
  original panel elsewhere; `BuildHome` calls it on Home. `AppSettings.HomeMapCard` = the map was prepended to a saved
  layout once. uitest's Home check works with any saved layout (first card moves down).
- **Battery bars per profile:** `ProfileStore.IsProfileKey` includes `[battery] indicator` / `indicator_on`;
  `Raw()` falls back to the main ini for a battery key a profile doesn't have; bridge `ParseIni` mode 3 lets
  `[battery] indicator` through. `IndicatorOn()` + `Combo_Changed` (IndicatorBox) keep `indicator_on`; Profiles row
  `ProfileIndicatorBox` (`ProfileIndicator_Changed` selects `IndicatorBox`, so saving stays in `Combo_Changed`).
- **Settings tabs:** `SettingsPage.SettingsTabs` (General / Appearance), registered in `TabsOf`. Map brush
  `MapLookBtn` (MainWindow.xaml, in PreviewCard) → `MapLook_Click` (MainWindow.KeyLook.cs); hidden on Settings in
  `PageShown`. Fitcheck skips a TextBlock with `Tag="wrap"` (allowed to wrap, e.g. Home `OnbInfo`, 2 lines max).
- **Macro sets:** `MacroSetStore.Duplicate(from, to, mainIni)` / `Rename(from, to)` (RuleStores.cs; Rename updates
  Slots, Games and Apps.ini); buttons `MacroSetDuplicate_Click` / `MacroSetRename_Click` in MainWindow.Apps.cs.
- **Firmware:** the bridge reader parses `12 00` per link (`usbKind`): dongle → `dongleFw` [5..8], `firmware`
  [13..16]; cable → `firmware` [5..8]; `numpadFw` [18..21] unless [17] = FF. `Ver(buf, i)` formats LE bytes as
  ASUS does. STATUS `fw` / `dongle_fw` / `numpad_fw` → `BridgeStatus.Firmware` / `DongleFirmware` / `NumpadFirmware`
  → `UpdateFirmware` (MainWindow.BatteryHealth.cs) fills Device › Overview › Firmware (`FwText`, `FwHint`).

## 5o. v1.9.4 UX picks, firmware, focus timer, sound meter, Google Drive (2026-11-18)

- **UX (mockups, tabs A):** `InitTabMapHosts()` (MainWindow.KeyLook.cs) wraps each Lighting / Keys tab in a DockPanel
  with a top host for the map; `PlaceMap` uses the selected tab's host. Styles in App.xaml: `Switch` (CheckBox
  toggle), `ChipRadio`, `ChipItem`. Keys: `MacroTypeChips` mirrors the hidden `MacroType` ComboBox
  (`BuildMacroChips`). Profiles: the Onboard card with `ShowOnbEditor(bool)`. Header `SwitchedNote` (1.5 s).
- **Firmware:** `Services/FirmwareInfo.cs` (latest known versions + `CheckedOn`; update with each release),
  `UpdateFirmware` (MainWindow.BatteryHealth.cs). Bridge `RELEASE 1|0` (`releasedUntil`, 30 min, STATUS `released=`).
- **Focus timer:** `Services/FocusTimer.cs` (phases idle/focus/break/long, `Tick()` returns the ended phase, log
  `focus-log.csv`), `MainWindow.Focus.cs` (1 s timer always on, also hidden; Home card `focus`, tray `FocusTrayMenu()`),
  `Pages/FocusPage.xaml`. Bridge: `FOCUS <phase> <left> <total> <paused>` (F-row overlay, drops itself 15 s after the
  last command), `FOCUS OFF`, `FOCUS POLL`, v1.9.8 `FOCUS AWAKE` (focus mode on with the F-row off); every reply carries `toggles= skips= stops=` = presses of keys with the
  job `focus:…` (RunAction); the app acts on the difference. `FLASH <esc|logo|bars|frow|all> RRGGBB` (3 flashes, 1.8 s).
  Both overlays are drawn last in `Render` (over fixed keys and lock lights).
  v1.9.8 battery number: `BatteryMath.Feed(s)` (first thing in `BatteryWatch`) keeps 3 min of voltage samples (on
  battery only); `Shown(s)` = median estimate, never rising until the keyboard charges / is on the cable (then the
  keyboard's %); `ShownText` "about n %"; `Steady` for warnings. `BatteryMath.Curve` = learned (`UseCurve`) or
  `BuiltIn`. `Services/BatteryLearn.cs` (v1.9.8, time per voltage band): stale rows dropped (3+ equal), each dongle run
  (≥ 30 rows) smoothed (median 15, never rising), 20 mV bands `Empty` 3730 … `Full` 4110; awake minutes per band
  counted for bands fully crossed (+ the last band when the run ended flat); per-band average (`Dwell`, `Seen`),
  unseen bands from `BatteryMath.BuiltInEstimate` × 1950 min; curve point % = minutes left ÷ `FullMinutes`.
  `BatteryMath.UseModel` / `FullMinutes` / `TimeLeft(pct)` (Device › Battery › Left). Run hourly from
  `LearnBatteryCurve` (background task); the app log line "Battery model …" lists the curve. Chart hover:
  `BhChartHover` (nearest reading by x within 12 px; overlay canvas with line, dot and a box; `_bhPts`). Bridge `WriteHistory` writes only when
  `batteryReadAt` < 90 s (no stale rows while the keyboard sleeps) and reads the battery during the idle pause on the
  cable. Device › Battery: big number = Shown, "Keyboard says" = its own %; `BatteryMath.Line` gives the keyboard's %.
  Tray: `SetTrayBadge(badge, level)` (v1.18.1: `Services/TrayIconArt` bar under the C II; was a ring); menu line
  "Keyboard battery: about n %" at the top (`BuildTrayMenu`).
  v1.9.8 focus polish: pause = bridge `DrawFocus` pulse 0.05–0.95 (squared, 1.2 s); toast `FocusNotification.Update`
  each second; `AppSettings.FocusAuto` off|all|breaks|focus (`AutoMode`, null = old FocusAutoNext) + `FocusAutoWait`
  (s): `FocusTimer.Next(wait)` begins the next phase ready and `_autoAt` starts it after the wait (`AutoStartIn`); log
  minimum 5 min; Focus page week chart browses back (`_focusWeek`, `FocusWeekMove`), day totals in h + min.
  v1.9.8 keys: action "other" = `key:F13`…`F24` (`IsOtherKey`, `MacroOther`); Keys › Changed keys › "A key presses
  twice?" expander (Fn + Esc, then `MacroResetHelp` opens Profiles' Sync). Ripple "Cover" = `[ripple] strength`.
  v1.9.9 bridge restart: `StartupManager.StartBridge()` (via the sign-in task when it exists, so the bridge is never a
  child of whatever started the app; else the exe next to the app) runs at every app start and from the status card's
  "Start again" button (`MainWindow.Shell.cs` `BridgeGone`/`StartBridgeNow`); by itself only when no bridge process runs
  (a hung one is left alone), every 30 s at most, 3 tries until it answers again; `_bridgeWatch` (10 s process check)
  also works while the window is hidden (the status poll stops then). Cause (2026-11-25 01:46): a bridge
  started by `install-simple.ps1` from a tool shell died with that shell's process tree; the script now starts it
  through the task too. v1.9.9 Lock me in: 2 s poll (`_lockPoll`) also catches a program already in front, a state line
  on the Focus page (`ShowLockState`: off / empty list / waiting for a running session / working), `ForegroundWatch.Bring`
  joins the front window's input (AttachThreadInput) when Windows refuses, `FindWindowOf` finds an allowed window when
  none was in front yet; the empty desktop (`Progman`/`WorkerW`), no window or a minimised one in front = away
  (`LockAllowedWindow`); all allowed programs closed = `LockReopen` (path from `_lockPaths`, 20 s apart).
  v1.9.8 Lock me in: `MainWindow.Lock.cs` + `Services/ForegroundWatch.cs` (app-side EVENT_SYSTEM_FOREGROUND hook). Active
  = `LockOn` + list not empty + focus phase started and not paused + not inside "Allow 5 min". Another program in front
  for 1.5 s (`_lockCheck`) → topmost banner (`ShowLockBanner`, 10 s) and `ForegroundWatch.Bring(_lastAllowed)` (allowed
  because our banner is in front). Shell programs + this app always allowed (`LockAlwaysAllowed`). Settings
  `AppSettings.LockOn`, `LockApps` (file names). The log never names programs.
  v1.9.8 link quality: `LinkQuerySent` records a loss only when `linkAnswered` (set by a reply, cleared by `LinkReset`
  and by `LinkAfterSleep` when our idle pause ends) and outside `switchUntilTicks`.
  v1.9.8: the app sends `FOCUS POLL` every second whenever focus mode is off (it used to poll only when its loaded
  macro set had a `focus:` key - wrong set while hidden → M1/M2 lost). Focus mode on = never sleep: any `FOCUS <phase>`
  or `FOCUS AWAKE` sets `focusAwakeUntil` (+15 s); `FocusAwake()` makes `SleepLimit()` 0 and `ApplyPower` send sleep
  code FF (log "sleep=never (focus mode)"); the worker loop re-applies when it flips (`focusAwakeApplied`).
- **Sound meter:** effect `audio` (`FX_AUDIO`). `ReadSoundMeter` (once per frame, only while the effect is drawn)
  gets `IAudioMeterInformation` of the default render endpoint (COM interop, endpoint looked up every 3 s);
  `DropSoundMeter` releases it. STATUS `audio=1` → tray tooltip "reacting to sound". selftest checks the frame, the
  microphone privacy list (HKCU CapabilityAccessManager ConsentStore\microphone\NonPackaged) and plays a Windows sound.
- **Google Drive:** `Services/DriveBackup.cs` (OAuth installed-app flow: TcpListener on 127.0.0.1 random port, PKCE,
  scope `drive.file`; refresh token DPAPI-encrypted in `drive-token.bin`; `drive-state.json` = folder id, last upload,
  last hash; neither is in a backup zip). `MainWindow.Drive.cs` (Settings › Backup card; daily check every 30 min,
  first after 2 min; uploads when `SettingsHash()` differs and ≥ 23.5 h passed; keeps 10). `BuiltInClientId` is empty
  until the owner makes the client (`docs/google-drive-setup.md`); Settings has an advanced own-client field
  (`AppSettings.DriveClientId/Secret`, hidden in log exports). `RestoreFromZip(path)` (MainWindow.Backup.cs) is shared
  by file and Drive restore. `Dialog.PickOne` = radio list.
- **Focus key jobs (later on 2026-11-18):** `focus:toggle|skip|break|long|focus|stop`; the bridge counts them in
  `focusPresses[]` (order = `FOCUS_JOBS`) and replies `toggles= skips= stops= breaks= longs= focuses=`. Focus page
  "Timer keys" (`BuildFocusKeys` / `AssignFocusKeys` in MainWindow.Focus.cs): one key per job in the active
  profile's macro set; "Use M1 + M2" = `FocusSuggested` (M1 = start/pause, M2 = skip; M keys do nothing without a
  macro, so nothing is lost; asks before replacing a key's other job). `FocusTimer.StartNow(phase)`.
- **App tour:** `TourWindow.cs` (non-modal card, bottom-right of the window, `Steps` = page + text, `Select()` per
  step). Shown once after the first-time setup (`AppSettings.TourDone`); Settings › More › "Show the app tour".
- **Focus mode on / off (later on 2026-11-18):** `FocusTimer.Active` = focus mode on, `Ready` = on but not started
  (`TurnOn` / `TurnOff`, `Toggle` starts from off or ready). Bridge `FOCUS <phase> <left> <total> <state 0 running |
  1 paused | 2 ready> [RRGGBB]`; `DrawFocus` ready = 12 keys at 15 % + F1 breathing, paused = 20–55 % breathing (v1.9.9: ready = all 12 breathe together 15–100 %, 3 s; paused = a spot sweeps over the lit keys only and back, 3 s, one lit key breathes). New
  job `focus:mode` (reply `modes=`); `focus:stop` = focus mode off. `FocusKeyEdge`: an M key (M1–M4) with a focus job
  runs it on release; held 1 s (System.Threading.Timer) it counts `stop` instead. Colours: `AppSettings.FocusColor /
  BreakColor / LongColor` (null = default), `PhaseColor()`, Focus page › Settings › Colours (`FocusColor_Click`).
  UI: `FocusModeSwitch` (page), `HomeFocusMode` (Home card), tray "Focus mode" checked item; no Stop buttons any more.
- **Tests:** uitest adds the tour (Next twice → Lighting) and the Timer keys list; selftest adds sound meter (3), focus F-row / off / flash; uitest adds Drive "not set up" and focus
  start/stop (reads FRAME from the bridge).

## 5p. v1.9.5 user fixes, sounds, notification, Home board, brightness, updater (2026-11-18)

- **Keys:** macro set card at the top of the Keys tab (`MacroSetMore` ⋯ ContextMenu, `MacroSetRename/Reset/Delete`
  are MenuItems); `MacroSetReset_Click` (MainWindow.Apps.cs) empties `[keys]` of the selected set after `Dialog.Confirm`.
  uitest: `MenuPick` helper (the menu is its own popup under the desktop root).
- **Focus:** `Services/FocusSounds.cs` (choices `off | calm:<id> | win:<file> | file:<path>`; calm sounds synthesised
  once into `%TEMP%\ClaymoreIIControl-sounds\<id>-1.wav`, bump `-1` when a sound changes; WPF MediaPlayer for volume),
  `MainWindow.FocusSounds.cs` (page handlers, used-up keys, F-row brightness). `Services/FocusNotification.cs`
  (Windows.UI.Notifications; AUMID `ClaymoreIIControl` registered under HKCU\Software\Classes\AppUserModelId with
  DisplayName + IconUri = `notification-icon.png` next to the settings; tag/group `focus`; `SuppressPopup` except at a
  phase end; bound data `title/body/phase/value/valueText` updated with `ToastNotifier.Update`, a new toast only when
  the Pause/Resume label changes; protocol `claymoreii-control:focus/<toggle|skip|off|open>`). App.xaml.cs: a second
  start with that link sets the named event `Local\ClaymoreIIControlFocus_<job>`; the running app waits on those.
  `--uninstall` calls `FocusNotification.Unregister()`. `FocusToast()` in MainWindow.Focus.cs (every 10 s or on a change).
  Bridge: `FOCUS … [colour|-] [spent RRGGBB|none]` (none = lighting shows through); `FocusKeyEdge` = chord: a second
  M key with a focus job going down while one is held counts `mode` and both releases do nothing (`focusKeyDown[]`,
  -1 = used by a chord); the 1 s hold timer is gone. The app scales the phase / spent colours by `FocusBright`.
- **Home:** `MasonryPanel.cs` (attached `Span` 1–3, skyline packing: a card goes where it sits highest, left first;
  `Slots` = last arrange rects). `MainWindow.Home.cs` `AddEditLayer`: a transparent layer over each card catches the
  drag (`DragMove` swaps with the card under the pointer, `TranslateTransform` follows the mouse), a `Thumb` on the
  right edge sets the span, ↑ / ↓ / ✕ stay for keyboard users. `CardShadow(lifted)`.
- **Brightness:** bridge `Settings.RippleBright`, `FixedBright`; `[effect] brightness` now also scales the static colour
  and the OpenRGB grid in `Render`. App: `EffBright` moved under Source, `RipBright`, `FixedBright`;
  `ProfileStore.Keys` has `ripple/brightness` and `keyboard/fixed_brightness` so they live in the preset.
- **Updater:** `Services/Updater.cs` (GitHub API `releases/latest`; 404 = private → `gh release view/download`;
  SHA-256 against `SHA256SUMS.txt`), `MainWindow.Updates.cs` (Settings › Updates card, hourly timer, first check 1 min
  after start, tray item). `AppSettings.UpdateCheck / LastUpdateCheck`; installer task `updates` → `--updates on`.
- **Build:** TFM `net10.0-windows10.0.19041.0` (Windows SDK projection; the first build after a clean cache downloads
  Microsoft.Windows.SDK.NET.Ref from nuget.org). `build.ps1 -Release` writes `release\SHA256SUMS.txt`.
- **Firmware link:** `FirmwareInfo.AsusPage` = ROG forum post 977958 (standalone "MA02 FW update.zip").
- **After the release:** `MasonryPanel.Glide` (FLIP: remembers each child's last rect, animates a TranslateTransform
  back to 0; `Pinned` = the dragged card), swaps at most every 260 ms, rebuild 300 ms after a drop; resize uses the
  mouse X on the board with 24 px hysteresis. `Services/StartMenuLink.cs` (IShellLinkW + IPropertyStore) gives the
  Start-menu shortcut to the exe `System.AppUserModel.ID = ClaymoreIIControl` (or makes a per-user one) — without it
  Windows sends notification clicks to the Microsoft Store. Inno: `AppUserModelID` on the Programs icon.
  Toast: no `Update`; `FocusToast` re-shows the full toast (same tag, `SuppressPopup` unless a phase ended) every 10 s so it stays newest (user kept this; Windows still folds the buttons). Groups host moved to LightingPage (`GroupsHost`,
  `FixedListHost`), `OnGroupsTab => OnFixedKeys`; `RenderFixedList()` runs from `ShowPaintInfo`; on that tab a map
  click toggles the pick instead of opening the key popup.
- **Effects (2026-11-19):** bridge `FX_EQ/BASS/STARRY/RAIN/BREATHE2/SPOT` (APP_FX_NAMES eq, bass, starry, rain,
  breathe2, spot); `ReadSpectrum` = WASAPI loopback on the default render endpoint (IAudioClient + IAudioCaptureClient,
  shared mode, 200 ms buffer, float / 16 / 32-bit), 2048-sample ring, Hann + radix-2 `Fft`, 21 log bands 40 Hz–16 kHz
  with auto level (`specCeil`, 45 dB range), `specPeaks`, `specBass`; reopened after 3 s without data, `DropSpectrum`
  2 s after the effect stops. `heatFade = 25 / speed`; sound meter fall uses speed. `EffBeam` is the "size" slider
  (visor beam, spot size, star count, rain trail). App: `MainWindow.Effects.cs` (`Fx` table: colour labels, speed /
  size / reverse texts, note; `ShowEffectControls`; `MigrateStaticEffect`), `RippleSettings` collapses when off.
- **v1.9.6 colours (user asks):** `[effect] colors` = 1–6 hex (comma list), `background`, `all_colours` (rainbow / cycle),
  all look keys (`ProfileStore.Keys`). Bridge `BuildSpecial` makes `Fg` (list, or colour1 / colour1+2 when missing —
  single-colour effects: breathing, visor, spot, starry, rain, heatmap), `Bg` (background, else colour 2; rain: black),
  `FireRamp` / `HeatRamp`; `Pal` (linear along the list), `PalLoop` (looped, smooth), `Pick` (one colour per star /
  column). `breathe2` = Breathing (app migrates it to `breathing` + two colours). App writes color1 / color2 too
  (Home swatches, onboard sync). Per-effect speed / size / reverse: `[effect] speed_<fx>`, `beam_width_<fx>`,
  `reverse_<fx>` in the look (`EffectSwitch`; also from the tray), bridge reads only the plain keys.
  `Services/ColourLibrary.cs`: palettes (2 / 3 / 4+ colours, accent + optional background), single-colour sets,
  `Recommend` (palette accent or the colour-wheel gap) and `RecommendBackground` (palette's, else a deep shade).
  `ColorPickerWindow`: recommended row ("✓ in use"), recent, colour-set tabs, palette tabs (`palettes: true` returns
  `SelectedPalette`), hex + RGB, double-click = OK. Effect card: chips + / −, Background with "Use" suggestion,
  ripple card "Goes with your effect colours". `MinColours` (wave, gradient, music, own-colour rainbow / cycle need 2:
  checked in the bridge, one colour stands still). Per-key picker: `KeyColourRecommendation`. Focus: `ColourLibrary.
  FocusPresets` (focus / short / long) in `ShowFocusPresets`. `--shots` now runs off-screen and also saves
  `colour-picker.png`.
- **v1.9.6 lights off:** `[keyboard] base = off` (Lighting › Source › Off, `SrcOff`): the bridge's `BASE_NONE` draws
  black, per-key colours / lock keys / ripples / battery bars still go on top (checked by FRAME: only those lit).
  `[battery] indicator = off`: keyboard set to "follow lighting" (`51 0A` 0) and `DrawBatteryBars` keeps the 4 bars
  black. Onboard sync stores Off as static black. Coloured now: "Edit" (outline + colour picker); group colour picker
  shows the recommended colour.
- **v1.9.6 preset preview (user picked "live preview + banner"):** bridge `PREVIEW <look>|-` (`PreviewLook()`, in the
  settings signature; replaces the profile's look while it lasts, ends 15 s after the last repeat). App
  (`MainWindow.Looks.cs`): `Previewing` = the preset being edited isn't the profile's; `UpdatePreview` (from
  `FillLooks`) shows `PreviewBanner` + sends PREVIEW only on Lighting › Presets with the window shown; `RefreshStatus`
  repeats it; `EndPreviewIfAway` (from `PageShown` / `UpdateTimers`) goes back to the profile's preset on any page /
  tab change or when hidden. Wording: "Source" → "Lighting mode" (Effect · Solid colour · OpenRGB sync · Off).
- **v1.9.6 bars follow the lighting + show the charge:** `[battery] indicator = lighting_levels` (UI: "Follows the
  lighting" + the `IndicatorLevelsBox` checkbox; `ShowIndicator` / `IndicatorChanged` in `MainWindow.xaml.cs` map it
  to the combo + checkbox). Bridge: keyboard set to "follow lighting" (`51 0A` 0), `DrawBatteryBars` blacks out the
  bars above the charge (4 > 75 %, 3 > 50 %, 2 > 25 %, else 1), lit ones keep the frame's colours (FRAME check
  2026-11-19 at 69 %: 3 lit, 1 dark). Since v1.9.6 every battery-light key (`gauge`, `low`, `indicator`,
  `indicator_on`, `bar_colors`, `bar_steps`) is a profile key (`SlotStore.IsProfileKey`; bridge mode 3). The "This preset
  has its own battery lights" checkbox is gone (user); `LookStore.MigrateBattery` copied a look's own values (or the
  PC-wide ones) into each profile once (`[battery] per_profile = true`, backup `ClaymoreIIBridge.ini.v196-backup`).
- **v1.9.6 battery card (user):** "Leave as it is" removed (an old `default` shows as "Shows the battery level",
  nothing written until changed). One description per mode (`ShowIndicatorParts`, `IndicatorHint`); the colour row
  (`BarColorsPanel`, labels "4 bars · over 75 %" …) + `ColourLibrary.BatteryPresets` (6 four-colour sets) only for
  "in my colours". `[battery] bar_steps = 75,50,25` (`BarSteps`/`BarSteps_Commit` in `MainWindow.Looks.cs`, bridge
  `BarsLit`, part of the battery keys a preset can own): the % for 4 / 3 / 2 bars, used by "in my colours" and by
  "follows the lighting + charge"; the keyboard's own mode keeps its firmware steps. Those steps aren't published
  (ASUS manual only: below 25 % the logo breathes red); one forum report saw 3 bars at 71 %, which fits 75/50/25.
  FRAME check at 68 % with 80,70,60: 2 bars in both modes. `--shots` also saves `battery-card-<mode>.png`.
- **v1.9.6 Focus used-up keys:** "A colour" opens the picker with `ColourLibrary.RecommendSpent` (hue furthest from
  the 3 phase colours = middle of the biggest gap on the wheel, dim and a little muted: HSV(h, 0.7, 0.32); no clear
  hues → dim violet). Classic red / green / blue → dim purple.
- **v1.9.6 profile switch (user: "sometimes didn't apply and turned back to the old one, sometimes lags"):** cause:
  the keyboard's first status reply after a switch can still name the old profile, a reply can be lost on the dongle,
  and a switch sent while the keyboard still loads the previous one is dropped (seen in the UI test: 3, 4, 3 at 150 ms
  ended on 4). Bridge `SwitchProfileTo` (Fn + n and `ONBOARD SWITCH`): takes effect at once (lighting follows without
  waiting), ignores replies naming another profile for 2.5 s, asks again, and re-sends the switch twice at most while
  the keyboard still reports another one ("Profile switch to n sent again"); after that the keyboard's word wins
  ("not confirmed" in the log). App `SelectProfile`: doesn't follow another profile until the bridge reports the one
  asked for (`_switchTarget`) or 5 s pass. Header profile buttons react to Checked / Unchecked (so a UI Automation
  toggle switches too). Also fixed: `PREVIEW -` now reloads at once (`settingsTouched`; it waited up to 10 s).
- **v1.9.6 link quality (user: "ms or rssi … dongle connection quality"):** the keyboard reports no signal strength
  we know of, so the bridge measures the answer time of its status query (`00 12`, every 3 s; `LinkQuerySent` in
  `HidWrite`, `LinkReplied` in the reader) and the share of the last 20 with no answer within 1 s. STATUS
  `link_ms` (median) `link_lost` (%) `link_n`. App: `BatteryMath.LinkQuality` (our own thresholds: Weak = 20 %+ lost;
  Fair = 5 %+ lost or 40 ms+; Good) shown as "Wireless · good (7 ms)" on Home, Device › Overview and Device › Battery,
  details in the tooltip (`LinkDetail`). Measured 2026-11-19 on the dongle: 7–18 ms, 0 % lost.
- **v1.9.6 keyboard sleep (user: "the sleep is broken"):** in app mode the bridge sends a frame at least once a
  second and a status query every 3 s, which probably counts as activity, so the keyboard's own sleep timer
  (`keyboard_sleep`) never ran out (UNVERIFIED, desk test G3). Now: when `keyboard_sleep` isn't `never` and
  `GetLastInputInfo` (time of the last input only, never which key) says the PC has been idle for `IdlePauseAfter`
  = 10 s (user, 2026-11-19: was 60 s; no setting on purpose), `kbIdlePaused` stops all writes (frames, status and battery queries; the frame is still drawn once a second
  for FRAME / the app's map). The first input resumes at once (`resendFrame`). Log: "PC idle for 10 s: keyboard
  left alone …" / "Input again: lighting resumed". Also counts as activity (`lastBridgeActivity`): a settings load
  and every app order except the questions STATUS / FRAME / KEYS / LEARN GET / FOCUS POLL (so the selftest and a
  running focus timer or preset preview keep it awake). Not during a blackout (its black frame still goes out). The PC
  itself (S3 only, idle sleep "never" on the test PC) wasn't involved: no PC sleep since 2026-11-13.
  **Verified 2026-11-19 (G1–G3):** on the dongle the keyboard now sleeps; a key wakes it, a mouse move doesn't (a
  sleeping keyboard ignores our frames). On the cable it never sleeps.
  **v1.9.7 redesign:** `SleepLimit()` = our own timer (`keyboard_sleep` on the dongle, default 3 min; `cable_sleep` on
  the cable, minutes or never). When reached, `kbIdlePaused` + one all-black frame (`idleBlack`, then
  `idleBlackSent` = no more writes or queries). `ApplyPower` always sends sleep code 0 (1 min) in app mode (FF for
  never), the real code in onboard mode. Not in onboard mode. Log: "No input for n min: lights off…" / "Input again:
  lighting back" (no longer written when a blackout starts). Test command `KBSLEEP <hex>` sends a raw `51 38` code. v1.9.7 no-battery check: `zeroVoltReads` — 3 zero-voltage `12 01` readings in a row (the first one
  after plugging the cable in is 00 00 with the battery in).
- **v1.9.6 indicator read-back:** the keyboard read back "shows the battery" (`indicator=1`) while `lighting_levels`
  was set: the `51 0A` write came together with a profile switch and was dropped while the keyboard loaded the profile.
  The loop now compares the read-back with what the setting needs (battery = 1 unless no battery, the other modes 0)
  and re-applies (`appliedPower = ""`) at most every 10 s, not within 3 s of an apply ("Keyboard's indicator setting
  read back as …: sent again").
- **v1.9.6 window / screenshots:** default window height 1000 (was 880; capped to the work area). `--shots` also
  saves every inner tab of each page (`<theme>-<Page>-<tab>.png`); README pictures come from it.
- **v1.9.6 tests (user: faster, cover the new features):** selftest waits for the bridge's "Settings loaded" line
  (`WaitLoaded`) or polls (`Until`) instead of fixed sleeps: ~30 s (was several minutes); new: all effects, colour
  lists, lights off, battery bars (off / follow + charge / my colours with own steps / per profile), profile switch
  sticks, preset preview. uitest polls too (~85 s) and adds colours +/−, picker palettes + recommended, lighting mode
  Off, preset preview banner, battery card, link quality, header profile switch. Both print a pass / fail total.
  Note: uitest still takes the keyboard focus for a moment when dialogs open (file dialogs, name dialog, picker).
- **Tests:** selftest adds used-up keys (colour / none) and brightness (static colour + per-key); uitest adds the
  macro set ⋯ menu (duplicate, rename, reset all keys).

## 5q. v1.9.10 UI rules and words (2026-11-25) — keep new pages to these

**Type scale (v1.24, owner: "too many font sizes") - only these sizes:**
- 11 = labels inside charts / the map, badges and pills ("Active", "Live", the version label).
- 12 = secondary text: muted lines, hints, legends, footnotes (`Ui.Foot`), captions under a value.
- 13 = body: labels, values, rows, buttons, inputs, empty states. A card's main line is 13 regular (not bold).
- 15 Bold = card / section titles (`SectionTitle`, `Ui.Title`), small window titles.
- 20 Bold = figures in a row of statistics, dialog / small-window headings.
- 26 Bold = page title (`PageTitle`). 32 Bold = the one big number of a card (battery %, focus time).
- Icon glyphs (Segoe Fluent Icons, emoji) are outside the scale. Brand text in the rail stays 16.

**Look**
- Cards (`Card`) hold everything; no loose notes between cards. A card = `SectionTitle` + rows + at most one `Hint` at
  the end. Sub-headings inside a card use `SectionTitle` with top margin 16.
- A setting that applies at once and is on/off = `SwitchRow` (text left, wraps; switch right). A check box only for an
  option inside a form, list or dialog that is saved with it. Choices of 2–4 = `ChipRadio` / toggle chips; more =
  combo box (wide enough for the longest item — no truncation).
- Rows with a label: label column 110–150 px, control left-aligned after it; the value of a slider on the right
  (`RowValue`).
- At most one accent button per card, for the action that commits (Save, Start, Sync to keyboard, Add, Use for this
  profile). Opening something (Open OpenRGB, Edit preset, Battery lights) is a normal button or a link.
- Buttons that open a dialog or ask for more end in "…" (one character). Destructive buttons say what they remove
  and only show when there is something to remove.
- No text wraps at 1300 px unless it is a paragraph (mark it `Tag="wrap"`); no page or tab scrolls at 1360 x 1000
  (`--fitcheck`) — v1.11: in every language (`tools\fitcheck.ps1 -Lang …`); every text in code goes through `L.T` /
  `L.F` (see "v1.11" below).

**Words** (English UI, British spelling: colour, minimise)
- Card titles are names ("Key ripples"), not sentences; page subtitles list the tabs in their order.
- Percent "80%" (no space); times "3 minutes", "1 h 20 min"; ranges with an en dash "75–51%".
- **Profile** = one of the keyboard's 6 slots (1–5 + Default). **Preset** = a lighting setup a profile uses (old
  word "look" only in code / file names; v1.9.17 renamed old "… look" presets once). **Macro set** = the keys' jobs
  a profile uses. The UI says "stored on keyboard" (code: onboard). **Bridge** in code = "background service" in the UI. **Lighting mode** = Effect / Solid colour / OpenRGB
  sync / Off. **Battery lights** = the 4 light bars + logo (indicator) and the key gauge (v1.9.17: "Light bars", "Key gauge").
  **Macros and key changes** = the macros on / off switch. Tabs in running text: "Lighting › Keys & Groups". **Focus mode** / **focus timer**.
- Say what happens, not how ("Lights off when the PC sleeps"), mark guesses "(unverified)".

## 5r. v1.9.11 Armoury Crate findings built in (2026-11-26)

From `docs/armoury-crate-findings.md` (ROADMAP "v1.9.11"). Everything below is built and compiles; nothing new was
tried on the keyboard yet (desk tests M1–M9 in `docs/desk-tests.md`).

- **Dongle link, Armoury's way** (`Bridge.Keyboard.cs` "v1.9.11 dongle link", `Bridge.Loop.cs`):
  - `linkState` comes from the dongle's own event `03 81 03 00 01/00`, matched in `HandleReport` on the dongle only,
    with the rest of the report zero. The fallback is the `12 00` reply byte [12] (`FF` = down).
  - `KbReady()` is true on the cable, or on the dongle once the link has been up for `LINK_SETTLE_S` (6 s); `FramesReady()` (the HidWrite gate and the frame path) after `FRAME_SETTLE_S` (1 s, user 2026-11-26: with 6 s the onboard profile showed after every wake). The loop
    gates everything on it: status / battery queries, `ApplyPower`, `HandBack`, the indicator re-send, `DiagBattery`
    and frames.
  - `HidWrite` throws for every other caller while not ready. The only exception is `LinkProbe()`, the one `12 00`
    allowed while the link is down or unknown: on open, in the reconnect watchdog, and once a minute while the PC is
    in use and the link is down.
  - On resume over the dongle nothing is sent or reopened. If Windows re-plugged the dongle, the failing read of the
    old handle (`Reader`, `openGen`) sets `reopenKeyboard`. The cable keeps the old reopen-on-resume.
  - Fixed on the way: a "sleeping" `12 00` reply on the dongle (all keyboard fields 0) used to set profile 0 and the
    numpad side to "left". Keyboard fields are now only taken when [12] ≠ FF and [9] ≠ 0.
  - STATUS has `link=none|cable|unknown|down|wait|up`. The app shows "keyboard asleep" / "linking…"
    (`BatteryMath.LinkAsleep`).
- **Hardware key jobs** (`Bridge.Hardware.cs`):
  - `HW <key> <action>` writes `51 20 id 00 target` + `50 55`. A combo (`key:Ctrl+C`) is written as a hardware macro:
    `51 20 id 00 FF`, `51 18 01`, `53 id count cont` + 4-byte steps with an `FF` end marker, then `50 55`.
  - Key ids: the `HW_IDS` table, IBM key-position numbers. F2, A, B and C are verified; the rest are unverified.
  - App: the "Store on the keyboard" check box in the key editor saves `hw:<action>` in `[keys]`, and the hook ignores
    `hw:` keys (the keyboard already sends the new key). Remove / change sends `HW <key> default` first.
  - Wait 3 s for the reply (`BridgeClient.SlowCommandAsync`).
- **Re-pair dongle** (`Bridge.Hardware.cs` `RunPairing`, app `MainWindow.Device.cs` `RepairDongle_Click`): verified on the keyboard 2026-11-26 (M4). Test-only control commands `PAIR CLEAR` (steps 1–5, does not unpair) and `PAIR UNPAIR` (steps 1–6, really unpairs) — no UI;
  - `PAIR START` / `PAIR GET`, cable + dongle only.
  - v1.24.2 wheel speed measurement: bridge `WHEEL MEASURE ON|GET|OFF` (`Bridge.Numpad.cs`; `WheelTakesOver` is false while
    it runs, so the keyboard's own volume wheel works; steps = consumer reports, a 700 ms pause ends a "turn"; GET →
    `rate= cur=steps:ms turns=steps:ms;…`, memory only, ends 60 s after the last GET). UI: Keyboard check window
    section "3. Wheel speed" (raw codes became "4.", its list shows only when ticked). Goal: replace the guessed
    `WheelSpeed` 45 / 100 ms → 3 / 2 steps with the keyboard's measured behaviour (desk-tests N10). Done: no speed-up measured, multiplier removed; no automatic verdict in the window (it can't know how far a turn went).
  - v1.24.2 `PAIR READ` (owner, 2026-12-06): unlock both, read both sides' 17 bytes (`FA 20 02`), leave; changes nothing.
    `PAIR GET` → `read:same|k=..|d=..` or `read:different|…`. The Device button is now "Dongle pairing…": it reads first and
    offers re-pairing only when the two differ (or "Re-pair anyway"). Reason: the third "lost pairing" had the SAME data on
    both sides - the link was stuck, and the read + a dongle replug brought it back (desk-tests M3).
  - While it runs, `pairingActive` makes `KbReady()` false and `HidWrite` refuses every thread except the pairing one.
  - The dongle's vendor handle is opened on its own, with its own reader. `PairReply` takes the FA / FF AA replies.
  - Errors after step 4 say "cleared": the old pairing is gone, so the user needs a retry or the ASUS tool.
- **Low-battery alert** `[power] low_alert = default|never|25|50` → `51 3A` in `ApplyPower`. UI: Device › Sleep and
  power.
- **Mouse buttons**:
  - `mouse:left|right|middle|back|forward` (`SendMouse`, MOUSEINPUT).
  - On a key it is held like the button; on M1–M4 per edge; in `RunAction` it is a click. UI: the "Mouse" chip.
- **Gaming mode** `[gaming] block_alt_tab / block_alt_f4`, per profile (`SlotStore.IsProfileKey`, parse mode 3). The
  hook drops Tab / F4 when `LLKHF_ALTDOWN` is set. UI: two switches on Keys under the macro set.
- **`.rog`** (`Services/RogFile.cs`, `MainWindow.Rog.cs`, Profiles page buttons):
  - Import fills the profile's onboard slot (effectID = the keyboard's effect type, verified for 6 / 0), its indicator
    and gaming mode, plus the global power settings. Armoury key functions are not taken over.
  - Export writes the same fields with an empty keyList; whether Armoury accepts that is unverified.
- **Battery 0 %:**
  - `BatteryLearn.Empty` is now 3490 (it was 3730, from a link loss, not an empty battery).
  - The built-in curve's points from that run are rescaled onto the keyboard's own 39–100 %. Below 3.73 V it uses a
    typical LiPo shape (unverified). `typicalFullMinutes` is now 3770.
  - User, 2026-11-26: the keyboard's own % is shown everywhere again (`BatteryMath.Shown` / `ShownText` = `s.Battery`,
    also used for the low warning). The voltage / usage estimate (`EstimateShown` / `EstimateText`) is only on
    Device › Battery, labelled "App estimate from usage".
- **App kept running** (user, 2026-11-26):
  - The bridge's `KeepAppRunning` (`Bridge.Loop.cs`) checks every 30 s, starting 20 s after the bridge starts. If no
    `ClaymoreIIControl` process runs in this session, it starts the command from the app's HKCU Run entry
    "Claymore II Control (tray)". No entry means the tray icon is off at sign-in, so the bridge leaves it alone.
  - The tray Exit and the updater send `APP EXIT`, which stops the restarts until the app is seen running again.
  - `install-simple.ps1` reopens the tray app after installing.
  - Tested 2026-11-26: a killed app came back after 12 s; after `APP EXIT` it stayed closed.

## 6. Next: M5 = v1.5 "Release" (then v1.6, …)

Goal (ROADMAP): someone else can install it from GitHub. Release builds, README with screenshots, licence,
installer polish. Ask the user before deciding: which licence; whether the repo becomes public (the standing rule
is private); self-contained app vs. needing the .NET 10 Desktop Runtime; whether a downloadable release (zip) with
a one-click installer replaces "build it yourself". Don't add features in M5 unless the user asks.

## 7. Release checklist

Build (`.\build.ps1`) → install → check `STATUS` shows the new version → user tests on the keyboard → update
`ROADMAP.md` status + decisions, `README.md`, `CLAUDE.md` → commit, tag `vX.Y`, push to private
`TheGed/Claymore-II-Control` (only when the user asks) → hand-off note for the next chat.

### v1.9.11 late additions (2026-11-26)
- Bridge dongle traffic (Bridge.Loop.cs `DongleGap` / `QueryGap`): frames over the dongle at most 15/s; after any `00 12` question (Bridge.Keyboard.cs HidWrite -> `queryQuietUntil`) no frame for 150 ms, and a question waits for 100 ms without frames (max 5 s). `link_lost` counts unanswered questions - our own traffic, not a radio measure (desk test: static 0 %, Type heat 21-40 % before the quiet window, 5 % after).
- Stuck-key guard (Bridge.Hook.cs `ReleaseHeld`): on a real dongle link down / up the keys our hook still sees held get a key-up (count logged, never keys). `KeyHook` wraps `KeyHookBody` and logs the slowest call once a minute (>= 15 ms).
- Link down reason (`linkDownWhy`, STATUS link=down|off|lost): off = lights were on (app control).
- Control `APP QUIT` (tray Exit): hand back to onboard lighting, then the bridge exits. `APP EXIT` (updates) only stops the app restart.
- App: a second `--tray` copy exits without showing the window (App.xaml.cs). Home: Keyboard / Battery history / Macros cards (MainWindow.HomeCards.cs), `StatusLayout` (even gaps), `MainWindow.LinkPill.cs`; `Cap()` for standalone fragments; titles / tabs / nav in Title Case (buttons, labels, hints stay sentence case).

### v1.9.11 additions after the limit reset (2026-11-30)
- **Home title links:** `MainWindow.HomeCards.cs` `HomeTitleTargets` (card id → page, tab) + `HookHomeTitles()` (called first in `BuildHome`): finds each card's `SectionTitle` TextBlock, adds a gray "  ›" Run, hand cursor, tooltip, hover accent/underline, click → `Select(page, tab)`; ignored while `_homeEdit`. Status/Keyboard card has no title → no link.
- **Focus history:** `FocusPage.xaml` `FocusDatePick` + `FocusRecentTitle`; `MainWindow.Focus.cs` `_focusDay` / `FocusPickDay()` (chart day columns are clickable, the same day again = back to recent sessions; `FocusWeekMove` clears it). Session lines show the real minutes. `FocusTimer.Skip()` → `Next(wait:false, start:true)` = starts the next phase regardless of auto-start.
- **Wheel steps (v1.24.2, measured):** no acceleration - the keyboard's own volume wheel gives ~18 steps a full turn at any speed, so every mode is one unit a step (scroll / hscroll / zoom one notch, brightness 2 %, volume 2 % by Windows). The old `WheelSpeed` (< 45 ms → 3, < 100 ms → 2) is gone: normal turns have 7–40 ms between steps.
- **Heat privacy:** `Bridge.Effects.cs` `heatAny` + `ClearHeat()`; the loop clears it as soon as `cfg.Effect != "heatmap"`.
- **Link texts:** `BatteryMath.LinkAsleep` ("keyboard off or out of range" for `link=off`), `LinkQuality` limits 15/40 %, `LinkDetail` "Answers: …" (not a signal reading). Device › Battery label "Answers".
- **Light column:** `Bridge.Loop.cs` `SampleLight()` every 1 s / `TakeLight()` per history row → `battery-history.csv` column 6 `light` (0-100 average of the sent R,G,B; -1 when onboard drew the lights). Older rows have 5 columns.

### v1.9.15 (2026-11-30): fixes from the Fable review (`docs/review-2026-12-fable.md`, security part)
- **S1 safe names:** bridge `SafeName` (`Bridge.Settings.cs`: `[profile] look`, `[macros] set`, Apps.ini program /
  `profile` / `macros`, `PREVIEW`) and app `Services/SafeNames.cs` (`FileIn`, used by every `FileOf` in LookStore /
  ProfileStore / MacroSetStore / GameStore). Rule: no invalid file-name chars (so no `\ / :`), no `..`, no outer
  spaces, ≤ 100 chars; anything else = empty in the bridge (one log line), `_unsafe-name_.ini` in the app.
- **S2 run: macros:** bridge `RunAllowed` (`Bridge.Hook.cs`): http(s) links, a bare program name, or a path on a local
  (non-network) drive; UNC, `\?\`, mapped network drives, other link schemes refused + logged. Restore
  (`MainWindow.Backup.cs` `RiskyMacros`): every `run:` / `text:` in `[keys]` / `[special]` of the chosen entries is
  listed unticked (`Dialog.Pick(..., allowNone: true)`); unticked lines are left out of the written file.
- **S3:** `MainWindow.LogExport.cs` `HideAppNames`: app.json in the bug-report zip gets `NotifySeen` / `NotifyApps`
  ids + names as notify1…, `LockApps` as a count; README.txt of the zip says so.
- **S5 / S6:** the control dispatch in `Bridge.Loop.cs` is inside one try/catch (reply `ERROR <type>`, log line
  "Control command failed"); `Fin()` rejects NaN / Infinity (NOTIFY, FOCUS, FLASH, ini numbers). `POWERRAW`, `KBSLEEP`,
  `FRONT`, `PAIR CLEAR`, `PAIR UNPAIR` answer `<cmd> error=off` unless `[debug] desk_tests = true` (or `--sandbox`);
  `tools/selftest.ps1` writes that line into its test ini.
- **S7:** Lock me in reopens only a path seen this session or a bare `name.exe`. **S8:** Drive sign-in listener gives
  each connection 5 s, skips empty ones; downloads > 20 MB refused. **S9:** app.json written via `app.json.tmp` + move;
  unreadable file kept as `app.json.bad` (AppLog). **S10:** own Google client secret stored as `DriveClientSecretEnc`
  (DPAPI, `DriveBackup.Dpapi`); an old plain `DriveClientSecret` is moved on load. **S12:** `StartupManager.BridgePath`
  only next to the app (one folder up only in DEBUG); `build.ps1` copies the bridge into `build\app`. **S13:**
  OpenRGB `--profile` via `ArgumentList`. **S14:** E1.31 needs the whole `ASC-E1.17\0\0\0` id (`IsAcnId`). **O8:**
  `controlPrefix` built once.
- **S11 (not as asked, see ROADMAP):** the bridge can't clean up after an uninstall because the uninstaller deletes it
  too; README "Known limits" says what stays after an "all users" uninstall.
- **F9 panic key:** v2.0.0 (owner): **Pause held 3 s** (was both Ctrl + Esc 2 s, never found by the owner): `PanicDown` /
  `PanicUp` in the key hook (physical keys only, before macros; scan 0x45) start / stop a 3 s timer (Pause repeats and
  sends a real key-up on the Claymore II, measured 2026-12-06; the timer doesn't rely on repeat) → `PanicFire` →
  `SetIniValue([macros] enabled = false)`, reload, log, a MessageBox. Taught in the app: Home tip "Stuck key?" and the
  tooltips of the Macros switch (Home card, Macros & Wheel › Keys). `--safe` (bridge):
  macros, key changes and Alt+Tab / Alt+F4 blocking off for that run (not saved).
- **D7:** `tools/fuzz-bridge.ps1` (called by `build.ps1`): a sandbox bridge (own temp data folder, port 5581) gets
  every control command with empty / huge / NaN / path / long arguments (~870 requests); the build fails if it stops.


### v1.16 (2026-12-01): bug fixes (user's list)

- **Window scaling** (`MainWindow.Zoom.cs`): `RootGrid.LayoutTransform` = min(window width / 1360, height / 1000),
  at least 1, in 5 % steps (`ApplyZoom` on SizeChanged / StateChanged). Pop-ups are their own windows, so class
  handlers scale ToolTip / ContextMenu (owner in this window) and every ComboBox's `PART_Popup` child on DropDownOpened;
  the key pop-up card gets `ZoomTransform` in `OpenKeyPopup`. `PageColumn` MaxWidth 1240 → 1640 (wide screens). `--shots`
  renders at the scaled size; `CLAYMORE_SHOTSIZE=W,H` takes the pictures at another window size.
- **Map height** = `PageMapMax()`: Lighting 198, Macros 196 (+ any logical height above the 1000-high shape, max 300),
  Home unchanged. 198 is the most where no Lighting tab scrolls at 1300 x 1000 in de / ru.
- **`FillStack`** (`FillStack.cs`): a vertical stack whose last child grows to the bottom; the two column stacks of
  Device, Focus, Lighting (Effects, ROG Logo, Overview), Settings use it, and side-by-side cards in grid cells are
  `VerticalAlignment=Stretch`, so both columns end on one line. New two-column tabs should do the same.
- **Lighting tabs renamed** (headers only, Tags unchanged: Looks, Fixed, BatteryLights, NotifyLight, MoreLights, Layers):
  Effects, Key Colours, Battery, ROG Logo, Extra Lights (2 x 2 grid), Overview. Texts "Lighting › …" follow.
- **Home:** `GlanceItem` sets Foreground = TextBrush (its own template got the default black); the Keyboard card's
  columns are equal stars, padding like At a Glance; the Focus card's phase line is one line + tooltip.
- **Numpad side remembered:** bridge `numpad-side.txt` (`LoadLastSide` at start, written in `SetSide`), app
  `AppSettings.LastSide` (set from STATUS, used by every `BuildKeys` fallback). Fixes lights stuck after wake: a bridge
  started while the keyboard slept used "right" and drew the wrong LED ids until its first side query. Bridge 1.16.

### v1.15 (2026-12-01): keyboard map redone (user, before the desk tests)

- **Five key looks** (`MainWindow.Map.cs`, picker `MainWindow.KeyLook.cs`): `3d` (one realistic style; replaced
  glow / 3d / 3dsoft / real), `neon` (Neon line; was outline), `glass` (was fill), `ink` (light board, the cap is the
  light) and `minimal` (neutral cap, colour as a bar). `NormLook` maps old saved names; default `3d`. Per look:
  `CapRadius`, `EdgeWidth`, `KeyEdge(brush)` (used by `ResetKeyBorders` too), `CapBackground`, `UnlitCap/UnlitEdge/
  UnlitInk` (M1-M4: **never lit**, they have no light). `DrawUnder` draws the plates in the look's colours (3D brushed
  metal, Glass with two colour clouds `GlassClouds`) and per key the 3D shadow + light leak / Neon halo.
- **Legends centred** (`Legend`): one line sized by length, the shifted sign small above (`KeyboardLayout.ShiftLabel`,
  read from the label layout with Shift down), numpad second functions small below (`NumSubs`), map-only symbols for
  wide keys and arrows (`MapIcons`). `LegendLift` keeps them above the badge band. Font **Chakra Petch** SemiBold/Bold
  (`Fonts/`, OFL; user: the real legend font is ASUS's own drawing).
- **Legend readability per frame:** `_inkLegends` (every key's lit legend lines) + `LegendFor(colour)` in `ShowFrame`:
  Ink flips dark/white; 3D and Neon go grey when the key is off (`IsOff`, strongest channel < 70) or too light on 3D's
  light caps; Glass turns dark on a near-white key. A white core copy (opacity .22-.28) sits over lit legends in Neon
  and dark 3D so deep blues read.
- **Badges** (`AddBadges`): 15 x 13 tabs flush in the cap's bottom corners following its radius — brush bottom-left
  (fixed colour, Segoe Fluent  since the user swapped the lock; a grey rim when the colour is near black; Ink: dark tab), M bottom-right (#E9EAED, Ink: dark). Two
  tabs = 30 px on a 36 px cap: they never touch. `_lightMarks` / `MakeRoomForBadge` / `_hasFix` are gone.
- **`--mapshots <folder> [themes]`** (with `--uitest` + `CLAYMORE_DATA`): `MainWindow.MapShots.cs` renders every look
  with a rainbow and demo badges (fixed, macro, both, black fixed, two-piece Enter, numpad, M keys) to
  `<theme>-<look>.png` (2x) + 4x crops `-badges`, `-numpad`, `-right`. Nothing is saved.
- **Asleep vs off** (`bridge/Bridge.Keyboard.cs` `KbMaySleep`): at a dongle link drop with our lights on, the drop is
  "down" (asleep) when no key of the keyboard was pressed for `SleepLimit()` + 60 s (`lastNormalKey`), else "off".
  Only the drop itself shows "asleep"; the sleep-timer pause alone shows the Layers "lights went off" line. Unverified (M12).

### v1.14 (2026-12-01): simpler Home (D9)

- `HomeStandard` (MainWindow.Home.cs) = `glance:L,map:L`. New card `CardGlance` (Pages/HomePage.xaml, id `glance`):
  three `GlanceItem` buttons (style in App.xaml: flat, whole area clickable) in `HomeGlanceGrid` (3 columns, 1 when
  the card is 1 column wide, `ApplyCardSize`). `UpdateGlance(s)` fills `GlConn/GlConnSub` (signal pill via `SetSignal`
  on the dongle, else `ConnWords`), `GlBat/GlBatBar/GlBatSub` (`BatteryMath.Shown` = the one battery number),
  `GlProfile/GlProfileSub` (`SlotStore.Label(_slot)`, then app rule / stored on keyboard / preset). Called from
  `UpdateHomeCards` and from `RefreshStatus` (every status, also when the service is gone).
- One-time switch: `AppSettings.HomeSimple` false → saved `HomeCards` moves to `HomeCardsOld`, `HomeCards` = null
  (standard). Edit Home shows `HomeOldBtn` "My old cards" while `HomeCardsOld` is set (`HomeOld_Click`, Undo).
- The old cards are unchanged and still filled (the Keyboard card's `HomeConn` etc. keep updating while hidden).
- uitest: `home-cards` checks the glance card + `HomeSimple` + adding "Profiles on the Keyboard" back; `link` reads
  `GlConn`; `home-edit` / `undo-tips` work with the 2-card standard.

### v1.13 (2026-12-01): game preset (F11), preset as a short code (F13)

- Both are items of the preset **Manage…** menu (`Pages/LightingPage.xaml` → `MainWindow.Looks.cs` `LookGame_Click`,
  `LookCopyCode_Click`, `LookPasteCode_Click`). No bridge change.
- **F11 (`GamePresetWindow.cs`, code-only dialog):** key-set toggles (`Sets`), key colour (ColorPickerWindow), "Rest of
  the keyboard" 0–60 %, name. `Create(from)` = `LookStore.Create(name, from)` + `[effect] brightness` = dim level +
  `[keyboard] fixed_brightness = 100` + `[fixed] <key> = colour`. The rest dims because the one lighting brightness
  covers every source; per-key colours have their own brightness.
- **F13 (`Services/PresetCode.cs`):** `Encode(IniFile)` = `CL2P1.` + base64url(deflate("section.key=value
"…)).
  `KindOf(section, key)` is the allow-list (keyboard base / base_color / fixed_brightness, effect keys incl.
  `speed_*` / `beam_width_*` / `reverse_*`, ripple keys, `[fixed]` only for names in `KeyboardLayout.NamesFor`, `[locks]`);
  `ValueOk` checks each value by kind. `Decode` caps the code at 8 KB and the text at 16 KB (no zip bomb), drops
  every line that fails, needs at least one keyboard / effect line. `CreateFrom` = defaults + the code's values.
  Encode uses the same checks, so a code never carries more than a paste would accept.
- uitest group `preset-code` (copy → paste → same effect + colour; game preset file has `W = FF3B30`, brightness 15);
  saves and restores the clipboard text. Note: uitest runs the INSTALLED app unless `-Dir <repo>\build\app`.
- Ripple card on Presets: label column `Auto` (min 150) so long translations don't wrap / make the tab scroll.

### v1.12 (2026-12-01): typing-language light (F3), tap / hold keys (F5), fewer nouns (D3)

- **F3 (`bridge/Bridge.Layers.cs`):** layer `lang` (`L_LANG`), drawn after the logo in `Render`. `PollLang` (worker loop,
  and `LangKeyUp` from the hook asks for a check after every key-up) reads `GetKeyboardLayout` of the foreground
  window's thread only → culture name (`langNow`, STATUS ` lang=`). `[langlight] on / target (logo | key name) /
  <culture> = RRGGBB` (full name first, then the 2-letter prefix). Logo target gives way while the notification light
  plays. App: Lighting › More Lights card (`MainWindow.Layers.cs`: `InputLanguages()`, `BuildLangRows`,
  `SaveLangDefaults` on switch-on), Layers row "lang".
- **F5 (`bridge/Bridge.Macros.cs` + `Bridge.Hook.cs`):** `[hold] <key> = <action>` in the macro set (`Settings.Hold`,
  `[macros] hold_ms` 100-1000, default 200). The hook (before the macro lookup) holds back a new press of a `[hold]`
  key (`TapHoldDown`); key-up before the time = tap (`RunTap`: the `[macros]` action or the key itself); the time
  running out or another key going down = hold (`FireHold`; that other key is re-sent after it when it is a plain
  key). Injected keys are skipped, so uitest / selftest can't test it (desk tests V5-V7). App: "When held" on
  Macros › Keys (`MacroHold`, `HoldJob` / `HoldPicked` / `ShowHold` in `MainWindow.xaml.cs`); a hold-only key is saved
  as `[hold]` only. Backups count `hold` as risky like `macros`; the bug-report export drops it.
- **D3 words:** a profile *has* its lighting and keys; `SharedWith(n, name, look)` (`MainWindow.ProfileCards.cs`)
  names the other profiles using the same preset / key set — "shared" is shown only then.
- **Built-in key-group names** are translated where shown (`L.T(g.Name)`); `KeyGroups.IsBuiltIn` / `CheckName` match
  both the id and the translation. `tools/i18n.py` collects them (`name_keys`).
- `tools/fitcheck.ps1 -Shots` saves page pictures per language (`%TEMP%\ClaymoreFit-<id>\shots-<lang>`).

### v1.11 (2026-12-01): languages (review D8)

- **Rule for every new text:** the English text is the key. Code: `L.T("Save")`, with values `L.F($"{n} keys")`
  (`Services/Loc.cs`, global alias `L` in the csproj; the key of `L.F` is the composite format, "{0} keys"). XAML:
  nothing to do — `L.Apply(this)` after `InitializeComponent` (MainWindow + every page) translates Text / Content /
  Header / ToolTip / Title / AutomationProperties.Name / Runs set in XAML; bound texts and TextBoxes are left alone.
  Code-only windows call `L.T` themselves. Never wrap ids: page / tab names in `Select(...)`, ini values, `Tag`s,
  key names, texts compared with `==` (translate where it is *shown* instead, e.g. `L.T(q)` in LinkPill), log lines,
  `const` strings (C# needs a constant; use `static string X => L.T(...)`), default parameter values.
- **After changing texts:** `python tools\i18n.py keys` (writes `Lang\keys.json`: every key + the file it comes from),
  translate the new keys into the 11 `Lang\<code>.json` (brief: shared notes `translate-brief.md`; glossary there),
  `python tools\i18n.py check` (missing / unused / placeholder errors per language). `python tools\i18n.py scan`
  lists string literals not yet wrapped with a UI / ? guess (`wrap plan.txt` wraps the ones marked UI).
- **Languages:** `L.Languages` (en, tr, de, fr, es, pt-BR, ru, zh-Hans, ja, ko, pl, it). `AppSettings.Language`
  (null = Windows display language, `L.Resolve`). Read once at start; Settings › Appearance › Language shows
  **Restart now** (`App.RestartOnExit`: the single-instance mutex is released in `OnExit`, then the exe starts again).
  `--lang <code>` forces one, `--uitest` forces English (uitest finds some controls by their English names),
  `--langmissing <file>` writes the keys asked for without a translation when the app exits.
- **Fitcheck per language:** `pwsh -File tools\fitcheck.ps1 -Lang en,de,tr,ru -Width 1300,1360 [-Fresh]` (sandbox
  bridge with its own id, copy of your data or an empty folder; prints wrapping / SCROLL lines per language).
- **Installer:** `install/Languages.iss` ([Languages] with Inno's .isl files + `[CustomMessages]` for our texts, used
  as `{cm:Name}` / `CustomMessage('Name')`); `ShowLanguageDialog=auto`.
- Not translated: the bridge (its message boxes / hints), logs, the bug-report README, key names, built-in key-group
  names (`KeyGroups.BuiltIn`, they are ids too), theme / palette names are translated only where shown (`L.T(p.Name)`).

### v1.10 (2026-12-01): named pipe + pushes (review D1), numbered file names (D2)

- **Pipe (`bridge/Bridge.Pipe.cs`, new):** `ClaymoreIIControl-<user SID>` (sandbox: `…-sandbox-<CLAYMORE_PORT>`), up to 8
  clients, `PipeSecurity` = this Windows user only (the app connects with `PipeOptions.CurrentUserOnly`). UTF-8 lines
  ending in `\n`. One request → one reply line, in order; every request is answered by the worker loop
  (`PipeService` → `HandleControl`, the same handler UDP used), the pipe threads only queue + wake it. Unknown →
  `ERROR unknown`, > 8 KB → `ERROR too_long`, no answer in 15 s → `ERROR timeout`. Pushes start with `EVENT `:
  `EVENT STATUS <status line>` (when it changes, at most every 500 ms; `lit=` counts only as dark / not dark),
  `EVENT FRAME <side> <hex>` (only to clients that sent `WATCH FRAME 1`, ≤ ~15/s, slow readers skipped),
  `EVENT FOCUSKEY`, `EVENT PROFILE` (replaced the named events `Local\ClaymoreIIControlFocusKey` / `…Profile`).
  No key file any more (`control.key` is deleted at start); the old UDP socket is only the loop's wake socket on
  port 0 (its packets are ignored). E1.31 5568 unchanged.
- **App `Services/BridgeClient.cs` (rewritten):** keeps one connection (retry 2 s, reconnect 1 s after a drop),
  `RequestAsync` (one at a time, default 1 s; slow commands 1.5 / 3 s; a late reply is skipped), events
  `StatusPushed / FramePushed / FocusKeyPushed / ProfilePushed / ConnectionChanged`, `WatchFrames(bool)` (only while
  the live map is visible). The 1 s status timer, the frame timer, the battery timer and the two event-wait threads
  are gone; the status timer only sends the `PREVIEW` keep-alive and refreshes OpenRGB. Polling left on purpose:
  Keyboard check window (300 ms), Lighting › Layers tab (1 s, `LAYERS` is asked, not pushed), the focus tick while
  focus mode is on, the 10 s "is the bridge running" check (mutex).
- **Tools:** `tools/bridge-pipe.ps1` (`Get-BridgePipeName`, `Ask-Bridge $msg [-Sandbox id] [-TimeoutMs]`) is used by
  selftest, uitest, fuzz-bridge, measure and battery-log. Sandbox ids: uitest 5600 + (checkout path % 300), fuzz
  20000 + PID, measure 30000 + PID, each with its own temp data folder. The uitest app copy's mutex / show event
  include the id too (`App.xaml.cs`).
- **Numbered files (D2):** presets are `Profiles\preset-NN.ini`, macro sets `Macros\macros-NN.ini`; the names are in
  each folder's `index.ini` (`[names] preset-01 = Ocean wave`). Everything else (Slots, Apps.ini, Games\*.ini,
  `[macros] set`) still names them by name, so the bridge maps name → file (`bridge/Bridge.Names.cs`, `NamedFile`,
  cached by the index's stamp; an id file that is missing falls back to the old `<name>.ini`). App:
  `Services/NamedIndex.cs` (`PathOf` = existing, `NewPathOf` = gives a new number, `Names`, `Rename` = one index
  line, `Delete`, `Migrate`). `ProfileStore.Index` / `MacroSetStore.Index`; `LookStore` + `GameStore` go through
  `ProfileStore`. `Migrate()` runs at every app start and after a restore: old name-files are copied to a number,
  the index is written, then the old files are deleted (the bridge always finds one of them); a name the index
  already has gets " (2)". Games\<exe>.ini stays keyed by the program name (already a file name from a checked
  list), Slots\<n>.ini were ids already. Backups: `index.ini` travels with its folder; the restore dialog doesn't
  count it and shows macro-set names from it.
- Desk tests T1–T7.

### v1.9.19 (2026-12-01): macros — text fields (F8) + recorder / step editor (F7)

- **Bridge** `bridge/Bridge.Macros.cs` (new): `ExpandTextFields` ({date} {time} {clipboard}, case-insensitive; the
  clipboard is read on a short STA thread, 1 s limit, 5,000 chars, never logged) + `AddTextInputs` (Unicode key
  events, `
` → Enter, `	` → Tab). `RunSeq(action, arg)` plays `seq:r<n>|+Key|-Key|w<ms>` on the thread-pool thread
  that `RunAction` runs on: one `SendVk` per step, waits in 50 ms slices so a stop is quick. `seqRunning` (by the whole
  action string) = second trigger of the same macro stops it, from any source (key hook, M keys, wheel). Keys still
  held are let go after every round and in `finally`; a loop with < 20 ms of waits sleeps 20 ms per round.
  `StopSequences()` is called by the panic keys. Key names = `VK` (same as `key:`). Self-check: `{date}`, unknown
  fields, Enter / Tab.
- **App** `MacroRecorderWindow.cs` (new, code-only card window): "Record delays" (on by default, locked while
  recording), Record / Stop, step list (Press / Release / Wait n ms, ✕ per step, waits editable), Add a wait, Delete
  all steps, Plays (1 / 2 / 3 / 5 / 10 / until pressed again; another saved count is kept as an extra item). Records
  only `PreviewKeyDown/Up` of its own window (`KeyNames.FromVk`, repeats skipped), stops on `Deactivated`, sends
  `PAUSE 1` every 20 s while recording (the bridge's pause lasts 30 s) and `PAUSE 0` after. `Parse` / `Build` /
  `Describe` are the one place that knows the format on the app side.
- **Keys page**: new `MacroType` item `seq` (chip "Recorded"), button `MacroSteps` ("Record or edit steps…"; the value
  lives in the hidden `MacroValue`), `MacroField` combo ("Insert field…" for Text, inserts at the caret).
  `MacroType_Changed` hides "Store on the keyboard" for seq / text / run.
- uitest group `macro-recorder` (fields + recorder window: add / delete a wait, empty macro refused). Desk tests S1–S6.

### v1.9.18 (2026-12-01): new lights as layers (review F12, F2, F4, D4, F1)
- **Bridge `Bridge.Layers.cs`** (new file of the partial class). Render (Bridge.Effects.cs) draws bottom-up: base
  (effect / static / OpenRGB / off, x brightness) → ripples → battery key gauge → light bars → painted keys (`[fixed]`)
  → lock-key lights → **level bar** → **mic light** → focus F-row → logo / notification → flash → **evening
  dimming** (scales the whole frame, last). Ids (`LAYER_IDS`): 0 none, 1 base, 2 ripple, 3 gauge, 4 bars, 5 fixed,
  6 locks, 7 level, 8 mic, 9 focus, 10 logo, 11 flash.
- **Owner per light (D4):** `LayersBegin / LayerSnap / LayerMark / LayerOwn` record which layer last changed each
  light; only while the app asked `LAYERS` in the last 5 s (`layersAskedTicks`), so normal frames pay nothing. A layer
  that paints a key in the colour it already had isn't seen (rare). `LAYERS` reply: `on=<ids switched on>
  base=<effect:name|static|follow|off> evening=<%> mic=<1|0|-1> idle=<0|1> owner=<one hex digit per light: keys in
  KEY_NAMES order, then Bar1-4>` (first answer after a pause: `owner=-`). Added to `tools/fuzz-bridge.ps1`.
- **F12 `[evening]`** on / from / to (HH:mm, local) / level (0-100; default off, 23:00-07:00, 30 %): `EveningFactor`
  fades over 10 min at both ends; `ApplyEvening` after every layer. Not in onboard mode (the bridge draws nothing then).
- **F2 `[levelbar] on`** (default true): `ConsumerReader` calls `LevelBarStep(mode)` on every wheel notch; in the
  Volume / Screen brightness modes keys 1-0 show `ReadOutputVolume` (IAudioEndpointVolume master scalar of the default
  output, grey while muted) or `monitorLevel` (set by `Brightness()` after its DDC/CI write) for 1.2 s; Render animates
  while it shows. Macros off = the wheel is volume, so the bar shows volume.
- **F4 `[mic]` key / color / toggle:** `PollMic` (worker loop, once a second, only with a key set) reads the default
  capture endpoint's mute flag (eConsole); `DrawMic` paints the key. `MicAction` = `mic:toggle|mute|unmute` and
  `media:micmute` (the Macros list's "Microphone mute on / off") in `RunAction`; `BuildSpecial` gives the mic key the
  job `mic:toggle` while toggle is on and the key has no macro of its own (like the wheel cycle / hold keys).
- **STATUS** new fields: `idlepause` (sleep timer has the lights off), `evening` (% now, 100 = none), `lit` (average
  of each light's brightest channel in the last frame, 0-100, -1 unknown), `mic`. `BridgeStatus.IdlePause / Evening
  / Lit / Mic`.
- **App `MainWindow.Layers.cs`:** Lighting › **More Lights** tab (`EveningOnBox`, `EveningFromBox` / `EveningToBox`
  half hours, `EveningLevel` slider `evening:level`, `LevelBarBox`, `MicKeyBox` (keys of the map), `MicToggleBox`,
  `MicColorBtn` = `PickColor_Click` tag `mic:color`; `LoadNewLights` from `LoadValues`, `NewLights_Changed`,
  `ShowNewLightsState`). Lighting › **Layers** tab: `LayerList` (top first, with the page / tab of its Edit button),
  `LayersHost` rows rebuilt by `RefreshLayers` (1 s `_layersTimer` only while the tab is shown, `LayersShown` from
  `PageShown`); `Key_LayerEnter` (hooked on every key / bar in `DrawMap`) fills `LayerHover`.
- **F1 `WhyDark(status)`** → `DarkAnswer(text, fix label, fix, dark)`, order: service, not connected, released,
  blackout, sleep timer, onboard control, stored-lights preview, Lights off, brightness <= 5 %, evening dimming,
  OpenRGB silent, very dark colours (`lit` < 4), else "nothing keeps it dark". Tray item "Why is my keyboard dark?"
  and the Layers button → `AskWhyDark` (Dialog.Confirm with the fix / Info). Home: `HomeDark` line in the Home bar
  (`UpdateHomeDark` from `RefreshStatus`) only when `Dark` (tips hidden meanwhile, `BuildHomeTips` brings them back).
- Desk tests R1-R7 (`docs/desk-tests.md`). Fit 1300 x 1000 clean (user data + fresh data), no SCROLL. uitest: new group
  `new-lights` (60 checks / 30 groups pass; the switches use Checked / Unchecked because a UIA Toggle raises no Click).

### v1.9.17 (2026-12-01): words and small UI fixes (review U1-U22, F19, U20)
- **F19 Undo** (`MainWindow.Undo.cs`): `UndoFiles()` snapshots every *.ini in the data folder and its sub-folders
  (Slots, Profiles, Macros, Games, Groups…); the undo writes them back and deletes files made since. `OfferUndo(text,
  undo)` shows `UndoBar` (MainWindow.xaml, bottom centre; `UndoText`, `UndoBtn`) for 10 s; `RunUndo` flushes pending
  writes, restores, reloads `_ini` / slot / preset / macros / apps / groups and Home. Used by: paint clear, macro set
  reset / delete, macro remove (not hw: keys), app rule remove, preset delete, group delete (Groups + key pop-up),
  Home reset, backup restore. The bridge picks the files up by its live re-read.
- **U20 Home tips** (`MainWindow.HomeTips.cs`): three chips in `HomeTips` (Home bar, in place of `HomeIntroHint`):
  colour, key job, battery lights; click = `Select(page, tab)`, ✕ = `AppSettings.HomeTipsHidden`. Hidden in edit mode.
- **U6:** `LookStore.RenameOldLooks()` once (`AppSettings.PresetsRenamed`): "X look[ n]" → "X preset[ n]", also in
  Slots, Games and Apps.ini.
- **U1** no keyboard: `NoKeyboardHint` in the sidebar status + Home. **U2** OpenRGB: `OrgbOpen` button (Get / Open
  OpenRGB), Add / Remove hidden while OpenRGB can't be reached. **U3** `NotifyRecheck()` on window Activated restarts
  the watcher when access was denied. **U19** Home quick switch "Notification light" (`SetNotifyOn`), only with the
  extra on; the macros switch is only on the Macros card. **U21** tray: profiles 1–6 at the top + "Lights off" toggle
  (`AppSettings.LastLightBase` = what comes back). **U22** fixed key colour only on Lighting › Keys & Groups; the
  macro editor shows swatch + link (`MacroFixedSwatch`, `MacroColourLink_Click`). **U13** Home history "Now" =
  `BatteryMath.Shown`. HomeMode shows the effect name (`EffectName`).
- Fit (1300 + 1360 x 1000, user data and fresh data): focus card buttons beside / under the time (`HomeFocusGrid`),
  Home map S 180 / M 190 / L 240, Lighting / Macros map 195, ripple colour row only for Custom, ripple hints in
  tooltips, `OnbInfo` one line (count + firmware in the tooltip).
- uitest: new group `undo-tips`; checks look for UIA-visible elements (Border / StackPanel / UniformGrid aren't in UIA).

### v1.9.16 (2026-11-30): lightweight (review O1-O7, D5) + profile pop-up
- **O1 focus keys:** the bridge sets the named event `Local\ClaymoreIIControlFocusKey` (sandbox: `...AppUiTestFocusKey`)
  in `CountFocus`; the app waits on it (`StartFocusKeyWatch`, thread "focus keys") and sends one `FOCUS POLL`. The 1 s
  `_focusTimer` runs only while focus mode is on (`FocusTimerSync`, called from `FocusNow`). A key read finds counts
  lower than the last ones = the bridge restarted: counted from 0. `_focusKeyPending` reads again if a key came in
  while a read was on its way. First poll at start = the baseline.
- **O4:** `StartupManager.BridgeRunning` and the bridge's `KeepAppRunning` use `Mutex.TryOpenExisting` on
  `Local\ClaymoreIIBridge` (uitest: `...Sandbox`) / `Local\ClaymoreIIControlApp` instead of process lists.
- **O5:** `MainWindow.Lock.cs` `LockSync()`: the foreground hook (`ForegroundWatch`) and the 2 s `_lockPoll` exist only
  while the lock and focus extras are on, the switch is on, the list isn't empty and focus mode is on.
- **O6:** `NotificationWatcher` checks the store file every 500 ms (was 250). Tested 2026-11-30: a FileSystemWatcher on
  `wpndatabase.db*` fires only when the file is closed (12 s+ late), so it is not used.
- **O7:** `_remindTimer` starts with the first waiting reminder and stops itself when none is left (`RemindTick`).
- **D5 Settings › Extras** (`MainWindow.Extras.cs`, SettingsPage tab "Extras"): `AppSettings.Extras` (list of
  focus / lock / drive / notify; null = install from before v1.9.16 = all on; `Load()` without app.json = new install =
  `[]`, the uitest copy keeps null). `ExtraOn(id)`, `SetExtra` (lock on also turns focus on), `ApplyExtras` stops /
  starts timers, hooks, watchers; `ShowExtras` swaps each part for its "Turn on" card (`OffCard`): Focus page
  (`FocusOff` vs `FocusTabs`), Lock card (`LockOff` vs `LockBox`), Backup tab Drive part (`DriveOff` vs `DriveBox`),
  Lighting › Notification Light (`NotifyOff` vs `NotifyBox`). Focus off: tray Focus menu hidden, Home focus card
  disabled, key / toast jobs ignored. Drive: `DriveSync()` runs the 30 min check only with the extra on, daily backup
  on and Drive connected.
- **Profile pop-up** (user, 2026-11-30): `ProfileToast.cs` (code-only window: topmost, `WS_EX_NOACTIVATE |
  WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW`, theme `SurfBrush` at ~85 % + accent border / badge, fades after 2.5 s, top
  centre of the screen with the mouse pointer, placed in pixels). Bridge `ProfileSignal` (`Bridge.Settings.cs`, after
  each settings load) sets `Local\ClaymoreIIControlProfile` when the slot or the app rule changed, only with the
  keyboard open for 8 s+ (`kbOpenedAt`), so start-up / wake don't show it. App `StartProfileWatch` → `STATUS` →
  `ShowProfileToast` (number, name, look, macro set, app rule; "Stored on the keyboard" in onboard mode). Not shown
  while the app's own window is in front; rule switches only with "Also for app rules". Settings: `ProfilePopup`
  (default on), `ProfilePopupRules` (off). Not shown in `--uitest`.
- **O2 / O3 (off until the desk tests P2 / P3):** `[performance] still_resend = 1..10` (s between two sends of an
  unchanged picture; 1 = as before) and `[performance] device_watch = true` (HID list only after `WM_DEVICECHANGE` in
  `PowerWindow`, or every 60 s) in `Bridge.Loop.cs`. Ini only for now; when the desk tests pass the defaults change.
- Measured (`tools/measure.ps1`, user's tray app with every extra on): CPU 0.21 % → 0.08 %.
### v1.9.14 (2026-11-30): security hardening from Kaan's PR #3 (applied by hand)
- `App.xaml.cs`: a launch through the `claymoreii-control:` link drops every other argument (`args`), so a crafted link can't reach `--uninstall` / `--startup` / `--updates` / `--shots` / `--fitcheck` / `--uitest`.
- `MainWindow.Backup.cs` `IsBackupEntry`: backup zip names must be plain file names (no `\`, `:`, `..`), entries over 4 MB are skipped, and the target path must stay inside the settings folder (also covers Restore from Drive).
- `Services/Updater.cs`: tag + Setup name must match `SafeName`, direct downloads only https github.com / api.github.com (`IsGitHubUrl`), checksum must be a full SHA-256.
- `Services/IniFile.cs` `Set`: line breaks in a value become spaces. `Services/OpenRGBClient.cs`: SDK packets over 16 MB are refused.
- Bridge `Bridge.Loop.cs`: the E1.31 and control sockets use `ExclusiveAddressUse`.
- Tested 2026-11-30: reflection checks on the built dll (backup names, safe names, GitHub URLs, ini line break), a link launch with `--updates on` wrote nothing, a second bind on 5568 / 5570 is refused.
- Notification Light is opt-in per app (user): `OnNotification` only lights for rules with Mode normal / own; `AppSettings.NotifySeen` remembers every app that sent one (names only) so it stays in the Per App list; **Add App…** (`NotifyAddApp`) lists the Start menu apps from `shell:AppsFolder` (their app ids = the notification AppUserModelId) in `Dialog.PickSearch`; an Own look row has its own Try.

### v1.9.13 (2026-11-30): notification light
- **Detection (app):** `Services/NotificationWatcher.cs`. `UserNotificationListener` works for the unpackaged app (tested
  on the user's PC: access Allowed without a prompt, list readable), but `NotificationChanged` throws (needs a package).
  One `GetNotificationsAsync` costs ~45 ms CPU, so a 250 ms timer only compares the file times / size of
  `%LOCALAPPDATA%\Microsoft\Windows\Notifications\wpndatabase.db(-wal)` (never opened) and reads the list when they
  change (new toasts seen 0.1–0.3 s after they arrived; FileSystemWatcher did NOT fire for these writes). No store file
  → list every 3 s. Uses only the toast id + sending app (AUMID / display name), never the text; our own focus toasts
  (`FocusNotification.Aumid`) are skipped. `Quiet()` = `SHQueryUserNotificationState` 2/3/4/6/7 (Win 11 Do not disturb unverified).
- **App:** `MainWindow.Notify.cs` + Lighting › **Notification Light** tab (`Tag="NotifyLight"`, LightingPage.xaml).
  Settings in app.json (`NotifyOn`, style / colours / speed / brightness / seconds, `NotifyRemind` off|input|cleared,
  `NotifyRemindStyle`, `NotifyQuiet`, `NotifyWake`, `NotifyApps` = per-app rules own|off; "normal" = no rule).
  Reminder "input": stops 8 s after the first input that comes after the notification's own light. Not started in `--uitest`.
  The Focus page's old disabled "Windows notifications" flash row is gone (a hint points to the new tab).
- **Bridge:** `Bridge.Effects.cs` `DrawLogo` / `LogoLook` / `NotifyCommand` (after `DrawFocus`, before `DrawFlash`):
  `NOTIFY SHOW <style> <c1> <c2> <speed> <s> <bright> [wake]`, `NOTIFY REMIND <style> <c1> <c2> <speed> <bright>`
  (15 s, the app renews every 5 s), `NOTIFY REMIND OFF`, `NOTIFY OFF`. Styles `LOGO_STYLES`: static split flash double
  breathe heartbeat alternate wave rainbow off. Order on the logo: notification > reminder > `[logo] own` look > lighting
  (painted logo keys too). `[logo]` (main settings only): own, style, color, color2, speed (0.1–5), brightness.
  NOTIFY never counts as PC use for the sleep timer (`Bridge.Loop.cs` activity line), except SHOW with `wake`.
  Works in app control and OpenRGB mode (both go through `Render`), not in onboard mode. Desk tests N1–N8.
- Colour rows (user, same day): `ShowColourRow` shows one colour button for one-colour styles, two (Left / Right, or 1 / 2
  for the wave) plus the two-colour palettes of `ColourLibrary.Palettes` (`BuildPairPresets`) for split / alternate / wave,
  none for rainbow / off; per-app rows hide their second (or both) buttons the same way. Reminder has its own Try it
  (`NotifyTryRemind`: REMIND for 8 s, then OFF unless real reminders wait).

### v1.17 (released 2026-12-02): fixed text size, more columns, v2.0 decisions, C II logo and icon
- User: "full screen must not make texts or cards bigger; texts stay the same size and more fits". The v1.16 window
  scaling is gone (`MainWindow.Zoom.cs` → `MainWindow.Wide.cs`: only `PageMapMax` = map gets the height above 1000 px,
  and `ShowPathEnd`). `PageColumn` has no MaxWidth any more.
- `CardColumns.cs`: finds every page grid with columns `*, 12, *` (one row, FillStack or card Border in columns 0 and 2)
  under `PageColumn`. Width ≥ 3 x 500 + gaps → 3 columns, ≥ 4 x … → 4; the cards (left column first, then right) are
  moved in reading order into FillStacks of about the same height. Collapsed cards stay with the card before them and
  never open a column; a card's Visibility change re-balances. Narrow again → the original two FillStacks come back.
  Grids with other column weights (1.7*, 1.5*) and Home's MasonryPanel (user's own 3-column layout) are not touched.
- Settings › Backup: Google Drive is its own card in the right column. Settings › General: the OpenRGB path box shows its
  end (file name) with the full path as tooltip.
- Then (user): Solid colour card laid out like the Effect card; Ink look: brush tab in the key's colour (white rim)
  and the light M tab (dark rim) instead of black tabs; `UseMacroSet` now always calls `UpdateKeyTips`, so the M
  badges show from the start (before, the first map was drawn before the macro set loaded and only visiting Macros
  refreshed them).
- v2.0 checklist work without the user: `PRIVACY.md`, `THIRD-PARTY-NOTICES.md`, `SECURITY.md` (GitHub private
  vulnerability reporting), README disclaimer + warranty, Settings › More disclaimer line (`AboutText`), installer
  `AppComments`, `docs/protocol.md` provenance table, licence checks (OpenRGB GPL-2.0-or-later, SignalRGB plugins no
  licence) → ticks in `docs/publishing-research.md` §6.
- v2.0 decisions (user, 2026-12-02): name stays + disclaimer; motto **"Control what you own…"** (rail under the app name,
  Settings › About, README top); new tab **Settings › About** (story in the user's voice, OK'd by the user 2026-12-02, with a line on building it with Claude;
  principles, links to the GitHub page / PRIVACY / LICENSE / issues via `OpenLink_Click` + `Updater.Repo`, the version +
  disclaimer line `AboutText` moved here from More). ROG logo gone from the repo: `Services/MapLogo.cs` = own design
  (user pick 2026-12-02: "C II" = Chakra Petch Bold C built at run time, widened by 6 font units (mockup 3) + two slanted bars, full 100 px height of the 200 x 100 frame; the C is
  LogoLeft, the II LogoRight, `MapLogo.Part(j, …)`; a user file is split down the middle) or every `d="…"` path of `logo.svg`, or the alpha of `logo.png` (≤ 1 MB, read ≤ 1024 px wide, opacity mask; svg wins) in the settings folder (`MapLogo.Shape`, re-read by file size + time;
  the map is built at start, so a restart shows it; Settings › Appearance says which one). LICENSE holder "Görkem Demir".
  App icon (user pick 2026-12-02, option 7): the C II mark in a cyan → magenta gradient on a dark keycap tile.
  `tools/make-icons.ps1` (Windows PowerShell, WPF) writes `app.ico` (16-256; ≤ 64 as DIB, 128/256 PNG), `Assets/logo.png`
  (About), `docs/logo.png` (README) and the two setup wizard bitmaps. Tray: the app.ico frame for the small icon size
  from the resource (was the 32 px exe icon scaled down).
  Installer: `install/info/<lang>.txt` = "unofficial, as is, no firmware change" page (`InfoBeforeFile` per language in
  `Languages.iss`), skipped on updates (`ShouldSkipPage`), no accept click. Git history paths stay. Actions + CodeQL when
  the repo goes public.

### v2.0.4 (in progress, 2026-12-15): Neon review fixes
Review file: `neon review.md` (owner's Desktop\ClaymoreControl folder, read-only review of 24e2cd3). Fixed:
- Release: `release.yml` publish job names the files like `build.ps1` (2.1.0 -> 2.1), so a `.0` tag no longer fails.
- Bridge: effect time never goes below 0 and colour indexes wrap (`RunSeconds`, `Wrap`; a clock stepping back crashed
  Breathing / Visor); `HidPaths` checks INVALID_HANDLE_VALUE and a too-small detail size; `ReleaseTapHold` (called
  from `ReleaseRemaps`) lets go of held `[hold]` keys / mouse buttons and drops a waiting press; `PAUSE 1` also stops
  step macros; a write that outlived its cancel gets a new `writeEvent`; `BlockingWriteLimited` closes its event;
  `PAIR` is busy during Onboard Sync; Raw Input waits on one timer (`RawDue`) instead of a sleeping pool thread per
  key; held-back media keys go through one ordered queue (`MediaHeld` / `MediaWorker`); a brightness step that came in
  as the worker stopped is picked up; `readers` and `panicTimer` are thread-safe; WMI collections disposed; the wheel's
  Ctrl zoom leaves a Ctrl the user holds; 24-bit PCM for eq / bass; ini temp files and pipe lines (1 MB without a line
  end = disconnect) hardened.
- App: focus timer counts in UTC (shown local); colour swatch, Armoury `switchStatus`, OpenRGB packets (magic, sizes,
  1000-packet cap) can't crash; sandbox mutex name has the sandbox id; tray menu items / bold font / first icon,
  Process lists and JsonDocuments disposed; Drive restore stays busy while its dialog is open; temp file names per
  process; `NamedIndex` names without line breaks; Start-menu scan skips folders it can't read.
- Battery learning: only rows before 2026-11-26 (bridge v1.9.8) drop runs of 3+ equal readings (the owner's file had
  14 % of the newer battery rows dropped); a run ends where the voltage is 60 mV+ higher after a gap (charged elsewhere).
  The learned curve changes after this update.
- Restore: one 64 MB limit for everything read from a backup; app.json keeps this PC's Google client + automatic
  Drive backup; focus sounds on a network share are not restored; `[debug]` stays this PC's own.
- Bug reports: the pairing bytes are hidden; the Google client is hidden through the JSON, not a regex.
- Not changed (checked): OAuth callback (`Uri.UnescapeDataString` doesn't throw on .NET 10), `GetKeyState` lock lights
  (work on the keyboard), the dongle-only nudge's second reader (each HID handle gets its own reports), the AUMID set
  in `Task.Run` (toasts work), static `L.T` arrays (`L.Init` runs first in `App`), architecture.
- Open: privacy text for the loopback audio of eq / bass (needs the owner's OK on the exact text); untranslated
  "Off." / "Nothing." / "unchanged" / ProfileStore name message, "(estimated from the voltage)" in the low-battery note.

### v2.0.3 (in progress, 2026-12-13): Codex GPT-6.3-Astra review, all 26 findings fixed
Full report: shared notes `codex-astra-review-2026-12-13.md`. What changed, by area (desk tests AE12-AE15):
- Privacy: no key names in the bridge log (combos, Fn profile, quick switch, hardware key); the bug-report filter also
  drops old "Combo / Panic key / Hardware key" lines. Keyboard check "Save" writes responded / no response per key,
  never single presses or raw codes (`_keyLines`).
- Input: pending M-key combo jobs carry a generation (`comboGen`); `CancelCombos()` (called first in `ReleaseRemaps`)
  drops them and waits for one in flight. Combos run with the settings of the press. An M key on "own" (or without a
  job) in a combo has its media key held back and sent once when used alone (`KeepsMedia`, `ReplayMedia`).
  Quick switch (Pause 3 s) acts in memory at once (`panicOverride`), saving is separate. Hold-only key save works.
- Esc low pulse: off while charging; a new connection reads the battery at once; every 5 s while Esc pulses.
- Bridge lifecycle: readers end quietly on a closed handle and drop late reports (`openGen`); dongle link "unknown"
  is asked again every 5 s; Onboard Sync writes a slot only after the keyboard confirms it is active, under
  `storeLock` with HW key writes (HW refused during Sync and in `[debug] read_only`); blocking writes and the pairing
  tool's dongle writes have the 1 s limit (`BlockingWriteLimited`); sound meter and spectrum have their own clocks.
- Raw Input: per-keyboard held keys (repeats and releases), a Claymore press confirms the waiting ripple at once. Known
  limit (Settings hint): a key the hook takes for a macro never reaches Raw Input, so it lights from any keyboard.
- App: Undo snapshot stops the action if a file can't be read (`TakeUndo`), Undo reports files it couldn't put back;
  restore keeps this PC's OpenRGB path and freezes the window's app.json copy (`AppSettings.Frozen`) until a restart;
  focus-key baseline on pipe connect; phase picker locked during "Starting in n s"; tray menu follows the keyboard's
  profile; `--tray` waits for the sign-in task's delay; Setup "start off" also skips the tray default; Exit waits for
  APP EXIT / APP QUIT; OpenRGB touches only our E1.31 entry (name + 127.0.0.1 + universe 1 + 147 LEDs); no OpenRGB
  polling while hidden.
- Release: publish job needs exactly the three downloads + 3 checksum lines; no Google secrets = stop at once.

### v2.0.1 (in progress, 2026-12-09): owner's laptop test fixes
- **M key combos** (owner): `[keys] M1+M2 | M2+M3 | M3+M4` = a job of their own (macros, key jobs, focus jobs; only
  neighbours). Bridge `Bridge.Numpad.cs` `ComboEdge`: a key that is part of a combo with a job waits `COMBO_MS` (200)
  for its neighbour; in time = the combo runs as a tap and neither key runs its own job; otherwise its own job starts
  then (holds keep holding) or runs as a tap when let go earlier. `SpecialJob` / `RunJob` = the old SpecialKey tail
  (remaps tracked by key or combo name). The old built-in chord (any two M keys with focus jobs = focus mode) is gone;
  the app writes it out once as a combo (`MigrateFocusChord`, `AppSettings.FocusChordMigrated`). App:
  `KeyboardLayout.Combos` / `IsSpecial` / `SpecialLabel`, Macros key list, Focus › Timer Keys (rows hide keys that
  another timer job holds). Defaults once with Focus on: M1 start/pause, M2 skip, M1+M2 focus mode (`DefaultFocusKeys`).
  **Unverified on the keyboard:** together-press timing over cable and dongle.
- Focus Timer card: Focus mode switch in the header, no ⋯ menu, card faded (still clickable) while off, the phase
  picker shows its own minutes at once (`PhaseMinutes`).
- Focus ⋯ menu font (gone now), Home › Current Preset dots on the name line, Drive answer page text, LF SHA256SUMS.
- **Focus freeze fixed:** the first Focus switch-on froze the window for seconds (ToastNotifier setup = registry, icon,
  Start menu link, WinRT load on the UI thread). `FocusNotification.WarmUp()` now does it on a background thread at
  start (Focus extra + notifications on); `Show` uses `Ready()` and skips a toast that is not ready yet.
- **Compact layout (owner, 150 % laptops):** `MainWindow.Compact.cs`: window height under `CompactBelow` (1000 px) =
  smaller card padding / gaps (`App.xaml` DynamicResource `CardPad` / `CardGap`), page padding, header gap, Home map
  and page key-map heights (`HomeMapMax`, `MainWindow.Wide.cs`). Text size never changes; still too short = scroll.
  fitcheck `-Width 1300x910` checks it.
- **Home tips / "why is it dark" line at the top** (`HomeTopLine` in `HomePage.xaml`, was the footer).
- **Setup per user only** (owner): `PrivilegesRequiredOverridesAllowed=dialog` removed, no "for all users" choice.
- **Small Setup (owner, 2026-12-09):** the Setup's app is framework-dependent (Setup ~7 MB instead of ~55 MB); the
  portable zip stays self-contained (`build\app-full`). `build.ps1 -Release` pins Microsoft's .NET 10 Desktop Runtime
  installer (newest 10.0 from Microsoft's release list, SHA-512 + Microsoft signature checked, cached in `build\dotnet`)
  and passes URL / SHA-256 / size to Inno. Setup: `NetMissing` (looks for `Microsoft.WindowsDesktop.App\10.*` under
  Program Files\dotnet) → Ready page line → in `PrepareToInstall` download (Inno checks the SHA-256) and run it with
  `/install /passive /norestart` through ShellExec (UAC once: owner's one exception to the no-admin rule); still missing
  = Setup stops with a message and the download link. `build\old-runtime.iss` (made by build.ps1) deletes the bundled
  .NET files of older self-contained installs on update. Checked: download + hash (test build), update over the real
  install (old files gone, app runs). **Unchecked:** the real .NET install on a PC without .NET 10 (needs UAC).
- **Two portable zips (owner):** `-Portable.zip` = self-contained (~75 MB, any PC), `-Portable-Small.zip` = the
  Setup's framework-dependent app (~8 MB, needs .NET 10; without it Windows shows Microsoft's own message + link).
  `build.ps1` `New-PortableZip`; Portable.txt says which one it is; SHA256SUMS lists all three files.
- **Codex review fixes (2026-12-12, gpt-6.2-sol):** combos - the delayed own job starts under `specialLock` (a release
  can't slip in between), a waiting / started combo key is always let go (also while macros are off or paused;
  `ComboRelease`, `MacrosOn`), the neighbour claims a combo only within `COMBO_MS` of its press, one report applies
  releases before presses. App - `FocusNotification.WarmUp` never blocks the window (Interlocked flag, a failed warm-up
  retries), Timer Keys hides every key of another timer job, default focus keys skip the wheel's cycle / hold key, the
  phase picker follows a queued phase once, compact mode uses the laid-out height (maximized on a second monitor).
  Setup - .NET check needs both frameworks (probe files) at the x64 place (`IsArm64` → `dotnet\x64`, or the registered
  x64 InstallLocation), the old-.NET cleanup only runs over an install of this app (`Check: OldInstallHere`), an old
  "for all users" install stops Setup with a message (`OldAllUsers`, HKLM uninstall key), silent Setup runs the .NET
  installer `/quiet`. Not changed: non-neighbour old focus chords (M1 + M3) are not migrated (owner: neighbours only).
  uitest 68/68 after the fixes. **Raw Input** (other keyboards making ripples): research only, see the notes
  (`raw-input-research.md`).
- **Other keyboards (owner: "do what's needed", 2026-12-12):** `bridge/Bridge.RawInput.cs`. The hook still does
  everything (macros work on every keyboard); a first press's ripple / heat goes through `ReactiveKey`: with
  `[input] claymore_only` (default 1) and a Claymore keyboard in Windows' raw device list (`rawReady`) it waits
  `RAW_DELAY_MS` (50) and is dropped when Raw Input (message-only `RawSink` on the main thread, keyboards,
  INPUTSINK | DEVNOTIFY) reports the same scan code from a device whose name lacks VID_0B05&PID_1934 / 196B
  (`ForeignPress`; a foreign press seen first is kept `RAW_MATCH_MS` = 150). Every failure = the old behaviour (lights
  up). Keys the hook swallows (macros) never reach Raw Input, so they still ripple. App: Settings › General › Other
  Keyboards (`ClaymoreOnlyBox`). Checked: "Claymore keyboard found" on the owner's PC (cable). Unverified: desk tests
  AE8-AE11 (dongle, numpad, timing).
- **v2.0.2 memory after closing to the tray** (measured 2026-12-12: the app kept ~140 MB working set): the trim right
  after `Hide()` came too early. `TrimWhileHidden` (`MainWindow.xaml.cs`, also after a `--tray` start) trims again
  3 s and 30 s later, then every 5 min while hidden when the working set is over 40 MB. Measured: 246 MB with the window
  open -> 14 MB 3 s after closing -> ~38 MB working set / ~12 MB private working set a minute later; bridge ~11 MB
  private working set. Private bytes (commit) stay ~100 MB: not shown by Task Manager, not trimmable.
- **v2.0.2:** Device › Battery "Answers" line wraps (`BatSignal`, `TextWrapping`).

### v2.0.0 (2026-12-06): going public - uitest off the screen, README pictures
- **uitest on its own desktop:** the cloak in `UiTestMode` did not hold (measured: no cloak, drop-down popups topmost at the
  bottom right, the foreground lost after Expand), so `tools/uitest.ps1` now starts itself again on a second Windows desktop
  (`CreateDesktop` in WinSta0, no admin; child processes inherit it, UI Automation works inside it) and prints its log.
  `-Here` = old behaviour on your own desktop (to watch a check). Checked by the owner: typing went on undisturbed.
- **`tools/readme-shots.ps1`:** README pictures on a second desktop: data copy (rainbow presets) + sandbox bridge + app
  `--shots` (rendered with RenderTargetBitmap; `PrintWindow` gives an empty white window there), then copies the six README
  files into `docs/screenshots` (no title bar). `tools/screenshots.ps1` got `-Dir` (e.g. `build`) and a temp folder per run.
- Sidebar version always three parts (`v2.0.0`), like the tags. README: Dongle pairing… / Retry connection, Key Assignments.

- Profile pop-up (v2.0.0, owner): `ProfileSignal` gets "" as the rule for a plain profile rule (Slot > 0, not a game
  profile), so a rule that picks the profile already in use changes nothing visible and shows no pop-up.
- Panic key pop-up: bridge `EVENT PANIC on|off` → `BridgeClient.PanicPushed` → `MainWindow.PanicSwitched` (switches
  updated, `ProfileToast` with kicker "Pause key", 4 s). `tools/fitcheck.ps1` runs on its own desktop too (`-Here`).

### v1.25 (in progress, 2026-12-06: everything left before v2.0; ROADMAP "Next versions" row)
- **Releases on GitHub:** `release.yml` job `publish` (no secrets, `contents: write` + `actions: read`) downloads the
  build artifact, checks `SHA256SUMS.txt` with `sha256sum -c`, makes a **draft** release; the `release` environment has
  no required reviewer any more (owner). Flow in CLAUDE.md. First real run = the v1.25 release.
- **E1.31 port only while sync is on** (`Bridge.Loop.cs` `BridgeLoop`): opened when `cfg.Base == "follow"`, closed
  (and logged) when it isn't; switching sync on opens it at once, a taken port still retries every 30 s. STATUS
  `sync` = frames in the last 3 s, so it reads 0 while sync is off (it did before too unless OpenRGB was sending).
  Desk test AD3 (does OpenRGB's effect come back cleanly?).
- **Desk commands** (behind `[debug] desk_tests`): `QUERYRAW 12 xx [yy]` (`Bridge.Keyboard.cs`, read-only `12` family
  only, first reply that echoes it or `FF AA`; Fn + F12 hunt, AD1) and `PAIR NUDGE` (`Bridge.Hardware.cs`: unlock,
  read both sides, only when they match: keyboard `20 04`, dongle `20 06`, keyboard `20 05`, leave; writes no pairing
  data; AD4, goes into the Dongle pairing dialog only if it frees a stuck link).
- **Research** (docs/protocol.md "Not found"): no Fn + F12 command and no charge limit in any source; `51 37` is most
  likely the mice-style combined power config. OpenRGB prep (Claymore II 0x1934 / 0x196B are not in OpenRGB) is in the
  v1.25 chat's shared notes, not sent (owner's call).
- **Empty catches:** the app's start-up moves (`MainWindow.xaml.cs`), active-profile save, Undo snapshot / restore and
  restore rollback now write to `ClaymoreIIControl.log`; the rest stay silent on purpose (best-effort cleanup, COM
  release, clipboard, a log that can't be written).
- **`12 12` is not the layout here:** a build that read ISO / ANSI from it (layout = auto) was taken back out the
  same day: the reply went from `02 04` to `00 00` when the owner removed a stored remap (protocol.md, desk test AD8).
- **Cable seen ~1 s after a dongle link drop** (`BridgeLoop`, `lastWiredLook`): plugging the cable in drops the link
  first; the cable check used to run only every 10 s while typing on the dongle.
- **Full `12 xx` sweep** (protocol.md): the Get family is fully mapped. Voltage meter check dropped (owner: the
  keyboard can't be opened, and we can't act on a wrong reading anyway).
- **"Keyboard charged" at plug-in fixed** (`MainWindow.Battery.cs`: not charging on the cable = full only at 95 %+ for
  a minute; AD7).
- **Write commands tested** (`RAWSEND`, desk only, whitelist 43 / 41 / 51 31 / 51 37): `51 37`, `51 31` not supported;
  `43`, `41` (00 / 01) accepted but change nothing we use (protocol.md Settings). All write commands Armoury's HAL
  knows are now tested or verified.
- **M1 + M2 turned focus mode off only in the app** (`MainWindow.Focus.cs`): the chord's `FocusMode(false)` ran inside a
  `FocusBridge` (busy), so `FOCUS OFF` was never sent and the F-row kept blinking "ready". `FocusNow` / `FocusTick` now
  ask again while `FocusBridgeStale()` or a key is pending; the owner also felt every M key react faster after it.
- **Lighting mode "Stored lighting"** (owner): `[keyboard] base = onboard` in a preset; the bridge treats it like
  `control = onboard` (`wantOnboard` in `BridgeLoop`: hand back, draw nothing, macros keep working), so it is per
  profile. Sync / Travel mode leave that profile's stored lighting as it is (`MatchLookInto` returns at once). Chip
  `SrcOnboard` on Lighting › Effects reuses the Home card's "Stored lighting" texts (no new translations).
- **Home status strip** (owner): `SpreadPanel.cs` lays the six readouts out at their own width with equal gaps (first at the left edge, last at the right); too narrow, the widest give up width first. On the dongle `GlConn` shows "Wireless" + the signal pill + answer time on one line (`SetSignal`).
- **Sidebar status card** (owner): three buttons in `MainWindow.xaml` (StatusMain → Device Overview, StatusBatteryRow
  = bar + % + state / "… left" → Battery, StatusTodayBtn = "Used today" from `GetUsage().OnToday` → Statistics); dongle
  asleep / off / out of range replaces the battery line (`LinkAsleep`), `wait` (6 s settle) shows no "linking…" and no
  old pill. Signal pill `Pill()` / `AppendPill()` in `MainWindow.LinkPill.cs` is the one look for Home, sidebar, Device.
- **Wording review + translations** (owner): every UI text reviewed page by page by GPT, the owner ticked a checkbox
  file; decisions in the shared notes `wording-review-decisions.md` and in `Lang/glossary.md` (one term → one
  translation per language). Scripts: scratch `rewrite.py` rewrites `L.T`/`L.F` literals via `tools/i18n.py` parse()
  (holes keep their expressions). `tools/i18n.py keys` also writes `Lang/_new-language.json` (blank, not embedded).
  Translations: one GPT job per language (sol, low), then Claude checks terms / placeholders.
- **OpenRGB start** (`Services/OpenRgbLocator.cs`): `State()` = NotRunning / InTray / Open (this session only; the
  OpenRGB service in session 0 has no window and runs no plugins). Always `--gui` (a lone `--profile` makes OpenRGB a
  one-shot command that quits, freezing plugin effects); OpenRGB is NOT single-instance, so a running one is never
  started again; a tray-hidden Qt window must not get ShowWindow (paints white). Settings › OpenRGB refreshes every 2 s
  while open; `RunningProfile()` reads the start profile from the command line (WMI COM, once per start).
- **Numpad not attached** note (`NoPadKeys/Wheel/Level/Profile`), **Current Preset** dots for every colour of the
  preset (`UpdateHomeCards`), Home edit mode indents card headers (`_hdrMargin`).
- **Owner's `<` key (left of Z) LED dark** (2026-12-06): dark in the app, in the keyboard's own effect and after Fn + Esc;
  the key types. Hardware, not our frames (LED id 44 lights nothing, id 52 = Z works).
- README "Why it's built this way"; repo topics; Lock me in for websites dropped (owner).

### v1.24 (UI polish part 2: GPT-6.2 "sol" designed it - specs A/B/C in the session notes, Claude built it)
- **Design system (spec A):** `ThemeManager.Roles` derives every new role from the palette: `LeadBrush` (the one lead card
  per page, style `LeadCard`), `Surf2Hover/Press`, `SubtleHover/Press`, `SelTint(Hover/Press)` (14/20/26 % accent),
  `AccentHover/Press`, `Disabled*`, `ControlEdgeBrush` (>= 3:1), `FocusBrush`, `DangerBrush`, `AccentMarkBrush` (accent
  mixed toward text until 4.5:1 - rules, markers, links) and the chart bed `PlotBrush` / `PlotGridBrush` / `PlotBaseBrush`.
  Paper / Mono got new palettes. OnAccent = black or white by WCAG contrast. `App.xaml`: Card padding 15 (+1 border),
  buttons (implicit = `SecondaryButton`, `AccentButtonStyle` = primary, `SubtleButton`), 32 high / radius 6; one focus
  ring (`AppFocus`, set on every Control by a class handler in App.xaml.cs; ComboBox / TextBox implicit styles are made
  in `ThemeManager.ControlStyles` on top of Fluent after every ThemeMode change); tabs (3 strip styles Baseline /
  Separate / Joined, one selection look: tint + 2 px rule + Bold on the header Border only - TabItem Foreground/FontWeight
  reach the page!), `NavItem` / `NavItemTop`, `ProfilePill`, switches 36 x 18 in a 32 px row, `ChipRadio` = segments
  (corners from `Seg.cs`: `local:Seg.Auto="True"` on the panel or `Seg.Apply`), `RowValue` = 52 px value slot.
  Window font 13. Page padding 28/20/28/18, header 52 + 12.
- **Shell:** rail brand 16/12, 36 px rows; footer = no card (line on top): icon + state (Wireless / Cable / Keyboard
  connected / Keyboard not connected / Connecting… / Helper not responding / Helper not running + Start again), battery
  track + % only when known; **version label** `VersionLabel` under it (owner: always visible; click = Settings › About).
  Header profiles: 1-5 32 wide, Default 76, the active name in a read-only 144 px box; hidden on Device › Layout (R20).
- **Home (spec B §2, R01):** status strip (`CardGlance`, 56 px, six readouts) and the map card (`CardMap` 264 px, header
  with "Keyboard preview", the instruction, style button, Edit Home; `PlaceMap` puts the map bare into `CardMapHost`) are
  pinned; the board below has a fixed height (`HomeBoardH` 452) and fixed card heights (`HomeCardHeight`); `HomeFits`
  packs like the board and anything that doesn't fit stays saved and shows in "Add card…" as "Not on board"; adds /
  drags / resizes that would overflow are refused ("No room on Home…"). Standard board: quick, macros, history, usage,
  focus, look. Tips / dark line in a 32 px footer. R05: history header "Last reading: x%" unless live.
- **Charts (spec C):** one plot style (bed, 1 px rules, 11 px labels, 2 px traces, a dot on the last reading); battery
  readings blue / amber / green, gaps keep the owner's flat lines + colours and add a dash pattern and glyph per kind
  (`GapDash`, `ChartGlyph`, `LegendKey`; R09). No connector after a gap. Device › Battery = History card with Level +
  Voltage on one time axis (wheel zoom / drag / Reset zoom on both), fixed detail row (`ShowBhDetail`), Now (keyboard %
  big, estimates rounded: `RoundEstimate` 5 %, `RoundLeft` quarter hours / hours - R10), Charge Reminder (segments, hour
  box left of the switch column), Summary rows, Time on Battery ("In progress" by the title, R08 headers).
  Device › Statistics (direction A): one stacked 14-day chart (dongle solid, cable hatched `Hatch()`, "no readings"
  hollow mark vs confirmed 0 tick - `Usage.DayZero`, R07), hover outline (`PlaceStatsOutline`, no redraw under the
  mouse), fixed detail row + day arrows + Left/Right/Up/Down on the plot; cards Cable or Dongle, Charging Sessions, PC
  and Sleep. Home usage card uses the same marks.
- **Pages:** Apps = list (40 %) + editor (Save greyed until valid: `ValidateApp`, duplicate → "Open rule"; the program
  box is the only running-programs list); Focus = phase picker + Start/Pause/Resume, Skip, End timer, ⋯ menu (another
  phase now, Arm timer) - no Focus mode switch; Lighting › Overview = 32 px row buttons + "Inspect a Key" box (keyboard
  access, R13); Logo › Per App grouped "Light enabled" / "No light", own colours on a second row, Test alert / Test
  reminder / Test colours (R15); Macros › Wheel new names (R16); Profiles scope labels + Keyboard Memory holds the stored
  lighting row and Sync's reason line (R11); passive map tabs (Effects, Battery, Logo, Extra Lights, Wheel) show a 112 px
  picture without clicks (`PassiveMap`, R19); Settings: "Features", "Optional Features", "Setup and Diagnostics" (R20),
  Appearance theme tiles = mini windows, keyboard style = segments.
- **Keyboard styles leftovers:** ISO Enter is one stepped cap (`MainWindow.MapIso.cs` `IsoGeo` / `DrawIsoEnter`, two
  transparent hit pieces in `_ghostCaps`), the confirmed-dock mark per style (`DrawDockMark`, only while STATUS
  `sideraw` >= 0 and connected: `_dockConfirmed`), Key Atlas registration crosses, Porcelain one-piece case + roller and
  tag + logo/bar substrate glaze, Switchyard drum shoulders, Atlas hatch, Mosaic speaker tag + rounded dock corners, a
  rim around the logo for every style (`MapLogo.Outline`).
- **Bridge client fix:** a reply that starts with the asked command's word is taken even while a late reply is pending
  (`_pendingCmd`); before, one slow answer shifted every later STATUS and the app kept saying "not answering".
- **Map from the keyboard (spec A §4.20):** `MainWindow.MapFocus.cs` - the map is one Tab stop where it does something
  (`UpdateMapFocusable`), arrows = nearest key that way (`Nearest`: along + 2 x across), Home / End, Enter / Space = the
  click path (`Key_Click`), a dashed focus ring over a solid backing stroke; on Lighting › Overview focus inspects.
- **Home edit mode (spec B §2):** a six-dot grip (drag or arrow keys) and a ⋯ menu per card (Move earlier / later,
  1-3 columns - only the widths that fit are enabled -, Hide card, Choose switches…); the right-edge resize stays.
- **Owner review (2026-12-06), fixed:** one map size on every Lighting / Macros tab (`PassiveMap` only stops clicks);
  battery chart zoom takes the readings just outside the view and draws on clipped layers (a gap at an edge or a view
  inside a gap shows; the detail row then names the gap); type scale (5q); the logo / bar edge `BarEdge` + `BarEdgeW`
  (rim mixed 35 % toward the text colour, used by `BuildLogoAndBars` and `ResetKeyBorders`); the own logo's II bars are
  stroked (`MapLogo.Bar4` segments had `isStroked: false`, so a rim only showed on the closing edge); Device mini preview
  cut to its drawn bounds and centred; footer status = one card button (`StatusMain`: icon + label, % right, bar,
  state · time left); containers never show a focus ring and leaving the window parks focus on it (no ring after
  Alt+Tab); Home hint "Click a key to change its colour or macro."
- **Tools:** `tools/screenshots.ps1 -Sandbox [-Effect rainbow]` takes README pictures from a copy of the data folder with the sandbox
  bridge (works while the keyboard sleeps; your own app and bridge keep running). `tools/uitest.ps1` must keep its
  UTF-8 BOM: Windows PowerShell 5.1 reads a file without one as ANSI and every "·" / "…" name check fails.
- **v1.24.1:** COD-4 done - the control handle is an overlapped twin of the write interface (`OverlappedTwin` in
  `Bridge.Keyboard.cs`), every `HidWrite` waits at most `WRITE_LIMIT_MS` (1 s, `WriteLimited`, then `CancelIoEx`;
  blocks the driver may still hold are never reused), `CloseKeyboard` cancels a stuck write. Checked on the keyboard
  (dongle, link down = asleep): a fresh bridge answers STATUS in < 80 ms from the start, the app showed "Wireless" at
  once. `build.ps1 -Release` stops without `Services\DriveClient.local.cs` (v1.24 shipped without it from a worktree:
  copy that git-ignored file into every new worktree before a release). Owner (2026-12-06): the battery gaps stay
  DASHED (v1.24 look), not the v1.23 flat lines. Owner (2026-12-06): the numpad dock mark beside the wheel is removed
  (`DrawDockMark` gone; it told nothing the map doesn't show); `_dockConfirmed` still splits Porcelain's plate and Key
  Atlas's gasket.
- **Repo settings (2026-12-06, owner: yes):** secret scanning + push protection, Dependabot alerts + security updates,
  CodeQL default setup on; environment `release` (required reviewer TheGed until v1.25: removed 2026-12-06 by the
  owner's call, the Google desktop client ships in every exe anyway; `release.yml` now also makes a draft release in
  a separate `publish` job without secrets) used by `release.yml`; the Google secrets
  move into that environment (owner adds them, then deletes the repo-level ones). Owner's GitHub account has 2FA
  (authenticator + passkey). `main` stays unprotected (releases push to it).
- Was open: the bridge answers nothing for up to ~40 s after its own start while the dongle link is down (seen after
  reinstalls; desk check). With the link up a fresh bridge answers STATUS in < 40 ms from 0.1 s on (measured), so it
  is link-down only. The bridge now logs "Slow loop pass: N ms (in: <part>, link …)" when one pass holds the loop for
  over 2 s (`SlowPass` / `loopPhase` in `Bridge.Loop.cs`): read the log after the next restart with a sleeping keyboard.

### v1.23 (in progress, built without the owner 2026-12-03; desk tests of 1.22 still to come)
- **Card columns without empty bottoms** (owner 2026-12-03: "the empty space under the cards looks bad"): `FillStack`
  shares a column's extra height over all its cards, at most `FillStack.MaxGrow` (24 px) each, so a shorter column ends
  earlier instead of one card with a big empty bottom; `CardColumns` now also rebuilds the 2-column layout and moves
  cards at the border (reading order kept) when that evens the columns by more than 40 px. Macros › Keys: the key editor
  card is as tall as its content (`VerticalAlignment="Top"`).
- **Home: one status card** (owner 2026-12-03: "two cards for the same job, one clickable, both too tall"): the old
  Keyboard card (`CardStatus`, id `status`) is gone from Home; its Lighting / Numpad / App rule items are clickable
  GlanceItem buttons in At a Glance (`HomeGo_Click`, Tag "Page|Tab"), 6 / 3 / 2 columns for L / M / S, values 18 pt, less
  padding. A saved `status` card is read as `glance`. `CardStatus` stays hidden in the XAML only for `HomeConn`.
- **Macros › Keys editor** (owner 2026-12-03): Remove (`MacroRemoveBtn`) only shows while the key has a job or a hold job
  (`UpdateMacroRemove`, also run by `RefreshMacroList`); ✕ next to the key list (`MacroKeyClear`) = no key picked, as
  when the page opens.
- **Map: numpad 5** (owner 2026-12-04: the 5 sat lower than the other numbers): `Legend` gives Num5 the same size as
  the numpad numbers with a second function (13.5), so all numbers sit at one height.
- **Battery charts: gaps + zoom** (owner 2026-12-05): the bridge writes `battery-events.csv` (`PowerEvent`: start, exit,
  close, fatal, shutdown, sleep, wake; trimmed to 90 days at start). `MainWindow.BatteryGaps.cs` cuts a stretch without
  readings (> 10 min) into kinds (`GapParts`: keyboard asleep = helper running, PC asleep, PC off, app closed, no record =
  before the first event or the helper ended without saying) - the legend always lists the four kinds (owner: a user can't know a colour
  before seeing it), "no record" only when shown. Owner: the app never reads Windows' own logs (new users could take it
  the wrong way); the owner's older gaps were filled once by hand from the System log (`boot` event, file only). Readings are coloured too
  (`LineOf`: on battery blue, charging amber, plugged in + full green); gaps light grey (keyboard asleep), violet (PC
  asleep), red (PC off), yellow (app closed; owner's picks); the legend is two short rows (readings, no readings) — owner: distinct
  colours, every case, but not a crowded legend.
  `LineOf`: "plugged in, full" only when the row's connection is the cable (owner: not by the battery flag alone).
- **Statistics** (owner 2026-12-05, picked: Device tab + Home card, all four groups, a Summary card on Battery without
  scrolling): `MainWindow.Stats.cs` `ComputeUsage` (cached 5 min) from battery-history.csv rows (one per minute the
  keyboard answered; cable / dongle column; dongle rows before 2026-11-25 that repeat 3+ times dropped = old bridges
  wrote while it slept) and battery-events.csv (`GapParts`). Device › Statistics (`Tag="Stats"`): Keyboard On (today /
  7 / 30 days + 14-day stacked bars), Cable or Dongle share bars, Charges, PC and Sleep (7 days). Device › Battery ›
  Summary (4 lines); Replacing the Battery is one line (details in its tooltip) so the tab still fits. Home card
  `usage` ("Keyboard Usage", title → Device › Statistics).
- **Voltage chart zoom** (owner): wheel = zoom around the mouse (down to 30 min), drag = move, "Reset zoom" button;
  ticks follow the span in view (`BhChartWheel` / `BhChartDrag`, view in `_bhViewFrom/_bhViewTo`). and draws them as flat lines at the last level, one colour
  each, with a legend under the chart (Home `HomeHistLegend`, Device `BhLegend`, which replaces the long hint). Both
  charts zoom the level axis to the readings in view (Home: 5 % steps, at least 10 %; Device: 50 mV steps, at least
  0.2 V; voltage median of 15 instead of 7).

- **No code signing (owner 2026-12-03):** SignPath Foundation declined; signing dropped for good. README Install note
  and the site footer no longer mention SignPath, `site/code-signing.html` removed, `release.yml` comments tidied,
  `docs/code-signing.md` kept as history. SEC-3 / S4 dropped.
- **Battery history read once (`MainWindow.BatteryHealth.cs` `ReadHistory`):** the rows stay in memory and only the new
  lines are read on each call (whole lines only; a half-written line waits). The bridge's daily 90-day trim rewrites the
  file with the same header, so header + oldest row are compared and a change (or a shorter file) reads it again from the
  start. Callers get their own copy (the curve learner runs on a worker thread; `_histLock`). Checked on a copy of the
  owner's file: same rows as a plain read, after an append, a half line and a trim; a repeat read 21 ms -> 0 ms.
- **12-language fitcheck LABEL / CLIP / COMBO (handoff open item):** label columns widened, siblings kept aligned:
  Profiles card 130 -> 154, Macros › Wheel 130 -> 160, Macros › Keys "Key set" 110 -> 120, Device › Overview 200 -> 220,
  Device › Layout 120 -> 140, Settings › General 110 -> 130; Notification Light per-app boxes 135 -> 160 (mode) and
  165 -> 180 (style). Shorter translations where a wider column wasn't enough: it / es / pt-BR "Lighting mode", ru
  "Next-mode key" / "Low-battery warning at" / "Numpad side" / "Start with profile", fr "Numpad side" / "Start with
  profile" / "No listed program in front", es "Numpad side", zh-Hans "Start with profile", es / pt-BR "Left, then right"
  ("Alternando"). The per-app colour button's tooltip now goes through `L.T` (11 translations). Result: 12 languages at
  1300 + 1360 without wraps, SCROLL (except the owner's Home layout, +180, still undecided), COMBO or a cut LABEL; the
  "+1..+6" LABEL lines left are within the column (fitcheck asks for 6 px to spare).
- **Outside UI review, part 1 (2026-12-05, OpenCode gpt-6.2-sol "medium"; owner: GPT does the creative visual work,
  Claude implements it, all its suggestions are taken; part 2 = app-wide polish in the next chat):** Macros › Keys ›
  Changed Keys rows = key (Bold, 86 px column) + action cut with "…", full text as tooltip, no sideways scrollbar
  (`MacroRow`). Lighting › Key Colours hint: painted keys are saved in the preset (was "in every profile"; `_fixed`
  comes from the preset ini). Profiles: "Edit stored lighting…" only on the Active Profile row; Keyboard Memory's
  `OnbEditBtn` = "Close the editor", shown only while the editor is open; a greyed-out Sync to keyboard says why
  (tooltip, shown when disabled). Lighting › Battery: the low level's number next to its slider. Device › Battery: the
  table card is "Time on Battery" (Statistics keeps "Charges"); Reset zoom sits after the 24 h / 7 / 30 days buttons
  (owner). Statistics: every bar part and share-bar part shows its own time at once (tooltip, no delay) and the other
  parts of that chart fade (`Hover`). Status corner: "Connecting…" also while the helper's process exists, up to 30 s
  after its last answer (after an app restart the pipe took ~10 s; it said "Helper not running" meanwhile).
  Lock lamps (`MainWindow.MapLocks.cs`): Caps / Num / Scroll Lock show a lamp on the map from Windows' toggle state
  (`Keyboard.IsKeyToggled`, read when a frame arrives), look per style in `LockLampLook`.
- **Keyboard map styles (owner 2026-12-05: GPT-6.2 designed them, Claude built them; specs + SVG mockups in the
  session notes folder, `design1/`):** `MainWindow.MapSkins.cs` `Skin` = every static colour / size of a style for dark
  or Paper (`MakeSkin`, built once in `BuildKeys`); `MainWindow.Map.cs` reads it (`CapRadius`, `KeyEdge`, `DrawUnder`,
  `KeyFace`, `AddBadges`, `LockLampLook`, `BuildSpecialKeys`). Saved tags kept: `3d`, `neon` = Switchyard (light in a
  channel down the right side and along the bottom), `glass` = Porcelain v2 (cream caps, a warm-grey groove with a
  glaze whose opacity is (max channel / 160)², `_glazes`; owner rejected black-on-white), `ink` = Key Atlas (a 5 px live
  sample square top-left), `minimal` = Signal Mosaic (a live field inside the cap; off = see-through, legend near-black
  or white by WCAG contrast). 3D: a well behind each cap, a live lip at the base + 20 % spill under it (both hidden while
  the key is black, `_offParts`), fixed legend ink. All: Bold legends, fixed cap edge (the light never draws the
  outline), the two case halves meet at a 2 px gasket, paint tab = assigned colour with a rim + brush glyph, hover = a
  1 px outline overlay, selection = corner marks (`ShowSelectionMarks`, no border change), wheel = mode name only.
  Not built yet (part 2 / later): ISO Enter as one silhouette, a rim around the logo, the confirmed-dock witness mark,
  a dashed keyboard-focus outline, the specs' exact legend baselines.
- Reviewed with no change needed: `Bridge.Load.cs` (first CPU reading after a switch / off-on is skipped; one P/Invoke a
  second), `MainWindow.Travel.cs` (a key removed on Macros already gets `HW key default` there).

### v1.22 (released 2026-12-03, desk tests postponed to the next chat): travel mode, PC load bar, evening battery reminder

- **Travel mode (F16, owner):** `MainWindow.Travel.cs`, button "Travel mode…" on Profiles › Keyboard Memory. Lighting:
  `MatchLookInto(i)` (the old "Match preset" body, `MainWindow.Onboard.cs`, now per stored profile and without UI) for
  all 6, then `SyncOnboardAsync()` (was `OnbSync_Click`, returns true when the keyboard saved). Keys: the active
  profile's key set (`ActiveKeySet`, main ini for Default); every `[keys]` entry without `hw:`, without a hold job, not
  M1–M4 / wheel and `CanTravel` (disabled, mouse:left/right, media:volup/mute, key:x / combos ≤ 7) goes through `HW key
  action`; ok → saved as `hw:<action>`, its name added to `[travel] keys` of that key-set file. A second run offers
  "Write again" / "Back to the app" (`TravelBack`: `HW key default`, `hw:` stripped, `[travel]` removed). Unverified:
  per-profile scope of `51 20` and play-back with nothing running (desk tests M5–M7, AC1–AC3).
- **PC load bar:** `bridge/Bridge.Load.cs`. `[loadbar] on / source = cpu|ram / row = numrow|frow` (main ini, parsed in
  `ParseNewLights`). `PollLoad` once a second while on (`GetSystemTimes` delta, `GlobalMemoryStatusEx.dwMemoryLoad`,
  50 % smoothing, `dirty` only on a 1 % change); `DrawLoadBar` in `Render` just under the wheel's level bar; layer id
  `load` (13, `L_LOAD`, app `LayerIds` / `LayerList`). UI: Lighting › Extra Lights › "Level Bars" card (`LoadOnBox`,
  `LoadSourceBox`, `LoadRowBox`, `MainWindow.Layers.cs`). Sandbox: 10 / 12 owners `D` in LAYERS, 0 when off.
- **Evening battery reminder (F14 second half):** `MainWindow.Battery.cs` `EveningBatteryCheck` from `BatteryWatch`
  (on battery, steady level): from `EveningBatteryHour` (17–23, app.json), once a day (`EveningBatteryTold`, kept over
  restarts): time left (`BatteryMath.TimeLeft`, learned model) < 1.1 × usual awake minutes a day (`UsualAwakeMinutes`:
  battery-history rows of the last 7 full days with ≥ 30 rows; one row = one awake minute), or ≤ 35 % without a learned
  model → tray notification + `NOTIFY SHOW breathe FF8C00 FF3000 1.0 60 100` (no `wake`). UI: Device › Battery ›
  Charge Reminder switch + hour box on one line (chart 125 px, switch gaps 8 to keep the tab without scrolling).
- **FitCheck COMBO lines (UX-6):** every visible ComboBox item measured against `ActualWidth − padding − 30` (arrow);
  boxes widened (Profiles card 330, Focus key boxes 190, …) and long es / fr / it / pt-BR / ru texts shortened: 12
  languages clean at 1300 + 1360 (no wraps, no SCROLL, no COMBO).
- Focus key rows "Start / pause", "Focus mode on / off" now through `L.T` (were English in every language).
- `release.yml`: "Inno Setup is the real one" step — Authenticode of ISCC.exe / ISCmplr.dll / ISPP.dll / islzma.dll
  must be Valid with `O=Pyrsys B.V.` (Inno's publisher, checked on 6.7.1). Setup.e32 / SetupLdr stubs are unsigned.
- **Text rendering (owner: blurry text, unequal "II"):** `App.xaml.cs` OnStartup class handlers. Window.Loaded sets
  `TextFormattingMode Display` + `TextRenderingMode ClearType` as real values on every window (the old
  `OverrideMetadata(typeof(Window))` only changed the Window's own default and never reached the texts), `UseLayoutRounding`,
  Window.Background = BgBrush when empty, `RenderOptions.ClearTypeHint = Enabled` on the opaque root Panel; ScrollViewer.Loaded
  repeats the hint on the scroll content (a clip drops ClearType). csproj `RuntimeHostConfigurationOption
  Switch.System.Windows.Appearance.DisableFluentThemeWindowBackdrop = true` (no Mica: a see-through window falls back to grey).
  Every `SemiBold` -> `Bold` (Display draws SemiBold as thin as Regular), NOT the map key labels (`MainWindow.Map.cs`).
  The Fluent title-bar caption stays grey-smoothed. Proof only with PrintWindow (flag 2), never CopyFromScreen.
- **fitcheck:** measures in the text's own `TextFormattingMode` (Ideal measuring gave fake +1..5 px wraps) and lists
  `LABEL` (fixed-width one-line label with < 6 px to spare) and `CLIP` (one-line text cut off) lines. Fixed with it:
  Lighting top card label column 110 -> 124, tr "Lights off after (…)" shortened, Notify per-app style box 135 -> 165.
- **Map labels:** numpad number centred like every key, second job on the cap's bottom edge (hidden while a badge tab
  shows, `_numSubLines`); all legend sizes ~+15 %; wheel badge 12. A taller Lighting / Macros map (240) made pages scroll.
- **Charges table:** `Span` shows "{0} d {1} h" from 24 h; "(running)" moved into the hint sentence (own key).
- **README pictures:** `CLAYMORE_SHOT_PROGRAMS` (only with `--uitest`) = sample "Running Now" names; take them in a sandbox
  copy with the effect set to a lit one, `LockApps` replaced and `battery-history.csv` included (session notes v1.22-3).
- `docs/desk-tests.md`: "Start here — the short list" at the top (10 steps, the rest is backlog), obsolete rows marked,
  section AC.
- **Open:** SEC-3 (v2.0), COD-4 (keyboard), UX-14 (P2 / P3); owner: repo settings, Google verification, SignPath.

### v1.21 (2026-12-02, released): review leftovers, built without the owner

- **Helper texts (UX-2):** `Services/BridgeTexts.cs` writes `BridgeTexts.ini` next to the bridge's settings at every
  app start (only when the content changed): `wheel_<mode>`, `wheel_<mode>_held`, `panic_1`, `panic_2`, in the app's
  language. The bridge's `Text(key, english)` (`Bridge.Numpad.cs`) reads it when a note is shown (≤ 16 KB file, ≤ 300
  characters a line), English when missing. New bridge texts: add a key there and a line in `BridgeTexts.Write`.
- **Late open (COD-10):** `OpenKeyboard` collects the handles first; `Publish()` makes them `ctrl` + readers under
  `openLock` only while `openWaiting` (set by the loop before `TimedIo`, cleared after it). An open that finishes after
  the 3 s limit disposes what it found ("Keyboard found after the open's time limit"). The selftest / `--test` path
  doesn't set `openGuarded`, so it publishes as before.
- **Typed text (COD-13):** `{space}` field (bridge, filled in before the others); app `EdgeSpaces` on save; Keys page
  field list has "Space (start or end)".
- **`[debug] read_only` (PUB-9):** `Settings.ReadOnly`; `HidWrite` drops every command except `00 C0` frames and
  `00 12` questions and logs each dropped command once. For porting (`PORTING.md` step 1.3); ini only.
- **README (PUB-8):** "Words the app uses" glossary, no version tags in the tour / table, "What's new" = two newest
  versions + `CHANGELOG.md`, reference parts in `docs/reference.md` (links there are relative to `docs/`). New
  versions: add the line to both README "What's new" (drop the oldest of the two) and `CHANGELOG.md`.
- **SEC-5:** `WindowsSdkPackageVersion` pinned in the csproj; no NuGet lock file (it stays empty for this project).
- `HW` error "action_not_supported" text goes through `L.T` now.
- **Screen off (COD-9, owner: yes):** `screenDark` in the loop: `black_on_sleep` + `displayOff` + `IdleSeconds() >= 60`
  joins the idle lights-off pause (`kbIdlePaused`, STATUS `idlepause=1`); its own log line. Desktops go dark too when the
  monitor turns off. Unverified on Modern Standby (DT-6).
- **UI (UX-7, UX-13):** first-run "Starting preset" = `UniformGrid` of radio buttons (`_pick`, null = keep); slider rows
  with a hint under the slider put their label / value at the top (`VerticalAlignment="Top"`, margin 10); colour
  buttons carry `BorderBrush="{DynamicResource LineBrush}"`. Pictures: `--shots <dir> paper`, `--dialogshots <dir> paper`
  (theme ids from `ThemeManager.Themes`, e.g. paper = light) with `CLAYMORE_DATA` / `CLAYMORE_PORT` and a sandbox bridge.
- **Open:** SEC-3 (v2.0), COD-4 (keyboard), UX-14 (desk tests P2 / P3), SEC-5 Inno
  Setup hash; owner: repo settings (environment reviewer, CodeQL, MFA).

### v1.20 (2026-12-02, released): fixes from the post-public review (`docs/review-2026-12-fable-public.md`)
Status per finding: the table at the top of that file. Desk tests: `docs/desk-tests.md` section AA (DT-1…DT-10).
- **Restore check = allow-list** (`MainWindow.Backup.cs` `IsRiskyJob`): reads the kind exactly like the bridge (text
  before the first `:`, trimmed, lower case). Passes without a question: one-key `key:` / `media:`, `hw:`, `wheel:`,
  `mouse:`, `focus:`, `mic:`, `disabled` / `own` / `none`, empty. Everything else (run, text, seq, combinations,
  unknown) is listed unticked. A new job kind that is harmless must be added there, or restores will ask about it.
  The bridge refuses a kind with a space / tab (`RunAction`). Restore limits: zip ≤ 20 MB, ≤ 2,000 entries, each entry
  read through `CappedStream` (4 MB); a failed restore runs the undo snapshot. `BackupPart.Id` is fixed, `Short` shown.
  uitest group `restore-risky`.
- **Remaps remember what they pressed** (`Bridge.Hook.cs` `sentDown`, `PressRemap` / `ReleaseRemap` / `ReleaseRemaps`):
  id `s:<scan>` (hook keys) or `n:<name>` (numpad keys). A key-up releases what is in the table, before any cfg check;
  an up that is not in the table but reaches a remap passes through (Windows saw the key's own down). Everything is
  let go on a settings swap (`LoadSettings`), `PAUSE 1`, `LEARN ON`, `ReleaseHeld` (link drop), quit and the fatal
  exit. Tap / hold keeps its own release (`Bridge.Macros.cs`).
- **Bridge keeps running:** `OpenE131` (port 5568 taken → run without, retry 30 s; packets redraw only while
  `base = follow`); wake socket bound + `control.Connect` to it; `BridgeLoop` closes its sockets in `finally` and the
  worker starts it again (exit after 5 errors in a minute); sign-in task `RestartCount 3` / `PT1M`.
- **Key hook installed again** (`Rehook`, `RehookFilter` on the hook thread, thread message `WM_REHOOK` 0x8001): on
  resume, unlock and after a hook call over 200 ms, at most every 10 s; the new hook goes in before the old one is
  removed. `hookHandle` / `hookThreadId` set in `ClaymoreIIBridge.cs`.
- **Clean close:** `PowerWindow` handles WM_CLOSE (`taskkill` without `/F`) like the tray's Exit (`quitByClose`). The
  Setup (`CloseBridgeGently` in `[Code]`, also at `usUninstall`) and `install-simple.ps1` ask first, wait ≤ 3 s
  (mutex `Local\ClaymoreIIBridge`), then `/F`.
- **Pipe:** Deny rule for NETWORK; `PipeRequest.Done` is a `ManualResetEventSlim` disposed after use; status compare
  `LitAsDark` (no regex).
- **Updater** (`Services/Updater.cs`): GitHub API only (no `gh`); `FetchAsync` streams to disk, 30 s per read, no total
  limit, ≤ 500 MB; `DownloadAsync(rel, IProgress<int>)` → "Downloading… n %".
- **App:** `DispatcherUnhandledException` handled (except out-of-memory etc.); "Connecting…" for 5 s at start
  (`StillConnecting`, `NotRunningText`); Drive sign-in can be cancelled (`_driveSignIn`, the Connect button);
  `AppSettings.Save`, Drive state and token through tmp + move; bug-report scrubber catches non-ASCII names and the
  whole "App rule -> …exe"; new installs' shared preset = "Standard preset" (`LookStore.Migrate`).
- **One version everywhere (PUB-3):** `build.ps1` reads the csproj `<Version>`, fails unless `bridge/ClaymoreIIBridge.cs`
  `VERSION` agrees, and writes `build\BridgeInfo.cs` (product, company, file version) into the bridge. csproj has
  `<Company>` and no "+commit"; the Setup sets `VersionInfoProductName / ProductVersion / Company`.
- **Release workflow:** builds `refs/tags/<input>` only, checks tag = csproj = bridge, actions pinned to commits,
  Inno Setup 6.7.1, `global.json` (SDK 10.0.404, latestPatch — also used by local builds), secrets checked before they
  go into source, artifact 7 days. `.github/dependabot.yml` (actions, monthly). Never add another trigger.
- Installed folder and zip carry `LICENSE.txt` + `THIRD-PARTY-NOTICES.txt`. `L.RuntimeWords()` lists texts translated
  only at run time ("Vibrant", "You can close this tab.") so `tools/i18n.py keys` keeps them.
- Docs: PRIVACY.md + `site/privacy.html` (notification senders stored, clipboard, running programs, focus log, Drive
  zip contents), README (no version in prose, pipe, selftest / uitest, portable folder), `PORTING.md` (first
  start writes settings), `docs/security-review.md`, CLAUDE.md.
- **Words (owner, UX-5):** the bridge is the **"background helper"** for users ("helper" where space is short:
  "Helper not running", "Start the helper again"); never "service" or "driver" in UI or user docs. Promise: "no
  Windows services, no kernel drivers". "Bridge" stays the developer word (files, logs, this map).
- Release checks: the restore's risky-key list skips comment lines (the default file's "; <key> = <action>" was
  listed); `tools/uitest.ps1` tests the **installed** app (`-Dir`), so install the new Setup before running it; the
  Device › Overview dongle text is "not known yet" with the reason in the tooltip (fits at 1300). Fit check with the
  owner's data: Home scrolls +178 (the owner's own board arrangement; fresh data fits).
- **Open:** SEC-3 (v2.0), COD-4 (HID write limit: overlapped control handle), COD-9, COD-10, COD-13, UX-2, UX-7,
  UX-13, PUB-8, `[debug] read_only`; owner: repo settings (environment reviewer, CodeQL, MFA).
- **Words (owner, UX-9):** "key set" for a named set of key jobs (files stay `Macros\macros-NN.ini`, ini `[macros] set`);
  never "macro set" in UI or user docs. PUB-12: real name in LICENSE / About stays (owner).

### v1.19 (released 2026-12-02): Macros selection, one dialog look, map / dialog checks
- **Map size (measured, owner: settled in the v1.18.1 chat):** `--fitcheck <file> [width] [height]` now also writes a
  `MAP` line per page / tab (`MapBox` and `PreviewCard` size, MaxHeight, viewport); `tools/fitcheck.ps1 -Width 1570x1050`
  takes width x height. With `CLAYMORE_FITSHOTS=<folder>` it saves a picture of every page / tab that shows the map. At
  1570 x 1050 and 1344 x 961 Lighting and Macros are equal on every tab (738 x 246 / 588 x 196), pixel-identical on the
  installed app at 1360 x 1000.
- **Macros › Keys selection (user: "the clicked key stays selected"):** the key being edited gets the accent outline on the
  map (`ShowMacro` puts it in `_sel` while on Macros); `PageShown` lets go of `MacroKey` / `MacroList` on any tab or page
  change that leaves Macros › Keys, so coming back shows "Click a key on the map" and no outline. Keys picked through
  "Macro for this key →" / Profiles → Wheel are set after `Select`, so they stay. Checked on the installed app.
- **One dialog look (user: "confirmation windows have different colours in places"):** First run and Keyboard check had the
  Windows frame with Fluent's own grey (not the theme's surface: grey in Midnight / Graphite, different in Paper); now they
  are card windows like every other dialog (`Ui.MakeCardWindow(…, showTitle)`; texts without their own colour take
  `TextBrush` from the card). Hints use `MutedBrush` (`Ui.Muted`, was 70 % opacity); Keyboard check tiles use `LineBrush`
  (were white, unseen in light themes) and its long check box text wraps. The last Win32 `MessageBox` (bridge start
  error) is `Dialog.Info`. Only the Windows file dialogs keep the system look.
- **Developer check `--dialogshots <folder> [theme,…]`** (`MainWindow.DialogShots.cs`, run with `--uitest` and a sandbox
  bridge): every dialog kind (confirm, danger confirm, info, choose, input, colour, game preset, recorder, first run,
  keyboard check, tour) off-screen per theme, saved with `PrintWindow` (the black corners in the pictures are the
  transparent window edge, not on screen). `Dialog.Preview` builds a dialog without showing it.
- README title: GitHub's renderer (`gh api markdown`) gives `<h3>`; github-markdown-css draws `border-bottom` only on h1 /
  h2, so no line (h3 is 1.25em, smaller than the old h1). Final look still to be seen on the pushed README.
- **Laptop screen brightness (wheel Brightness mode):** the owner's monitor answers no DDC/CI (dxva2 err 203), so the
  bridge now falls back to Windows' own brightness (`WmiBrightness`, WMI `root\wmi` `WmiMonitorBrightness(Methods)`,
  works on laptop panels only; `System.Management.dll` added to the bridge build). A desktop monitor answers "not
  supported": logged once. **Unverified** on a laptop: desk test Z5.
- **Developer check `--logexport <zip>`:** writes the bug-report zip without the UI (window off-screen). Checked on a
  copy of the owner's real data: no user / PC / program / notification-app names, keys, macros or Google fields.
- **`docs/security-review.md`:** first self-review of the hook, `run:` jobs, typed text, the pipe (DACL +
  `CurrentUserOnly`), E1.31 and wake ports, tray start, logs and the Drive token. Independent review still open.
- **`site/`** (owner: GitHub Pages): home page + privacy policy with Google's Limited Use statement, for the Google
  sign-in to leave "Testing" at v2.0; publishing steps in `site/README.md` (only once the repo is public).
- **Clean Windows 11 VM (2026-12-02):** the downloaded Setup (Mark of the Web) is stopped by SmartScreen (unsigned:
  README Install note); a silent "for me" install, start and uninstall work without admin; the uninstaller leaves only
  the settings folder (silent = keep). Armoury Crate idle there: 10 processes, ~200 MB working set (~1.2 GB private);
  ours ~65 MB in 2 processes (README comparison table).
- `ru.json`: "No listed program in front" shortened (wrapped at 1300).
- **Pipe line cap:** `ReadLineCapped` (`bridge/Bridge.Pipe.cs`) replaces `ReadLine`: stops keeping characters at 8,192
  and skips to the line end (`ERROR too_long`); `\r` dropped, `\n` ends a line (no `Peek`, which would wait on the pipe).
- **Fresh-data fit check (all 12 languages, 1300 and 1360 x 1000):** empty-state texts only seen with no data wrapped in
  10 languages. Three English texts shortened (Notification Light "No apps yet…", Macros › Keys "No keys changed in this
  set.", Backup "Not set up in this copy of the app.") plus per-language shortenings; now 0 lines, 0 scroll everywhere.
  The 47 "missing" per language are symbols / numbers / colour codes / "Vibrant" (kept on purpose).
- **Going public, prepared:** `docs/code-signing.md` (owner: SignPath Foundation), `site/code-signing.html` (policy page
  SignPath asks for), `.github/workflows/release.yml` (manual start only, never run yet: .NET 10 + Inno Setup via
  Chocolatey, Google client from repo secrets, `build.ps1 -Release`, uploads `release/*`). Owner: repo goes public
  quietly before v2.0 (SignPath needs it), announcement at v2.0; one Fable review before the switch.
- **`PORTING.md`:** how to adapt a fork to another ASUS keyboard (ids, LED table, map, features per file, safe
  testing). This repo stays Claymore II only; linked from README Known limits and CONTRIBUTING.
- README after a fresh-eyes review: page count, no-scaling text, OpenRGB vs "keyboard only", SmartScreen hash check,
  General merged, firmware bullet indent, exact sleep values, focus-log.csv in the file table. Open items for the
  Fable review: version tags in feature text, glossary, long bullets, "What's new" length.

### v1.18.1 (2026-12-02, not released — v1.19 checks and finishes it): logo click back, tray icon redrawn, Static picker in the card
- **Map logo click (user: "back to the old way"):** one click on the logo opens `ShowLogoPopup` again (left / right / both,
  each with **Follow lighting**); v1.17's split click (C / II open the picker, right-click the chooser) is gone. Two
  transparent hit areas (`Tag` = `LogoLeft` / `LogoRight`, split at `MapLogo.SplitX`) paint / erase on mouse down while
  painting, so the eraser works on the logo like on keys; on the Groups tab a click adds that light. Logo moved 3 px right,
  2.5 px down (it sat on the top edge).
- **The II is as thick as the C** (`MapLogo.OwnParts` Bar 19 → 26 = the C's stem, measured) — same number in
  `tools/make-icons.ps1`, so map, app.ico, About logo, README logo and wizard pictures match. make-icons: the mark fills
  86 % of the tile at 16–20 px, 80 % at 24–32, 72 % from 40 px (room round it). **Rule: run make-icons, then build** (the
  exe embeds app.ico; installing a build made before make-icons ships the old icon).
- **Tray icon (`Services/TrayIconArt.cs`)**: drawn for the tray's own size (`SmallIconSize`, 16 px at 100 %), not the app
  icon scaled down (Microsoft: a small icon made for its size, transparent). The C II is `n / 2` tall on whole pixels
  (16 px: 14 x 8), under it a `n / 8` battery bar whose length is the real % (last pixel partly lit), colours green > 50,
  yellow 20–50, red < 20 / low, cyan charging, amber high voltage, full green when charged on the cable. No bar: option off
  / unknown / no battery. The v1.9.8 ring and the badges (bolt, tick, !) are gone (unreadable at 16 px — tried, the owner
  rejected: letters ~6 px tall). Device › Battery switch text: "… (a bar under the logo)".
- **Static colour (`InlineColorPicker.cs`)**: Lighting › Effects › Static colour card holds the picker itself (square, hue,
  hex, recent, Vibrant set); live on the keyboard, recent list on a finished pick. `BaseColorBtn` is gone (`BasePicker`).
- **Map size:** Lighting and Macros both `196 + extra` (was 198 / 196: the map jumped between them).
- **Text:** `RootGrid` has `RenderOptions.ClearTypeHint="Enabled"` + ClearType (the Fluent backdrop made WPF fall back to
  grey anti-aliasing); `NavIcon` style `FontWeight="Normal"` (the selected page's SemiBold made a fake-bold, smeared icon).
- README: `<h3>` title (GitHub draws a line under h1 / h2 through the logo row), "What's new" 1.18.1, tray bar words.

### v1.18 (2026-12-02): review of the v1.17 parts, hold time in the UI, v2.0 docs (built without the owner)
- **Review fixes (Fable-style pass over MapLogo, map hit areas, About):** logo titles / tooltips were built as
  `L.T("Logo – ") + label.ToLowerInvariant()` (wrong in German nouns, Turkish İ/ı, word order): now whole keys
  (`"Logo – left light"`, `"Choose a colour for both lights"`…; `LogoChoice(label, title, tip, lights, half)`). The battery
  bar tooltip translates bottom / top / middle; Device's "keyboard reports" line translates never / off.
  **Rule:** never glue a translated label into another translated text or lower-case it; give the whole sentence its own key.
- `MapLogo.FromSvg`: 1 MB limit like the PNG (an svg over it falls back to `logo.png`, then the own logo).
  `MapLogo.FromPng`: reads the size from the header first (`BitmapDecoder`, `DelayCreation`) and decodes at most 1024 px on
  the longer side, so a small file holding a huge picture is never unpacked at full size (was: full decode, then a second
  decode when wider than 1024).
- Settings › About: the "unofficial / no warranty" line shows before the first STATUS too; `AboutText` is set only when it
  changed (STATUS arrives every few seconds); new link **Third-party notices** (`/blob/main/THIRD-PARTY-NOTICES.md`).
- Macros › Keys: **hold time** combo `MacroHoldMs` next to "When held" (150–1000 ms, `HoldTimes`), shown while a hold job is
  picked; writes `[macros] hold_ms` of the main settings (one value for every key; the bridge already re-reads it live).
  Before, it was ini-only (CLAUDE.md: every setting in the UI).
- Docs: README "What's new" per version (1.10–1.18) instead of the 1.9.11 list (kept as a subsection), typing-language light,
  When held and Settings › About in the tour, logo-file rules updated, the comparison table's memory cell made neutral.
  `CONTRIBUTING.md`, `.github/ISSUE_TEMPLATE` (bug / idea / translation forms, security link) and
  `.github/pull_request_template.md`; no workflows (Actions + CodeQL only when public). `docs/publishing-research.md` §6 ticks:
  LICENSE holder, warranty wording, comparison table, Save-logs review, contributor guidance.
- Translations: `tools/i18n.py check` keeps 0 missing / 0 unused (the three stale keys Keys & Groups / More Lights /
  Presets were dropped). Lang files are written in their own order, CRLF, no newline at the end.
