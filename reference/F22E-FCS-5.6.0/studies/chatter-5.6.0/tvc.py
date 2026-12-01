import sys, numpy as np, pandas as pd, rb, buzz
def tvc(tag):
    W=rb.windows(); out={}
    for a in (0.3,1,2):
        n=0; d=0
        for (k,f,t0) in W:
            try: g=rb.load(f'/home/claude/work22/out/{tag}/g_{k}_{t0}.csv')
            except Exception: continue
            t=np.arange(len(g))/60.0; m=np.zeros(len(g),bool); m[30:]=True; m&=(g.ias.values>40)
            mk,_=buzz.trains(g['tvcNow'].values.astype(float),t,amp=a); n+=mk[m].sum(); d+=m.sum()
        out[a]=round(100*n/max(1,d),2)
    return out
if __name__=='__main__':
    for tag in sys.argv[1:]: print(tag,'nozzle chatter %',tvc(tag))
