# Airframe data not included

This FCS flies F-35C Lightning II, which belongs to a third-party mod (the F-35C Lightning II mod, `F35C_LightningII.dll`). Its airframe files come out of that work, so they are not
published with the kit.

Files the bench expects: `f35c_airframe.json` in `../data/`, made by `tools/airframe/gen35.py` from the F-22E bench airframe and the mod's own model (`F35C.Runtime.F35C.airframe.gz` inside the mod DLL).

Make them from your own copy of the game / mod with the extraction scripts in this folder (MANUAL §9.2), or run
`python fcs.py data <jet>` from the kit's root for the step-by-step. Without them the bench still **builds**;
`fly`, `suite` and `replay` need the files (or `BENCH_DATA` / `BENCH_DMG` pointing at them).
