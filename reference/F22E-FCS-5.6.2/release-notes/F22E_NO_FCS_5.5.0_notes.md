# F-22E Strike Raptor FCS 5.5.0

(Kit note: 5.5.0 was packaged but never installed or released; 5.5.1 replaced it and builds on it. These are its notes as written.)

30 Nov 2026. Bench only, not flown. Compared against 5.2.0 throughout, because that was your reference ("i dont want sideslip to be worse than 5.2.0").

## Where it stands against what you asked

| You asked | Bench result |
|---|---|
| Sideslip not worse than 5.2.0 | Lower on every set: mean and maximum (table below). 5 of 272 individual cases are still worse by more than 1 deg; they are listed. |
| Roll not worse | Set means +1 to +3 % in the battery, corkscrew and reversal sets, +6 % in the flight replays, within 1.5 % in the repro sets. Peak roll is lower in 8 slow high-AoA entries where 5.2.0 ran 6-7 deg of sideslip. |
| Zero chatter | **Not zero.** Four command loops found and removed. Raw stab command reversals are down from 1399 to 80 in the battery and from 108 to 41 in the chatter repro sets. What is left is described below. |
| Governor, no on-top fixes, works with TVC on or off | The fix is in the governor itself, uses whatever effectors the jet has, no new config keys. |
| Retire anti-stuck logic the new allocator makes unnecessary | Two devices retired, two kept because the stuck pose returns without them. |

## What changed

All of it is active with `AllocatorCleanPoses = true` (the default). With it false the jet is 5.3.0 exactly.

### 1. The governor holds whichever of roll and yaw is ahead (your 14:19 / 15:04 rule)

Roll and yaw are two shares of one velocity-vector roll (rolling around the flight path instead of the nose). Each share's "rotation" is the velocity-roll rate that axis has actually reached: body roll rate / cos AoA for the roll, body yaw rate / sin AoA for the yaw. When the two differ, sideslip builds.

- The axis that is **ahead** is held to the other's measured rotation plus a lead. The axis that is **behind** keeps the full plan, so its loop drives it flat out.
- Before, both commands followed one plan that was clamped only after the allocator reported an axis saturated, and with a lead of capacity x 0.4 s. In a corkscrew entry at 556 km/h that let the roll reach 65 deg/s while the yaw was worth 13. That was the case in 5.2.0 and 5.4.2 alike.

### 2. The lead comes from the sideslip margin, with travel time in it (your 15:31 hint)

The lead is how far the leading axis may run ahead so the sideslip stays inside `RollStopSideslip` (4 deg in your config) minus the sideslip already present. It now counts:

- how long the slower axis still needs to reach where the plan is going (remaining rate / its acceleration capacity). The old formula assumed the gap closes once; in fact the hold keeps the gap open all that time, so every held entry ran the sideslip up to the whole margin;
- the rudders' travel back through centre before they yaw the right way;
- the held axis's own run-on: while its surfaces travel back from the deflection that is accelerating it, it keeps accelerating (half the travel time x its present acceleration), so the hold comes that much earlier.

A hold only slows an axis or makes it wait. It never asks for more rotation than both the plan and the axis itself have (otherwise a roll stop at 8 deg AoA with the yaw still turning would be told to speed up again).

### 3. Roll governor pitch reserve: sized by the roll, not by the pitch range

The roll governor cuts the roll when too little nose-down authority is left. 5.4.2 kept a share of half the jet's whole pitch range. At 900 km/h and 7 g that range is +-1400 deg/s^2 and mostly in use for the pull, so the roll was cut to half with 300 deg/s^2 still in hand (5.2.0 kept 23 there).

Now the reserve is `RollPitchReserve` x the pitch-up the roll itself makes at its limit (inertia coupling: a fast roll at AoA pitches the nose up; (Iz - Ix) / Iy x rate^2 x sin AoA x cos AoA). Same number whether nozzles or surfaces hold it, so it works the same with TVC off or at idle.

This is a judgement call on my side: it changes what `RollPitchReserve` is a share of. It is what gave the roll back (corkscrew mean 90.2 -> 98.0 deg/s).

### 4. Chatter: four loops removed

Each was a quantity the plan reads that moved tick to tick with the allocator's own solution, so the command and the solution chased each other every other tick.

