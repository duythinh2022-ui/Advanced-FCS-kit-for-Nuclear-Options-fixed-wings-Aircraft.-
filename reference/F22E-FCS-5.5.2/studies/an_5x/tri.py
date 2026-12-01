#!/usr/bin/env python3
"""tri.py <base_on> <base_off> <tagB> [tagC] : battery sideslip / roll vs a baseline, per case (runs/<tag>_<mode>_<cg>)."""
import sys,glob,os,numpy as np,pandas as pd,warnings; warnings.filterwarnings('ignore')
sys.argv=[sys.argv[0],'x','y','on']+sys.argv[1:]; 
import importlib.util
src=open('/home/claude/w/an/gcmp.py').read().split("rows=[]")[0]
A,B,mode='x','y','on'; exec(src.replace("A,B,mode=sys.argv[1:4]","pass"))
bon,boff=sys.argv[4],sys.argv[5]; tags=sys.argv[6:]
rows=[]
for mode,base in (('on',bon),('off',boff)):
    for cg in ('-0.05','0.0','0.05'):
        for f in sorted(glob.glob(f'{R}/{base}_{mode}_{cg}/*.csv')):
            a=met(f); row=dict(mode=mode,cg=cg,case=a['case'],slip0=a['slip'],rate0=a['rate'],ov0=a['ov'],qe0=a['qe'],rev0=a['rev'])
            for i,t in enumerate(tags):
                g=f.replace(f'{base}_{mode}',f'{t}_{mode}')
                if os.path.exists(g):
                    b=met(g); row.update({f'slip{i+1}':b['slip'],f'rate{i+1}':b['rate'],f'ov{i+1}':b['ov'],f'qe{i+1}':b['qe'],f'rev{i+1}':b['rev']})
            rows.append(row)
D=pd.DataFrame(rows); pd.set_option('display.width',250); pd.set_option('display.max_rows',300)
for i,t in enumerate(tags):
    k=str(i+1)
    for mode in ('on','off'):
        d=D[D['mode']==mode]; ds=d['slip'+k]-d.slip0
        print(f"{t} vs base, TVC {mode}: n {len(d)} | slip mean {d.slip0.mean():.2f} -> {d['slip'+k].mean():.2f}; worse >1: {(ds>1).sum()}, >0.5: {(ds>0.5).sum()}, better >1: {(ds<-1).sum()}, worst {ds.max():+.1f} | roll mean {d.rate0.mean():.1f} -> {d['rate'+k].mean():.1f}, slower >3: {((d['rate'+k]-d.rate0)<-3).sum()}, faster >3: {((d['rate'+k]-d.rate0)>3).sum()} | ov worst {d.ov0.max():.2f} -> {d['ov'+k].max():.2f} | qe mean {d.qe0.mean():.2f} -> {d['qe'+k].mean():.2f} | rev {int(d.rev0.sum())} -> {int(d['rev'+k].sum())}")
k=str(len(tags)); w=D[(D['slip'+k]-D.slip0)>0.5].sort_values('case')
cols=['mode','cg','case','slip0']+[f'slip{i+1}' for i in range(len(tags))]+['rate0']+[f'rate{i+1}' for i in range(len(tags))]
print('cases where the last tag has more sideslip than base by >0.5 deg:'); print(w[cols].round(1).to_string(index=False))
D.to_csv('/home/claude/w/runs/tri_last.csv',index=False)
