# replay every window with a named config:  run.py <tag> <cg> [Name=value ...]   -> out/<tag>_<cg>/wNN.csv
import json, subprocess, sys, os
from concurrent.futures import ThreadPoolExecutor
B="/home/claude/w/f22/bench"; BIN=os.environ.get("BENCHBIN", B+"/bin/bench.dll")
tag, cg = sys.argv[1], sys.argv[2]; extra = sys.argv[3:]
TZ = open("/home/claude/w/f22/tools/tzf.env").read().split()
base = TZ + ["MassTarget=29200", "FuelFrac=1", f"CgAftShift={cg}"]
W = json.load(open("/home/claude/w/ov/windows.json"))
only = os.environ.get("ONLY"); 
if only: W=[w for w in W if w['id'] in set(int(x) for x in only.split(','))]
od = f"/home/claude/w/ov/out/{tag}_{cg}"; os.makedirs(od, exist_ok=True)
env = dict(os.environ, BENCH_DATA=B+"/data/airframe_cal.json")
def one(w):
    o = f"{od}/w{w['id']:02d}.csv"
    r = subprocess.run(["dotnet", BIN, "replay", f"log=/home/claude/w/ov/win/w{w['id']:02d}.csv", f"t0={w['t0']}", f"t1={w['t1']}", f"out={o}"] + base + extra, cwd=B, env=env, capture_output=True, text=True)
    if r.returncode: print("FAIL", w['id'], r.stderr[-400:])
with ThreadPoolExecutor(int(os.environ.get("J","2"))) as ex: list(ex.map(one, W))
