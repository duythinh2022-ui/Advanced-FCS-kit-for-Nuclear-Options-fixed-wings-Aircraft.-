import pandas as pd, numpy as np, warnings, sys; warnings.simplefilter('ignore')
f,t0,t1,dt=sys.argv[1],float(sys.argv[2]),float(sys.argv[3]),float(sys.argv[4])
cols=sys.argv[5].split(',')
d=pd.read_csv(f,low_memory=False)
al={'sL':'Elevator_L_now','sR':'Elevator_R_now','fL':'Flap_L_now','fR':'Flap_R_now','aL':'Aileron_L_now','aR':'Aileron_R_now','rL':'Rudder_L_now','rR':'Rudder_R_now','sLc':'Elevator_L_cmd','sRc':'Elevator_R_cmd','fLc':'Flap_L_cmd','fRc':'Flap_R_cmd','aLc':'Aileron_L_cmd','aRc':'Aileron_R_cmd','rLc':'Rudder_L_cmd','rRc':'Rudder_R_cmd'}
print('      t '+' '.join(f'{c:>6}' for c in cols))
for t in np.arange(t0,t1,dt):
    r=d.iloc[(d.t-t).abs().values.argmin()]
    print(f"{r.t:7.2f} "+' '.join(f"{float(r[al.get(c,c)]):6.1f}" for c in cols))
