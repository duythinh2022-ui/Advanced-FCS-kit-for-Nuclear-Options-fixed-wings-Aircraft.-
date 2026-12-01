# builds the F-35C fore / aft offset tables: the Raptor's two-zone tables + extra knots {aoa: dCLfore}
import sys
BASE_F="-64:0.0000,-56:-0.4000,-50:-0.4000,-46:-0.4000,-40:0.0000,-2:0.0000,0:0.0009,2:0.0292,4:0.0504,6:0.0672,8:0.0876,10:0.1058,12:0.1232,14:0.1144,16:0.1022,18:0.0820,20:0.0630,22:0.0495,24:0.0360,26:0.0232,28:0.0000,30:0.0000,32:-0.0318,34:-0.0601,36:-0.0849,38:-0.1167,40:-0.0644,42:0.0000,49:0.0000,53:0.2000,55:0.0000,57:-0.2000,62:-0.2000,68:0.0000"
BASE_A="-64:0.0000,-56:1.1208,-50:1.1208,-46:1.1208,-40:0.0000,-2:0.0000,0:-0.0026,2:-0.0817,4:-0.1410,6:-0.1877,8:-0.2446,10:-0.2957,12:-0.3442,14:-0.3196,16:-0.2855,18:-0.2290,20:-0.1761,22:-0.1382,24:-0.1007,26:-0.0647,28:-0.0000,30:-0.0000,32:0.0888,34:0.1679,36:0.2371,38:0.3261,40:0.1800,42:-0.0000,49:0.0000,53:-0.5604,55:0.0000,57:0.5604,62:0.5604,68:0.0000"
RATIO=-20.37/7.27
def parse(s): return [(float(a),float(b)) for a,b in (p.split(':') for p in s.split(','))]
def tables(extra, ratio=RATIO):
    f=dict(parse(BASE_F)); a=dict(parse(BASE_A))
    for k,v in extra.items(): f[k]=f.get(k,0.0)+v; a[k]=a.get(k,0.0)+v*ratio
    ks=sorted(f)
    return ",".join(f"{k:g}:{f[k]:.4f}" for k in ks), ",".join(f"{k:g}:{a[k]:.4f}" for k in ks)
if __name__=="__main__":
    ex={float(k):float(v) for k,v in (x.split(':') for x in sys.argv[1].split(','))}
    F,A=tables(ex); print("ForeLiftOffset="+F); print("AftLiftOffset="+A)
