# F-22E Strike Raptor FCS 5.2.2: RollPitchSurfacesOnly, second try

Base: 5.2.1. Tom (30 Nov 09:54, after flying 5.2.1 with the key on): "i still see the tvc corrects for pitch quite often when it is on... when tvc is off, there is no other effector to cover for that pitch so the stabs have to do roll but not generating un wanted pitch moment. So i want that behavior can be switched on when tvc is on".

**Status:** built, bench-checked, installed. **Not flown.**

**Default settings:** 5.2.2 flies exactly like 5.2.0 (bench byte-identical with the key off). The key is still `RollPitchSurfacesOnly` (Dev, `4. Gains`, off, takes effect at once).

## Why 5.2.1 didn't do it

09:47 log: the key was on, with the pin active in 94 % of airborne rows, and the nozzles were exactly at the pin. The pin itself moved, though. At 31 s (1 g roll reversal at 540 km/h, pitch released, q command 0):
- the stabs split to +6 / −19;
- q dropped to −4 deg/s;
- the nozzles went from 0 to +19°.

Two causes:
1. **The allocator's tables don't see the split's real pitch.** The tables carry the stabs' pitch as a monotone envelope and leave the flaperons' pitch out entirely. The INDI target, on the other hand, is built on the surfaces' true moment. So a split the tables count as pitch-neutral does pitch the jet. The measured rate drops and the loop asks for more pitch.
2. **5.2.1 pinned the nozzles to the pitch-only allocation of the whole pitch target.** That target moves with everything the roll stirs up: the split's pitch, the roll's inertial pitch and the AoA swing. Bench 1 g rolls: nozzle range 7–21° with the key on, the same as with it off.

## What 5.2.2 does (while any roll or yaw is commanded, plus 0.5 s after)

1. **The main allocation uses every surface's true pitch curve** (`HonestPitchOn`, as `RollPitchPriority`'s pass does). So the roll split it picks is pitch-neutral for real. `HonestPitchOn`/`Off` now nest, so this pass and `RollPitchPriority`'s don't undo each other's tables.
2. **The nozzles take only part of the pitch-only demand:**
   - its slow part, filtered over 1 s: the trim moving with AoA and speed;
   - the pitch plan's commanded acceleration, at once.

   So the nozzles still follow your pitch commands, the AoA limit's braking and the slow trim, but not the quick pitch a roll makes. The surfaces answer for that, as with TVC off.

Telemetry: `rpsoPin` (the nozzle hold, deg; −99 = free). The `rpsoErr` column is unused (0).

No Rust or ABI change. Native and C# give identical output with the key on.

## Bench (29.2 t, CG 0, TVC on; pull settled, then a full roll reversal)

Nozzle travel during the roll, deg (key off → 5.2.2):

| | 300 km/h, thr 1 / 0.6 | 450 km/h, thr 1 / 0.6 | 600 km/h, thr 1 / 0.6 |
|---|---|---|---|
| 1 g | 11.5 → 1.4 / 20.7 → 2.6 | 16.5 → 0.8 / 10.4 → 1.5 | 7.2 → 0.6 / 7.3 → 1.3 |
| half aft | 10.6 → 7.4 / 20.7 → 11.2 | 20.1 → 11.8 / 29.2 → 8.9 | 32.7 → 8.7 / 29.0 → 7.2 |
| full aft (AoA limit) | 4.2 → 2.1 / 7.0 → 3.7 | 7.6 → 5.5 / 14.9 → 7.9 | 12.7 → 7.7 / 30.4 → 26.5 |

**Pitch-rate tracking** (worst |q − q_cmd| during the roll): within about 1 deg/s of key-off and of TVC-off in most of the 18 cases.
- Worse: half aft at 300 km/h, 3.0 → 5.3; 1 g at 300 km/h throttle 0.6, 2.8 → 3.8; full aft at 450 km/h throttle 0.6, 2.6 → 3.9.
- Better: half aft at 450 km/h throttle 0.6, 4.2 → 2.9; half aft at 600 km/h, 8.6 → 6.6.

**Roll rates:** the same or higher.

**Variants tried:**
- Without the true pitch curves: nozzle travel is about the same, pitch tracking worse (half aft at 450 km/h: 6.2 / 5.6 against 2.9 / 2.7).
- Nozzles frozen at their angle at roll start: one departure, a half-aft pull still building at 450 km/h, AoA to 74°. Not used.

**Battery** (3 CGs, TVC on, key off → on):
- Roll rate: the same, or higher in the idle pull-release-roll (prolls36 45.5 → 59.8 deg/s).
- Sideslip better in: rev30 (4.7 → 2.1), slow36, push36/45, half36, pull36.
- AoA rise above the 30° limit at roll onset: +0.66 / +1.05 → −0.40 / −0.51°.
- **Worse:**
  - idle pull-release-roll sideslip: prolls36 1.7 → 10.8 (TVC-off: 11.2) and prolls45 5.3 → 14.6 (TVC-off: 3.6), at all three CGs;
  - proll45 sideslip 2.5 → 3.9.

## Not verified

**Not flown.** For the flight A/B, the thing to look at is `tvcCmd` against `rpsoPin` and `q − qT` in rolls with the key on and off.

## Files (`C:\Games\NO mods\F22E-FCS-5.2.2-release`)

- `F22E-StrikeRaptor-FCS-5.2.2.zip`
- `Optional.F22E-StrikeRaptor-FCS-5.2.2-Dev.zip`
- `F22E_FCS_5.2.2_src.zip`
- `F22E_FCS_5.2.2_src_bench_tools.zip`
- `F22E_522_vs_520.diff`
- `meta.json`
- DLL sha256 cddfaed9ca2922297d247ea7ea9418fd8a16766f0ce432a1e9b479b50a366ac7

**Installed:** `BepInEx\plugins\Aryx_F22E_StrikeRaptor_FCS.dll`. 5.2.1 is kept as `.dll.5.2.1.bak`.
