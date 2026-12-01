#!/usr/bin/env python3
"""suitecmp.py <tag>... : suite lines (rev / cork / reg) of sets.py for s_<tag> vs 5.2.0 (s_old), plus the cases worse by > 1 deg."""
import sys,re,pandas as pd
O='/home/claude/w/f22/bench/out/'
def rs(k,t):
    L=open(f'{O}out_{k}_{t}.txt').read().splitlines(); i=[j for j,l in enumerate(L) if l.strip().startswith('case')][0]; hdr=L[i].split(); rows=[]
    for l in L[i+1:]:
        p=l.split()
        if len(p)<len(hdr): continue
        n=len(hdr)-1; rows.append([' '.join(p[:-n])]+[float(v) if re.match(r'^-?[\d.]+$',v) else v for v in p[-n:]])
    return pd.DataFrame(rows,columns=hdr)
for tag in sys.argv[1:]:
    out=[]
    for k,bc,rc in (('rev','beta','newPk'),('cork','beta','mean'),('reg','betaPk','pMax')):
        a=rs(k,'s_old'); c=rs(k,'s_'+tag); m=a.merge(c,on='case',suffixes=('_0','_2')); ds=m[bc+'_2']-m[bc+'_0']
        w=m[ds>1]
        out.append(f"{k} {m[bc+'_0'].mean():.2f}->{m[bc+'_2'].mean():.2f} max {m[bc+'_2'].max():.1f} worse>1 {(ds>1).sum()} roll {m[rc+'_0'].mean():.1f}->{m[rc+'_2'].mean():.1f}"+''.join(f" [{r.case} {r[bc+'_0']:.1f}->{r[bc+'_2']:.1f}]" for _,r in w.iterrows()))
    print(f"{tag:6s} "+' | '.join(out))
