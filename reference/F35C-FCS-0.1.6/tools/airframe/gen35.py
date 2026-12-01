#!/usr/bin/env python3
"""F-35C airframe generator.

The F-35C FCS flies the Raptor's aerodynamic model (the F-22E FCS 5.5.2 airframe as the bench has it calibrated) scaled onto
the F-35C mod's mass: every lift / drag element of the Raptor keeps its place relative to the centre of gravity (x K), its
area x SF (the mass ratio, so the same lift per kg at the same airspeed and AoA), its airfoil and its lift-normal attitude.
Mass, centre of gravity and inertia are the F-35C mod's own (F35C.LightningII 2.0.0: part masses, hull colliders, fuel tanks).

Outputs
  bench/data/f35c_airframe.json   the bench plant (the F-22E bench's format, part names in the Raptor's canonical form)
  F35C_LightningII.FCS/F35CAirframeData.cs   the same numbers for the plugin (Registry sets them on the game's parts at spawn)
"""
import sys, json, copy, math, numpy as np
sys.path.insert(0, '/home/claude/work/scripts')
from af_table import AF, qrot, qmul
import mass35
import xplant_table

OUT_JSON = sys.argv[1] if len(sys.argv) > 1 else '/home/claude/src/f35c/bench/data/f35c_airframe.json'
OUT_CS = sys.argv[2] if len(sys.argv) > 2 else '/home/claude/src/f35c/F35C_LightningII.FCS/F35CAirframeData.cs'
OPT = dict(a.split('=', 1) for a in sys.argv[3:] if '=' in a)

STAB = float(OPT.get('stab', 1.0))   # stabilator area factor on top of SF
KX = float(OPT.get('kx', 0.8)); KY = float(OPT.get('ky', 1.0)); KZ = float(OPT.get('kz', 1.0))
K = np.array([KX, KY, KZ])
CG22 = np.array([0.0, 0.246, -2.513])      # the calibrated Raptor bench CG (27,500 kg, 88 % fuel)
M22 = 27500.0
FUEL_FRAC = 0.88
TARGET_CGZ = 0.07                          # F35CLandingGear.TargetCenterOfMassZ: 13 % of the wheelbase ahead of the mains
THRUST = 124550.0; AB = 66724.0            # F35CEngines (F135: 124.55 kN mil, 191.27 kN afterburner)
THRUST_POS = np.array([0.0, -0.164, -2.963])   # HP_SOC_EF_Burner_01

# F-35C part -> Raptor element(s) it carries (canonical name suffix after Aryx_KingRaptor)
MAP = {
    'F35C': [''], 'fuselage_F': ['_Fore'], 'cockpit': ['_Cockpit'], 'nose': ['_Nose'],
    'intake': ['_Intake_L', '_Intake_R'],                 # both intake sides on the one centre part
    'wingRoot_L': ['_LERX_L'], 'wingRoot_R': ['_LERX_R'],
    'weaponBay_L': ['_Rear/2'], 'weaponBay_R': ['_Rear/2'],   # the centre body section, half on each bay
    'gearBay_L': ['_Engine_L'], 'gearBay_R': ['_Engine_R'],
    'engine': ['_Root_L', '_Root_R', '_Nozzle_L', '_Nozzle_R'],
    'fuselage_R': ['_Back'], 'nozzle': ['_Tail'],
    'tail_L': ['_Tailboom_L'], 'tail_R': ['_Tailboom_R'],
    'vstab_L': ['_Vstab_L'], 'vstab_R': ['_Vstab_R'], 'rudder_L': ['_Rudder_L'], 'rudder_R': ['_Rudder_R'],
    'elevator_L': ['_Elevator_L'], 'elevator_R': ['_Elevator_R'],
    'wing1a_L': ['_WingFore_L'], 'wing1a_R': ['_WingFore_R'], 'wing1b_L': ['_WingRear_L'], 'wing1b_R': ['_WingRear_R'],
    'wing2a_L': ['_Wingmid_L'], 'wing2a_R': ['_Wingmid_R'], 'wingtip_L': ['_Wingtip_L'], 'wingtip_R': ['_Wingtip_R'],
    'flap_L': ['_Flap_L'], 'flap_R': ['_Flap_R'], 'aileron_L': ['_Aileron_L'], 'aileron_R': ['_Aileron_R'],
}
REAR_HALF_X = 0.45

def qinv(q): return np.array([-q[0], -q[1], -q[2], q[3]])

