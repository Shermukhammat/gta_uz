"""Photographs bunches of real leaves (ambientCG leaf scans, CC0) on small twigs: the leaf cards of trees, bushes, hedges and flowers.
python3 -I leaf_cards.py texture_folder out_folder [names]  ->  name.png (RGBA, colour bled under the edges)"""
import sys, os, math, random
import numpy as np, bpy, cv2
from mathutils import Vector, Matrix, Euler
TEX, OUT = sys.argv[1], sys.argv[2]; ONLY = sys.argv[3].split(',') if len(sys.argv) > 3 else None
os.makedirs(OUT, exist_ok=True)
CELL = dict(LeafSet010=[(.05, .02, .48, .47), (.57, .05, .91, .47), (.05, .50, .48, .99), (.60, .50, .90, .99)], LeafSet004=[(.10, .03, .36, .50), (.36, .03, .63, .50), (.64, .05, .92, .48), (.11, .52, .37, .97), (.41, .53, .64, .97), (.66, .54, .92, .97)],
            LeafSet009=[(.02, .02, .31, .49), (.34, .02, .65, .49), (.68, .03, .97, .49), (.02, .55, .31, .96), (.36, .53, .63, .97)], LeafSet022=[(.39, .02, .61, .47), (.70, .02, .92, .47), (.39, .52, .60, .97), (.70, .51, .93, .97)], LeafSet014=[(.05, .02, .27, .50), (.37, .02, .64, .47), (.71, .03, .96, .47), (.05, .53, .32, .97), (.38, .52, .64, .97), (.71, .52, .96, .97)])
# name: leaf set, leaf length (m), leaves, card size (m), colour factor, saturation of the variation, shape
CARDS = dict(
    chinar1=('LeafSet010', .24, 270, 1.9, (.60, .74, .62), 'round'), chinar2=('LeafSet010', .23, 200, 1.9, (.66, .78, .60), 'fan'), chinar3=('LeafSet010', .25, 150, 1.9, (.72, .82, .60), 'droop'),
    poplar1=('LeafSet004', .17, 215, 1.5, (1.0, 1.10, 1.0), 'tall'), poplar2=('LeafSet004', .17, 150, 1.5, (1.2, 1.25, 1.1), 'fan'),
    mulb1=('LeafSet014', .18, 230, 1.6, (.32, .46, .30), 'round'), mulb2=('LeafSet014', .18, 160, 1.6, (.38, .52, .32), 'droop'),
    bush1=('LeafSet022', .10, 380, 1.0, (.42, .52, .46), 'round'), bush2=('LeafSet022', .10, 250, 1.0, (.50, .60, .48), 'fan'),
    pine1=('needle', .16, 86, 1.5, (1, 1, 1), 'pine'), pine2=('needle', .16, 56, 1.5, (1, 1, 1), 'pinetip'))
RES = 512


def outline(shape, a):
    """Radius of the bunch at an angle (0 = right, 90 = up), 1 = edge of the card."""
    w = .06 * math.sin(3 * a + 1) + .05 * math.sin(5 * a + 2.2) + .04 * math.sin(9 * a)
    if shape == 'round': return .84 + w
    if shape == 'fan': return (.62 + .30 * max(0, math.sin(a))) + w
    if shape == 'droop': return (.66 + .22 * abs(math.cos(a)) - .10 * max(0, -math.sin(a))) + w
    if shape == 'tall': return .56 + .38 * abs(math.sin(a)) + w
    return .85 + w


def scene():
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.render.film_transparent = True; sc.cycles.use_adaptive_sampling = False; sc.cycles.transparent_max_bounces = 40; sc.cycles.max_bounces = 5
    sc.render.resolution_x = sc.render.resolution_y = RES; sc.render.threads_mode = 'FIXED'; sc.render.threads = 2; im = sc.render.image_settings; im.file_format = 'PNG'; im.color_mode = 'RGBA'; w = bpy.data.worlds.new('w'); sc.world = w
    try: w.use_nodes = True
    except Exception: pass
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.0; cam.location = (0, 0, 10); sc.collection.objects.link(cam); sc.camera = cam; return sc, w


