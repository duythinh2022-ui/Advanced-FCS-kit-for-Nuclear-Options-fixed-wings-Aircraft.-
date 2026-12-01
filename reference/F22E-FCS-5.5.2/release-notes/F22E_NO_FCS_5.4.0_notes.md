# F-22E Strike Raptor FCS 5.4.0: allocator clean poses, efficiency price, coordinated stop yaw

Base: 5.3.0. Builds `claude/F22E_allocator_no_cross_axis_cancel_design_2026-11-30.md` (Tom, 30 Nov 13:04–13:31: "build it"), plus two things Tom added while it was being built (13:44 "isn't it the governor's job to pace the rate in every axis to manage sideslip", 13:47 "i dont want sideslip to be worse than 5.2.0").

**Status:** built, bench-checked, installed. **Not flown.**

**The sideslip rule is not met everywhere on the bench.** Mean sideslip is lower than 5.2.0 in the battery, the reversals, the regression set and the flight replays. It is higher in the corkscrew entries (+0.2°) and in three of the four chatter / stuck repro sets (+0.3 to +1.0°), and some single cases are worse in every set. The list is under "Against 5.2.0" below. It also costs roll rate in some manoeuvres.

**Fallbacks (Dev, `4. Gains`, all take effect at once):**
- `AllocatorCleanPoses = false` → 5.3.0 exactly (bench byte-identical on the idle pull-release roll case).
- That plus `RollGovernorTotalReserve = false` → 5.2.2, which flies as 5.2.0.
- `RollStopCoordinatedYaw = 0` → keeps the new allocator, drops the governor change (more roll, more sideslip).

## What it does

### 1. The allocator does not pick a pose another effector has to cancel (`AllocatorCleanPoses`, default on)

The allocator is the part that turns "this much roll, pitch and yaw moment" into surface and nozzle angles.

