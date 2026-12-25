"""Quick look at kit meshes in Cycles without Unity: python3 -I preview.py kit_folder out.jpg "x,y,z" "lx,ly,lz" fov w h spp piece[:lod[:x,z,yaw]] ..."""
import sys, os, math, struct
import numpy as np, bpy
from mathutils import Vector
kit, out, eye, look, fov, W, H, spp = sys.argv[1], sys.argv[2], *[tuple(float(q) for q in a.split(',')) for a in sys.argv[3:5]], float(sys.argv[5]), int(sys.argv[6]), int(sys.argv[7]), int(sys.argv[8])
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene

def read(p):
    b = open(p, 'rb').read(); o = 12; n = struct.unpack('<i', b[8:12])[0]; L = []
    for _ in range(n):
        vc, sb = struct.unpack('<ii', b[o:o + 8]); o += 8; P = np.frombuffer(b, '<f4', vc * 3, o).reshape(-1, 3); o += vc * 12; N = np.frombuffer(b, 'i1', vc * 4, o).reshape(-1, 4)[:, :3] / 127; o += vc * 4
        U = np.frombuffer(b, '<f4', vc * 2, o).reshape(-1, 2); o += vc * 8; C = np.frombuffer(b, 'u1', vc * 4, o).reshape(-1, 4) / 255; o += vc * 4; S = []
        for _ in range(sb): k = struct.unpack('<i', b[o:o + 4])[0]; nm = b[o + 4:o + 4 + k].decode(); o += 4 + k; k = struct.unpack('<i', b[o:o + 4])[0]; S.append((nm, np.frombuffer(b, '<u4', k, o + 4).reshape(-1, 3))); o += 4 + 4 * k
        L.append((P, N, U, C, S))
    return L

M = {}
def mat(name):
    if name in M: return M[name]
    m = bpy.data.materials.new(name); 
    try: m.use_nodes = True
    except Exception: pass
    nt = m.node_tree; N, L = nt.nodes, nt.links; bs = N.get('Principled BSDF') or N.new('ShaderNodeBsdfPrincipled'); f = f'{kit}/Textures/Kit_{name}_A.png'
    if os.path.exists(f):
        t = N.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(f); t.image.alpha_mode = 'CHANNEL_PACKED'; vc = N.new('ShaderNodeAttribute'); vc.attribute_name = 'col'; sq = N.new('ShaderNodeVectorMath'); sq.operation = 'MULTIPLY'; L.new(vc.outputs[0], sq.inputs[0]); L.new(vc.outputs[0], sq.inputs[1])
        mx = N.new('ShaderNodeMix'); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'; mx.inputs[6].default_value = (1, 1, 1, 1); L.new(t.outputs[0], mx.inputs[6]); L.new(sq.outputs[0], mx.inputs[7])
        if name == 'green': mx.inputs[0].default_value = 1; L.new(t.outputs[1], bs.inputs['Alpha'])
        else: L.new(t.outputs[1], mx.inputs[0])
        L.new(mx.outputs[2], bs.inputs['Base Color'])
        f2 = f.replace('_A.png', '_N.png')
        if os.path.exists(f2): t2 = N.new('ShaderNodeTexImage'); t2.image = bpy.data.images.load(f2); t2.image.colorspace_settings.name = 'Non-Color'; t2.image.alpha_mode = 'CHANNEL_PACKED'; sp = N.new('ShaderNodeSeparateColor'); L.new(t2.outputs[0], sp.inputs[0]); iv = N.new('ShaderNodeMath'); iv.operation = 'SUBTRACT'; iv.inputs[0].default_value = 1.0; L.new(sp.outputs[2], iv.inputs[1]); L.new(iv.outputs[0], bs.inputs['Roughness'])
    else: bs.inputs['Base Color'].default_value = (.6, .1, .1, 1)
    if name != 'green':                                                     # like Unity: the back side of a face is not drawn
        o = next(n for n in N if n.type == 'OUTPUT_MATERIAL'); g = N.new('ShaderNodeNewGeometry'); tr = N.new('ShaderNodeBsdfTransparent'); mx2 = N.new('ShaderNodeMixShader'); L.new(g.outputs['Backfacing'], mx2.inputs[0]); L.new(bs.outputs[0], mx2.inputs[1]); L.new(tr.outputs[0], mx2.inputs[2]); L.new(mx2.outputs[0], o.inputs[0])
    if name == 'green':                                                     # LEAFLIGHT: the same simple light as the game shader (normals as stored, both sides alike)
        o = next(n for n in N if n.type == 'OUTPUT_MATERIAL'); g = N.new('ShaderNodeNewGeometry'); fl = N.new('ShaderNodeMath'); fl.operation = 'MULTIPLY_ADD'; fl.inputs[1].default_value = -2; fl.inputs[2].default_value = 1; L.new(g.outputs['Backfacing'], fl.inputs[0]); dt = N.new('ShaderNodeVectorMath'); dt.operation = 'DOT_PRODUCT'; L.new(g.outputs['Normal'], dt.inputs[0]); e_ = math.radians(30); z_ = math.radians(float(os.environ.get('SUN', '35'))); dt.inputs[1].default_value = (math.sin(z_) * math.cos(e_), math.cos(z_) * math.cos(e_), math.sin(e_))
        k1 = N.new('ShaderNodeMath'); k1.operation = 'MULTIPLY'; L.new(dt.outputs['Value'], k1.inputs[0]); L.new(fl.outputs[0], k1.inputs[1]); k2 = N.new('ShaderNodeMath'); k2.operation = 'MULTIPLY_ADD'; k2.inputs[1].default_value = .75; k2.inputs[2].default_value = .25; k2.use_clamp = True; L.new(k1.outputs[0], k2.inputs[0]); k3 = N.new('ShaderNodeMath'); k3.operation = 'MULTIPLY_ADD'; k3.inputs[1].default_value = 1.25; k3.inputs[2].default_value = .42; L.new(k2.outputs[0], k3.inputs[0]); k4 = N.new('ShaderNodeMath'); k4.operation = 'MULTIPLY'; L.new(k3.outputs[0], k4.inputs[0]); L.new(vc.outputs[3], k4.inputs[1])
        em = N.new('ShaderNodeEmission'); L.new(mx.outputs[2], em.inputs[0]); L.new(k4.outputs[0], em.inputs[1]); tr = N.new('ShaderNodeBsdfTransparent'); gt = N.new('ShaderNodeMath'); gt.operation = 'GREATER_THAN'; gt.inputs[1].default_value = .42; L.new(t.outputs[1], gt.inputs[0]); ms = N.new('ShaderNodeMixShader'); L.new(gt.outputs[0], ms.inputs[0]); L.new(tr.outputs[0], ms.inputs[1]); L.new(em.outputs[0], ms.inputs[2]); L.new(ms.outputs[0], o.inputs[0])
    M[name] = m; return m

