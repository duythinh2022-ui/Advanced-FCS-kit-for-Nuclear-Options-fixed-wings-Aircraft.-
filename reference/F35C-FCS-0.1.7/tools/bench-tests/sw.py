import sys, subprocess; sys.path.insert(0,'/home/claude/work/t'); from offs import tables
# sw.py <script> <c list> [neg list] [other args]: runs script for f35 with the high-AoA nose-up couple c (dCL fore) and negative-AoA nose-down couple n
scr=sys.argv[1]; cs=[float(x) for x in sys.argv[2].split(',')]; ns=[float(x) for x in sys.argv[3].split(',')] if len(sys.argv)>3 and sys.argv[3][0] in '0123456789.-' and '=' not in sys.argv[3] else [0.0]
rest=[a for a in sys.argv[3:] if '=' in a]
def knots(c,n):
    k={}
    if c: k.update({44:0,50:c,60:c,66:0})
    if n: k.update({-4:0,-20:0,-30:-n*0.5,-40:-n,-50:-n,-56:-n,-64:0})
    return k
for c in cs:
    for n in ns:
        F,A=tables(knots(c,n))
        print(f"--- c={c} n={n}", flush=True)
        r=subprocess.run(['python3','-I',scr,'jets=f35',f'ForeLiftOffset={F}',f'AftLiftOffset={A}']+rest,capture_output=True,text=True)
        print("\n".join(l for l in r.stdout.splitlines() if l.startswith('f35') or 'f35:' in l or l[:5].strip().lstrip('-').isdigit()) or r.stdout[-600:]+r.stderr[-600:])
