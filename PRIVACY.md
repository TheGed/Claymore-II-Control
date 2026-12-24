# Privacy

Claymore II Control runs on your PC only. It has no account and no analytics, and nothing is sent anywhere unless
you turn on one of the two optional online features below.

## Key presses

The background helper (`ClaymoreIIBridge.exe`, it runs in your Windows account without admin rights) has a Windows
low-level keyboard hook. It uses key presses only, and only in memory, for:

- **macros and key changes**: to spot the keys you gave a job and run that job;
- **lighting**: ripples, the typing heatmap and Fn + number profile switching;
- **Keyboard check** and **Learn keys** windows: they show what the keyboard reports while they are open.

Key presses are **never written to a file, never logged and never sent**. The typing heatmap's counts stay in memory
and are gone when the effect is turned off. The keyboard's own key reports (the numpad keys and the wheel) are read
the same way and never logged.

## What else the app reads on this PC

| What | Why | Stored |
|---|---|---|
| Name of the program in front (`notepad.exe`) | App rules: a profile or key set while that program is in front; Lock me in | No (only the rules you wrote) |
| Which app sent a Windows notification (not its text) | Notification light, only when you turn it on (Windows asks you for access) | Yes: the names of the apps that sent one, so you can give each its own look (`app.json`, and in your backups) |
| Input language of the program in front | Typing language light, only when it is on | No |
| Windows' output level meter (never a microphone) | Sound meter effect, only while it runs | No |
| The sound your PC plays (what goes to the speakers, never a microphone), a fraction of a second at a time, only in memory | Music: equalizer bars and Music: bass pulse effects, only while one runs | No |
| Whether the default microphone is muted | Mic mute light, only when a key is picked | No |
| Keyboard battery %, voltage, connection, how bright the lights were and how many lighting updates were sent (some effects send more while you type, but it never says which keys) | Battery page and history | `battery-history.csv` (one reading a minute, kept 90 days, can be turned off) and `battery-events.csv` (when the PC or the background helper started, stopped, slept or woke, for the chart's gaps; kept 90 days, off together with the history) |
| The clipboard's text | Only when a text macro with `{clipboard}` runs (at most 5,000 characters, typed out, never logged), and when you open "Paste a preset code" | No |
| List of running programs | Apps › Running now and Lock me in, only while you look at them | No (only the rules you wrote) |
| Focus sessions (start, length, done or skipped) | Focus page and its statistics | `focus-log.csv` |
| OpenRGB's sign-in task and profile names | Settings › OpenRGB, to offer the profile OpenRGB starts with | No |

Settings, profiles, presets and key sets are plain text files in `%LOCALAPPDATA%\ClaymoreIIControl`.
A macro you write with `text:` is stored there as you typed it.

## Connections

- **Local only (127.0.0.1, never reachable from other PCs):** the app talks to its background helper over a named pipe that only
  your Windows account can open; OpenRGB sync uses E1.31 on 127.0.0.1:5568 and OpenRGB's SDK on 127.0.0.1:6742.
- **Google Drive backup (off until you connect it):** a zip of your settings goes to one folder the app creates in
  your Google Drive. It is the same zip as a backup to a file: your `text:` macros as you typed them, and the names of
  apps that sent a notification. Don't keep passwords in text macros. The app asks only for access to the files it made itself (`drive.file`); your sign-in token is
  kept encrypted for your Windows account on this PC.
- **Update check (off until you turn it on):** asks GitHub for the latest release. Nothing installs without your
  click; a download is checked against the release's `SHA256SUMS.txt`.

## Logs and bug reports

The background helper and the app keep short logs of errors and connection changes (no key presses). **Settings › More › Save logs
for a bug report…** makes a zip you can look at before sharing; it leaves out key presses, macros and typed text and
hides program names.

## Removing it

Uninstalling removes the program and asks whether to delete your settings folder
`%LOCALAPPDATA%\ClaymoreIIControl` too (default: keep it, so a reinstall keeps your setup). Disconnect Google Drive in the app first if you used it, or remove the app's
access at <https://myaccount.google.com/permissions>.
