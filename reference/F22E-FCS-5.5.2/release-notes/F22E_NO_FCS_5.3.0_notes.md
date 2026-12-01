# F-22E Strike Raptor FCS 5.3.0: the roll governor counts the stabs' pitch reserve too

Base: 5.2.2. Builds the plan in `claude/F22E_roll_governor_total_pitch_reserve_plan_2026-11-30.md` (Tom, 30 Nov 12:15: "one shot this").

**Status:** built, bench-checked, installed. **Not flown.**

**Default settings:** the new governor is on (`RollGovernorTotalReserve`, Dev, `4. Gains`, takes effect at once). Off = 5.2.2 exactly (bench byte-identical). `RollPitchSurfacesOnly` is still off by default.

## What the plan got wrong (checked before building)

1. **The capacity estimator has no pitch numbers.** `ceCapZP/ZN` are yaw (Z is the yaw axis in this code), `ceCapXP/XN` roll. So the governor needed a new measurement.
2. **In the idle pull-release roll the cut was at a real authority limit.** The plan said the stabs "had plenty of travel left". They had travel, but no authority: with the roll kept, the jet's total remaining nose-down sat around zero (−33 to +19 deg/s² across key off, key on and TVC off), against about 100–125 deg/s² in use. So the big roll-rate gain the plan expected there (towards 55–60 deg/s) is not available from counting the stabs.
3. **Dividing by the total capacity, as the plan wrote, makes things worse.** It asks for 15–20 % of the whole pitch control power in reserve, which no hard low-speed roll has. Bench, same case: 45.5 → 39.0 deg/s, and with `RollPitchSurfacesOnly` on 59.8 → 41.5.

## What 5.3.0 does

- **New measurement: a pitch probe in the capacity estimator.** One more allocator solve per tick, on the estimator's worker thread. It asks: how much further nose-down (nose-up at negative AoA) can the effectors go *while keeping the roll and yaw the jet is holding*? It reads the stabs on their true pitch curve, past the lift peak included.
- **The governor adds the surfaces' part to the nozzles' margin.** The reserve it keeps is unchanged: a share of the nozzles' nose-down authority at the live thrust (it cuts below 20 % and restores above `RollPitchReserve`, 15 %). But any effector's unused nose-down now counts toward it, not only nozzle travel.
- **It can never cut more than 5.2.2.** When the surfaces have nothing left the probe reads 0 and the margin is 5.2.2's.
- **TVC off needs no second path.** The reserve is a share of the nozzles' authority; with no nozzles there is nothing to keep. TVC off is byte-identical to 5.2.2 (battery, chatter and stuck repros: 52 cases).
- **`LowCapLatFix` stays** (see below).
- **No Rust or ABI change.** The probe uses the existing solve with different axis weights. Native and C# agree on all 6,157 checked solves; threaded and unthreaded estimator give identical output.

