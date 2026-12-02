#!/usr/bin/env python3
# ens.py : ensemble of scripted manoeuvres over entry speeds, per config
import sys,os,subprocess,numpy as np,pandas as pd,warnings
from concurrent.futures import ThreadPoolExecutor
warnings.filterwarnings('ignore')
B='/home/claude/src/f22e552/f22/bench'
CFG={'b552':[], 'c1':['PlanLandK=12','PlanLandKQ=12','WingMoveCost=0.3','StabMoveCost=1.5'], 's05':['PlanLandK=12','PlanLandKQ=12','WingMoveCost=0.3','StabMoveCost=0.5']}
for a in sys.argv[2:]:
    n,v=a.split(':',1); CFG[n]=[x for x in v.split(';') if x]
def one(tag,name,ias,alt,prof,rprof,T,args):
    od=f'/home/claude/work22/ens/{tag}'; os.makedirs(od,exist_ok=True); g=f'{od}/{name}_{ias}.csv'
    if not (os.path.exists(g) and os.path.getsize(g)>1000):
        env=dict(os.environ,GAMECSV=g,BENCH_DATA=B+'/data/airframe_cal.json')
        subprocess.run(['dotnet','bin/bench.dll','one',f'iasKmh={ias}',f'alt={alt}',f'prof={prof}',f'rprof={rprof}','hold=0',f'post={T}',f'csv={od}/{name}_{ias}_o.csv']+args,cwd=B,env=env,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
    d=pd.read_csv(g,low_memory=False); d['t']=np.arange(len(d))/60.0-3.0; return d
def limrev(tag,ias,args):
    d=one(tag,'limrev',ias,2500,'0:0,0.05:1,11:1','0:0,4:0,4.05:1,5.5:1,5.55:-1,7:-1,7.05:0,11:0',11,args)
    w=d[(d.t>=3.9)&(d.t<=10.5)]; r=d[(d.t>=5.55)]
    i=np.flatnonzero(r.p.values<0)
    return dict(aMax=w.alpha.max(),aMin=w.alpha.min(),bMax=w.beta.abs().max(),pMax=w.p.max(),pMin=w.p.min(),rev0=(i[0]/60 if len(i) else np.nan))
def rev(tag,ias,args):
    d=one(tag,'rev',ias,2000,'0:0,6:0','0:0,0.05:1,1.5:1,1.55:-1,3:-1,3.05:0,6:0',6,args)
    w=d[d.t>=0]; r=d[d.t>=1.55]; i=np.flatnonzero(r.p.values<0)
    s=d[d.t>=3.05]; j=np.flatnonzero(s.p.abs().values<5)
    return dict(bMax=w.beta.abs().max(),pMax=w.p.max(),pMin=w.p.min(),rev0=(i[0]/60 if len(i) else np.nan),stop=(j[0]/60 if len(j) else np.nan),p3=float(d.p[d.t>=0.3].iloc[0]))
def midrev(tag,ias,args):
    d=one(tag,'midrev',ias,2000,'0:0,0.05:0.5,9:0.5','0:0,2:0,2.05:1,3.5:1,3.55:-1,5:-1,5.05:0,9:0',9,args)
    w=d[d.t>=1.9]; r=d[d.t>=3.55]; i=np.flatnonzero(r.p.values<0)
    return dict(aMax=w.alpha.max(),aMin=w.alpha.min(),bMax=w.beta.abs().max(),pMax=w.p.max(),pMin=w.p.min(),rev0=(i[0]/60 if len(i) else np.nan))
def pullroll(tag,ias,args):
    d=one(tag,'pullroll',ias,2000,'0:0,0.05:1,7:1','0:0,0.05:1,3:1,3.05:0,7:0',7,args)
    w=d[d.t>=0]; a=w.alpha.values; t=w.t.values
    t50=t[np.flatnonzero(a>=50)[0]] if (a>=50).any() else np.nan
    return dict(aMax=w.alpha.max(),bMax=w.beta.abs().max(),pMax=w.p.max(),t50=t50)
SETS={'limrev':(limrev,range(410,491,10)),'rev':(rev,range(360,601,30)),'midrev':(midrev,range(440,561,15)),'pullroll':(pullroll,range(400,521,15))}
if __name__=='__main__':
    which=sys.argv[1].split(',')
    for nm in which:
        fn,rng=SETS[nm]; print('==',nm,list(rng))
        for tag,args in CFG.items():
            with ThreadPoolExecutor(2) as ex: R=list(ex.map(lambda v: fn(tag,v,args),rng))
            df=pd.DataFrame(R)
            print(f'{tag:6s} mean '+' '.join(f'{c}={df[c].mean():.2f}' for c in df)+'  | worst '+' '.join(f'{c}={df[c].max() if c in("aMax","bMax","rev0","stop","t50") else df[c].min():.2f}' for c in df if c in('aMax','bMax','rev0','stop','aMin')))
