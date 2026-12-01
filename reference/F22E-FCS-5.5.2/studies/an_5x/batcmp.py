#!/usr/bin/env python3
"""batcmp.py <tag>... : battery mid CG (runs/<tag>_{on,off}_0.0), velocity-roll angle while stick held, sideslip, pitch error, vs 5.2.0 (gold/gnew)"""
import sys,glob,numpy as np,pandas as pd
def bat(tag,md):
    base={'on':'gold','off':'gnew'}[md] if tag=='520' else tag
    rows=[]
    for f in sorted(glob.glob(f'/home/claude/w/runs/{base}_{md}_0.0/*.csv')):
        d=pd.read_csv(f); B=d[d.sr.abs()>0.5]; dt=np.median(np.diff(d.t))
        rows.append(dict(case=f.split('/')[-1][:-4],ang=float((B.pS.abs()*dt).sum()),slip=d.beta.abs().max(),qerr=(d.q-d.qT).abs().max(),amax=d.alpha.max(),gov=B.rollGov.min() if len(B) else 1))
    return pd.DataFrame(rows).set_index('case')
tags=['520']+sys.argv[1:]
for md in ('on','off'):
    T={t:bat(t,md) for t in tags}; a=T['520']
    for t in tags:
        d=T[t]; print(f"TVC {md:3s} {t:6s}: roll angle {d.ang.mean():6.1f} ({100*(d.ang.mean()/a.ang.mean()-1):+5.1f} %), lower than 5.2.0 by >5 %: {int((d.ang<0.95*a.ang).sum())} | slip mean {d.slip.mean():.2f} max {d.slip.max():.1f}, worse than 5.2.0 by >1: {int((d.slip-a.slip>1).sum())} | pitch-rate err mean {d.qerr.mean():.2f} | AoA max mean {d.amax.mean():.1f} | gov cutting in {int((d.gov<0.98).sum())}, min {d.gov.min():.2f}")
    if len(tags)>2:
        d=T[tags[-1]]; w=d[(d.ang<0.95*a.ang)|(d.slip-a.slip>1)]
        if len(w): print(pd.concat([a.loc[w.index,['ang','slip']].add_suffix('_520'),w[['ang','slip','gov']]],axis=1).round(1).to_string())
