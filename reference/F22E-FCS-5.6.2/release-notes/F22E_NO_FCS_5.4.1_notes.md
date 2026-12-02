# F-22E Strike Raptor FCS 5.4.1: the capacity number fixed, the 5.4.0 key removed

Base: 5.4.0. Tom, 30 Nov 14:18–14:24: "no i dont want new logic. The capacity governor should've cover that." / "the rule for the governor is at low to mid aoa, the jet will either limit roll or yaw command when one of them cannot catch up. At very high aoa, it is pitch, but the pitch has a 23deg/s floor" / "Fix the governor then, no on top fixes".

**Status:** built, bench-checked, installed. **Not flown.**

**Still true from 5.4.0:** the "sideslip not worse than 5.2.0" rule is not met everywhere on the bench, and roll rate is lower in some manoeuvres. Lists below.

**Fallback:** `AllocatorCleanPoses = false` (Dev, `4. Gains`) gives 5.3.0 exactly (bench byte-identical, idle pull-release roll case). That plus `RollGovernorTotalReserve = false` gives 5.2.2, which flies as 5.2.0.

## What was wrong

The governor's rule was already in the code and it did act. In the idle pull-release roll (13–16° AoA at the stop) the pace gate was on through the whole stop. What it paced the roll by was wrong:

- It let the roll brake at up to 139 deg/s². That is the estimator's yaw capacity figure over sin(AoA): 31 ÷ sin 13° ≈ 138.
- The yaw the jet delivered there was 5–17 deg/s², which supports about 22–75 deg/s² of roll braking. Sideslip 8.6°.
- The figure came from a probe that asks for yaw alone. In a stop the roll surfaces are braking the roll and take part of that yaw.
- 5.2.0 has the same number. It did not show with TVC on because the old allocator delivered only 37–67 of the 104–156 deg/s² of roll braking asked. With TVC off 5.2.0 reaches 11.2° in the same case.

## What 5.4.1 changes

Removed from 5.4.0: the `RollStopCoordinatedYaw` key, its 0–1 blend, its shortfall weight, and the unused pitch-keep switches.

Governor code: untouched. Only the number it reads changes, inside the capacity estimator, with `AllocatorCleanPoses` on:

1. **The yaw capacity figure is the two-axis probe's at every AoA.** That probe asks for roll and yaw together about the velocity vector, which is what a stop or reversal is. The estimator already used it past the rudders' fade (50–60° AoA); below that it used the yaw-only probe.
2. **The two-axis probe asks for the roll acceleration the law actually brakes with**, where the rudders are the yaw axis. It asked 800 deg/s² before, 1.7–8× the roll capacity there, which is why it could not be used at low AoA: the roll surfaces went to their stops in the probe and it read about half the yaw a real stop delivered.
3. **The probes solve on the true pitch tables** the main allocation uses (as 5.4.0).

No extra allocator solves. No Rust or ABI change from 5.4.0 (core sha256 971a0875…).

Everything else is 5.4.0: the clean-pose allocator and the efficiency price (`claude/F22E_NO_FCS_5.4.0_notes.md`).

Not touched: the very-high-AoA pitch pacing and its floor. Not checked in code this session.

## Against 5.2.0 (bench; 5.2.2 at defaults is byte-identical to 5.2.0)

### Battery, 16 manoeuvres × 3 CG (−5 / 0 / +5 cm), 29.2 t

| | 5.2.0 | 5.4.0 | 5.4.1 |
|---|---|---|---|
| TVC on: peak sideslip, mean | 5.07° | 3.51° | 3.36° |
| TVC on: cases worse than 5.2.0 by >0.5° | – | 4 (worst +1.6) | 5 (worst +1.6) |
| TVC on: roll rate, mean | 60.0 | 56.8 | 55.9 deg/s |
| TVC off: peak sideslip, mean | 5.35° | 3.23° | 3.11° |
| TVC off: cases worse by >0.5° | – | none | none (worst +0.2) |
| TVC off: roll rate, mean | 56.2 | 51.8 | 51.0 deg/s |
| Largest sideslip in the battery | 17.2° | 8.7° | 7.6° |
| AoA overshoot, worst (on / off) | 1.33 / 1.32° | 0.84 / 0.64° | 0.85 / 0.64° |
| Stab command reversals (on / off) | 460 / 939 | 88 / 113 | 68 / 117 |

The five TVC-on cases still worse: 450 km/h pull-release roll at 45° cap, all three CGs (2.5 → 3.0–3.2°); idle pull-release roll at 36° cap, CG 0 (1.7 → 3.3°) and CG +5 (2.2 → 2.8°).

By manoeuvre, mean over 3 CG (sideslip °, then roll deg/s; 5.2.0 → 5.4.1):

