#!/usr/bin/env python3
"""rawcls.py <tag>: classify raw stab command jumps (reversal, both steps > 3 deg) over the 104 cases:
stick = a stick input changed by > 0.2 within the previous 0.25 s; act = the actual stab's largest reversal step (deg) in the 4 ticks after."""
import sys,glob,os,numpy as np,pandas as pd
tag=sys.argv[1]
def dirs(tag):
    b=['gold_on_0.0','gnew_off_0.0'] if tag=='old' else [f'{tag}_on_0.0',f'{tag}_off_0.0']
    return b+[f'{s}_{tag}' for s in ('prel','prelon','grel','grelon')]
ev=[]
for dn in dirs(tag):
    for f in sorted(glob.glob(f'/home/claude/w/runs/{dn}/*.csv')):
        d=pd.read_csv(f)
        for s,a in (('sLraw','stabL'),('sRraw','stabR')):
            v=d[s].values; dv=np.diff(v); av=d[a].values
            idx=np.where((dv[1:]*dv[:-1]<0)&(np.abs(dv[1:])>3)&(np.abs(dv[:-1])>3))[0]
            for i in idx:
                k=i+1; r=d.iloc[k]; j0=max(0,k-15)
                stick=(abs(d.sp.values[j0:k+1].max()-d.sp.values[j0:k+1].min())>0.2) or (abs(d.sr.values[j0:k+1].max()-d.sr.values[j0:k+1].min())>0.2)
                da=np.diff(av[k-1:k+6]); rev=0.0
                for m in range(1,len(da)):
                    if da[m]*da[m-1]<0: rev=max(rev,min(abs(da[m]),abs(da[m-1])))
                ev.append(dict(dn=dn,case=os.path.basename(f)[:-4],stab=s,t=round(r.t,2),alpha=round(r.alpha,1),jump=round(min(abs(dv[i]),abs(dv[i+1])),1),stick=stick,act=round(rev,2),unX=round(r.unmetX,1),unZ=round(r.unmetZ,1),tvc=('on' in dn)))
e=pd.DataFrame(ev)
print(tag,'raw jumps',len(e),'| within 0.25 s of a stick change',int(e.stick.sum()),'| actual stab reversed by >0.2 deg:',int((e.act>0.2).sum()),'>0.4:',int((e.act>0.4).sum()),'| max actual reversal',e.act.max())
x=e[~e.stick]
print('  not at a stick change:',len(x),'| actual >0.2:',int((x.act>0.2).sum()),'| |unmet roll or yaw| > 10:',int(((x.unX.abs()>10)|(x.unZ.abs()>10)).sum()),'| AoA < -10:',int((x.alpha<-10).sum()),' AoA > 45:',int((x.alpha>45).sum()))
if len(sys.argv)>2: print(x.sort_values('act',ascending=False).head(40).to_string(index=False))
