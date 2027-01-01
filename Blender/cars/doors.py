"""Repairs the driver's door of car models: gives the door what belongs to it and gives back what does not.
   python3 doors.py <Assets> <id> [<id> ...]      changes Cars/Models/<id>.fbx (Body_LOD0/1, Door_LOD0/1, DoorGlass)
A corner of the windscreen or of its frame that swings out with the door goes back to the car by itself. What else belongs to the door is told by RULES: functions of the centres of the triangles (n,3) and of the connected parts, Unity axes.
Run hinges.py afterwards."""
import bpy,sys,os,json,numpy as np
from scipy.spatial import cKDTree
from mathutils.bvhtree import BVHTree
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import fbx
def U(v): return np.stack([-v[...,0],v[...,2],-v[...,1]],-1)
def read(o):
    """corners of all triangles in car space: places, normals, texture places, colours"""
    me=o.data;me.calc_loop_triangles();n=len(me.loop_triangles);L=np.empty(n*3,int);me.loop_triangles.foreach_get('loops',L);I=np.empty(n*3,int);me.loop_triangles.foreach_get('vertices',I);P=np.empty(len(me.vertices)*3);me.vertices.foreach_get('co',P);N=np.empty(len(me.loops)*3);me.corner_normals.foreach_get('vector',N);T=np.empty(len(me.loops)*2);me.uv_layers[0].data.foreach_get('uv',T)
    a=me.color_attributes[0];C=np.empty(len(a.data)*4);a.data.foreach_get('color_srgb',C);C=C.reshape(-1,4);C=C[L] if a.domain=='CORNER' else C[I];m=np.array(o.matrix_world);R=m[:3,:3];return (P.reshape(-1,3)[I]@R.T+m[:3,3]).reshape(-1,3,3),(N.reshape(-1,3)[L]@R.T).reshape(-1,3,3),T.reshape(-1,2)[L].reshape(-1,3,2),C.reshape(-1,3,4)
def join(*a): return tuple(np.concatenate(q) for q in zip(*a))
def write(o,A,split=False):
    """puts these triangles into the object, its place stays. split = corners with different normals become different points: exact also in very simple meshes"""
    P,N,T,C=A;m=np.linalg.inv(np.array(o.matrix_world));P=P@m[:3,:3].T+m[:3,3];N=N@m[:3,:3].T;N/=np.maximum(np.linalg.norm(N,axis=-1,keepdims=True),1e-12)
    p,i=np.unique(np.round(P.reshape(-1,3),6),axis=0,return_inverse=True);i=i.reshape(-1,3);g=(i[:,0]!=i[:,1])&(i[:,1]!=i[:,2])&(i[:,0]!=i[:,2]);i,N,T,C=i[g],N[g],T[g],C[g]
    if split: q,i=np.unique(np.concatenate([i.reshape(-1,1),np.round(N.reshape(-1,3)*50)],1),axis=0,return_inverse=True);i=i.reshape(-1,3);p=p[q[:,0].astype(int)]
    old=o.data;me=bpy.data.meshes.new(old.name);me.from_pydata(p.tolist(),[],i.tolist());me.update()
    if len(me.polygons)!=len(i): raise SystemExit(o.name+': triangles got lost')
    l=me.uv_layers.new(name=old.uv_layers[0].name);l.data.foreach_set('uv',T.reshape(-1));c=me.color_attributes.new(old.color_attributes[0].name,'BYTE_COLOR','CORNER');c.data.foreach_set('color_srgb',C.reshape(-1));me.polygons.foreach_set('use_smooth',np.ones(len(i),bool));me.normals_split_custom_set(N.reshape(-1,3).tolist())
    for q in old.materials: me.materials.append(q)
    o.data=me
def parts(P):
    """number of the connected part for each triangle"""
    _,v=np.unique(np.round(P.reshape(-1,3)/2e-4).astype(int),axis=0,return_inverse=True);T=v.reshape(-1,3);p=np.arange(T.max()+1)
    def find(a):
        while p[a]!=a:p[a]=p[p[a]];a=p[a]
        return a
    for a,b,c in T:
        for x,y in((a,b),(b,c)):
            x,y=find(x),find(y)
            if x!=y:p[x]=y
    return np.array([find(a) for a in T[:,0]])
def boxes(P,k):
    """smallest and largest corner of the part each triangle belongs to"""
    u,i=np.unique(k,return_inverse=True);lo=np.full((len(u),3),9.);hi=-lo;np.minimum.at(lo,i,P.min(1));np.maximum.at(hi,i,P.max(1));return lo[i],hi[i]
def inside(c,outline):
    """is (z, y) inside the outline"""
    x,y=c[:,2],c[:,1];q=np.array(outline);r=np.zeros(len(c),bool)
    for (x0,y0),(x1,y1) in zip(q,np.roll(q,-1,0)): r^=((y0>y)!=(y1>y))&(x<(x1-x0)*(y-y0)/(y1-y0+1e-12)+x0)
    return r
# ------------------------------------------------------------------ what belongs to the door: (z, y) outlines along the gaps
SPARK=[(-.250,.295),(-.247,.36),(-.243,.44),(-.238,.52),(-.236,.64),(-.239,.72),(-.245,.80),(-.255,.88),(-.271,.96),(-.286,1.02),(.05,1.02),(.70,.93),(.785,.93),(.784,.88),(.788,.84),(.792,.80),(.794,.76),(.796,.72),(.798,.68),(.797,.64),(.794,.60),(.792,.56),(.788,.52),(.784,.48),(.779,.44),(.773,.40),(.767,.36),(.761,.32),(.757,.295)]
def spark(P,c,lo,hi,mine): return mine|((c[:,0]<-.60)&inside(c,SPARK)&(hi[:,2]<1.95))
def within(lo,hi,x,y,z,t=.012):
    """parts that lie completely inside this box"""
    r=np.ones(len(lo),bool)
    for k,q in enumerate((x,y,z)): r&=(lo[:,k]>q[0]-t)&(hi[:,k]<q[1]+t)
    return r
