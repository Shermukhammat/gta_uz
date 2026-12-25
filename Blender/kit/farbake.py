"""Far pictures: photographs LOD0 of a piece straight from the front, back, right, left and top into the 'far' atlas and builds LOD2 on simple boxes.
One small Cycles scene per piece; channels as in the module sheets (colour + paint mask, normal, smoothness, height)."""
import sys, os, math, struct, json
import numpy as np
import bpy
from mathutils import Vector


def _scene():
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; cy = sc.cycles; cy.use_adaptive_sampling = False; cy.use_denoising = False; cy.max_bounces = 0; cy.transparent_max_bounces = 8
    sc.render.threads_mode = 'FIXED'; sc.render.threads = 2; im = sc.render.image_settings; im.file_format = 'PNG'; im.color_mode = 'RGBA'; im.compression = 15; sc.render.film_transparent = True; cy.pixel_filter_type = 'BLACKMAN_HARRIS'; cy.filter_width = 1.5
    w = bpy.data.worlds.new('w'); sc.world = w; cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); cam.data.type = 'ORTHO'; cam.data.clip_end = 2000; sc.collection.objects.link(cam); sc.camera = cam; return sc, cam


def _mat(name, kit, imgs):
    m = bpy.data.materials.new(name)
    try: m.use_nodes = True
    except Exception: pass
    nt = m.node_tree; nt.nodes.clear(); N, L = nt.nodes, nt.links; new = N.new
    def tex(suffix, data):
        p = f'{kit}/Textures/Kit_{name}_{suffix}.png'
        if not os.path.exists(p): return None
        if p not in imgs: imgs[p] = bpy.data.images.load(p); imgs[p].alpha_mode = 'CHANNEL_PACKED'; imgs[p].colorspace_settings.name = 'Non-Color' if data else 'sRGB'
        t = new('ShaderNodeTexImage'); t.image = imgs[p]; return t
    a, d = tex('A', False), tex('N', True); vc = new('ShaderNodeAttribute'); vc.attribute_name = 'col'
    sq = new('ShaderNodeVectorMath'); sq.operation = 'MULTIPLY'; L.new(vc.outputs[0], sq.inputs[0]); L.new(vc.outputs[0], sq.inputs[1])
    wall = new('ShaderNodeAttribute'); wall.attribute_name = 'main'                                  # 1 where the vertex colour is the main paint of the house
    out = {}
    # colour: main paint stays neutral (it comes back through the vertex colour), every other paint is baked in
    mx = new('ShaderNodeMix'); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'; k = new('ShaderNodeMath'); k.operation = 'MULTIPLY'; inv = new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1; L.new(wall.outputs[2], inv.inputs[1])
    if a: L.new(a.outputs[1], k.inputs[0]); L.new(a.outputs[0], mx.inputs[6])
    else: k.inputs[0].default_value = 1; mx.inputs[6].default_value = (.5, .5, .5, 1)
    L.new(inv.outputs[0], k.inputs[1]); L.new(k.outputs[0], mx.inputs[0]); L.new(sq.outputs[0], mx.inputs[7])
    ao = new('ShaderNodeVectorMath'); ao.operation = 'SCALE'; L.new(mx.outputs[2], ao.inputs[0]); L.new(vc.outputs[3], ao.inputs['Scale']); out['col'] = ao.outputs[0]
    pm = new('ShaderNodeMath'); pm.operation = 'MULTIPLY'; (L.new(a.outputs[1], pm.inputs[0]) if a else None); L.new(wall.outputs[2], pm.inputs[1])
    sm = None
    if d: sp = new('ShaderNodeSeparateColor'); L.new(d.outputs[0], sp.inputs[0]); sm = sp
    cb = new('ShaderNodeCombineColor'); L.new(pm.outputs[0], cb.inputs[0]); (L.new(sm.outputs[2], cb.inputs[1]) if sm else None)
    geo = new('ShaderNodeNewGeometry'); vt = new('ShaderNodeVectorTransform'); vt.vector_type = 'POINT'; vt.convert_from = 'WORLD'; vt.convert_to = 'CAMERA'; L.new(geo.outputs['Position'], vt.inputs[0]); sx = new('ShaderNodeSeparateXYZ'); L.new(vt.outputs[0], sx.inputs[0]); hg = new('ShaderNodeMath'); hg.operation = 'MULTIPLY_ADD'; hg.name = 'HG'; hg.use_clamp = True; L.new(sx.outputs[2], hg.inputs[0]); L.new(hg.outputs[0], cb.inputs[2]); out['msk'] = cb.outputs[0]
    # height of the module picture on top of the geometry, in camera pixels
    if d: ad = new('ShaderNodeMath'); ad.operation = 'MULTIPLY_ADD'; ad.name = 'HM'; L.new(d.outputs[1], ad.inputs[0]); ad.inputs[1].default_value = 0; ad2 = new('ShaderNodeMath'); ad2.operation = 'ADD'; ad2.use_clamp = True; L.new(hg.outputs[0], ad2.inputs[0]); L.new(ad.outputs[0], ad2.inputs[1]); hg.use_clamp = False; L.new(ad2.outputs[0], cb.inputs[2])
    # normal in camera space, module normal added
    nt2 = new('ShaderNodeVectorTransform'); nt2.vector_type = 'NORMAL'; nt2.convert_from = 'WORLD'; nt2.convert_to = 'CAMERA'; L.new(geo.outputs['Normal'], nt2.inputs[0]); en = new('ShaderNodeVectorMath'); en.operation = 'MULTIPLY_ADD'; en.inputs[1].default_value = (.5, .5, .5); en.inputs[2].default_value = (.5, .5, .5)
    if d:
        sb = new('ShaderNodeCombineXYZ'); 
        for i in (0, 1): q = new('ShaderNodeMath'); q.operation = 'MULTIPLY_ADD'; q.inputs[1].default_value = 2; q.inputs[2].default_value = -1; L.new(sm.outputs[i], q.inputs[0]); L.new(q.outputs[0], sb.inputs[i])
        ad3 = new('ShaderNodeVectorMath'); ad3.operation = 'ADD'; L.new(nt2.outputs[0], ad3.inputs[0]); L.new(sb.outputs[0], ad3.inputs[1]); L.new(ad3.outputs[0], en.inputs[0])
    else: L.new(nt2.outputs[0], en.inputs[0])
    out['nrm'] = en.outputs[0]
    em = new('ShaderNodeEmission'); ou = new('ShaderNodeOutputMaterial'); L.new(em.outputs[0], ou.inputs[0])
    if name == 'green' and a:                                        # leaves are cut out
        tr = new('ShaderNodeBsdfTransparent'); gt = new('ShaderNodeMath'); gt.operation = 'GREATER_THAN'; gt.inputs[1].default_value = .42; L.new(a.outputs[1], gt.inputs[0]); ms = new('ShaderNodeMixShader'); L.new(gt.outputs[0], ms.inputs[0]); L.new(tr.outputs[0], ms.inputs[1]); L.new(em.outputs[0], ms.inputs[2]); L.new(ms.outputs[0], ou.inputs[0])
    m['_'] = 1; return m, out, em


