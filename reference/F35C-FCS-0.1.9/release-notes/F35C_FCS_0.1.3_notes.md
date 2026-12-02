# F-35C Lightning II FCS 0.1.3

1 Dec 2026. For the F-35C Lightning II mod 2.0.0 (`local.f35c.lightning2`). Replaces 0.1.2.
Answers Tom's messages of 01:29-02:23: the fuel page snapping back, the fuel line overflowing and flashing, the 15° whole-stab stall, and the oscillation in the 01:41 log. The lift-schedule idea from 02:23 was tried and not used (section 3).

**What is verified and how.** Everything compiles into the plugin. The control-law and airframe changes were run on the bench against your logs (the 0.1.0 logs, the 0.1.1 flight of 00:31 and the 0.1.2 flight of 01:41). Nothing in 0.1.3 has been flown. The fuel page changes are compiled only.

| Item | 0.1.3 | Status |
|---|---|---|
| Oscillation, 01:41 log 255-259.6 s | Cause found in the roll/yaw pair hold; fixed in the hold itself | bench: the cycle is gone in all four plants that reproduce it |
| Stabs stalling at 15° body AoA (whole-stab average) | 15.0° (0.1.2: 20.5°), with 0.1.2's performance and the same or less trim at every AoA | bench |
| Fuel line overflowing | Kept inside the status box, two lines, font shrinks to fit | compiled |
| Fuel line flashing while transferring | Yellow / green at 2 Hz | compiled |
| Fuel page going back to stock after a weapon drop | Fixed in 0.1.2 (you were still on 0.1.1) | compiled |

---

## 1. The oscillation (01:41 log, 255.0-259.6 s)

**What happened.** About 220 kt, 30-37° AoA, full aft stick and a right-left-right roll reversal. From 255 s there was a 1.4 Hz cycle: sideslip ±9-13°, roll rate −34 to +93 deg/s, rudders stop to stop, for 4.6 s. The stabs were spent on it, so the pitch rate fell short and the AoA hung at 30-37°.

**Cause.** The pair hold (the law that makes whichever of roll and yaw is ahead wait for the other) switched sides every ~0.3 s. It held the roll back to the yaw's *present* rotation. The yaw, still accelerating, overtook it and was held back to the now-slowed roll, and so on: two lagging loops chasing each other's current value. The command trace shows it: the roll target was steady at ~70 deg/s while the roll command ran 180° out of phase with the roll rate.

The bench's force model matches the flight through the event (roll-acceleration error 21 deg/s² rms against 185 measured). The bench reproduces the cycle once the stabs' differential roll power is 0.85 of what the FCS models instead of the bench's 0.72, well inside what the flight supports: sideslip 11.0°, 6 roll swings (flight 12.8°, 9).

**Fix (`PairHoldPredict`).** The axis that is ahead now waits for where the other axis *will be* once its own hold takes effect: the other's rotation now, plus its acceleration over this axis's surface run-on time. No gate, no damping.

**Evidence.** The 01:41 event, pitch pinned to the flight until 254.6 s, under four plants (as built, stab roll 0.85, slat roll 1.8, rudder 0.85):

| | Sideslip per plant | Roll swings |
|---|---|---|
| 0.1.2 | 4.4 / 11.0 / 7.2 / 6.0° | 3 / 6 / 6 / 4 |
| 0.1.3 | 7.4 / 6.8 / 7.6 / 7.0° | 2 / 2 / 2 / 2 |

What's left is one 7° excursion during the reversal itself (yaw-limited at that AoA), then a clean roll at 35-40 deg/s with the AoA free to climb to the limit.

**Cost.** It spends more of the 6° sideslip margin for more roll. The 0.1.1 flight's three reversals under six plants: zero roll at 0.82 s instead of 0.88, roll at 1 s 12.3 instead of 7.7 deg/s, mean sideslip 4.7° instead of 3.1°, worst 5.5° instead of 5.4°.

---

## 2. Stabs stalling at 15° body AoA

**Measure.** The same one as for 0.1.2's 20°: the first peak of the stab's mean lift coefficient over its two zones with the stabs neutral. The outboard zone sees body AoA × (1 + upwash) and the inboard zone body AoA × 0.4.

**Why not simply lower the stab's stall AoA or raise the upwash.**
- Lowering the stab's stall moves the inboard zone too. Nose-down authority at the 50-55° limit comes from that zone.
- Raising the outboard upwash alone (0.24 → 0.7) steepens the zone's lift. Stab trim at 5/10/15° went 0.6/1.1/2.8° → 1.7/3.0/5.3°, and nose-down at −30° fell −98 → −52 deg/s² (it acts at negative AoA too).

**What 0.1.3 does.** The outboard zone of each stab gets its own lift curve:
- **Below 18.6° local AoA and on the whole negative side:** the stab's own curve, so the small-angle slope, low-AoA trim and stability, and every negative-AoA number are unchanged.
- **Past 18.6° local:** it behaves as the thin sharp-edged tip it is. Normal force drops to 0.6 of its peak over 8°, then is back on the stab's curve by 30° local.
- **The extra upwash (0.24 → 0.3125):** needed because the game samples lift curves every 2.8°, so with 0.24 the peak can only land at 13.6° or 15.9°.
  - Its slope effect is cancelled: the zone's lift per degree below the stall is what 0.24 gave.
  - It acts at positive AoA only (forebody / chine vortices).
  - It fades out between 30° and 40° AoA (the vortices lift away and burst), so at 55° the tail sees exactly 0.1.2's flow.
