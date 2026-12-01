# full aft to the limit, hold; full roll for 2 s at tR (after the pull start), then released; AoA sag
import sys; sys.path.insert(0,'/home/claude/work/t'); from run import *
extra=[a for a in sys.argv[1:] if '=' in a and not a.startswith(('jets=','ias='))]
IAS=[a[4:] for a in sys.argv[1:] if a.startswith('ias=')]; IAS=[int(x) for x in IAS[0].split(',')] if IAS else (350,450,550)
jets=[a[5:] for a in sys.argv[1:] if a.startswith('jets=')]; jets=jets[0].split(',') if jets else ['r22','f35']
print("jet   ias0 | IAS@roll  a_before  a_min(roll) a_min(after) a_max | vv@.25 .5 1 1.5 | beta_max | stab at hold  q-dip")
for ias in IAS:
    for jet in jets:
        tR=6.0
        d=run(jet,[f'iasKmh={ias}','alt=3000','throttle=1','pull=1',f'hold={tR+6}',f'prof=0:0,0.05:1,{tR+6}:1',f'rprof=0:0,{tR}:0,{tR+0.05}:1,{tR+2}:1,{tR+2.05}:0,{tR+6}:0'],f't1_{ias}',extra if jet=='f35' else ())

        # find roll start: first sr>0.5
        i0=d.index[d.sr.abs()>0.5][0]; tr=d.t[i0]
        pre=d[(d.t>tr-0.5)&(d.t<tr)]; rol=d[(d.t>=tr)&(d.t<tr+2.0)]; aft=d[(d.t>=tr+2.0)&(d.t<tr+5.5)]
        vv=vvroll(d)
        def at(x): 
            j=(d.t-(tr+x)).abs().idxmin(); return vv[j]
        print(f"{jet} {ias:5d} | {pre.ias.mean():7.0f} {pre.alpha.mean():8.2f} {rol.alpha.min():9.2f} {aft.alpha.min():11.2f} {max(rol.alpha.max(),aft.alpha.max()):6.2f} | {at(.25):5.1f} {at(.5):5.1f} {at(1):5.1f} {at(1.5):5.1f} | {max(rol.beta.abs().max(),aft.beta.abs().max()):5.1f} | {pre.stabL.mean():5.1f}/{pre.stabR.mean():5.1f}")
