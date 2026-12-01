# F-35C Lightning II FCS 0.1.6

Built from 0.1.5. One change: **the AoA limit settings**. Flight behaviour at the default limits is bit-identical to 0.1.5 (bench, full pull and full push: 570 of 570 rows, zero AoA difference).

## The problem

In 0.1.5 the dev settings showed two AoA limit pairs:

- `2. Envelope` → `AoALimitPositive` / `AoALimitNegative`: 65 / 50.
- `0.1 Debug - Airframe test` → `NoTvcAoACapPositive` / `NoTvcAoACapNegative`: 55 / 50.

The F-35C has no nozzles, so the FCS always runs its no-nozzle law. That law used only the `NoTvc…` caps. **`AoALimitPositive` / `Negative` were never read.** The 65 shown was a dead value.

Your 12:19 flight (`F35C_FCS_20261201_121944.csv`) ran at +55 / −50 for its whole 573 s. The authority cap, the asymmetric-load cap and the negative cap each changed exactly once, at engagement, and never again. Your config file now holds 55 / 50 again.

**Note:** BepInEx reads the config file once at game start. Edits made in a text editor while the game runs are ignored until a restart, and any later save from the F1 menu writes the in-memory values back over them. Change settings in F1, or edit the file with the game closed.

## The fix

- **One limit pair.** `AoALimitPositive` and `AoALimitNegative` (dev, `2. Envelope`) are the F-35C's AoA limits. Range 10–90°; they take effect at once.
- **Defaults** are 55 / 50, the benched values, unchanged from what you flew.
- **Retired keys:** `NoTvcAoACapPositive`, `NoTvcAoACapNegative`, `NoTvcThrustAoACapPositive` and `NoTvcThrustAoACapNegative` are removed from the dev file.
- **One-time move:** at first start with 0.1.6, the old `NoTvcAoACapPositive` / `Negative` values carry into `AoALimitPositive` / `Negative`, so the limit you were actually flying stays. On your current file that's 55 / 50. The move is logged once (`one AoA limit pair - ...`). It was checked against a copy of your dev config read with BepInEx's own loader.

## What a higher limit does (bench, full stick held, not flown)

| Full pull, 450 → 200 km/h | Peak AoA |
|---|---|
| Limit 55 (default) | holds 55.0 |
| Limit 65 | 60–61, holds about 60 with a dip to 54.6 as speed bleeds through 250 km/h; **does not reach 65** |
| Limit 80 | 77.6 at about 330 km/h, then sinks to 51 by 155 km/h |

| Full push, 300 km/h, 0.3 throttle | Peak AoA |
|---|---|
| Limit −50 (default) | −50.2 |
| Limit −65 | −60.2 |
| Limit −70 | −61.5 |

The limit no longer stops the jet at 55 / −50. The airframe sets its own ceiling:

- **Positive side:** between about 60 and 62° the airframe is nose-down beyond what the stabs can hold, below where 0.1.5's post-stall pitch couple fades in (62–68°). A 65 limit parks around 60. An 80 limit carries through that band while the speed lasts.
- **Negative side:** the jet stops near −60 to −61.5 (as in 0.1.5's notes, assist off).

**Above 55 / −50 the jet is untested for roll, sideslip and departure.** The 55 / 50 defaults are what the rolls, reversals and the sideslip numbers in 0.1.3–0.1.5 were benched at.

## Files

`Plugin.cs` (limit accessors, bindings, one-time move, retired keys), `f35c_bench.cfg` (embedded defaults: `AoALimitPositive` 55, `AoALimitNegative` revision 2). Native core unchanged; defaults-table revision stays 3.

- `F35C-LightningII-FCS-0.1.6.zip`: plugin.
- `Optional.F35C-LightningII-FCS-0.1.6-Dev.zip`: dev unlock.
- `Source.F35C-LightningII-FCS-0.1.6.zip`: contains Aryx's curves, not for GitHub.
- `meta.json`

Plugin MD5 `18edcb6fec827078f3185e0ed2ed2bae`, 1,602,048 bytes.
