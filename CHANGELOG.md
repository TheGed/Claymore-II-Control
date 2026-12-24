# Changes

What changed in each version of Claymore II Control, newest first. Downloads: [Releases](https://github.com/TheGed/Claymore-II-Control/releases).

- **2.0.7:** **Brightness on the dongle** - A new switch and slider under Brightness on Lighting > Effects dim the keyboard while it runs on the dongle, in every profile, to save battery. On the cable it returns to normal brightness. Off by default. **Battery history** - Each minute now also records how many lighting updates were sent to the keyboard, to help find what uses the battery.
- **2.0.6:** A full code review with about 50 fixes. **Settings** - A settings file that another program is holding is never overwritten, and changes stay with the profile they were made in. **Keys and macros** - Keys no longer stay pressed when the profile changes while you hold them, and stuck-key release is more reliable. Key jobs stored on the keyboard are remembered per profile; in other profiles the app does the job. **Sleep and battery** - Nothing is sent after the lights go dark for PC sleep, and stored lighting comes back after waking on the dongle. The low-battery reminder works again after charging away from the PC. **OpenRGB** - Turning sync off brings back the solid colour or stored lighting you had. **Apps and presets** - Renaming a preset updates app rules, and Edit opens the right preset. **Portable** - Update opens the download page instead of running the Setup. **Google Drive** - Daily backup starts right after connecting and skips unchanged settings. **Privacy** - The local log no longer names the program of an app rule.
- **2.0.5:** **Stuck keys** - If the dongle loses a key release, the app now lets go of that key when the keyboard reports that no keys are pressed. This is on by default; change it in Settings > General > Typing. Keys sent by macros now carry the same key codes as a real keyboard. **Macros** - Left and right Ctrl, Shift, Alt and Win are now separate in the key list and when recording. Existing macros keep working and use the left key. **Battery** - The low-battery reminder appears at 20% and again at 5%, instead of four times.
- **2.0.4:** **Battery** - Battery history keeps the keyboard’s voltage readings up to 6 V, including the ~4.87 V it reports after a full charge. Removed the high-voltage warning, its switch, and the amber tray badge. The low-battery alert uses the keyboard’s own percentage, and battery learning keeps more readings. **Keys and macros** - Fixed stuck held actions, media key order, and Ctrl release in wheel zoom. Looping macros stop when you start recording. **Lighting and Focus** - Fixed issues when the Windows clock changes and added 24-bit audio support for music effects. **Backups** - Restores preserve this PC’s Drive and debug settings, skip Focus sounds on network shares, and enforce a total size limit. **Privacy** - Bug reports hide dongle pairing data, and the privacy policy explains how music effects read audio. **Other fixes** - Fixed small memory and handle leaks, page loading errors, and untranslated text in all 12 languages.
- **2.0.3:** **Battery alert** - Esc stops pulsing red when charging begins and checks the battery every five seconds while it pulses. **About** - Settings > About tells the story behind the app in all 12 languages. **Fixes** - Improved M-key combos, Pause, backup and Undo, Onboard Sync, and reconnecting. The tray menu follows profile changes made on the keyboard. When Windows starts, the tray icon waits for your chosen start delay before starting the keyboard helper. The sound meter and EQ release audio when idle. Logs omit key names, and Keyboard Check saves only which keys responded.
- **2.0.2:** **Tray memory** - the app gives memory back when you close the settings window to the tray. **Device > Battery** - the **Answers** line now wraps inside the card.
- **2.0.1:** **M key combos** - pressing two neighbouring M keys together (M1 + M2, M2 + M3, M3 + M4) can run its
  own macro, key assignment or focus job; a key that is part of a combo still does its own job when pressed alone. The
  old fixed "two M keys = focus mode" is now an M1 + M2 combo you can change or clear. **Focus**: an on/off switch on
  the Timer card (the ⋯ menu is gone), the card is faded while focus mode is off, picking a phase shows its time at
  once, and the first switch-on no longer freezes the window; with Focus on, M1 = start / pause, M2 = skip and M1 + M2 =
  focus mode by default. **Other keyboards**: typing on another keyboard (for example a laptop's own) no longer makes
  key ripples or Type heat on the Claymore; macros still work on every keyboard (Settings › General › Other Keyboards).
  **Laptops**: windows shorter than 1000 px (for example 150 % scaling) get tighter spacing, text stays the same size.
  **Home**: tips and "Why is my keyboard dark?" sit at the top; Current Preset shows up to 8 colour dots and a "+n".
  **Smaller downloads**: the Setup is about 7 MB; if your PC doesn't have Microsoft .NET 10 Desktop Runtime yet, it
  downloads it from Microsoft and Windows asks for permission once. Setup installs for your Windows user only (the "for
  all users" choice is gone). Two portable ZIPs: **Portable** (carries .NET, runs on any PC) and **Portable-Small**
  (about 8 MB, needs .NET 10). SHA256SUMS.txt now works with `sha256sum -c` on Linux.
- **2.0.0:** **going public.** The **panic key** is now **Pause held for 3 seconds** (it was both Ctrl + Esc): it
  turns macros and key assignments off, the same hold turns them on again, and a small pop-up says which; Home has a
  "Stuck key?" tip and the **Macros and key assignments** switch has its own row at the top of Macros & Wheel › Keys.
  An app rule that picks the profile already in use no longer shows the profile pop-up. The sidebar shows the full
  version (v2.0.0); new README pictures. For contributors: the UI test, the fit check and the README pictures run on a
  second Windows desktop, so they never take your screen, mouse or keyboard.
- **1.25:** **clearer words everywhere** - every page's text was reviewed (plain words, one term for one thing:
  "Macros and key assignments", "Time left", "background service", "Retry connection"…) and all 12 languages follow;
  a [translation glossary](app/ClaymoreIIControl/Lang/glossary.md) and a blank file for new languages make fixes and
  new languages easier (CONTRIBUTING.md › Translations, "New language" issue form). The **sidebar card** has three
  parts (connection → Device, battery → Battery, today's use → Statistics) and says when the keyboard is asleep, off or
  out of range instead of showing an old battery line; the **Good / Fair / Weak** wireless rating is the same on Home,
  the sidebar and Device. **Home**: the status strip is spread evenly, **Current Preset** shows every colour the preset
  uses, card titles no longer sit under the edit grip. New lighting mode **Stored lighting** (the keyboard shows its
  own stored profile), **Retry connection** next to Dongle pairing (works with the dongle alone), a "numpad isn't
  attached" note where the numpad's keys and wheel are set. **OpenRGB**: the Start button no longer breaks OpenRGB (it
  starts OpenRGB with its window, never a second copy, and shows while it runs with which profile it started). Fixed:
  M1 + M2 now really ends focus mode (the M keys also react faster), no false "Keyboard charged" when the cable goes in,
  the cable takes over within about a second, the E1.31 port is only open while OpenRGB sync is on, the dongle shows as
  unplugged when it is. Releases are now built on GitHub. Notes: [what we found out about the Claymore II](CLAYMORE-II-FINDINGS.md)
  (on the cable the keyboard needs Windows' "Allow this device to wake the computer"; the dongle doesn't).
- **1.24.2:** Device › Overview › **Dongle pairing…** first checks whether the keyboard and the dongle still hold the
  same pairing data and re-pairs only when they don't (when they match, the link was only stuck: unplug the cable,
  replug the dongle, press a key). Keyboard check has a **wheel speed** measurement; it showed the keyboard's own volume
  wheel doesn't speed up, so the wheel's **scroll and screen-brightness modes now move like the volume** - one step per
  wheel step (brightness 2 % a step instead of 10-30 %). Macros: Remove goes back to the default and says what it did,
  action chips centred. Travel mode says why the keyboard didn't take a key; keys stored on the keyboard are now
  checked: they work with the app closed and stay in their profile. Logo / light-bar outlines on every keyboard style,
  new About text, porting guide (PORTING.md).
- **1.24.1:** **Google Drive backup works again** (1.24 was built without the app's Google sign-in, so Drive said "Not
  set up in this copy of the app"); every write to the keyboard now has a 1-second limit, so a sleeping keyboard can
  no longer stall the background helper (the app said "Helper not responding" for up to half a minute after a
  restart); the release build stops if the Google sign-in file is missing.
- **1.24:** **a cleaner look everywhere** - one set of text sizes, calmer cards with one lead card per page, new
  switches, segmented choices and tab strips (Settings › Appearance: Baseline / Separate / Joined), two new themes
  (**Paper**, light, and **Mono**) and theme tiles with a small preview; the **version** always shows at the bottom of
  the page list; the status card at the bottom left is one button (connection, battery %, a bar, state and time left);
  **Home** has a fixed board: the strip and the keyboard map stay, cards are moved with a grip or the arrow keys and
  have a ⋯ menu (earlier / later, width, hide), and a card is only added where it fits; the **battery charts** and
  **Statistics** are redrawn (shared time axis, clear gaps, a detail row, keyboard arrows on Statistics) and zooming
  into a time without readings no longer empties the chart; Apps & Games is a list + editor; Focus has one phase picker
  and End timer; Lighting › Overview lists the layers as buttons and has an "Inspect a key" box; the keyboard map can be
  used from the keyboard (Tab, arrows, Enter) and is one size on every Lighting / Macros tab; the logo and the light
  bars have clear outlines; the ISO Enter key is drawn in one piece; the app no longer says "not answering" for good
  after one slow reply from the background helper; no focus frame around the page after Alt+Tab; a new README.
- **1.23:** **new keyboard map styles** - 3D is clearer (the light shows as a lip at the base of each key, lock keys get a small lamp, a picked key gets corner marks) and four new styles replace the old ones: **Switchyard**, **Porcelain**, **Key Atlas** and **Signal Mosaic** (Settings › Appearance); Statistics show each part's own time when you point at it; Macros › Keys lists changed keys without cutting them off; "Helper not running" no longer shows while the helper is still starting; the low battery level shows its number; Reset zoom moved next to the time range buttons; the battery history is read only once and then just its new lines (lighter on long histories);
  labels and drop-downs that were cut off in German, Spanish, French, Italian, Polish, Portuguese, Russian and Chinese
  fit now; cards no longer end in a big empty space (columns are balanced); Home's two status cards are one shorter card where every item opens its page; on Macros › Keys, Remove only shows when the key has something to remove and a ✕ next to the key list unpicks the key; the battery charts zoom in on what was used and show the times without readings as coloured flat lines (keyboard asleep, PC asleep, PC off, app closed); a **Statistics** tab (Device) and Home card: how long the keyboard was on, cable or dongle, charges, PC and sleep (no typing data), with a short Summary on the Battery tab; the voltage chart zooms with the mouse wheel; code signing is no longer planned.
- **1.22:** **Travel mode** writes each profile's lighting and the simple key jobs into the keyboard for PCs
  without the app; a **PC load bar** on 1–0 or F1–F12; a warning **the evening before the battery runs out**; sharper,
  even text everywhere (the two strokes of "II" are the same now); bigger, centred labels on the keyboard map (numpad
  numbers in the middle, their second job below, a larger wheel label); long battery times as "6 d 23 h"; labels that
  were cut off in Turkish fixed; new screenshots.
- **1.21:** the background helper's own notes (panic keys, wheel hints) in your language; a typed text can start or
  end with a space (`{space}`, added for you); a keyboard connection that finishes too late no longer leaves the lights
  half set up; `[debug] read_only` for trying the code on another keyboard; with "When the PC sleeps" on, the keys also go dark
  when the screen has been off for a minute (for laptops that never report sleep); every preset shows at once on the
  first-run window; a shorter README with a glossary, the
  full history in `CHANGELOG.md` and the details in `docs/reference.md`.
- **1.20:** fixes from a full review after going public: restoring a backup lists every key that opens a program,
  types text, plays recorded steps or presses a key combination (all unticked); a remapped key never stays held down
  (settings change, sleep, pause); the background helper restarts its work after an error and puts its key hook back
  after sleep (not yet tested on the keyboard); updates download without GitHub tools and show how far they are;
  "Connecting…" instead of "not running" while the app starts; "macro set" is now **key set**; the bridge is called
  the **background helper**; privacy pages list everything that is stored.
- **1.19:** the project is public, with a home page and privacy policy; Google Drive backup can be connected by any
  Google account (no longer only invited testers); on Macros › Keys a key you picked lets go when you change tab or
  page; every dialog has the same card look in light and dark themes; the numpad wheel's Screen brightness also works
  on a laptop's own screen (not yet tested); shorter texts where some languages wrapped; a guide for adapting the app
  to other ASUS keyboards.
- **1.18.1:** clicking the logo on the map opens the left / right / both chooser again (with Follow lighting), and the
  C and the II paint and erase like keys; the II is as thick as the C everywhere (map, app icon, installer); the
  **Static colour** picker sits right in its card; the tray icon is drawn for the tray's size, with a battery bar
  under the logo instead of the ring; Lighting and Macros show the map at the same size; sharper text in the window.
- **1.18:** a review of the 1.17 parts: the keyboard-logo titles and tooltips read right in every language (they were
  put together from pieces), a logo file of your own is read more carefully (both files up to 1 MB, a big PNG is
  never unpacked at full size), the version and "unofficial" line show on Settings › About before the background
  service answers, a link to the third-party notices; README, contributing guide and issue forms brought up to date.
- **1.17:** texts keep their size in a big window and a wide window shows three or four card columns instead;
  Settings › About; the map draws the app's own "C II" logo; new
  app icon; the installer shows a short "unofficial, as is" page on a fresh install.
- **1.16:** fixes: Home card texts, the map remembers the numpad side, no stuck lights after a wake, a bigger map,
  tidier card columns and the Lighting tab names.
- **1.15:** a new keyboard map: real keycap shapes and legends, five keyboard styles, brush and M badges.
- **1.14:** a simpler Home with **At a Glance**: connected or not, battery, and which profile and lighting are on.
- **1.13:** **New game preset…** and presets as a short code to share (Lighting › Presets › Manage…).
- **1.12:** a **typing-language light** (a key or the logo shows the keyboard language you type in, Lighting › Extra
  Lights) and **tap / hold keys** (a different job when a key is held, Macros & wheel › When held).
- **1.11:** twelve languages.
- **1.10:** the app and its background helper talk over a private Windows pipe that only your account can open.

### 1.9.11: what we learned from Armoury Crate

Everything we learned from watching Armoury Crate drive the keyboard is now in the app:

- **Wireless like Armoury:** the app listens for the dongle's own "keyboard linked / gone" message, sends nothing
  while the keyboard sleeps and after a wake it draws again within a second but waits a few seconds before it asks the keyboard anything. Waking the keyboard is
  quicker and quieter on the 2.4 GHz link.
- **Re-pair dongle…** (Device › Overview): pairs the keyboard with its dongle again when the wireless link is lost
  for good, with the cable and the dongle both plugged in. Armoury Crate can't do this; ASUS ships a separate
  Pairing Tool for it. Tested on our keyboard: we broke the pairing on purpose (no typing over the dongle), and
  **Re-pair dongle…** brought it back in about 3 seconds.
- **Store on the keyboard** (Macros & wheel): a remap to one key, a mouse button, a media key, "off" or a short key
  combination can be written into the keyboard itself, so it works without the app and on other PCs. Software stays
  the default.
- **Mouse button** as a key job: left, right, middle, back or forward.
- **Block Alt + Tab / Alt + F4** per profile, for games.
- **Low-battery alert:** the keyboard's own light warning at 25 % or 50 % (or never), on Device › Overview.
- **Armoury `.rog` files:** import a profile exported from Armoury Crate (lighting, battery bars, power, Alt + Tab
  block) or export one for it (Profiles).
- **Battery:** the level shown everywhere is now the keyboard's own; the app's estimate from your usage is on
  Device › Battery.
- **The app keeps running:** if the background helper runs, the tray icon comes back by itself (unless you chose
  **Exit** in the tray menu).
