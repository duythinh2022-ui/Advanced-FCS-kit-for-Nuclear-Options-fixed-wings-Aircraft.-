import pandas as pd, numpy as np, subprocess, sys, os, warnings; warnings.simplefilter('ignore')
from concurrent.futures import ThreadPoolExecutor
def events():
    ev=[]
    for L in ('230148','230730','231006'):
        g=pd.read_csv(f'F35C_FCS_20261130_{L}.csv',low_memory=False)
        t=g.t.values; sr=g.sr.values; al=g.alpha.values; ias=g.ias.values
        dt=np.median(np.diff(t)); n=int(0.35/dt); i=n; 
        while i<len(g)-int(4/dt):
            if sr[i]*sr[i-n]<-0.5 and abs(al[i])>12 and ias[i]>60:
                ev.append((L,round(float(t[i]),2),round(float(al[i]),1),round(float(ias[i])))); i+=int(3.0/dt); continue
            i+=1
    return ev
def run(args):
    L,t,tag,sets=args
    o=f'{tag}_{L}_{int(t*10)}'
    subprocess.run(['./rp.sh',L,str(t-2.5),str(t+3.5),o]+sets,capture_output=True)
    return o
def score(o,t):
    d=pd.read_csv(f'rp_{o}.csv'); m=(d.t>t-0.3)&(d.t<t+3.3); d=d[m]
    def sw(p):
        p=np.asarray(p); ext=[p[0]]
        for k in range(1,len(p)-1):
            if (p[k]-p[k-1])*(p[k+1]-p[k])<0: ext.append(p[k])
        ext.append(p[-1]); return sum(1 for k in range(1,len(ext)) if abs(ext[k]-ext[k-1])>15)
    sgn=np.sign(d.sr.iloc[int(len(d)*0.5)])
    return dict(bb=d.beta_b.abs().max(), bg=d.beta_g.abs().max(), swb=sw(d.p_b), swg=sw(d.p_g), bank_b=float(np.trapezoid(d.p_b*sgn,d.t)), bank_g=float(np.trapezoid(d.p_g*sgn,d.t)), da=float((d.alpha_b-d.alpha_g).abs().max()))
if __name__=='__main__':
    ev=events(); print(len(ev),'roll reversals at |AoA|>12:',[(e[0][-4:],e[1],e[2],e[3]) for e in ev])
    variants=[('v6',[]),('v9',['RollStopSideslip=9'])]+[(a.split(':')[0],a.split(':')[1].split(',')) for a in sys.argv[1:]]
    for tag,sets in variants:
        with ThreadPoolExecutor(3) as ex: outs=list(ex.map(run,[(e[0],e[1],tag,sets) for e in ev]))
        S=pd.DataFrame([score(o,e[1]) for o,e in zip(outs,ev)])
        ok=S.da<8   # replays that stayed on the game's AoA path
        print(f"{tag:5s} n {len(S)} (on-path {ok.sum()}) | peak|beta| mean {S.bb.mean():.1f} p90 {S.bb.quantile(0.9):.1f} max {S.bb.max():.1f} | roll swings mean {S.swb.mean():.2f} max {S.swb.max()} | bank gained in 3.6 s mean {S.bank_b.mean():.0f} deg | game: beta mean {S.bg.mean():.1f} max {S.bg.max():.1f} swings {S.swg.mean():.2f} bank {S.bank_g.mean():.0f}")
        S.to_csv(f'revs_{tag}.csv',index=False)
