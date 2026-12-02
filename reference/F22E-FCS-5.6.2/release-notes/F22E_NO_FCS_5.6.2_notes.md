# F-22E Strike Raptor FCS 5.6.2

1 Dec 2026. Built from 5.6.1. One fix: the FPS drop after ejecting from one jet and spawning in another. **Not tested in game yet**: the cause is read from your 22:56 session log, and the fix is checked by building and by a model of the chart array (the bench does not run the game's aero job).

## Cause

Every FCS plugin appends its own lift and drag curves to the game's single aero-chart array, which the aero job reads every physics tick. Each plugin decided "the game regenerated the array, my charts are gone" whenever the array's **length** changed. But another FCS plugin appending its charts also changes the length.

So with two jets of different FCS plugins alive together (the jet you ejected from, still in the world, and the new one), the two plugins took turns: one appended its charts, the other saw a new length, forgot its own and appended again, and so on. That happened every physics tick, each time copying the whole array, which kept growing. Your 23:03 log shows the first 16 rounds, F-22E and F-35C alternating, charts 72 → 208 (the log stops after 8 per plugin). It ran until the abandoned jet was removed from the world.

## Fix

A chart is now forgotten only if it is really gone: past the end of the array, or holding different values than the plugin wrote (four sample values per chart are kept and compared). Another plugin appending copies ours unchanged, so they stay where they are.

Model of two plugins over 300 ticks: old rule, 300 rebuilds each and 108 M floats copied; new rule, 1 rebuild each plus 1 after the game regenerates the charts, 35 k floats copied.

`StallStaggerJobs.cs` only. Flight laws unchanged from 5.6.1.

## Not fixed here

The same code is in all your other FCS mods (Ifrit, Revoker, Compass, Ternion, Su-30, J-20B, Vortex, F-35E). Any two of those, or one of them with a 5.6.1-or-older Raptor / 0.1.8-or-older F-35C, still ping-pong while their jets are alive together, including AI jets in a mission. The F-35C has this fix in 0.1.9.
