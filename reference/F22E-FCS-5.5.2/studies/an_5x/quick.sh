#!/bin/bash
# quick.sh <tag> [Name=value...] : cork set + entry case + idle pull-release TVC on/off, compared with 5.2.0 / 5.4.2
tag=$1; shift
cd /home/claude/w/f22/bench/an && export BENCH_DIR=/home/claude/w/f22/bench REG_S=/home/claude/w/f22/bench/out BENCH_DATA=/home/claude/w/f22/bench/data/airframe_cal.json; S=$REG_S
rm -rf $S/cork/$tag; python3 corkentry.py $BENCH_DIR $tag "$@" 2>&1 | grep -v Warn > $S/out_cork_$tag.txt
cd /home/claude/w/f22/bench; dotnet bin/bench.dll one iasKmh=470 trimT=3 throttle=-1 thr2=0.5 thr2T=0 prof=0:1,0.8:1,0.85:0,8:0 rprof=0:0,0.8:0,0.85:1,4.8:1,4.85:0 hold=4.8 post=1.5 DisableTVC=false "$@" csv=/home/claude/w/runs/v_$tag.csv >/dev/null 2>&1 || echo ABORT
cd /home/claude/w/runs; bash /home/claude/w/tools/p36.sh ${tag} "$@" >/dev/null 2>&1 & bash /home/claude/w/tools/p36.sh ${tag}off DisableTVC=true "$@" >/dev/null 2>&1 & wait
python3 -W ignore - $tag <<'P'
import pandas as pd, re, numpy as np, sys
tag=sys.argv[1]
O='/home/claude/w/f22/bench/out/'
def rs(t):
    L=open(f'{O}out_cork_{t}.txt').read().splitlines(); i=[j for j,l in enumerate(L) if l.strip().startswith('case')][0]; hdr=L[i].split(); rows=[]
    for l in L[i+1:]:
        p=l.split()
        if len(p)<len(hdr): continue
        n=len(hdr)-1; rows.append([' '.join(p[:-n])]+[float(v) if re.match(r'^-?[\d.]+$',v) else v for v in p[-n:]])
    return pd.DataFrame(rows,columns=hdr)
a=rs('s_old')
c=rs(tag); m=a.merge(c,on='case',suffixes=('_0','_2')); ds=m.beta_2-m.beta_0
print(f"cork {tag:10s} slip mean {m.beta_0.mean():.2f} -> {m.beta_2.mean():.2f} worse>1: {(ds>1).sum()} better>1: {(ds<-1).sum()} worst {ds.max():+.1f} max {m.beta_2.max():.1f} | mean roll {m.mean_0.mean():.1f} -> {m.mean_2.mean():.1f} | pkEarly {m.pkEarly_0.mean():.1f} -> {m.pkEarly_2.mean():.1f} | dip {m.dip_0.mean():.1f} -> {m.dip_2.mean():.1f} | pAt2s {m.pAt2s_0.mean():.1f} -> {m.pAt2s_2.mean():.1f}")
def rv(v):
    dv=np.diff(v); return int(((dv[1:]*dv[:-1]<0)&(np.abs(dv[1:])>3)&(np.abs(dv[:-1])>3)).sum())
for k,n in (('c5','5.2.0'),('c0','5.4.2'),(tag,tag)):
    d=pd.read_csv(f'v_{k}.csv'); d['tp']=d.t+4.8; r=d[(d.tp>=0.8)&(d.tp<4.8)]; man=d[(d.tp>=0.8)]; e=d[(d.tp>=0.8)&(d.tp<2.2)]
    print(f"entry {n:10s} roll mean {r.pS.abs().mean():6.1f} onset {e[e.pS.abs()>=40].tp.min()-0.85:4.2f} | slip {man.beta.abs().max():4.1f} | p-pCmd max {(e.p-e.pCmd).max():5.1f} | rev {rv(r.sLraw.values)+rv(r.sRraw.values)}")
for k,n in (('b0','5.2.0 TVC on'),('C1false','5.4.2 TVC on'),(tag,tag),('c0','5.2.0 TVC off'),('C1true','5.4.2 TVC off'),(tag+'off',tag+' off')):
    d=pd.read_csv(f't_{k}.csv'); s=d[(d.t>0)&(d.t<=2.5)]; r=d[(d.t>=-2.9)&(d.t<=0)]
    print(f"idle pull-release {n:14s} roll {r.p.mean():5.1f} p@stop {d[(d.t>-0.05)&(d.t<0.02)].p.mean():5.1f} stop slip {s.beta.abs().max():5.1f} stop time {s[s.p.abs()<5].t.min():4.2f} rev {rv(d.sLraw.values)+rv(d.sRraw.values)}")
P
