# F-22E Strike Raptor FCS 5.5.1

30 Nov 2026. Bench only, not flown. Built on 5.5.0, which was packaged but never installed, so this replaces it. Compared against 5.2.0 (your reference) and against 5.5.0.

## Where it stands against what you asked

| You asked (30 Nov) | Bench result |
|---|---|
| "it should resize on the demand on each axis, either on my command or to correct for something or braking for the aoa limit" | Done. No standing reserve any more. Roll comes back (TVC off: no case slower than 5.2.0 by more than 3 deg/s, 5.5.0 had 3). Pitch answer to a stick input mid-roll: about what you get with no reserve at all on average, but the worst case is protected (details below). |
| "Do it with the chatter fix" | Sustained buzz: runs of 8+ ticks 188 (5.2.0) / 12 (5.5.0) / **0**. Runs of 4-7 ticks 353 / 93 / **12**. **Not zero**: 12 short runs and 17 single stab twitches of at most 0.46 deg are left in 828 s of manoeuvring. |
| Sideslip not worse than 5.2.0 | Lower on every set, mean and maximum. 6 of 272 cases are worse by more than 1 deg (5.5.0: 5). Listed below. |
| Roll not worse | Set means are above 5.2.0 everywhere except release-then-roll TVC on (85.4 against 85.8 deg/s) and the regression set's peak body roll rate (67.2 against 69.2). |
| No on-top fixes, no new keys | Three root causes fixed where they sit. No new config keys, no latches or mode switches. The governor has two fixed thresholds (2 and 3 deg/s^2), stated in section 1. |

## What changed

All of it is active with `AllocatorCleanPoses = true` (the default). With it false the jet is 5.3.0 exactly.

### 1. Roll governor: reserve sized by what the pitch is asking for

The roll governor is the part that slows the roll when the pitch axis is running out of nose-down authority. 5.5.0 kept a fixed share in hand at all times. Now it holds the roll only while the pitch cannot get what it needs, and only by as much as the roll is actually costing the pitch.

What the pitch needs (deg/s^2, nose-down side at positive AoA):

