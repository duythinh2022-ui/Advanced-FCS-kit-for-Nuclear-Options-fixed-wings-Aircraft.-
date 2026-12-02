# 1 g and loaded roll response: full lateral stick for T s, reversed for T s, released. Per jet: bank at 0.5/1 s, peak roll rate, time from
# reversal to zero roll rate and to -90 % of the peak, peak sideslip, AoA excursion, and roll-acceleration sign changes (a clean curve has few)
import sys, warnings; warnings.simplefilter('ignore'); sys.path.insert(0,'/home/claude/work/t'); from run import *
import numpy as np
A=sys.argv[1:]
def opt(k,d):
    v=[a.split('=',1)[1] for a in A if a.startswith(k+'=')]; return v[0] if v else d
jets=opt('jets','r22,f35').split(','); extra=[a for a in A if '=' in a and not a.startswith(('jets=','ias=','pull=','T='))]
T=float(opt('T','1.2'))
for pull in [float(x) for x in opt('pull','0,0.5,1').split(',')]:
  for ias in [int(x) for x in opt('ias','350,500,700').split(',')]:
    for jet in jets:
        t1=3.0 if pull>0 else 1.0
        d=run(jet,[f'iasKmh={ias}','alt=3000','throttle=1','pull=1',f'hold={t1+2*T+2}',f'prof=0:0,0.05:{pull},{t1+2*T+2}:{pull}',f'rprof=0:0,{t1}:0,{t1+0.05}:1,{t1+T}:1,{t1+T+0.05}:-1,{t1+2*T}:-1,{t1+2*T+0.05}:0,{t1+2*T+2}:0'],f'roll_{ias}_{pull:g}',extra if jet=='f35' else ())
        i0=d.index[d.sr>0.5][0]; t0=d.t[i0]; e=d[d.t>=t0]; vv=vvroll(d)[e.index]
        tt=(e.t-t0).values; a0=d.alpha[i0]
        def at(x): return vv.values[np.abs(tt-x).argmin()]
        ir=np.argmax(tt>=T+0.05); pk=vv.values[:ir].max()
        after=vv.values[ir:]; ta=tt[ir:]-tt[ir]
        tz=ta[np.argmax(after<=0)] if (after<=0).any() else np.nan
        t9=ta[np.argmax(after<=-0.9*pk)] if (after<=-0.9*pk).any() else np.nan
        dt=np.median(np.diff(tt)); pd_=np.gradient(vv.values,dt); w=pd_[tt<2*T]; s=np.sign(w[np.abs(w)>20]); rev=int((np.diff(s)!=0).sum())
        phi=np.cumsum(vv.values)*dt
        win=e[(e.t-t0)<2*T+1.5]
        print(f"{jet} pull {pull:g} ias {ias} | AoA {a0:5.1f} IAS {d.ias[i0]:4.0f} | vv roll at .2/.4/.8: {at(.2):5.0f} {at(.4):5.0f} {at(.8):5.0f} peak {pk:5.0f} | bank at 0.5/1.0 s {phi[np.abs(tt-0.5).argmin()]:4.0f} {phi[np.abs(tt-1.0).argmin()]:4.0f} | reversal: to zero {tz:.2f} s, to -90 % {t9:.2f} s | beta max {win.beta.abs().max():4.1f} | AoA {win.alpha.min():5.1f}..{win.alpha.max():5.1f} | accel sign changes {rev}")
