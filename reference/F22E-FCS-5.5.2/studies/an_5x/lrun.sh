#!/bin/bash
# lrun.sh <events.json> <tag> [Name=value...] : replay each event's window (t-1.5 .. t+3) -> runs/latwin/<tag>/eNNN.csv
ev=$1; tag=$2; shift 2; O=/home/claude/w/runs/latwin/$tag; mkdir -p $O
python3 -c "
import json,sys
for k,e in enumerate(json.load(open('$ev'))): print(k, e['log'].replace(' ','\\\\ '), e['t'])" | while read k log t; do :; done
python3 - "$ev" "$O" "$@" <<'P'
import json,sys,subprocess,os
from concurrent.futures import ThreadPoolExecutor
ev=json.load(open(sys.argv[1])); O=sys.argv[2]; ex=sys.argv[3:]; D0=float(os.environ.get('D0','1.5')); D1=float(os.environ.get('D1','3'))
def run(a):
    k,e=a; subprocess.run(['dotnet','bin/bench.dll','replay','log='+e['log'],f"t0={e['t']-D0}",f"t1={e['t']+D1}",f'out={O}/e{k:03d}.csv']+ex,cwd='/home/claude/w/f22/bench',env=dict(os.environ,BENCH_DATA='/home/claude/w/f22/bench/data/airframe_cal.json'),capture_output=True)
with ThreadPoolExecutor(2) as p: list(p.map(run,enumerate(ev)))
P
