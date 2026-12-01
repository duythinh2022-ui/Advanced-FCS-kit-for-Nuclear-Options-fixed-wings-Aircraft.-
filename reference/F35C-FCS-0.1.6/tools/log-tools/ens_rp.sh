#!/bin/bash
# ens_rp.sh <tag> <t0> <t1> <ta> <tb> [Name=value...] : the replay under 6 plant perturbations; prints peak |beta|, alpha range, p range in [ta,tb]
tag=$1; t0=$2; t1=$3; ta=$4; tb=$5; shift 5
i=0
for pert in "" "MisStab=0.66" "MisStab=0.78" "IScaleRoll=0.93 IScaleYaw=1.05" "IScaleRoll=1.07 IScaleYaw=0.95" "FuelFrac=0.9" "MisRud=0.92" "MisRud=1.08"; do
  i=$((i+1)); ./rp.sh 231006 $t0 $t1 ${tag}_$i "$@" $pert
done
python3 - $tag $ta $tb <<'PY'
import pandas as pd, numpy as np, sys
tag,ta,tb=sys.argv[1],float(sys.argv[2]),float(sys.argv[3]); out=[]
for i in range(1,9):
    d=pd.read_csv(f'rp_{tag}_{i}.csv'); m=(d.t>ta)&(d.t<tb)
    pb=d.p_b[m].values; dp=np.diff(pb)
    # count of roll-rate reversals of more than 15 deg/s (hitches)
    ext=[pb[0]]; 
    for k in range(1,len(pb)-1):
        if (pb[k]-pb[k-1])*(pb[k+1]-pb[k])<0: ext.append(pb[k])
    ext.append(pb[-1]); sw=sum(1 for k in range(1,len(ext)) if abs(ext[k]-ext[k-1])>15)
    out.append((d.beta_b[m].abs().max(), d.alpha_b[m].min(), d.alpha_b[m].max(), sw))
o=np.array(out)
print(tag,'peak|beta| per case:',np.round(o[:,0],1),' mean',o[:,0].mean().round(1),'max',o[:,0].max().round(1),'| roll swings>15 per case',o[:,3].astype(int),'| game peak|beta|',pd.read_csv(f'rp_{tag}_1.csv').pipe(lambda d: d.beta_g[(d.t>ta)&(d.t<tb)].abs().max()).round(1))
PY
