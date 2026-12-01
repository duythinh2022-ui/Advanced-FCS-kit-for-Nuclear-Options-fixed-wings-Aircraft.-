import sys, warnings; warnings.simplefilter('ignore'); sys.path.insert(0,'/home/claude/work/t'); from run import *; from offs import tables
A=sys.argv[1:]; jet=A[0]
def opt(k,d):
    v=[a.split('=',1)[1] for a in A[1:] if a.startswith(k+'=')]; return v[0] if v else d
n=float(opt('n','0')); ias=opt('ias','250'); thr=opt('thr','1'); extra=[a for a in A[1:] if '=' in a and not a.startswith(('n=','ias=','nk=','thr=','c=','ck=','cols='))]
c=float(opt('c','0'))
if c:
    k=eval(opt('ck','{44:0,50:c,60:c,66:0}')); F,Af=tables(k); extra+=[f'ForeLiftOffset={F}',f'AftLiftOffset={Af}']
if n:
    k=eval(opt('nk','{-4:0,-20:0,-30:-n*0.5,-40:-n,-50:-n,-56:-n,-64:0}')); F,Af=tables(k); extra+=[f'ForeLiftOffset={F}',f'AftLiftOffset={Af}']
d=run(jet,[f'iasKmh={ias}','alt=3000',f'throttle={thr}','pull=1','hold=7','prof=0:0,0.05:1,8:1'],f'push_{ias}',extra)
t0=d.t[d.index[d.sp>0.5][0]]
cols=opt('cols','ias,alpha,q,qCmd,alphaCmd,stabL,flapL,ailL,rudL,aUp,aDn,nz').split(',')
print('    t '+' '.join(f'{c:>7}' for c in cols))
for t in [0.25,0.5,0.75,1,1.25,1.5,1.75,2,2.5,3,3.5,4,5,6]:
    r=d.iloc[(d.t-t0-t).abs().idxmin()]; print(f'{t:5.2f} '+' '.join(f'{r[c]:7.1f}' for c in cols))
def tt(a):
    i=d.index[(d.t>t0)&(d.alpha>=a)]; return (d.t[i[0]]-t0) if len(i) else float('nan')
print(f"SUM {jet} n={n} t(30) {tt(30):.2f} t(50) {tt(50):.2f} t(54) {tt(54):.2f}  max {d.alpha.max():.2f}  qmax {d.q.max():.1f}")
