# Publishing research: Claymore II Control (before v2.0 goes public)

Date: 2026-11-18. Research notes, not legal advice. Points marked **[check with a lawyer]** need a qualified opinion before the repo goes public. Sources were searched and partly fetched; statute and directive wording should be re-checked on the official sites before quoting in the README. Written by a research subagent and reviewed on 2026-11-18 (Opus): the facts were not re-checked link by link; some sources are commentary or mirrors, as marked.

---

## 1. Trademarks: ASUS, ROG, Claymore, Armoury Crate

**US (nominative fair use)**
- The Ninth Circuit created the nominative fair use test in *New Kids on the Block v. News America Publishing*, 971 F.2d 302 (9th Cir. 1992). Its three factors: (1) the product cannot readily be identified without the mark; (2) only as much of the mark is used as is reasonably necessary; (3) the user does nothing that suggests sponsorship or endorsement by the mark holder. Source: [Lexplug case brief](https://www.lexplug.com/casebrief/new_kids_on_the_block_v_news_america_publishing_inc__661d4515b1d161e609b56601); [Playboy v. Welles, 279 F.3d 796 (9th Cir. 2002)](https://law.justia.com/cases/federal/appellate-courts/F3/279/796/506072) applies it.
- Other circuits use different tests. Confirm which applies to where you live and where you distribute. **[check with a lawyer]**
- Practical rule: use the ASUS/ROG/Claymore names only to say what the app works with. Do not use ASUS logos, ROG fonts/colours, "official", "authorised", or ASUS-style product art. Do not put "ASUS" in the app name.
- Source on the factors and disclaimer habits: [Trademark fair use overview (TMExpress)](https://tmexpress.com/trademark-fair-use/); [Nominative fair use overview](https://aaronhall.com/nominative-fair-use-allows-trademark-used-on-website-domain-name/). Disclaimers are not required but help; a "not affiliated" line is a supporting factor, **not a safe harbour**.

**EU**
- Directive (EU) 2015/2436 Art. 14(1)(c) (and the EU trade mark Regulation, same idea) allows third parties to use a mark where necessary to indicate the intended purpose of a product, in particular as accessories or spare parts, if the use follows honest practices. Source: CJEU case summaries quoted in [Lexploria/IPPT notes on BMW v. Deenik](https://www.ippt.eu/sites/ippt/files/1999/IPPT19990223_ECJ_BMW_v_Deenik.pdf) and [CELEX 61997CJ0063](https://inenuitvoer.sdu.nl/content/CELEX-61997CJ0063-ENG). Verify exact article numbers on [EUR-Lex](https://eur-lex.europa.eu).
- *BMW v. Deenik* (C-63/97, 1999): a garage may say it repairs BMW cars, unless the use suggests a commercial link with the owner. The same logic supports "works with ASUS ROG Claymore II" in plain text.
- Use must not suggest a commercial link. Same practical rules as US.

**Customary wording (suggested, not a legal standard)**
> ASUS, ROG, Claymore and Armoury Crate are trademarks of their respective owners. Claymore II Control is an independent open-source project. It is not affiliated with, endorsed by or sponsored by ASUSTeK Computer Inc. Product names are used only to identify compatible hardware.

Source examples: [trademark disclaimer guidance (UpCounsel)](https://upcounsel.com/trademark-disclaimer).

**Is "Claymore II Control" risky?**
- Medium risk. "Claymore II" is ASUS's model name (fine in descriptive text), but as the *app name* it reads as a product line of the device maker and suggests an official tool.
- Safer pattern: a distinct brand name + descriptive tagline, e.g. "**[NewName]** — open-source lighting and macro control for ASUS ROG Claymore II". Or "Control for Claymore II" is still weaker than a fully independent name.
- Before choosing: search the [USPTO TESS/Trademark Search](https://tmsearch.uspto.gov/), [EUIPO eSearch](https://euipo.europa.eu/eSearch/), and the GitHub/Store namespace for conflicts. **[check with a lawyer]** for any trademark filing.
- Keep the repo name, the exe name and the installer name in line with the chosen brand (not "ASUS…").

---

## 2. Re-implementing a protocol: interoperability and reverse engineering

**EU Software Directive 2009/24/EC, Art. 6 (decompilation)**
- Art. 6(1): reproduction and translation of code without the rightholder's permission is allowed when indispensable for interoperability of an independently created program, if (a) done by a licensee or someone entitled to use a copy, (b) the information was not already readily available to them, and (c) the acts are limited to the parts needed for interoperability.
- Art. 6(2): the information may not be used for other purposes, shared except when needed for interoperability, or used to develop a substantially similar program.
- Art. 5(3): a licensee may observe, study and test the program's functioning to learn ideas and principles. Art. 5(2)-(3) contract terms that conflict may be void.
- Sources: [Art. 6 text (legislation.gov.uk copy of the directive)](https://www.legislation.gov.uk/eudr/2009/24/article/6). The UK copy is a 2020 snapshot of the EU text; check EUR-Lex for the current wording.
- A May 2025 Commission non-paper discusses updating the directive (not in force as far as found). [Non-paper](https://interoperable-europe.ec.europa.eu/sites/default/files/discussion/attachment/2025-05/Non-paper%20PES%202025-05-09%20on%20updating%20Directive%202009-24-EC%20v01.pdf)

**US DMCA 17 U.S.C. §1201(f)**
- (f)(1): a person who lawfully obtained a copy may circumvent an access control to identify and analyse the elements needed for interoperability with an independently created program, if those elements were not readily available and no copyright is infringed.
- (f)(2): building and using circumvention tools is allowed for that purpose, if necessary for interoperability.
- (f)(3): information/tools may be shared only solely to enable interoperability.
- (f)(4): "interoperability" = ability of programs to exchange and mutually use information.
- Source: [17 U.S.C. §1201 (LII)](https://www.law.cornell.edu/uscode/text/17/1201). Scholarly and Copyright Office views on whether consumers may rely on (f) have shifted; **[check with a lawyer]**.

**What this means for us (practical)**
- The protocol is mostly *facts*: byte layouts, report IDs, LED index maps. Facts are not copyrightable; using them is generally fine.
- Circumventing an access control (e.g. auth/encryption in the firmware) is not what we do. Keep it that way; do not add it without review.
- Rule to keep: **only the facts get used; no code and no JS copied.** Document where each byte value came from (USB capture, OpenRGB, SignalRGB, own tests) in `docs/protocol.md`. Where a value came from reading GearLink JS, mark it and note it; see §3.
- Clean-room practice (common in open source, not a legal guarantee): one person/step extracts facts into a spec; the implementer works from the spec, not from source text. Source: [discussion on clean-room vs derived work (Debian legal list)](https://lists.debian.org/debian-legal/2005/06/msg00287.html); [license-discuss on reverse engineering and derived works](https://lists.opensource.org/pipermail/license-discuss_lists.opensource.org/2003-March/006530.html). These are commentary, not authority.

---

## 3. Licences of the sources

**SignalRGB public plugin repo**
- SignalRGB's docs say their released plugins are "open-source" and point to a public repo, but do not name a licence in the results found. [SignalRGB developer docs](https://docs.signalrgb.com/developer/plugins/). The LICENSE file on the GitHub repo could not be fetched.
- Action: open the SignalRGB plugins repo on GitHub and check for a LICENSE file before release. If none: treat the plugin as all rights reserved (same as GearLink). **Unverified.**

**OpenRGB (GPL-2.0)**
- OpenRGB is GPL-2.0 licensed. Some file headers in mirrors read "GPL-2.0-or-later" for the Aura keyboard controller; the mirror could not be checked against upstream. [OpenRGB site](https://openrgb.org); [Aura controller mirror (not upstream)](https://gitea.marinkevich.ru/grayhook/OpenRGB/src/branch/master/Controllers/AsusAuraUSBController/AsusAuraKeyboardController/AsusAuraKeyboardController.cpp). **Check upstream GitLab LICENSE and file headers: gitlab.com/CalcProgrammer1/OpenRGB.**
- Facts vs copying:
  - Learning byte layouts and writing our own code from them is not a derivative work in the usual view (commentary: [Rick Moen / Ian Lance Taylor on license-discuss](https://lists.opensource.org/pipermail/license-discuss_lists.opensource.org/2003-March/006530.html)).
  - Copying or closely translating OpenRGB code **is** a derivative work. Then the combined work must be GPL-2.0 (or later). MIT code cannot take GPL code in; GPL code can go into a GPL work. **[check with a lawyer]**
- Credit: GPL requires licence notices in copied code, not credit for facts. Crediting OpenRGB in the README is good practice and costs nothing.

**ASUS GearLink (web configurator JS)**
- No licence found. ASUS's site terms grant only a personal, non-transferable license to *access* its services; software is governed by its EULA, which was not found for GearLink. [ASUS Terms of Use Notice](https://www.asus.com/Terms_of_Use_Notice_Privacy_Policy/Official-Site). Default for unlicensed code: all rights reserved.
- Safe position: do not copy, paste, translate or redistribute GearLink JS. Only use facts (byte values) that are independently verified on the keyboard.
- **Highest-risk source.** If any value was learned by reading the JS, the README and `docs/protocol.md` should say so, and a fresh check via USB capture should be done for those values. **[check with a lawyer]** whether reading the JS for facts is covered by Art. 5/6 or §1201(f). Consider recording "verified on keyboard, independent of GearLink" where true.

**Our own licence: MIT**
- MIT is compatible with using OpenRGB as an external program (vanilla OpenRGB, unchanged) and with keeping GearLink out of the repo. It is **not** compatible with copying GPL-2.0 code into the repo (see above).

---

## 4. MIT warranty/liability and hardware wording

**MIT licence text (standard):**
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
Source: [opensource.org MIT](https://opensource.org/license/mit).

**Extra hardware wording (customary, to be added in README and install screen):**
- "Use at your own risk. This software sends commands to hardware (keyboard lighting, battery and power settings). It is not tested on every keyboard revision. The authors are not responsible for damage, data loss or warranty changes."
- "Using third-party software may affect your warranty. ASUS warranty terms are set by ASUS, not by this project." (Wording only; warranty effect is a matter for the user's local law and ASUS's terms.) **[check with a lawyer]** for consumer-law limits: EU/UK consumer law may not allow fully excluding liability for personal injury or for some statutory rights, so the "as-is" text is best paired with "to the extent permitted by law".
- Keep copyright line with the owner's legal name or a chosen pseudonym (a personal choice; the owner should decide).

---

## 5. Privacy of the global keyboard hook; AV false positives; code signing

**What to state (must be true at release)**
- The low-level keyboard hook runs locally only. Key events are used in memory for macros/remaps and the learn window; they are not written to disk, logs or the network.
- Logs contain no key data (only counts for the keyboard check, and the "Save logs for a bug report" export strips keys and program names — per project notes). Verify this in the release build before claiming it.
- No telemetry, no accounts, no network calls except the local OpenRGB/bridge ports on 127.0.0.1, **and** (v1.9.4) the optional Google Drive backup, which is off until the user connects it (Google hosts only; `drive.file` scope; see `docs/google-drive-setup.md`).
- v1.9.4 Sound meter effect: reads only the Windows output level meter (no recording, never the microphone; checked that the app is not listed under Windows microphone privacy). Say this in the privacy note too.
- Suggested README/privacy text: "Claymore II Control reads keyboard input only to run your macros and remaps. Keystrokes are processed in memory and are never stored, logged or sent anywhere. The app makes no network connections unless you turn on the optional Google Drive backup." Re-check after every release.
- Reason it matters: keyloggers use the same API, so users and AV engines are suspicious. Clear, checkable statements plus open source help.

**Antivirus false positives**
- Anecdote: an open-source input visualiser was flagged by Defender as Wacatac; the developer suspected the low-level input hooks. Unconfirmed cause. [Reddit thread, via a mirror site](https://red.joygnu.org/r/opensource/comments/1k4002t/made_an_opensource_input_visualizer_but_defender)
- Microsoft says there is no formal allowlist; the route is submitting the file to the Microsoft Security Intelligence (WDSI) portal with the SHA-256, detection name and steps. [Microsoft Q&A](https://learn.microsoft.com/en-us/answers/a/8202528); [WDSI false-positive note](https://textslashplain.com/2026/01/27/microsoft-defender-false-positives/)
- Reputation: new unsigned files start with no SmartScreen reputation; a valid signature helps but does not guarantee it. [SmartScreen reputation discussion](https://textslashplain.com/2024/11/15/best-practices-for-smartscreen-apprep/)
- Mitigations: sign the exe and bundled DLLs; publish SHA-256 sums; avoid packers/obfuscators; keep the installer simple; submit each release to WDSI. Windows 11 Smart App Control may block differently from SmartScreen — check which one fires. Unverified that `SetWindowsHookEx` itself raises heuristic scores.

**Code signing options**

| Option | Who can use it | Cost | Notes |
|---|---|---|---|
| SignPath Foundation (OSS) | Open-source projects with OSI licence and public repo | Free (per their terms) | Certificate issued to SignPath Foundation as publisher; MFA on GitHub and SignPath; origin verification and reproducible build via trusted CI; credit line required. Source: [SignPath origin verification](https://docs.signpath.io/origin-verification); [SignPath OSS page](https://about.signpath.io/product/open-source); [SignPath terms](https://signpath.org/terms). Requirements may change; check the application page. |
| Azure Artifact Signing (formerly Trusted Signing) | Public Trust certs: organisations in US, Canada, EU, UK; individuals in US and Canada (per a Microsoft Q&A answer; older rules were stricter) | Consumption-based; reported Basic $9.99/month for 5,000 signatures | No free OSS tier found. Confirm eligibility for your country on Microsoft Learn before paying. [Microsoft Q&A](https://learn.microsoft.com/en-us/answers/questions/5915697/can-an-irish-sole-trader-(non-incorporated)-qualif); [Azure pricing](https://azure.microsoft.com/en-us/pricing/details/trusted-signing/) (price figure to verify) |
| Commercial OV/EV certificate | Anyone verifiable | Typically a few hundred USD/year; not researched in detail | Check current CA prices; EV no longer gives an instant SmartScreen bypass (unverified; check Microsoft's current guidance). |

- **SignPath needs a public repo.** The repo stays private until v2.0, so SignPath can only be applied for at or after going public. Plan the first signed release for v2.0.
- Build reproducibility for SignPath: settings in version-controlled files, no manual overrides, no cached builds, build scripts reviewed. Our `build.ps1` is a PowerShell script; the CI setup would need a trusted build system (not yet in place). **Unverified fit; check with SignPath.**

---

## 6. Checklist before going public (v2.0)

1. **Licence decisions**
   - [x] Confirm the SignalRGB plugin repo licence (or confirm none). 2026-12-01: no LICENSE file, no licence in package.json.
   - [x] Confirm OpenRGB upstream licence and header variant; decide whether any OpenRGB code was copied (if yes: GPL-2.0 for the whole project; if no: MIT stays). 2026-12-01: `SPDX-License-Identifier: GPL-2.0-or-later` (AsusAuraKeyboardController.cpp); our code is C# re-implemented from byte facts, no OpenRGB code copied → MIT stays.
   - [x] Audit the code for copied GearLink or SignalRGB text. 2026-12-01: only byte values / LED ids / the 7 rainbow stops (data) and comments naming the source; no copied code found.
   - [x] Add a `docs/protocol.md` provenance column (done as a "Where each part came from" table, 2026-12-01) (USB capture / OpenRGB / SignalRGB / GearLink-JS-read) for each byte value.
   - [x] Add a `THIRD-PARTY-NOTICES.md` (OpenRGB, any libraries, fonts, icons with their licences).
2. **Trademark**
   - [ ] Trademark search for the app name (USPTO, EUIPO, GitHub, Microsoft Store). Decide name; consider a distinct brand + "for ASUS ROG Claymore II" tagline. **[check with a lawyer]**
   - [x] Use the disclaimer in README, About window and installer; no ASUS logos or ROG art. 2026-12-02: README, Settings › About, installer info page + Programs-list comment; the ASUS svg left the repo, the map draws the app's own logo (the official one only as the user's own `logo.svg`).
   - [x] Re-read the comparison table with Armoury Crate: factual, no claims ASUS does not make, no "official" wording. 2026-12-02 (v1.18): every cell is our own test, a cited source or our own app; "official" only for ASUS's own app; the joke in the memory cell became a neutral line with its source.
3. **Legal text**
   - [x] MIT `LICENSE` with the chosen copyright holder name. 2026-12-02 (v1.17): "Görkem Demir" (owner's decision).
   - [x] "As is / use at your own risk / warranty may be affected" wording in README and installer. 2026-12-01: README + About done; 2026-12-02 (v1.17): installer info page per language (no accept click, owner's decision).
   - [ ] Consumer-law check for the EU/UK. **[check with a lawyer]**
4. **Privacy and security**
   - [x] Verify in the release build: no key logging, no network, logs cleaned. Write the privacy note to match. 2026-12-01: code audit (sockets on 127.0.0.1 only, pipe = this user, Drive + updater opt-in, hook logs no keys) → `PRIVACY.md`.
   - [x] Check that "Save logs" export contains no keys or program names. 2026-12-02 (v1.18) code review of `MainWindow.LogExport.cs`: logs drop any key-like line and macro error details; the ini drops `[keys] [special] [macros] [hold]`; every `*.exe` (and app-rule names without .exe) becomes app1.exe…; notification apps → notify1…, Lock me in list → a count; user folder, user name and PC name hidden; Google client fields hidden; the Drive token, macro sets, keyboard check and key log are never read. Still worth one look at a real zip before going public (owner).
   - [ ] Security review of the hook and the 127.0.0.1 control port (key-protected, local only).
5. **Distribution**
   - [x] Compute SHA-256 for each release; publish with release notes. (`SHA256SUMS.txt` since v1.9.5)
   - [ ] Submit installers and the exe to WDSI before publishing; test on a clean Windows 11 install.
   - [ ] Decide on code signing: SignPath (free, after going public) or paid option; confirm eligibility first.
6. **Repo hygiene**
   - [ ] No personal data in commits or screenshots. 2026-12-01: current files clean (two paths in fable-review-prompt.md removed); **git history** has it in 10 places → owner decides (rewrite history before going public, or start the public repo from a fresh squashed commit) (paths, names, serials). Check `20261113_003251.jpg` and the zip files in the repo root before any public push; they are untracked now.
   - [x] Contributor guidance and a security-contact address (use a neutral address). 2026-12-01: `SECURITY.md` uses GitHub private vulnerability reporting (turn it on in the repo settings once public; no address needed). 2026-12-02 (v1.18): `CONTRIBUTING.md`, issue forms (bug / idea / translation, security link) and a pull-request checklist in `.github/` (no Actions until public).
7. **Attribution**
   - [ ] Credit OpenRGB, SignalRGB (as protocol reference), and ASUS only as "not affiliated" references. Credit SignPath if signed.

---

Sources used are linked inline. Open items to resolve before v2.0: SignalRGB licence, OpenRGB upstream header, GearLink reliance, trademark name check, Azure/SignPath eligibility for the owner's country.
