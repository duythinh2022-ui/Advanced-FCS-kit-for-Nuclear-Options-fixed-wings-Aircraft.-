# F-35C Lightning II FCS 0.1.0

New mod, separate DLL (`F35C_LightningII_FCS.dll`, GUID `F35C_LightningII.FCS`) for the **F-35C Lightning II 2.0.0** mod (`local.f35c.lightning2`, `F35C.LightningII.dll`). It is the F-22E FCS 5.5.2 source with its control laws unchanged, flying a transplant of the Raptor's airframe model on the F-35C mod's own parts. It has nothing to do with the older F-35C / F-35E FCS, airframe and surfaces plugins (US Jets Pack) and uses none of their code.

**Status: compiled against the installed game (0 errors). Flight behaviour benched only. NOT flown.**
The game-side transplant (section 3) has never run: the bench flies the same airframe data and the same law code, but not the code that installs the airframe in the game. Read section 8 before the first flight.

## 1. What Tom asked for (30 Nov, 21:13 to 21:56)
- FCS for the new F-35C mod on the latest F-22E work (5.5.2, not kit 5.0); nothing from the old F-35 mods.
- Aerodynamics similar to the Raptor, the same or less trim cost, the same or less stable.
- Zero AoA sag up to +55 / -50 deg, even with roll.
- The Raptor Buffed variant's buffs, then: thrust +30 % instead of +8 %, thrust lost with altitude as on the Raptor, 2,000 lb lower empty weight, drag relief from 30 deg AoA peaking at 25 % at 45 deg, done so it does not throw off the trim.
- Smooth push-overs; roll and pitch reversals and push-overs with as little delay as possible.
- Flaperons +-35, stabs +35 / -30, rudders +-35, differential segmented slats.
- The Raptor's airbrakes in the air and on the ground.
- Fuel balanced exactly on the CG at every fuel load; not tail-heavy on the ground.
- The bar is the Raptor's handling quality, not its performance.

## 2. What it is
| Item | F-35C FCS 0.1.0 |
|---|---|
| Control laws, allocator, governors | F-22E FCS 5.5.2, unchanged (the native allocator core is the 5.5.2 one, renamed `F35C_FcsCore`) |
| Thrust vectoring | none: `DisableTVC` is fixed on, so the limits are `NoTvcAoACapPositive` / `Negative` = **+55 / -50** |
| Airframe model | the Raptor's 37 aerodynamic elements on the F-35C's 34 parts (section 3) |
| Mass, CG, inertia, engine, model, gear, weapons | the F-35C mod's own |
| Surface travel | stabs +35 / -30, flaperons (both pairs) +-35, rudders +-35, all at 100 deg/s |
| Slats | 3 aerodynamic stations a side, each its own effector, left and right independent; the model's two leading-edge segments a side show station 1 (inner) and the mean of 2 and 3 (outer) |
| Settings | player file `F35C_LightningII.FCS.cfg`; everything else behind `F35C_LightningII_FCS_Dev.dll` (Optional zip) |