# ---------------------------------------------------------------- F-35C mass model
parts35 = mass35.build()
m35, cg0, cg1, moved = mass35.fit(parts35, TARGET_CGZ)
# Tom 30 Nov 21:44: empty weight 2,000 lb (907.2 kg) lower. Every part's dry mass x the same factor, so the dry CG stays.
DRY_CUT = float(OPT.get('drycut', 907.185))
MOD_DRY = sum(m35.values()); DRY_K = (MOD_DRY - DRY_CUT) / MOD_DRY
m35 = {n: v * DRY_K for n, v in m35.items()}
def com35(n): return mass35.com_of(parts35, n)
Mdry = sum(m35.values()); cgDry = sum(m35[n] * com35(n) for n in m35) / Mdry
# fuel on the dry CG at every load: the tanks ahead of / behind the dry CG rescaled (same total), so the fuel's own centre is
# the dry CG when every tank holds the same share of its capacity
cap = dict(mass35.FUEL)
Ctot = sum(cap.values())
fore = [n for n in cap if com35(n)[2] > cgDry[2]]; aft = [n for n in cap if n not in fore]
Cf = sum(cap[n] for n in fore); Ca = sum(cap[n] for n in aft)
Mf = sum(cap[n] * (com35(n)[2] - cgDry[2]) for n in fore); Ma = sum(cap[n] * (com35(n)[2] - cgDry[2]) for n in aft)
a_f = Ctot / (Cf - Ca * Mf / Ma); a_a = -a_f * Mf / Ma
cap2 = {n: cap[n] * (a_f if n in fore else a_a) for n in cap}
mRef = dict(m35)
for n, c in cap2.items(): mRef[n] += c * FUEL_FRAC
Mref, cgRef, Iref = mass35.massprops(parts35, mRef)
SF = float(OPT.get('sf', 23571.0 / M22))   # area scale fixed at the mod's own 88 % fuel mass over the Raptor's (before the 2,000 lb cut: the cut lowers the wing loading)
print(f"F-35C dry {Mdry:.0f} kg cg {cgDry.round(3)}; tanks fore x{a_f:.3f} aft x{a_a:.3f}; ref ({FUEL_FRAC:.0%} fuel) {Mref:.0f} kg cg {cgRef.round(3)}")
print(f"  inertia (hull, uncalibrated) pitch {Iref[0,0]:.0f} yaw {Iref[1,1]:.0f} roll {Iref[2,2]:.0f}; area scale SF {SF:.4f}; K {K}")
print("  tanks:", {n: round(v) for n, v in cap2.items()})

# ---------------------------------------------------------------- Raptor elements
A = AF('/home/claude/src/f22/bench/data/airframe_cal.json'); D = A.d; T = A.T
E22 = xplant_table.elements()
P22 = {p['name']: p for p in D['parts']}
def xf(p):    # a Raptor root-frame point -> the F-35C's
    return cgRef + K * (np.asarray(p, float) - CG22)

new = copy.deepcopy(D)
NT = {t['id']: t for t in new['transforms']}
root = D['root']
# every transform moved with the map (rotations kept)
W2 = {}
for tid in T:
    p, q, s = A.world(tid)
    W2[tid] = (np.zeros(3) if tid == root else xf(p), q, s)
OVR = {}   # world position overrides (the engine's thrust point)
nid = [0]
def add_transform(name, pos, parent=root, rot=(0, 0, 0, 1)):
    nid[0] += 1; i = f"f35c{nid[0]}"
    t = dict(id=i, name=name, parent=parent, lp=[0, 0, 0], lr=list(rot), ls=[1, 1, 1])
    new['transforms'].append(t); NT[i] = t
    W2[i] = (np.asarray(pos, float), np.array(rot, float), np.ones(3))
    return i

