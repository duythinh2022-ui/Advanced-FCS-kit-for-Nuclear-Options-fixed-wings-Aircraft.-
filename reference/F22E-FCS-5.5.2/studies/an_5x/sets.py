#!/usr/bin/env python3
"""sets.py <tag> : summary of battery CG0 (<tag>_on_0.0/_off_0.0), repro sets (prel_/prelon_/grel_/grelon_<tag>.txt), suite (s_<tag>) vs 5.2.0."""
import sys,subprocess,pandas as pd,re,os
tag=sys.argv[1]; R='/home/claude/w/runs/'; O='/home/claude/w/f22/bench/out/'
subprocess.run(['python3','/home/claude/w/an/tri.py','gold','gnew',tag],capture_output=True)
D=pd.read_csv(R+'tri_last.csv'); D=D[D.cg==0.0]
for m in ('on','off'):
    d=D[D['mode']==m]; ds=d.slip1-d.slip0
    print(f"battery CG0 TVC {m:3s} slip mean {d.slip0.mean():.2f} -> {d.slip1.mean():.2f} worse>1: {(ds>1).sum()} (>0.5: {(ds>0.5).sum()}) worst {ds.max():+.1f} max {d.slip0.max():.1f} -> {d.slip1.max():.1f} | roll {d.rate0.mean():.1f} -> {d.rate1.mean():.1f} slower>3: {((d.rate1-d.rate0)<-3).sum()} | rev {int(d.rev0.sum())} -> {int(d.rev1.sum())}")
w=D[(D.slip1-D.slip0)>1][['mode','case','slip0','slip1','rate0','rate1']]
if len(w): print(w.round(1).to_string(index=False,header=False))
def rd(f):
    o={}
    for l in open(f).read().splitlines():
        if ' rate ' not in l: continue
        g=lambda k: float(re.search(k+r'\s+(-?[\d.]+)',l).group(1)); o[l.split()[0]]=(g('rev'),g('rate'),g('slip'))
    return o
for f in ('prel','prelon','grel','grelon'):
    if not os.path.exists(R+f+'_'+tag+'.txt'): continue
    a=rd(R+f+'_old.txt'); b=rd(R+f+'_'+tag+'.txt'); n=len(a); S=lambda d,i: sum(v[i] for v in d.values())
    w=[(k,a[k][2],v[2]) for k,v in b.items() if v[2]>a[k][2]+1]
    print(f"{f:7s} rev/stuck {S(a,0):.0f} -> {S(b,0):.0f} | roll {S(a,1)/n:.1f} -> {S(b,1)/n:.1f} | slip mean {S(a,2)/n:.2f} -> {S(b,2)/n:.2f}, max {max(v[2] for v in a.values()):.1f} -> {max(v[2] for v in b.values()):.1f}; worse>1: {len(w)} {' '.join(f'{k} {x:.1f}->{y:.1f}' for k,x,y in w[:8])}")
def rs(k,t):
    L=open(f'{O}out_{k}_{t}.txt').read().splitlines(); i=[j for j,l in enumerate(L) if l.strip().startswith('case')][0]; hdr=L[i].split(); rows=[]
    for l in L[i+1:]:
        p=l.split()
        if len(p)<len(hdr): continue
        n=len(hdr)-1; rows.append([' '.join(p[:-n])]+[float(v) if re.match(r'^-?[\d.]+$',v) else v for v in p[-n:]])
    return pd.DataFrame(rows,columns=hdr)
if os.path.exists(O+'out_cork_s_'+tag+'.txt'):
    for k,bc,rc in (('rev','beta','newPk'),('cork','beta','mean'),('reg','betaPk','pMax')):
        a=rs(k,'s_old'); c=rs(k,'s_'+tag); m=a.merge(c,on='case',suffixes=('_0','_2')); ds=m[bc+'_2']-m[bc+'_0']; dr=m[rc+'_2']-m[rc+'_0']
        print(f"{k:5s} slip mean {m[bc+'_0'].mean():.2f} -> {m[bc+'_2'].mean():.2f}, worse>1: {(ds>1).sum()}, better>1: {(ds<-1).sum()}, worst {ds.max():+.1f}, max {m[bc+'_0'].max():.1f} -> {m[bc+'_2'].max():.1f} | {rc} {m[rc+'_0'].mean():.1f} -> {m[rc+'_2'].mean():.1f}, lower>5%: {(dr< -0.05*m[rc+'_0'].abs()).sum()}")
        w=m[ds>1][['case',bc+'_0',bc+'_2',rc+'_0',rc+'_2']]
        if len(w): print(w.to_string(index=False,header=False))
    print('util PASS', open(O+'out_util_s_old.txt').read().count('PASS'),'->',open(O+'out_util_s_'+tag+'.txt').read().count('PASS'))
