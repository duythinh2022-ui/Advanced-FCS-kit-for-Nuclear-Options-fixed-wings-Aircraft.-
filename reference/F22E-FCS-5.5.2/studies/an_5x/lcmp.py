import sys,json,os,numpy as np,pandas as pd,warnings; warnings.filterwarnings('ignore')
evf,A,B=sys.argv[1:4]; R='/home/claude/w/runs/latwin'; ev=json.load(open(evf)); rows=[]
def rv(v):
    dv=np.diff(v); return int(((dv[1:]*dv[:-1]<0)&(np.abs(dv[1:])>3)&(np.abs(dv[:-1])>3)).sum())
def m(f,t0):
    d=pd.read_csv(f); w=d[d.t>=t0]
    x=pd.Series(np.abs(w.pS_b.values)).rolling(5,center=True,min_periods=1).mean().values
    held=w[w.sr.abs()>0.9]; dip=0.0
    if len(held)>10:
        xh=pd.Series(np.abs(held.pS_b.values)).rolling(5,center=True,min_periods=1).mean().values; dip=float((np.maximum.accumulate(xh)-xh).max())
    return dict(slip=w.beta_b.abs().max(),ps=float(np.abs(w.pS_b).mean()),pk=float(np.abs(w.pS_b).max()),amax=w.alpha_b.max(),amin=w.alpha_b.min(),qe=float((w.q_b-w.qT).abs().max()),dip=dip,rev=rv(w.stabLcmd_b.values)+rv(w.stabRcmd_b.values),p=w.pS_b.values,a=w.alpha_b.values,slipg=w.beta_g.abs().max())
for k,e in enumerate(ev):
    fa,fb=f'{R}/{A}/e{k:03d}.csv',f'{R}/{B}/e{k:03d}.csv'
    if not(os.path.exists(fa) and os.path.exists(fb)): continue
    a,b=m(fa,e['t']),m(fb,e['t']); n=min(len(a['p']),len(b['p']))
    rows.append(dict(k=k,t=round(e['t'],1),kind=e['kind'],aoa=round(e['alpha'],1),ias=round(e['ias']*3.6),tw=round(e.get('tw',0),2),ggov=round(e.get('govmin',1),2),dPmax=np.abs(a['p'][:n]-b['p'][:n]).max(),dAmax=np.abs(a['a'][:n]-b['a'][:n]).max(),
        psA=a['ps'],psB=b['ps'],pkA=a['pk'],pkB=b['pk'],slipA=a['slip'],slipB=b['slip'],game=a['slipg'],amaxA=a['amax'],amaxB=b['amax'],qeA=a['qe'],qeB=b['qe'],dipA=a['dip'],dipB=b['dip'],revA=a['rev'],revB=b['rev']))
D=pd.DataFrame(rows); pd.set_option('display.width',260); pd.set_option('display.max_rows',300)
same=D[(D.dPmax<3)&((D.slipA-D.slipB).abs()<0.3)]; ch=D.drop(same.index)
print(f'{A} -> {B}: {len(D)} events, same (max |d roll rate| < 3 deg/s, slip within 0.3 deg) {len(same)}, changed {len(ch)}')
print(ch.round(1).to_string(index=False))
print('changed: mean roll rate %.1f -> %.1f ; slip mean %.2f -> %.2f, worse >0.3 in %d, better in %d, worst +%.1f ; AoA max worse by >0.5 in %d (worst +%.2f) ; max|q-qT| mean %.2f -> %.2f ; roll dip mean %.1f -> %.1f ; stab cmd reversals all events %d -> %d'%(ch.psA.mean(),ch.psB.mean(),ch.slipA.mean(),ch.slipB.mean(),(ch.slipB>ch.slipA+0.3).sum(),(ch.slipB<ch.slipA-0.3).sum(),(ch.slipB-ch.slipA).max(),(ch.amaxB>ch.amaxA+0.5).sum(),(ch.amaxB-ch.amaxA).max(),ch.qeA.mean(),ch.qeB.mean(),ch.dipA.mean(),ch.dipB.mean(),D.revA.sum(),D.revB.sum()))
print('events where the game governor was below 0.99: %d, of which changed %d ; events where it was not: %d, of which changed %d'%((D.ggov<0.99).sum(),(ch.ggov<0.99).sum(),(D.ggov>=0.99).sum(),(ch.ggov>=0.99).sum()))