- **It sees every surface's true pitch curve, always.** Before, its tables left the flaperons' pitch out and carried the stabs' pitch as a monotone envelope (a curve forced to keep rising past the lift peak), so a roll split it counted as pitch-neutral was not. 5.2.2 did this only with `RollPitchSurfacesOnly` on and only during lateral input.
- **Pitch that one group makes and the other makes back costs it, in both directions, with no gate.** Groups: surfaces (stabs, flaperons, ailerons) and nozzles. Before, the cost was one-directional, stabs only, and gated. It is a cost and not a ban: such a pose still wins when it buys more roll or yaw than it costs, which is Tom's "unless more authority can be squeezed out".
- **The fixed rules that pushed pitch onto one effector are off while this is on:** `RollTvcBudget`, the `RollPitchPriority` pass, `TvcNeutralHold`, `RollPitchSurfacesOnly`. Where pitch on the stabs leaves roll unmet, the roll error moves it to the nozzles; where it doesn't, they share.
- **Not built:** a cancellation cost for the yaw axis (it needs new allocator code in C# and Rust). The roll-fight cost is unchanged (ungating it was worse on the bench: sideslip 4.6 → 4.9°, more stab reversals).

Native core: `pf_term` and its Gauss-Newton stage take the two-sided form when `pitchFightSign` is 0. Rebuilt for Windows (sha256 971a0875…, 727,552 bytes), embedded in the plugin DLL. No ABI change.

### 2. Efficiency price (`EfficiencyWeight`, default 0.01, 0 = off)

Among poses that track equally well, the allocator prefers the one that costs the least force along the jet's own axis. Per effector, per tick, from the same force model the tables use:
- surfaces: drag, less the lift they add, weighted by tan(AoA);
- nozzles: thrust turned away from the flight path.

This is what divides a held turn's pitch between stabs and nozzles. It replaces `TvcNeutralHold`.

The price fades as the allocator runs short on any axis and is gone at 10 deg/s² unmet, so it cannot take authority from a maximum-rate command.

Measured gain is small (5.3.0 → 5.4.0, before the governor change, not rerun after): 1 g trim at 300 km/h 5.556 → 5.561 m/s² along the flight path; full-aft hold −18.43 → −18.24 m/s² (−18.57 with the price off). A stab / nozzle split sweep could not show more than ±0.3 m/s².

### 3. The governors read the yaw a coordinated stop gets (`RollStopCoordinatedYaw`, default 1)

Found while chasing the sideslip the new allocator added. The sideslip does not build during the roll (1.5° against 1.4°). It builds at the **stop**:
- Idle pull-release roll, 16° AoA: the roll-rate cap read 32 deg/s² of yaw available.
- The stop then asked for 30–50 and got 5–17. Sideslip 9–14°.
- 5.2.0 with TVC off does the same in this case (11.2°). With TVC on, 5.2.0 was slow there (30 deg/s at the stop) because the nozzle-margin governor had cut the roll, so the gap did not show.

Cause: the yaw figure came from a probe that asks for yaw alone. A stop is a rotation about the velocity vector, roll and yaw together, and the roll surfaces doing their half take yaw the yaw-only probe counted as free.

Change, in the capacity estimator:
- The two-axis probe (roll and yaw together along the velocity vector) is now sized to the roll acceleration the law actually brakes with, where the rudders are the yaw axis. It was 800 deg/s², 1.7–8× the roll capacity, which made it read half of what real stops delivered.
- Where that probe comes back short of its own yaw ask, its figure bounds the estimator's effective yaw capacity. Everything that reads that figure gets the bound: the roll-rate cap, the pace hold and the rolling-pull trade.
- The probes also solve on the true pitch tables the main allocation uses.

No extra allocator solves.

Tried and left off (bench switches): weighting pitch ×100 in the yaw probe moved nothing; in the two-axis probe it took the TVC-off pull into a roll from 79 to 65 deg/s for 0.9° less sideslip in the idle pull-release roll.

## Against 5.2.0 (bench; 5.2.2 at defaults is byte-identical to 5.2.0)

"Allocator only" = `RollStopCoordinatedYaw = 0`.

### Battery, 16 manoeuvres × 3 CG (−5 / 0 / +5 cm), 29.2 t

| | 5.2.0 | Allocator only | 5.4.0 |
|---|---|---|---|
| TVC on: peak sideslip, mean | 5.07° | 5.21° | 3.51° |
| TVC on: cases worse than 5.2.0 | – | 8 by >1° (worst +9.4) | 4 by >0.5° (worst +1.6) |
| TVC on: roll rate, mean | 60.0 | 61.8 | 56.8 deg/s |
| TVC off: peak sideslip, mean | 5.35° | 5.05° | 3.23° |
| TVC off: cases worse than 5.2.0 | – | 5 by >1° (worst +7.5) | none by >0.5° (worst +0.2) |
| TVC off: roll rate, mean | 56.2 | 58.7 | 51.8 deg/s |
| AoA overshoot, worst (on / off) | 1.33 / 1.32° | 0.85 / 0.68° | 0.84 / 0.64° |
| Stab command reversals (on / off) | 460 / 939 | 207 / 96 | 88 / 113 |

The four TVC-on cases still worse: idle pull-release roll at 36° cap, CG 0 (1.7 → 3.4°) and CG +5 (2.2 → 2.8°); 450 km/h pull-release roll at 45° cap, CG −5 and 0 (2.5 → 3.1 / 3.2°).

By manoeuvre, mean over 3 CG (sideslip °, then roll deg/s; 5.2.0 → 5.4.0):

| Manoeuvre | TVC on | TVC off |
|---|---|---|
| Idle pull-release roll | 4.1 → 4.1; 40.0 → 44.7 | 7.4 → 3.5; 41.2 → 43.8 |
| 450 km/h pull-release roll | 2.6 → 2.7; 105.7 → 103.9 | 4.4 → 2.6; 98.1 → 90.2 |
| 1 g roll, then full aft | 3.4 → 2.2; 108.5 → 83.9 | 4.0 → 2.3; 106.5 → 80.6 |
| Roll, then full forward | 13.4 → 6.6; 56.8 → 53.2 | 9.4 → 5.5; 52.6 → 48.7 |
| Reversal at the AoA cap | 4.3 → 3.1; 50.2 → 50.2 | 3.7 → 2.9; 42.9 → 42.8 |
| Half-aft roll, idle | 4.8 → 3.8; 35.1 → 35.0 | 5.0 → 3.5; 33.1 → 33.8 |
| Slow roll, idle | 3.7 → 2.6; 33.2 → 33.0 | 5.0 → 2.6; 31.8 → 32.0 |

The roll loss is in the 1 g roll pulled to the AoA limit (−23 %) and the TVC-off 450 km/h roll (−8 %). In the first, 5.4.0 ends at 2.2° of sideslip where the governor's margin is 4°, so the new figure is too cautious there.

### Suite

| Set | Peak sideslip mean | Cases worse by >1° | Roll |
|---|---|---|---|
| Reversals (12) | 6.96 → 6.32° (max 16.2 → 11.6) | 1: full-aft roll reversal 500 km/h, 10.0 → 11.4 | new peak 126 → 135 deg/s |
| Corkscrew entries (20) | 5.63 → 5.83° (max 14.4 → 12.7) | 6, worst +3.4 (full pull, thrust 0.3, 630 km/h: 5.7 → 9.1); 5 better | mean 95.5 → 98.2 |
| Regression set (18) | 6.18 → 4.37° (max 9.9 → 8.0) | none; 11 better | peak 69.2 → 58.1, lower by >5 % in 13 |

Utilisation: 5 PASS, as 5.2.2.

### Chatter and stuck-surface repro sets

| Set | Stab reversals / stuck rows | Roll mean | Sideslip mean (max) |
|---|---|---|---|
| Chatter, TVC off (24) | 68 → 32 | 91.5 → 82.4 | 2.49 → 2.80° (7.0 → 9.0) |
| Chatter, TVC on (24) | 40 → 20 | 85.8 → 71.3 | 3.38 → 3.65° (7.6 → 7.8) |
| Stuck pose, TVC off (12) | 119 → 2 | 165.2 → 158.5 (min 38.3 → 46.7) | 2.23 → 3.24° (2.8 → 5.1) |
| Stuck pose, TVC on (12) | 0 → 0 | 157.8 → 158.1 | 2.77 → 2.68° |

Sideslip is worse than 5.2.0 in three of these four sets, and the governor change costs roll here for little sideslip (chatter TVC on, allocator only: 87.5 deg/s, 4.04°).

What removes the stuck pose is the true pitch curves, not the efficiency price (stuck rows, TVC off): 5.2.0 119; 5.3.0 with only the true curves switched on 0; 5.4.0 with the price off 2; 5.4.0 2. The monotone envelope told the allocator a stab past its lift peak still made more pitch, so it left it there.

### 10:27 flight log, 54 lateral events replayed

Each window free-runs from 0.6 s before the event, same arguments for every version. These are not the windows the 5.3.0 notes used.

- Peak sideslip, mean: 6.84° (5.2.0) → 6.11° (allocator only) → 5.60°. The game log itself: 6.71°.
- Worse than 5.2.0 by >1°: 4 events, worst +6.8° (55.8 s, 27° AoA: 11.1 → 17.9°, game 9.8°). Better by >1°: 22.
- Roll rate, mean: 36.4 → 36.2 deg/s.
- AoA max worse by >0.5° in 4 (worst +3.9°). Stab command reversals 110 → 66.

## Checks

- Native core and C# allocator: identical on all 5,688 checked solves.
- Threaded and unthreaded estimator: identical output.
- `AllocatorCleanPoses = false`: byte-identical to 5.3.0 (idle pull-release roll case).

## Not verified

- Not flown.
- The 10:13 flight and the trap replays were not run.
- The roll-pitch set and the efficiency numbers were not rerun after the governor change. Before it, against 5.3.0: nozzle travel mean 16.6 → 13.6°, max pitch-rate error 3.4 → 2.6 deg/s, peak roll 97.4 → 98.7 deg/s.
- CPU cost in game not measured. The efficiency price evaluates each surface's force over its grid every tick.
- The bench does not reproduce roll at 25–45° AoA well (`claude/F22E_bench_recal_and_yaw_reach_2026-11-27.md`).

## Telemetry

New columns at the end of the game log: `effTvc`, `effStabL`, `effStabR` (the most efficient deflection of the nozzles and each stab this tick, deg), `effW` (the price's weight; 0 = off or the allocator is short on an axis).

## Files changed

`Allocator.cs`, `native/fcs_core/src/lib.rs` (two-sided pitch-fight), `SurfaceEffector.cs` (`ForceAt`), `FcsController.cs` (`EfficiencyPrice`, clean-pose switches, estimator kick on true tables, the law's braking roll passed to the estimator), `CapacityEstimator.cs` and `EstimatorJob.cs` (probe size, coordinated bound), `Plugin.cs` (three keys), `Registry.cs`, `FcsStandalonePlugin.cs` (version).
