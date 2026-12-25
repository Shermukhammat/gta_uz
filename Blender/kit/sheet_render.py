"""Renders a dumped sheet: blender -b --factory-startup --python sheet_render.py -- sheet.npz texture_folder out_prefix size [gpu|cpu] [passes] [ao samples] [crop x0,y0,x1,y1 in px]"""
import sys, os, json, math, time
import numpy as np
import bpy
a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
src, texdir, out, size = a[0], a[1], a[2], int(a[3])
dev = a[4] if len(a) > 4 else 'cpu'; passes = a[5].split(',') if len(a) > 5 else ['col', 'ao', 'nrm', 'msk', 'hgt']; aos = int(a[6]) if len(a) > 6 else 96
crop = [int(v) for v in a[7].split(',')] if len(a) > 7 else None
t0 = time.time()
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene; D = np.load(src); M = json.load(open(src.replace('.npz', '.json')))

imgs = {}
def image(tex, name, data):
    p = os.path.join(texdir, tex, name + '.jpg')
    if not os.path.exists(p): return None
    if p not in imgs:
        im = bpy.data.images.load(p); im.colorspace_settings.name = 'Non-Color' if data else 'sRGB'; imgs[p] = im
    return imgs[p]

mats = {}
def material(name, m):
    mt = bpy.data.materials.new(name); 
    try: mt.use_nodes = True
    except Exception: pass
    nt = mt.node_tree; nt.nodes.clear(); N, L = nt.nodes, nt.links; new = N.new
    uv = new('ShaderNodeUVMap'); uv.uv_map = 'uv'; mp = new('ShaderNodeMapping'); sz = m['size'] if isinstance(m['size'], (list, tuple)) else (m['size'], m['size']); mp.inputs['Scale'].default_value = (1 / sz[0], 1 / sz[1], 1); mp.inputs['Rotation'].default_value = (0, 0, math.radians(m.get('rot', 0))); L.new(uv.outputs[0], mp.inputs[0])
    vc = new('ShaderNodeAttribute'); vc.attribute_name = 'col'
    col = None
    if m['tex']:
        im = image(m['tex'], 'Color', False)
        t = new('ShaderNodeTexImage'); t.image = im; L.new(mp.outputs[0], t.inputs[0]); col = t.outputs[0]
        if m['flat'] > 0 or m['mean'] is not None:
            # Pull the texture towards its mean, then move the mean where we want it.
            px = np.empty(im.size[0] * im.size[1] * 4, 'f4'); im.pixels.foreach_get(px); px = px.reshape(-1, 4)[::97, :3]; px = np.where(px <= .04045, px / 12.92, ((px + .055) / 1.055) ** 2.4) if im.colorspace_settings.name == 'sRGB' and not im.is_float else px
            mean = px.mean(0); tgt = np.array(m['mean']) if m['mean'] is not None else mean
            k = new('ShaderNodeMix'); k.data_type = 'RGBA'; k.inputs[0].default_value = m['flat']; L.new(col, k.inputs[6]); k.inputs[7].default_value = (*mean, 1)
            g = new('ShaderNodeVectorMath'); g.operation = 'MULTIPLY'; L.new(k.outputs[2], g.inputs[0]); g.inputs[1].default_value = tuple(tgt / np.maximum(mean, 1e-3)); col = g.outputs[0]
    if m.get('sat', 1) != 1 and col is not None:
        h = new('ShaderNodeHueSaturation'); h.inputs['Saturation'].default_value = m['sat']; L.new(col, h.inputs['Color']); col = h.outputs[0]
    ti = new('ShaderNodeVectorMath'); ti.operation = 'MULTIPLY'; ti.inputs[1].default_value = tuple(m['tint'][:3]); 
    if col is not None: L.new(col, ti.inputs[0])
    else: ti.inputs[0].default_value = (1, 1, 1)
    alb = new('ShaderNodeVectorMath'); alb.operation = 'MULTIPLY'; L.new(ti.outputs[0], alb.inputs[0]); L.new(vc.outputs['Color'], alb.inputs[1])
    geo = new('ShaderNodeNewGeometry'); nsock = geo.outputs['Normal']
    ni = image(m['tex'], 'NormalGL', True) if m['tex'] and m['bump'] > 0 else None
    if ni:
        t = new('ShaderNodeTexImage'); t.image = ni; L.new(mp.outputs[0], t.inputs[0]); nm = new('ShaderNodeNormalMap'); nm.uv_map = 'uv'; nm.inputs[0].default_value = m['bump']; L.new(t.outputs[0], nm.inputs[1]); nsock = nm.outputs[0]
    enc = new('ShaderNodeVectorMath'); enc.operation = 'MULTIPLY_ADD'; enc.inputs[1].default_value = (.5, .5, .5); enc.inputs[2].default_value = (.5, .5, .5); L.new(nsock, enc.inputs[0])
    sm = m['smooth']; msk = new('ShaderNodeCombineXYZ'); msk.inputs[0].default_value = m['paint']; msk.inputs[1].default_value = sm; msk.inputs[2].default_value = 1.0 if m['glass'] else 0.0
    ri = image(m['tex'], 'Roughness', True) if m['tex'] and not m['glass'] else None
    if ri:
        t = new('ShaderNodeTexImage'); t.image = ri; L.new(mp.outputs[0], t.inputs[0]); r = new('ShaderNodeMath'); r.operation = 'MULTIPLY_ADD'; r.inputs[1].default_value = -0.35; r.inputs[2].default_value = sm + 0.2; r.use_clamp = True; L.new(t.outputs[0], r.inputs[0]); L.new(r.outputs[0], msk.inputs[1])
    pos = new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Position'], pos.inputs[0]); hg = new('ShaderNodeMath'); hg.operation = 'MULTIPLY_ADD'; hg.inputs[1].default_value = 100.0 / 128.0; hg.inputs[2].default_value = 0.5; hg.use_clamp = True; L.new(pos.outputs[2], hg.inputs[0])
    em = new('ShaderNodeEmission'); df = new('ShaderNodeBsdfDiffuse'); df.inputs[0].default_value = (.82, .82, .82, 1); ou = new('ShaderNodeOutputMaterial'); em.name = 'EM'; df.name = 'DF'; ou.name = 'OUT'
    if ni: L.new(nsock, df.inputs['Normal'])
    mats[name] = dict(m=mt, col=alb.outputs[0], nrm=enc.outputs[0], msk=msk.outputs[0], hgt=hg.outputs[0], glass=m['glass'])
    return mt

