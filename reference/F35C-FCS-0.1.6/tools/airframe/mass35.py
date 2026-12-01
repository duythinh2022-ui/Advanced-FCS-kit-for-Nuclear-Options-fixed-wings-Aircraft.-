import pickle, numpy as np, json, sys
from scipy.spatial import ConvexHull
sys.path.insert(0,'/home/claude/work/scripts')
from af_table import AF, qrot, qmul
A=pickle.load(open('/home/claude/work/decomp/f35c_model.pkl','rb'))
# --- model pivots world
def worlds(actor):
    P=actor['pivots']; W=[None]*len(P)
    def w(i):
        if W[i] is not None: return W[i]
        p=P[i]; q=np.array(p['rot'],float); q/=np.linalg.norm(q); pos=np.array(p['pos'],float)
        if p['parent']>=0:
            pp,pq=w(p['parent']); pos=pp+qrot(pq,pos); q=qmul(pq,q)
        W[i]=(pos,q); return W[i]
    return {p['name']:w(i) for i,p in enumerate(P)}, [w(i) for i in range(len(P))]
afW,afWl=worlds(A['F35C_Airframe'])
gW,gWl=worlds(A['F35C_GearOn'])
if __name__=="__main__":
    print("GEAR pivots:")
    for n,(p,q) in gW.items(): print(f"  {n:30s} ({p[0]:7.3f},{p[1]:7.3f},{p[2]:7.3f})")
    # gear part meshes bounds (tires)
    for part in A['F35C_GearOn']['parts']:
        par=part['parent']; pos,q=gWl[par] if par>=0 else (np.zeros(3),np.array([0,0,0,1.0]))
        v=np.array([pos+qrot(q,x) for x in part['v'][::max(1,len(part['v'])//400)]])
        print(f"  mesh {part['name']:28s} parent {A['F35C_GearOn']['pivots'][par]['name'] if par>=0 else '-':24s} min {v.min(0).round(2)} max {v.max(0).round(2)}")

# ============ F-35C mass model (replicates F35CMassAndFuel.Fit on the mod's parts) ============
VX=AF('/home/claude/work/in/vortex/vortex/bench/extract/vortex_airframe.json')
REN={'SmallFighter1':'F35C','liftFan':'fuselage_F','wing2b_L':'flap_L','wing2b_R':'flap_R'}
SURF=['elevator_L','elevator_R','rudder_L','rudder_R','flap_L','flap_R','aileron_L','aileron_R']
DRY={"F35C":2890,"fuselage_F":1120,"cockpit":960,"nose":460,"intake":840,"weaponBay_L":520,"weaponBay_R":520,"gearBay_L":710,"gearBay_R":710,"engine":2000,"fuselage_R":820,"nozzle":410,"tail_L":295,"tail_R":295,"vstab_L":145,"vstab_R":145,"rudder_L":36,"rudder_R":36,"elevator_L":125,"elevator_R":125,"wingRoot_L":390,"wingRoot_R":390,"wing1a_L":310,"wing1a_R":310,"wing1b_L":245,"wing1b_R":245,"flap_L":65,"flap_R":65,"wing2a_L":180,"wing2a_R":180,"aileron_L":40,"aileron_R":40,"wingtip_L":32,"wingtip_R":32}
FUEL={"F35C":3160,"wingRoot_L":900,"wingRoot_R":900,"wing1a_L":780,"wing1a_R":780,"wing1b_L":540,"wing1b_R":540,"fuselage_R":800,"tail_L":280,"tail_R":280}
def hull_props(V):
    h=ConvexHull(V); P=V
    vol=0; C=np.zeros(3); # tetra decomposition about hull centroid guess
    o=P[h.vertices].mean(0)
    Icov=np.zeros((3,3))
    for s in h.simplices:
        a,b,c=P[s[0]]-o,P[s[1]]-o,P[s[2]]-o
        v=abs(np.dot(a,np.cross(b,c)))/6.0
        vol+=v; C+=v*(a+b+c)/4.0
        # covariance of tetra (o,a,b,c) about o : v/20 * (sum_i xi xi^T + (sum xi)(sum xi)^T)
        S=a+b+c
        Icov+=v/20.0*(np.outer(a,a)+np.outer(b,b)+np.outer(c,c)+np.outer(S,S))
    C/=vol
    # shift covariance to centroid
    Icov-=vol*np.outer(C,C)
    I=np.trace(Icov)*np.eye(3)-Icov   # inertia per unit density about centroid
    return vol, o+C, I
def build():
    col={p['name']:p for p in A['F35C_ColMeshes']['parts']}
    parts={}
    for p in VX.d['parts']:
        n=REN.get(p['name'],p['name'])
        pos=VX.world(p['tid'])[0].copy()
        if n in SURF: pos=afW[n][0].copy()
        V=col[n]['v'].astype(float)   # authored collider mesh, model frame = aircraft frame
        vol,cen,I=hull_props(V)
        comT=VX.world(p['comT'])[0].copy() if p.get('comT') else None
        parts[n]=dict(name=n,pos=pos,hullV=vol,hullC=cen,hullI=I,comT=comT,vx=p)
    return parts
def fit(parts, targetCgZ):
    m={n:float(DRY[n]) for n in parts}
    cz={n:(parts[n]['comT'][2] if parts[n]['comT'] is not None else parts[n]['hullC'][2]) for n in parts}
    tot=sum(m.values()); k=15686.0/tot
    for n in m: m[n]*=k
    fore=['fuselage_F','cockpit','nose','intake']; aft=['engine','fuselage_R','nozzle','tail_L','tail_R']
    mf=sum(m[n] for n in fore); ma=sum(m[n] for n in aft); mt=sum(m.values())
    cg=sum(m[n]*cz[n] for n in m)/mt
    zf=sum(m[n]*cz[n] for n in fore)/mf; za=sum(m[n]*cz[n] for n in aft)/ma
    d=zf-za
    mv=np.clip((targetCgZ-cg)*mt/d,-0.35*mf,0.35*ma)
    for n in fore: m[n]*=1+mv/mf
    for n in aft: m[n]*=1-mv/ma
    cg2=sum(m[n]*cz[n] for n in m)/sum(m.values())
    return m,cg,cg2,mv
def com_of(parts,n):
    return parts[n]['comT'] if parts[n]['comT'] is not None else parts[n]['hullC']
def massprops(parts,m):
    M=sum(m.values()); cg=sum(m[n]*com_of(parts,n) for n in m)/M
    I=np.zeros((3,3))
    for n in m:
        I+=parts[n]['hullI']*(m[n]/parts[n]['hullV'])
        r=com_of(parts,n)-cg; I+=m[n]*(np.dot(r,r)*np.eye(3)-np.outer(r,r))
    return M,cg,I
if __name__=="__main__" and len(sys.argv)>1:
    parts=build()
    for n,p in parts.items():
        print(f"{n:12s} pos {p['pos'].round(2)} hullC {p['hullC'].round(2)} V {p['hullV']:6.2f} comT {None if p['comT'] is None else p['comT'].round(2)}")
    tz=float(sys.argv[1])
    m,cg0,cg1,mv=fit(parts,tz)
    print("dry CGz before fit",round(cg0,3),"after",round(cg1,3),"moved kg",round(mv,1))
    M,cg,I=massprops(parts,m); print("DRY mass",round(M),"cg",cg.round(3)); print(I.round(0))
    for frac in (1.0,0.88,0.5):
        mf=dict(m)
        for n,c in FUEL.items(): mf[n]+=c*frac
        M,cg,I=massprops(parts,mf); print(f"fuel {frac}: mass {M:.0f} cg {cg.round(3)} Ipitch {I[0,0]:.0f} Iyaw {I[1,1]:.0f} Iroll {I[2,2]:.0f} Iyz {I[1,2]:.0f}")
