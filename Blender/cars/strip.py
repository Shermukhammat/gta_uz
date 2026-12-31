"""Takes leftovers of the old inside out of the body of a car (belts, arm rests, switches), so that they do not stick through its new inside.
   python3 strip.py <Assets> <id> [<id> ...]      changes Body_LOD0 and Door_LOD0 in Cars/Models/<id>.fbx. Run it before cabin/cabin.py.
A loose part goes when it lies well inside the skin of the car and has glass or roof above it. Of the door only small parts go, its inner sheet stays."""
import bpy,sys,os,json,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from doors import U,read,write,parts
def main(A,ids):
    for i in ids:
        f=A+'/Cars/Models/'+i+'.fbx';bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=f);J=json.load(open(f[:-3]+'json'));pv=J['doorPivot'];O=bpy.data.objects
        for n in('Door_LOD0','Door_LOD1','DoorGlass'):
            if n in O and O[n].location.length<1e-4: O[n].location=(-pv['x'],-pv['z'],pv['y'])
        bpy.context.view_layer.update();X={n:read(O[n]) for n in('Body_LOD0','Door_LOD0','Glass','DoorGlass') if n in O};allp=np.concatenate([U(x[0]) for x in X.values()]);tree=BVHTree.FromPolygons([tuple(p) for p in allp.reshape(-1,3)],[(3*k,3*k+1,3*k+2) for k in range(len(allp))])
        z0,z1=J['driverSeat']['z']-1.35,J['wheelHub']['z']+.32;gone=0
        for n in('Body_LOD0','Door_LOD0'):
            if n not in X: continue
            P=U(X[n][0]);k=parts(P);keep=np.ones(len(P),bool);c=P.mean(1);area=np.linalg.norm(np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]),axis=1)/2
            for a in np.unique(k):
                q=np.flatnonzero(k==a);lo,hi=P[q].min((0,1)),P[q].max((0,1))
                if lo[2]<z0 or hi[2]>z1 or lo[1]<.24 or hi[1]<.42 or (n=='Door_LOD0' and area[q].sum()>.10): continue
                s=q[np.linspace(0,len(q)-1,min(len(q),40)).astype(int)];ok=0
                for t in s:
                    x,y,z=c[t];sd=1. if x>0 else -1.;h=tree.ray_cast(Vector((sd*1.5,y,z)),Vector((-sd,0,0)),1.5);up=tree.ray_cast(Vector((x,y+.012,z)),Vector((0,1,0)),2.);ok+=h[0] is not None and abs(h[0][0])<.90 and abs(h[0][0])-abs(x)>.040 and up[0] is not None
                if ok>=.9*len(s): keep[q]=False;gone+=len(q);print('   ',n,len(q),'tris',*(f'{m} {lo[j]:.2f}..{hi[j]:.2f}' for j,m in enumerate('xyz')))
            if not keep.all(): write(O[n],tuple(q[keep] for q in X[n]))
        print('strip',i,gone,'triangles')
        if not gone: continue
        for o in O:o.select_set(o.type=='MESH')
        bpy.ops.export_scene.fbx(filepath=f,use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_scale_options='FBX_SCALE_ALL',colors_type='SRGB',mesh_smooth_type='OFF',use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False)
if __name__=='__main__': main(sys.argv[1],sys.argv[2:])
