#!/usr/bin/env python3
"""rawj.py <tag> [LIST]: raw stab command single-tick jumps (reversal with both steps > 3 deg) over the 104 cases; context per event."""
import sys,glob,os,numpy as np,pandas as pd
tag=sys.argv[1]
def dirs(tag):
    if tag=='old': b=['gold_on_0.0','gnew_off_0.0']
    else: b=[f'{tag}_on_0.0',f'{tag}_off_0.0']
    return b+([] if os.environ.get('BAT') else [f'{s}_{tag}' for s in ('prel','prelon','grel','grelon')])
tot={}; ev=[]
for dn in dirs(tag):
    c=0
    for f in sorted(glob.glob(f'/home/claude/w/runs/{dn}/*.csv')):
        d=pd.read_csv(f)
        for s in ('sLraw','sRraw'):
            v=d[s].values; dv=np.diff(v)
            idx=np.where((dv[1:]*dv[:-1]<0)&(np.abs(dv[1:])>3)&(np.abs(dv[:-1])>3))[0]
            for i in idx:
                r=d.iloc[i+1]; c+=1
                ev.append((dn,os.path.basename(f)[:-4],s,round(r.t,2),round(r.alpha,1),round(r.ias),[round(x,1) for x in v[i:i+3]],round(r.unmetX,1),round(r.unmetZ,1),round(r.tgtX),round(r.tgtY),round(r.tgtZ),round(d.stabL.iloc[i+1],1),round(d.stabR.iloc[i+1],1),r.sp,r.sr, *( [int(r[k]) for k in ('aReachMv','aReachKick','aPaired','aBrTaken','aTwoH','aHzPick')] if 'aReachMv' in d else [])))
    tot[dn]=c
print(tag,tot,'sum',sum(tot.values()))
if len(sys.argv)>2:
    print('dir case stab t alpha ias [raw x3] unmetX unmetZ tgtX tgtY tgtZ stabL stabR sp sr reachMv reachKick paired brTaken twoH hzPick')
    for e in ev: print(' ',*e)
