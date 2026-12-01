#!/usr/bin/env python3
"""twitch2.py <tag>...: visible twitches of the ACTUAL surfaces over the repro sets vs 5.2.0 (old).
twitch = the surface leaves and comes back by at least PROM deg (default 1.0) within W ticks (default 6 = 0.1 s): a spike, not a manoeuvre."""
import sys,glob,os,numpy as np,pandas as pd
S=['stabL','stabR','flapL','flapR','ailL','ailR','rudL','rudR','tvc']; PROM=float(os.environ.get('PROM','1.0')); W=int(os.environ.get('W','6'))
def tw(v):
    n=len(v); c=0; i=1
    while i<n-1:
        lo=max(0,i-W); hi=min(n,i+W+1); x=v[i]
        l=v[lo:i]; r=v[i+1:hi]
        if len(l) and len(r):
            if x-l.min()>=PROM and x-r.min()>=PROM and x>=l.max() and x>=r.max(): c+=1; i+=W; continue
            if l.max()-x>=PROM and r.max()-x>=PROM and x<=l.min() and x<=r.min(): c+=1; i+=W; continue
        i+=1
    return c
sets=os.environ.get('SETS','prel,prelon,grel,grelon').split(',')
for tag in ['old']+sys.argv[1:]:
    out=[]
    for st in sets:
        t={s:0 for s in S}
        for f in glob.glob(f'/home/claude/w/runs/{st}_{tag}/*.csv'):
            d=pd.read_csv(f,usecols=S)
            for s in S: t[s]+=tw(d[s].values)
        out.append(f"{st} {sum(t.values())} (stab {t['stabL']+t['stabR']} wing {t['flapL']+t['flapR']+t['ailL']+t['ailR']} rud {t['rudL']+t['rudR']} tvc {t['tvc']})")
    print(f"{tag:6s} "+' | '.join(out))