- **FCS model and clamp:** the FCS's own stab model and the out-zone clamp use the same curve.
- **Thread safety:** the curve cache is thread-safe (the first bench run found a crash there).

Whole-stab stall: **15.0°** (0.1.2: 20.5°).

**Trim and authority** (static sweep, 216 kt; trim + = trailing edge up):

| AoA | −30 | −10 | 0 | 5 | 10 | 15 | 20 | 25 | 30 | 35 | 40 | 50 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Stab trim, 0.1.2 | −17.9 | −6.2 | 0.1 | 0.6 | 1.1 | 2.8 | 6.0 | 9.4 | 13.0 | 16.7 | 14.6 | 17.9 |
| Stab trim, 0.1.3 | −17.9 | −6.2 | 0.1 | 0.6 | 1.1 | 2.6 | 0.5 | 5.1 | 10.3 | 14.8 | 14.6 | 17.9 |
| Nose-down, 0.1.2 (deg/s²) | −99 | −201 | −206 | −164 | −124 | −100 | −101 | −104 | −109 | −119 | −103 | −66 |
| Nose-down, 0.1.3 | −99 | −194 | −181 | −157 | −123 | −100 | −101 | −104 | −109 | −119 | −103 | −66 |

Trim is the same or less at every AoA. The cost is nose-down authority at 0-5° AoA (a fully trailing-edge-down stab now drives its tip past the earlier stall). It doesn't show in any closed-loop test: a full push from level flight at 216/324/432 kt gives the same pitch rate. Static stability at 15-20° is lower (neutral near 20°), which fits "same or less stability".

**Performance against 0.1.2 (same build otherwise).**

| Test | 0.1.2 + section 1 | 0.1.3 |
|---|---|---|
| Level roll 216 kt, at 0.3/0.5 s (deg/s) | 99/174 | 97/173 |
| +55° limit (18 cases): sag in roll / after, mean / worst | 0.19/0.35°, 0.82/1.37° | 0.20/0.39°, 0.80/1.35° |
| +55° limit: VV roll at 1 s, sideslip | 34.5 deg/s, 7.0/8.8° | 34.0 deg/s, 7.0/8.7° |
| −50° limit | as 0.1.2 | as 0.1.2 |
| Pull-roll from level 158-249 kt: time to 40° AoA, VV roll | 2.00 s, 67.1 deg/s | 2.01 s, 66.3 deg/s |
| 31 release-then-roll cases, roll at 0.5/0.8/1.2 s | 37/57/74 | 41/57/72 |
| Complaint-4 event, 8 plants, sideslip mean / worst | 6.2/8.4° | 5.6/8.0° |
| 0.1.1 flight reversals × 6 plants, roll at 1 s | 11.5 deg/s | 12.3 deg/s |
| 0.1.0 push-overs, time to 0° AoA | 1.65/1.95/1.55/1.35/2.25/2.27 s | 1.65/1.97/1.55/1.30/2.25/2.28 s |

Within the spread between plant variations everywhere; no curve shows a new hitch, spike or retreat.

---

## 3. Lift schedule on the fuselage (Tom 02:23): tried, not used

A nose-up fuselage couple at 16-44° AoA (fore/aft offsets, total lift unchanged), on top of section 2:

| | 0.1.3 | couple 0.05 | couple 0.1 |
|---|---|---|---|
| Stab trim at 25/30/35° | 5.1/10.3/14.8 | 4.2/9.3/13.5 | 3.4/8.1/12.1 |
| Nose-down at 25/30/35° (deg/s²) | −104/−109/−119 | −89/−95/−106 | −75/−82/−94 |
| Release-then-roll, roll at 0.8/1.2 s | 57/72 | 53/70 | 46/65 |
| 01:41 flight push-overs, time to 0° AoA | 1.67 s | 1.71 s | 1.76 s |

A fuselage couple trades trim for nose-down authority one for one, and that authority is what stops the pitch before a roll (complaint 1's situation) and drives push-overs. It fails "same performance", so it isn't in.

---

## 4. Fuel page

- The balance line stays inside the status box's width on two lines (state on the first, `F/A x.x  L/R x.x cm` on the second). The font shrinks to fit rather than spilling past the divider.
- While fuel is moving the line flashes yellow / green at 2 Hz. Held: bright green, or amber if the CG is more than 5 cm fore/aft or 3 cm sideways off.
- The snapping back to stock after a weapon drop is the 0.1.1 bug fixed in 0.1.2.

---

## 5. Settings and scope

- New dev keys (`5. Airframe`): `TwoZoneStabOutStallAoA` 18.6 (0 = 0.1.2), `TwoZoneStabOutDip` 0.6, `TwoZoneStabOutDipWidth` 8, `TwoZoneStabOutRejoin` 30, `TwoZoneStabOutSlopeRef` 0.24. `TwoZoneStabUpwash` 0.24 → 0.3125. All applied at spawn.
- `PairHoldPredict` (law constant, on).
- Defaults revision 2 → 3: your dev file is brought back to the F-35C table once on first start (telemetry stays on), which is what moves the upwash on an existing install.
- F-35C tree only; the Raptor is untouched.
- The DLL still embeds Aryx's three Raptor airfoil curves: not for GitHub as it is.

## 6. Install

Player: `F35C_LightningII_FCS.dll` into `BepInEx\plugins`, replacing 0.1.2. Optional dev add-on: `F35C_LightningII_FCS_Dev.dll` beside it. Respawn the jet after loading (the stab curves are set at spawn).
