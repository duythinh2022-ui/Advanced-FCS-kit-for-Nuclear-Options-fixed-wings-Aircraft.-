#!/bin/bash
# usage: build-dev.sh <out.dll>   (the dev/debug unlock plugin: an empty BepInEx plugin)
G="${NO_GAME:-/home/claude/game/Nuclear Option}"; M="${NO_MANAGED:-$G/NuclearOption_Data/Managed}"; B="${NO_BEPINEX_CORE:-$G/BepInEx/core}"   # kit: NO_GAME as in ../build.sh
CSC=${CSC:-$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll /usr/share/dotnet/sdk/*/Roslyn/bincore/csc.dll "$HOME"/.dotnet/sdk/*/Roslyn/bincore/csc.dll 2>/dev/null | head -1)}
dotnet "$CSC" -nologo -noconfig -nostdlib+ -target:library -langversion:9.0 -optimize+ -deterministic -out:"$1" \
 -r:"$M/mscorlib.dll" -r:"$M/System.dll" -r:"$M/System.Core.dll" -r:"$M/netstandard.dll" -r:"$M/UnityEngine.CoreModule.dll" -r:"$M/UnityEngine.dll" -r:"$B/BepInEx.dll" \
 "$(dirname "$0")/FcsDevPlugin.cs"
