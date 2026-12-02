# Third-party notices

What ships with Claymore II Control, and where its knowledge comes from.

## Shipped with the app

| Part | Licence | Where |
|---|---|---|
| .NET runtime and WPF (the release build bundles them: "self-contained") | MIT, © .NET Foundation and Contributors | <https://github.com/dotnet/runtime>, <https://github.com/dotnet/wpf> |
| Windows SDK projection for .NET (`Microsoft.Windows.SDK.NET.dll`, `WinRT.Runtime.dll`: notifications, Windows events) | MIT, © Microsoft Corporation | <https://github.com/microsoft/CsWinRT> |
| Chakra Petch font (keycap legends), SemiBold + Bold | SIL Open Font License 1.1, © 2018 The Chakra Petch Project Authors | `app/ClaymoreIIControl/Fonts/OFL.txt` |
| Installer built with Inno Setup | Inno Setup licence (free, also for commercial use), © Jordan Russell and Martijn Laan | <https://jrsoftware.org/files/is/license.txt> |

The bridge (`ClaymoreIIBridge.exe`) uses only the .NET Framework that comes with Windows. Icons are drawn from the
Windows "Segoe Fluent Icons" font that Windows provides; the font is not shipped.

## Protocol references (no code copied)

The keyboard commands are facts (byte values) learned from these sources and re-implemented in our own code. No
source code was copied from any of them. `docs/protocol.md` says where each part came from.

| Source | Licence | Used for |
|---|---|---|
| SignalRGB's public Claymore II plugin (<https://gitlab.com/signalrgb/signal-plugins>) | No licence file in the repository (checked 2026-12-01) | Per-key lighting packets, LED ids, the wave / rainbow packet |
| OpenRGB's ASUS Aura keyboard driver (<https://gitlab.com/CalcProgrammer1/OpenRGB>) | GPL-2.0-or-later (file headers, checked 2026-12-01) | Onboard profile, battery indicator and power commands (the same command family) |
| ASUS GearLink web configurator for the ROG Azoth (read in the browser) | ASUS, proprietary | Cross-check of the command family; facts only |
| ASUS's pairing utility as shared by [Asus-pairing-utility-tool](https://github.com/GG-GhostGaming/Asus-pairing-utility-tool) (watched while it paired the keyboard) | ASUS, proprietary | The steps behind Re-pair dongle |
| Our own USB captures of Armoury Crate and tests on a real Claymore II | – | Everything marked "verified" |

OpenRGB itself is a separate program the user installs; Claymore II Control only talks to it over its local SDK port
and E1.31.

## Trademarks

ASUS, ROG, Republic of Gamers, Claymore and Armoury Crate are trademarks of ASUSTeK Computer Inc. They are used only
to name the hardware this app works with. Claymore II Control is not affiliated with, endorsed by or sponsored by
ASUSTeK Computer Inc. The keyboard map draws the keyboard as it looks, including the logo printed on it.