obs = []
for name, m in M.items():
    p, u, c = D[name + '|p'], D[name + '|u'], D[name + '|c']; n = len(p)
    me = bpy.data.meshes.new(name); me.vertices.add(n * 4); me.vertices.foreach_set('co', p.reshape(-1))
    me.loops.add(n * 4); me.loops.foreach_set('vertex_index', np.arange(n * 4, dtype='i4')); me.polygons.add(n); me.polygons.foreach_set('loop_start', np.arange(0, n * 4, 4, dtype='i4'))
    try: me.polygons.foreach_set('loop_total', np.full(n, 4, 'i4'))
    except Exception: pass
    me.uv_layers.new(name='uv').data.foreach_set('uv', u.reshape(-1))
    at = me.color_attributes.new('col', 'FLOAT_COLOR', 'CORNER'); at.data.foreach_set('color', np.concatenate([c.reshape(-1, 3), np.ones((n * 4, 1), 'f4')], 1).astype('f4').reshape(-1))
    me.update(calc_edges=True); me.materials.append(material(name, m)); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); o['glass'] = m['glass']; obs.append(o)
print('scene ready', round(time.time() - t0, 1), 's, quads', sum(len(D[k]) for k in D.files if k.endswith('|p')))

W = size / 100.0
bk = bpy.data.meshes.new('occ_back'); bk.from_pydata([(-5, 5, -4.2), (W + 5, 5, -4.2), (W + 5, -W - 5, -4.2), (-5, -W - 5, -4.2)], [], [(0, 1, 2, 3)]); bo = bpy.data.objects.new('occ', bk); sc.collection.objects.link(bo); bo['glass'] = False; obs.append(bo)   # no light from behind the sheet
bm = bpy.data.materials.new('back'); bm.diffuse_color = (0, 0, 0, 1)
try: bm.use_nodes = True
except Exception: pass
bm.node_tree.nodes.clear(); e_ = bm.node_tree.nodes.new('ShaderNodeEmission'); e_.inputs[1].default_value = 0; o_ = bm.node_tree.nodes.new('ShaderNodeOutputMaterial'); bm.node_tree.links.new(e_.outputs[0], o_.inputs[0]); bk.materials.append(bm)
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.location = (W / 2, -W / 2, 40); cam.data.type = 'ORTHO'; cam.data.ortho_scale = W; cam.data.clip_end = 200
sc.render.engine = 'CYCLES'; sc.render.resolution_x = sc.render.resolution_y = size; sc.render.resolution_percentage = 100
if crop:
    x0, y0, x1, y1 = crop; sc.render.use_border = True; sc.render.use_crop_to_border = True
    sc.render.border_min_x, sc.render.border_max_x, sc.render.border_min_y, sc.render.border_max_y = x0 / size, x1 / size, 1 - y1 / size, 1 - y0 / size
