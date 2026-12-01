# F-35C Lightning II FCS 0.1.4

Built from 0.1.3. **Not flown**: every number below comes from bench replays of the 0.1.3 flight log (`F35C_FCS_20261201_025236.csv`, sixteen 20 s segments). The replay smooths the log's two-decimal stick steps (0.05 s), because they add chatter the real stick doesn't have.

## What changed

**The allocator refines every surface continuously, not just the nozzles.** This is `CoordNewton` mode 2, which the native core already supports. Before, a surface sitting between two effectiveness-table points stayed on a table point whenever neither neighbour beat it. Now it settles where the cost is least.

| Bench, 0.1.3 log | 0.1.3 | 0.1.4 |
|---|---|---|
| Surfaces in chatter trains, % of airborne time | 10.9 % | 10.6 % |
| Chatter trains (≥ 3 reversals, each < 0.2 s apart) | 877 | 836 |

**This is not the chatter fix.** It removes about 4 % of chatter trains. Chatter is far from near-zero.

Nothing else changes in flight: no defaults-table change (revision stays 3) and no config keys added or removed.

## Scorecard, 0.1.3 → 0.1.4 (bench)

Mostly identical. Small differences either way:

- **Better:**
  - Pull-roll sag in the roll: 0.39 → 0.29 s.
  - Pull-roll sideslip: 8.7 → 8.5°.
  - Peak sideslip, 8-case set: max 8.0 → 6.6°.
- **Worse:**
  - Oscillation check (01:41 log, 255–259.6 s): one of four cases has 3 roll swings instead of 2. Mean sideslip 6.9 → 7.3°.
  - Second-log reversal case: 4 → 5 swings, sideslip 8.0 → 9.6°.
  - 6-push test: max pitch-rate retreat 3 → 4.
- **Unchanged:** trim table, level-roll times, push-over times, pure-pull times, reversal times across 6 plants.

## What the chatter work found (for the next version)

Measured on the bench with per-tick re-solves:

- **Ruled out as the main cause:**
  - The incremental (INDI) loop. Its timing is in step (correlation 0.96–0.98), and the model is only 12–23 % optimistic on surface power.
  - The roll plan. Its jerk is smooth.
  - The rate-loop gains. Half gains give the same chatter.
  - The lateral governors. Rate commands taken from the log give the same chatter.
  - The allocator's individual stages, smooth tables, and an effort cost.
- **Allocator response:** a 1 % demand change moves the surfaces about 1.0–1.2× the minimum-norm change. That's physical at these dynamic pressures, not load trading between surfaces.
- **Where the flips come from:** basin flips at the lift peak. For example, Flap_L at t ≈ 19.4 s sits at 34.5° local AoA against a 33.7° peak, with two cost minima (−8 to −10° and +4 to +6°) within 10–20 % of each other. The command leaps 15–25° between them as the demand drifts.
- **The underlying condition:** the demand is past what the surfaces can deliver much of the time. On the 110–130 s segment the allocator misses more than 5 % of the demand on 61–74 % of ticks. That's the condition where the best pose jumps between faces of the reachable set.

### Tried, and left out of 0.1.4

Each of these is in the source behind a test switch that defaults to off. None is a player setting.

| Change | Chatter (baseline 10.9 %) | Why it's out |
|---|---|---|
| Pair fold-split cost | ~ baseline | Splits halve, chatter doesn't move |
| Stall-commit rule, near-hard band | 12.1 % | Pull-backs at the peak go from 6–13 % to 2–5 %, crossings stay at 0.8–1.0/s; needs the C# solve |
| Stall-commit rule, soft band | 11.9–13.8 % | Doubles threshold crossings; needs the C# solve |
| Servo-travel scoring in the scan | 11.6–14.9 % | Worse; needs the C# solve |
| Joint basin solve | 12.7–20.0 % | Worse; needs the C# solve |
| Servo-reach ranges | ≈ 0.1.4 | No gain on top of the refinement |
| Roll-plan jerk limit without the rudder-position link | 10.5 % with the refinement | Law change for 0.1 point |

Next direction: keep the demand inside what the surfaces can deliver now, in the laws and governors. That can ship without rebuilding the native core.

## Files

- `F35C-LightningII-FCS-0.1.4.zip`: the plugin (`F35C_LightningII_FCS.dll`, native core embedded).
- `Optional.F35C-LightningII-FCS-0.1.4-Dev.zip`: dev/debug settings unlock.
- `Source.F35C-LightningII-FCS-0.1.4.zip`: source, bench, tools. It contains Aryx's Raptor curves, so it is not for GitHub.
- `meta.json`

Plugin MD5 `8a09c25d30b129d828b30e3de647defa`, 1,600,000 bytes.
