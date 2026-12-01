# F-22E Strike Raptor FCS 5.2.1: roll pitch on the surfaces only (dev key, off by default)

Base: 5.2.0. Tom (30 Nov): "can u build 5.2.1 with an option that even with tvc on, roll from the control surfaces never generate un commanded pitch moment like when tvc is off in the dev dll".

**Status:** built, bench-checked, installed. **Not flown.**

**With default settings 5.2.1 flies exactly like 5.2.0:** bench output is byte-identical with the key off. The game log gets one new column, `rpsoPin`.

## The option
`RollPitchSurfacesOnly` (Dev, `4. Gains`, default **false**, takes effect at once).

**With TVC off,** the surfaces must balance in pitch whatever they do for the roll. They all move at the same servo rates, so a roll leaves the pitch alone.

**With TVC on, normally,** the allocator lets the nozzles cover the roll's pitch moment. For example, a stab goes trailing-edge down for roll and the nozzles go nose-down against it. The nozzles follow at their own pace. The existing limits on this (`RollTvcBudget`, `RollPitchPriority`) fade out above about 14–26° AoA, at high thrust, and in protection.

**With the key on:**
- **When it applies:** while any roll or yaw is commanded, plus 0.5 s after. This is the same lateral activity `RollTvcBudget` uses.
- **What the nozzles do:** they are pinned for the whole allocation to the position this tick's pitch demand alone would give them. That is a second allocator solve with roll and yaw demand at zero and the stabs on the attached side of their peak, the same as the `RollTvcBudget` anchor.
- **What the nozzles still do:** every commanded pitch change. That covers pull, push, the AoA limit and capture braking, and the INDI pitch target, which includes the roll's inertial pitch-up.
- **What the surfaces must do:** balance only the roll's own aerodynamic pitch moment.
- **It is a pin, not a cost.** Where the surfaces can't balance it, roll rate gives, as with TVC off. There is no AoA, thrust or protection fade.
- **Telemetry:** `rpsoPin` is the pinned nozzle angle in degrees, or −99 when the nozzles are free.

Changed: `FcsController` (`SurfacesOnlyRollPitchPin` / `Unpin`, called around the main allocation), `Plugin.cs` (key) and `Registry.cs` (log line). No Rust core or ABI change; the native core is the same as 5.2.0's (3629970b…).

## Bench (CG 0 unless noted, 29.2 t, TVC on; key off vs on)

**Native vs C# with the key on:** identical CSV. **Key off vs 5.2.0:** identical CSV.

**What the nozzles do in a reversal** (450 km/h, half aft, throttle 0.6): nozzle angle during the reversal is −13.5 / −14.0° with the key off and −3.0 / +0.1° with it on.

**Pitch at roll entry at the AoA cap** (battery reversal at the 30° cap; AoA peak above the cap at onset, deg):

| CG | Off | On |
|---|---|---|
| −5 cm | +0.66 | −0.13 |
| 0 | +1.05 | −0.08 |

To do this, the inside stab now goes trailing-edge down for the roll (−36 to −37° from trim at onset, against +11 to +13 with the key off). The surfaces carry the roll's pitch themselves.

**Roll-reversal set** (300/450/600 km/h × 1 g / half aft / full aft × throttle 1 / 0.6; pull settled before the roll; max |q − q_cmd| during the roll, deg/s):
- **Mostly within ±1 deg/s.**
- **Worse:**
  - half aft, 450 km/h, throttle 0.6: 4.2 → 8.0;
  - 1 g, 450 km/h, throttle 1: 3.1 → 4.7;
  - 1 g, 300 km/h, throttle 1: 2.3 → 4.2.
- **Better:**
  - half aft, 600 km/h, throttle 1: 8.6 → 5.3;
  - 1 g, 300 km/h, throttle 0.6: 2.8 → 1.7.
- **TVC off on the same set** is also within about ±1.5 of TVC on in most cases. The bench doesn't show a large TVC-specific roll pitch disturbance to remove.

**Battery** (3 CGs):
- Roll rates the same or higher (proll36 139 → 147 and 138 → 146 deg/s at CG 0 / +5 cm).
- Sideslip mixed, moving 1–2° either way in most rows. Larger changes:
  - prolls36 at CG 0: 1.7 → 5.4;
  - prolls36 at CG +5 cm: 2.2 → 7.3;
  - push45 at CG 0: 11.4 → 8.2;
  - rev36 at CG +5 cm: 4.4 → 2.2.

**CPU:** one extra allocator solve per tick while rolling. A roll-heavy bench run took +3 % wall time (process-level, coarse).

## Not verified
- **Not flown.**
- The bench doesn't reproduce mid-AoA roll well (correlation about 0 with logs, `claude/F22E_bench_recal_and_yaw_reach_2026-11-27.md`). The flight A/B is the real test. The key takes effect at once, so one sortie can do both.

## Files (`C:\Games\NO mods\F22E-FCS-5.2.1-release`)
- `F22E-StrikeRaptor-FCS-5.2.1.zip`: player install (DLL plus meta.json).
- `Optional.F22E-StrikeRaptor-FCS-5.2.1-Dev.zip`: dev unlock, unchanged.
- `F22E_FCS_5.2.1_src.zip`, `F22E_FCS_5.2.1_src_bench_tools.zip`, `F22E_521_vs_520.diff`.
- DLL sha256 f527d9f99360ea3b421403551b8e010e996da03b188f07f7ce0d2261655d3f23.

**Installed:** `BepInEx\plugins\Aryx_F22E_StrikeRaptor_FCS.dll` (where 5.2.0 now sits). 5.2.0 is kept beside it as `Aryx_F22E_StrikeRaptor_FCS.dll.5.2.0.bak`. `LogOutput.log` should show `F-22E 5.2.1 yaw plan preview off, roll pitch on surfaces only off`.
