import sys, re; sys.path.insert(0,'/home/claude/work/t'); from cm import cms
extra=[a for a in sys.argv[1:] if '=' in a and not a.startswith(('ias=','jets='))]
ias=[a[4:] for a in sys.argv[1:] if a.startswith('ias=')]; ias=float(ias[0]) if ias else 300
jets=[a[5:] for a in sys.argv[1:] if a.startswith('jets=')]; jets=jets[0].split(',') if jets else ['r22','f35']
def tab(jet,stab,ex):
    o=cms(jet,stab,ias=ias,extra=ex if jet=='f35' else ())
    return {float(m.group(1)):(float(m.group(2)),float(m.group(3))) for m in re.finditer(r'alpha\s+([-\d.]+)\s+pitchAcc\s+([-\d.]+).*?nz\s+([-\d.]+)',o)}
T={(j,s):tab(j,s,extra) for j in jets for s in (0,35,-30)}
print(f"ias {ias}  pitch accel deg/s^2 (stab 0 | +35 TE up | -30 TE down), nz at stab 0")
print("alpha | "+" | ".join(f"{j}:  s0   +35   -30   nz" for j in jets))
for a in sorted(T[(jets[0],0)]):
    print(f"{a:5.0f} | "+" | ".join(f"{T[(j,0)][a][0]:8.1f} {T[(j,35)][a][0]:6.1f} {T[(j,-30)][a][0]:6.1f} {T[(j,0)][a][1]:5.2f}" for j in jets))
