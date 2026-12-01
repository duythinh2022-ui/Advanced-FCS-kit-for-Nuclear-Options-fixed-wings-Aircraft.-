# ensemble of the limit-hold roll test: full aft (or full forward, push=1) held, full roll for 2 s at tR, released.
# Cases: entry IAS x tR x roll direction. Prints mean / worst of: AoA miss below and above the pre-roll AoA (in roll, after release),
# peak sideslip, VV roll at 1 s. Config: ens.py <jet> [push=1] [c=..] [n=..] [ias=..] [tR=..] [Name=value ...]
import sys, warnings; warnings.simplefilter('ignore'); sys.path.insert(0,'/home/claude/work/t'); from run import *; from offs import tables
from concurrent.futures import ThreadPoolExecutor
A=sys.argv[1:]; jet=A[0]
def opt(k,d):
    v=[a.split('=',1)[1] for a in A[1:] if a.startswith(k+'=')]; return v[0] if v else d
KEYS=('push=','c=','n=','ias=','tR=','thr=','tag=','v=','nk=','ck=')
extra=[a for a in A[1:] if '=' in a and not a.startswith(KEYS)]
push=int(opt('push','0')); c=float(opt('c','0')); n=float(opt('n','0')); thr=opt('thr','1'); tag=opt('tag','e')
iass=[int(x) for x in opt('ias','350,450,550' if not push else '250,300,350').split(',')]; tRs=[float(x) for x in opt('tR','5,6,7').split(',')]
if jet=='f35' and (c or n):
    k={}
    if c: k.update(eval(opt('ck','{44:0,50:c,60:c,66:0}')))
    if n: k.update(eval(opt('nk','{-40:0,-46:-n,-50:-n,-56:-n,-64:0}')))
    F,Af=tables(k); extra+= [f'ForeLiftOffset={F}',f'AftLiftOffset={Af}']
st=-1 if push else 1
def one(a):
    ias,tR,dr=a
    d=run(jet,[f'iasKmh={ias}','alt=3000',f'throttle={thr}','pull=1',f'hold={tR+6}',f'prof=0:0,0.05:{st},{tR+6}:{st}',f'rprof=0:0,{tR}:0,{tR+0.05}:{dr},{tR+2}:{dr},{tR+2.05}:0,{tR+6}:0'],f'{tag}_{ias}_{tR:g}_{dr}_{push}',extra)
    i0=d.index[d.sr.abs()>0.5][0]; tr=d.t[i0]
    pre=d[(d.t>tr-0.3)&(d.t<tr)]; rol=d[(d.t>=tr)&(d.t<tr+2.0)]; aft=d[(d.t>=tr+2.0)&(d.t<tr+5.5)]
    a0=pre.alpha.mean(); s=1 if a0>0 else -1
    vv=vvroll(d)*dr
    return dict(ias=ias,tR=tR,dr=dr,ias0=pre.ias.mean(),a0=a0,sagR=max(0,(s*(a0-rol.alpha)).max()),sagA=max(0,(s*(a0-aft.alpha)).max()),ovR=max(0,(s*(rol.alpha-a0)).max()),ovA=max(0,(s*(aft.alpha-a0)).max()),
                beta=max(rol.beta.abs().max(),aft.beta.abs().max()),vv1=vv[(d.t-(tr+1)).abs().idxmin()],vv15=vv[(d.t-(tr+1.5)).abs().idxmin()],iasEnd=aft.ias.iloc[-1])
cases=[(i,t,dr) for i in iass for t in tRs for dr in (1,-1)]
with ThreadPoolExecutor(2) as ex: R=pd.DataFrame(list(ex.map(one,cases)))
if opt('v','0')=='1': print(R.round(2).to_string())
m=R.mean(); w=R.max()
print(f"{jet} {'push' if push else 'pull'} c={c} n={n} {' '.join(extra[:0])}| a0 {R.a0.mean():6.2f} ({R.a0.min():.1f}..{R.a0.max():.1f}) IAS {R.ias0.min():.0f}-{R.ias0.max():.0f} | sag roll {m.sagR:.2f}/{w.sagR:.2f}  sag after {m.sagA:.2f}/{w.sagA:.2f} | over roll {m.ovR:.2f}/{w.ovR:.2f} after {m.ovA:.2f}/{w.ovA:.2f} | beta {m.beta:.1f}/{w.beta:.1f} | vv1 {m.vv1:.1f} (min {R.vv1.min():.1f}) vv1.5 {m.vv15:.1f}")