- what it is short of on this tick (the allocator's unmet pitch),
- what its plan will ask within the time the surfaces need to come off their roll deflection (0.05 to 0.4 s, from the surfaces' travel): the plan is stepped that far ahead, so a stick input and the brake for the AoA limit both show up before they bite,
- the growth of the roll's own pitch-up on the way to the rate it is heading for (inertia coupling, (Iz - Ix) / Iy x rate^2 x sin AoA x cos AoA).

Against that: what every effector the jet has can still add (nozzles and surfaces, so it runs the same with TVC off). The roll is cut by the share of its pitch cost that covers the shortfall. A roll that costs the pitch under 2 deg/s^2 is never held; a shortfall under 3 deg/s^2 is ignored.

`RollPitchReserve` above 0 just keeps the governor on (0 = off). Its size no longer matters while `AllocatorCleanPoses` is on.

### 2. Chatter cause 1: the rate plans reported zero acceleration on the tick they reached their target

The roll and pitch commands follow a jerk-limited plan (a smooth ramp to the commanded rate). The plan's acceleration is fed forward to the surfaces. On the tick the plan landed on its target, that acceleration was set to zero.

With a target that creeps (a roll limit following the airspeed down at 2 deg/s^2), the plan landed on one tick and ran after the target on the next: feed-forward 0 / -1.6 / 0 / -1.6 deg/s^2. That was the "control loop ripple" I reported after 5.5.0: wing surfaces and rudders buzzing +-0.23 deg for 10 ticks in a half-stick roll at 36 deg AoA. It was not the INDI loop; I traced the target's components and only the plan feed-forward alternated.

Now, on the landing tick, the plan reports the rate it actually moved at. For the roll plan that rate goes through a 0.08 s low-pass, because the roll target itself flickers by 0.01 deg/s from tick to tick and unfiltered that is +-0.6 deg/s^2 of feed-forward (I saw it grow over 7 ticks). The pitch plan is unfiltered. With 0.08 s on it one regression case read 8.2 deg of sideslip against 6.3 in 5.2.0; in the trace the plan tracked a ramping pitch command more tightly and the yaw went short of stab authority. That case flips between two outcomes (see below), so it is weak evidence, but unfiltered also measured no worse for buzz (battery: 20 ticks inside runs against 52), so there was no reason to keep the filter there.

### 3. Chatter cause 2: changing a command cost the allocator nothing

The allocator (the solver that turns the three wanted moments into surface and nozzle commands) has a small cost for moving a command away from the last one. It was 2E-05 in its own units: a 6.5 deg jump in one tick cost as much as a 0.06 deg/s^2 miss.

On the stalled wing at 30 deg AoA the flaperon's roll hardly changes with deflection, so two poses (flaperons against ailerons and the stab split) make the same moment. The pick went to whichever was ahead by a rounding: raw flaperon commands 4 / 10.4 / 3 / 8.7 deg on successive ticks under a roll target falling smoothly. The servo smoothing lets 0.47 deg of that through per tick, which is the buzz you see.

Now the cost is 0.01 for wing surfaces and rudders and 0.05 for the stabs. One tick of servo travel (1.7 deg) costs as much as a 0.3 / 0.6 deg/s^2 miss, so following a moving target stays free and swapping pose for nothing does not. It is a number the native core already takes per effector, so the native core is not rebuilt.

Why these values: wing cost 0.03 and above starts to raise the pitch-rate error (23.6 -> 23.8 -> 24.1 at 0.1). Stab cost 0.2 costs 1.5 % of roll with TVC.

## Bench results

Sideslip is the largest absolute sideslip in each case, in degrees. "Worse" = worse than 5.2.0 by more than 1 deg.

| Set | Cases | Sideslip mean 5.2.0 -> 5.5.0 -> 5.5.1 | Max | Worse (5.5.0 / 5.5.1) | Roll rate mean (deg/s) |
|---|---|---|---|---|---|
| Battery, TVC on (3 CGs) | 48 | 5.07 -> 3.06 -> 3.11 | 17.2 -> 10.5 -> 9.3 | 2 / 2 | 60.0 -> 61.6 -> 62.1 |
| Battery, TVC off (3 CGs) | 48 | 5.35 -> 3.09 -> 2.99 | 14.1 -> 12.4 -> 10.5 | 0 / 0 | 56.2 -> 57.5 -> 58.3 |
| Reversals | 12 | 6.96 -> 3.50 -> 3.56 | 16.2 -> 6.7 -> 6.6 | 0 / 0 | peak 126.4 -> 129.5 -> 131.2 |
| Corkscrew entries | 20 | 5.63 -> 2.83 -> 2.81 | 14.4 -> 5.4 -> 4.8 | 0 / 0 | 95.5 -> 98.0 -> 98.0 |
| Regression set | 18 | 6.18 -> 3.42 -> 3.49 | 9.9 -> 6.7 -> 7.2 | 0 / 0 | peak 69.2 -> 66.9 -> 67.2 |
| Release-then-roll, TVC off | 24 | 2.49 -> 2.23 -> 2.14 | 7.0 -> 3.4 -> 4.4 | 0 / 1 | 91.5 -> 91.0 -> 93.8 |
| Release-then-roll, TVC on | 24 | 3.38 -> 2.37 -> 2.30 | 7.6 -> 4.0 -> 3.5 | 1 / 1 | 85.8 -> 84.6 -> 85.4 |
| Stuck-pose repro, TVC off | 12 | 2.23 -> 2.04 -> 2.18 | 2.8 -> 2.2 -> 2.4 | 0 / 0 | 165.2 -> 167.9 -> 167.7 |
| Stuck-pose repro, TVC on | 12 | 2.77 -> 2.57 -> 2.68 | 3.7 -> 3.0 -> 3.1 | 0 / 0 | 157.8 -> 158.6 -> 162.1 |
| Flight-log replays | 54 | 7.02 -> (3.40) -> 3.17 | 35.0 -> 9.6 -> 6.3 | 2 / 2 | 37.2 -> 39.6 -> 39.7 |

Replay means are over the windows that changed (52 for 5.5.1, 51 for 5.5.0, where the 5.2.0 mean reads 7.10).

### The 6 cases worse than 5.2.0 by more than 1 deg

| Case | Sideslip | Note |
|---|---|---|
| Idle pull-release roll at 36 deg, TVC on, mid CG | 1.7 -> 3.2 | Rolls 28 % faster (41.2 -> 52.6 deg/s). |
| Same, aft CG | 2.2 -> 3.3 | Roll 37.6 -> 49.8. |
| Push 1.5 s then roll, 380 km/h, half throttle, TVC off | 2.8 -> 3.9 | New on this list. |
| Same, TVC on | 1.3 -> 3.5 | 5.5.0: 4.0. |
| Replay window 14 (65.6 deg AoA) | 1.7 -> 4.5 | 5.5.0: 3.0. |
| Replay window 42 | 1.1 -> 2.2 | 5.5.0: 5.7. |

The push-then-roll cases at -38 to -33 deg AoA and the regression case "push, then pull through + roll, 350 km/h" flip between two outcomes on small changes. The last one reads 4.6 to 5.2 deg at five of the six wing-cost values I ran and 7.5 at the sixth; in the final build it is 5.0 (5.2.0: 6.3). So a single case moving by 1-3 deg in these is not evidence for or against a change. I judged on set means, maxima and counts.

### Chatter numbers

104 cases (battery mid CG TVC on and off, the four repro sets), 828 s of flight, 9 surfaces.

| Measure | 5.2.0 | 5.5.0 | 5.5.1 |
|---|---|---|---|
| Buzz runs of 8 or more ticks | 188 | 12 | 0 |
| Buzz runs of 4-7 ticks | 353 | 93 | 12 |
| Longest run (ticks) | 102 | 10 | 5 |
| Ticks inside runs of 4 or more | 5253 | 538 | 49 |
| Same, counting steps down to 0.1 deg | 6444 | 872 | 203 |
| Zigzags of the actual surfaces, 4 repro sets | 1573 | 689 | 441 |
| Raw stab command jumps, 104 cases | 732 | 125 | 78 |
| ...not within 0.25 s of a stick change | 649 | 78 | 56 |
| ...of those, the actual stab reverses by more than 0.2 deg | 529 | 32 | 17 |
| Raw stab command reversals, 54 replays | 110 | 89 | 43 |

- Buzz run = one surface reversing direction on consecutive ticks, each step over 0.2 deg. One tick is 1/60 s.
- Raw stab jump = the stab's raw command steps more than 3 deg one way and more than 3 deg back on consecutive ticks. The actual stab moves at most 0.46 deg in such a tick (the servo smoothing).

What is left:

- 12 runs of 4-5 ticks (0.07-0.08 s), largest step 0.4-1.3 deg: 5 on a flaperon, 3 on a rudder, 2 on an aileron, 1 on a stab, 1 on the nozzles. About half sit where an axis is saturated, half do not. I have not traced each of them.
- 17 single stab twitches. The ones I traced are the allocator's two plans for a stab that cannot reach its command in time trading places for one tick (one plan sends it to its window bound, the other holds it 20 deg away), and a step in the targets when the pitch hands over between nozzles and stabs at a release.
- I did not change that plan logic. It is the 5.1.x horizon stage, it is what keeps the stuck poses away, and switching parts of it off does not remove the jumps cleanly (measured on 5.5.0: 41 -> 38 to 53 depending on the part; the one variant that got to 24 made sideslip worse in 5 cases). That needs a design decision, not a tweak.

### Reserve: what the resize buys and costs

16 cases: pull-release roll, then full push or pull in mid-roll, at the point where 5.5.0's reserve was cutting.

| | Standing reserve (5.5.0) | No reserve | 5.5.1 |
|---|---|---|---|
| Roll angle flown before the input (deg) | 98.9 | 103.9 | 103.5 |
| Pitch-rate change toward the stick after 0.3 s (deg/s) | 7.7 | 6.8 | 6.9 |
| ...push inputs | 4.1 | 4.1 | 4.0 |
| ...pull inputs | 11.4 | 9.5 | 9.8 |
| After 0.6 s | 19.2 | 18.8 | 18.9 |
| Worst single case against the standing reserve, 0.3 s | - | -9.0 | -3.0 |

Read plainly: resizing on demand gives the roll back (+5 %), and on the average pull it answers like no reserve, because the surfaces need their travel time whether the reserve was waiting or not. What it keeps is the worst case (3 deg/s lost instead of 9). If you want the 11.4 on pulls back, that costs the 5 % of roll; tell me and I will look at holding part of it.

Battery mid CG: pitch-rate error mean 23.71 (5.2.0 23.71), 21.99 TVC off (22.11); AoA maximum mean 40.0 / 39.9 (40.2).

## Other things you should know

- **Roll stops from a faster roll take longer.** Idle pull-release roll at 15 deg AoA, TVC on: the jet is at 64 deg/s when you let go (5.2.0: 30, its governor had cut the roll; 5.5.0: 55). Deceleration is about the same, 36 against 41 deg/s^2, so it takes 1.8 s to come under 5 deg/s where 5.2.0 took 0.7 s. Stop sideslip 3.2 (5.2.0 1.7, 5.5.0 3.5). The stop is paced to what the yaw can brake, as your rule says.
- **AoA overshoot in the replays**: maximum AoA higher by more than 2 deg in 2 of 54 windows (42.1 -> 44.6 and 41.6 -> 46.8). Both were already there in 5.5.0.
- **The bench is weak for roll at 25-45 deg AoA** (documented). Flight decides.
- CPU: no measurable change (bench run 1.45-1.50 s against 1.42-1.52 s).

## Verification

| Check | Result |
|---|---|
| `AllocatorCleanPoses = false` | Bit-identical to the 5.4.2 build's off path on 6 runs, 357 flight columns. |
| Native allocator vs C# solve | 36,473 of 36,473 solves identical on 6 runs (every solve checked), 0 fallbacks. Native core not rebuilt (sha256 971a0875...). |
| Threaded vs unthreaded estimator | Flight columns identical on 6 of 6 runs. |
| Packaged source | Rebuilds to the same DLL (sha256 3c6a2fb4...). |
| Flight | Not flown. |

## Config

No new keys. `RollPitchReserve`: only on (above 0) or off (0) while `AllocatorCleanPoses` is true.

Flight log: three new columns after `govCoup`: `govNeed` (pitch the plan needs beyond what it has now), `govCost` (what the roll and yaw cost the pitch), `govLeft` (what every effector can still add), all deg/s^2.

## What to fly

1. A steady roll at 25-36 deg AoA, half and full stick, TVC on and off: watch flaperons, ailerons and rudders for buzz. This is where it was.
2. Push or pull hard in the middle of a roll after a pull-release: does the pitch answer feel late?
3. Roll stops at idle after a pull: the stop from the faster roll.
4. Corkscrew entries at 500-600 km/h and push 1-1.5 s then roll at about 380 km/h, as for 5.5.0.

## Files

- `F22E-StrikeRaptor-FCS-5.5.1.zip` - player package (DLL 1,686,528 bytes)
- `Optional.F22E-StrikeRaptor-FCS-5.5.1-Dev.zip`
- `F22E_FCS_5.5.1_src.zip`, `F22E_FCS_5.5.1_src_bench_tools.zip`
- `F22E_551_vs_550.diff`, `F22E_551_vs_542.diff`
- `meta.json`

**Installed 30 Nov 2026, 20:19, on your word.** `BepInEx\plugins\Aryx_F22E_StrikeRaptor_FCS.dll` is 5.5.1; the 5.4.2 DLL is kept beside it as `Aryx_F22E_StrikeRaptor_FCS.dll.5.4.2.bak`. This folder is `C:\Games\NO mods\F22E-FCS-5.5.1-release`. 5.5.0 was never installed.
