#!/usr/bin/env python3
"""resvcmp.py <tagA> <tagB> ... : mid-roll pitch input cases (runs/resv3), each tag's roll before the input and pitch response after it"""
import sys,glob,numpy as np,pandas as pd
O='/home/claude/w/runs/resv3/'
def m(f):
    d=pd.read_csv(f); k=f.split('/')[-1][:-4].split('_'); s=float(k[-3]); ti=4.11-5.5; i=d.index[d.t>=ti][0]; pre=d[(d.t>ti-1.0)&(d.t<ti)]; w=d[(d.t>=ti)&(d.t<=ti+1.0)]; roll=d[(d.t>=2.31-5.5)&(d.t<ti)]
    at=lambda x: d.loc[(d.t-(ti+x)).abs().idxmin()]; err=(w.tgtY-w.cmdY_tot)*s
    return dict(case='_'.join(k[1:]),stick='push' if s<0 else 'pull',ang=float((roll.pS.abs()*np.median(np.diff(d.t))).sum()),gov=roll.rollGov.min(),govIn=w.rollGov.min(),q03=(at(0.3).q-d.q[i])*s,q06=(at(0.6).q-d.q[i])*s,a10=(at(1.0).alpha-d.alpha[i])*s,lag=((w.qT-w.q)*s).clip(lower=0).mean(),short=max(0,err.max()),slip=d[d.t>=2.31-5.5].beta.abs().max(),qerr=(roll.q-roll.qT).abs().max(),pIn=w.pS.abs().mean())
R={}
for t in sys.argv[1:]:
    R[t]=pd.DataFrame([m(f) for f in sorted(glob.glob(O+t+'_*.csv'))])
for t,d in R.items():
    print(f"{t:6s} n {len(d)} | roll angle before input {d.ang.mean():6.1f} | gov min before {d.gov.mean():.2f}, during input {d.govIn.mean():.2f} | dq toward stick 0.3 s {d.q03.mean():5.1f} (push {d[d.stick=='push'].q03.mean():.1f}, pull {d[d.stick=='pull'].q03.mean():.1f}) 0.6 s {d.q06.mean():5.1f} (push {d[d.stick=='push'].q06.mean():.1f}, pull {d[d.stick=='pull'].q06.mean():.1f}) | AoA change 1 s {d.a10.mean():5.1f} | lag {d.lag.mean():.1f} | shortfall worst {d.short.max():.0f} mean {d.short.mean():.0f} | slip mean {d.slip.mean():.2f} max {d.slip.max():.1f} | q err in roll {d.qerr.max():.1f} | roll during input {d.pIn.mean():.1f}")
if len(R)>=2:
    ts=list(R); a=R[ts[0]].set_index('case'); 
    for t in ts[1:]:
        b=R[t].set_index('case'); print(f"{t} vs {ts[0]}: worst single change in dq at 0.3 s {(b.q03-a.q03).min():+.1f} / {(b.q03-a.q03).max():+.1f}, at 0.6 s {(b.q06-a.q06).min():+.1f} / {(b.q06-a.q06).max():+.1f}; roll angle {(100*(b.ang/a.ang-1)).min():+.0f} % .. {(100*(b.ang/a.ang-1)).max():+.0f} %")
