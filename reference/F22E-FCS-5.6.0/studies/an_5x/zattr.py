#!/usr/bin/env python3
"""zattr.py <tag>: which law-side signals zigzag at the surface-zigzag ticks (repro sets)"""
import pandas as pd, numpy as np, glob, sys
def zg(v,eps):
    dv=np.diff(v); r=(dv[1:]*dv[:-1]<0)&(np.abs(dv[1:])>eps)&(np.abs(dv[:-1])>eps); a=np.zeros(len(v),bool); a[2:-1]=r[1:]&r[:-1]; return a
S=['stabL','stabR','flapL','flapR','ailL','ailR','rudL','rudR','tvc']
sig={'pSTgt':0.05,'pS':0.02,'qT':0.05,'pCmd':0.03,'rCmd':0.03,'qCmd':0.03,'phR':0.1,'phY':0.1,'tgtX':0.5,'tgtY':0.5,'tgtZ':0.5,'axW_p':0.3,'axW_r':0.01,'axW_y':0.05,'rollGov':0.001,'pSmax':0.1,'rcTc':0.003,'rcAOpp':0.2,'capZP':0.5,'capXP':0.5,'paceLo':0.2,'paceHi':0.2,'coupLim':0.1,'qMax':0.1,'aDn':0.5,'aUp':0.5,'alphaCmd':0.02,'nCmd':0.005,'rS':0.02,'effW':0.005,'fightK':0.005,'regScale':0.002,'settledWin':0.5,'sLlo':0.2,'sLhi':0.2,'sRlo':0.2,'sRhi':0.2,'rudLlo':0.2,'rudLhi':0.2,'tvcLo':0.2,'tvcHi':0.2,'paceGateZ':0.05,'paceGateX':0.05,'runX':0.2,'runZ':0.2,'latGate':0.02,'tvcShare':0.02,'stabPitchFrac':0.02,'rollPitchFF':0.5,'coupY':0.5,'qTrajFF':0.5,'guard':0.02,'yawSat':0.02}
for tag in sys.argv[1:]:
    tot=0; cnt={k:0 for k in sig}; none=0; rows=[]; noneRows=[]
    for st in ('prel','prelon','grel','grelon'):
        for f in glob.glob(f'/home/claude/w/runs/{st}_{tag}/*.csv'):
            d=pd.read_csv(f); j=np.zeros(len(d),bool)
            for s in S: j|=zg(d[s].values,0.2)
            A={}
            for k,e in sig.items():
                if k in d:
                    a=zg(d[k].values,e); A[k]=a|np.roll(a,1)|np.roll(a,-1)|np.roll(a,2)|np.roll(a,-2)
            tot+=j.sum(); law=np.zeros(len(d),bool)
            for k in A:
                cnt[k]+=int((j&A[k]).sum())
                if k not in ('tgtX','tgtY','tgtZ'): law|=A[k]
            nn=j&~law; none+=int(nn.sum()); rows.append((int(j.sum()),f.split('runs/')[1])); noneRows.append((int(nn.sum()),f.split('runs/')[1], np.round(d.t.values[nn][:6],2).tolist()))
    print(tag,'zig ticks',tot,'| law-side none:',none,'|',{k:v for k,v in sorted(cnt.items(),key=lambda x:-x[1]) if v>0})
    print(' most:',sorted(rows)[-4:]); print(' most none:',sorted(noneRows)[-4:])
