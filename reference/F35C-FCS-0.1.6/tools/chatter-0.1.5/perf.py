import sys, numpy as np, pandas as pd, rb, buzz, warnings
warnings.filterwarnings('ignore')
def perf(tag):
    W=rb.windows(); A=[]
    for (k,f,t0) in W:
        try: g=rb.load(f'out/{tag}/g_{k}_{t0}.csv')
        except Exception: continue
        g=g.iloc[30:]; g=g[g.ias>40]
        A.append(g[['p','pCmd','q','qT','r','rCmd','beta','alpha','unmetX','unmetZ','ias']])
    d=pd.concat(A)
    return dict(ep=np.sqrt(((d.p-d.pCmd)**2).mean()), eq=np.sqrt(((d.q-d.qT)**2).mean()), er=np.sqrt(((d.r-d.rCmd)**2).mean()),
                beta_rms=np.sqrt((d.beta**2).mean()), beta99=d.beta.abs().quantile(0.99), beta_max=d.beta.abs().max(), p_abs=d.p.abs().mean(), q_abs=d.q.abs().mean(), amax=d.alpha.max(), amin=d.alpha.min())
if __name__=='__main__':
    rows=[]
    for tag in sys.argv[1:]:
        s=rb.score_tag(tag); p=perf(tag)
        rows.append(dict(tag=tag, c03=s['mean'][0], c1=s['mean'][1], c2=s['mean'][2], c4=s['mean'][3], any1=s['any'][1], **{k:round(v,2) for k,v in p.items()}))
    print(pd.DataFrame(rows).to_string(index=False))