| Manoeuvre | TVC on | TVC off |
|---|---|---|
| Idle pull-release roll | 4.1 → 4.0; 40.0 → 44.7 | 7.4 → 3.6; 41.2 → 43.8 |
| 450 km/h pull-release roll | 2.6 → 2.7; 105.7 → 102.6 | 4.4 → 2.6; 98.1 → 90.0 |
| 1 g roll, then full aft | 3.4 → 1.9; 108.5 → 79.2 | 4.0 → 1.8; 106.5 → 74.5 |
| Roll, then full forward | 13.4 → 6.2; 56.8 → 53.0 | 9.4 → 5.4; 52.6 → 48.5 |
| Reversal at the AoA cap | 4.3 → 3.1; 50.2 → 50.1 | 3.7 → 2.9; 42.9 → 42.7 |
| Half-aft roll, idle | 4.8 → 3.4; 35.1 → 34.7 | 5.0 → 3.3; 33.1 → 33.6 |
| Slow roll, idle | 3.7 → 2.5; 33.2 → 32.8 | 5.0 → 2.4; 31.8 → 31.9 |

**The roll cost is the 1 g roll pulled to the AoA limit: −27 % (TVC on), −30 % (off).** It ends at 1.8–1.9° of sideslip against a 4° margin, so the two-axis figure reads too low there. That case is a little slower than 5.4.0 (83.9 / 80.6), whose shortfall weight softened it.

### Suite

| Set | Peak sideslip mean | Cases worse by >1° | Roll |
|---|---|---|---|
| Reversals (12) | 6.96 → 6.27° (max 16.2 → 11.2) | 2: half-pull roll reversal 400 km/h 2.9 → 5.5; full-aft roll reversal 500 km/h 10.0 → 11.1 | new peak 126 → 133 deg/s |
| Corkscrew entries (20) | 5.63 → 4.80° (max 14.4 → 9.8) | 1: full pull, thrust 0.15, 630 km/h, 4.7 → 7.4; 6 better | mean 95.5 → 89.3, lower by >5 % in 8 |
| Regression set (18) | 6.18 → 4.22° (max 9.9 → 7.8) | none; 12 better | peak 69.2 → 57.1, lower by >5 % in 14 |

Utilisation: 5 PASS, as 5.2.2. Corkscrew entries were +0.2° in 5.4.0 with 6 cases worse; they are now −0.8° with 1.

### Chatter and stuck-surface repro sets (5.2.0 → 5.4.1)

| Set | Stab reversals / stuck rows | Roll mean | Sideslip mean (max) |
|---|---|---|---|
| Chatter, TVC off (24) | 68 → 33 | 91.5 → 82.3 | 2.49 → 2.80° (7.0 → 9.0) |
| Chatter, TVC on (24) | 40 → 19 | 85.8 → 70.8 | 3.38 → 3.65° (7.6 → 7.5) |
| Stuck pose, TVC off (12) | 119 → 2 | 165.2 → 154.0 | 2.23 → 3.24° (2.8 → 5.1) |
| Stuck pose, TVC on (12) | 0 → 0 | 157.8 → 152.3 | 2.77 → 2.72° |

Sideslip is still above 5.2.0 in the first three, and roll is 4–17 % lower. These are 470–540 km/h pull-and-roll cases.

### 10:27 flight log, 54 lateral events replayed

Each window free-runs from 0.6 s before the event, same arguments for both versions.

- Peak sideslip, mean: 6.84 → 5.61°. The game log itself: 6.71°.
- Worse than 5.2.0 by >1°: 4 events (31.6 s 2.4 → 5.8°; 55.8 s 11.1 → 17.9°, game 9.8°; 146.4 s 6.2 → 7.6°; 158.4 s 1.1 → 3.0°). Better by >1°: 22.
- Roll rate, mean: 36.4 → 35.9 deg/s.
- AoA max worse by >0.5° in 6 (worst +3.9°).

## Checks

- Native core and C# allocator: identical on all 5,687 checked solves.
- Threaded and unthreaded estimator: identical output.
- `AllocatorCleanPoses = false`: byte-identical to 5.3.0 (idle pull-release roll case).
- The source zip rebuilds the shipped DLL bit for bit.

## Not verified

- Not flown.
- The 10:13 flight and the trap replays were not run.
- The roll-pitch set and the efficiency numbers were not rerun (see the 5.4.0 notes).
- CPU cost in game not measured.
- The bench does not reproduce roll at 25–45° AoA well (`claude/F22E_bench_recal_and_yaw_reach_2026-11-27.md`).

## Open

- The two-axis figure reads too low in the 1 g roll pulled to the AoA limit (roll −27 to −30 % for sideslip well inside the margin).
- Sideslip above 5.2.0 in the chatter / stuck repro sets and the single cases listed.
- No yaw-axis cancellation cost in the allocator; the roll-fight cost is unchanged.

## Files changed from 5.4.0

`CapacityEstimator.cs` (the figure, the probe size; the blend, weight and switches removed), `FcsController.cs` (switches removed), `Plugin.cs` (key removed), `Registry.cs`, `FcsStandalonePlugin.cs` (version).
