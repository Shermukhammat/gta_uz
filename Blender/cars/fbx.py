"""Writes the car files so that Unity can use them.
   python3 fbx.py <file.fbx> [...]            loads each file and writes it again with every part unturned
   python3 fbx.py --check <file.fbx> [...]    only tells which parts are turned (exit 1 when there are some)
Blender turns the parts when it loads an fbx. CarAssembler refuses parts that are turned, so save() moves the turn into the meshes first."""
import bpy,sys,os,numpy as np
from mathutils import Matrix
def corners(o):
    me=o.data; me.calc_loop_triangles(); n=len(me.loop_triangles); I=np.empty(n*3,int); L=np.empty(n*3,int); me.loop_triangles.foreach_get('vertices',I); me.loop_triangles.foreach_get('loops',L)
    P=np.empty(len(me.vertices)*3); me.vertices.foreach_get('co',P); N=np.empty(len(me.loops)*3); me.corner_normals.foreach_get('vector',N); M=np.array(o.matrix_world)
    return P.reshape(-1,3)[I]@M[:3,:3].T+M[:3,3],N.reshape(-1,3)[L]@M[:3,:3].T
def save(f,only=None):
    """only = the objects to write, otherwise all meshes"""
    bpy.context.view_layer.update()
    for o in bpy.data.objects:
        mine=o.type=='MESH' and (only is None or o in only); o.select_set(mine)
        if not mine: continue
        M=o.matrix_world.copy(); R=M.to_3x3().to_4x4()
        if max(abs(R[i][j]-(i==j)) for i in range(3) for j in range(3))<1e-6 and o.parent is None: continue
        P,N=corners(o)
        if o.data.users>1: o.data=o.data.copy()
        o.data.transform(R); o.parent=None; o.matrix_world=Matrix.Translation(M.translation); bpy.context.view_layer.update()
        if not len(P): continue
        p,n=corners(o); one=lambda v: v/np.maximum(np.linalg.norm(v,axis=1,keepdims=True),1e-9); a=float(abs(P-p).max()); b=np.linalg.norm(one(N)-one(n),axis=1)
        if a>1e-4 or b.mean()>.002 or (b>.2).sum()>12: raise SystemExit(f'{f} {o.name}: moved by {a:.5f}, normals by {b.mean():.4f}, most {b.max():.3f}')      # single corners of very thin triangles may differ a little
    bpy.ops.export_scene.fbx(filepath=f,use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_scale_options='FBX_SCALE_ALL',colors_type='SRGB',mesh_smooth_type='OFF',use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False)
    t=turned(f)
    if t: raise SystemExit(f'{f}: still turned: {t}')
def turned(f):
    """names of the parts that are stored with a turn or a size"""
    import addon_utils
    d=[p for p in addon_utils.paths() if os.path.isdir(p+'/io_scene_fbx')][0]
    if d not in sys.path: sys.path.append(d)
    from io_scene_fbx import parse_fbx
    r,_=parse_fbx.parse(f); bad=[]
    for m in [m for e in r.elems if e.id==b'Objects' for m in e.elems if m.id==b'Model']:
        for q in [q for q in m.elems if q.id==b'Properties70']:
            for p in q.elems:
                want=1. if p.props[0]==b'Lcl Scaling' else 0.
                if p.props[0] in(b'Lcl Rotation',b'PreRotation',b'PostRotation',b'Lcl Scaling') and max(abs(float(v)-want) for v in p.props[4:7])>1e-3: bad.append(m.props[1].split(b'\x00')[0].decode())
    return bad
if __name__=='__main__':
    a=sys.argv[1:]; look='--check' in a; bad=0
    for f in [x for x in a if x!='--check']:
        if not look: bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); save(f)
        t=turned(f); bad+=len(t)>0; print('FBX',os.path.basename(f),'turned:',t if t else 'nothing')
    sys.exit(bad>0)
