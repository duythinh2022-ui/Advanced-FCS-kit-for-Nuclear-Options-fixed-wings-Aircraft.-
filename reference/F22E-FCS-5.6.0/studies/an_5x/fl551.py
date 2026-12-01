import pandas as pd,numpy as np,sys
F="/mnt/user-data/uploads/Nuclear Option/BepInEx/F22E_FCS_20261130_202239.csv"
d=pd.read_csv(F,low_memory=False)
d.to_pickle('/tmp/fl551.pkl')
a=d[d.ias>50]
print('rows',len(d),'airborne s',round(len(a)*np.median(np.diff(d.t)),1),'t',d.t.min(),d.t.max())
dt=np.median(np.diff(d.t))
# roll reversals: sr crosses from >0.5 to <-0.5 within 0.4 s
sr=d.sr.values; t=d.t.values
ev=[]
last=None
for i in range(1,len(d)):
    if abs(sr[i])>0.5:
        if last is not None and np.sign(sr[i])!=np.sign(sr[last]) and t[i]-t[last]<0.4 and d.ias.iat[i]>50: ev.append(('rev',t[i]))
        last=i
print('reversals',[round(x[1],1) for x in ev])
# push-overs: sp goes below -0.5
sp=d.sp.values
st=[t[i] for i in range(1,len(d)) if sp[i]<-0.5 and sp[i-1]>=-0.5 and d.ias.iat[i]>50]
en=[t[i] for i in range(1,len(d)) if sp[i]>=-0.5 and sp[i-1]<-0.5 and d.ias.iat[i]>50]
print('push starts',[round(x,1) for x in st]); print('push ends',[round(x,1) for x in en])
