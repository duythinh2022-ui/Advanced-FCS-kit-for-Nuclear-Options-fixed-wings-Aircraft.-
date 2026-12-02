import gzip, struct, sys, json, numpy as np, pickle
d=gzip.open(sys.argv[1],'rb').read()
o=0
def i32():
    global o; v=struct.unpack_from('<i',d,o)[0]; o+=4; return v
def f(n):
    global o; v=np.frombuffer(d,dtype='<f4',count=n,offset=o).copy(); o+=4*n; return v
def s():
    global o; n=i32(); v=d[o:o+n].decode('utf8'); o+=n; return v
assert d[:4]==b'F35C'; o=4
actors={}
for _ in range(i32()):
    name=s(); A={'pivots':[], 'parts':[], 'clips':{}}
    for _ in range(i32()):
        A['pivots'].append(dict(name=s(), parent=i32(), pos=f(3).tolist(), rot=f(4).tolist(), scale=f(3).tolist()))
    for _ in range(i32()):
        pn=s(); mat=s(); par=i32(); vc=i32(); v=f(vc*3).reshape(-1,3); n=f(vc*3); uv=f(vc*2); tc=i32(); tri=np.frombuffer(d,dtype='<i4',count=tc,offset=o).copy(); o+=4*tc
        nb=i32(); shapes=[]
        for _ in range(nb):
            sn=s(); dv=f(vc*3); has=d[o]; o+=1
            if has: f(vc*3)
            shapes.append(sn)
        A['parts'].append(dict(name=pn, mat=mat, parent=par, v=v, tri=tri.reshape(-1,3), shapes=shapes))
    for _ in range(i32()):
        cn=s(); B=[]
        for _ in range(i32()):
            piv=i32(); kind=i32(); cnt=i32()
            arr=f(cnt*4).reshape(-1,4) if kind==1 else f(cnt*3).reshape(-1,3)
            B.append(dict(pivot=piv, kind=kind, data=arr))
        A['clips'][cn]=B
    actors[name]=A
assert o==len(d), (o,len(d))
pickle.dump(actors, open(sys.argv[2],'wb'))
for an,A in actors.items():
    print("ACTOR",an,"pivots",len(A['pivots']),"parts",len(A['parts']),"clips",list(A['clips'].keys()))
