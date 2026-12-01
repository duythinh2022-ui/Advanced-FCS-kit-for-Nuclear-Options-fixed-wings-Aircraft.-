#!/bin/bash
# rp.sh <log tag> <t0> <t1> <out name> [Name=value ...] : game-equivalent replay (flight-calibrated plant, the game's sweep)
L=$1; t0=$2; t1=$3; o=$4; shift 4
cd /home/claude/src/f35c/bench && GAMECSV=/home/claude/work/logs/bt_$o.csv BENCH_DATA=data/f35c_airframe.json dotnet bin/bench.dll replay log=/home/claude/work/logs/F35C_FCS_20261130_$L.csv t0=$t0 t1=$t1 out=/home/claude/work/logs/rp_$o.csv IScaleRoll=1 IScalePitch=1 IScaleYaw=1 FuelFrac=1 MisStab=0.72 MisStabPitch=0.85 MisRud=1 MisWing=1 MisBody=1 SlatAftInSweep=false "$@" 2>&1 | grep -v "^# replay\|BenchSync" | head -3
