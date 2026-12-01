#!/usr/bin/env python3
"""jit.py <tag> [<tag>...]: actual surface chatter over the repro sets vs 5.2.0 (old).
turn = direction reversal with both adjacent steps > 0.3 deg (includes ordinary turning points in transients)
zig  = two reversals on consecutive ticks (a period-2 zigzag of at least 3 steps), each step > TH deg (default 0.2)"""
import sys,glob,numpy as np,pandas as pd,os
S=['stabL','stabR','flapL','flapR','ailL','ailR','rudL','rudR','tvc']; TH=float(os.environ.get('TH','0.2'))
def turn(v,th=0.3):
    dv=np.diff(v); return int(((dv[1:]*dv[:-1]<0)&(np.abs(dv[1:])>th)&(np.abs(dv[:-1])>th)).sum())
def zig(v,th):
    dv=np.diff(v); r=(dv[1:]*dv[:-1]<0)&(np.abs(dv[1:])>th)&(np.abs(dv[:-1])>th); return int((r[1:]&r[:-1]).sum())
sets=os.environ.get('SETS','prel,prelon,grel,grelon').split(',')
for tag in ['old']+sys.argv[1:]:
    out=[]
    for st in sets:
        tz={s:0 for s in S}; tt=0
        for f in glob.glob(f'/home/claude/w/runs/{st}_{tag}/*.csv'):
            d=pd.read_csv(f,usecols=S)
            for s in S: tz[s]+=zig(d[s].values,TH); tt+=turn(d[s].values)
        out.append(f"{st} zig {sum(tz.values())} (stab {tz['stabL']+tz['stabR']} wing {tz['flapL']+tz['flapR']+tz['ailL']+tz['ailR']} rud {tz['rudL']+tz['rudR']} tvc {tz['tvc']}) turn {tt}")
    print(f"{tag:6s} "+' | '.join(out))
