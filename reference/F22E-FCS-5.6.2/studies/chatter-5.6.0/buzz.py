# Chatter scorer. A swing = travel between two successive turning points of a surface trace, at least AMP deg.
# A train = 3 or more consecutive swings, each lasting under TMAX s. Ticks inside trains are "chatter".
import numpy as np, pandas as pd
S=['Elevator_L','Elevator_R','Flap_L','Flap_R','Aileron_L','Aileron_R','Rudder_L','Rudder_R']
def turning(x, amp):
    # hysteresis turning points (zig-zag with threshold amp): returns indices of extrema
    idx=[0]; d=0; ext=0
    for i in range(1,len(x)):
        if d==0:
            if abs(x[i]-x[idx[0]])>=amp: d=1 if x[i]>x[idx[0]] else -1; ext=i
        elif d==1:
            if x[i]>x[ext]: ext=i
            elif x[ext]-x[i]>=amp: idx.append(ext); d=-1; ext=i
        else:
            if x[i]<x[ext]: ext=i
            elif x[i]-x[ext]>=amp: idx.append(ext); d=1; ext=i
    idx.append(ext if d!=0 else len(x)-1)
    return idx
def trains(x,t,amp=0.3,tmax=0.2,nmin=3):
    x=np.asarray(x,float); t=np.asarray(t,float)
    tp=turning(x,amp); mk=np.zeros(len(x),bool); runs=[]
    # swings between tp[k] and tp[k+1]
    k=1; n=len(tp)
    i=1
    while i<n-1:
        j=i
        while j<n-1 and t[tp[j+1]]-t[tp[j]]<tmax: j+=1
        # swings i..j-1 are short (tp[i]->tp[i+1] ... tp[j-1]->tp[j])
        if j-i>=nmin:
            mk[tp[i]:tp[j]+1]=True; runs.append((t[tp[i]],t[tp[j]],j-i,float(np.max(np.abs(np.diff(x[tp[i:j+1]]))))))
        i=max(j,i+1)
    return mk,runs
def score(df,tcol='t',suffix='_now',mask=None,amp=0.3):
    t=df[tcol].values; out={}; anym=np.zeros(len(df),bool)
    if mask is None: mask=np.ones(len(df),bool)
    R={}
    for s in S:
        mk,runs=trains(df[s+suffix].values,t,amp=amp); out[s]=100*mk[mask].mean(); anym|=mk; R[s]=runs
    out['mean']=float(np.mean([out[s] for s in S])); out['any']=100*anym[mask].mean()
    return out,R,anym
if __name__=='__main__':
    import sys
    for f in sys.argv[1:]:
        d=pd.read_csv(f,low_memory=False)
        m=(d.ias>40).values
        for suf in ['_now','_cmd']:
            o,R,am=score(d,suffix=suf,mask=m)
            print(f.split('_')[-1][:6],suf,'air s',round(m.sum()/60,1),' '.join(f"{k[:2]+k[-1] if '_' in k else k}={v:.1f}" for k,v in o.items()))
