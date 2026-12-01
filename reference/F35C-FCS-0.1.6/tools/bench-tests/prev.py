# pitch reversal: full aft T s, full forward T s, full aft T s. Time from each stick reversal until the pitch acceleration reverses,
# until the pitch rate crosses zero, and pitch-acceleration sign changes (hesitation / chatter) over the run.
import sys, warnings; warnings.simplefilter('ignore'); sys.path.insert(0,'/home/claude/work/t'); from run import *
import numpy as np
A=sys.argv[1:]
def opt(k,d):
    v=[a.split('=',1)[1] for a in A if a.startswith(k+'=')]; return v[0] if v else d
jets=opt('jets','r22,f35').split(','); T=float(opt('T','1.0'))
for ias in [int(x) for x in opt('ias','350,500,700').split(',')]:
    for jet in jets:
        d=run(jet,[f'iasKmh={ias}','alt=3000','throttle=1','pull=1',f'hold={3*T+1}',f'prof=0:0,0.05:1,{T}:1,{T+0.05}:-1,{2*T}:-1,{2*T+0.05}:1,{3*T+1}:1'],f'prev_{ias}')
        i0=d.index[d.sp>0.5][0]; t0=d.t[i0]; e=d[d.t>=t0]; tt=(e.t-t0).values; q=e.q.values; dt=np.median(np.diff(tt)); qd=np.gradient(q,dt)
        out=[]
        for k,(tr,sg) in enumerate(((T+0.05,-1),(2*T+0.05,1))):
            j=np.argmax(tt>=tr); 
            ja=j+np.argmax(sg*qd[j:]>20); jz=j+np.argmax(sg*q[j:]>0)
            out.append(f"rev{k+1}: accel reversed {tt[ja]-tr:.2f} s, rate through zero {tt[jz]-tr:.2f} s (q {q[j]:.0f} -> peak {sg*np.max(sg*q[j:j+int(T/dt)]):.0f})")
        s=np.sign(qd[np.abs(qd)>15]); rev=int((np.diff(s)!=0).sum())
        print(f"{jet} ias {ias} | AoA at reversals {e.alpha.values[np.argmax(tt>=T)]:.0f} / {e.alpha.values[np.argmax(tt>=2*T)]:.0f} | "+" | ".join(out)+f" | accel sign changes {rev} | AoA {e.alpha.min():.1f}..{e.alpha.max():.1f}")
