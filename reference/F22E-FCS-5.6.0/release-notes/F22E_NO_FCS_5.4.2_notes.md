# F-22E Strike Raptor FCS 5.4.2: roll back, the roll governor works with whatever effectors the jet has

Base: 5.4.1. Tom, 30 Nov 14:36: "why roll is worse and sideslip is worse. Also i want zero chatter. Go fix those until u got it right. I dont want any on top fixes." 14:40: "i want it to work on regardless of tvc on or off, so the governor must use accordingly what effectors it has".

**Status:** built, bench-checked, installed. **Not flown.**

**Not right yet.** Roll rate is back to 5.2.0's and the governor now works the same with TVC on or off. Still open: sideslip above 5.2.0 in the corkscrew entries and some single cases, and chatter is lower but not zero. Lists and causes below.

**Fallback:** `AllocatorCleanPoses = false` (Dev, `4. Gains`) gives 5.3.0 exactly (bench byte-identical, idle pull-release roll, TVC on and off). That plus `RollGovernorTotalReserve = false` gives 5.2.2, which flies as 5.2.0.

## Why roll was worse in 5.4.0 / 5.4.1

My change to the capacity estimator's yaw figure. Traced on a 470 km/h push-release roll (TVC off):

- The two-axis figure read 12–20 deg/s² where the yaw-only probe read 98–197. The roll-rate cap at roll entry dropped from 153 to 38–61 deg/s.
- The real stop needed about 12 deg/s² of yaw and got it; 5.2.0 flies that roll at 179 deg/s with 1.9° of sideslip.
- The figure is not a capacity. Its yaw ask is the braking roll × tan(AoA), which goes to zero with AoA, and at full roll authority the roll surfaces' own yaw cancels the rudders'.

**5.4.2 removes it.** `CapacityEstimator.cs` and `EstimatorJob.cs` are 5.3.0's again. One thing stays: the estimator's probes solve on the true pitch tables the main allocation uses.

Correction to the 5.4.1 notes: "it let the roll brake at 139 deg/s² = yaw figure ÷ sin(AoA)" was a number match, not read from the code. That branch only applies where the rudders are not the yaw axis.

## Why sideslip was worse with the new allocator (idle pull-release roll)

Two causes, both found by switching parts off:

1. **The roll governor was fooled.** It read the nozzles' travel as its pitch reserve, as a share of the nozzles' authority. At idle thrust that authority is next to nothing, and the efficiency price parks the nozzles off their stop (nozzle travel in the roll 37° against 20°). So it stopped cutting: 54.9 deg/s at the stop against 5.2.0's 29.6, sideslip 8.6° against 1.7°.
2. **With TVC off the governor never ran at all** (5.2.0 too): 11.2° at that stop in 5.2.0.

## What 5.4.2 changes in the governor

With `AllocatorCleanPoses` on, the roll governor's pitch reserve is:

- what every effector the jet has can still add nose-down (nose-up at negative AoA) while keeping the roll and yaw: the nozzles' margin where there are nozzles, plus the surfaces' from the estimator's pitch probe (5.3.0);
- as a share of half the jet's whole pitch range, not of the nozzles' authority.

