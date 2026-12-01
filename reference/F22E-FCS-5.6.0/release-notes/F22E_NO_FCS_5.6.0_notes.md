# F-22E Strike Raptor FCS 5.6.0

1 Dec 2026. Built from 5.5.2. The two fixes of the F-35C FCS 0.1.5, ported and re-tuned on the Raptor's own bench. **Not flown.** Every number is from the bench: replays of your 30 Nov flights (`F22E_FCS_20261130_210217.csv`, `_202239.csv`, thirty-four 20 s airborne windows, 680 s; the log's two-decimal stick steps smoothed over 0.05 s) and scripted manoeuvres, each flown at nine entry speeds.

## 1. Surface chatter: about 30 % less

Chatter = a surface inside a train of 3 or more reversals, each under 0.2 s apart and at least the stated size. Share of airborne time, mean of the eight surfaces:

| Reversal size | 5.5.2 | 5.6.0 |
|---|---|---|
| ≥ 0.3° | 10.1 % | 6.9 % |
| ≥ 1° | 4.2 % | 3.0 % |
| ≥ 2° | 1.8 % | 1.3 % |
| ≥ 4° | 0.40 % | 0.33 % |
| any surface, ≥ 1° | 23.1 % | 18.0 % |

The nozzles score 0 % in both. By this measure 5.5.2 chattered as much as the F-35C did; you saw none of it in flight, so most of it is small.

Two changes, both at the source. No filter, no latch, no slower actuator.

- **The rate plans land on a straight line** (`PlanLandK` / `PlanLandKQ` 12, `RateTraj.Step`). The roll and pitch plans closed on their target along a square-root curve all the way in. Its gain is unbounded at zero error, so every small move of the target flipped the plan's acceleration, and that acceleration is fed forward to the surfaces. Inside a small band (Jend / K²) the plan now closes at K × error; outside it is the same time-optimal curve.
- **The allocator's cost of moving a surface is 10× higher** (`WingMoveCost` 0.01 → 0.1, `StabMoveCost` 0.05 → 0.5). It stops the tick-to-tick swapping between poses that give nearly the same moments.

**Why 10× and not the F-35C's 30×.** On the Raptor 30× took chatter to 5.5 % (≥ 0.3°), but in a roll reversal at the low-thrust 55° limit it let AoA overshoot 1.0° more on average (worst 59.7° against 58.1°) and added up to 2.0° of sideslip. 10× keeps the AoA where it was. The wing-to-stab ratio stays 1 : 5; changing it slowed the level-roll onset by 8 %.

**Response, 5.5.2 → 5.6.0:**

| | 5.5.2 | 5.6.0 |
|---|---|---|
| Replays: roll-rate error, rms | 13.7 | 12.1 deg/s |
| Replays: pitch / yaw rate error, rms | 5.5 / 7.0 | 5.4 / 6.9 deg/s |
| Replays: mean roll rate flown | 38.6 | 38.4 deg/s |
| Replays: sideslip 99th percentile | 7.2° (7.7° on a second sample) | 7.7° |
| Replays: peak sideslip | 17.6° | 14.8° |
| Level roll: rate at 0.3 s | 55.6 | 55.6 deg/s |
| Level reversal: zero crossing / stop | 0.44 / 0.57 s | 0.45 / 0.58 s |
| Level reversal: sideslip, mean / worst | 2.3 / 4.4° | 2.3 / 4.4° |
| Mid-AoA reversal: zero crossing | 0.95 s | 0.92 s |
| Mid-AoA reversal: peak rate the other way | 43 | 50 deg/s |
| Pull + roll: time to 50°, peak roll rate | 4.63 s, 107 | 4.38 s, 110 deg/s |
| Full pull 450 km/h: to 50° | 1.80 s | 1.68 s |
| Full push 300 km/h: to −45° | 2.92 s | 2.48 s |
| Reversal at the 55° limit, low thrust: peak AoA, mean / worst | 55.8 / 58.1° | 56.0 / 58.2° |
| Same, full thrust: sideslip, mean / worst | 3.5 / 5.5° | 3.5 / 4.0° |

**Worse:**

- Reversal at the 55° limit at low thrust: sideslip 9.4 → 10.2° mean, 11.0 → 12.5° worst.
- Mid-AoA reversal: sideslip 2.5 → 3.1° mean, 4.1 → 4.4° worst.
- Pull + roll at full thrust: worst sideslip 5.9 → 7.9° at one of nine speeds (mean 4.8 → 5.0°).

**Still there.** As on the F-35C, what is left is mostly in saturation: the roll plan asks for more than the surfaces can give and the allocator trades poses chasing it. Not fixed here.

## 2. Stability Assist off: the wall near 70–75° AoA is gone

The FCS has no AoA limit with the assist off. The wall was the airframe: past the limit it pitched nose-down harder than the stabs could answer in any position (300 km/h: −35 deg/s² at 70°, −52 at 90°, −46 at 110°, the stabs worth ±10). The nozzles at full thrust beat it at 300 km/h (+49 at 90°) but not above about 400 km/h, since the wall grows with speed squared and the nozzles do not.

**New: the post-stall pitch couple** (`PostStallPitchCouple`, dev setting, default 1; 0 = 5.5.2's airframe). Extra normal force on the forward body parts, 2.8× as much removed aft: a nose-up moment with no net force. It is sized so the stabs' range is centred on zero from 74° to 170°. It fades in over 67.5–73°, so **up to 67.5° the airframe is 5.5.2's**: everything the +65° limit flies in is untouched.

Bench, full aft with the assist off from 400 km/h (AoA each half second from 65°):

| | 5.5.2 airframe | 5.6.0 |
|---|---|---|
| Trim thrust | 65, 69, 71, 70, 65, 62, 62, 65, 69, 70 (bouncing) | 65, 69, 73, 79, 85, 92, 99, 104, 108, 111 … tops out at 116° |
| Full thrust | 61, 74, 75, 66, 57, 61, 71, 75, 70, 61 (bouncing) | 61, 78, 95, 111, 124, 135, 154 and on round, pitch rate 27–73 deg/s |

Recovery, same bench: at full thrust, stick released at 130° stops the rotation by 155°, and full forward brings the nose down through 0°. At trim thrust, released at 68° it sinks to 41° and pushes over normally.

**Limits:**

- At low thrust a slow pull tops out near 116° and stops there: with the stabs alone there is only ±10 deg/s² up there. It is carried by momentum, as you asked, not by authority.
- Negative AoA is not changed.
- No Raptor flight with the assist off was in the recent logs, so there is no flown case to replay; the 5.5.2 bounce above is the bench's own.
- The bench's scripted assist-off entry shows a large sideslip excursion in the first 1.5 s, the same in 5.5.2 and 5.6.0. Your F-35C flight with the assist off did not show it; treat it as a bench artefact until flown.

## Files

`RateTraj.cs`, `FcsController.cs` (plan landing, move costs), `BodyLift.cs`, `Plugin.cs` (post-stall couple). Native core unchanged. One dev key added (`PostStallPitchCouple`). Bench: `replay` takes `stickLp=`. Scripts for these numbers: `f22/tools/chatter-5.6.0/`. `tomcfg.cfg` (your two config files joined) is needed next to `f22/` to rebuild the bench stub; it is not in the zip.