def onix(P,c,lo,hi,mine):                             # the window frame, the foot of the mirror and the front half of the strip under the windows
    return mine|within(lo,hi,(-1.03,-.55),(.93,1.45),(-.30,.95))|(within(lo,hi,(-.77,-.69),(.94,1.11),(-1.20,.71))&(c[:,2]>-.212))
def damas(P,c,lo,hi,mine):                            # a mudflap and a wheel nut are not parts of the door
    return mine&~within(lo,hi,(-.73,-.50),(.10,.50),(.55,1.30))
def far(P,ask):
    """how far these places are from the triangles"""
    t=BVHTree.FromPolygons([tuple(p) for p in P.reshape(-1,3)],[(3*n,3*n+1,3*n+2) for n in range(len(P))]);h=[t.find_nearest(tuple(p),.5) for p in ask];return np.array([q[3] if q[0] is not None else 9. for q in h])
def windscreen(i,O):
    """a corner of the windscreen in the window of the door, or a strip of its frame on the door, would swing out with it: both go back"""
    g,w,b,d=O['Glass'],O['DoorGlass'],O['Body_LOD0'],O['Door_LOD0'];G,W=read(g),read(w);P=U(G[0]);lo,hi=boxes(P,parts(P));mid=(lo[:,0]<.12)&(hi[:,0]>-.12)&(hi[:,2]>.2);c=U(W[0]).mean(1)*[-1,1,1]
    if not mid.any() or mid.all(): return
    a=far(P[mid],c);q=(a<.004)&(a<far(P[~mid],c))                                 # where the other side of the car has the windscreen
    if q.any() and not q.all():
        print('door',i,'glass of the windscreen given back:',int(q.sum()),'of',len(q));V=G[0].reshape(-1,3);e,n=cKDTree(V).query(W[0]);W[0][q]=np.where(e[...,None]<.003,V[n],W[0])[q];G=join(G,tuple(a[q] for a in W));W=tuple(a[~q] for a in W);write(g,G);write(w,W)
    P=U(G[0]);lo,hi=boxes(P,parts(P));mid=(lo[:,0]<.12)&(hi[:,0]>-.12)&(hi[:,2]>.2);D=read(d);Q=U(D[0]);k=parts(Q);c=Q.mean(1);r=np.linalg.norm(np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0]),axis=1)+1e-9;s,z=far(P[mid],c),far(U(W[0]),c);q=np.zeros(len(Q),bool)
    for n in np.unique(k): j=k==n;q[j]=np.average(s[j],weights=r[j])<.02 and np.average(z[j],weights=r[j])>.06
    if q.any(): print('door',i,'frame of the windscreen given back:',int(q.sum()),'triangles',U(D[0][q]).reshape(-1,3).min(0).round(2),U(D[0][q]).reshape(-1,3).max(0).round(2));write(b,join(read(b),tuple(a[q] for a in D)));write(d,tuple(a[~q] for a in D))
RULES=dict(spark=spark,onix=onix,damas=damas)
SEAM=dict(malibu1=3)                                                    # cars whose gaps are narrow strips of this colour cell in the skin: the strip stays with the car, so the open door ends in a clean line and not in teeth
def seam(P,T,mine,cell):
    """triangles of the door that lie in the gap: of that colour, and a corner is a corner of the car as well"""
    c=T.mean(1);q=mine&(c[:,1]<32/1024)&((c[:,0]*1024//32).astype(int)==cell);near=cKDTree(P[~mine].reshape(-1,3)).query(P[q].reshape(-1,3),distance_upper_bound=1e-4)[0].reshape(-1,3).min(1)<1e-4;q[np.flatnonzero(q)[~near]]=False;return q
def main(A,ids):
    for i in ids:
        f=A+'/Cars/Models/'+i+'.fbx';bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=f);J=json.load(open(f[:-3]+'json'));pv=J['doorPivot'];O=bpy.data.objects
        for n in('Door_LOD0','Door_LOD1','DoorGlass'):
            if n in O and O[n].location.length<1e-4: O[n].location=(-pv['x'],-pv['z'],pv['y'])
        bpy.context.view_layer.update()
        for l in(0,1):
            b,d=O[f'Body_LOD{l}'],O[f'Door_LOD{l}'];B,D=read(b),read(d);X=join(B,D);P=U(X[0]);mine=np.arange(len(P))>=len(B[0]);k=parts(P+mine[:,None,None]*100.);lo,hi=boxes(P,k);new=RULES.get(i,lambda *a:a[4])(P,P.mean(1),lo,hi,mine);new=new&~seam(P,X[2],mine,SEAM[i]) if i in SEAM and not l else new
            for w,q in(('to the door',new&~mine),('back to the body',mine&~new)):
                for a in np.unique(k[q]): g=q&(k==a);print('   ',w,int(g.sum()),'of',int((k==a).sum()),'tris',*(f'{n} {P[g][...,j].min():.2f}..{P[g][...,j].max():.2f}' for j,n in enumerate('xyz')))
            print('door',i,l,'body',len(B[0]),'->',int((~new).sum()),'door',len(D[0]),'->',int(new.sum()));write(b,tuple(q[~new] for q in X));write(d,tuple(q[new] for q in X))
        if 'Glass' in O and 'DoorGlass' in O: windscreen(i,O)
        fbx.save(f)
if __name__=='__main__': main(sys.argv[1],sys.argv[2:])
