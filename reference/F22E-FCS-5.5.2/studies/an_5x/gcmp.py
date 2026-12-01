#!/usr/bin/env python3
"""gcmp.py <tagA> <tagB> <mode> : per-case A/B of two battery runs (runs/<tag>_<mode>_<cg>/*.csv), with the governor and curve details."""
import sys,glob,os,numpy as np,pandas as pd,warnings; warnings.filterwarnings('ignore')
A,B,mode=sys.argv[1:4]; R='/home/claude/w/runs'
HOLD={'rev':6.5,'slow':5,'push':6,'proll':5.3,'prolls':5.3,'half':5.3,'pull':3}
ROLL={'rev':(2.0,6.5),'slow':(2.0,5.0),'push':(2.0,6.0),'proll':(2.3,5.3),'prolls':(2.3,5.3),'half':(2.3,5.3),'pull':(0.0,1.5)}
def rv(v,h=3.0):
    dv=np.diff(v); return int(((dv[1:]*dv[:-1]<0)&(np.abs(dv[1:])>h)&(np.abs(dv[:-1])>h)).sum())
def dips(t,p,cmd):
    # roll-rate curve while the stick is held one way: the largest fall of |p| from its running max (a dip / sudden slow-down), and re-rises
    if len(p)<10: return 0.0,0
    s=np.sign(np.median(cmd)) or 1; x=pd.Series(p*s).rolling(5,center=True,min_periods=1).mean().values
    run=np.maximum.accumulate(x); dip=float((run-x).max())
    d=np.diff(x); d[np.abs(d)<0.15]=0; sg=np.sign(d); sg=sg[sg!=0]; flips=int((np.diff(sg)!=0).sum())
    return dip,flips
def met(f):
    name=os.path.basename(f)[:-4]; kind=''.join(c for c in name if not c.isdigit()); cap=float(''.join(c for c in name if c.isdigit()))
    d=pd.read_csv(f); d['tp']=d.t+HOLD[kind]; r0,r1=ROLL[kind]
    r=d[(d.tp>=r0)&(d.tp<r1)]; man=d[(d.tp>=r0)&(d.tp<r1+2.5)]
    held=r[r.sr.abs()>0.9]
    # the longest run of one stick sign
    if kind=='rev': held=r[(r.tp>=2.0)&(r.tp<4.0)]
    dip,fl=dips(held.tp.values,held.pS.values,held.sr.values)
    return dict(case=name,gov=man.rollGov.min(),rate=held.pS.abs().mean(),pk=man.p.abs().max(),slip=man.beta.abs().max(),ov=man.alpha.max()-cap,
        qe=(r.q-r.qT).abs().max(),qrms=float(np.sqrt(((r.q-r.qT)**2).mean())),dip=dip,flips=fl,
        rev=rv(man.sLraw.values)+rv(man.sRraw.values),tvcpin=float((man.tvc<=-19.5).mean()*100),surf0=float(((r.prYsurfRem<0.5)&(r.govFracOld<0.2)).mean()*100) if 'prYsurfRem' in r else np.nan)
rows=[]
for cg in ('-0.05','0.0','0.05'):
    for f in sorted(glob.glob(f'{R}/{A}_{mode}_{cg}/*.csv')):
        g=f.replace(f'{A}_{mode}',f'{B}_{mode}')
        if not os.path.exists(g): continue
        a,b=met(f),met(g); row=dict(cg=cg,case=a['case'])
        for k in ('gov','rate','pk','slip','ov','qe','qrms','dip','flips','rev','tvcpin'): row[k+'A']=a[k]; row[k+'B']=b[k]
        row['surf0B']=b['surf0']
        rows.append(row)
D=pd.DataFrame(rows); pd.set_option('display.width',260); pd.set_option('display.max_rows',200)
if len(sys.argv)>4: print(D.round(2).to_string(index=False))
ch=D[(D.rateA-D.rateB).abs()+(D.slipA-D.slipB).abs()+(D.govA-D.govB).abs()>0.05]
print(f'{A} -> {B} ({mode}): {len(D)} cases, changed {len(ch)}')
c=['cg','case','govA','govB','rateA','rateB','pkA','pkB','slipA','slipB','ovA','ovB','qeA','qeB','qrmsA','qrmsB','dipA','dipB','flipsA','flipsB','revA','revB','tvcpinA','tvcpinB','surf0B']
print(ch[c].round(2).to_string(index=False))
print('unchanged cases: max |d rate| %.2f, max |d slip| %.2f'%((D.drop(ch.index).rateA-D.drop(ch.index).rateB).abs().max(),(D.drop(ch.index).slipA-D.drop(ch.index).slipB).abs().max()))
print('all: AoA overshoot worst A %.2f B %.2f ; cases with ov worse by >0.3: %d ; max|q-qT| mean A %.2f B %.2f ; stab cmd reversals A %d B %d ; roll-curve dip mean A %.1f B %.1f, flips A %d B %d'%(D.ovA.max(),D.ovB.max(),int((D.ovB>D.ovA+0.3).sum()),D.qeA.mean(),D.qeB.mean(),D.revA.sum(),D.revB.sum(),D.dipA.mean(),D.dipB.mean(),D.flipsA.sum(),D.flipsB.sum()))