# ---------------------------------------------------------------- parts
parts_out = []; cs_rows = []
tid_of_f35 = {}
for f35, els in MAP.items():
    half = els[0].endswith('/2')
    names = ['Aryx_KingRaptor' + e.replace('/2', '') for e in els]
    base = P22[names[0]]
    S = sum(P22[n]['wingArea'] for n in names) * (0.5 if half else 1.0) * SF
    Dg = sum(P22[n]['dragArea'] for n in names) * (0.5 if half else 1.0) * SF
    if 'Elevator' in names[0]: S *= STAB; Dg *= STAB
    # centre of lift: area-weighted mean of the carried elements (the lone element's own)
    w = [max(P22[n]['wingArea'], 1e-3) for n in names]
    col22 = sum(wi * E22[n]['col'] for wi, n in zip(w, names)) / sum(w)
    col35 = xf(col22)
    if len(names) > 1: col35[0] = 0.0
    if half: col35[0] = REAR_HALF_X * (-1 if f35.endswith('_L') else 1)
    com = com35(f35)
    if half:
        tid = add_transform(names[0], com); ln = tid; lq = np.array([0, 0, 0, 1.0])
    else:
        tid = base['tid']; ln = base['liftNormal']; lq = A.world(ln)[1]
    tid_of_f35[f35] = tid
    col = qrot(qinv(lq), col35 - com)
    comT = add_transform('com_' + f35, com)
    hullT = add_transform('hull_' + f35, [0, 0, 0])
    h = parts35[f35]
    parts_out.append(dict(name=names[0], tid=tid, mass=float(m35[f35]), comT=comT, wingArea=float(S), dragArea=float(Dg), airfoil=base['airfoil'],
                          col=[float(x) for x in col], liftNormal=ln, channel=0.0,
                          colliders=[dict(type='MeshCollider', tid=hullT, trigger=0, enabled=1, center=[float(x) for x in h['hullC']], size=[1, 1, 1],
                                          hull=dict(C=[float(x) for x in h['hullC']], V=float(h['hullV']), I=[[float(x) for x in r] for r in h['hullI']]))]))
    cs_rows.append((f35, names[0], S, Dg, base['airfoil'], col35 - cgRef, lq, com - cgRef))
new['parts'] = parts_out

# ---------------------------------------------------------------- engine: one Turbojet (bench stub: a Turbofan with its numbers), no vectoring
eng = copy.deepcopy(D['engines'][0]); noz = copy.deepcopy([n for n in D['nozzles'] if n['tid'] == eng['nozzles'][0]][0])
eng.update(name='engine', staticThrust=THRUST, vec=[0.0, 0.0, 0.0], speedThrust=[[0.0, 1.0], [435.0, 1.0], [522.0, 0.0]])
noz.update(ab=[AB], part=tid_of_f35['nozzle'])
OVR[noz['thrustT']] = THRUST_POS; OVR[noz['tid']] = THRUST_POS
for tv in eng['vecT']: OVR[tv] = THRUST_POS
new['engines'] = [eng]; new['nozzles'] = [noz]
for tid, p in OVR.items(): W2[tid] = (p, W2[tid][1], W2[tid][2])

# ---------------------------------------------------------------- tanks (rebalanced capacities)
new['tanks'] = [dict(tid=tid_of_f35[n], capacity=float(c)) for n, c in cap2.items()]

# ---------------------------------------------------------------- local positions from the new world positions
for t in new['transforms']:
    i = t['id']
    if i == root: continue
    par = t['parent']
    p, q, s = W2[i]
    if par and par in W2:
        pp, pq, ps = W2[par]
        t['lp'] = [float(x) for x in (qrot(qinv(pq), p - pp) / ps)]
    else:
        t['lp'] = [float(x) for x in p]
new['f35c'] = dict(note='generated by gen35.py', K=[KX, KY, KZ], SF=SF, cgRef=[float(x) for x in cgRef], massRef=Mref, fuelFrac=FUEL_FRAC,
                   thrust=THRUST, ab=AB, dryMass=Mdry, dryScale=DRY_K, tankCapacity={n: float(v) for n, v in cap2.items()})
json.dump(new, open(OUT_JSON, 'w'))
print("wrote", OUT_JSON, len(parts_out), "parts")

# ---------------------------------------------------------------- plugin data
def f(x): return ("%.5g" % x) + "f"
def v3(v): return f"new Vector3({f(v[0])}, {f(v[1])}, {f(v[2])})"
def q4(q): return f"new Quaternion({f(q[0])}, {f(q[1])}, {f(q[2])}, {f(q[3])})"
L = []
L.append("// GENERATED by tools/airframe/gen35.py - do not edit by hand. The Raptor's aerodynamic model (F-22E FCS 5.5.2 airframe) scaled")
L.append(f"// onto the F-35C: element positions relative to the CG x ({KX}, {KY}, {KZ}), areas x {SF:.4f} (the mass ratio at {FUEL_FRAC:.0%} fuel).")
L.append("using UnityEngine;")
L.append("")
L.append("namespace F35C_LightningII.FCS")
L.append("{")
L.append("\tinternal static partial class F35CAirframe")
L.append("\t{")
L.append("\t\tinternal struct PartDef { public string part, canon; public float wingArea, dragArea; public int airfoil; public Vector3 col, com; public Quaternion lift; }")
L.append("")
L.append(f"\t\t// the reference CG (88 % fuel, clean) in the aircraft root's own axes: every col / com / hinge / pos below is measured from it\n\t\tinternal static readonly Vector3 CgRef = {v3(cgRef)};")
L.append(f"\t\tinternal const float AreaScale = {f(SF)}, RefMass = {f(Mref)}, FuelFracRef = {f(FUEL_FRAC)}, DryMassScale = {DRY_K:.6f}f, ModDryMass = {f(MOD_DRY)};")
L.append("")
L.append("\t\t// col / com: the element's centre of lift and the part's centre of mass, m from the clean jet's CG (aircraft axes);")
L.append("\t\t// lift: the lift frame's attitude at rest in aircraft axes (its local X is the hinge of a control surface)")
L.append("\t\tinternal static readonly PartDef[] Parts =")
L.append("\t\t{")
for f35, canon, S, Dg, af, col, lq, com in cs_rows:
    L.append(f"\t\t\tnew PartDef {{ part = \"{f35}\", canon = \"{canon}\", wingArea = {f(S)}, dragArea = {f(Dg)}, airfoil = {af}, col = {v3(col)}, com = {v3(com)}, lift = {q4(lq)} }},")
