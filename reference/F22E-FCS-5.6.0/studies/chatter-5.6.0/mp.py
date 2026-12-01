import csv,sys
f=sys.argv[1]; step=float(sys.argv[2]) if len(sys.argv)>2 else 0.5
t1=float(sys.argv[3]) if len(sys.argv)>3 else 1e9
r=list(csv.DictReader(open(f)))
last=-9
for row in r:
    t=float(row['t'])
    if t>t1: break
    if t-last>=step-1e-6:
        last=t
        print(f"{t:5.2f} ias{float(row['ias']):4.0f} a{float(row['alpha']):5.1f} q{float(row['q']):5.0f} qC{float(row['qCmd']):4.0f} qT{float(row['qT']):4.0f} nz{float(row['nz']):5.1f} sp{float(row['sp']):5.2f} sL{float(row['stabL']):4.0f} fl{float(row['flapL']):4.0f} aUp{float(row['aUp']):4.0f} aDn{float(row['aDn']):4.0f} th{float(row['theta']):4.0f} b{float(row['beta']):4.1f}")