| Loop | What alternated | Seen as |
|---|---|---|
| Rate cap travel time read the surfaces' **commanded** positions | cap +-0.5-1 deg/s, roll demand +-5 deg/s^2 | ailerons +-0.4 deg for seconds in a steady capped roll. In 5.2.0 this coincided with half of all surface zigzag ticks. |
| Rate cap read the yaw capacity raw (it contains this tick's committed allocation) | same path | same |
| Pitch plan "follow the jet" lead depended on the plan's own deceleration | pitch-rate target +-0.3 deg/s per tick near the AoA limit | raw stab commands +-1.5 deg |
| (new in this work, removed before release) hold leads read "delivered capacity", which is 0 for an axis being held | hold on/off every tick | raw stab commands +-10-30 deg |

Fixes: actual positions instead of commanded; a 0.1 s low-pass on the cap, 0.05 s on the plan lead, 0.2 s on the capacities the hold reads. The airframe's capacity cannot change in a tick, so nothing real is filtered out.

### 5. Anti-stuck logic (your 15:45 message)

| Device | Decision | Evidence |
|---|---|---|
| `StabParkEscape` (settled stall window) | **Retired** | Its own case (pull to 50-60 deg, release, stick centred 7 s; 300/380/470 km/h, two throttles, TVC on/off): same rest pose with it off, stabs within 1.4 deg of each other, nozzles 1-5 deg. |
| `StabSplitCost` floor | **Retired** | Its own case (14 s full-aft hold at AoA limits 18-45, no roll or a roll blip): stabs within 0.3 deg of each other without it (one case 1.3 mean / 3.2 max). The original problem was 6-10 deg. |
| `TwoZoneStabPeakClamp` | Kept | Off: the reverse-roll pose returns, 342 / 722 rows in the stuck repro sets against 44 / 0. |
| `HorizonObjective` | Kept | Off: 125 rows (5.2.0 had 119) and -4 % roll. |
| Already off since 5.4.0 | - | RollTvcBudget, RollPitchPriority pass, TvcNeutralHold, RollPitchSurfacesOnly. |

Full sets with the two retired devices switched back on come out the same within run-to-run scatter (battery sideslip 2.98 / 2.96 against 3.00 / 3.10).

## Bench results, 5.2.0 -> 5.5.0

Sideslip is the largest absolute sideslip in each case, in degrees. "Worse" means worse than 5.2.0 by more than 1 deg.

| Set | Cases | Sideslip mean | Sideslip max | Worse | Roll rate mean (deg/s) |
|---|---|---|---|---|---|
| Battery, TVC on (3 CGs) | 48 | 5.07 -> 3.06 | 17.2 -> 10.5 | 2 | 60.0 -> 61.6 |
| Battery, TVC off (3 CGs) | 48 | 5.35 -> 3.09 | 14.1 -> 12.4 | 0 | 56.2 -> 57.5 |
| Reversals | 12 | 6.96 -> 3.50 | 16.2 -> 6.7 | 0 | peak 126.4 -> 129.5 |
| Corkscrew entries | 20 | 5.63 -> 2.83 | 14.4 -> 5.4 | 0 | 95.5 -> 98.0 |
| Regression set | 18 | 6.18 -> 3.42 | 9.9 -> 6.7 | 0 | peak 69.2 -> 66.9 |
| Release-then-roll, TVC off | 24 | 2.49 -> 2.23 | 7.0 -> 3.4 | 0 | 91.5 -> 91.0 |
| Release-then-roll, TVC on | 24 | 3.38 -> 2.37 | 7.6 -> 4.0 | 1 | 85.8 -> 84.6 |
| Stuck-pose repro, TVC off | 12 | 2.23 -> 2.04 | 2.8 -> 2.2 | 0 | 165.2 -> 167.9 |
| Stuck-pose repro, TVC on | 12 | 2.77 -> 2.57 | 3.7 -> 3.0 | 0 | 157.8 -> 158.6 |
| Flight-log replays | 54 | 7.10 -> 3.40 | - | 2 | 37.3 -> 39.6 |

For reference, 5.4.2 had corkscrew entries at 6.48 and release-then-roll TVC on at 4.00.

### The 5 cases still worse than 5.2.0 by more than 1 deg

| Case | Sideslip | Note |
|---|---|---|
| Idle pull-release roll at 36 deg, TVC on, mid CG | 1.7 -> 3.5 | Rolls 16 % faster (41.2 -> 47.6): 5.2.0's governor cut the roll here because the idle nozzles were pinned. |
| Same, aft CG | 2.2 -> 3.4 | Roll 37.6 -> 43.1. |
| Push 1.5 s then roll, 380 km/h, half throttle, TVC on | 1.3 -> 4.0 | At -38 to -33 deg the wing surfaces reverse and the roll has almost no authority for 0.4 s; the yaw runs past it. |
| Replay window 42 (roll stop at 30-40 deg) | 1.1 -> 5.7 | Replay starts mid-roll with AoA falling 25 deg/s. Could be partly the cold start of the new filters; I cannot tell from the bench. |
| Replay window 14 | 1.7 -> 3.0 | |

### Roll: where it is lower

- Regression set, peak roll lower by more than 5 % in 8 of 18: pull-then-roll at 250 / 320 / 400 km/h (31 -> 21, 37 -> 32, 52 -> 41), full-aft + roll 250 (40 -> 32), pull-then-pushover + roll 450 (78 -> 67) and three within 4 deg/s. Their sideslip went 6-7 -> 2-3. This is the governor holding the roll for the yaw, as the rule says.
- Battery, TVC off, slower by more than 3 deg/s in 3 of 48: pull-release roll at 45 deg 81.1 -> 77.4 and 78.5 -> 72.5, at 36 deg aft CG 116.3 -> 97.8 (sideslip 2.3 -> 1.9).

### Chatter numbers

| Measure | 5.2.0 | 5.4.2 | 5.5.0 |
|---|---|---|---|
| Raw stab command reversals, battery 96 cases | 1399 | - | 80 |
| Raw stab command reversals, release-then-roll sets (TVC off + on) | 108 | 50 | 41 |
| Raw stab command reversals, 54 replays | 110 | 65 | 89 |
| Zigzags of the actual surfaces, 4 repro sets | 1573 | 1868 | 689 |

- Raw reversal = the stab's raw command steps more than 3 deg one way and more than 3 deg back on consecutive ticks.
- Zigzag = an actual surface (any of the nine) reverses direction on two consecutive ticks with steps over 0.2 deg. No version, 5.2.0 included, has any above 0.5 deg per tick: the servo smooths the raw alternation.

What is left, and why I stopped there:

- 81 raw reversals in four sets (battery mid CG + the two release-then-roll sets). 55 of them are 3-5 deg, 6 are 10 deg or more. They are single-tick outliers of the allocator's solve, spread over all AoA bands, not a loop. The actual stab moves at most 1.7 deg in that tick.
- A +-0.2-0.4 deg dither of rudders and ailerons while an axis is saturated (for example pitch in a full push).
- They do not come from the allocator's plan picks: with `HorizonObjective` or the two-horizon pick off the count is the same. They are in the base solve, in the C# + native core. Changing that means a new native build and a full equivalence check, and I did not want to do that blind without telling you.

## Other things you should know

- **AoA overshoot in the replays**: maximum AoA is higher by more than 0.5 deg in 7 of 54 windows (worst +5.2 deg, 41.6 -> 46.8) and lower by more than 2 deg in about 14.
- **The bench is weak for roll at 25-45 deg AoA** (documented). Several of the entry cases sit there. Flight decides.
- **Threaded vs unthreaded estimator**: identical flight columns in 4 of 6 check runs. In the push-then-roll case they differ after the first second (up to 3.8 deg/s TVC on, 17 deg/s TVC off; sideslip maximum 2.81 vs 2.83 and 3.40 vs 3.35). 5.4.2 already differed there with TVC off (8 deg/s). The game and the bench both run threaded.
- The pitch rule you gave (at very high AoA it is pitch that is limited, with the 23 deg/s floor) is unchanged.

## Verification

| Check | Result |
|---|---|
| `AllocatorCleanPoses = false` | Bit-identical to the 5.4.2 build's off path on 6 runs, all 357 columns (that path was checked against 5.3.0 at 5.4.2). |
| Native allocator vs C# solve | 882 checked solves, 882 identical, 0 fallbacks. Native core not rebuilt (sha256 971a0875...). |
| Packaged source | Rebuilds to the same DLL (sha256 65a4ee5d...). |
| Flight | Not flown. |

## Config

No new keys. `StabParkEscape` and `StabSplitCost` stay in the file but do nothing while `AllocatorCleanPoses` is true.

Flight log: three new columns after `effW`: `pairHoldR`, `pairHoldY` (how far the governor holds the roll's / the yaw's command off the plan, deg/s; 0 = not held) and `govCoup` (the roll's pitch coupling the reserve is a share of, deg/s^2).