L.append("\t\t};")
L.append("")
# surfaces: hinge frame (visible transform) at rest and its position, the flap drives
L.append("\t\tinternal struct SurfDef { public string part; public Vector3 hinge; public Quaternion rot; public bool drive; }")
L.append("")
L.append("\t\t// hinge: the surface's hinge point from the clean CG; rot: the hinge frame (deflection turns about its local X);")
L.append("\t\t// drive: the surface hangs on an AoA flap drive (the Raptor's FlapAOADrive / AileronAOADrive), same frame")
L.append("\t\tinternal static readonly SurfDef[] Surfaces =")
L.append("\t\t{")
inv = {v[0].replace('/2', ''): k for k, v in MAP.items()}
drv = {T[r['tid']]['name'] for r in D['responders']}
for s in D['surfaces']:
    suf = s['name'].replace('Aryx_KingRaptor', '')
    f35 = inv[suf]
    vp, vq, _ = A.world(s['visible'])
    L.append(f"\t\t\tnew SurfDef {{ part = \"{f35}\", hinge = {v3(xf(vp) - cgRef)}, rot = {q4(vq)}, drive = {'true' if s['name'] in drv else 'false'} }},")
L.append("\t\t};")
L.append("")
L.append("\t\tinternal struct SlatDef { public string name, host; public Vector3 pos; public Quaternion rot; }")
L.append("")
L.append("\t\t// the six slat stations of the Raptor's wing (SlatAero.Segs): where each slat plate acts, on its host panel")
L.append("\t\tinternal static readonly SlatDef[] Slats =")
L.append("\t\t{")
for t in D['transforms']:
    if 'Slat_' in t['name']:
        p, q, _ = A.world(t['id'])
        # host panel: first AeroPart ancestor
        par = t['parent']; host = None
        while par and par in T:
            if T[par]['name'] in P22: host = T[par]['name']; break
            par = T[par]['parent']
        L.append(f"\t\t\tnew SlatDef {{ name = \"{t['name']}\", host = \"{inv[host.replace('Aryx_KingRaptor', '')]}\", pos = {v3(xf(p) - cgRef)}, rot = {q4(q)} }},")
L.append("\t\t};")
L.append("")
L.append("\t\t// the Raptor's three airfoils (Aryx's F22E curves: keys = time (rad), value, in-tangent, out-tangent)")
for i, afl in enumerate(D['airfoils']):
    for kind in ('lift', 'drag'):
        keys = afl[kind]['keys']
        L.append(f"\t\tinternal static readonly float[] Foil{i}{kind.capitalize()} = {{ " + ", ".join(f(x) for k in keys for x in k[:4]) + " };")
L.append("\t\tinternal static readonly string[] FoilNames = { " + ", ".join('"' + a['name'] + '"' for a in D['airfoils']) + " };")
L.append("")
L.append("\t\t// fuel tanks: capacity (kg) by part, the mod's 8,960 kg spread so that the fuel's own centre is the dry CG")
L.append("\t\t// (reference only: the plugin works the split out from the jet it finds, see RebalanceTanks)")
L.append("\t\tinternal static readonly string[] TankParts = { " + ", ".join('"' + n + '"' for n in cap2) + " };")
L.append("\t\tinternal static readonly float[] TankCapacityRef = { " + ", ".join(f(v) for v in cap2.values()) + " };")
L.append("\t}")
L.append("}")
open(OUT_CS, 'w').write("\n".join(L) + "\n")
print("wrote", OUT_CS)
