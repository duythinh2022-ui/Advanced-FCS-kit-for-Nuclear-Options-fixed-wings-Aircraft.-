#!/usr/bin/env python3
# rb.py <tag> ["Name=val;Name=val"]  : replay the 0.1.3 flight logs in windows on the bench, score chatter
import sys, os, subprocess, glob, numpy as np, pandas as pd, buzz
from concurrent.futures import ThreadPoolExecutor
B='/home/claude/src/f22e552/f22/bench'; LOGS={'2102':'/home/claude/logs/F22E_FCS_20261130_210217.csv','2022':'/home/claude/logs/F22E_FCS_20261130_202239.csv'}
WIN=20
def windows():
    W=[]
    for k,f in LOGS.items():
        d=pd.read_csv(f,usecols=['t','ias','mode'],low_memory=False)
        t1=d.t.max()
        for t0 in np.arange(0,t1-WIN,WIN):
            s=d[(d.t>=t0)&(d.t<t0+WIN)]
            if (s.ias>40).mean()>0.9 and (s['mode']>=2).all(): W.append((k,f,int(t0)))
    return W
EXTRA=['stickLp=0.05']
DECOMP=bool(os.environ.get('DECOMP'))
def run(tag,args,w):
    k,f,t0=w; od=f'/home/claude/work22/out/{tag}'; os.makedirs(od,exist_ok=True)
    g=f'{od}/g_{k}_{t0}.csv'; r=f'{od}/r_{k}_{t0}.csv'
    if os.path.exists(g) and os.path.getsize(g)>1000: return g
    env=dict(os.environ,GAMECSV=g,BENCH_DATA=B+'/data/airframe_cal.json')
    dc=[f'DecompPath={od}/d_{k}_{t0}.csv'] if DECOMP else []
    subprocess.run(['dotnet','bin/bench.dll','replay',f'log={f}',f't0={t0}',f't1={t0+WIN}',f'out={r}']+EXTRA+dc+args,cwd=B,env=env,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
    return g
def load(g):
    d=pd.read_csv(g,low_memory=False)
    n=int(WIN*60)+1
    return d.iloc[-n:].reset_index(drop=True)
def score_tag(tag,amps=(0.3,1,2,4),suffix='_now',skip=30):
    W=windows(); res={a:{s:[0,0] for s in buzz.S} for a in amps}; anyc={a:[0,0] for a in amps}
    for (k,f,t0) in W:
        g=f'/home/claude/work22/out/{tag}/g_{k}_{t0}.csv'
        try: d=load(g)
        except Exception as e: continue
        t=np.arange(len(d))/60.0; m=np.zeros(len(d),bool); m[skip:]=True; m&=(d.ias.values>40)
        for a in amps:
            am=np.zeros(len(d),bool)
            for s in buzz.S:
                mk,_=buzz.trains(d[s+suffix].values.astype(float),t,amp=a); res[a][s][0]+=mk[m].sum(); res[a][s][1]+=m.sum(); am|=mk
            anyc[a][0]+=am[m].sum(); anyc[a][1]+=m.sum()
    out=[]
    for a in amps:
        g=lambda p: 100*sum(res[a][s][0] for s in buzz.S if s.startswith(p))/max(1,sum(res[a][s][1] for s in buzz.S if s.startswith(p)))
        out.append((a,g('Elev'),g('Flap'),g('Ail'),g('Rud'),100*sum(v[0] for v in res[a].values())/max(1,sum(v[1] for v in res[a].values())),100*anyc[a][0]/max(1,anyc[a][1])))
    return pd.DataFrame(out,columns=['amp','stab','flap','ail','rud','mean','any']).round(2)
if __name__=='__main__':
    tag=sys.argv[1]; args=[a for a in (sys.argv[2].split(';') if len(sys.argv)>2 and sys.argv[2] else []) if a]
    W=windows()
    with ThreadPoolExecutor(2) as ex: list(ex.map(lambda w: run(tag,args,w),W))
    print(tag,len(W),'windows',' '.join(args)); print(score_tag(tag).to_string(index=False))
