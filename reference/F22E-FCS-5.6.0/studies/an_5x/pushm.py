import pandas as pd,numpy as np,sys
def load(f):
    p='/tmp/'+f+'.pkl'
    try: return pd.read_pickle(p)
    except: 
        d=pd.read_csv('/mnt/user-data/uploads/Nuclear Option/BepInEx/F22E_FCS_'+f+'.csv',low_memory=False); d.to_pickle(p); return d
def rev(x,h):
    dx=np.diff(x); s=np.sign(dx); n=0; ref=x[0]; dirn=0
    for v in x:
        if dirn>=0 and v<ref-h:
            n+=dirn>0; dirn=-1; ref=v
        elif dirn<=0 and v>ref+h:
            n+=dirn<0; dirn=1; ref=v
        elif (dirn>0 and v>ref) or (dirn<0 and v<ref): ref=v
    return n
for f in sys.argv[1:]:
    d=load(f); t=d.t.values; sp=d.sp.values
    st=[i for i in range(1,len(d)) if sp[i]<-0.5 and sp[i-1]>=-0.5 and d.ias.iat[i]>50]
    rows=[]
    for i in st:
        j=i
        while j<len(d)-1 and sp[j]<-0.5: j+=1
        held=t[j]-t[i]
        w=d[(d.t>=t[i]-0.1)&(d.t<=t[j]+1.2)]
        if len(w)<20: continue
        dt=np.median(np.diff(w.t))
        q=w.q.values; e=(w.q-w.qT).values
        jerk=np.abs(np.diff(q,2)).sum()/dt   # q roughness
        rows.append(dict(t=round(t[i],1),held=round(held,2),roll=round(w.sr.abs().max(),1),a0=round(d.alpha.iat[i],1),amin=round(w.alpha.min(),1),
            qerr=round(np.abs(e).max(),1),qrough=round(jerk/len(w),2),tvcRev=rev(w.tvcNow.values,2),stabRev=rev(w.Elevator_L_now.values,2)+rev(w.Elevator_R_now.values,2),
            stabCmdRev=rev(w.Elevator_L_cmd.values,3)+rev(w.Elevator_R_cmd.values,3),nzRough=round(np.abs(np.diff(w.nz.values,2)).mean()*100,2)))
    r=pd.DataFrame(rows)
    print(f,'push-overs',len(r)); print(r.to_string(index=False))
    for k in ('nr','r'):
        x=r[r.roll<0.3] if k=='nr' else r[r.roll>=0.3]
        if len(x): print(' ',('no roll' if k=='nr' else 'with roll'),len(x),'qerr %.1f qrough %.2f tvcRev %.1f stabRev %.1f stabCmdRev %.1f nzRough %.2f'%(x.qerr.mean(),x.qrough.mean(),x.tvcRev.mean(),x.stabRev.mean(),x.stabCmdRev.mean(),x.nzRough.mean()))
