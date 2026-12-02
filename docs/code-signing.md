# Code signing before going public (research 2026-12-02)

**Owner's pick (2026-12-02): SignPath Foundation.** Apply as soon as the repo is public; until it is approved the
first public release may be unsigned (README Install note covers SmartScreen). Certum stays the fallback if
SignPath says no (owner to decide then).

Goal: Windows SmartScreen ("Windows protected your PC") should not stop the Setup. Seen in the clean VM: the unsigned
Setup with Mark of the Web is blocked (`docs/DEVELOPER-MAP.md` v1.19).

**Important:** no certificate makes SmartScreen go quiet on day one any more. Since 2024 an EV certificate no longer
skips the warning either; reputation grows with clean downloads of files signed by the same certificate (weeks,
"hundreds of installs" per secondary sources, unverified). A signature still helps at once: the dialog names a
publisher instead of "Unknown", antivirus trusts it more, and reputation stays when we ship new versions.

| Route | Cost | Who / where | Needs | Notes |
|---|---|---|---|---|
| **SignPath Foundation** (free OSS program) | Free | Any country | Public repo, OSI licence (MIT is fine), no closed parts, build in CI (GitHub Actions) from the public code, MFA for the team, manual approval per release, a code-signing policy page with "Free code signing provided by SignPath.io, certificate by SignPath Foundation" | Certificate is in SignPath Foundation's name, key in their HSM. Only possible after the repo is public. One-person projects: ask them whether one maintainer may approve. |
| **Certum Open Source Code Signing** | ~€25 (own card) / ~€49 cloud (SimplySign) per year | Individuals, any country; ID check | Non-commercial open source | Certificate in the owner's own name (shows the owner's real name as publisher). Max 460 days from 2026-03-01. Can be done before going public. |
| Azure Artifact Signing (was Trusted Signing) | $9.99 / month | Individuals only in the USA / Canada | Paid Azure subscription | Not open to an individual in Türkiye. |
| OV certificate (SSL.com, Sectigo…) | ~$130–500 / year | Anyone | Hardware token or cloud key | Same reputation building as Certum, much dearer. |
| Microsoft Store / winget (no certificate) | Free | Anyone | Store: free individual developer account; winget: a manifest PR | Installs from the Store / winget carry no Mark of the Web, so no SmartScreen prompt (**unverified** for our Setup). Extra places to get the app, not a replacement for a signed download. |

Prices and conditions from secondary sources, check the vendor's page before paying:
[Microsoft: code signing options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options),
[SignPath Foundation conditions](https://signpath.org/terms.html),
[Certum open source (cloud)](https://shop.certum.eu/open-source-code-signing-on-simplysign.html),
[devclass on Artifact Signing](https://www.devclass.com/security/2026/01/14/code-signing-windows-apps-may-be-easier-and-more-secure-with-new-azure-artifact-service/4079554).

## Prepared (v1.19, not run yet)
- `.github/workflows/release.yml`: manual start only (no run on push), Windows runner, .NET 10 + Inno Setup
  (Chocolatey), Google client written from repo secrets `GOOGLE_CLIENT_ID` / `GOOGLE_CLIENT_SECRET`, make-icons,
  `build.ps1 -Release`, uploads `release/*`. **Unverified** until its first run; the SignPath step comes after approval.
- `site/code-signing.html`: the policy page with SignPath's attribution line, team / roles, privacy sentence.
- Open: `build.ps1` writes `SHA256SUMS.txt` before signing; with SignPath the sums must be made again from the signed
  files (and the Setup must be built from the signed exes, so sign in two rounds: exes, then the Setup).

## What the build needs either way
- Sign `ClaymoreIIControl.exe`, `ClaymoreIIBridge.exe` and the Setup (Inno Setup `SignTool=` so the uninstaller is
  signed too), with a timestamp.
- SignPath route: a GitHub Actions workflow that runs `build.ps1 -Release` (needs Inno Setup + .NET 10 SDK on the
  runner) and sends the files to SignPath; the release is made from the signed artifacts.
- `SHA256SUMS.txt` is made after signing (the updater checks it).
