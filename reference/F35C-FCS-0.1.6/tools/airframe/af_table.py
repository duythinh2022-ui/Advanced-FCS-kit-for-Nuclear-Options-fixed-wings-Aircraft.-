import json, numpy as np, sys
def qmul(a,b):
    x1,y1,z1,w1=a; x2,y2,z2,w2=b
    return np.array([w1*x2+x1*w2+y1*z2-z1*y2, w1*y2-x1*z2+y1*w2+z1*x2, w1*z2+x1*y2-y1*x2+z1*w2, w1*w2-x1*x2-y1*y2-z1*z2])
def qrot(q,v):
    qv=np.array([v[0],v[1],v[2],0.0]); qi=np.array([-q[0],-q[1],-q[2],q[3]]); return qmul(qmul(q,qv),qi)[:3]
class AF:
    def __init__(s,path):
        s.d=json.load(open(path)); s.T={t['id']:t for t in s.d['transforms']}; s.W={}
    def world(s,i):
        if i in s.W: return s.W[i]
        t=s.T[i]; q=np.array(t['lr'],float); p=np.array(t['lp'],float)
        if t['parent'] and t['id']!=s.d['root']:
            pp,pq,ps=s.world(t['parent']); p=pp+qrot(pq,p*ps); q=qmul(pq,q); sc=ps*np.array(t['ls'])
        else:
            p=np.zeros(3); q=np.array([0,0,0,1.0]); sc=np.array(t['ls'],float) if t['id']!=s.d['root'] else np.ones(3)
        s.W[i]=(p,q,sc); return s.W[i]
if __name__=="__main__":
    a=AF(sys.argv[1]); d=a.d
    print("root",a.T[d['root']]['name'], "keys", list(d.keys()))
    tot=0
    for p in d['parts']:
        pos,q,sc=a.world(p['tid']); lp,lq,_=a.world(p['liftNormal'])
        up=qrot(lq,[0,1,0]); col=pos+qrot(lq,np.array(p['col']))
        com=a.world(p['comT'])[0] if p.get('comT') else None
        par=a.T[p['tid']]['parent']; 
        tot+=p['mass']
        print(f"{p['name']:16s} par={a.T[par]['name'] if par in a.T else '-':14s} m={p['mass']:7.1f} S={p['wingArea']:6.2f} D={p['dragArea']:5.3f} af={p['airfoil']:2d} pos=({pos[0]:6.2f},{pos[1]:6.2f},{pos[2]:6.2f}) col_w=({col[0]:6.2f},{col[1]:6.2f},{col[2]:6.2f}) up=({up[0]:5.2f},{up[1]:5.2f},{up[2]:5.2f}) comT={'(%.2f,%.2f,%.2f)'%tuple(com) if com is not None else None} ncol={len(p['colliders'])} lnSelf={p['liftNormal']==p['tid']}")
    print("mass",tot)
    for s in d['surfaces']: print(s['name'], {k:s[k] for k in ('pitchRange','rollRange','yawRange','servo','brakeRange','maxSplit')}, 'attached',a.T[s['attached']]['name'], 'visible', a.T[s['visible']]['name'])
    for e in d['engines']: print({k:(e[k] if k!='speedThrust' else '...') for k in e}, a.world(e['tid'])[0])
    print(d['nozzles']); 
    for h in d['hlds']: print({k:h[k] for k in h if k!='moving'}, a.T[h['part']]['name'], len(h['moving']))
    for t in d['tanks']: print(a.T[t['tid']]['name'], t['capacity'], a.world(t['tid'])[0])
    print(d.get('gears'))
    for af in d['airfoils']: print(af['name'], 'lift keys', len(af['lift']), af['lift'][:2], 'drag keys', len(af['drag']))
    for k in d:
        if k not in ('root','transforms','parts','surfaces','engines','nozzles','hlds','tanks','gears','airfoils'): print(k, json.dumps(d[k])[:600])
