#!/usr/bin/env python3
# cm.py "Name=val;..." [ias] : static pitch-accel range over stab positions vs AoA
import sys,subprocess,os,numpy as np
B='/home/claude/src/f22e552/f22/bench'
FO="-64:0.0000,-56:-0.4000,-50:-0.4000,-46:-0.4000,-40:0.0000,-2:0.0000,0:0.0009,2:0.0292,4:0.0504,6:0.0672,8:0.0876,10:0.1058,12:0.1232,14:0.1144,16:0.1022,18:0.0820,20:0.0630,22:0.0495,24:0.0360,26:0.0232,28:0.0000,30:0.0000,32:-0.0318,34:-0.0601,36:-0.0849,38:-0.1167,40:-0.0644,42:0.0000,49:0.0000,53:0.2000,55:0.0000"
AO="-64:0.0000,-56:1.1208,-50:1.1208,-46:1.1208,-40:0.0000,-2:0.0000,0:-0.0026,2:-0.0817,4:-0.1410,6:-0.1877,8:-0.2446,10:-0.2957,12:-0.3442,14:-0.3196,16:-0.2855,18:-0.2290,20:-0.1761,22:-0.1382,24:-0.1007,26:-0.0647,28:-0.0000,30:-0.0000,32:0.0888,34:0.1679,36:0.2371,38:0.3261,40:0.1800,42:-0.0000,49:0.0000,53:-0.5604,55:0.0000"
NOWALL=[f'ForeLiftOffset={FO},180:0.0000',f'AftLiftOffset={AO},180:0.0000']
def sweep(args,ias=300,a0=50,a1=170,da=2,stabs=(35,25,15,5,-5,-15,-25,-30)):
    env=dict(os.environ,BENCH_DATA=B+'/data/airframe_cal.json'); R={}
    from concurrent.futures import ThreadPoolExecutor
    def one(st):
        o=subprocess.run(['dotnet','bin/bench.dll','cmsweep',f'ias={ias}',f'stab={st}',f'a0={a0}',f'a1={a1}',f'da={da}']+args,cwd=B,env=env,capture_output=True,text=True).stdout
        return st,{float(l.split()[1]):float(l.split()[3]) for l in o.splitlines() if l and not l.startswith('#') and len(l.split())>3}
    with ThreadPoolExecutor(2) as ex:
        for st,d in ex.map(one,stabs): R[st]=d
    return R
if __name__=='__main__':
    args=[a for a in sys.argv[1].split(';') if a] if len(sys.argv)>1 else []
    if 'NOWALL' in args: args.remove('NOWALL'); args+=NOWALL
    ias=float(sys.argv[2]) if len(sys.argv)>2 else 300
    R=sweep(args,ias)
    A=sorted(R[35].keys())
    print('aoa   lo    hi   mid  half  @+35')
    for a in A:
        v=[R[s][a] for s in R]; print(f'{a:4.0f} {min(v):5.0f} {max(v):5.0f} {(min(v)+max(v))/2:5.0f} {(max(v)-min(v))/2:5.0f} {R[35][a]:5.0f}')
