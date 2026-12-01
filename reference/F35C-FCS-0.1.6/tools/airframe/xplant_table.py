import sys, re, numpy as np
sys.path.insert(0,'/home/claude/work/scripts')
from af_table import AF, qrot
a=AF('/home/claude/src/f22/bench/data/airframe_cal.json'); d=a.d
com22={}
for l in open('/tmp/r22_info.txt'):
    m=re.match(r'\s+(Aryx_KingRaptor\S*)\s+m\s+(\d+)\s+com \(([-\d.]+), ([-\d.]+), ([-\d.]+)\)\s+S\s+([\d.]+)',l)
    if m: com22[m.group(1)]=(np.array([float(m.group(3)),float(m.group(4)),float(m.group(5))]), float(m.group(2)), float(m.group(6)))
cg22=np.array([0,0.246,-2.513])
def elements():
    out={}
    for p in d['parts']:
        lp,lq,_=a.world(p['liftNormal'])
        com=com22[p['name']][0]
        col=com+qrot(lq,np.array(p['col']))
        out[p['name']]=dict(S=p['wingArea'],D=p['dragArea'],af=p['airfoil'],col=col,com=com,lq=lq,mass=com22[p['name']][1],Sbench=com22[p['name']][2])
    return out
if __name__=="__main__":
    cg35=np.array([0,-0.169,-0.073]); K=np.array([0.9,1.0,1.0])
    E=elements()
    for n,e in sorted(E.items(),key=lambda kv:-kv[1]['col'][2]):
        t=cg35+K*(e['col']-cg22)
        print(f"{n.replace('Aryx_KingRaptor','') or '(root)':14s} S={e['S']:5.2f} D={e['D']:5.3f} af={e['af']:2d} col22=({e['col'][0]:6.2f},{e['col'][1]:5.2f},{e['col'][2]:6.2f}) rel=({(e['col']-cg22)[0]:6.2f},{(e['col']-cg22)[1]:5.2f},{(e['col']-cg22)[2]:6.2f}) -> F35 ({t[0]:6.2f},{t[1]:6.2f},{t[2]:6.2f})")
