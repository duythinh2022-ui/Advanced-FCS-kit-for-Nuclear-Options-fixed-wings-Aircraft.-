# F-35C FCS tools

> **Kit note.** These are the scripts as the F-35C releases used them. Most still carry the author's machine paths
> (`/home/claude/...`); edit them before use. `python fcs.py fly f35c <preset>` and `fcs.py data f35c` are the maintained
> front end. The airframe JSON they write is not in the kit (it is built from Aryx's F-22E airframe and the F-35C mod's model).

- `airframe/gen35.py [out.json] [out.cs] [kx= ky= kz= sf= drycut= stab=]`: generates the bench airframe
  (`bench/data/f35c_airframe.json`) and the plugin's `F35CAirframeData.cs` from the F-22E 5.5.2 bench airframe
  (`airframe_cal.json`), the F-35C mod's model (parsed by `parse_model.py` from the mod DLL's embedded
  `F35C.Runtime.F35C.airframe.gz`) and the mass model in `mass35.py` (the mod's `F35CMassAndFuel.Fit`). Paths inside
  the scripts are the ones of the session they were written in; adjust them.
- `bench-tests/`: the comparison scripts used for the 0.1.0 notes. `run.py` holds the two bench locations (this bench and
  the F-22E 5.5.2 bench, the Raptor run with `DisableTVC=true`).
  - `ens.py <jet> [push=1] [ias=..] [tR=..] [thr=..]`: roll at the AoA limit, ensemble (entry speed x roll start x direction).
  - `po.py <jet> [fwd=-1|0]`: push-over from the 55 deg hold. `pull2.py` / `push2.py`: time to the limits.
  - `prev.py`: pitch reversal. `rollt.py`: roll and roll reversal at 1 g and loaded. `cmtab.py`: static pitch balance.
- Build: `build.sh F35C_LightningII.FCS <out.dll>` (embeds the native core and the defaults table made from
  `f35c_bench.cfg`), `DevUnlock/build-dev.sh <out.dll>`, bench: `regen.sh`.
