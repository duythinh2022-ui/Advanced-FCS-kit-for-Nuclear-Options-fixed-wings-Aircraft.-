import warnings; warnings.simplefilter("ignore")
import sys, pandas as pd, numpy as np; sys.path.insert(0,'/home/claude/work/t'); from run import vvroll
f=sys.argv[1]; dt=float(sys.argv[2]) if len(sys.argv)>2 else 0.2; span=float(sys.argv[3]) if len(sys.argv)>3 else 4.6
cols=sys.argv[4].split(',') if len(sys.argv)>4 else ['ias','alpha','beta','p','q','r','stabL','stabR','flL','flR','ailL','ailR','rudL','rudR']
d=pd.read_csv(f); d['vv']=vvroll(d)
i0=d.index[d.sr.abs()>0.5][0] if (d.sr.abs()>0.5).any() else d.index[(d.sp.diff().abs()>0.5)][-1]
t0=d.t[i0]; cols=[c for c in cols if c in d.columns]+['vv']
print('  dt  '+' '.join(f'{c:>6}' for c in cols))
for x in np.arange(-0.2,span,dt):
    r=d.iloc[(d.t-(t0+x)).abs().idxmin()]
    print(f'{x:5.1f} '+' '.join(f'{r[c]:6.1f}' for c in cols))
