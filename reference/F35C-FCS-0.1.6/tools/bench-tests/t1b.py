# full aft (or full forward with push=1) to the limit; full roll for 2 s starting tR s after the pull, then released. AoA sag, VV roll, sideslip
import sys; sys.path.insert(0,'/home/claude/work/t'); from run import *
import warnings; warnings.simplefilter('ignore')
A=sys.argv[1:]
extra=[a for a in A if '=' in a and not a.startswith(('jets=','push=','tR=','ias=','thr='))]
def opt(k,d): 
    v=[a.split('=',1)[1] for a in A if a.startswith(k+'=')]; return v[0] if v else d
jets=opt('jets','r22,f35').split(','); push=int(opt('push','0')); tR=float(opt('tR','2.5')); iass=[int(x) for x in opt('ias','450,550,650,800').split(',')]; thr=opt('thr','1')
sgn=-1 if push else 1
lim=-50 if push else 55
print(f"{'push' if push else 'pull'} tR={tR} thr={thr} | IAS@roll a_before | AoA extremes: in roll (min,max)  after release (min,max) | worst miss | vv@.25 .5 1 1.5 2 | beta_max | stab before")
for ias in iass:
    for jet in jets:
        st=f'{-1 if push else 1}'
        d=run(jet,[f'iasKmh={ias}','alt=3000',f'throttle={thr}','pull=1',f'hold={tR+6}',f'prof=0:0,0.05:{st},{tR+6}:{st}',f'rprof=0:0,{tR}:0,{tR+0.05}:1,{tR+2}:1,{tR+2.05}:0,{tR+6}:0'],f't1b_{ias}_{push}',extra if jet=='f35' else ())
        i0=d.index[d.sr.abs()>0.5][0]; tr=d.t[i0]
        pre=d[(d.t>tr-0.3)&(d.t<tr)]; rol=d[(d.t>=tr)&(d.t<tr+2.0)]; aft=d[(d.t>=tr+2.0)&(d.t<tr+4.0)]
        vv=vvroll(d)
        def at(x): return vv[(d.t-(tr+x)).abs().idxmin()]
        a0=pre.alpha.mean()
        miss=max(abs(rol.alpha-a0).max(), abs(aft.alpha-a0).max())
        print(f"{jet} {ias:4d} | {pre.ias.mean():5.0f} {a0:7.2f} | {rol.alpha.min():7.2f} {rol.alpha.max():7.2f}   {aft.alpha.min():7.2f} {aft.alpha.max():7.2f} | {miss:5.2f} | {at(.25):5.1f} {at(.5):5.1f} {at(1):5.1f} {at(1.5):5.1f} {at(1.95):5.1f} | {max(rol.beta.abs().max(),aft.beta.abs().max()):5.1f} | {pre.stabL.mean():5.1f} IASend {aft.ias.iloc[-1]:4.0f}")
