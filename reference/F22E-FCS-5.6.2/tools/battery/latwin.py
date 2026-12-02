#!/usr/bin/env python3
"""Log-wide lateral A/B (27 Nov 2026, 5.2.0): every lateral-stick event at AoA > 12 deg in the given logs, replayed on the bench
from the logged state (pitch pinned until the event, free after), once per variant. Tom's acceptance rule for a targeted fix:
the replays must come out the same as the previous version everywhere except the problem cases.
usage: latwin.py mk <out.json> <log...>          cut the event list
       latwin.py run <events.json> <tag> [Name=value ...]
       latwin.py cmp <events.json> <tagA> <tagB>"""
import sys, os, json, subprocess, numpy as np, pandas as pd
import os as _o, sys as _s; _s.path.insert(0, _o.path.dirname(_o.path.abspath(__file__))); from _paths import *  # kit 5.1: paths relative to this tree
from concurrent.futures import ThreadPoolExecutor
B = BENCH; R = RUNS + '/latwin'
env = dict(os.environ)

def mk(out, logs):
    ev = []
    for lg in logs:
        d = pd.read_csv(lg, usecols=['t', 'alpha', 'sr', 'ias', 'tvcNow'])
        t = d.t.values; sr = d.sr.values; a = d.alpha.values
        last = -9.0
        for i in range(1, len(d)):
            # stick-in (|sr| crosses 0.5), reversal (sign change with |sr| > 0.5 on both sides within 0.5 s) or release (crosses below 0.2)
            kind = None
            if abs(sr[i]) >= 0.5 > abs(sr[i - 1]): kind = 'in'
            elif abs(sr[i]) < 0.2 <= abs(sr[i - 1]): kind = 'rel'
            if kind is None: continue
            j = max(0, i - 30)
            if kind == 'in' and np.sign(sr[j]) == -np.sign(sr[i]) and abs(sr[j]) > 0.5: kind = 'rev'
            if abs(a[i]) < 12 or t[i] - last < 1.5 or d.ias.values[i] < 120: continue
            if t[i] - t[0] < 4 or t[-1] - t[i] < 3: continue
            w = d[(d.t > t[i] - 0.6) & (d.t < t[i] + 2.6)]
            ev.append(dict(log=lg, t=float(t[i]), kind=kind, alpha=float(a[i]), ias=float(d.ias.values[i]), tvc=bool(w.tvcNow.abs().max() > 0.5)))
            last = t[i]
    json.dump(ev, open(out, 'w'), indent=0)
    print(len(ev), 'events', {k: sum(e['kind'] == k for e in ev) for k in ('in', 'rev', 'rel')})

def run(evf, tag, ex):
    ev = json.load(open(evf)); od = f'{R}/{tag}'; os.makedirs(od, exist_ok=True)
    def one(k):
        e = ev[k]; o = f'{od}/e{k:03d}.csv'
        a = ['dotnet', 'bin/bench.dll', 'replay', f"log={e['log']}", f"t0={e['t'] - 0.6:.3f}", f"t1={e['t'] + 2.6:.3f}", f"pinUntil={e['t'] - 0.05:.3f}", f'out={o}']
        if not e['tvc']: a.append('DisableTVC=true')
        r = subprocess.run(a + ex, cwd=B, env=env, capture_output=True, text=True)
        if r.returncode: print(k, r.stderr[-300:])
    with ThreadPoolExecutor(2) as p: list(p.map(one, range(len(ev))))

def rv(v):
    dv = np.diff(v); return int(((dv[1:] * dv[:-1] < 0) & (np.abs(dv[1:]) > 3) & (np.abs(dv[:-1]) > 3)).sum())

def met(f, t0):
    d = pd.read_csv(f); w = d[d.t >= t0]
    dp = np.abs(np.diff(w.pS_b.values)); p = w.pS_b.values
    return dict(slip=w.beta_b.abs().max(), slipg=w.beta_g.abs().max(), p=w.pS_b.values, t=w.t.values,
                rev=rv(w.stabLcmd_b.values) + rv(w.stabRcmd_b.values), rr=w.yawReachCap.values if 'yawReachCap' in w else None)

def cmp(evf, A, B_):
    ev = json.load(open(evf)); rows = []
    for k, e in enumerate(ev):
        fa, fb = f'{R}/{A}/e{k:03d}.csv', f'{R}/{B_}/e{k:03d}.csv'
        if not (os.path.exists(fa) and os.path.exists(fb)): continue
        a, b = met(fa, e['t']), met(fb, e['t'])
        n = min(len(a['p']), len(b['p']))
        dP = np.abs(a['p'][:n] - b['p'][:n]);
        rows.append(dict(k=k, log=os.path.basename(e['log'])[-10:-4], t=e['t'], kind=e['kind'], alpha=round(e['alpha'], 1), ias=round(e['ias']), tvc=e['tvc'],
                         slipA=round(a['slip'], 1), slipB=round(b['slip'], 1), game=round(a['slipg'], 1), dPmax=round(dP.max(), 1), dPrms=round(float(np.sqrt(np.mean(dP ** 2))), 1),
                         revA=a['rev'], revB=b['rev']))
    df = pd.DataFrame(rows)
    pd.set_option('display.width', 250); pd.set_option('display.max_rows', 500)
    print(df.to_string(index=False))
    same = df[(df.dPmax < 3) & ((df.slipA - df.slipB).abs() < 0.3)]
    print(f'\n{len(df)} events; identical-ish (max |dpS| < 3 deg/s and slip within 0.3): {len(same)}')
    ch = df.drop(same.index)
    print(f'changed: {len(ch)}; slip better in {int((ch.slipB < ch.slipA - 0.3).sum())}, worse in {int((ch.slipB > ch.slipA + 0.3).sum())}; '
          f'mean slip {ch.slipA.mean():.2f} -> {ch.slipB.mean():.2f}; worst increase {(ch.slipB - ch.slipA).max():+.1f}; '
          f'stab cmd reversals {df.revA.sum()} -> {df.revB.sum()}')

if __name__ == '__main__':
    m = sys.argv[1]
    if m == 'mk': mk(sys.argv[2], sys.argv[3:])
    elif m == 'run': run(sys.argv[2], sys.argv[3], sys.argv[4:])
    else: cmp(sys.argv[2], sys.argv[3], sys.argv[4])
