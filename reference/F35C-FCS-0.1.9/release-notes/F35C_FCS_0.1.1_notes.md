# F-35C Lightning II FCS 0.1.1

1 Dec 2026. For the F-35C Lightning II mod 2.0.0 (`local.f35c.lightning2`). Replaces 0.1.0.
Answers Tom's 30 Nov 23:15 list and the 23:22 note on the slats, from the three logs of 23:01, 23:07 and 23:10.

**What is verified and how.** Everything here compiles into the plugin. The control-law and airframe changes were run on the bench. Nothing in 0.1.1 has been flown. The model pose changes, the cockpit fuel page and the ground-brake behaviour cannot be run outside the game at all: they are compiled only.

**Bottom line on the handling complaints.** The speedbrake, flaperon travel, drag relief, slat layout and fuel page are done. Of the four handling complaints, 0.1.1 fixes none outright: the logs gave the cause of each, one cause is removed (the roll limit's slow ramp), and the build carries five new log columns that the next flight needs to pin down the main open one. Details in section 2.

---

## 1. What changed

| # | Tom's item | 0.1.1 | Status |
|---|---|---|---|
| 7 | Flaperons back to ±30 | `FlaperonRange` 35 → 30, both pairs | bench |
| 9 | Extra high-AoA drag relief to 10 % | `HiAoADragRelief` 0.25 → 0.10 (30° start, 45° peak unchanged, still one force along the flight path with no moment) | bench |
| 5 | Ground brake: flaperons not at full travel, inner pair on the old flaps | `GroundAeroBrakeFlaperon` 20 → 30 (full travel). The high-lift devices now stow with the ground brake instead of deploying with it, which takes the 15° low-speed droop off the inner pair: both pairs stand at +30. The leading-edge flaps stow with them. | compiled |
| 6 | In the air only the rudders deploy | The model takes the Raptor's speedbrake pose, read from Aryx's prefab (eight airbrake components): outer flaperons 15° up, inner flaperons 15° down, both rudders toed 15°. As on the Raptor it is the model's pose; the drag is the airbrake's own force, unchanged (4.8 × the area scale). On the ground the flaperon part fades out so both pairs show the full +30. | compiled |
| slats | Outer segment should be this airframe's, not the mean of Raptor stations 2-3 | Two leading-edge flaps a side in the control laws: the inner one in front of the inner wing panel, the outer one in front of the mid and tip panels as one surface. Four effectors instead of six; the model's two segments show exactly those two. | bench |
| 8 | Fuel page to show fuel balancing | Each of the eight boxes is now one real tank, filled to that tank's own level and labelled with the kg in it; a box's frame turns cyan while the balancer moves fuel through it. A line under the status box reads `CG BAL HOLD / XFER / OFF` and how far the whole-jet CG is from where the balancer holds it (cm fore/aft and left/right). | compiled |
| 1 | Roll slow during pitch braking | The pull-roll trade's roll limit no longer follows other limits down (section 2.1). | bench: no change in the replayed case, see 2.1 |
| - | Diagnostics | Log columns `swAftN, slatNd, aftY, tradePs, tradeTgt` (section 2.2) | bench |

Box to tank on the fuel page: top = centre fuselage; the pair below = wing roots; the tall outer pair = inner wing, forward tanks; the tall centre pair = inner wing, rear tanks; bottom = rear fuselage plus the two tail tanks.

**Settings on first start.** Defaults revision 1 → 2: the dev settings file is brought back to the F-35C table once (telemetry stays on). The three changed values are in that file, so this is what moves them on an existing install.

---

## 2. The handling complaints: what the logs show

### 2.1 Roll slow while the pitch rate is being braked, then a jump (item 1)

Clearest case: 23:10 log, 53.5 s. 245 kt, 39° AoA, pitch released from a 50 deg/s pull, full left roll.

- Roll rate reached 33 deg/s in 0.2 s, **sat at 31-35 deg/s for 0.4 s** while the pitch rate came down 37 → 6 deg/s, then built at about 80 deg/s per second to 105 deg/s.
- Cause of the plateau: the left stabilator. It was at +19° holding the pull and had to get to −24° for the pitch brake plus the roll: 43° of travel at the 100 deg/s actuator rate, 0.43 s. At 39° AoA the flaperons make almost no roll (the wing is stalled; in the 7 g case below, ±15° of flaperon was worth 17-29 deg/s² against 500 for the stabs), so the roll waits for that stab.
- A second thing was limiting the roll target in the same window, and this one is a defect: the pull-roll trade's limit had been dragged to the floor by the coupling limit during the pull (no roll stick, so by design the roll gets none of the reserve), and it then let the roll back in at its release rate of 120 deg/s per second from 30 deg/s, with no trade in force. Fixed in 0.1.1: the trade's limit follows the roll limit in force only while the trade is asking.
- Honest effect of that fix: on the bench replay of this case the roll curve is the same with and without it (−14, −26, −32, −33, −35, −35, −38, −48, −60 deg/s at 0.1 s steps; the game −18, −33, −35, −32, −33, −41, −46, −53, −62). The stab's travel is the tighter limit here. The fix matters where the stabs are not the limit (lower AoA, where the flaperons work).

Not fixed: the plateau itself. It is actuator travel. The options are an airframe one (faster stabilator actuators) or a law one (start the stab toward the brake pose before the stick is released), and neither is in 0.1.1.

### 2.2 The bench did not match the game, and why that matters for items 2 and 3

The FCS plans every AoA capture and pitch reversal from a swept table of the nose-down authority it will have. In the game that table is missing one term: the nose-down the leading-edge flaps can add by drooping past their schedule.

- 23:10 log, 91.0 s, 332 kt, 15-25° AoA: swept margin 225-244 deg/s² in the game, 317 on the bench. Planned braking for the capture: 116 in the game, 235 on the bench.
- With that one term switched off on the bench, the bench reads the game's numbers across 4-21° AoA (176/171, 224/219, 259/261, 320/319, 234/228 deg/s²).
- The force itself is real in the game: the flight data fits the model with it (pitch error 8.7 deg/s² rms with it, 25.2 without, on the samples where the flaps were more than 4° off schedule).

So in the game the FCS has been planning with about 100 deg/s² less nose-down than the jet has at 330 kt (it scales with speed squared: about 35 at 195 kt). Consequences seen in the logs: in a rolling pull the planned braking falls to its 4 deg/s² floor and the AoA rise is held to 10-14 deg/s; pitch reversals are planned softer than the jet can fly. This is the most likely reason item 2 (pitch reversal at high AoA not responsive) felt worse than my 0.1.0 bench numbers said, and it means **the 0.1.0 pitch numbers I gave you were from a bench that was more optimistic than the game.**

I could not find why the term is missing in the game from the code and logs alone; the same code and settings produce it on the bench. 0.1.1 logs the pieces: `swAftN` (how many parts the sweep counts as slat-coupled), `aftY` (their pitch moment at the jet's AoA) and `slatNd` (the term itself). One flight with telemetry on settles which factor is zero.

All bench results in these notes are with that term off (game-equivalent), and with the plant refitted to the three logs: inertia as the hull gives it (the Raptor's 1.12 / 1.24 / 1.13 factors removed), differential stabilator 0.72 of the computed force, symmetric 0.85, rudders 1.0.

### 2.3 The "bang bang" event (item 4)

23:10 log, 91.4-96.5 s. Full aft at 332 kt, 6-7.8 g, AoA 21 → 40°; full left roll, then full right at 92.6 s.

- Sideslip +12.8° → −10.6° → +8.6° → −9.1° → +5.3° at 0.75 Hz, roll rate swinging −30 to +111 deg/s, AoA dipping 41 → 34°.
- All eight surfaces ran stop to stop at their rate limit for three cycles (the stabs ±30, flaperons ±20-33, rudders ±35). The 0.67 s a surface needs for 70° of travel is half the oscillation period: this is a rate-limit oscillation, the control loop asking for more than the actuators can deliver in time.
- How it started: the roll command went from −66 to 0 deg/s in 0.4 s. The yaw that has to go with it asked 150-270 deg/s² against a capacity of 90-140, and the rudders needed 0.58 s to cross from −23° to +35°. Yaw rate stayed at −40 to −50 deg/s while the roll stopped, which is 30-40 deg/s of sideslip growth. The roll also overshot its command by 30 deg/s.
- What kept it going: at 36-40° AoA and that speed the jet's own sideslip oscillation needs about 220 deg/s² to hold at 10°, more than the yaw control has, and the lateral governor cut and released the roll command in step with it.

The corrected bench reproduces a milder version (sideslip 5-8°, three roll swings; the game 12.8° and more).

**0.1.1 does not fix this.** Eight replays of the event with the plant varied (stab strength, inertia, fuel, rudder strength): 0.1.0 settings mean peak sideslip 5.0°, 0.1.1 5.5°, both with 2-5 roll swings. No difference.

One finding worth your decision, not changed in the build: the same eight replays against `RollStopSideslip` (your player setting, 6 since 5.5.2):

| RollStopSideslip | mean / worst peak sideslip | roll swings per case |
|---|---|---|
| 2.5 | 6.8° / 8.8° | 5-8 |
| 4 | 5.2° / 6.4° | 3-5 |
| 6 (now) | 5.5° / 7.9° | 2-4 |
| 9 | 3.5° / 4.4° | 1-3 |
| 13 | 6.8° / 10.6° | 2-4 |

Tighter is worse, which says the governor's own cut-and-release is feeding the swing in this corner. But over all six roll reversals in your logs the difference between 6 and 9 is small (peak sideslip 3.0° vs 2.8°, roll swings 3.2 vs 2.5, bank gained in 3.6 s 86° vs 79°), so I left it at 6. The root fix is in how the governor paces a roll stop against rudder travel, and that is not done.

### 2.4 Push-overs (item 3)

23:10 log, 99.7 s: full forward from 54° AoA at 155 kt with full right roll held.

- Slow start: nose-down authority at the limit at that speed is 18-20 deg/s², so the 23 deg/s pitch-up rate took 1.0 s to stop. That part is the airframe.
- The hitch: passing +6° to −12° AoA the pitch rate went −42 → −24 → −39 deg/s and the roll rate 67 → 6.5 → 60 deg/s. The roll plus the AoA sweep needed 38 deg/s² of yaw; the capacity that way was 13-18 because the left rudder was already at its −35° stop. The governor cut the pitch-rate command (−52 → −24 deg/s) and the roll command (48 → 17 deg/s) together, then restored both.

Not fixed in 0.1.1. Same root as 2.3: yaw running out and the governor's cut and restore.

---

## 3. Bench results for 0.1.1 (game-equivalent bench, section 2.2)

Limit-hold roll (full stick held at the AoA limit, full roll for 2 s), 18 cases at +55°, 8 at −50°. Mean / worst.

| | AoA lost in the roll | AoA lost after release | sideslip | velocity-vector roll at 1 s |
|---|---|---|---|---|
| +55°, 0.1.0 settings | 0.18° / 0.30° | 0.69° / 1.04° | 5.2° / 6.4° | 37.1 deg/s (min 25.1) |
| +55°, 0.1.1 | 0.09° / 0.17° | 0.67° / 0.98° | 6.3° / 8.7° | 30.9 deg/s (min 20.9) |
| −50°, 0.1.0 settings | 0.24° / 0.42° | 0.54° / 0.82° | 0.9° / 1.2° | 31.6 deg/s |
| −50°, 0.1.1 | 0.23° / 0.43° | 0.44° / 0.70° | 0.8° / 1.3° | 30.2 deg/s |

The roll and sideslip change at +55° is the drag relief: with 10 % instead of 25 % the jet is 12-15 kt slower when the roll starts (122-207 kt against 134-222). Reverting each change alone: relief back to 25 % gives 36.0 deg/s and 5.5°; flaperons back to ±35 gives 32.1; the slat pairing gives 31.0 (no effect).

Against the "zero AoA sag" requirement: 0.09-0.23° mean in the roll, up to 1.0° after the roll is released at +55°. Not zero.

---

## 4. Other findings from the flight data

- The slats' roll effect is about 40 % stronger in the game than in the FCS's model (fits as a coupling gain of 0.77 against the 0.55 the model uses, the same at every AoA band from 5° to 55°). Its pitch effect fits slightly weaker. The FCS therefore under-reads how much roll a slat move makes. Not corrected in 0.1.1.
- I told you mid-session that the game airframe differed from the model in roll at mid AoA. That was wrong: my comparison tool was posing the slats symmetrically. With each slat posed from the log the roll model fits (slope 1.01).
- The log's attach line lists the stabs as ±30; the travel in use is +35 / −30 as specified (the line prints one number).

---

## 5. Files

- `F35C-LightningII-FCS-0.1.1.zip` : `F35C_LightningII_FCS.dll` for `BepInEx/plugins`
- `Optional.F35C-LightningII-FCS-0.1.1-Dev.zip` : the dev unlock (needed for the log)
- `Source.F35C-LightningII-FCS-0.1.1.zip` : source, bench, tools (`tools/log-tools`: the replay and scoring scripts used above)

The DLL still embeds Aryx's three Raptor airfoil curves and the bench data derives from his airframe: not for GitHub as it is.

Shared-code note: the trade-limit fix (2.1) is in law code the F-22E FCS shares. It is in the F-35C tree only; the Raptor is untouched.
