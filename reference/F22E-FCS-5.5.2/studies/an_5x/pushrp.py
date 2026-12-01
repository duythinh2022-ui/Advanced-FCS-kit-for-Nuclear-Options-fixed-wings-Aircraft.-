#!/usr/bin/env python3
"""pushrp.py tag...: roughness of replayed push windows (runs/fl551/rp_<t0>_<tag>.csv), bench (_b) and the flight (_g)"""
import sys,glob,pandas as pd,numpy as np
def rv(x,h):
    n=0; ref=x[0]; d=0
    for v in x:
        if d>=0 and v<ref-h: n+=d>0; d=-1; ref=v
        elif d<=0 and v>ref+h: n+=d<0; d=1; ref=v
        elif (d>0 and v>ref) or (d<0 and v<ref): ref=v
    return n
W=sorted(set(f.split('/')[-1].split('_')[1] for f in glob.glob('/home/claude/w/runs/fl551/rp_*_base.csv')),key=float)
for tag in ['game']+sys.argv[1:]:
    out=[]
    for w in W:
        r=pd.read_csv(f'/home/claude/w/runs/fl551/rp_{w}_{"base" if tag=="game" else tag}.csv'); s='_g' if tag=='game' else '_b'
        nz=r['nz'+s].values; q=r['q'+s].values; tv=r['tvc'+s].values
        out.append(f"{w}: nzR {np.abs(np.diff(nz,2)).mean()*100:.2f} qR {np.abs(np.diff(q,2)).mean():.3f} tvcRev {rv(tv,2)} stabRev {rv(r['stabL'+s].values,2)+rv(r['stabR'+s].values,2)} amin {r['alpha'+s].min():.1f} slip {r['beta'+s].abs().max():.1f}")
    print(f"{tag:8s} "+' | '.join(out))