Telemetry: `rollGovMargin` now carries the margin the governor acts on (it read 1 throughout before). New columns at the end: `govNoz` (nozzle margin alone, 5.2.2's read), `govSurf` (surfaces' unused nose-down, deg/s²), `govHalf` (nozzles' nose-down authority, deg/s²), `govMissX` (roll the probe failed to keep, deg/s²).

## Bench: battery (TVC on, 3 CGs, 48 cases; 5.2.2 → 5.3.0)

30 cases change. Governor minimum is the same or higher in all of them.

| | 5.2.2 | 5.3.0 |
|---|---|---|
| Idle pull-release roll, 36° (roll mean; CG −5 / 0 / +5 cm) | 53.9 / 45.5 / 40.6 | 54.2 / 51.5 / 47.1 |
| Idle pull-release roll, 45° | 49.2 / 41.8 / 38.9 | 51.0 / 47.3 / 44.6 |
| Full-thrust pull-release roll, 36° | 149.7 / 139.0 / 137.6 | 150.0 / 147.4 / 148.6 |
| Everything else, roll rate | | +2.4 deg/s at most (roll reversal 30°, CG −5 cm) |
| Worst AoA overshoot past the limit | 1.33° | 1.26° |
| Max pitch-rate error, mean of all cases | 5.70 deg/s | 5.70 deg/s |
| Roll-curve dip (largest fall from the running peak), mean | 8.5 deg/s | 7.8 deg/s |
| Raw stab command reversals, all cases | 460 | 477 |

- **Sideslip worse by more than 1°:** idle pull-release roll 36° 1.7 → 3.3 and 2.2 → 8.0; 45° 5.1 → 8.9, 5.3 → 7.6, 4.0 → 6.1; pull 36° at CG +5 cm 2.9 → 4.9. Five more cases are worse by 0.7–1.0° (roll reversal 30°, full-thrust pull-release roll 36°, pull 36°).
- **Sideslip better by more than 1°:** idle pull-release roll 36° at CG −5 cm 6.0 → 3.5; push 45° 11.4 → 8.9 and 10.8 → 9.5.
- **Curve detail, idle pull-release roll at CG 0:** the governor still cuts and restores. The roll-rate limit goes 85 → 59 → 82 → 39 deg/s (5.2.2: 85 → 51 → 74 → 32). So the roll rate is still uneven there, by less: dip 19.0 → 10.0 deg/s.
- **Where it still cuts** (idle pull-release rolls 0.40–0.72, push 0.80–0.89): in each, the surfaces' reserve reads under 0.5 deg/s² with the nozzles on their stop for 33–54 % of the roll (push: 6–8 %).
- **Why the idle case is noisy:** at idle the nozzles' whole nose-down authority is 6.5 deg/s², so the reserve being defended is about 1.3 deg/s².

Without the bench's stab calibration factor (`MisStab`) the idle 36° case gives 38.3 → 43.8 deg/s, the same direction.

## Bench: roll-pitch set (`rps.py`, 18 cases)

The governor was below 1 in four cases and is at or near 1 now: half_600_1 0.82 → 1.00, g1_300_0.6 0.95 → 1.00, half_600_0.6 0.98 → 1.00, half_450_0.6 0.94 → 0.95. The other 14 are identical.

- Max pitch-rate error: within 0.4 deg/s (half_600_0.6 5.9 → 6.3).
- AoA change in the roll: half_600_1 9.1 → 9.9°, half_600_0.6 15.1 → 14.0°.
- Sideslip: half_600_0.6 2.8 → 4.2°; the rest within 0.5°.

## Bench: full suite

- **Reversals:** peak sideslip within ±1.2° (pull + roll at 556 km/h 16.2 → 17.4). Half-pull roll reversal at 400 km/h: sideslip before the reversal 5.6 → 9.0°. At 700 km/h: roll before the reversal 166 → 204 deg/s, time to zero 0.30 → 0.33 s.
- **Corkscrew entries:** 0.7 pull, full thrust, 400 km/h: lowest roll rate in the entry 60 → 78 deg/s, mean 72 → 80, sideslip 9.9 → 12.0°. Full pull, 30 % thrust, 556 km/h: sideslip 8.8 → 11.0°. Full pull, full thrust, 556: 7.2 → 6.1°.
- **Regression set, sideslip:** full aft + roll at 250 km/h 6.0 → 9.6°; pull then push-over + roll at 350 km/h 6.4 → 11.2°; full aft + roll + reversal at 500 km/h 9.8 → 8.7°. The rest within ±0.5°.
- **Utilisation:** same pass / fail (5 / 6).
- **Damage:** within ±1.4°.

## Your flights replayed (5.2.2 logs, every lateral stick event above 8° AoA)

| | 10:27 (key off) | 10:13 (key on) |
|---|---|---|
| Events | 54 | 42 |
| Game governor below 0.99 in | 34 (lowest 0.61) | 15 (lowest 0.73) |
| Same (roll within 3 deg/s, slip within 0.3°) | 33 | 36 |
| Changed | 21 | 6 |
| Mean roll rate, changed events | 41.5 → 42.7 deg/s | 64.0 → 66.4 deg/s |
| Mean sideslip, changed events | 8.4 → 8.9° | 3.5 → 3.7° |
| Worst sideslip increase | +2.9° (38.9 s: 11.0 → 13.9; game 12.9) | +0.9° |
| AoA peak higher by more than 0.5° | 2 events (+1.6°, +1.2°) | 0 |
| Stab command reversals | 111 → 123 | 95 → 86 |

In your normal flying (T/W around 1.3) the governor was active in 6 % of airborne rows, so the effect is small: about +1 deg/s of roll and +0.5° of sideslip in the events that change.

## `LowCapLatFix` (the 2.1.3 low-thrust-cap patch): kept

The plan said to retire it only if the bench shows no change at the low-thrust cap. With the new margin it is nearly redundant, but not exactly:

| Removing it costs | Under 5.2.2's margin | Under 5.3.0's margin |
|---|---|---|
| Roll rate, idle full aft + roll at 45° | 30.8 → 28.4 deg/s | 30.8 → 30.2 |
| Roll rate, idle half aft + roll at 45° (CG +5 cm) | 30.3 → 26.0 | 30.3 → 29.4 |
| AoA overshoot at the cap | – | 0.03–0.28° smaller |

Say the word and I'll take it out next build.

## CPU

One extra allocator solve on ticks where a roll or yaw is commanded (and 0.5 s after), on the estimator's worker thread. Bench, idle roll case: 5,934 → 6,157 solves over 679 ticks (+3.8 %). **Not measured in the game.**

## Not verified

- **Not flown.** The plan's flight test still stands: TVC on, `RollPitchSurfacesOnly` off, idle pull-release rolls plus normal flying, compared with the 10:27 log. Look at `rollGov`, `govNoz`, `govSurf` and sideslip at the roll stop.
- **The bench is weak for roll at 25–45° AoA** (`claude/F22E_bench_recal_and_yaw_reach_2026-11-27.md`).
- **Trap replays were not re-run.** They are TVC off, where the governor and the probe do not run.
- **AI jets:** same code path; not benched separately.

## Files (`C:\Games\NO mods\F22E-FCS-5.3.0-release`)

- `F22E-StrikeRaptor-FCS-5.3.0.zip`
- `Optional.F22E-StrikeRaptor-FCS-5.3.0-Dev.zip` (Dev DLL unchanged from 5.2.2)
- `F22E_FCS_5.3.0_src.zip`
- `F22E_FCS_5.3.0_src_bench_tools.zip` (adds `tools/p36.sh`, `tools/gcmp.py`, `tools/lcmp.py`)
- `F22E_530_vs_522.diff`
- `meta.json`
- `Aryx_F22E_StrikeRaptor_FCS.dll`, sha256 607921892d14c70e6f76007374fdb346222c144592e0c953709854eb1914262c

The build chain here reproduces the installed 5.2.2 DLL bit for bit from the 5.2.2 source (sha256 cddfaed9…), so 5.3.0 differs from it by the source diff only.

**Installed:** `BepInEx\plugins\Aryx_F22E_StrikeRaptor_FCS.dll`. 5.2.2 is kept as `.dll.5.2.2.bak`. The startup line in LogOutput.log should begin `F-22E 5.3.0 roll governor reads total pitch reserve`.
