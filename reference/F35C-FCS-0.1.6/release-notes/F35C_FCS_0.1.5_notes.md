# F-35C Lightning II FCS 0.1.5

Built from 0.1.4. **Not flown.** Every number below is from the bench: replays of the flight logs `F35C_FCS_20261201_025236.csv` and `_023955.csv` (thirty 20 s airborne windows, 600 s), the 0.1.4 log `_105714.csv` for the assist-off part, and eleven scripted manoeuvres. Replays smooth the log's two-decimal stick steps over 0.05 s.

## 1. Surface chatter: about half of 0.1.4's, not zero

Chatter = a surface inside a train of 3 or more reversals, each under 0.2 s apart and at least the stated size. Share of airborne time, mean of the eight surfaces:

| Reversal size | 0.1.4 | 0.1.5 |
|---|---|---|
| ≥ 0.3° | 9.4 % | 4.9 % |
| ≥ 1° | 4.1 % | 2.0 % |
| ≥ 2° | 1.7 % | 0.8 % |
| ≥ 4° | 0.40 % | 0.23 % |
| any surface, ≥ 1° | 20.2 % | 11.8 % |

Two changes, both at the source. No filter, no latch, no slower actuator.

**The allocator's cost of moving a surface is 30× higher** (`WingMoveCost` 0.01 → 0.3, `StabMoveCost` 0.05 → 1.5). When two poses give nearly the same moments, the allocator used to swap between them tick to tick (for example a stab at −4° then +6° then −4°). Each swap spends servo travel for no moment. The cost was already in the solver; it was too small to matter.

**The rate plans land on a straight line** (`PlanLandK` / `PlanLandKQ` 12, `RateTraj.Step`). The roll and pitch plans approached their target on a square-root curve all the way in. That curve's gain goes to infinity at zero error, so whenever the target moved a little (the roll limit following AoA and speed, the pitch limit stepping every 0.2 s) the plan's acceleration flipped sign, and that acceleration is fed forward to the surfaces. Inside a small band around the target (Jend / K²) the plan now closes at K × error. Outside the band it is the same time-optimal curve.

**What it does to the response** (0.1.4 → 0.1.5):

| | 0.1.4 | 0.1.5 |
|---|---|---|
| Roll-rate error, rms over the replays | 6.1 | 5.6 deg/s |
| Pitch-rate error, rms | 3.9 | 3.8 deg/s |
| Mean roll rate flown (same sticks) | 19.0 | 20.1 deg/s |
| Peak sideslip in the replays | 13.5° | 10.8° |
| Level roll 400 km/h: rate at 0.3 / 0.5 s | 46 / 99 | 45 / 98 deg/s |
| Level roll 600 km/h: rate at 0.3 / 0.5 s | 110 / 202 | 113 / 201 deg/s |
| Roll stop: time to under 5 deg/s (400 km/h) | 0.70 s | 0.70 s |
| Roll stop: overshoot past zero (400 / 600 km/h) | −1.7 / −2.3 | −0.9 / −0.9 deg/s |
| Reversal 400 km/h: time to cross zero | 0.48 s | 0.47 s |
| Reversal at mid AoA: rate at 0.3 s, zero crossing | 34, 0.63 s | 39, 0.67 s |
| Full pull 450 km/h: to 30° / 50° | 0.73 / 1.97 s | 0.75 / 1.83 s |
| Full push 300 km/h: to −30° / −45° | 1.43 / 2.83 s | 1.42 / 2.45 s |
| Pull + roll: time to 50°, peak roll rate | 4.78 s, 119 | 4.50 s, 124 deg/s |
| Peak AoA, full pull / reversal at the limit | 55.4 / 55.5° | 55.4 / 55.4° |
| AoA minimum in a roll at the limit | 54.3° | 54.2° |

**Worse:** peak sideslip in a roll at the +55° limit 13.3 → 14.0°, in a reversal there 12.3 → 13.5°. Mid-AoA reversal crosses zero 0.04 s later.

**Still there.** The remaining chatter is mostly in saturation: the roll plan asks for more roll acceleration than the surfaces can give (the capacity estimate reads 150–165 deg/s² where about 70 is delivered at 260 km/h, 16° AoA, yaw saturated), and the allocator trades poses to chase it. The governors' outputs that step or sawtooth (`pullTradePs`, `paceHold`, the 0.2 s sweep into `qMax`) also still feed the plans. Neither is fixed here.

## 2. Stability Assist off: the wall near 80° AoA is gone

The FCS has no AoA limit with the assist off. The wall was the airframe: past 62° it pitched nose-down harder than the stabs could answer in any position (at 300 km/h: −47 deg/s² at 70°, −68 at 90°, −60 at 110°, the stabs worth ±13). In the 10:57 log a full-aft pull reached 83°, fell to 52°, and came back to 85°.

**New: a post-stall pitch couple in the airframe** (`PostStallPitchCouple`, dev setting, default 1; 0 = 0.1.4's airframe). Past 62° the forward body parts get extra normal force and the aft ones lose 2.8× as much, so there is no net force, only a nose-up moment. It is sized so the stabs' range is centred on zero from 68° to 170°. It fades in over 62–68°, so **below 62° the airframe is 0.1.4's**: the +55° limit and the couple that holds it are untouched, and the Assist-on numbers above are the proof.

Bench replay of that flown pull (same sticks, about 400 km/h at entry):

| | AoA through the pull |
|---|---|
| 0.1.4 airframe | 62 → 76 → 54 → 76 (the flight: 83 → 52 → 85) |
| 0.1.5 | 62 → 81 → 96 → 108 → 118 → 134 → 168 → on round. Pitch rate never under 3 deg/s |

**Limits:**

- A slow entry still tops out. The log's other assist-off pull (240 km/h, 10–14 deg/s at 56°) reaches 99° on the bench and sinks back to 65° over 5 s. It is soft (about −6 deg/s²), not a wall, but it is a fall-back. The stabs have only ±13 deg/s² up there and the allocator stays on the +35° side until 112°, where the −30° side has been the nose-up one since about 90°.
- Negative AoA is not changed. A full push with the assist off stops near −60° on the bench and bounces 5°.
- With the assist switched back on above 60° and the stick held full aft, the FCS holds pitch rate at zero (the existing `protHold`), as in the flight at 114–121 s. Unchanged.
- The bench was more nose-down than the game on the flown pull (peak 76° against 83°), so the game should carry at least as far as the bench.

## Files

`F35C_LightningII.FCS/RateTraj.cs`, `FcsController.cs` (plan landing, move costs), `BodyLift.cs`, `Plugin.cs` (post-stall couple). Native core unchanged. Defaults table revision stays 3; one dev key added (`PostStallPitchCouple`). Bench scripts for the numbers above: `tools/chatter-0.1.5/`.
