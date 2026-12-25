"""Finds faces that are seen from their back side (Unity does not draw those): rays from many eye points, first hit must be a front face.
python3 -I check_faces.py kit_folder [names]"""
import sys, json, struct, math, random
import numpy as np
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
K=sys.argv[1].rstrip('/')+'/'
def read(n):
    b=open(f'{K}Models/{n}.bytes','rb').read(); o=12; L=[]
    for _ in range(struct.unpack('<i',b[8:12])[0]):
        vc,sb=struct.unpack('<ii',b[o:o+8]); o+=8; P=np.frombuffer(b,'<f4',vc*3,o).reshape(-1,3); o+=vc*(12+4+8+4); S=[]
        for _ in range(sb): k=struct.unpack('<i',b[o:o+4])[0]; nm=b[o+4:o+4+k].decode(); o+=4+k; k=struct.unpack('<i',b[o:o+4])[0]; S.append((nm,np.frombuffer(b,'<u4',k,o+4).reshape(-1,3))); o+=4+4*k
        L.append((P,S))
    return L
MIN=.004; R=random.Random(4); names=sys.argv[2:] or [i['name'] for i in json.load(open(K+'kit_table.json'))['items'] if not (i['name'][-2:] in ('_b','_c','_d') and i['name'][:-2] in [j['name'] for j in json.load(open(K+'kit_table.json'))['items']] and i['name'] not in ('panel9b',))]
for n in names:
    L=read(n); seen=set(); out=[]
    for l,(P,S) in enumerate(L):
        T=np.concatenate([t for nm,t in S if nm!='green'] or [np.zeros((0,3),'u4')]); 
        if not len(T): continue
        # Unity: clockwise = front. Normal of a clockwise triangle in a left handed system: cross(b-a, c-a).
        A,B,C=P[T[:,0]].astype('f8'),P[T[:,1]].astype('f8'),P[T[:,2]].astype('f8'); N=np.cross(B-A,C-A); ln=np.linalg.norm(N,axis=1); ok=ln>1e-9; T=T[ok]; N=N[ok]/ln[ok][:,None]
        tree=BVHTree.FromPolygons([tuple(map(float,p)) for p in P],T.tolist(),epsilon=0.0); lo,hi=P.min(0),P.max(0); c=(lo+hi)/2; r=max(hi[0]-lo[0],hi[2]-lo[2])/2; hits=0; bad={}
        for v in range(14):
            a=2*math.pi*v/14+.1; d=r*1.15+R.uniform(2,8)+ (hi[1]*.25); e=Vector((c[0]+math.sin(a)*d,[1.6,1.6,5.0,max(9.0,hi[1]*1.4)][v%4],c[2]+math.cos(a)*d))
            for _ in range(700):
                q=Vector([R.uniform(lo[i],hi[i]) for i in range(3)]); w=(q-e).normalized(); h=tree.ray_cast(e,w)
                if h[0] is None: continue
                hits+=1; nn=N[h[2]]
                if nn[0]*w[0]+nn[1]*w[1]+nn[2]*w[2]>1e-4 and not any(N[q_[2]]@np.array(w)<-1e-4 for q_ in tree.find_nearest_range(h[0],.006)): k=(tuple(np.round(nn,1)),round(h[0][1]*2)/2); bad.setdefault(k,[]).append(h[0])
        tot=sum(len(v) for v in bad.values())
        if hits and tot/hits>float(MIN): worst=sorted(bad.items(),key=lambda q:-len(q[1]))[:4]; out.append(f'LOD{l} {100*tot/hits:.1f}% '+' ; '.join(f"n{tuple(float(z) for z in k[0])} y{k[1]} x{len(v)} at {tuple(round(sum(p[i] for p in v)/len(v),1) for i in range(3))}" for k,v in worst))
    if out: print(n); [print('   ',o) for o in out]
print('checked',len(names))
