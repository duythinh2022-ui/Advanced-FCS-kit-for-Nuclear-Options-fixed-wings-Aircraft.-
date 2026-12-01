#!/usr/bin/env python3
"""mktxt.py <tag>: rebuild runs/{prel,prelon,grel,grelon}_<tag>.txt from their summary.json"""
import json,sys
tag=sys.argv[1]; R='/home/claude/w/runs/'
for f in ('prel','prelon'):
    o=json.load(open(f'{R}{f}_{tag}/summary.json'))
    with open(f'{R}{f}_{tag}.txt','w') as w:
        w.write(f'{f}_{tag} TOTAL raw reversals {sum(v["rev"] for v in o.values())}\n')
        for k,v in o.items(): w.write(f' {k:22s} rev {v["rev"]:3d} travel {v["swing"]:6.0f} rate {v["rate"]:6.1f} t90 {v["t90"]:4.2f} slip {v["slip"]:4.1f}\n')
for f in ('grel','grelon'):
    o=json.load(open(f'{R}{f}_{tag}/summary.json'))
    with open(f'{R}{f}_{tag}.txt','w') as w:
        w.write(f'{f}_{tag}\n')
        for k,v in o.items(): w.write(f' {k:14s} rate {v["rate"]:6.1f} pmin {v["pmin"]:6.1f} rev {v["rev"]:4d} slip {v["slip"]:5.1f} amin {v["amin"]:6.1f}\n')
