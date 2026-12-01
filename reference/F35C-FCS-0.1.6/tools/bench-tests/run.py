import subprocess, sys, os, pandas as pd, numpy as np, io
B={'r22':('/home/claude/src/f22/bench','data/airframe_cal.json',['DisableTVC=true']), 'f35':('/home/claude/src/f35c/bench',os.environ.get('F35DATA','data/f35c_airframe.json'),[])}
def run(jet, args, tag, extra=()):
    d,data,base=B[jet]
    csv=f'/home/claude/work/t/out/{tag}_{jet}.csv'; os.makedirs(os.path.dirname(csv),exist_ok=True)
    env=dict(os.environ, BENCH_DATA=os.path.join(d,data))
    r=subprocess.run(['dotnet','bin/bench.dll','one']+list(args)+base+list(extra)+[f'csv={csv}'],cwd=d,env=env,capture_output=True,text=True)
    if r.returncode!=0 or not os.path.exists(csv): print(r.stdout[-800:], r.stderr[-800:]); raise SystemExit(1)
    return pd.read_csv(csv)
def vvroll(d):
    # velocity-vector roll rate (deg/s): body rates projected on the velocity direction
    a=np.radians(d.alpha); b=np.radians(d.beta)
    return d.p*np.cos(a)*np.cos(b)+d.r*np.sin(a)*np.cos(b)+0*d.q
