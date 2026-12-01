#!/bin/bash
# stop.sh <bin> <tag> <rollstart> [Name=value...]  : pitch-released full roll, 450 km/h, cap 36, no TVC
B=$1; tag=$2; st=$3; shift 3
e=$(python3 -c "print($st+3)")
cd $B && BENCH_DATA=$B/data/airframe_cal.json dotnet bin/bench.dll one iasKmh=450 trimT=3 throttle=-1 thr2=1 thr2T=0 "prof=0:1,2:1,2.01:0,9:0" "rprof=0:0,$st:0,$(python3 -c "print($st+0.01)"):1,$e:1,$(python3 -c "print($e+0.01)"):0" hold=$e post=3 DisableTVC=true AoAPos=36 NoTvcAoACapPos=36 NoTvcThrCapPos=36 "$@" csv=/home/claude/w/runs/stop_$tag.csv >/dev/null 2>&1
python3 -W ignore -c "
import pandas as pd;d=pd.read_csv('/home/claude/w/runs/stop_$tag.csv');a=d[d.t>=0]
print('%-28s beta max %5.1f  alpha@rel %4.1f'%('$tag',a.beta.abs().max(),d.iloc[d.t.abs().argmin()].alpha))"
