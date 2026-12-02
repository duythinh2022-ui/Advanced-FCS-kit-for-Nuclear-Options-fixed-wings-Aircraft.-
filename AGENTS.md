# AGENTS.md: operating manual for AI models working on this FCS

You are working on a flight control system for the game Nuclear Option (Unity, BepInEx 5 + Harmony plugins, C# 9 on Mono).
This file is the compact, rule-first version of the full manual, `MANUAL.md` (`README.md` is only the short front page;
every "README §N" below means `MANUAL.md` §N). When this file and a source comment disagree, the source is the
truth for *what the code does*; this file is the truth for *how to work on it*. Section numbers like "README §9.1" point into
`MANUAL.md`.

## 1. Orientation (read once)

- **Start with `python fcs.py`** (kit 5.0, README §4.0): it builds plugins (split by default), builds and flies the benches
  with named presets and a plain-English readout, replays logs, runs / compares suites, clones (`fcs.py new`) and checks the
  shared files (`fcs.py check`). The tree scripts underneath still work and are described below.
- Nine complete reference FCS plugins live in `reference/`, forked in this order (each from the one before; the Vortex and
  the J-20B were cloned from the Revoker, the F-35C from the F-22E 5.5.2):
  - `F22E-FCS-5.6.2/Aryx_F22E_StrikeRaptor.FCS/`: modded F-22E, rudders, stabs, flaperons, slats, pitch-only TVC, engine class
    `Turbofan`; the **two-zone coplanar-stab airframe** (`TwoZoneAirframe`, README §24.11; `false` = X2e, §8.15), the
    **horizon-objective allocator** (5.1.x), the **clean-pose allocator** (`AllocatorCleanPoses`, 5.4.0) and the **roll / yaw
    pair-hold governor** with a demand-sized roll reserve (5.5.x), plan landing and the Stability-Assist-off post-stall couple (5.6.0), the release-landing fix (5.6.1) and the aero-chart fix (5.6.2, README F50); `studies/` (excluded from the build); `tools/battery/` (the 5.x batteries).
  - `Ifrit-FCS-1.8.3/Ifrit_KR67.FCS/`: stock KR-67, canted tails = pitch + yaw (no rudders), split decelerons, pitch + roll TVC,
    `Turbojet`; also a canard law for the Multirole MTD variant.
  - `Revoker-FCS-1.8.6/Revoker_FS12.FCS/`: stock FS-12, canards (classified `Stabilator`), one rudder, delta elevons (outer
    `ControlSurface`, inner `HingeFlapEffector`), pitch + yaw TVC, `Turbojet`; poses the EF-2000 Typhoon mod's panels (render only).
  - `Compass-FCS-0.7.3/Compass_TA30.FCS/`: stock T/A-30 trainer, tail slabs, strakes, ailerons + flaps, **no TVC**, fixed-nozzle twin.
  - `Ternion-FCS-0.5.1/Ternion_FS3.FCS/`: Blueprinter FS-3, canards **and** aft elevators (two `Stabilator` pairs, `isCanard`),
    twin rudders, no TVC; `StructureFix`, engine-out zero-thrust match, spin recovery.
  - `Su30-FCS-0.7.3/Su30_VXN.FCS/`: kyleisred's Blueprinter Su-30VXN, canards (pitch-only) + stabs + rudders, canted single-axis
    nozzles (`CantedTvc`), `ThrustLineAtCg`, low-speed TVC roll, measured AoA/g capture, soft AoA limit.
  - `J20B-FCS-0.2.9/J20B_Weilong.FCS/`: Reasonix's J-20B mod, which moves its surfaces with its own `Reasonix.J20.AeroControl`
    (no game `ControlSurface`s): `J20Bridge` drives the mod's hinges from the FCS tick and writes the pose back after the mod's
    step. Canards (pitch-only by default), elevons, all-moving fins, no TVC; core `J20B_FcsCore` = the Revoker's, renamed.
  - `Vortex-FCS-0.8.3/Vortex_FS20.FCS/`: stock FS-20, delta with two elevon pairs, twin rudders, pitch nozzle; **STOVL**
    (README §8.27): lift fan, roll posts, three-bearing swivel nozzle and lift-fan vane box as allocator effectors (`Stovl.cs`,
    game side `SwivelLink.cs` / `StovlHooks.cs`), F-35B-style unified laws, conversion on Flight Assist; since 0.6.x a speed floor
    and LOW HVR T/W cautions (engine damage counted), yaw-pivot hover, one shared thrust budget, `CautionBox.cs`, and the
    reproducible, attested native core (`native/build-repro.sh`, `rust-toolchain.toml`, `.github/workflows/native-core.yml`);
    since 0.6.7 one learned aero model for the STOVL laws; since 0.7.x the **Vortex Family FCS** from the same source
    (`build-family.sh`, `-define:FAMILY_FCS`, `FamilyCompat`, `GeomGate`, the fingerprint `tools/gen_buildinfo.py` with
    `// FAMILY-FP EXCLUDE BEGIN/END` for B-only code: regenerate it, never edit `FcsBuildInfo.cs`).
  - `F35C-FCS-0.1.9/F35C_LightningII.FCS/`: the F-35C Lightning II mod (not the US Jets Pack one): the F-22E 5.5.2 laws on a
    **no-TVC** coplanar-stab jet, the Raptor's aero model scaled onto the mod's parts (`F35CAirframe.cs`, generated
    `F35CAirframeData.cs` from `tools/airframe/gen35.py`), benched defaults embedded from `f35c_bench.cfg` (`F35CDefaults.cs`;
    both build layouts embed it), `PairHoldPredict`, `CoordNewton` 2, one AoA limit pair; cockpit fuel page bridge; the release-landing fix (0.1.8) and the aero-chart fix (0.1.9, README F50). Core =
    the F-22E's bytes as `F35C_FcsCore`; bit for bit the C# twin since 0.1.7 (README F48).
- **What changed since kit 1 (5 Nov) is README §19**, one entry per problem: §19.1–19.7 up to kit 2.0 (push-overs, the F-22E
  airframe, threading, fuel, no-TVC jets), §19.8–19.14 up to kit 3.0 (native core, coupled asymmetric-load check, loaded
  reversals, flying backwards, ground brakes, Su-30 0.2.4–0.6.0), §19.15–19.22 up to kit 4.0 (shared asymmetric-load code,
  engine-out zero-thrust match and recovery thrust, the Vortex), §19.23 kit 4.1 (Vortex 0.5.11–0.6.2), §19.24 kit 5.0 (every jet
  to 26 Nov, the J-20B, the split build), §19.25 kit 5.1 (F-22E 5.1.1 → 5.5.2), §19.26 kit 5.2 (F-22E 5.6.0, the F-35C 0.1.7), §19.27 kit 5.2.1 (F-22E 5.6.2, F-35C 0.1.9). Read the relevant part before touching any of those.
- **The asymmetric-load system is meant to be one shared file** (`AsymShared.cs` + `AsymCap.cs` + `CoupledCap.cs`, README §2.19):
  the same text on every jet but the namespace line; per-jet behaviour only through `Plugin` settings. Check with
  `python fcs.py check`. **Kit 5.2 state (README F45):** `AsymCap.cs` and `CoupledCap.cs` are identical on all nine, but
  `AsymShared.cs` has drifted into six texts (Compass / Ternion / Su-30 / J-20B share one; F-22E, Ifrit, Revoker, Vortex, F-35C
  each their own). Don't copy one jet's text over another's without benching both; merge by moving each difference behind a setting.
- **Every jet carries a native (Rust) core** `<Jet>_FcsCore` (`native/fcs_core/`, exports `f22e_fcs_` / `ifr_fcs_` / `rev_fcs_` /
  `cmp_fcs_` / `tern_fcs_` / `su30_fcs_`; the Vortex's `Vortex_FcsCore` keeps the Revoker's `rev_fcs_` exports): the allocator's solve, the surface-table grid kernels and the coupled check's LP.
  **Kit 5.0: shipped as a separate file by default** (`<Lib>.dll` beside the plugin DLL; NOMM lists the plain C# DLL). With
  `UNIFIED=1` it is embedded (`native/prebuilt/<Lib>.dll` as a resource, extracted to `BepInEx/cache/<Lib>/<sha16>/`). The loader
  tries embedded, then the loose file, then runs C#; ABI number check and self-tests against the C# twins at load (README §2.18,
  §15.1, `native/README.md`).
- Each tree = plugin source + `DevUnlock/` + `bench/` (offline 6-DOF sim that compiles the real FCS sources against stubs) +
  `build.sh` (real DLL) + `bench.sh` (bench front end) + `native/` (Rust core, prebuilt DLL, `verify/` game-runtime checks) +
  `release-notes/`.
- The source in this kit is the releases' source; with `UNIFIED=1` it is meant to rebuild the shipped release DLLs byte for byte
  (checked for every jet up to kit 4.1; kit 5.2.1 re-checked the F-22E 5.6.2 and F-35C 0.1.9, the others not since, README §17 —
  run `fcs.py build <jet> --unified --check <release DLL>` before relying on it; the source order is the file system's, F49). Keep it that way unless a change is intended.
- `docs/MODULE_MAP.md` gives every file a layer: LAW, MODEL, AERO, SYSTEM, GLUE, EXTRA, and how far each jet moved from its
  parent. `docs/CONFIG_REFERENCE.md` lists all 737 config keys with the nine jets' defaults. Regenerate both with
  `tools/gen_*.py` after changing sources.
- README Part IV: §21 is a control theory primer (AoA, static margin, PID limits, velocity-vector roll, INDI, allocation,
  capture); §22 the workflow every change went through and the tools; §23 the caveats of porting by hand; §24 airframe aerodynamics recommendations (margin, surfaces,
  strakes, thrust line, ground; §24.11 F-22-style coplanar stabs and their stability margin). If a user is new to
  flight control, point them to §21 before explaining code.
- `NO-FCS-Kit-Manual.pdf` is built from `MANUAL.md` by `tools/build_manual_pdf.py` (pandoc + Playwright Chromium). Rebuild it
  whenever MANUAL.md changes, or the two will disagree. Never build it from the short `README.md`.

- Why it exists: the game's stock `ControlsFilter.FlyByWire` is a pitch-rate PID with an open-loop g target, a soft AoA
  limiter that never pushes the nose down, a fixed-rate body-axis roll loop and a yaw-rate damper, driving fixed surface
  mixing with no stall, saturation or damage awareness (README §1, read from the game's IL).

## 2. Architecture in 12 lines

1. `Hooks.FilterPrefix` (prefix on `ControlsFilter.Filter`) → `Registry.GetOrCreate` → `FcsController.Tick(inputs, flightAssist)` → `VmcApply`. Returning false replaces stock FBW.
2. `Tick`: mass props → air data **at the CG** → effector tables (`eff.Evaluate`) → INDI filters → authority reads → allocator weights/costs → envelope & damage sweeps → mode → stick shaping → `PitchLaw` → `LateralLaw` (+`PushPlanStep`) → INDI moment request + clamps → `alloc.Solve` → `capEst.Step` (since 3.0.4 kicked to a worker, joined at the top of the next tick) → telemetry (captured on the main thread, written by a background thread).
3. INDI: M_req = Σ Mnow + I·(ν − ω̇_f), ω̇_f filtered with `IndiTau` 0.04 s. Unmodelled airframe effects cancel; only effector models must be right.
4. Allocator: box-constrained Gauss–Newton/LM over every `Effector`'s moment table; costs μ, λ (scaled by `regScale` ∝ q̄²), pair (sym/anti), fight (roll/pitch groups), budget (nozzles), stall windows, reach pass + two-horizon pick (`reachTau` 0.1 s).
5. `Effector`: `min/max/lo/hi/now/cmd/rate`, grid `M[N]` (x roll, y pitch, z yaw, aero frame), `Mnow`, `SetLiveNode` (live point as a table node for roll/yaw).
6. `SurfaceEffector`: game plate equation at the surface's local AoA across its travel; stall/reversal-aware; stabs use a monotone pitch column (`linearPitch`); flaperons/ailerons/rudders `noPitch` unless a feature says otherwise; camber/stagger/downwash mirrored.
7. Pitch law: default `GAndPitchRate` (rate where full g is out of reach, g where in reach), released stick = zero-rate hold, AoA/g limits, kinematic capture, low-thrust cap, protection with `StickCancelsLimit`.
8. Lateral law: velocity-vector (stability-axis) roll, coupled axis past `CoupledAxisAoA` 36°, sideslip loop, roll/yaw ceilings from live authority; flying backwards the roll share is |cos α| (`ReversedFlowNoseAxis`, `LatAxisAlpha()`).
9. Governor = capacity estimator (measured + committed within 0.15 s + allocator probe, per axis and side, read next tick) + consumers: trade (`PullRollTrade` 0.7), steady-rate cap (`RollPaceRateBlend`, `RollStopSideslip`), pace window (allocator unmet), released-stop yaw brake, push plan (`PushPlanK0/K`, `PushoverSideslip`; F-22E floor `PushOverMinRate` 23, `PushPlanRise` 40), push governor (sweep cap faded in 5→15 °/s of roll, body-rate floor, 3.1.7 hand-off switches), fin-loss devices.
10. Damage: asymmetric-load AoA cap (coupled check `CoupledCap.cs`: LP for flight-path roll left each way with load and pitch held; off on the F-22E), yaw health, yaw-target clamp, decelerons, fin-loss cap, engine-out/damaged caps, thrust match, VMC, fuel balance/trim.
11. Output: surfaces via `Hooks.SurfacePostfix` (`ControlSurface.UpdateJobFields`), nozzles via engine transpiler/prefix hooks, hinged parts moved directly by the FCS.
12. Glue: `Registry.IsF22` = "is this my aircraft" (historical name), `MpPolicy` host checks, `FcsApi` discovery contract (`ApiId "duythinh2022.fcs"`), `Telemetry` CSV.

## 3. Hard rules (binding; they come from the author's flight testing)

1. **No on-top fixes.** Do not add a special-case device, gate or "if manoeuvre X then" branch for a symptom. Find the cause and
   change the model or the single device that owns it. If asked "is this an on-top fix?", answer honestly.
2. **Measured state over schedules.** No new gain schedules keyed on AoA/IAS for authority; read authority from the models and
   measurements. Feel tuning that is deliberate is allowed only when the user asks for it.
3. **Count everything on the sideslip axis at every AoA.** Any capacity, limit or clamp that sums yaw sources must include every
   effector (all surfaces, every TVC kind, splits, hinged surfaces, canards) and consider passive terms. Score on
   Mz·cos α − Mx·sin α. Never let a `Group()`-style function return "ignored" for a lateral effector.
4. **The governor slows the commanded rate only,** never roll acceleration/deceleration. Low–mid AoA: slow the velocity-vector
   roll. High AoA: slow the pitch. Gravity-induced sideslip is the only acceptable failure. Releasing an axis must stop that axis.
5. **A positive pitch command with the stick full forward is a hitch.** Not acceptable at any size.
6. **Never read a measured quantity where the logic means a command** (caused the uneven low-IAS roll).
7. **Never judge saturation against a target already clamped to the reach** (hid VMC saturation).
8. **Every allocator cost term:** units consistent with the error term (scale with q̄² where the error does), an explicit state
   where it must not act, and a test with a deliberately wrong model.
9. **Game aero changes and FCS models must mirror each other** (stagger table, camber host + K, downwash, lift shape).
10. **Don't change the user's tuning values** (player-file governor keys, envelope, gains) unless asked. If a default must
    change for existing users, implement a one-time migration ("dev migration") and say so.
11. **Versioning:** law change → minor bump; fix / telemetry / cleanup → patch bump. Update `FcsStandalonePlugin.Version`.
12. **Never overstate verification.** Report "compiled", "bench-only" or "flown", with numbers. Bench numbers are relative.
    The bench approximates the game and may not be accurate; the kit 3.1 releases (12 Nov) were flown and passed in game by the
    author; later releases (kit 4.0–5.1, 13–30 Nov) give their own flight status in their notes (F-22E 5.1.1 was flown on 26 Nov;
    5.5.2 was flown on 30 Nov and found acceptable; F-22E 5.6.0 and F-35C 0.1.6 were flown on 1 Dec and found acceptable (F-35C 0.1.7 flies the same with the core on); F-22E 5.6.2 and F-35C 0.1.9 (kit 5.2.1) are not flown yet; most others are bench-tested only), and where the bench and the game disagree, the game is the reference (README §17).
13. **Judge the response curve on every manoeuvre** (Tom, 6 Nov): instant response, smooth rate, no spike, hitch, sudden
    slow-down, chatter or hesitation. Run the curve-quality checks (F-22E `bench/an/curveq.py`, README §10.3) and look at the
    time histories, not only peaks.
14. **Roll-coupled bench cases are chaotic.** Use 5-member ensembles (entry speed ±0.1/0.2 %, or a gain ×0.999…1.001) before
    calling a regression or an improvement.
15. **Threading must not change the flying.** Anything moved off the main thread must be byte-identical with its Dev switch on
    and off; never touch a Unity object off the main thread; worker copies must copy every field and every per-tick allocator
    setting (the Ifrit port's bug); the main thread always takes part (README §2.16).
16. **Airframe or FCS?** Decide with a fit to the game's own accelerations before changing either, and say which one a fix is in.
    An airframe change can remove something a limit spends (F-22E X2 removed the nose-down the coupling roll limit pays from).
17. **Gate on the state a rule is for, never on a symptom or a `Mathf.Sign(0)`** (+1 in Unity): F-22E 3.0.2, Compass 0.1.8,
    Ternion 0.1.12. Fade over a band instead of switching at a threshold the state can hover around (F-22E 3.1.6).
18. **Harmony prefixes from other mods run too.** HarmonyX runs every prefix even after one returns false. If two can do the
    same work (fuel draw), split into "modify at Priority.First" and "act at Priority.Last only if `__runOriginal`".
19. **The native core must stay the C# twin, bit for bit on the bench.** Any change to code a core routine mirrors (allocator
    solve, `Effector.MAt`, `SurfaceEffector.Eval*`, camber/airfoil reads, the sweep's capacity loop, the coupled LP) is made in
    `native/fcs_core/src/*.rs` expression for expression (same order, same float/double conversions, no FMA, no maths library
    except `atan2` as C# writes it). New shared field → bump the ABI on both sides. Pass mark: `bench.sh suite` identical with
    `NativeAllocator=0` and with `NativeAllocatorCheck=2` (0 differences). In the game, Mono's `-O=-float32` means C# and Rust
    differ in the last bits; that is expected and not a reason to change either.
20. **A model inside the FCS counts only what the allocator will really fly** (coupled LP: attached-flow surfaces, the
    allocator's own stab-peak rule, nozzles as columns when they move). Compare the LP's mix with the flown mix (`CplDebug`).
21. **A roll reversal is one acceleration** from the stick flip to the new rate; any limit on it lives inside the reversal
    branch, never in a block after it (F-22E 4.1.1).
22. **Flying backwards, stick and pedals point the nose** (Tom, 12 Nov, every jet): roll share |cos α|, yaw sin α, one axis.
23. **Config revisions are bound before `MigrateOldConfig`** (it clears unbound keys and saves; Su-30 0.3.4).
24. **Optional-mod lookups** (Tom, 19 Nov; Vortex 0.5.11, a tester lost 360 → 10 fps): never in a per-frame or hot path;
    cache misses as well as hits (a miss is final once the chainloader is done); no `AccessTools.TypeByName` for an optional
    mod's type (each assembly's `GetType(name, false)` instead); handle the mod being absent. Open: every jet's `VentType` /
    `ResponderType` still use a one-time `TypeByName` (MANUAL F44); fix at each jet's next release.
25. **A term added to a law goes into that law's rate command,** inside its AoA envelope and rate budget, never added after it
    (Vortex 0.5.23).
26. **Shared logic stays shared** (Tom, 17 Nov): one text on every jet; a per-jet number for an airframe reason is a per-jet
    setting, never a fork of the shared code (README F45).
27. **Twitchy, jerky or hesitant effector motion is fixed in the laws** (Tom, 25 Nov): never slower actuators or more damping.
28. **No extra latches, gates or added logic** (Tom, 25 Nov): fix at the source so the FCS just follows the command.
29. **Acceptance of a targeted fix** (Tom, 26 Nov): replaying his flight log on the bench comes out the same as the previous
    version everywhere except the problem cases; there the problem is gone and only the traded performance is worse; and the
    result must not depend on the bench's CG / mass calibration (the FCS must absorb CG differences).
30. **Ship two files** (kit 5.0): main C# DLL + `<Lib>.dll` beside it; the unified DLL is the optional build. Never make a
    release that only works with the core present.


## 4. Procedures

### 4.1 Port to a new aircraft (README §7)
1. `python3 tools/new_airframe.py --from <closest reference> --out <dir> --ns <Ns.FCS> --title ... --short ... --file-prefix ... --prefab ... --match ...`
   Pick: rudders + stabs → f22e; no rudders / roll TVC / splits → ifrit; canards / delta / single fin / yaw TVC / hinged → revoker;
   no TVC, conventional tail, strakes → compass; two pitch pairs, Blueprinter jet, no-TVC twin engine-out → ternion; canted or
   single-axis nozzles, thrust line off the CG → su30; STOVL / a lift system → vortex; **coplanar stabs (F-22 / F-35 style) →
   f22e** (README §24.11); a mod that moves its own surfaces → clone revoker and port the J-20B's `J20Bridge` pattern (the clone
   tool does not take `--from j20b`); a no-TVC coplanar-stab jet → f22e and read the F-35C tree for what changed (the tool
   does not take `--from f35c`); unsure → revoker or a later fork. `python fcs.py new` asks the questions. `--prefab` is optional (match by
   aircraftName only). Reset the source jet's `*Revision` migration keys in the clone.
2. Open `<dir>/PORT_TODO.md`; work it top to bottom. Order: aircraft match → `Classify` → constructor effector list and minimum
   count → `Registry.EnsureSetup` (keep only intended airframe changes; fix the completeness check) → envelope defaults
   (start conservative) → aero mirrors (rewrite name maps or disable) → `CapacityEstimator.Group` (six-group version) → every
   `SurfaceKind.Rudder` / `rudderAuth` / `yawHealth` use → engine hooks (`Turbojet` vs `Turbofan`) → airbrake/ground config →
   per-jet governor constants → telemetry column names. Keep `FcsApi` and `MpPolicy`.
3. Build the bench model (§4.3), then `bash bench.sh build` and the bring-up cases (README §7.5).
4. Build the real DLL (§4.5). Fly with `Telemetry` on, replay the log on the bench, calibrate, then tune.

### 4.2 Add an effector type (README §9.1.2)
Subclass `Effector` (constructor: `name, min, max, lo, hi, regNorm, mu, lam, AllocGrid(N)`; `Evaluate`: `active, now, rate,
lo/hi`, every `M[i]`, `Mnow`, via the game's force equation at local flow and `ToAero`) → add to `effs` in the constructor →
write its output into the game (surface hook, engine hook, or drive the transform yourself and take ownership from the game
component) → add to `CapacityEstimator.Group` → add it to every yaw/roll source loop that should count it (search the
controller) → telemetry columns → plant support in the bench → suite A/B.

### 4.3 Bench model of a new aircraft (README §9.2)
Extract the airframe JSON (mod: cut `UnityFS` bundle from the mod DLL → `bench/extract/dump_mbs.py`, `extract_mbs.py`,
`extract2.py`, `extract_hulls.py`, `extract_damage.py`; stock: `bench/calib/stock_extract.py <Prefab> <out.json>` after fixing its
`D` path) → `BENCH_DATA=<json>` → `dotnet bench/bin/bench.dll info` → add a branch in `bench/sim/Airframe.cs` for the root
name (surface order, part names, mass defaults, which setup to apply) → make the plant apply the same airframe changes as
`Registry.EnsureSetup` → calibrate with `eqerr` against a flight log (fix root causes first, then few named factors, hold out a
log). **Check that the poser actually posed every surface** (the Su-30 `eqerr` matched none for days, README §9.2.4).
Blueprinter jets: `extract_ternion.py` / `extract_su30.py` + `build_json.py`; check part names (`Names.Canon`), transform
parents (`StructureFix`) and scripts living outside the `Aircraft` hierarchy. Never publish an airframe file extracted from
someone else's mod (the F-22E, Ternion and Su-30 files are not in this kit).

### 4.4 Change the law
1. Reproduce the reported behaviour on the bench first (`bench.sh replay <log> <t0> <t1> <out>`; `pinPitch=1` to isolate the
   lateral axis). If the bench can't reproduce a flight problem, find out why and upgrade the bench before changing the law.
2. Make the change; keep a temporary `internal static bool` switch while benching so A/B runs are one command; delete the
   switch before release.
3. `bash bench.sh build`; `bash bench.sh suite base` vs `suite new` (or `Name=value` on one build); `bash bench.sh diff base new`.
4. Re-run flagged cases with several samples (altitude 1500/1510/1490/1520 or entry speed ±3–4 km/h) before calling a
   difference real; null-perturbation noise is ~0.5° of sideslip; some cases are bistable.
5. Replays of the motivating log events: a before → after table.
6. "Without trade-offs" = no suite case or replay metric worse beyond noise. If there are trade-offs, list every one.
7. Release note: what, why, user quote, bench tables, status (compiled / bench-only / flown), install info.

### 4.5 Build the real DLL
`python fcs.py build <jet> [--unified] [--check <release DLL>]` (any OS; finds csc and the game via `fcs.py setup --game` /
`NO_GAME`; writes the DLLs, sha256s and release zips to `out/`). By hand: `NO_GAME=<game> bash build.sh <plugin folder>
<out>/<AssemblyName>.dll` gives the **split** layout (the DLL plus `<Lib>.dll` copied beside it); `UNIFIED=1` embeds the core
(that is what reproduces the releases byte for byte). The assembly name is taken from the output file name: use exactly the
release name (`Aryx_F22E_StrikeRaptor_FCS.dll`, `Ifrit_KR67_FCS.dll`, `Revoker_FS12_FCS.dll`, `Compass_TA30_FCS.dll`,
`Ternion_FS3_FCS.dll`, `Su30_VXN_FCS.dll`, `Vortex_FS20_FCS.dll`, `J20B_Weilong_FCS.dll`, or your namespace with `.` → `_`; the
Vortex also references Rewired_Core, Unity.TextMeshPro and the UI / UIModule / TextRenderingModule / InputLegacyModule
assemblies, and regenerates `FcsBuildInfo.cs` first). Source dir: the **plugin folder**. The Vortex Family FCS:
`bash build-family.sh <out dir>`. The Dev DLL is compiled from `DevUnlock/FcsDevPlugin.cs` directly (`fcs.py build` does it).

### 4.5b Change or rebuild the native core (README §15.3)
`bash native/build.sh linux` (bench `.so`; `bench.sh build` does it) and `bash native/build.sh` (game DLL; needs Rust with the
`x86_64-pc-windows-gnu` target, or Ubuntu rustc-1.97 + rust-1.97-src with build-std, and mingw-w64 gcc). Copy the new DLL into
`native/prebuilt/`, rebuild the plugin, run the identity suites (rule 19) and, if you can, `native/verify/` under Wine with the
game's `mono-2.0-bdwgc.dll` (`jetcheck`, `multicheck`). Ship the core you tested (two builds differ in time-stamp bytes).
Vortex (0.6.2) and anything cloned from it: the shipped core is the reproducible build, `bash native/build-repro.sh` (pinned
`rust-toolchain.toml`, no time stamp, paths remapped; CI builds twice, attests and checks `native/prebuilt/`); commit its output
as `native/prebuilt/<Lib>.dll`. Offline, rustup cannot fetch the pinned toolchain: run the bench build with
`RUSTUP_TOOLCHAIN=stable` (any installed 1.97).

### 4.5c Lateral-law or asymmetric-load change: extra bench sets
The suite has no loaded reversal and no tail slide. Also run `bench/an/loadrev.sh` (88 loaded reversals / roll spam),
`bench/an/asymmat.sh` (and `asymnotvc.sh` on TVC jets; Ternion `negload.sh`; Su-30 `stopmat.sh`), and `bench/an/revflow_jet.py`
for anything past 90° AoA. Ground changes: `bench/groundsim/` and the bench's `gyaw` take-off mode.

### 4.6 Refactor / cleanup / performance work
Must be **byte-identical** on the bench suite and replays. Reordering floating-point sums, float↔double, fewer iterations,
early exits, coarser grids, cross-tick caching with tolerance, or probing less often are **not** behaviour-identical; they go
through §4.4 as law changes.

## 5. Where things are (search by name; line numbers drift)

| Need | Look for |
|---|---|
| aircraft match | `Registry.IsF22` |
| one-time airframe changes | `Registry.EnsureSetup` |
| surface roles | `FcsController.Classify` |
| effector list, pairs, costs | `public FcsController(Aircraft aircraft)` |
| per-tick order | `FcsController.Tick` |
| pitch law / lateral law / push plan | `PitchLaw`, `LateralLaw`, `PushPlanStep` |
| envelope sweeps | `ComputeEnvelope`, `AuthCapStep`, `AsymStep`, `YawHealthStep` |
| engine out | `VmcApply`, `ThrustMatchApply`, `EngineOutAoACap` (with `EngineOutZeroThrust` off), zero-thrust match `EngineOutZeroThrust` / `EngineOutMatchAoA`, `ZeroThrustPlanned()`, `EngSplitOut()`, recovery `EngineOutRecoverThrust` / `EngineOutRecoverUse` (F-22E, Su-30) |
| shared asymmetric-load code | `AsymShared.cs` (`AsymSweepPoint`, `CplSolve`, `AsymStep`, `AuthCapStep`, `FuelTrimStep`, `DamageGateStep`, `AsymGate`), `tools/asym_shared/checkshared.py` |
| STOVL (Vortex) | `Stovl.cs` (`StovlSystem`, `CtolW`, TRC, thrust fit, vanes), `SwivelLink` (game's `SwivelDuctSystem` by reflection), `StovlHooks`, `ReleaseGuard`, `ThrottleDetent`, `HudThrottle`, `HudShipMatch`, `CautionBox`; config section `9. STOVL`; bench `stovl` mode (`bench/sim/StovlTest.cs`, `BenchStovl.cs`) |
| allocator | `Allocator.Solve`, `axisWeight`, `fightK`, `pitchFightK`, `ReachPass`, `TwoHorizon`, `regScale` |
| capacity | `CapacityEstimator.Step`, `Group`, `capZeP/N`, `capTrZeP/N`, gains `CapGain*` (F-22E) / `GainZ`,`GainX` (stock) |
| effector table / live node | `Effector.MAt`, `Effector.SetLiveNode`, `SurfaceEffector.Evaluate`, `AnchorLateral` |
| aero mirrors | `StallStagger.TableFor`, `StallStaggerJobs.SchedulePrefix`, `Camber.HostOf`, `CamberForce`, `Downwash` |
| config keys | `Plugin.Init` (`cfg.Bind` = player file, `dev.Bind` = Dev file) |
| Harmony patches | `Plugin.ApplyPatches`, `MpPolicy.Install` |
| output to game | `Hooks.SurfacePostfix`, `Hooks.Turbojet*`/`Turbofan*`, `FlapSystem` |
| telemetry | `WriteHeader`, `CaptureRow` / `FinishRow`, `TelemetryRow`, `Telemetry` |
| native core | `FcsNative` (load, cache, ABI, self-tests), `Allocator.NativeSolve`, `SurfaceEffector.GridMomentsNative` / `GridRangeNative`, `CoupledCap` native LP; dev switches `NativeAllocator` (0 C# / 1 auto / 2 native), `NativeAllocatorCheck`, `NativeTables`, `NativeSweep`, `NativeCoupledCap`, `SweepGridCache`, `CplGridCache`, `CplOneSide` |
| asymmetric-load limit | `CoupledCap.cs` (LP, `FindTop`), `AsymCoupledCheck`, `AsymCoupledReserveMax` / `...NoTvc`, `CplAttachedOnly`, `CplNoTvc`, `CplNoTvNeutral`, `CplNegAlways`, `AsymThrustCgLoad`, `AsymPitchMarginIasRef`, `CplDebug` / `CplDbgT`; Su-30 `AsymStopTime`, `CplKnee`, `AsymAoAWeight` |
| loaded reversal / backwards | `RevOneAccel`, `RevLoadRamp` (roll trajectory's reversal branch); `ReversedFlowNoseAxis`, `LatAxisAlpha()` |
| ground brakes | `GroundIndiBrake`, `GroundIndiBrakeMax`, `GroundIndiLightNoseHold`, `GroundPedalBrake`, `LandingGear` prefix in `Hooks` |
| threading | `EstimatorJob`, `ParallelFcs` (`FcsPool.Helpers`, `IndexFork`, `Claimable`, `EffectorMirror`), `EvalGather` / `EvalCompute`, `SwGather`, `TickStats` |
| push-over | `PushPlanStep`, `PushOverMinRate`, `PushPlanRise`, push governor (`PushGov*`, `SweepFloorPushMin`), 3.1.7 statics (`PushPlanDoneOpen`, `SweepSideKept`, `PushNoRetreat`, `PushPlanThrough`, ...) |
| F-22E airframe X2e | `BodyLift.Interp` / `Sched` / `BuildCharts`, `ForeLiftSchedule`, `AftLiftSchedule`, `StabilatorStallAoA`, `AirframeRevision` |
| F-22E two-zone airframe (default) | `TwoZoneAirframe`, `TwoZoneStabStallAoA` / `TwoZoneStabCLScale`, `TwoZoneStabUpwash`, `StabOutFrac`, `TwoZoneLowAoAUnstable`, `TwoZoneLiftRefit`, `TwoZoneSlatAftGain`, `FinBlanking` / `FinBlankAoA0/1`, `Downwash.ApplyOut`, `AirfoilScaleForce`; slats `SlatAero`, `SlatForce`, `SlatEffector`, `SlatPhysics`; static check `bench cmsweep` |
| F-22E allocator 5.x | `Allocator.HorizonPick`, `HorizonObjective`, `CrossesFold`, `PairAllocator` (off), the 2.42 two-horizon rule; native ABI 5101000 |
| F-22E clean poses / governor 5.3–5.5 | `CleanAlloc` (`AllocatorCleanPoses`: `pitchFightSign` 0 = two-sided, `StabMoveCost` / `WingMoveCost`, `RetireParkSplit`), `RollGovTotalReserve` (estimator pitch probe), `GovDemand*` (demand-sized roll reserve, 5.5.1), `PairHold*` (roll / yaw pair hold, 5.5.0); telemetry `pairHoldR/Y`, `govCoup`, `govNoz`, `govSurf` |
| J-20B bridge | `J20Bridge` (hinges of `Reasonix.J20.AeroControl`, pose written back in a postfix on the mod's step), `MassLayout004`, `WingVortex`; bench `J20Test`, `stubs/J20.cs` |
| Vortex Family | `FamilyCompat`, `GeomGate` / `GeomGateData`, `FcsBuildInfo` (generated), `FcsVersion`, `build-family.sh`, `tools/gen_buildinfo.py` |
| front door / kit tools | `fcs.py` (build, bench, fly, replay, suite, compare, summary, data, new, check, doctor), `tools/maint/import_release.py` |
| fuel hook | `UseFuelScalePrefix` (Priority.First), `UseFuelPrefix` (Priority.Last) |
| no-TVC / damage (Compass lineage) | `noVecJet`, `StickBypass`, `CoupNoTvcAlways`, `StabRollGovernor`, `AsymPitchBias`, `AsymDamageGate`, `AsymCapBrake`, `AsymCapGapTighten`, `VmcPredict`, `LiveAuthCap` |
| Ternion / Su-30 specifics | `StructureFix`, `EngineOutZeroThrust`, `SpinRecovery`, `EngineOutSlipTrim`; `CantedTvc`, `ThrustLine`, `Names.Canon`, `LowSpeedTvcRoll`, `CaptureMeasured`, `SoftAoALimit`, `FuelCgHold` |
| bench static overrides | `bench/sim/Program.cs` `ApplySets` (Plugin, FcsController, Allocator, SurfaceEffector, Airframe, Plant, CapacityEstimator, ...) |

## 6. Known per-jet differences that bite when copying code between jets

- F-22E `CapacityEstimator.Group` drops non-`SurfaceEffector`s (−1); the stock jets' six-group version counts everything. Copy the stock one for any new jet with non-surface lateral effectors.
- F-22E has no `SlipFrameAlloc` (it regressed there); both stock jets run it on.
- `RevSim` (forward-model rate cap) exists on the stock jets but is **off**; they use the F-22E 3.0.0 reversal-swing rate cap.
- `PushPlanK0/K`: F-22E 0 / 0.028, Ifrit 9.6 / 0.0144, Revoker 40 / 0. They are fits, not constants.
- `RollStopSideslip` F-22E 4, Ifrit 6, Revoker 6, Compass 6, Ternion 6, Su-30 10, Vortex 4; `RollPaceRateBlend` 0.408 / 0.4 / 0.65 /
  0.65 / 0.45 / 0.4 / 0.408; `PushoverSideslip` −1 / 8 / 8 / 8 / 8 / 8 / −1.
- F-22E only: `PushOverMinRate` 23 and the "just go" push parts on. The Ifrit has them ported but **off** (its rule: no more
  sideslip than 0.15.0); the Ifrit 0.17.0 hand-off switches are on.
- F-22E only: the X2e fore/aft lift schedule and stab peak 36°. Refit with `studies/x2_study_kit/scripts/fitsched.py`, never
  hand-edit the knots.
- Ifrit only: `TvcYawOffload` (yaw outranks pitch when unmet; nozzles take the pitch off the tails), `yawEffs` with a synthetic tail-yaw effector.
- Revoker only: `ElevonPitch`, `ElevonStallStagger` (26 knee-preserving / 45), `CanardAttachedWindow`, `TrailingEdgeBrakeConfig`, `VisualHinge`.
- Compass / Ternion / Su-30: no `NoTvcAoACap*` on a `noVecJet`; the stick never cancels the AoA limit without pitch TVC.
- Su-30: canards pitch-only (`CanardSymmetricOnly`), `TradeCapTau` 0.45 (nozzle transit), part names via `Names.Canon`.
- Bench namespaces: every bench compiles the synced FCS copy in `Aryx_F22E_StrikeRaptor.FCS` and renames `Turbojet` → `Turbofan` (stubs). Sync scripts: F-22E `bench/sync.sh` (+ `regen.sh`, which rewrites `bench/stubs/Plugin.cs`), Ifrit `bench/isync.sh`, Revoker / Compass / Ternion / Su-30 / Vortex `bench/rsync.sh`. Single runs: F-22E `bench.sh one`, the rest `bench.sh fly`; Vortex STOVL `dotnet bench/bin/bench.dll stovl ...`.
- Asymmetric-load share `AsymCoupledReserveMax`: F-22E 0.7 (check **off**: `AsymCoupledCheck` false, README §8.23), Ifrit 0.75,
  Revoker 0.7, Compass 0.75, Su-30 0.8, Vortex 0.7; the Ternion (the first port) uses `AsymLateralReserve` 0.35 capped at
  `AsymResMaxFrac` 0.8 instead; `...NoTvc` 0.8. Su-30 only: `AsymStopTime` 0.8, `CplKnee`, `StopHardOnReversal`,
  `SoftPitchHold`, `GyroRollTrade`, `HighAoAPitchBump`, `FlaperonFlapSchedule`. Ifrit only: `MpoFreeRoll`.
- `MaxPitchRate`: 60 on the F-22E, Revoker (1.4.1), Su-30 (0.5.7) and Vortex; 48 elsewhere. Su-30 AoA limits +80 / −75 (0.6.1).
- F-22E mains: `differentialBrakeFactor` −1 on both (no stock differential braking); stock jets −1 / +1.
- Clones: `tools/new_airframe.py` renames the native library (`<FilePrefix>_FcsCore`) in sources, build scripts and Cargo
  files, and renames `native/prebuilt/<Lib>.dll`. Two FCS mods must never share a core name (each binds its own by module name).
- F-22E only (5.x): the two-zone coplanar-stab airframe (on), the horizon-objective allocator, slats as effectors; no-TVC AoA caps
  55 / 50 honoured exactly as set (4.8.10). Keep `TwoZoneAirframe` and the schedules together: the fore / aft schedules are
  refitted for it (fit with the study kit's scripts, never by hand).
- J-20B only: everything goes through `J20Bridge`; without the J-20B mod the FCS stays idle. Its bench flies only from a
  `j20_airframe.json` (the `"j20"` block stands in for the mod's surface system). Its crate builds `Revoker_FcsCore`; the
  plugin imports `J20B_FcsCore` (the bench copies the name, README F47).
- F-35C only: `DisableTVC` fixed on (the no-nozzle law always runs); the settings a player gets are the embedded table laid
  over the code defaults once per `F35CDefaults.Revision` (bump it when the table changes); `PairHoldPredict`; the four 0.1.4
  chatter experiments (`StallCommitK`, `FoldSplitK`, `GridHorizonT`, `SmoothTables`) send the allocator to C# when on.
- Aero charts (README F50): when the game's chart table grows, every jet checks that its own charts are intact before re-adding
  them: the seven stock-lineage jets compare every value (`OwnChartsIntact`, since kit 3.1), the F-22E (5.6.2) and F-35C (0.1.9)
  four sample values per chart. Before those two releases they re-added on any length change, which ping-ponged between them.
- STOVL exists for one lift system only (the Vortex's). No reference jet exists for other lift systems, swing wings, tailless
  designs, propeller aircraft, thrust reversers or 3+ engines (README §24.10). Treat a port to one of those as new law work,
  and say so to the user.
- Vortex only (Tom's choices): `SlipCreditFade` (loaded-roll sideslip in the allocator, 0.3.4; not ported to the other six on
  purpose), the two-way pair link `sidx` in `Allocator` (0.4.5: the other six still use the one-way `pidx` in
  `StabSplitMode` / `GroupRoll`, README F40), the F-22E's lateral governor margins (0.3.14), AoA limit 24° while STOVL is active.
- Engine out: zero-thrust match on the Ternion, Compass (0.6.0), Ifrit, Su-30, F-22E; recovery thrust on the Su-30 and F-22E only
  (not the Ifrit; the Compass has no nozzles); single-engine Revoker / Vortex have `EngineOutZeroThrust` as a constant `false`.
- Airframe files not in the kit: Ifrit, Revoker, Compass, Vortex (stock-game data; the Vortex also `vortex_systems.json`), F-22E (Aryx), Ternion (someone else's blueprint), Su-30 (kyleisred), J-20B (Reasonix), F-35C (Aryx's model on the F-35C mod's). `python fcs.py data <jet>` says how to make each. Every bench builds but needs `BENCH_DATA` (and `BENCH_DMG`) to fly.
- Known stock-bench bugs (README §10.7): `IfritTest.Defaults()` overrides drag relief / stagger / LERX; Buffed `ThrustScale` / `DragScale` not applied on the Ifrit / Revoker (and `DragScale` on the Ternion) bench paths; no turbofan altitude lapse on the F-22E / Ternion benches. Fix before quoting performance numbers.

## 7. Reporting format the author expects
- Plain language, technical terms kept with a short plain-English explanation.
- Quantitative: tables of before → after with units; name the log and time stamp of each event.
- State status explicitly: compiled / bench-only / flown; md5 of anything installed. Remind the user to update the version in
  their mod manager (a modpack has rolled DLLs back).
- Say what is still open. Don't call a partial fix fixed.
