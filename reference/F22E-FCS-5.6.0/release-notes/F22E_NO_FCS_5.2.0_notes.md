# F-22E Strike Raptor FCS 5.2.0: yaw follows the roll plan (dev key, off by default)

Tom asked for a one-shot build of the yaw-lead fix (27 Nov, 00:51). Built, bench-tested, installed. **Not flown.**

**With default settings, 5.2.0 flies exactly like 5.1.1.** The bench replay is byte-identical. The only player-visible differences are two new CSV columns.

To try the fix, set `YawPlanPreview = true` in the Dev config (`4. Gains`). It takes effect at once, so you can A/B it in one flight. The Dev cfg already exists on your install, so BepInEx adds the key there (set to false) on first load.

## What changed (FcsController, C# only; Rust core, ABI and allocator unchanged)

**Before:** the yaw loop's coordinated command was `pS sin α` (rate) plus `pS' sin α` (feed-forward), taken from where the roll plan is now.

At a reversal the rudders sat on the old side's stop holding the old yaw until the plan itself had turned. They then spent their whole crossing making the wrong yaw or none. 23:20 log, 110.3 s:
- the rudders were at −28 / +31 as the reversal started;
- the yaw made 24 / 69 / 112 deg/s² over 0.3 s;
- sideslip reached 23.9°.

**With `YawPlanPreview`:** the yaw takes the roll plan's rate and acceleration `RudderDeadTime` ahead instead.
- `RudderDeadTime` is the time the rudders need to get from the far side back to centre, at their servo rate, filtered over 0.1 s. Unfiltered, the lead stepped as a rudder crossed centre and the stab commands chattered more.
- The plan is stepped forward with its own target, acceleration and jerk limits, and read between ticks.
- With the rudders at or past centre on the needed side, the lead is zero and nothing changes.
- The roll's own rate and acceleration are untouched, as your rule requires.

Telemetry: `yawPrevT` (the lead, s) and `yawPrevP` (the plan's rate there, deg/s), at the end of the row before the per-surface columns.

## Bench (synced bench of 27 Nov; key on vs off)

**The 23:20 slam reversal (110.05–111.6 s):**

| | Off | On |
|---|---|---|
| Pitch pinned to the log: peak sideslip | 23.5° | **15.6°** |
| Free from 110.25 s: peak sideslip | 22.8° | **13.8°** |
| Roll through zero | 110.50 s | 110.48 s |

**The other checks:**
- **Battery (3 CGs, 16 numbers per run), TVC off:** sideslip worse by more than 1° in 1 of 48, better in 4. TVC on: worse in 1, better in 9 (e.g. push36 15.2 → 10.8, prolls45 8.1 → 2.2). Roll rate within ±8 % (prolls45 TVC on −8 %).
- **Reversal suite:** pull+roll reversal at 450 km/h, sideslip **15.0 → 22.5°**. 0.5-pull reversal at 556: 7.6 → 5.5. The rest within ±1.9°; leaf and 65° full-aft reversals unchanged.
- **Regression set:** mostly better (pull-then-roll 6.2 → 4.9, roll-then-pull-rev 7.7 → 6.4). Pull-then-pushover+roll at 350: 6.4 → 7.9.
- **Damage suite:** one-fin released push-over at 560 **8.9 → 14.8°**; held push-over at 600 18.7 → 20.4. Clean push-over 560: 12.4 → 9.9.
- **Chatter repro (`prel`):** stab command reversals **68 → 90**.
- **Stuck repro (`grel`):** unchanged.
- **Trap replays:** unchanged or slightly better.
- **Your acceptance rule (79 lateral events from the 21:21–23:29 logs, replayed with the key on vs off):**
  - 15 events identical, 64 changed.
  - Sideslip better in 27, worse in 24.
  - Mean 5.54 → 5.49°; worst increase +4.1°.
  - Stab command reversals 158 → 181.

**Why it helps less than hoped:** in most reversals the rudders are already slewing at their 100 deg/s servo rate from the first tick. In the 450 km/h pull+roll reversal the rudders' path is identical with the key on and off. The lead only helps where the yaw command itself held them back, which is the start of the 23:20 case. The remaining sideslip there is the yaw's ceiling: the yaw needed about 170 deg/s² on average over 0.6 s against 120–145 available. The fix for that is the estimator's 2× over-read at the reversal start, which feeds the rate cap (see `claude/F22E_bench_recal_and_yaw_reach_2026-11-27.md`).

**The bench caveat:** roll at 25–45° AoA is not reproduced on the bench (correlation about 0 with your logs; same doc). So the bench's verdict on mid-AoA roll changes is weak, and a flight A/B is the real test.

## Files (`C:\Games\NO mods\F22E-FCS-5.2.0-release`)

- `F22E-StrikeRaptor-FCS-5.2.0.zip`: player install (DLL with the native core embedded, plus meta.json).
- `F22E-StrikeRaptor-FCS-5.2.0-Optional-Dev.zip`: dev unlock, unchanged since 5.1.0.
- `F22E_FCS_5.2.0_src.zip`, `F22E_FCS_5.2.0_src_bench_tools.zip`: the second includes the bench fixes `BenchSync` and the camber parity fix.
- `F22E_520_vs_511.diff`.
- DLL sha256 b26c3aa7a99ab82e5b1d09bb43bdb495d6ff3002601f7a602ac4df61efc25cda.

**Installed:** `BepInEx\plugins\Aryx_F22E_StrikeRaptor.FCS\Aryx_F22E_StrikeRaptor_FCS.dll` and `meta.json` 5.2.0. 5.1.1 is kept as `.dll.5.1.1.bak` / `meta.json.5.1.1.bak`. `LogOutput.log` should show `F-22E 5.2.0 yaw plan preview off`.
