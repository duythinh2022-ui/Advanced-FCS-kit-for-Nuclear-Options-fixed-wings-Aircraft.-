# F-35C Lightning II FCS 0.1.2

1 Dec 2026. For the F-35C Lightning II mod 2.0.0 (`local.f35c.lightning2`). Replaces 0.1.1.
Answers Tom's messages of 00:18-00:42 (fix complaints 3 and 4; best flaperon stall stagger for complaint 1; complaint 2 parked; remove the F-22-only keys; the fuel page shows nothing) and the 01:04 question on pull-rolls. Logs used: the three 0.1.0 logs of 30 Nov and the 0.1.1 flight of 1 Dec 00:31.

**What is verified and how.** Everything compiles into the plugin. The control-law changes were run on the bench against your logs. Nothing in 0.1.2 has been flown. The fuel page and the config clean-up cannot be run outside the game: compiled only.

**Bottom line.**

| Complaint | 0.1.2 | Status |
|---|---|---|
| 4. "Bang bang" oscillation | Cause found and removed: the FCS under-modelled the roll of the leading-edge flaps by 40 % | bench: peak sideslip 8.2° → 6.2° mean, 10.6° → 8.3° worst; not flown |
| 3. Push-overs not smooth | Three law changes; the two large pitch-rate hitches (5 and 14 deg/s on the bench) are down to 1 deg/s | bench; one case still departs in sideslip and roll (137 kt, full push + full roll from 55°) |
| 1. Roll slow during pitch braking, then spikes | Stall stagger studied as asked: it does not move this. Kept at 35° / 45°. The roll there waits for yaw, not for the flaperons | bench; not fixed |
| 2. Pitch reversal at high AoA | Parked as told | - |
| Fuel page shows nothing | Bug found and fixed | compiled |
| F-22-only keys | 20 settings removed from the two files | compiled |

One cost found: a 101 kt push-over in the 0.1.1 flight replays with more sideslip than under 0.1.1's laws (section 2.3).

---

## 1. What changed

### 1.1 Complaint 4: the oscillation

**Cause.** A leading-edge flap that droops changes the lift of the wing panel behind it. The FCS counted that effect on roll at 1.0x; your flights show 1.4x. So each time it used the flaps for roll it got 40 % more than it planned, overshot, corrected the other way, and with the yaw lagging behind the roll that became the left-right "bang bang" at the surfaces' rate limit.

**Fix.** The FCS's own model now uses the flown value: roll x1.4, pitch x0.78 (`AftRollK`, `AftPitchK` in the slat effector). No gate or damping added.