## 3. The airframe: how the Raptor's model gets onto the F-35C
- Each Raptor element (area, airfoil, lift-frame attitude, centre of lift) is put on one F-35C part. Its centre of lift sits at the F-35C's reference CG plus the Raptor element's offset from the Raptor's CG, with the spanwise offset x 0.8 (the F-35C is narrower); areas x 0.857 (the F-35C's mass over the Raptor's at 88 % fuel, before the weight cut). So lift per kg, and the moment arms that set stability and trim, are the Raptor's.
- The parts answer to the Raptor's part names inside the FCS (`Names.Canon`), so stall staggering, body lift, the two-zone stabilator, camber coupling, downwash, slat physics and drag relief all run as on the Raptor.
- Control surfaces sit on the Raptor's hinge frames (canted fins, swept hinge lines). The two flaperon pairs get the AoA-drive rotator the Raptor mod has (`F35CFlapDrive`, the FCS's own component).
- The Raptor's three airfoils are appended to the F-35C's airfoil list (the mod's own keep their indices).
- **Only a jet the FCS flies gets this.** An AI F-35C with `AIFlightControl = false` (the default here, as in your Raptor file) keeps the mod's airframe and stock fly-by-wire untouched.
- It is done at the start of a physics step, before the game schedules its control and aero jobs (a jet is queued when the FCS takes it and engages one step later), because the game's jobs read those fields while the control filter runs.

Three changes to the Raptor's airframe tables, all in the fore / aft body-lift couple (no net lift):
1. **Negative limit:** a nose-down couple from -46 to -56 deg (in from -40, out by -64). At -50 the Raptor airframe needs the full nose-down stab just to hold, so any roll took the hold with it.
2. **Positive limit:** a restoring couple around 55 deg (nose-up at 53, zero at 55, nose-down 57 to 62). The hold has the stabs at their stop there; the airframe now pulls back to 55 from both sides.
3. Nothing else: from -40 to +49 deg the static pitch balance is the Raptor's (within 5 %, all three stab positions).

## 4. Buffs (PerformanceProfile = Buffed, the default)
| | Value |
|---|---|
| Thrust | x1.30, dry and afterburner: 161.9 kN dry, 248.7 kN with afterburner |
| Thrust vs altitude | the Raptor engines' curve: full to 5 km, 0.2 at 21.5 km (both profiles) |
| Empty weight | -907 kg (2,000 lb): 15,686 -> 14,779 kg, every part scaled so the CG stays (every FCS-flown jet, both profiles) |
| Parasitic drag | x0.885 |
| AoA drag relief | 35 % up to 25 deg, 25 % by 30 deg (the Raptor's), **plus** the new one: 0 at 30 deg rising to 25 % at 45 deg and held |
| Transonic relief, fuel burn | 0.2, x0.75 |
| Countermeasures, gun ammo | the Raptor's Buffed section |

- **The new high-AoA relief is one force along the flight path, spread over the airframe by mass: no pitching, rolling or yawing moment, no lift.** The first version took it off each part's drag and did throw the trim off: hold stab 32 -> 35 deg (pinned), peak sideslip in the roll stop 6.9 -> 8.3 deg. Not shipped.
- **Reading I took, check it:** the 30 -> 45 deg relief is *added* to the Raptor Buffed relief (so 50 % of the AoA-dependent drag from 45 deg up). If you meant it to *replace* the post-stall 25 %, set `AoADragRelief = 0` in the dev file (then: 0 at 30 deg, 25 % from 45).
- `MilThrustScale` is 1 here (the Raptor's 1.05 is its own all-variant correction; the F-35C gets the plain x1.30).
- Bench mass at 88 % fuel 22,664 kg, thrust / weight 1.12 with afterburner (Raptor bench 1.30).

## 5. Fuel and CG
- Tank capacities are rebalanced about the dry CG (tanks ahead x1.561, behind x0.859, total 8,960 kg unchanged). With the FCS's proportional fuel balance the fuel's centre is then the dry CG at every load, fore and aft. Vertically it moves the CG by 4 cm between empty and full.
- The CG stays where the mod's gear fit puts it (13 % of the wheelbase ahead of the mains); the aerodynamics are placed around it instead of the CG being moved aft (`CGShiftAft` 0).

## 6. Airbrake
- The F-35C's one `Airbrake` carries the Raptor's eight panels' drag at the area scale (4.8 x 0.857), opening at 5 /s. In the air and on the ground the FCS's own rules apply as on the Raptor (brake key, AoA fade, rollout aero-brake with stabs, flaperons and rudders).
- The model shows it the mod's way: both rudders toed with the opening, on top of the rudder deflection.

## 7. Bench results
3 km, afterburner, 88 % fuel, clean. Reference: the Raptor 5.5.2 bench with your live settings and TVC off. Both benches use the same calibration factors; the F-35C plant is the Raptor's calibrated plant with the F-35C's mass model, so it is uncalibrated for this jet (no F-35C flight logs).

**Roll at the limit: full stick held, full roll for 2 s, released (mean / worst over the cases)**
| | Raptor +55 | F-35C +55 | Raptor -50 | F-35C -50 |
|---|---|---|---|---|
| Cases (entry speed x roll start x direction) | 18 | 18 | 8 | 8 |
| AoA lost during the roll, deg | 0.10 / 0.21 | 0.14 / 0.27 | 2.21 / 2.68 | **0.19 / 0.36** |
| AoA lost after release, deg | 0.54 / 1.10 | 0.77 / 1.12 | 2.64 / 3.94 | **0.45 / 0.71** |
| Overshoot after release, deg | 0.93 / 1.56 | **0.55 / 1.09** | 0.12 / 0.44 | 0.27 / 0.44 |
| Peak sideslip, deg | 5.8 / 7.3 | **5.1 / 6.9** | 3.6 / 7.2 | **1.4 / 1.6** |
| Velocity-vector roll at 1 s, deg/s | 31 | **35** | 11 | **32** |

- Full aft held 16 s from 350 km/h, speed down to 192 km/h: 55.0 at every 2 s sample, 54.2 to 55.1 over the whole hold, stabs at 31 deg mean (Raptor: 54.3 to 55.2, down to 180 km/h, 29.8 deg).
- **Not zero at +55:** the roll itself costs 0.14 deg, but stopping it still swings the AoA by about +-0.7 deg for 2 s, the same size as on the Raptor (band 53.9 to 56.1 against 53.9 to 56.6). Cause: at 55 deg one stab leaves pitch to stop the yaw, at 185 to 200 km/h, and neither jet has pitch power to spare there. The -50 side: 6 to 11 times less AoA lost than the Raptor.

**Pitch**
| | Raptor | F-35C |
|---|---|---|
| Full pull from 450 km/h: time to 30 / 50 / 54 deg, peak | 0.80 / 1.68 / 2.53 s, 55.2 | 0.78 / 1.65 / 2.42 s, 55.2 |
| Full push from level (300 km/h): to -30 / -45 / -49 deg, peak | 1.22 / 1.90 / 2.70 s, -50.1 | 1.23 / 1.88 / 2.62 s, -50.1 |
| Push-over from the 55 hold, full forward: time to 45 deg (F-35C at 304 / 343 / 482 km/h, Raptor at 286 / 318 / 500) | 0.83 / 0.75 / 0.48 s | 0.82 / 0.73 / 0.55 s |
| Same, time to 0 deg | 1.92 / 1.73 / 1.17 s | 1.80 / 1.60 / 1.23 s |
| Push-over, stick released: time to 45 / 30 / 10 deg (300 km/h) | 0.98 / 1.98 / 3.70 s | 0.97 / 1.98 / 3.72 s |
| Pitch reversal (aft, forward, aft, 1 s each): pitch acceleration reverses after | 0.00 to 0.03 s | 0.00 to 0.03 s |
| Same: pitch rate through zero after (350 / 500 / 700 km/h) | 0.38 / 0.23 / 0.20 s | 0.38 / 0.25 / 0.20 s |

- Curves: pitch-rate curves of the push-overs have one acceleration reversal (speed up, then brake) at 300 and 340 km/h on both jets. At 480 km/h the F-35C's rate dips 2.5 deg/s and comes back once as it meets the -3.5 g limit (the Raptor's rate is monotonic there, its rate command has the same bump). No chatter found.
- The 480 km/h push-over is 0.07 s slower to 45 deg than the Raptor's: that is the positive-limit couple (without it 0.50 s, but 0.2 deg more AoA lost after a roll).

**Roll**
| | Raptor | F-35C |
|---|---|---|
| 1 g, full stick at 490 / 620 / 810 km/h: bank after 0.5 s | 31 / 51 / 68 deg | 34 / 58 / 70 deg |
| Peak roll rate | 209 / 253 / 252 deg/s | 202 / 248 / 254 deg/s |
| Reversal: roll rate through zero after | 0.37 / 0.37 / 0.35 s | 0.38 / 0.37 / 0.35 s |
| At 31 deg AoA (half stick, 500 km/h): reversal through zero | 0.87 s | 0.85 s |
| At 55 deg (full aft, 400 km/h): reversal through zero, peak sideslip | 1.40 s, 6.1 deg | 1.18 s, 3.3 deg |
| At 11 deg AoA, 715 km/h: reversal through zero | 0.43 s | 0.53 s |

## 8. First flight: what has never run, and what to look for
In `BepInEx\LogOutput.log`, on spawning the F-35C:
1. `F-35C FCS defaults (revision 1, ...): N player and M dev settings set to the benched values` (first start only for the player file).
2. `Installed hook: F35CVisual.LateUpdate` and `Installed hook: ControlJobSettings.Schedule`.
3. `F-35C airframe on F35C_LightningII...: 34 of 34 aerodynamic elements ..., 8 control surfaces ..., 2 high-lift devices, 10 tanks rebalanced, empty weight -907 kg`.
4. `F-35C visual bridge on ...: 8 of 8 control surfaces and both leading-edge flap clips taken over`.

- If line 3 reports fewer parts or surfaces, or an `F-35C airframe ... FAILED` line appears, the FCS stays off that jet: send the log.
- Untested in the game: the part re-registration with the aero job, the hinge frames and flaperon drive, the high-lift device takeover, the model following the hinges (direction of every surface, travel past the mod's clip ends), the airbrake drag, the tank rebalance.
- **The older `F35_Lightning.Surfaces` plugin is still installed and attaches its rig to any aircraft with "F35" in its name, this one included.** This FCS removes that plugin's components from its jet and logs it, but the clean fix is to take the three old F-35 mods out (`F35_Lightning.Surfaces`, `F35E_Lightning.FCS`, `US_F35C/E_LightningII.dll`). Not done: your call.

## 9. Other notes
- New dev keys: `HiAoADragRelief` 0.25, `HiAoADragReliefStart` 30, `HiAoADragReliefPeak` 45, `F35CDefaultsRevision`.
- Defaults: the plugin embeds the settings it was benched with (your live F-22E 5.5.2 player and dev values plus the F-35C's changes) and lays them over the inherited F-22E defaults and migrations, so a fresh install flies what the bench flew.
- The positive-limit couple is placed for the 55 deg limit; with a lower `NoTvcAoACapPositive` it is simply out of the way.
- Config descriptions still carry the F-22E FCS version history (version numbers in them are F-22E FCS versions).
- **Before any public release:** the DLL contains the three Raptor airfoil curves and the bench data is derived from Aryx's airframe (the kit keeps that private). The F-35C mod's author is not asked either. Not for GitHub as it is.
- Source zip: plugin, dev unlock, native core source + prebuilt, bench (`bench/data/f35c_airframe.json`), generator `tools/airframe/gen35.py`, the comparison scripts in `tools/bench-tests/` (they expect the F-22E 5.5.2 bench beside it).
