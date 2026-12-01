import pandas as pd, numpy as np, sys, glob, re
def stats(tag):
    rows=[]
    files=sorted(glob.glob(f'rp_{tag}_w*.csv'), key=lambda f:int(re.search(r'_w(\d+)',f).group(1)))
    for f in files:
        d=pd.read_csv(f); d=d[d.t>=d.t.iloc[0]+1.0]
        if len(d)<20: continue
        def swings(p):
            p=np.asarray(p); ext=[p[0]]
            for k in range(1,len(p)-1):
                if (p[k]-p[k-1])*(p[k+1]-p[k])<0: ext.append(p[k])
            ext.append(p[-1]); return sum(1 for k in range(1,len(ext)) if abs(ext[k]-ext[k-1])>15)
        full=d.sr.abs()>0.8
        rows.append(dict(t0=d.t.iloc[0], bb=d.beta_b.abs().max(), bg=d.beta_g.abs().max(), sw_b=swings(d.p_b), sw_g=swings(d.p_g),
                         pm_b=d.p_b.abs()[full].mean() if full.sum()>10 else np.nan, pm_g=d.p_g.abs()[full].mean() if full.sum()>10 else np.nan,
                         amax_b=d.alpha_b.max(), amax_g=d.alpha_g.max(), amin_b=d.alpha_b.min(), amin_g=d.alpha_g.min(),
                         qsw_b=swings(d.q_b), qsw_g=swings(d.q_g)))
    return pd.DataFrame(rows)
if __name__=='__main__':
    tags=sys.argv[1:]; S={t:stats(t) for t in tags}
    a=S[tags[0]]
    print('window  | game: |b|max swings |p|full amax amin | '+' | '.join(f'{t}: |b|max swings |p|full amax amin' for t in tags))
    for i in range(len(a)):
        r=a.iloc[i]
        line=f"{r.t0:6.0f}  | {r.bg:10.1f} {r.sw_g:6.0f} {r.pm_g:7.0f} {r.amax_g:5.0f} {r.amin_g:5.0f} | "
        for t in tags:
            x=S[t].iloc[i]; line+=f"{x.bb:10.1f} {x.sw_b:6.0f} {x.pm_b:7.0f} {x.amax_b:5.0f} {x.amin_b:5.0f} | "
        print(line)
    print('TOTAL   | game: mean peak|b| %.1f max %.1f swings %d'%(a.bg.mean(),a.bg.max(),a.sw_g.sum()), ' | '.join('%s: mean peak|b| %.1f max %.1f swings %d mean|p|full %.0f pitch swings %d amax %.1f amin %.1f'%(t,S[t].bb.mean(),S[t].bb.max(),S[t].sw_b.sum(),S[t].pm_b.mean(),S[t].qsw_b.sum(),S[t].amax_b.max(),S[t].amin_b.min()) for t in tags), '| game mean|p|full %.0f pitch swings %d'%(a.pm_g.mean(),a.qsw_g.sum()))
