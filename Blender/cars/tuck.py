"""Pulls everything of the inside that sticks out through the body of the car back under the skin: ends of the dashboard in the
fenders, seat bases in the wheel arches. Such pieces show as grey blocks on the outside.
   python3 tuck.py <Assets> <id>...           rewrites Cars/Models/<id>_cabin.fbx
   python3 tuck.py --check <Assets> <id>...   only counts
Run it after every new <id>_cabin.fbx."""
import bpy,sys,json,os,numpy as np
from mathutils import Matrix,Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import fbx
GAP=.022
def points(o):
    P=np.empty(len(o.data.vertices)*3); o.data.vertices.foreach_get('co',P); M=np.array(o.matrix_world); return P.reshape(-1,3)@M[:3,:3].T+M[:3,3]
def skin(objects):
    V,F,n=[],[],0
    for o in objects:
        o.data.calc_loop_triangles(); p=points(o); V+=[tuple(map(float,q)) for q in p]; F+=[tuple(n+i for i in t.vertices) for t in o.data.loop_triangles]; n+=len(p)
    return BVHTree.FromPolygons(V,F,epsilon=0)
def outside(tree,p,half):
    """where the outermost skin of the car is beside this point (mirrors do not count), None = nothing there"""
    s=1. if p[0]>0 else -1.; x=s*1.6
    for _ in range(8):
        h=tree.ray_cast(Vector((x,float(p[1]),float(p[2]))),Vector((-s,0,0)),3.)
        if h[0] is None or h[0].x*s<0: return None
        if abs(h[0].x)<half: return abs(h[0].x)
        x=h[0].x-s*.001
def tuck(A,i,look=False):
    bpy.ops.wm.read_factory_settings(use_empty=True); M=f'{A}/Cars/Models/{i}'; J=json.load(open(M+'.json')); half=.985*max(abs(J['boundsMin']['x']),abs(J['boundsMax']['x']))
    bpy.ops.import_scene.fbx(filepath=M+'.fbx'); body=[o for o in bpy.data.objects if o.type=='MESH']; tree=skin([o for o in body if o.name in('Body_LOD0','Door_LOD0','Glass','DoorGlass')])
    for o in body: bpy.data.objects.remove(o)
    bpy.ops.import_scene.fbx(filepath=M+'_cabin.fbx'); inner=[o for o in bpy.data.objects if o.type=='MESH']; total=0
    for o in inner:
        if o.name.startswith('SteeringWheel'): continue
        P=points(o); Q=P.copy(); done={}; most=.1 if o.name.startswith('Interior') else .05
        for k in np.nonzero(abs(P[:,0])>.42)[0]:
            key=tuple(P[k].round(4))
            if key not in done: done[key]=outside(tree,P[k],half)
            h=done[key]
            if h is not None and h+.002<abs(P[k,0])<h+most: Q[k,0]=np.sign(P[k,0])*(h-GAP)
        o.data.calc_loop_triangles(); T=np.array([t.vertices[:] for t in o.data.loop_triangles]).reshape(-1,3); T=T[(Q[T,0].min(1)>.42)|(Q[T,0].max(1)<-.42)] if len(T) else T; near=set(np.nonzero(Q[:,0]!=P[:,0])[0].tolist())
        for _ in range(4):          # flat triangles between points that are inside can still cut through a hollow of the skin
            again=0
            for t in T:
                if not near.intersection(t.tolist()): continue
                q=Q[t]; far=0.
                for m in (q.mean(0),(q[0]+q[1])/2,(q[1]+q[2])/2,(q[2]+q[0])/2):
                    h=outside(tree,m,half)
                    if h is not None and h-.004<abs(m[0])<h+most: far=max(far,abs(m[0])-h+.012)
                if far>0: Q[t,0]-=np.sign(q[:,0])*far; again+=1
            if not again: break
        n=int((Q[:,0]!=P[:,0]).sum()); total+=n; print('TUCK',i,o.name,n,'of',len(P),'most %.3f'%abs(Q-P).max())
        if look: continue
        N=np.empty(len(o.data.loops)*3); o.data.corner_normals.foreach_get('vector',N); M3=np.array(o.matrix_world)[:3,:3]; N=N.reshape(-1,3)@np.linalg.inv(M3); N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-9)
        t=np.array(o.matrix_world)[:3,3]; w=o.matrix_world.copy(); o.parent=None; o.matrix_world=Matrix.Translation(w.translation)      # unturned first, so that fbx.save has nothing left to turn
        o.data.vertices.foreach_set('co',(Q-t).ravel()); o.data.update(); o.data.normals_split_custom_set(N.tolist())
    if not look and total: fbx.save(M+'_cabin.fbx',inner)
if __name__=='__main__':
    a=[x for x in sys.argv[1:] if x!='--check']
    for i in a[1:]: tuck(a[0],i,'--check' in sys.argv)
