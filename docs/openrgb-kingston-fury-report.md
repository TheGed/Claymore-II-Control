# Kingston Fury DDR5 low FPS: comment for OpenRGB issue #4420

Post as a **comment** on https://gitlab.com/CalcProgrammer1/OpenRGB/-/issues/4420 (open since 2024, same bug).
Not a new issue. Related: draft MR !2755 ("Kingston Fury DDR5 direct mode speedup", draft since 2026-01) and
a DDR4-only patch posted in the thread (github.com/Lokke/OpenRGB commit fbbaf68, ~1-3 fps to ~30 fps on DDR4).
Checked against the `release_1.1` source on 2026-11-12. **Posted by the user (GitLab @TheGed) on 2026-11-12.**
Watch the issue for a test build of !2755 or the DDR4 patch; check any build before installing it.

---

Same issue on **DDR5** with OpenRGB **1.1** (commit 8e16de2), and I can test on DDR5, which seems to be what's missing so far.

**Setup:** Windows 11, official MSI install running as the service, Gigabyte B650 GAMING X AX V2 (AMD PIIX4 SMBus, PawnIO), 2x Kingston Fury Beast DDR5 RGB KF560C30-16 (12 LEDs each), detected as "Kingston Fury DDR5 DRAM".

**What I measured** with a small SDK client that lights one LED at a time across the 24 LEDs (full `UpdateLEDs` each step):
- 3 and 8 steps/s: every LED lights in order (so mapping and order are fine).
- 14-15 steps/s and above: LEDs update in groups, sometimes out of order.
- Effects plugin (Swap, Gradient Wave) on the RAM: clearly stepped, while USB devices in the same effect are smooth. SignalRGB is smooth on the same hardware.

**Cause in `release_1.1`** (`Controllers/KingstonFuryDRAMController/`), matching what was said above:
- `FURY_DELAY` = 10 ms (`KingstonFuryDRAMController.h:24`).
- It is slept in `SendBegin` (cpp:224), `SendApply` (cpp:235), and in `SetRegister` after every changed register (cpp:267, 286).
- `SetLEDColors` calls `SetRegister` 3 times per LED index (R, B, G), so the cost grows with the number of changed LEDs: one moving LED ≈ 6 changed registers ≈ 80 ms (~12 fps best case); all 12 LED indices changing (any gradient/wave) ≈ 36 × 10 ms + begin/apply ≈ 380 ms, **~2.6 fps**.
- `CachedWrite` already skips unchanged bytes, so the time goes into the sleeps, not the SMBus writes.
- `DeviceUpdateSingleLED` and `DeviceUpdateZoneLEDs` both call the full `DeviceUpdateLEDs`.

For comparison, SignalRGB's public Kingston plugin (`Kingston Hyper Fury Ram.js`) does BEGIN (0x08 = 0x53) + 3 ms, writes only the changed colour bytes with no delay between them (3 ms pauses only when retrying a failed write), then END (0x08 = 0x44) + 3 ms, i.e. a fixed small delay per frame instead of 10 ms per register.

I'm happy to test !2755 or the patch above on DDR5 (2 sticks, AMD) and post logs with the PERIOD/Hz lines. If there's a current Windows pipeline build of either, a link would help.