wd = bpy.data.worlds.new('w'); sc.world = wd
try: wd.use_nodes = True
except Exception: pass
bg = wd.node_tree.nodes.get('Background') or wd.node_tree.nodes.new('ShaderNodeBackground'); bg.inputs[0].default_value = (1, 1, 1, 1)
sc.view_settings.view_transform = 'Raw'; sc.sequencer_colorspace_settings.name = sc.sequencer_colorspace_settings.name
cy = sc.cycles
if dev == 'gpu':
    pr = bpy.context.preferences.addons['cycles'].preferences; ok = False
    for ty in ('OPTIX', 'CUDA'):
        try:
            pr.compute_device_type = ty; pr.get_devices(); use = [d for d in pr.devices if d.type == ty]
            if use:
                for d in pr.devices: d.use = d.type == ty
                cy.device = 'GPU'; ok = True; print('GPU', use[0].name, ty); break
        except Exception as e: print('no', ty, e)
    if not ok: print('CPU instead')
else: sc.render.threads_mode = 'FIXED'; sc.render.threads = 2
cy.pixel_filter_type = 'BLACKMAN_HARRIS'; cy.filter_width = 1.5; cy.use_adaptive_sampling = False; cy.max_bounces = 4; cy.diffuse_bounces = 4
im = sc.render.image_settings; im.file_format = 'PNG'; im.color_mode = 'RGB'; im.compression = 30
for ps in passes:
    t1 = time.time()
    for name, d in mats.items():
        nt = d['m'].node_tree; L = nt.links; ou, em, df = nt.nodes['OUT'], nt.nodes['EM'], nt.nodes['DF']
        if ps == 'ao': L.new(df.outputs[0], ou.inputs[0])
        else: L.new(d[ps], em.inputs[0]); L.new(em.outputs[0], ou.inputs[0])
    for o in obs: o.hide_render = (bool(o['glass']) and ps in ('col', 'ao')) or (o.name.startswith('occ') and ps != 'ao'); o.visible_camera = not o.name.startswith('occ')
    bg.inputs[1].default_value = 1.0 if ps == 'ao' else 0.0
    cy.samples = aos if ps == 'ao' else 24 if ps == 'col' else 12
    cy.use_denoising = ps == 'ao'
    sc.view_settings.view_transform = 'Standard' if ps == 'col' else 'Raw'
    im.color_depth = '8' if ps == 'col' else '16'
    sc.render.filepath = f'{out}_{ps}.png'; bpy.ops.render.render(write_still=True); print('pass', ps, round(time.time() - t1, 1), 's')
print('done', round(time.time() - t0, 1), 's')