U2B = lambda p: np.stack([p[:, 0], p[:, 2], p[:, 1]], 1)               # Unity (x, y up, z) to Blender (x, z, y): mirrored, so the winding is kept outside by swapping
for a in sys.argv[9:]:
    q = a.split(':'); lod = int(q[1]) if len(q) > 1 and q[1] else 0; x, z, yaw = (float(v) for v in q[2].split(',')) if len(q) > 2 else (0, 0, 0); L = read(f'{kit}/Models/{q[0]}.bytes'); P, Nn, U, C, S = L[min(lod, len(L) - 1)]
    t = math.radians(yaw); c, s = math.cos(t), math.sin(t); PP = np.stack([P[:, 0] * c + P[:, 2] * s + x, P[:, 1], -P[:, 0] * s + P[:, 2] * c + z], 1); NN = np.stack([Nn[:, 0] * c + Nn[:, 2] * s, Nn[:, 1], -Nn[:, 0] * s + Nn[:, 2] * c], 1)
    for nm, T in S:
        T = T[:, [0, 2, 1]]; me = bpy.data.meshes.new(a); me.from_pydata(U2B(PP).tolist(), [], T[:, [0, 1, 2]].tolist()); uv = me.uv_layers.new(name='uv'); li = np.empty(len(me.loops), 'i4'); me.loops.foreach_get('vertex_index', li); uv.data.foreach_set('uv', U[li].reshape(-1)); ca = me.color_attributes.new('col', 'FLOAT_COLOR', 'POINT'); ca.data.foreach_set('color', C.astype('f4').reshape(-1))
        me.normals_split_custom_set_from_vertices([tuple(v) for v in U2B(NN)]); me.materials.append(mat(nm)); o = bpy.data.objects.new(a, me); sc.collection.objects.link(o)
g = bpy.data.meshes.new('g'); g.from_pydata([(-400, -400, 0), (400, -400, 0), (400, 400, 0), (-400, 400, 0)], [], [(0, 1, 2, 3)]); gm = bpy.data.materials.new('gm'); gm.diffuse_color = (.1, .1, .1, 1)
try: gm.use_nodes = True
except Exception: pass
gm.node_tree.nodes['Principled BSDF'].inputs[0].default_value = (.12, .12, .125, 1); gm.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = .8; g.materials.append(gm); sc.collection.objects.link(bpy.data.objects.new('g', g))
w = bpy.data.worlds.new('w'); sc.world = w
try: w.use_nodes = True
except Exception: pass
bg = w.node_tree.nodes.get('Background'); tc = w.node_tree.nodes.new('ShaderNodeTexGradient'); bg.inputs[0].default_value = (.45, .62, .95, 1); bg.inputs[1].default_value = .75
sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sc.collection.objects.link(sun); sun.data.energy = 4.2; sun.data.color = (1, .88, .72); sun.data.angle = .01
e = math.radians(30); az = math.radians(float(os.environ.get('SUN', '35'))); d = Vector((math.sin(az) * math.cos(e), math.cos(az) * math.cos(e), math.sin(e))); sun.rotation_euler = d.to_track_quat('Z', 'Y').to_euler()
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; b = lambda v: Vector((v[0], v[2], v[1])); cam.location = b(eye); cam.rotation_euler = (b(look) - b(eye)).to_track_quat('-Z', 'Y').to_euler(); cam.data.sensor_fit = 'VERTICAL'; cam.data.angle = math.radians(fov); cam.data.clip_end = 3000
sc.render.engine = 'CYCLES'; sc.cycles.samples = spp; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 3; sc.cycles.transparent_max_bounces = 40; sc.render.resolution_x, sc.render.resolution_y = W, H; sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; sc.render.image_settings.file_format = 'JPEG'; sc.render.image_settings.quality = 90; sc.render.threads_mode = 'FIXED'; sc.render.threads = 2
# mirror back: Blender is right handed, Unity left handed
sc.render.filepath = out; bpy.ops.render.render(write_still=True)
