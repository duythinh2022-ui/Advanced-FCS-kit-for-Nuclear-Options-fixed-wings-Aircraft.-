import csv,sys
# zz.py file [col=tgtX] [thr=0.3] : runs of consecutive-tick alternation in a column
f=sys.argv[1]; col=sys.argv[2] if len(sys.argv)>2 else 'tgtX'; thr=float(sys.argv[3]) if len(sys.argv)>3 else 0.3
R=list(csv.DictReader(open(f))); x=[float(r[col]) for r in R]
runs=[];cur=0
for i in range(2,len(x)):
    d1=x[i]-x[i-1];d0=x[i-1]-x[i-2]
    if d1*d0<0 and abs(d1)>thr and abs(d0)>thr: cur+=1
    else:
        if cur>=4: runs.append((R[i-cur]['t'],cur))
        cur=0
print(f,col,runs)
