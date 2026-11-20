# Prompt for a Fable review (UI, UX, performance) — kept short to save credits

Before starting: let Opus run `ClaymoreIIControl.exe --shots <folder>` (app closed) so Fable looks at pictures
instead of running the app, and commit the current work so the review sees a clean state.

---

You are reviewing Claymore II Control (`C:\Users\gorke\Desktop\ClaymoreControl`), a lightweight Armoury Crate
replacement for one keyboard. Budget: be economical. Do NOT read whole large files; use Grep and read only the parts
you need. No builds, no tests, no edits — report only.

Context (read only these first): `CLAUDE.md` (rules + layout), `docs/DEVELOPER-MAP.md` sections on the bridge main
loop and the app shell. Principles you must respect: no admin rights, keyboard only, light on resources, private.

Look at three things, in this order, and stop each when you have the important findings:

1. **UI** — the page screenshots in `C:\Users\gorke\Desktop\ClaymoreControl\build\shots-v1.9.7` (every page and inner tab, minimum width 1300). Look for: unclear
   wording, crowded cards, inconsistent controls, things a first-time user would not understand. Name the page.
2. **UX** — the main flows a new user meets: first start, picking a lighting preset, profiles (header buttons /
   Fn + 1–6), the sleep settings (Device › Sleep and power), focus mode with M1/M2. Where is it confusing or
   too many clicks? Use the screenshots plus the relevant XAML in `app/ClaymoreIIControl/Pages/` only when needed.
3. **Performance** — the bridge's main loop and frame sending in `bridge/ClaymoreIIBridge.cs` (Grep for
   `Render(`, `SendKeys`, `Socket.Select`, `kbIdlePaused`) and the app's polling (Grep for `DispatcherTimer`,
   `STATUS`). Look for: work done every frame that could be done once, allocations per frame, busy waits, timers
   that run while hidden in the tray, anything that keeps the CPU or the keyboard radio awake for no reason.

Output: at most 15 findings in total, most important first, as a table: area (UI/UX/perf), where (page or
file:line), what is wrong, suggested fix, effort (S/M/L). Then 3 lines: the single change with the biggest win
for new users, the biggest performance win, and anything that breaks a project principle. No long explanations.
