# F-35C Lightning II FCS 0.1.7

1 Dec 2026. Built from 0.1.6. One fix: **the C# allocator is again the native core's exact twin.** Nothing changes in flight: with
the native core (the default, `NativeAllocator 2`) every bench case flies byte-identical to 0.1.6.

## The problem (found assembling NO FCS Kit 5.2, kit finding F48)

- With `NativeAllocatorCheck = 2` (every solve run both ways and compared) the 7th solve of every bench case came out different,
  and the core switched itself off for the session.
- A native run and a C# run (`NativeAllocator = 0`) of the same case differed from the trim phase on, by at most 0.002° of AoA
  and 0.005 °/s of roll rate on a pull-roll.
- The table kernels, the asymmetric-load sweep and the coupled-check LP were bit-identical. Only the allocator's solve differed.

## The cause

0.1.4 added `GridScore` (the per-surface grid scan, so `GridHorizonT` can score a deflection by its travel). It scored a table
node through `e.MAt(c)`, the interpolated table at the node's deflection. The F-22E's scan and the native core read the node's
own entry, `e.M[i]`. In exact arithmetic these are the same number. In floats, the interpolation can land on the neighbouring
segment at t ≈ 1 and differ in the last bit, which can tip a near-tie in the scan.

## The fix

`GridScore` takes the node's index when it scores a node (the node scan and the two neighbours of the parabolic refinement) and
then uses `e.M[node]`. Points between nodes, and the `GridHorizonT` path, are unchanged. `Allocator.cs`, one function and three
call sites. Native core unchanged.

## Bench checks

| Check | Result |
|---|---|
| `NativeAllocatorCheck = 2`, 7 presets (pull, roll, pull-roll, reversal, stop, push-over, corkscrew) | 27,239 solves, 27,239 identical, 0 fallbacks |
| Native run vs C# run (`NativeAllocator = 0`), same 7 presets | identical, except the two C#-only tally columns `aReachKick` / `aReachUsed` |
| 0.1.7 native vs 0.1.6 native, same 7 presets | byte-identical flight data |

**Not flown** (the default flight is the same as 0.1.6's by construction and on the bench).

## Install

Same files and layout as 0.1.6. No config change.
