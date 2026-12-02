import sys, numpy as np, pandas as pd, rb, buzz
tag=sys.argv[1]; W=rb.windows(); n=int(rb.WIN*60)+1
def hp(x,k=13):
    return x-pd.Series(x).rolling(k,center=True,min_periods=1).mean().values
acc={}
for (k,f,t0) in W:
    try:
        g=rb.load(f'out/{tag}/g_{k}_{t0}.csv'); dc=pd.read_csv(f'out/{tag}/d_{k}_{t0}.csv').iloc[-n:].reset_index(drop=True)
    except Exception as e: continue
    t=np.arange(len(g))/60.0; m=np.zeros(len(g),bool); m[30:]=True; m&=(g.ias.values>40)
    am=np.zeros(len(g),bool)
    for s in buzz.S:
        mk,_=buzz.trains(g[s+'_now'].values.astype(float),t,amp=1.0); am|=mk
    for c in ['Ax','Ay','Az','Px','Py','Pz','Fx','Fy','Fz','Ox','Oy','Oz']:
        h=hp(dc[c].values.astype(float))
        a=acc.setdefault(c,[0,0,0,0]); a[0]+=(h[m&am]**2).sum(); a[1]+=(m&am).sum(); a[2]+=(h[m&~am]**2).sum(); a[3]+=(m&~am).sum()
    tot=dc[['Ax','Px','Fx','Ox']].sum(axis=1).values, dc[['Ay','Py','Fy','Oy']].sum(axis=1).values, dc[['Az','Pz','Fz','Oz']].sum(axis=1).values
    for c,v in zip(['Tx','Ty','Tz'],tot):
        h=hp(v); a=acc.setdefault(c,[0,0,0,0]); a[0]+=(h[m&am]**2).sum(); a[1]+=(m&am).sum(); a[2]+=(h[m&~am]**2).sum(); a[3]+=(m&~am).sum()
print('high-pass (>~4.6 Hz) RMS of each demand part, deg/s^2: inside 1-deg chatter trains / outside')
for ax in 'xyz':
    print(ax,' '.join(f"{p}={np.sqrt(acc[p+ax][0]/max(1,acc[p+ax][1])):.2f}/{np.sqrt(acc[p+ax][2]/max(1,acc[p+ax][3])):.2f}" for p in 'APFOT'))