def material(name, tex=None, tint=(1, 1, 1)):
    m = bpy.data.materials.new(name)
    try: m.use_nodes = True
    except Exception: pass
    nt = m.node_tree; nt.nodes.clear(); N, L = nt.nodes, nt.links; new = N.new; vc = new('ShaderNodeAttribute'); vc.attribute_name = 'col'; ml = new('ShaderNodeVectorMath'); ml.operation = 'MULTIPLY'; L.new(vc.outputs[0], ml.inputs[0]); al = None
    if tex:
        c = new('ShaderNodeTexImage'); c.image = bpy.data.images.load(f'{TEX}/{tex}/Color.jpg'); L.new(c.outputs[0], ml.inputs[1]); o = new('ShaderNodeTexImage'); o.image = bpy.data.images.load(f'{TEX}/{tex}/Opacity.jpg'); o.image.colorspace_settings.name = 'Non-Color'; g = new('ShaderNodeMath'); g.operation = 'GREATER_THAN'; g.inputs[1].default_value = .5; L.new(o.outputs[0], g.inputs[0]); al = g.outputs[0]
    else: ml.inputs[1].default_value = tint
    em = new('ShaderNodeEmission'); em.name = 'EM'; L.new(ml.outputs[0], em.inputs[0]); df = new('ShaderNodeBsdfDiffuse'); df.inputs[0].default_value = (.75, .75, .75, 1); tl = new('ShaderNodeBsdfTranslucent'); tl.inputs[0].default_value = (.75, .75, .75, 1); mx = new('ShaderNodeMixShader'); mx.name = 'DF'; mx.inputs[0].default_value = .35; L.new(df.outputs[0], mx.inputs[1]); L.new(tl.outputs[0], mx.inputs[2])
    tr = new('ShaderNodeBsdfTransparent'); mm = new('ShaderNodeMixShader'); mm.name = 'MM'; L.new(tr.outputs[0], mm.inputs[1]); L.new(em.outputs[0], mm.inputs[2])
    if al: L.new(al, mm.inputs[0])
    else: mm.inputs[0].default_value = 1
    ou = new('ShaderNodeOutputMaterial'); L.new(mm.outputs[0], ou.inputs[0]); return m


class Geo:
    def __init__(s): s.v, s.f, s.uv, s.c = [], [], [], []
    def quad(s, p, uv, c): b = len(s.v); s.v += p; s.f.append((b, b + 1, b + 2, b + 3)); s.uv += uv; s.c += [c] * 4
    def obj(s, sc, m):
        if not s.f: return
        me = bpy.data.meshes.new('g'); me.from_pydata(s.v, [], s.f); u = me.uv_layers.new(name='uv'); u.data.foreach_set('uv', np.array(s.uv, 'f4').reshape(-1)); a = me.color_attributes.new('col', 'FLOAT_COLOR', 'CORNER'); a.data.foreach_set('color', np.array([(*c, 1) for c in s.c], 'f4').reshape(-1)); me.materials.append(m); sc.collection.objects.link(bpy.data.objects.new('g', me))


def leaf(g, cell, pos, yaw, size, tilt, roll, col, fold=.18):
    """One leaf: stem at pos, pointing to yaw (0 = up), made of two halves folded along the middle."""
    x0, y0, x1, y1 = cell; asp = (x1 - x0) / (y1 - y0); w = size * asp / 2; M = Matrix.Translation(pos) @ Euler((tilt, roll, 0)).to_matrix().to_4x4().normalized(); R = Matrix.Rotation(-yaw, 4, 'Z'); M = Matrix.Translation(pos) @ R @ Euler((tilt, roll, 0)).to_matrix().to_4x4(); um = (x0 + x1) / 2
    for sg in (-1, 1):
        p = [M @ Vector((0, 0, 0)), M @ Vector((sg * w, 0, fold * w)), M @ Vector((sg * w, size, fold * w - .05 * size)), M @ Vector((0, size, -.05 * size))]; ue = x0 if sg < 0 else x1; uv = [(um, 1 - y1), (ue, 1 - y1), (ue, 1 - y0), (um, 1 - y0)]
        if sg < 0: p = p[::-1]; uv = uv[::-1]
        g.quad([tuple(q) for q in p], uv, col)