**Evidence.**
- Replay of the 23:10 event (89-96.6 s) under eight plant variations (stab effectiveness ±8 %, rudder ±8 %, inertia ±7 %, fuel): peak sideslip mean 8.2° → 6.2°, worst 10.6° → 8.3°, roll swings over 15 deg/s 4-7 → 1-5 (the slat model alone: 6.6° / 8.3°; the rest is section 1.2's changes). The flight had 12.8°.
- The 1.4 figure checked on the new 0.1.1 flight, which was not used to fit it: roll-acceleration prediction error 20.6 → 17.8 deg/s² rms over the whole flight, 15.9 → 11.4 above 25° AoA.

### 1.2 Complaint 3: push-overs

Three changes, all in the laws that already own the push-over:
- `PushPlanRollPays`: in a planned push with roll held, the roll pays the whole yaw shortfall. Before, 30 % was billed to the pitch rate, which the push plan never paid, so the bill came due at once when the plan ended near 6° AoA (pitch rate −54 → −24 deg/s).
- `PlanZeroBlend` with `SweepZeroDecel` 60 → 25: the planned pitch rate now eases onto the zero-AoA capture curve instead of meeting it as a step.
- `PairHoldNoRaise`: the roll/yaw hold may make a roll wait for the yaw; it may no longer raise the roll command above its plan. Near zero AoA the yaw's "equivalent roll" (yaw rate / sin AoA) blows up, and the hold was following it.

**Evidence** (bench replays of the six push-overs in the 0.1.0 logs; "retreat" = how far the nose-down pitch rate comes back up while the stick is still held forward):

| | 57.5 s | 64.7 s | 71.6 s | 161.1 s | 74.2 s | 99.9 s |
|---|---|---|---|---|---|---|
| Flight (0.1.0), deg/s | 0 | 0 | 3 | 6 | 11 | 18 |
| Bench, 0.1.1 laws | 0 | 1 | 3 | 3 | 5 | 14 |
| Bench, 0.1.2 | 0 | 1 | 3 | 3 | 1 | 1 |

The 99.9 s push (155 kt, full push + full roll from 54°): pitch rate now monotone (−27, −29, −30, −29, −31, −33 deg/s), roll dip 50 → 31 → 50 deg/s (was 55 → −1 → 51), sideslip 1.8° (was 3.4-5°), time to −20° AoA unchanged.

**Not fixed.** The 74.2 s push (137 kt, full push + full roll from 55°): sideslip still −11°, roll 65 → −23 deg/s through zero AoA. At that speed the stabs go to pitch, one rudder is taken for roll, and the yaw is 10-47 deg/s² short from the first moment.

### 1.3 Complaint 1: flaperon stall stagger

Order kept as asked (stabs < inner pair < outer pair). Candidates as inner / outer lift-peak AoA.

Static roll authority, both pairs ±30° differential, 214 kt (deg/s² of roll, and what the same deflection does to yaw and pitch):

| AoA | 35/45 (now) | 40/50 | 45/55 | 50/60 | 60/70 |
|---|---|---|---|---|---|
| 0° roll | 223 | 214 | 206 | 199 | 187 |
| 30° roll | 112 | 112 | 113 | 113 | 112 |
| 40° roll | 56 | 61 | 65 | 68 | 71 |
| 50° roll | 26 | 31 | 36 | 42 | 53 |
| 55° roll | 13 | 17 | 21 | 25 | 33 |
| 40° adverse yaw | 21 | 20 | 19 | 19 | 16 |
| 30° pitch side effect | 17 | 13 | 10 | 8 | 4 |

So a later stall buys roll authority above 40° and costs 4-16 % below 10°. It also takes lift off the wing behind the CG: 4-9 deg/s² more nose-up to trim out from 20° to 55° at 50/60, 8-13 at 60/70.

Closed loop it does almost nothing:

| | 35/45 | 40/50 | 45/55 | 50/60 | 60/70 |
|---|---|---|---|---|---|
| Roll rate 0.3 / 0.5 / 0.8 / 1.2 s after the roll stick, 31 logged release-then-roll cases, deg/s | 25 / 35 / 56 / 72 | 26 / 35 / 56 / 72 | 27 / 35 / 55 / 73 | 26 / 36 / 55 / 73 | 26 / 36 / 53 / 72 |
| Same cases, peak sideslip mean / worst | 2.3 / 5.0 | 2.2 / 3.5 | 2.2 / 4.1 | 2.4 / 5.2 | 2.2 / 3.9 |
| +55° limit, AoA sag in the roll mean / worst | 0.16 / 0.32 | 0.17 / 0.29 | 0.19 / 0.46 | 0.09 / 0.25 | 0.12 / 0.27 |
| +55° limit, velocity-vector roll at 1 s, deg/s | 32.5 | 33.1 | 33.4 | 33.5 | 33.2 |
| −50° limit, sideslip mean / worst | 1.7 / 2.0 | 1.7 / 1.9 | 1.8 / 2.2 | 2.2 / 2.4 | 2.6 / 2.9 |
| Complaint-4 event, sideslip mean / worst | 6.2 / 8.3 | 6.3 / 10.0 | - | 6.0 / 9.6 | - |

No candidate beats 35/45 across the board, and the differences are inside the spread between plant variations. **Kept at 35 / 45.** Both keys (`InnerFlaperonStallAoA`, `OuterFlaperonStallAoA`, dev file, read at spawn) are there if you want to fly 50 / 60 as an A/B.

**Why it does not move complaint 1.** In the 23:10 log at 53.5 s (247 kt, 35-39° AoA, roll stick in as the pull is released) the body roll reaches 33 deg/s in 0.2 s, sits at 31-35 for 0.3 s, then climbs 41 → 91 over the next 0.6 s. (The 0.1.2 bench replay has the same shape a little faster: 45 in 0.3 s, 45-55 for 0.4 s, 55 → 97 in 0.3 s.) During the flat part:
- A roll about the flight path at 36° AoA needs a body yaw rate of 0.73x the roll rate. The yaw had to go from 0 to about −40 deg/s, and the yaw demand was 7-17 deg/s² unmet in the flight (10-25 on the bench, with one rudder on its 35° stop).
- Both flaperon pairs were deflected *against* the roll (in the flight too: inner −16 / +17, outer −25 / +11). At that AoA their drag makes as much yaw as their lift makes roll, and the allocator was using them as yaw devices, leaving the roll to the stabs, which were busy stopping the pitch.
- The roll then "spikes" because the AoA is falling: with the yaw rate steady near −40 deg/s, the roll it supports goes up as 1 / tan AoA (36° → 25° AoA is 57 → 88 deg/s at −41).

So the slow phase is the roll waiting for yaw. A different flaperon stall does not add yaw. This is still open.

### 1.4 Fuel page

0.1.1's page read a tank count that the balancer sets back to zero whenever nothing is left to move, which is most of the time, so the page was never drawn. It now keeps its own copy of the last plan, and falls back to the live tank contents when there is no plan. Compiled only.

### 1.5 F-22-only keys removed

Removed from the settings and from both existing files on first start (the log line says how many):
- Player file: `DisableTVC`, `NozzleAnimationAI`.
- Dev file: `DisableTVC`, `TvcPitchRange`, `TvcSlewRate`, `TvcMoveCost`, `TvcNeutralHold`, `StabTvcPairedSearch`, `AllocNozzleNewton`, `GroundAeroBrakeTVC`, `RollNozzleHold`, `RollTvcBudget`, `RollTvcBudgetCost`, `RollNozzleWashout`, `RollNozzleWashoutSlew`, `NozzleAnimation`, `NozzleSeamShade`, `NozzleIdleOpen`, `NozzleAreaRate`, `VentDoors`.

Each keeps the value it had as a constant in the code, so nothing flies differently: the bench reproduces the same numbers before and after the removal (31 replays and the +55° limit ensemble identical).

Kept on purpose: the `NoTvc...` AoA caps. Despite the name they are this jet's actual +55 / −50 limits. Many remaining descriptions still mention nozzles or carry F-22 version history; the settings themselves act on this jet. Say if you want those renamed or reworded too.

---

## 2. Checks on the whole build

### 2.1 AoA limits (bench, full stick held, full roll for 2 s, 18 cases at +55 and 8 at −50)

| | Sag in the roll mean / worst | Sag after | Sideslip mean / worst | Velocity-vector roll at 1 s |
|---|---|---|---|---|
| +55° | 0.16° / 0.32° | 0.77° / 1.23° | 6.6° / 8.5° | 32.5 deg/s (worst 20.2) |
| −50° | 0.16° / 0.32° | 0.42° / 0.58° | 1.7° / 2.0° | 30.4 deg/s |

Not zero sag: 0.3° in the roll and 1.2° after it at +55 are what the bench shows.

### 2.2 `RollStopSideslip` 6 or 9 (your call; left at 6)

| | 6 | 9 |
|---|---|---|
| Complaint-4 event, sideslip mean / worst | 6.2° / 8.3°, 1-5 roll swings | 5.2° / 5.7°, 1-4 swings |
| Six logged roll reversals, mean sideslip | 2.6-2.8° | 3.7° |
| +55° limit | - | +5 % roll, +0.3° sideslip, slightly more sag |
| Pull-rolls from the 0.1.1 flight | - | +6 % roll, +4 % pitch rate, +1.1° sideslip |

### 2.3 Regression found

The 259 s push-over of the 0.1.1 flight (101 kt, from 55°, no roll stick, entered with 23 deg/s of yaw still on board and the rudders on their stops): peak sideslip 6.5° with 0.1.2 against 4.0° with 0.1.1's laws (means over the eight plant variations; the flight had 3.5°). With only the new slat model taken out it is 4.6°. The swing itself is 7.7° against 6.9°; the rest is where the sideslip stood when the push began. The more accurate roll model stops the leftover roll sooner, and with the yaw unable to stop, a stopped roll is what makes sideslip there. The other four push-overs in that flight replay the same or better.

### 2.4 Correction to the 0.1.1 notes

0.1.1's notes said the sweep's slat term was missing in the game. That held for the three 0.1.0 logs. The 0.1.1 flight shows it present (`swAftN` 10, `slatNd` −12 to −87) and the game matching the bench with the term on. Why 0.1.0 differed was never found. Section 2.1 is run with the term on.

---

## 3. Pull-rolls (your 01:04 question): authority or governor

Both, and the authority part is yaw.

From the 0.1.1 flight, every sample with both sticks full, 15-50° AoA (1,152 samples):

| | 110-140 kt | 140-180 kt | 180-280 kt |
|---|---|---|---|
| Pitch rate in a pure pull, deg/s | 34-37 | 37-45 | 44-52 |
| Pitch rate in a pull-roll | 28-33 | 25-31 | 34-37 |
| Sideslip mean / worst (margin 6°) | 0.6° / 1.4° | 1.5° / 3.8° | 1.6° / 3.3° |
| Yaw asked, share of estimated capacity, median | 55 % | 40 % | 49 % |
| ... at 90 % or more | 5 % of the time | 25 % | 23 % |
| Roll asked, share of capacity, median | 20 % | 13 % | 28 % |

Bench, full pull + full roll from level at 158 / 200 / 249 kt: a pure pull reaches 40° AoA in 1.0 s, the pull-roll in 2.0 s (worst 2.25). In the first 0.8 s a rudder is on its stop for 0.25-0.37 s building the yaw the roll needs, and the pitch command waits at 17-20 deg/s. From 1.2 s the pitch runs at 36-50 deg/s, about what the pure pull does.

Loosening the governor moves that little:

| Change | Time to 40° AoA | Roll | Sideslip mean / worst |
|---|---|---|---|
| As built | 2.01 s | 65 deg/s | 3.7° / 4.1° |
| Lateral stab reserve 70 % → 0 | 1.91 s | 59 | 3.4° / 3.5° |
| Trade uses 100 % of yaw capacity instead of 70 % | 1.94 s | 65 | 3.7° / 3.9° |
| Both | 1.85 s | 58 | 3.2° / 3.5° |
| Both, margin 6° → 9° | 1.85 s | 61 | 4.4° / 5.2° |

So about 8 % is governor headroom; the rest is the rudders. The unused sideslip margin does not convert into much rate: sideslip grows with the square of the time the yaw is short, so 3° of spare margin covers only a few deg/s² of shortfall over a one-second pull-roll. Nothing changed here in 0.1.2.

---

## 4. Scope

- The law changes (`PullTradeOwnState`, `PushPlanRollPays`, `PlanZeroBlend`, `PairHoldNoRaise`, `AftRollK` / `AftPitchK`, `SweepZeroDecel` 25) are in the F-35C tree only. The Raptor is untouched.
- Defaults revision stays 2: no default value changed, so your dev file is not reset.
- The DLL still embeds Aryx's three Raptor airfoil curves: not for GitHub as it is.

## 5. Install

Player: `F35C_LightningII_FCS.dll` into `BepInEx\plugins`, replacing 0.1.1. Optional dev add-on: `F35C_LightningII_FCS_Dev.dll` beside it.
