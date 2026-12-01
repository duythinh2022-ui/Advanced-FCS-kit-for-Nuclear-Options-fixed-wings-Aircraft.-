import subprocess, os, sys, re
from run import B
def cms(jet, stab, ias=300, extra=(), a0=-55,a1=60,da=5):
    d,data,base=B[jet]; env=dict(os.environ, BENCH_DATA=os.path.join(d,data))
    r=subprocess.run(['dotnet','bin/bench.dll','cmsweep',f'ias={ias}',f'stab={stab}','tvc=0',f'a0={a0}',f'a1={a1}',f'da={da}']+base+list(extra),cwd=d,env=env,capture_output=True,text=True)
    return r.stdout
if __name__=="__main__":
    extra=[a for a in sys.argv[1:] if '=' in a]
    out=cms('f35',0,extra=extra); print(out[:1500])
