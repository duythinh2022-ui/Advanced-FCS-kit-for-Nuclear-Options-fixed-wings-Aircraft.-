import csv,subprocess,os,sys
B='/home/claude/src/f35c/bench'
L=sys.argv[1]; t0=float(sys.argv[2]); t1=float(sys.argv[3]); fa=sys.argv[4]; step=float(sys.argv[5]) if len(sys.argv)>5 else 0.5
old=[l.strip() for l in open('/home/claude/work/old_airframe.txt') if l.strip()]
def rp(tag,extra):
    g=f'/home/claude/work/mpo/rp_{tag}.csv'
    env=dict(os.environ,GAMECSV=g,BENCH_DATA=B+'/data/f35c_airframe.json')
    subprocess.run(['dotnet','bin/bench.dll','replay',f'log={L}',f't0={t0}',f't1={t1}','out=/home/claude/work/mpo/rp_'+tag+'_o.csv','stickLp=0.05',f'FlightAssist={fa}']+extra,cwd=B,env=env,capture_output=True,text=True)
    d=list(csv.DictReader(open(g))); o={}
    for i,row in enumerate(d): o[round((t0+i/60.0)/step)*step]=tuple(float(row[k]) for k in ('alpha','q','beta','ias','qCmd','sp'))
    return o
fl={}
r=csv.reader(open(L)); h=next(r); ix={n:i for i,n in enumerate(h)}
for row in r:
    try: t=float(row[0])
    except: continue
    if t0<=t<=t1: fl[round(t/step)*step]=tuple(float(row[ix[k]]) for k in ('alpha','q','beta','ias','qCmd','sp'))
a=rp('old',old); b=rp('new',sys.argv[6].split(';') if len(sys.argv)>6 and sys.argv[6] else [])
print('t     flight | bench old airframe | bench new')
for t in sorted(fl):
    if t in a and t in b: print(f"{t:6.1f} "+' | '.join(f"a{x[0]:5.0f} q{x[1]:4.0f} b{x[2]:4.0f} v{x[3]:4.0f} qC{x[4]:4.0f} sp{x[5]:5.2f}" for x in (fl[t],a[t],b[t])))
