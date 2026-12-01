# push-over from the +limit hold: full aft th s, then full forward (fwd=-1) or released (fwd=0). Times from the stick change.
import sys, warnings; warnings.simplefilter('ignore'); sys.path.insert(0,'/home/claude/work/t'); from run import *; from offs import tables
import numpy as np
A=sys.argv[1:]; jet=A[0]
def opt(k,d):
    v=[a.split('=',1)[1] for a in A[1:] if a.startswith(k+'=')]; return v[0] if v else d
c=float(opt('c','0')); extra=[a for a in A[1:] if '=' in a and not a.startswith(('c=','ck=','ias=','th=','fwd=','v='))]
if c:
    k=eval(opt('ck','{49:0,53:c,55:0,57:-c,62:-c,68:0}')); F,Af=tables(k); extra+=[f'ForeLiftOffset={F}',f'AftLiftOffset={Af}']
th=float(opt('th','5')); fwd=opt('fwd','-1')
for ias in [int(x) for x in opt('ias','350,450,600').split(',')]:
    d=run(jet,[f'iasKmh={ias}','alt=3000','throttle=1','pull=1',f'hold={th+5}',f'prof=0:0,0.05:1,{th}:1,{th+0.05}:{fwd},{th+5}:{fwd}'],f'po_{ias}',extra)
    i0=d.index[(d.sp<0.5)&(d.t>d.t[d.index[d.sp>0.5][0]])][0]; t0=d.t[i0]; e=d[d.t>=t0]
    def tt(a):
        i=e.index[e.alpha<=a]; return (e.t[i[0]]-t0) if len(i) else float('nan')
    def qa(x): return e.q.iloc[(e.t-t0-x).abs().values.argmin()]
    dt=np.median(np.diff(e.t)); qd=np.gradient(e.q.values,dt); w=e[(e.t-t0)<2.5]; qdw=qd[:len(w)]
    # smoothness: reversals of pitch acceleration sign bigger than 5 deg/s^2 in the first 2.5 s (a clean push has one: speed up, then brake)
    s=np.sign(qdw[np.abs(qdw)>5]); rev=int((np.diff(s)!=0).sum())
    print(f"{jet} c={c} ias {ias} a0 {d.alpha[i0]:.1f} IAS0 {d.ias[i0]:.0f} | t to 50/45/30/10/0: {tt(50):.2f} {tt(45):.2f} {tt(30):.2f} {tt(10):.2f} {tt(0):.2f} | q at .1/.2/.3/.5 s: {qa(.1):.0f} {qa(.2):.0f} {qa(.3):.0f} {qa(.5):.0f} | qmin {e.q.min():.0f} | accel reversals {rev} | amin {e.alpha.min():.1f}")
    if opt('v','0')=='1':
        for x in np.arange(0,2.6,0.1):
            r=e.iloc[(e.t-t0-x).abs().values.argmin()]; print(f"   {x:4.1f} a {r.alpha:6.1f} q {r.q:6.1f} qCmd {r.qCmd:6.1f} stab {r.stabL:6.1f} fl {r.flapL:6.1f} ail {r.ailL:6.1f} rud {r.rudL:6.1f}")
