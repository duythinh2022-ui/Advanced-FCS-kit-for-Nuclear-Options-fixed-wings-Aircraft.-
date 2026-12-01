import UnityPy, sys, json
env=UnityPy.load('/home/claude/work/r22x/bundle0.bin')
objs={o.path_id:o for o in env.objects}
def name_of(pid):
    o=objs.get(pid)
    if o is None: return '?'
    try:
        d=o.read()
        if o.type.name=='Transform':
            return objs[d.m_GameObject.path_id].read().m_Name
        return getattr(d,'m_Name','?')
    except Exception as e: return '?'+str(e)[:20]
n=0
for o in env.objects:
    if o.type.name!='MonoBehaviour': continue
    try:
        t=o.read_typetree()
    except Exception as e:
        continue
    if 'dragAmount' in t and 'maxAngle' in t and 'openSpeed' in t:
        go=name_of(t['m_GameObject']['m_PathID'])
        trs=[name_of(x['m_PathID']) for x in t.get('transforms',[])]
        part=name_of(t['part']['m_PathID']) if t.get('part') else None
        print('AIRBRAKE on',go,'| drag',t['dragAmount'],'maxAngle',t['maxAngle'],'speed',t['openSpeed'],'| transforms',trs,'| part',part)
        n+=1
    if 'brakeRange' in t or 'maxSplit' in t or 'splitAmount' in t:
        print('CS',name_of(t['m_GameObject']['m_PathID']),{k:v for k,v in t.items() if any(s in k.lower() for s in ('brake','split','range','speed','flap'))})
print(n)
