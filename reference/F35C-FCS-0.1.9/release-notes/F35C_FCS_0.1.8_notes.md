# F-35C Lightning II FCS 0.1.8

1 Dec 2026. Built from 0.1.7. One fix, the same one as the F-22E FCS 5.6.1. **Not flown**: the numbers are from your 22:26 flight (`F35C_FCS_20261201_222617.csv`, 0.1.7) and bench replays of it.

## Your report

At supersonic speed, releasing the stick after a big pitch input felt mushy: slow to settle, sometimes the nose bounced back.

## The cause: my 0.1.5 plan landing

0.1.5 made the pitch and roll plans land on their target in a straight line (the chatter fix). On the tick the plan reached the target it kept its braking acceleration, and it never dropped an acceleration pointing away from the target. With the stick released, the plan reached zero pitch rate still braking and ran past zero. It was worst with Stability Assist on at high speed, where the 0.3 s release shaping lowers the plan's jerk limit, and small in MPO.

In your flight the release at 341.5 s (Mach 1.14, from 39 deg/s) ran 62 deg/s the wrong way, and the ones at 384.9 and 390.9 s (Mach 1.58) 34 and 15 deg/s.

## The fix

The straight-line landing now follows the same two rules as the old square-root capture. An acceleration pointing away from the target is dropped, and the landing tick sets it as that capture does. `RateTraj.cs`, nothing else. The chatter fix's straight-line approach is kept.

## Bench: your ten releases above Mach 0.9, replayed

| | 0.1.7 | 0.1.8 | 0.1.8 in MPO |
|---|---|---|---|
| Rate past zero the wrong way, mean | 12.0 deg/s | 0.4 | 1.0 |
| Same, worst | 53.8 (341.5 s) | 2.5 | |
| Time to stay within ±2 deg/s, mean | 0.93 s | 0.53 s | 0.52 s |

## Everything else

- The eleven scripted manoeuvres (level rolls 400 / 600 km/h, reversal, pulls, push, pull-roll, roll and reversal at the 55° limit, push-overs, mid-AoA reversal) are identical to 0.1.7 on every metric except chatter shares within ±0.6 %.
- Chatter over 600 s of your 02:39 / 02:52 flights replayed, mean of 8 surfaces, ≥ 0.3° / ≥ 1°: 4.9 / 2.0 % → 5.0 / 2.3 %.
- In the same replays mean roll rate reads 20.1 → 19.0 deg/s. That is the replay path splitting, not the roll law. Where 0.1.7 bounced after a pitch release, the nose ended up lower, so later rolls flew at about 4° less AoA with more roll available. The roll commands at the same AoA, and every scripted roll, are unchanged. Sideslip 99th percentile 5.7 → 5.4°.

## Files

`F35C_LightningII.FCS/RateTraj.cs`. Native core, defaults table and Dev DLL unchanged. The bench can now set `RateTraj` statics (one lookup line in `bench/sim/Program.cs`).

Build note: compiled with my usual toolchain (the game's assemblies + the BepInEx in my workspace). The untouched 0.1.7 source built this way gives a DLL that differs in bytes from the shipped 0.1.7 (different reference assemblies) but flies identically on the bench.
