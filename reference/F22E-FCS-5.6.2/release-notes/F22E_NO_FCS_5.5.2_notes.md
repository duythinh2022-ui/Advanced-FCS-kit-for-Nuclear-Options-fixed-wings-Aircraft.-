# F-22E Strike Raptor FCS 5.5.2

30 Nov 2026. Built from your 5.5.1 flight (`F22E_FCS_20261130_202239.csv`), bench and flight-log replays only. Not flown. Installed 30 Nov 21:00 (see the end).

## Your three points

### 1. Roll reversals: nozzles correcting pitch

Kept: the nozzle motion buys roll authority. Replayed four reversals from your flight with the nozzles locked:

| Window | Mean roll rate, nozzles on → locked | Sideslip |
|---|---|---|
| 421.8 s (1 g reversal) | 64.0 → 60.4 deg/s (−6 %) | 2.1 → 2.5 |
| 528.5 s | 61.4 → 58.5 (−5 %) | 2.9 → 3.3 |
| 445.0 s | 97.9 → 84.2 (−14 %) | 2.4 → 9.3 |
| 211.6 s | 36.1 → 32.0 (−11 %) | 1.4 → 1.4 |

The nozzles carry the pitch, which frees the stabs for roll. A higher nozzle move cost (`TvcMoveCost` 2E-05 → 0.002 / 0.02) changed nothing, so they are not moving for free.

### 2. Held and released push-overs less smooth

The rough spot is a push through zero AoA with roll held. In your flight, at 380.5, 438.9 and 560.0 s, the pitch-rate command stepped −59 → −27, −59 → −33 and −41 → −23 deg/s in one tick, and the nozzles swung 30° or more to brake it. The source is the sweep cap (pitch held to what the yaw can coordinate under a roll). It is off while the push unloads AoA and on as soon as AoA crosses zero.

The law already had a blend for this: brake before zero toward the rate the far side will allow. It had two faults, both now fixed:

- **Wrong target.** It estimated the far-side rate from the yaw term only. Past zero the cap also includes the rolling-pull trade rate (your `PullRollTrade` 0.7). With body roll near zero at the crossing, the yaw term reads "open", so the blend did nothing. It now brakes toward the smaller of the two.
- **Wrong curve.** It used far + √(2·a·d), which only starts braking a few degrees before zero. The kinematic form is √(far² + 2·a·d): from 60 to 26 deg/s at 60 deg/s² that needs 24° of AoA.

Replays of your flight: the largest one-tick command step at 380.5 s went from 29.8 to 20 deg/s, and the nozzle swing at 438.9 s from 33° to 26°.

**Not fully fixed.** At 380.5 s the roll reversed exactly at the crossing (p +10 → −40 deg/s). The trade only arms when that new roll starts, so the cap has nothing to brake toward until it appears. The same step is in your 5.2.2 log (118.1 s, −33 → −23), so it is not new in 5.5.x. Replayed on 5.3.0 / 5.4.2 / 5.5.0 / 5.5.1, push roughness is about the same in all of them. The one exception is the 378.5 s window, where pitch-rate roughness reads 0.047 / 0.051 / 0.059 / 0.056.

### 3. +2° sideslip for pull-roll and reversal at mid AoA

Your margin is `RollStopSideslip` (player config, "sideslip a roll stop or reversal is allowed to make"). It is 4. Going to 6 on the bench, fixed build:

| Set | Roll 4° → 6° | Gain | Sideslip mean 4° → 6° |
|---|---|---|---|
| Battery TVC on | 62.2 → 66.3 | +6.6 % | 3.10 → 4.69 |
| Battery TVC off | 58.6 → 62.5 | +6.7 % | 3.08 → 3.93 |
| Corkscrew entries (pull + roll) | 98.0 → 105.8 | +8.0 % | 2.81 → 3.60 |
| Release-then-roll off / on | 93.8 → 98.6 / 85.4 → 90.1 | +5.1 / +5.5 % | 2.14 → 2.48 / 2.30 → 2.85 |
| Reversals (peak) | 131.2 → 132.7 | +1.1 % | 3.56 → 4.08 |
| Regression set (peak) | 67.6 → 69.6 | +3 % | 3.29 → 3.88 |

The gain is 5 % or more in the pull-roll sets, so by your rule it stays at +2 (6) and +3 was not needed. It also applies to roll stops.

Costs at 6:

- Cases worse than 5.2.0 by more than 1°: 2 → 11.
- Chatter: short buzz runs 12 → 25, ticks inside runs 49 → 122, longest 7 ticks (still no run of 8+), stab twitches 15 → 31.

Making the pair hold's lead bigger instead (`PaceMarginK` 2 / 3) bought no roll on the replays (39.0 → 38.7 deg/s) and only added sideslip, so the margin is the right lever.

## Bench, fixed build at margin 4 (5.5.1 → 5.5.2)

Identical to 5.5.1 on every set except the regression set: sideslip mean 3.49 → 3.29, max 7.2 → 6.1. Chatter identical (49 ticks in runs, 0 runs of 8+).

## Verification

- `AllocatorCleanPoses = false` is still bit-identical to the 5.4.2 build's off path (357 flight columns, push-then-roll case TVC on and off). Both changes apply only with it on.
- The packaged source rebuilds to the same DLL (sha256 f9094d03…, 1,687,040 bytes).
- Allocator and native core unchanged.

## Installed

30 Nov 2026, 21:00, on your word. Read back from your PC:

- `plugins\Aryx_F22E_StrikeRaptor_FCS.dll` is 5.5.2 (sha256 f9094d03…); 5.5.1 is kept as `Aryx_F22E_StrikeRaptor_FCS.dll.5.5.1.bak`.
- `config\Aryx_F22E_StrikeRaptor.FCS.cfg`: `RollStopSideslip = 6`; the previous file (4) is kept as `Aryx_F22E_StrikeRaptor.FCS.cfg.5.5.1.bak`.
- This folder is `C:\Games\NO mods\F22E-FCS-5.5.2-release`.

On chatter at margin 6: you see none in flight. The bench counts (short runs 12 → 25, longest 7 ticks = 0.12 s) are steps of about 0.46°.
