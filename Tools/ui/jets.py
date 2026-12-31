"""The fighter jets from above, nose up, all at one scale: Game/Assets/UI/jets.png, one cell of 256 x 384 for each (order: UiSkin.Jets).
Used as the floor plan on the page of the hangar. Drawn from the models of the game with Blender's Python module: python3 -I jets.py [out.png]"""
import math, os, struct, sys, tempfile
import bpy, numpy as np
from mathutils import Vector
from PIL import Image, ImageFilter
HERE = os.path.dirname(os.path.abspath(__file__)); GAME = os.path.join(HERE, '..', '..', 'Game', 'Assets'); MODELS = os.path.join(GAME, 'Planes', 'Models')
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(GAME, 'UI', 'jets.png')
JETS, W, H, SCALE, K = ('j10', 'f35', 'su57', 'f22'), 256, 384, 17.4, 2          # SCALE = pixels per metre


def read(p):
    """The nearest level of a mesh file (Editor/Kit/KitMeshFile.cs)."""
    b = open(p, 'rb').read(); vc, sb = struct.unpack('<ii', b[12:20]); o = 20
    P = np.frombuffer(b, '<f4', vc * 3, o).reshape(-1, 3); o += vc * 12; N = np.frombuffer(b, 'i1', vc * 4, o).reshape(-1, 4)[:, :3] / 127; o += vc * 4
    U = np.frombuffer(b, '<f4', vc * 2, o).reshape(-1, 2); o += vc * 12; S = []
    for _ in range(sb):
        k = struct.unpack('<i', b[o:o + 4])[0]; name = b[o + 4:o + 4 + k].decode(); o += 4 + k
        k = struct.unpack('<i', b[o:o + 4])[0]; S.append((name, np.frombuffer(b, '<u4', k, o + 4).reshape(-1, 3))); o += 4 + 4 * k
    return P, N, U, S


def shot(jet, file):
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
    P, N, U, S = read(os.path.join(MODELS, jet + '.kmesh')); top = lambda v: v[:, [0, 2, 1]]
    middle = (P[:, 2].min() + P[:, 2].max()) / 2
    for name, T in S:
        me = bpy.data.meshes.new(name); me.from_pydata(top(P).tolist(), [], T[:, [0, 2, 1]].tolist())
        uv = me.uv_layers.new(name='uv'); li = np.empty(len(me.loops), 'i4'); me.loops.foreach_get('vertex_index', li); uv.data.foreach_set('uv', U[li].reshape(-1))
        me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); me.normals_split_custom_set_from_vertices([tuple(v) for v in top(N)])
        m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; bs = nt.nodes['Principled BSDF']
        if name == 'glass': bs.inputs['Base Color'].default_value = (.012, .018, .03, 1); bs.inputs['Roughness'].default_value = .12
        else:
            t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(os.path.join(MODELS, jet + '_albedo.png')); nt.links.new(t.outputs[0], bs.inputs['Base Color'])
            bs.inputs['Roughness'].default_value = .48
        me.materials.append(m); sc.collection.objects.link(bpy.data.objects.new(name, me))
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.85, .92, 1, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .85
    sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sc.collection.objects.link(sun); sun.data.energy = 3.4; sun.data.color = (1, .93, .82); sun.data.angle = .12
    sun.rotation_euler = Vector((-.55, .60, .75)).to_track_quat('Z', 'Y').to_euler()
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = H / SCALE; cam.data.sensor_fit = 'VERTICAL'; cam.location = (0, middle, 40); cam.data.clip_end = 100
    r = sc.render; r.engine = 'CYCLES'; sc.cycles.samples = 48; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 3; r.film_transparent = True
    r.resolution_x, r.resolution_y = W * K, H * K; sc.view_settings.view_transform = 'Standard'; r.image_settings.file_format = 'PNG'; r.image_settings.color_mode = 'RGBA'; r.filepath = file
    bpy.ops.render.render(write_still=True)
    return np.ptp(P[:, 0]), np.ptp(P[:, 2])


sheet = Image.new('RGBA', (W * len(JETS), H))
with tempfile.TemporaryDirectory() as tmp:
    for i, jet in enumerate(JETS):
        size = shot(jet, os.path.join(tmp, jet + '.png')); assert size[0] * SCALE < W - 6 and size[1] * SCALE < H - 6, (jet, size)
        a = np.asarray(Image.open(os.path.join(tmp, jet + '.png')).convert('RGBA'), np.float32) / 255; al = a[..., 3:]
        soft = np.dstack([a[..., :3] * al, al]).reshape(H, K, W, K, 4).mean((1, 3)); out = np.dstack([soft[..., :3] / np.maximum(soft[..., 3:], 1e-4), soft[..., 3:]])
        # where nothing is, the colour of the edge goes on: no dark rim when the picture is made smaller
        spread = np.asarray(Image.fromarray((np.dstack([soft[..., :3], soft[..., 3:]]) * 255).round().clip(0, 255).astype(np.uint8), 'RGBA').filter(ImageFilter.GaussianBlur(3)), np.float32) / 255
        out[..., :3] = np.where(soft[..., 3:] > .02, out[..., :3], spread[..., :3] / np.maximum(spread[..., 3:], 1e-3))
        sheet.paste(Image.fromarray((out * 255).round().clip(0, 255).astype(np.uint8), 'RGBA'), (i * W, 0)); print(jet, '%.1f x %.1f m' % size)
sheet.save(OUT, optimize=True); print(OUT, sheet.size, os.path.getsize(OUT))
