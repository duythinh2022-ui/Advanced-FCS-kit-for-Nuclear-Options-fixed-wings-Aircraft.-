import sys, subprocess, os, numpy as np, warnings; warnings.simplefilter('ignore')
sys.path.insert(0,'/home/claude/src/f35c/bench/calib'); import eqcore
B='/home/claude/src/f35c/bench'
def ev(sets, logs=('230148','231006'), tag='v', data='data/f35c_airframe.json', quiet=False):
    files=[]
    for L in logs:
        out=f'/home/claude/work/logs/eq_{tag}_{L}.csv'
        r=subprocess.run(['dotnet','bin/bench.dll','eqerr',f'log=/home/claude/work/logs/F35C_FCS_20261130_{L}.csv',f'out={out}','every=2']+list(sets),cwd=B,env=dict(os.environ,BENCH_DATA=data),capture_output=True,text=True)
        if r.returncode: print(r.stdout[-400:],r.stderr[-400:]); raise SystemExit
        files.append(out)
    D=eqcore.load(files)
    def lin(x,y):
        m=np.isfinite(x)&np.isfinite(y); x=x[m]; y=y[m]
        return (x*y).sum()/(x*x).sum(), np.sqrt(np.mean((y-x)**2)), np.mean(x-y)
    res={}
    line=[]
    for ax,nm in (('p','roll'),('q','pitch'),('r','yaw')):
        k,rms,b=lin(D[ax+'dot'].values,D[ax+'dot_m'].values); res[nm]=(k,rms,b); line.append(f"{nm} k {k:.2f} rms {rms:.1f} bias {b:+.1f}")
    k,rms,b=lin(D['nzp'].values,D['nz_s'].values); line.append(f"nz k {k:.2f} rms {rms:.2f}")
    if not quiet:
        print(' '.join(sets) or 'baseline'); print('  '+' | '.join(line))
        for ax,nm in (('p','roll'),('q','pitch')):
            o=[]
            for a0,a1 in ((-55,-20),(-20,0),(0,15),(15,30),(30,45),(45,60)):
                m=((D.alpha>=a0)&(D.alpha<a1)).values
                if m.sum()<100: continue
                k,rms,b=lin(D[ax+'dot'].values[m],D[ax+'dot_m'].values[m]); o.append(f"{a0}..{a1}: k {k:.2f} rms {rms:.0f} b {b:+.0f}")
            print('  ',nm,' | '.join(o))
    return D,res
if __name__=='__main__': ev(sys.argv[1:])
