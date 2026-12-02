# Contributing

Thanks for wanting to help. Claymore II Control is a small, one-person project for one keyboard, so a few rules keep
it small and safe.

## What the app stands for

These are not up for change in a pull request:

- **Keyboard only.** The app never controls other RGB devices; whole-PC lighting goes through OpenRGB.
- **No administrator rights** for installing, running or any setting.
- **Light.** No Windows services, no kernel drivers, no polling that costs CPU.
- **Local and private.** No telemetry. Key presses never leave the PC and are never written to a log. Anything that
  talks to the internet is off until the user turns it on.
- **One keyboard.** Support for other ASUS keyboards belongs in a fork: see [docs/porting.md](docs/porting.md).
  Verified protocol notes for other models are welcome as an issue.

## Reporting a problem

- **Bugs:** open an issue with the "Bug report" form and attach the zip from **Settings › General › More › Save logs
  for a bug report…** (it holds no key presses, macros or typed text; see [README](README.md#reporting-a-problem)).
- **Security problems:** never in a public issue. See [SECURITY.md](SECURITY.md).
- **Translations:** the twelve languages were made by AI. Wording fixes are very welcome: open an issue with the page,
  the text you saw and the better text, or change `app/ClaymoreIIControl/Lang/<code>.json` in a pull request.

## Building

Windows 10/11, the .NET 10 SDK, nothing else (the background helper is built with the `csc.exe` that ships with
Windows' .NET Framework 4.8).

```powershell
.\build.ps1
```

builds the background helper and the app into `build\`. `.\build.ps1 -Release` builds the self-contained app, the
installer (needs Inno Setup 6.7+) and the portable zip into `release\`.

How the code fits together, and where new things belong: [docs/DEVELOPER-MAP.md](docs/DEVELOPER-MAP.md). The keyboard
protocol: [docs/protocol.md](docs/protocol.md).

## Tests

- `tools\uitest.ps1` drives the app through UI Automation against a simulated keyboard (`--sandbox`) and its own data
  folder; it never touches your keyboard or settings. About 90 seconds; `-Only a,b` runs single groups.
- `tools\selftest.ps1` talks to the background helper on a **real** keyboard (about 40 seconds).
- `tools\fitcheck.ps1 -Lang en,de,tr,ru` lists texts that wrap or pages that need scrolling at the smallest window size.
- `python tools\i18n.py check` lists missing translations.

## Pull requests

- One topic per pull request, with a few words on what changes for the user.
- Every text shown in the app goes through `L.T("…")` or `L.F($"…")` (English text = key), and the new keys need an
  entry in every `Lang\<code>.json` (`python tools\i18n.py keys`, then `check`).
- Every setting a user may want must be reachable in the app, not only in the `.ini` file.
- Don't write down keyboard behaviour as fact unless it was tried on a real Claymore II; mark guesses "unverified".
- Never log key presses or the reports of the keyboard's key interface.
- No new dependencies without a good reason; the app should stay small.

By contributing you agree that your contribution is released under the project's [MIT licence](LICENSE).
