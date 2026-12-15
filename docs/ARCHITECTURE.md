# How the code fits together

A short map for contributors. The keyboard's protocol is in [protocol.md](protocol.md), settings files and macro
syntax in [reference.md](reference.md).

## The two programs

```
OpenRGB (optional) --E1.31, 127.0.0.1:5568--> ClaymoreIIBridge.exe --HID--> keyboard
Claymore II Control (app) <--named pipe ClaymoreIIControl-<SID>--> bridge
app --writes--> ClaymoreIIBridge.ini, Slots\, Profiles\, Macros\, Apps.ini, Onboard.ini --read--> bridge
```

- **The bridge is the product.** `ClaymoreIIBridge.exe` (the "background helper") runs all the time for the signed-in
  user, owns the keyboard and draws every frame. The app is a settings editor and preview; closing it changes nothing.
- **Settings travel through files** in `%LOCALAPPDATA%\ClaymoreIIControl`. The app writes them; the bridge re-reads
  them within a second. The pipe is for live things only: status, the preview frame, onboard actions, tests. The
  bridge pushes `EVENT …` lines (status, frame, profile) to the app.
- **One render path.** The base lighting is an effect, a static colour or the last grid OpenRGB sent; everything
  else (ripples, battery lights, layers, fixed key colours) is drawn on top, so every feature works in every mode.

## Bridge (`bridge/`)

C# 5 on .NET Framework 4.8, built with the `csc.exe` that ships with Windows (no `$""`, `?.`, `out var` or
expression-bodied members). One `static partial class ClaymoreIIBridge` in several files:

| File | What it holds |
|---|---|
| `ClaymoreIIBridge.cs` | Entry point, key tables, Win32 HID, log, battery history, `--selfcheck` |
| `Bridge.Keyboard.cs` | Opening the keyboard, reports in, writes with time limits, the `--sandbox` keyboard |
| `Bridge.Loop.cs` | The worker loop, pipe requests, E1.31, power events (sleep, wake, shutdown) |
| `Bridge.Effects.cs` | Everything that draws: effects, ripples, heat, battery lights, focus timer, notification light |
| `Bridge.Layers.cs`, `Bridge.Load.cs` | Extra lights drawn as layers (evening dimming, level bar, mic, PC load) |
| `Bridge.Settings.cs`, `Bridge.Names.cs` | Reading the ini files, profiles, presets, app rules |
| `Bridge.Hook.cs`, `Bridge.Macros.cs` | The low-level key hook, remaps, tap / hold, recorded macros, quick switch |
| `Bridge.Numpad.cs` | M1–M4, the wheel, key learner, combos, brightness |
| `Bridge.Hardware.cs` | Jobs stored on the keyboard, dongle pairing |
| `Bridge.Pipe.cs` | The named pipe (this Windows user only) |
| `Bridge.RawInput.cs` | Tells the Claymore apart from other keyboards for ripples and heat |

Rules that are easy to break:

- Only the worker loop writes lighting to the keyboard. Other threads set a flag and call `Wake()`.
- The key hook runs on its own thread and must never block: every key press on the PC waits for it.
- No polling that costs CPU, no allocations per frame (buffers are reused).
- Never log key presses or the names of programs in front (only that an app rule switched).
- Static fields with initialisers must not read a field of another file (the order between files isn't fixed).

## App (`app/ClaymoreIIControl/`)

WPF on .NET 10 with the Fluent theme.

- `MainWindow.*.cs`: one partial class, one file per area (Lighting, Macros, Battery, Focus, Backup, Drive, …).
  `MainWindow.Shell.cs` is the navigation; the pages themselves are UserControls in `Pages/`.
- `Services/`: everything without UI, for example `BridgeClient` (the pipe), `IniFile`, `AppSettings` (`app.json`),
  `KeyboardLayout`, `OpenRGBClient`, `Updater`, `DriveBackup`, `Loc` (languages).
- Every text in code goes through `L.T("…")` or `L.F($"…")`; the English text is the key. Translations are in
  `Lang/<code>.json` (see [CONTRIBUTING.md](../CONTRIBUTING.md#translations)). Never build a sentence out of
  translated pieces.
- Every setting needs a control in the app, not only a line in an ini file.

## Adding things

- **A new effect:** a `case` in `EffectColor` / `EffectColorAt` (bridge), the effect lists in the app (Lighting page
  and tray), the default ini and the README, and a line in `tools/selftest.ps1`.
- **A new setting:** a `Settings` field, its line in `ParseIni` and the default ini (bridge); a control in the app
  (most controls only need a `Tag="section:key"`); the README table.
- **A new light:** the key table order is shared by the bridge's frame and the app's preview. Change both sides.

## Tests

- `.\build.ps1` runs the bridge's `--selfcheck` and a bad-request check on every build.
- `tools\uitest.ps1` drives the app through UI Automation against a simulated keyboard (`--sandbox`) and its own data
  folder. It never touches your keyboard or settings.
- `tools\selftest.ps1` drives the real keyboard through the running bridge and puts your settings back afterwards.
- `tools\fitcheck.ps1` lists texts that wrap or pages that need scrolling, per language.
- Things only a person at the keyboard can see (what the lights do) are not written down as fact until someone has
  checked them; [protocol.md](protocol.md) marks each command as verified or not.
