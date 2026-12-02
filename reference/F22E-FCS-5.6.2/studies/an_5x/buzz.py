#!/usr/bin/env python3
"""buzz.py <tag>... : sustained buzz of ACTUAL surfaces over 104 cases (battery mid CG on/off + prel/prelon/grel/grelon).
flip = a surface reverses direction with both adjacent steps > TH deg (0.2); episode = run of consecutive flip ticks of one surface. Prints episodes >=8, 4-7, longest, ticks in runs >=4, total seconds.
tag 'old' = 5.2.0 (battery gold_on / gnew_off), LIST=1 lists episodes >= 6 ticks."""
import sys,glob,os,numpy as np,pandas as pd
S=['stabL','stabR','flapL','flapR','ailL','ailR','rudL','rudR','tvc']; TH=float(os.environ.get('TH','0.2'))
def dirs(tag):
    if tag=='old': b=['gold_on_0.0','gnew_off_0.0']
    else: b=[f'{tag}_on_0.0',f'{tag}_off_0.0']
    return b+([] if os.environ.get('BAT') else [f'{s}_{tag}' for s in ('prel','prelon','grel','grelon')])
for tag in sys.argv[1:]:
    e8=e4=tk=0; lg=0; n=0; secs=0; L=[]
    for dname in dirs(tag):
        for f in sorted(glob.glob(f'/home/claude/w/runs/{dname}/*.csv')):
            d=pd.read_csv(f,usecols=S+['t']); n+=1; secs+=len(d)/60.0
            for s in S:
                dv=np.diff(d[s].values); fl=(dv[1:]*dv[:-1]<0)&(np.abs(dv[1:])>TH)&(np.abs(dv[:-1])>TH)
                i=0
                while i<len(fl):
                    if fl[i]:
                        j=i
                        while j<len(fl) and fl[j]: j+=1
                        k=j-i
                        if k>=8: e8+=1
                        elif k>=4: e4+=1
                        if k>=4: tk+=k
                        lg=max(lg,k)
                        if k>=6: L.append((k,dname,os.path.basename(f),round(float(d.t.values[i+1]),2),s,round(float(np.abs(dv[i:j+1]).max()),2)))
                        i=j
                    else: i+=1
    print(f"{tag:8s} cases {n} ({secs:.0f} s): episodes >=8 ticks {e8}, 4-7 ticks {e4}, longest {lg}, ticks in runs >=4: {tk}")
    if os.environ.get('LIST'):
        for x in sorted(L,reverse=True): print('   ',x)