def twig(g, a, b, r0, r1, col, z=0.0):
    a, b = Vector(a), Vector(b); d = b - a; n = Vector((-d.y, d.x, 0)).normalized() if (d.x or d.y) else Vector((1, 0, 0)); g.quad([tuple(a - n * r0), tuple(a + n * r0), tuple(b + n * r1), tuple(b - n * r1)], [(0, 0)] * 4, col)


def card(name, spec, seed):
    kind, size, n, metres, tint, shape = spec; r = random.Random(seed); sc, w = scene(); k = 2.0 / metres; lg, tg = Geo(), Geo()
    if kind == 'needle':
        # pine: twigs like bottle brushes
        ends = []
        main = [(0, -.92, 0), (r.uniform(-.08, .08), -.2, .05), (r.uniform(-.1, .1), .45 if shape == 'pine' else .3, .1)]
        for a, b in zip(main[:-1], main[1:]): twig(tg, a, b, .022, .014, (.16, .10, .06))
        for i in range(n):
            t = i / n; y = -.62 + 1.2 * t; sg = 1 if i % 2 else -1; ln = (.80 - .42 * t) * r.uniform(.75, 1.05) * (1 if shape == 'pine' else .8); a = math.radians(r.uniform(28, 68)) * sg; p = Vector((0, y, r.uniform(-.1, .1))); q = p + Vector((math.sin(a) * ln, math.cos(a) * ln * .8, r.uniform(-.25, .25))); twig(tg, p, q, .010, .006, (.15, .10, .06)); ends.append((p, q))
        ends.append((Vector((0, .3, .1)), Vector((0, .86, .1))))
        for p, q in ends:
            d = q - p; L = d.length; d.normalize(); m = int(L / .011)
            for j in range(m):
                t = r.uniform(.12, 1.0); o = p + d * (L * t); a = r.uniform(0, 2 * math.pi); side = d.orthogonal().normalized(); side.rotate(Matrix.Rotation(a, 3, d)); nl = size * k * r.uniform(.75, 1.1); e = o + (d * .72 + side * .70).normalized() * nl; z = r.uniform(.65, 1.25); c = (.050 * z, .115 * z, .038 * z) if r.random() > .06 else (.20 * z, .16 * z, .06 * z)
                h = d.cross(side).normalized() * .0065; h = Vector((-(e - o).y, (e - o).x, 0)).normalized() * .0068; lg.quad([tuple(o - h), tuple(o + h), tuple(e + h * .4), tuple(e - h * .4)], [(0, 0)] * 4, c)
        lm = material('needles')
    else:
        cells = CELL[kind]; tw = []
        for i in range(9 if n > 100 else 7):
            a = math.radians(r.uniform(-115, 115)) if shape != 'droop' else math.radians(r.uniform(-150, 150)); L = outline(shape, math.pi / 2 - a) * r.uniform(.72, .95); b = (math.sin(a) * L, math.cos(a) * L * (.95) - (.12 if shape != 'round' else 0), r.uniform(-.25, .25)); c = (b[0] * .45, b[1] * .45 - .1, b[2] * .4); s0 = (0, -.55 if shape in ('fan', 'tall') else -.15, 0); twig(tg, s0, c, .012, .009, (.13, .09, .055)); twig(tg, c, b, .009, .004, (.14, .10, .06)); tw.append((s0, c, b))
        pts = []
        for i in range(n):
            for _ in range(30):
                a = r.uniform(0, 2 * math.pi); rad = math.sqrt(r.random()) * outline(shape, a); p = (math.cos(a) * rad, math.sin(a) * rad)
                if all((p[0] - q[0]) ** 2 + (p[1] - q[1]) ** 2 > (size * k * .20) ** 2 for q in pts[-90:]): break
            pts.append(p)
        for i, (x, y) in enumerate(pts):
            s = size * k * r.uniform(.72, 1.12); out = math.atan2(x, y); yaw = out + r.gauss(0, .75); dz = r.uniform(-.35, .35); edge = math.hypot(x, y); b = r.choice((r.uniform(.42, .8), r.uniform(.75, 1.15), r.uniform(1.0, 1.45))) * (.80 + .32 * edge); hue = r.gauss(0, .10); c = (tint[0] * b * (1 + hue * 1.4), tint[1] * b, tint[2] * b * (1 - hue)); px, py = x - math.sin(yaw) * s * .45, y - math.cos(yaw) * s * .45
            lim = .97; tipx, tipy = px + math.sin(yaw) * s, py + math.cos(yaw) * s
            if max(abs(tipx), abs(tipy), abs(px), abs(py)) > lim: f = lim / max(abs(tipx), abs(tipy), abs(px), abs(py)); px *= f; py *= f; s *= .85
            leaf(lg, r.choice(cells), Vector((px, py, dz)), yaw, s, math.radians(r.gauss(-8, 26)), math.radians(r.gauss(0, 30)), c)
        lm = material('leaves', kind)
    lg.obj(sc, lm); tm = material('twigs'); tg.obj(sc, tm); mats = [lm, tm]; bg = w.node_tree.nodes.get('Background') or w.node_tree.nodes.new('ShaderNodeBackground'); bg.inputs[0].default_value = (1, 1, 1, 1); res = {}
    for ps in ('col', 'ao'):
        for m in mats: nt = m.node_tree; nt.links.new(nt.nodes['EM' if ps == 'col' else 'DF'].outputs[0], nt.nodes['MM'].inputs[2])
        bg.inputs[1].default_value = 1.0 if ps == 'ao' else 0.0; sc.cycles.samples = 40 if ps == 'ao' else 40; sc.cycles.use_denoising = ps == 'ao'; sc.view_settings.view_transform = 'Raw' if ps == 'ao' else 'Standard'; f = f'{OUT}/_{name}_{ps}.png'; sc.render.filepath = f; bpy.ops.render.render(write_still=True); res[ps] = cv2.imread(f, cv2.IMREAD_UNCHANGED).astype('f4') / 255
    c, a = res['col'][..., :3], res['col'][..., 3]; ao = np.clip(res['ao'][..., :3].mean(2) / .62, 0, 1); lin = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4) * (.20 + .80 * ao ** 1.6)[..., None]; c = np.clip(np.where(lin <= .0031308, lin * 12.92, 1.055 * np.maximum(lin, 1e-6) ** (1 / 2.4) - .055), 0, 1)
    g_ = c.mean(2, keepdims=True); c = c * .78 + g_ * .22 * np.array([.86, 1.0, 1.02])[None, None]        # calmer green
    ok = a > .5; _, lab = cv2.distanceTransformWithLabels((~ok).astype('u1'), cv2.DIST_L2, 3, labelType=cv2.DIST_LABEL_PIXEL); src = np.zeros(lab.max() + 1, 'i8'); src[lab[ok]] = np.flatnonzero(ok); fill = c.reshape(-1, 3)[src[lab]]; soft = cv2.GaussianBlur(fill, (0, 0), 6); c = np.where(ok[..., None], c, fill * .5 + soft * .5)
    cv2.imwrite(f'{OUT}/{name}.png', np.round(np.dstack([c, a]) * 255).astype('u1')); print(name, 'cover', round(float((a > .42).mean()), 2), flush=True)


for i, (n, s) in enumerate(CARDS.items()):
    if not ONLY or n in ONLY: card(n, s, i + 3)