VIEW = dict(f=((0, 1), ), b=((0, -1), ), r=((1, 0), ), l=((-1, 0), ))


def shoot(mesh, kit, views, main=None, spp=16, tmp='/tmp/far', alpha=False):
    """mesh: kmesh.Mesh. views: {name: dict(dir='f|b|r|l|t', u=(a0, a1), v=(b0, b1), px=(w, h), plane=depth of the zero plane)}.
    u runs to the right as seen from outside, in metres along that direction; v = height (or depth for the top view).
    Returns {name: (colour rgba u8, detail u8)}. main = square root coded paint that stays tintable."""
    os.makedirs(tmp, exist_ok=True); sc, cam = _scene(); imgs = {}; P, Nn, U, C = np.array(mesh.p, 'f8'), np.array(mesh.n, 'f8'), np.array(mesh.t, 'f8'), np.array(mesh.c, 'f8'); em_ = {}
    is_main = np.ones(len(P)) if main is None else (np.abs(C[:, :3] - np.array(main)).max(1) < .02).astype('f8')
    B = lambda p: np.stack([p[:, 0], p[:, 2], p[:, 1]], 1)                        # Unity (left handed, Y up) to Blender (right handed, Z up)
    for nm, idx in mesh.f.items():
        T = np.array(idx).reshape(-1, 3)[:, [0, 2, 1]]; me = bpy.data.meshes.new(nm); me.vertices.add(len(P)); me.vertices.foreach_set('co', B(P).astype('f4').reshape(-1)); me.loops.add(T.size); me.loops.foreach_set('vertex_index', T.reshape(-1).astype('i4')); me.polygons.add(len(T)); me.polygons.foreach_set('loop_start', np.arange(0, T.size, 3, dtype='i4'))
        me.uv_layers.new(name='uv').data.foreach_set('uv', U[T.reshape(-1)].astype('f4').reshape(-1)); me.color_attributes.new('col', 'FLOAT_COLOR', 'POINT').data.foreach_set('color', C.astype('f4').reshape(-1)); at = me.attributes.new('main', 'FLOAT', 'POINT'); at.data.foreach_set('value', is_main.astype('f4')); me.update(calc_edges=True); me.normals_split_custom_set_from_vertices(B(Nn).tolist())
        m, o, em = _mat(nm, kit, imgs); em_[nm] = (m, o, em); me.materials.append(m); sc.collection.objects.link(bpy.data.objects.new(nm, me))
    res = {}
    for vn, v in views.items():
        (a0, a1), (b0, b1), (w, h) = v['u'], v['v'], v['px']; ca, cb = (a0 + a1) / 2, (b0 + b1) / 2; far = 500.0; dr = v['dir']
        if dr == 't': cam.location = (ca, cb, far); cam.rotation_euler = (0, 0, 0)
        else:
            n = dict(f=(0, 1), b=(0, -1), r=(1, 0), l=(-1, 0))[dr]; rt = (-n[1], n[0])                     # Unity x, z; right seen from outside = (-nz, nx)
            pos = np.array([rt[0] * ca + n[0] * far, cb, rt[1] * ca + n[1] * far])[None]; q = B(pos)[0]; cam.location = tuple(q); dd = Vector((-n[0], -n[1], 0)); cam.rotation_euler = dd.to_track_quat('-Z', 'Y').to_euler()
        ppm = w / (a1 - a0); sc.render.resolution_x, sc.render.resolution_y = w, h; cam.data.sensor_fit = 'HORIZONTAL'; cam.data.ortho_scale = a1 - a0; sc.render.pixel_aspect_x, sc.render.pixel_aspect_y = 1, 1
        ay = ((b1 - b0) / h) / ((a1 - a0) / w)                                  # pixels need not be square
        if ay >= 1: sc.render.pixel_aspect_y = ay
        else: sc.render.pixel_aspect_x = 1 / ay
        chans = {}
        for ps in ('col',) if alpha else ('col', 'nrm', 'msk'):
            for nm, (m, o, em) in em_.items():
                m.node_tree.links.new(o[ps], em.inputs[0])
                if ps == 'msk':
                    hg = m.node_tree.nodes['HG']; hg.inputs[1].default_value = -ppm / 128.0; hg.inputs[2].default_value = .5 + (far - v.get('plane', 0.0)) * ppm / 128.0; hm = m.node_tree.nodes.get('HM')
                    if hm: hm.inputs[1].default_value = ppm / 80.0; hm.inputs[2].default_value = -.5 * ppm / 80.0
            sc.view_settings.view_transform = 'Standard' if ps == 'col' else 'Raw'; sc.render.image_settings.color_depth = '8'; sc.cycles.samples = spp if ps == 'col' else max(8, spp // 2); sc.render.filepath = f'{tmp}/{vn}_{ps}.png'; bpy.ops.render.render(write_still=True)
            import cv2; im = cv2.imread(sc.render.filepath, cv2.IMREAD_UNCHANGED); chans[ps] = im[..., [2, 1, 0, 3]].astype('f4')
        al = chans['col'][..., 3:] / 255
        if alpha: chans['msk'] = chans['nrm'] = chans['col']
        c = np.concatenate([chans['col'][..., :3], chans['msk'][..., :1]], 2); d = np.concatenate([chans['nrm'][..., :2], chans['msk'][..., 1:3]], 2)
        res[vn] = (bleed(c, al[..., 0], .5), np.round(al[..., 0] * 255).astype('u1')) if alpha else (bleed(c, al[..., 0]), bleed(d, al[..., 0]))
    return res


def bleed(img, a, lim=.6):
    """Fill empty pixels with the nearest covered colour, so nothing dark creeps in at the edges."""
    import cv2
    ok = a > lim
    if ok.all() or not ok.any(): return np.clip(np.round(img), 0, 255).astype('u1')
    _, lab = cv2.distanceTransformWithLabels((~ok).astype('u1'), cv2.DIST_L2, 3, labelType=cv2.DIST_LABEL_PIXEL); src = np.zeros(lab.max() + 1, 'i8'); src[lab[ok]] = np.flatnonzero(ok); out = img.reshape(-1, img.shape[2])[src[lab]]; return np.clip(np.round(out), 0, 255).astype('u1')