Same thresholds as before (`RollPitchReserve`). It runs with TVC off and at idle thrust. `LowCapLatFix` is not applied in this form (it scaled the reserve by the nozzles' share).

No key added. No Rust or ABI change from 5.4.0.

## Against 5.2.0 (bench; 5.2.2 at defaults is byte-identical to 5.2.0)

### Battery, 16 manoeuvres × 3 CG, 29.2 t

| | 5.2.0 | 5.4.1 | 5.4.2 |
|---|---|---|---|
| TVC on: peak sideslip, mean | 5.07° | 3.36° | 4.22° |
| TVC on: cases worse than 5.2.0 by >0.5° | – | 5 (worst +1.6) | 8 (worst +2.1) |
| TVC on: roll rate, mean | 60.0 | 55.9 | 59.9 deg/s |
| TVC off: peak sideslip, mean | 5.35° | 3.11° | 4.14° |
| TVC off: cases worse by >0.5° | – | none | 2 (worst +0.9) |
| TVC off: roll rate, mean | 56.2 | 51.0 | 54.6 deg/s |
| Largest sideslip in the battery | 17.2° | 7.6° | 12.1° |
| AoA overshoot, worst (on / off) | 1.33 / 1.32° | 0.85 / 0.64° | 0.84 / 0.67° |
| Stab command reversals (on / off) | 460 / 939 | 68 / 117 | 187 / 110 |

By manoeuvre, mean over 3 CG (sideslip °, then roll deg/s; 5.2.0 → 5.4.2):

| Manoeuvre | TVC on | TVC off |
|---|---|---|
| Idle pull-release roll | 4.1 → 4.8; 40.0 → 39.5 | 7.4 → 6.9; 41.2 → 41.7 |
| 450 km/h pull-release roll | 2.6 → 2.7; 105.7 → 103.4 | 4.4 → 2.2; 98.1 → 81.8 |
| 1 g roll, then full aft | 3.4 → 3.5; 108.5 → 108.9 | 4.0 → 3.9; 106.5 → 106.3 |
| Roll, then full forward | 13.4 → 8.8; 56.8 → 56.8 | 9.4 → 5.6; 52.6 → 51.2 |
| Reversal at the AoA cap | 4.3 → 3.3; 50.2 → 51.2 | 3.7 → 3.1; 42.9 → 43.8 |
| Half-aft roll, idle | 4.8 → 4.5; 35.1 → 34.8 | 5.0 → 4.9; 33.1 → 35.4 |
| Slow roll, idle | 3.7 → 2.8; 33.2 → 33.2 | 5.0 → 3.4; 31.8 → 33.2 |

- The 1 g roll pulled to the AoA limit is back (108.9; 5.4.1 had 79.2).
- **One roll loss is left:** the 450 km/h pull-release roll with TVC off, −17 %. That is the governor now running with TVC off and keeping a pitch reserve there; sideslip in it goes 4.4 → 2.2°.
- Cases worse than 5.2.0 by >0.5°: idle pull-release roll, TVC on, at 45° cap all three CGs (+0.7 to +2.1) and at 36° cap CG 0 (+1.4); 1 g roll then full aft at 45° cap, TVC on (+0.6 to +0.8); 450 km/h pull-release roll at 45° cap CG 0 (+0.5); half-aft idle roll at 36° cap, TVC off (+0.6, +0.9).

### Suite

| Set | Peak sideslip mean | Cases worse by >1° | Roll |
|---|---|---|---|
| Reversals (12) | 6.96 → 6.52° (max 16.2 → 15.0) | none | new peak 126 → 132 deg/s |
| Corkscrew entries (20) | 5.63 → 6.48° (max 14.4 → 12.4) | **11**, worst +3.4 (full pull, thrust 0.3, 556 km/h: 8.8 → 12.2); 3 better | mean 95.5 → 91.2 |
| Regression set (18) | 6.18 → 6.01° (max 9.9 → 8.8) | 4, worst +2.8; 6 better | peak 69.2 → 68.7 |

Utilisation: 5 PASS, as 5.2.2.

### Chatter and stuck-surface repro sets (5.2.0 → 5.4.2)

| Set | Stab reversals / stuck rows | Roll mean | Sideslip mean (max) |
|---|---|---|---|
| Chatter, TVC off (24) | 68 → 22 | 91.5 → 89.6 | 2.49 → 2.72° (7.0 → 5.1) |
| Chatter, TVC on (24) | 40 → 28 | 85.8 → 86.5 | 3.38 → 4.00° (7.6 → 9.2) |
| Stuck pose, TVC off (12) | 119 → 0 | 165.2 → 158.4 | 2.23 → 3.09° (2.8 → 5.3) |
| Stuck pose, TVC on (12) | 0 → 0 | 157.8 → 146.5 | 2.77 → 3.00° (3.7 → 3.4) |

### 10:27 flight log, 54 lateral events replayed (free-running windows)

- Peak sideslip, mean: 6.84 → 6.32°. The game log itself: 6.71°.
- Worse than 5.2.0 by >1°: 5 events (worst +3.7° at 38.9 s: 13.0 → 16.7°, game 12.9°). Better by >1°: 16.
- Roll rate, mean: 36.4 → 36.9 deg/s. AoA max worse by >0.5° in 9 (worst +2.7°).

## Open, with what is known

1. **Sideslip at roll entries around 40° AoA (corkscrew entries, pull-release rolls with TVC on).** Traced on a 470 km/h pull-release roll: 5.2.0 3.0°; 5.3.0 with only the true pitch curves switched on 4.9°; 5.4.2 5.9°. The fight cost, the old `RollPitchPriority` pass and the efficiency price do not change it (5.4–7.4°). So it comes with the true pitch curves: the allocator now sees that pitch is short there and spends yaw effectors on it, with no visible pitch gain (pitch-rate error 8.0 deg/s in every variant). The root question is the pitch-against-yaw priority when both are short at 25–45° AoA. Not fixed.
2. **Chatter is not zero** (22 / 28 raw stab command reversals in the repro sets). Traced on one case at 55–58° AoA:
   - a one-tick 4° blip in the raw stab command when the roll starts and the stab window opens;
   - later the raw stab commands alternate ±4–7° tick to tick while the stabs themselves slew smoothly. The pitch-rate target alternates 0.2–1.2 deg/s tick to tick, and stalled stabs turn that small target ripple into a large command swing.
   The source of that tick-to-tick ripple in the pitch-rate target is not found yet.
3. **TVC-off 450 km/h pull-release roll −17 %** (above).
4. **Stuck-pose set with TVC on: roll 157.8 → 146.5 deg/s.** Not traced.

## Checks

- Native core and C# allocator: identical on all checked solves (5,672 TVC on, 5,700 TVC off).
- Threaded and unthreaded estimator: identical output with TVC on. With TVC off the estimator's yaw-probe telemetry differs after the manoeuvre; sideslip, roll rate and the governor are identical. 5.3.0 does the same with TVC off (it was only ever checked with TVC on).
- `AllocatorCleanPoses = false`: byte-identical to 5.3.0, TVC on and off (idle pull-release roll case).
- The source zip rebuilds the shipped DLL bit for bit.

## Not verified

- Not flown. The 10:13 flight and the trap replays were not run. The roll-pitch set and the efficiency numbers were not rerun. CPU cost in game not measured.
- The bench does not reproduce roll at 25–45° AoA well (`claude/F22E_bench_recal_and_yaw_reach_2026-11-27.md`), which is where open item 1 sits.

## Files changed from 5.4.1

`CapacityEstimator.cs`, `EstimatorJob.cs` (back to 5.3.0), `FcsController.cs` (roll governor reserve; estimator plumbing removed), `Plugin.cs` (key description), `Registry.cs`, `FcsStandalonePlugin.cs` (version).
