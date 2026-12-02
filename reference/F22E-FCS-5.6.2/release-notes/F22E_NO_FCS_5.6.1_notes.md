# F-22E Strike Raptor FCS 5.6.1

1 Dec 2026. Built from 5.6.0. One fix. **Not flown**: the numbers are from your 22:33 flight (`F22E_FCS_20261201_223333.csv`, 5.6.0) and bench replays of it.

## Your report

At supersonic speed, after a big pitch input, releasing the stick felt mushy: sometimes slow to settle to zero rate, sometimes the nose bounced back. In MPO it settled quickly with no bounce.

## The cause: my 5.6.0 plan landing

5.6.0 made the pitch and roll plans land on their target in a straight line (the chatter fix). On the tick the plan reached the target it kept its braking acceleration, and it never dropped an acceleration pointing away from the target. With the stick released, the plan reached zero pitch rate still braking at full rate and ran past zero. Your flight, 137.3 s, Mach 1.48: release from 44 deg/s, pitch-rate target 0 → −24 deg/s with the stick centred; the bench replay of it reached −42.

It was worst with Stability Assist on at high speed. There the release shaping (1.9.0, the load taken off over 0.3 s) lowers the plan's jerk limit, so the wrong-way acceleration took longest to unwind. MPO has no release shaping, so its overshoot was small. That is the difference you felt.

## The fix

The straight-line landing now follows the same two rules as the old square-root capture. An acceleration pointing away from the target is dropped, and the landing tick sets it as that capture does. `RateTraj.cs`, nothing else. The straight-line approach itself, the chatter fix, is kept.

## Bench: your eight supersonic releases (Mach 1.18–1.48), replayed

| | 5.6.0 | 5.6.1 | 5.6.1 in MPO |
|---|---|---|---|
| Rate past zero the wrong way, mean | 10.4 deg/s | 1.8 | 2.8 |
| Same, worst | 36.9 (137.2 s) | 5.0 | 9.5 |
| Time to stay within ±2 deg/s, mean | 1.13 s | 0.58 s | 0.57 s |

The two releases that still dip about 5 deg/s (97.1 and 108.2 s) are 9 g pulls where the stabs run out of nose-down authority. They dip the same in 5.5.2 and more in MPO (8.6 / 9.5), so that part is physics, not the law.

## Nothing else moved

| | 5.6.0 | 5.6.1 |
|---|---|---|
| Chatter, mean of 8 surfaces, ≥ 0.3° / ≥ 1° | 6.9 / 3.0 % | 6.6 / 2.8 % |
| Replays: roll / pitch / yaw rate error, rms | 12.1 / 5.4 / 6.9 deg/s | 12.4 / 5.4 / 6.6 |
| Replays: sideslip 99th percentile | 7.7° | 7.0° |
| Level roll, reversal, stop | unchanged | unchanged |
| Reversal at the 55° limit: peak AoA / sideslip | 55.8° / 10.7° | 55.5° / 9.8° |
| Full pull, push, push-over times | unchanged | unchanged |

The post-stall pitch couple (assist-off wall fix) is unchanged.

## Files

`Aryx_F22E_StrikeRaptor.FCS/RateTraj.cs`. Native core and Dev DLL unchanged. The same bug and fix are in the F-35C FCS 0.1.8.
