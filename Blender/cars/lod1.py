"""lod1.py dir id target : new middle level (11 to 34 m) of body and driver's door, made from the near model: each material thinned alone, borders kept, shading taken from the near model"""
import sys;sys.path[:0]=['/tmp/cars/w','/tmp/cars/cab/cars']
from gm import *
import fbx
from collections import Counter
from mathutils import Vector
from mathutils.bvhtree import BVHTree
def thin(P,ratio):
    """P (n,3,3) Unity winding as stored -> thinner triangles"""
    v=np.round(P.reshape(-1,3)/2e-4).astype(np.int64);u,ix,inv=np.unique(v,axis=0,return_index=True,return_inverse=True);f=inv.reshape(-1,3);f=f[(f[:,0]!=f[:,1])&(f[:,1]!=f[:,2])&(f[:,0]!=f[:,2])];_,k=np.unique(np.sort(f,1),axis=0,return_index=True);f=f[np.sort(k)]
    me=bpy.data.meshes.new('t');me.from_pydata(P.reshape(-1,3)[ix].tolist(),[],f.tolist());o=bpy.data.objects.new('t',me);bpy.context.scene.collection.objects.link(o)
    m=o.modifiers.new('d','DECIMATE');m.ratio=ratio;m.use_collapse_triangulate=True
    e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh();q=np.array([v.co[:] for v in e.vertices]);t=np.array([p.vertices[:] for p in e.polygons]);bpy.data.objects.remove(o);return q[t]
def bary(p,a,b,c):
    v0,v1,v2=b-a,c-a,p-a;d00,d01,d11,d20,d21=v0@v0,v0@v1,v1@v1,v2@v0,v2@v1;q=d00*d11-d01*d01
    if abs(q)<1e-16: return np.array([1.,0,0])
    v,w=(d11*d20-d01*d21)/q,(d00*d21-d01*d20)/q;x=np.clip([1-v-w,v,w],0,1);return x/x.sum()
def level(src,budget):
    P,N,T,C=src;s=np.array(swatch(T)).astype(str);cd=code(C);s=np.array([a+('%d'%b if a!='paint' else '') for a,b in zip(s,cd)]);n=Counter(s);out=[]
    pics=[k for k in n if k.startswith('pic')];fix=sum(n[k] for k in pics);r=lambda k:(1. if n[k]<60 else None)
    small=sum(v for k,v in n.items() if k not in pics and v<60);big=sum(v for k,v in n.items() if k not in pics and v>=60);ratio=min(1,(budget-fix-small)/big)
    for k in n:
        g=s==k;A=tuple(q[g] for q in src)
        if k in pics or n[k]<60 or ratio==1: out.append(A);continue
        rr=min(1,ratio*(1.15 if k=='paint' else .8));V=thin(A[0],rr)
        t=BVHTree.FromPolygons([Vector(p) for p in A[0].reshape(-1,3)],[(3*j,3*j+1,3*j+2) for j in range(len(A[0]))]);fn=np.cross(V[:,1]-V[:,0],V[:,2]-V[:,0]);fn/=np.maximum(np.linalg.norm(fn,axis=1),1e-12)[:,None];sg=np.sign(np.median((np.cross(A[0][:,1]-A[0][:,0],A[0][:,2]-A[0][:,0])*A[1].mean(1)).sum(1))) or 1
        NN=np.zeros_like(V);CC=np.zeros((len(V),3,4));TT=np.zeros((len(V),3,2))
        for i in range(len(V)):
            pj=[]
            ce=V[i].mean(0)
            for z in range(3):
                p=V[i,z]*.96+ce*.04;best=None
                for h in t.find_nearest_range(Vector(p),.02) or [t.find_nearest(Vector(p))]:
                    j=h[2]
                    if j is None: continue
                    m=A[1][j].mean(0);e=h[3]+.02*(1-(m@fn[i])*sg)
                    if best is None or e<best[0]: best=(e,j,np.array(h[0]))
                j,x=best[1],best[2];pj.append(A[3][j,0,3]);b=bary(x,*A[0][j]);NN[i,z]=b@A[1][j];CC[i,z]=b@A[3][j];TT[i,z]=A[2][j][0]
            CC[i,:,3]=max(pj,key=pj.count)             # one breakable part per triangle
        NN/=np.maximum(np.linalg.norm(NN,axis=2,keepdims=True),1e-9);CC[...,2]=A[3][0,0,2];out.append((V,NN,TT,CC))
    return join(*out)
def part(A,g): return tuple(q[g] for q in A)
def mix(near,old,paint):
    """thinned paint and the full window trims of the near model, everything else from the old level"""
    a,b=np.array(swatch(near[2])).astype(str),np.array(swatch(old[2])).astype(str);cp=part(near,a=='paint');return join(level(cp,paint),part(near,a=='gloss'),part(old,(b!='paint')&(b!='gloss')))
if __name__=='__main__':
    D,ID,p1,p2=sys.argv[1],sys.argv[2],int(sys.argv[3]),int(sys.argv[4]);O,J=opencar(ID,D);A={k:read(O[k]) for k in('Body_LOD0','Door_LOD0','Body_LOD1','Door_LOD1','Body_LOD2') if k in O};n={k:len(A[k][0]) for k in A}
    d=O['Door_LOD0'].location;assert (d-O['Door_LOD1'].location).length<1e-3
    b2=mix(join(A['Body_LOD0'],A['Door_LOD0']),join(part(A['Body_LOD2'],swatch(A['Body_LOD2'][2])!='pic'),part(A['Body_LOD1'],swatch(A['Body_LOD1'][2])=='pic')),p2)
    write(O['Body_LOD1'],mix(A['Body_LOD0'],A['Body_LOD1'],p1));write(O['Door_LOD1'],mix(A['Door_LOD0'],A['Door_LOD1'],500));write(O['Body_LOD2'],b2)
    print('L',ID,n,'->',{k:len(O[k].data.polygons) for k in n})
    fbx.save(f'/tmp/cars/{D}/{ID}.fbx');J['tris'].update({k:len(O[k].data.polygons) for k in n});json.dump(J,open(f'/tmp/cars/{D}/{ID}.json','w'))
