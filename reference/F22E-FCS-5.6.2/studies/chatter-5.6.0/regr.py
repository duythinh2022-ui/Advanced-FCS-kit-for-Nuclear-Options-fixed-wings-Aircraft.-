#!/usr/bin/env python3
# regr.py <tag> ["Name=val;..."] : scripted manoeuvres on the bench, curve metrics
import sys, os, subprocess, numpy as np, pandas as pd, buzz, warnings
warnings.filterwarnings('ignore')
B='/home/claude/src/f22e552/f22/bench'
CASES={
 'roll400':   dict(iasKmh=400,alt=2000,prof='0:0,9:0',rprof='0:0,3:0,3.05:1,5:1,5.05:0,9:0'),
 'roll600':   dict(iasKmh=600,alt=2000,prof='0:0,9:0',rprof='0:0,3:0,3.05:1,5:1,5.05:0,9:0'),
 'rev400':    dict(iasKmh=400,alt=2000,prof='0:0,9:0',rprof='0:0,3:0,3.05:1,4.5:1,4.55:-1,6:-1,6.05:0,9:0'),
 'pull450':   dict(iasKmh=450,alt=2000,prof='0:0,3:0,3.05:1,10:1',rprof='0:0,10:0'),
 'push300':   dict(iasKmh=300,alt=2500,prof='0:0,3:0,3.05:-1,10:-1',rprof='0:0,10:0'),
 'pullroll':  dict(iasKmh=450,alt=2000,prof='0:0,3:0,3.05:1,10:1',rprof='0:0,3:0,3.05:1,6:1,6.05:0,10:0'),
 'lim55roll': dict(iasKmh=450,alt=2500,prof='0:0,3:0,3.05:1,14:1',rprof='0:0,7:0,7.05:1,9:1,9.05:0,14:0'),
 'lim55rev':  dict(iasKmh=450,alt=2500,prof='0:0,3:0,3.05:1,14:1',rprof='0:0,7:0,7.05:1,8.5:1,8.55:-1,10:-1,10.05:0,14:0'),
 'pushover':  dict(iasKmh=450,alt=3000,prof='0:0,3:0,3.05:1,8:1,8.05:-1,12:-1',rprof='0:0,12:0'),
 'relpush':   dict(iasKmh=450,alt=3000,prof='0:0,3:0,3.05:1,8:1,8.05:0,13:0',rprof='0:0,13:0'),
 'midrev':    dict(iasKmh=500,alt=2000,prof='0:0,3:0,3.05:0.5,12:0.5',rprof='0:0,5:0,5.05:1,6.5:1,6.55:-1,8:-1,8.05:0,12:0'),
}
def run(tag,args,name):
    od=f'/home/claude/work22/reg/{tag}'; os.makedirs(od,exist_ok=True); g=f'{od}/{name}.csv'
    if os.path.exists(g) and os.path.getsize(g)>1000: return
    c=CASES[name]; env=dict(os.environ,GAMECSV=g,BENCH_DATA=B+'/data/airframe_cal.json')
    def sh(p):
        pts=[(max(0.0,float(a.split(':')[0])-3.0),a.split(':')[1]) for a in p.split(',')]
        return ','.join(f'{t:g}:{v}' for t,v in pts), max(t for t,_ in pts)
    pr,T1=sh(c['prof']); rp,T2=sh(c['rprof'])
    a=[f"iasKmh={c['iasKmh']}",f"alt={c['alt']}",f'prof={pr}',f'rprof={rp}','hold=0',f'post={max(T1,T2)}']
    subprocess.run(['dotnet','bin/bench.dll','one']+a+[f'csv={od}/{name}_one.csv']+args,cwd=B,env=env,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
def tcross(t,x,v,t0,up=True):
    m=(t>=t0)&((x>=v) if up else (x<=v)); i=np.flatnonzero(m)
    return round(float(t[i[0]]-t0),2) if len(i) else float('nan')
def metrics(tag,name):
    d=pd.read_csv(f'/home/claude/work22/reg/{tag}/{name}.csv',low_memory=False); t=np.arange(len(d))/60.0; d['t']=t
    o={}
    s=d[t>=3.0]
    ch=0
    for sname in buzz.S:
        mk,_=buzz.trains(d[sname+'_now'].values.astype(float),t,amp=0.3); ch+=mk[t>=2.5].mean()
    o['chat%']=round(100*ch/8,1); o['betaMax']=round(float(s.beta.abs().max()),1)
    if name.startswith('roll') or name=='rev400' or name=='midrev':
        t0=5.05 if name=='midrev' else 3.05
        i3=int((t0+0.3)*60); i5=int((t0+0.5)*60); o['p@.3']=round(float(d.p[i3]),0); o['p@.5']=round(float(d.p[i5]),0); o['pMax']=round(float(d.p.max()),0)
        if name.startswith('roll'):
            st=d[t>=5.05]; i=np.flatnonzero(st.p.values<5); o['stop_s']=round(float(i[0]/60),2) if len(i) else np.nan; o['undershoot']=round(float(st.p.min()),1)
        else:
            tr=6.55 if name=='midrev' else 4.55; st=d[t>=tr]; i=np.flatnonzero(st.p.values<0); o['rev0_s']=round(float(i[0]/60),2) if len(i) else np.nan; o['pMin']=round(float(d.p.min()),0)
    if name in('pull450','pullroll','lim55roll','lim55rev','pushover','relpush'):
        a=d.alpha.values; o['t30']=tcross(t,a,30,3.05); o['t50']=tcross(t,a,50,3.05); o['aPeak']=round(float(a.max()),1)
    if name=='push300':
        a=d.alpha.values; o['t-30']=tcross(t,a,-30,3.05,False); o['t-45']=tcross(t,a,-45,3.05,False); o['aMin']=round(float(a.min()),1)
    if name in('lim55roll','lim55rev'):
        w=d[(t>=7.0)&(t<=13.5)]; o['aMinRoll']=round(float(w.alpha.min()),1); o['aMaxRoll']=round(float(w.alpha.max()),1); o['pS@1s']=round(float(d.omegaV[int(8.05*60)]) if 'omegaV' in d else np.nan,0); o['pMaxAbs']=round(float(w.p.abs().max()),0)
    if name=='pullroll':
        o['pMax']=round(float(d.p.max()),0); o['p@.5']=round(float(d.p[int(3.55*60)]),0)
    if name in('pushover','relpush'):
        a=d.alpha.values; o['t45dn']=tcross(t,a,45,8.05,False); o['t10dn']=tcross(t,a,10,8.05,False)
        q=d.q.values[int(8.05*60):]; dq=np.diff(q); o['qRetreats']=int(((dq[1:]*dq[:-1]<0)&(np.abs(dq[1:])>0.3)).sum())
    return o
if __name__=='__main__':
    tag=sys.argv[1]; args=[a for a in (sys.argv[2].split(';') if len(sys.argv)>2 and sys.argv[2] else []) if a]
    from concurrent.futures import ThreadPoolExecutor
    with ThreadPoolExecutor(2) as ex: list(ex.map(lambda n: run(tag,args,n),CASES))
    for n in CASES:
        try: print(f'{tag:8s} {n:10s}',metrics(tag,n))
        except Exception as e: print(tag,n,'ERR',repr(e)[:100])
