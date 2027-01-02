"""The fuel truck of the hangar, out of "Ural ATZ-5-4320 Fuel truck" by Hsu.Pei.Ge (Sketchfab, CC BY 4.0).
  python3 truck.py <ural.glb> <Assets>       writes Planes/Hangar/fuel_truck.bytes and fuel_wheel.bytes (KMSH, material UZ/KitBuilding)
Army badges, number plates and everything nobody can see from outside go; white and orange paint, letters in Uzbek, soft shadows in the corners'
alpha. Three levels each. Unity space: x right, y up, z ahead, metres, zero = on the ground below the middle. Wheel: zero = its middle, +x = outside.
The six wheels are WHEELS. Needs bpy and numpy."""
import sys, os, json, struct, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, gear as G
from mathutils import Vector
from mathutils.bvhtree import BVHTree
src, assets = sys.argv[1:3]; S = 7.9 / 28.5; rng = np.random.default_rng(3)
WHITE, ORANGE, DARK, RUBBER, GREY, GLASS, LAMP, AMBER, RED = (.72, .71, .68), (.86, .20, .03), (.045, .046, .05), (.022, .022, .023), (.16, .165, .175), (.02, .03, .038), (.78, .8, .82), (.85, .33, .02), (.55, .02, .015)
PAINT = dict(blinn3=WHITE, blinn5=DARK, lambert2=RUBBER, blinn6=LAMP, blinn4=(.055, .056, .06), blinn1=GLASS, blinn12=None, blinn2=AMBER, Body_blinn10=ORANGE, Label_blinn11=DARK, Panel_blinn8=None, blinn7=RED, blinn9=RED)
b = open(src, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; g = json.loads(b[20:20 + n]); blob = b[28 + n:]
def acc(i):
    a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]; t = {5126: '<f4', 5125: '<u4', 5123: '<u2', 5121: 'u1'}[a['componentType']]; w = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0)
    k = np.dtype(t).itemsize * w; s = v.get('byteStride', k)
    return np.ndarray((a['count'], w), t, blob, o, (s, np.dtype(t).itemsize)).astype(float)
def mat(o):
    if 'matrix' in o: return np.array(o['matrix'], float).reshape(4, 4).T
    M = np.eye(4); x, y, z, w = o.get('rotation', (0, 0, 0, 1)); M[:3, :3] = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * np.array(o.get('scale', (1, 1, 1))); M[:3, 3] = o.get('translation', (0, 0, 0)); return M
parts = []                                                          # name of the group, material, corners in Unity space
def walk(i, M, group):
    o = g['nodes'][i]; M = M @ mat(o); group = 'tyres' if o.get('name') == 'Tire_Gp' else group
    if group == 'tyres' and o.get('name', '').startswith('pCylinder') and '_' not in o['name'] and o['name'] in TOP: group = o['name']
    for p in g['meshes'][o['mesh']]['primitives'] if 'mesh' in o else []:
        v = acc(p['attributes']['POSITION']); v = (np.c_[v, np.ones(len(v))] @ M.T)[:, :3] * [-1, 1, 1]; t = acc(p['indices']).astype(int).reshape(-1, 3)[:, ::-1]; parts.append((group, g['materials'][p['material']]['name'], v[t]))
    for c in o.get('children', []): walk(c, M, group)
def find(name): return next(o for o in g['nodes'] if o.get('name') == name)
TOP = {g['nodes'][c]['name'] for c in find('Tire_Gp')['children']}
for r in g['scenes'][0]['nodes']: walk(r, np.eye(4), 'body')
P = np.concatenate([t.reshape(-1, 3) for _, _, t in parts]); lo, hi = P.min(0), P.max(0); S = 7.9 / (hi[2] - lo[2]); off = np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]); print('size', (hi - lo) * S, 'parts', len(parts), sum(len(t) for *_, t in parts))
parts = [(a, m, (t - off) * S) for a, m, t in parts]
wheels = {}
for a, m, t in parts:
    if a in TOP: wheels.setdefault(a, []).append(t)
box = {a: (np.concatenate(w).reshape(-1, 3).min(0), np.concatenate(w).reshape(-1, 3).max(0)) for a, w in wheels.items()}; mid = {a: (x + y) / 2 for a, (x, y) in box.items()}; W = [a for a in mid if mid[a][1] < .9]
print('WHEELS', [np.round(mid[a], 3).tolist() for a in W], 'radius', round(float((box[W[0]][1] - box[W[0]][0])[1] / 2), 3), 'others', [a for a in mid if a not in W])
print('board', [(np.round(t.reshape(-1, 3).min(0), 3), np.round(t.reshape(-1, 3).max(0), 3)) for a, m, t in parts if m == 'Body_blinn10'][-2:])
model = max((a for a in W if mid[a][0] > 0), key=lambda a: mid[a][2])


def mesh(tris, name='m'):
    v, i = np.unique(np.round(tris.reshape(-1, 3), 5), axis=0, return_inverse=True); f = i.reshape(-1, 3); f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])]; m = bpy.data.meshes.new(name); m.from_pydata(v.tolist(), [], f.tolist()); m.update(); return m
def out(m): m.calc_loop_triangles(); v = np.array([x.co for x in m.vertices]); return v[np.array([t.vertices for t in m.loop_triangles])] if len(m.loop_triangles) else np.zeros((0, 3, 3))
def fewer(tris, want):
    if len(tris) <= want or want < 4: return tris
    o = bpy.data.objects.new('o', mesh(tris)); bpy.context.scene.collection.objects.link(o); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = want / len(tris); e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); r = out(e.to_mesh()); e.to_mesh_clear(); bpy.data.objects.remove(o); return r
def large(tris, least):
    """Without the pieces that are smaller than this, in metres."""
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    v, i = np.unique(np.round(tris.reshape(-1, 3), 3), axis=0, return_inverse=True); f = i.reshape(-1, 3); e = np.r_[f[:, :2], f[:, 1:]]; _, c = connected_components(coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (len(v),) * 2), False); k = c[f[:, 0]]; big = [x for x in np.unique(k) if np.linalg.norm(np.ptp(tris[k == x].reshape(-1, 3), axis=0)) > least]
    return tris[np.isin(k, big)]
def ball(k): i = np.arange(k) + .5; y = 1 - 2 * i / k; a = i * 2.39996; r = np.sqrt(1 - y * y); return np.stack([r * np.cos(a), y, r * np.sin(a)], 1)
def tree(tris): return BVHTree.FromPolygons(tris.reshape(-1, 3).tolist(), np.arange(len(tris) * 3).reshape(-1, 3).tolist())
def normal(t): q = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]); return q / np.maximum(np.linalg.norm(q, axis=1, keepdims=True), 1e-12)     # clockwise seen from outside, in a left-handed space


def seen(tris, all_, ways=40):
    """Each triangle as often as it is seen from outside: as it is, turned round, both or not at all."""
    T = tree(all_); D = ball(ways); D = D[D[:, 1] > -.35]; nn = normal(tris); c = tris.mean(1); keep = []
    for k in range(len(tris)):
        for s in (1, -1):
            a = nn[k] * s; hit = 0; w = D[D @ a > .12]; at = c[k] + a * .004
            for d in w:
                if T.ray_cast(Vector(at), Vector(d), 30.)[0] is None: hit += 1
            if hit > max(0, .06 * len(w)): keep.append(tris[k] if s > 0 else tris[k][::-1])
    return np.array(keep).reshape(-1, 3, 3)


def shade(groups, ways=40, ground=True):
    """One level: corners with colour and soft shadow, smooth where the surface bends less than 40 degrees."""
    all_ = np.concatenate([t for _, t in groups]); T = tree(all_); D = ball(ways); pos, nor, col, idx = [], [], [], 0
    for rgb, t in groups:
        q = t.reshape(-1, 3); fn = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]); u = fn / np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12); _, i = np.unique(np.round(q, 4), axis=0, return_inverse=True); i = i.ravel(); by = {}
        for k, v in enumerate(i): by.setdefault(v, []).append(k // 3)
        nn = np.array([sum(fn[f] for f in by[v] if u[f] @ u[k // 3] > .77) for k, v in enumerate(i)]); nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-12)
        pos.append(q); nor.append(nn); col.append(np.tile(rgb, (len(q), 1)))
    pos, nor, col = map(np.concatenate, (pos, nor, col)); key = np.c_[np.round(pos, 4), np.round(nor, 2), np.round(col, 3)]; _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); pos, nor, col = pos[first], nor[first], col[first]; ao = np.ones(len(pos))
    for k in range(len(pos)):
        w = D[D @ nor[k] > .1]; e = w @ nor[k]; at = pos[k] + nor[k] * .012; free = 0.
        for d, x in zip(w, e):
            h = T.ray_cast(Vector(at), Vector(d), 1.6)
            f = 1. if h[0] is None else min(1., h[3] / 1.6) ** 1.5
            if ground and d[1] < 0: f = min(f, .45 + .55 * min(1., at[1] / -d[1] / 3.))
            free += x * f
        ao[k] = free / e.sum()
    c = np.zeros((len(pos), 4), 'u1'); c[:, :3] = np.round(np.sqrt(np.clip(col, 0, 1)) * 255); c[:, 3] = np.round(np.clip(.22 + .78 * ao, 0, 1) * 255)
    return dict(p=pos, n=nor, u=np.zeros((len(pos), 2)), c=c, s=[('props', inv.reshape(-1, 3))])


def letters(text, high, middle, side):
    f = bpy.data.fonts.load(os.path.dirname(os.path.abspath(__file__)) + '/../../Tools/ui/fonts/red-hat-display-800-normal.ttf', check_existing=True); c = bpy.data.curves.new('t', 'FONT'); c.body = text; c.font = f; c.size = 1; c.resolution_u = 2
    o = bpy.data.objects.new('t', c); bpy.context.scene.collection.objects.link(o); e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); t = out(e.to_mesh())[..., :2]; e.to_mesh_clear(); bpy.data.objects.remove(o); q = t.reshape(-1, 2); a, z = q.min(0), q.max(0); t = (t - (a + z) / 2) * high / (z[1] - a[1]); print('letters', len(t), 'wide', np.ptp(t[..., 0]))
    r = np.stack([np.full(t.shape[:2], side * middle[0]), t[..., 1] + middle[1], t[..., 0] * side + middle[2]], -1); nn = normal(r)[:, 0] * side; r[nn < 0] = r[nn < 0][:, ::-1]; return r

def outward(r, mid): r = np.array(r, float); bad = (normal(r) * (r.mean(1) - mid)).sum(1) < 0; r[bad] = r[bad][:, ::-1]; return r
def block(mid, half):
    r = []
    for a in range(3):
        for s in (-1, 1):
            p = [[0, 0, 0] for _ in range(4)]
            for k, (x, y) in enumerate(((-1, -1), (1, -1), (1, 1), (-1, 1))): p[k][a], p[k][(a + 1) % 3], p[k][(a + 2) % 3] = s, x, y
            p = np.array(p) * half + mid; r += [p[[0, 1, 2]], p[[0, 2, 3]]]
    return outward(r, np.array(mid))
def stub(at, r0, r1, n=12):
    """A short pipe to the right."""
    a = np.arange(n + 1) * 2 * math.pi / n; at = np.array(at); r = []; ring = lambda x, q, b: at + (x, q * math.cos(b), q * math.sin(b))
    for i in range(n): A, B_, C, E = ring(0, r0, a[i]), ring(.05, r1, a[i]), ring(.05, r1, a[i + 1]), ring(0, r0, a[i + 1]); r += [(A, B_, C), (A, C, E), (ring(.05, 0, 0), B_, C)]
    return outward(r, at - (.2, 0, 0))
# The pump box behind the rear wheel on the right: there the nozzle hangs (HOOK) and the hose comes out (ROOT). FuelTruck.cs knows the same points.
PUMP, HOOK, ROOT = (1.22, .80, -3.56), (1.41, .93, -3.44), (1.41, .70, -3.70)


body = {}
for a, m, t in parts:
    if a in W or PAINT[m] is None: continue
    body.setdefault(m, []).append(t)
body = {m: np.concatenate(t) for m, t in body.items()}; big = lambda m: m == 'lambert2'
body = {m: fewer(t, 5200 if m == 'lambert2' else len(t)) for m, t in body.items()}                # the spare wheel has a tread like the others
for m, new, which in (('blinn1', 'lens', lambda c: c[:, 1] < 1.62), ('Body_blinn10', 'blinn3', lambda c: c[:, 2] > .3)):      # glass of the lamps; the badges on the doors
    k = which(body[m].mean(1)); body[new] = np.concatenate([body.get(new, np.zeros((0, 3, 3))), body[m][k]]); body[m] = body[m][~k]
PAINT['lens'] = LAMP
B = np.concatenate([t for a, m, t in parts if m == 'Body_blinn10']).reshape(-1, 3); XS = {-1: float(-B[:, 0].min()), 1: float(B[:, 0].max())}; X = XS[1]; inb = B[B[:, 0] > X - .02]; cz, cy = (inb[:, 2].min() + inb[:, 2].max()) / 2, (inb[:, 1].min() + inb[:, 1].max()) / 2; print('board', X, cy, cz, np.ptp(inb[:, 2]))
L = []
for share, text, ways in ((.62, True, 48), (.20, True, 32), (.055, False, 24)):
    q = {m: t if share > .5 else large(t, .22 if text else .6) for m, t in body.items()}; q = {m: fewer(t, max(12, int(len(body[m]) * share))) if m != 'Body_blinn10' else t for m, t in q.items() if len(t)}
    full = np.concatenate(list(q.values())); q = [(PAINT[m], t) for m, t in ((m, seen(t, full)) for m, t in q.items()) if len(t)]
    q += [(GREY, block(PUMP, (.19, .24, .30)))] + ([(DARK, stub(HOOK, .075, .065)), (WHITE, stub(ROOT, .05, .045))] if text else [])
    if text: q += [(WHITE, letters('YONG‘INGA XAVFLI', .29, (XS[s] + (.006 if share > .5 else .02), cy, cz), s)) for s in (-1, 1)]
    L.append(shade(q, ways)); print('level', sum(len(t) for _, t in q), len(L[-1]['p']))
G.write(assets + '/Planes/Hangar/fuel_truck.bytes', L)
w = {}
for a, m, t in parts:
    if a == model and PAINT[m] is not None: w.setdefault(m, []).append(t - mid[model])
w = {m: np.concatenate(t) for m, t in w.items()}; full = np.concatenate(list(w.values())); rim = {m: t for m, t in w.items() if m != 'lambert2'}; L = []
def tyre(n):
    """A smooth one for far away."""
    a = np.arange(n + 1) * 2 * math.pi / n; prof = [(-.19, .36), (-.2, .56), (-.15, .655), (.15, .655), (.2, .56), (.19, .36)]; r = []
    for (x0, r0), (x1, r1) in zip(prof, prof[1:]):
        for i in range(n):
            A, B_, C, E = [np.array((x, q * math.cos(b), q * math.sin(b))) for x, q, b in ((x0, r0, a[i]), (x1, r1, a[i]), (x1, r1, a[i + 1]), (x0, r0, a[i + 1]))]; r += [(A, B_, C), (A, C, E)]
    r = np.array(r); k = np.cross(r[:, 1] - r[:, 0], r[:, 2] - r[:, 0]); m = r.mean(1) * [1, 1, 1]; m[:, 0] *= .8; bad = (k * m).sum(1) < 0; r[bad] = r[bad][:, ::-1]; return r
for rubber, metal in ((2600, 900), (0, 260), (0, 0)):
    q = {m: fewer(t, int(metal * len(t) / sum(map(len, rim.values())))) for m, t in rim.items()} if metal else {}
    if rubber: q['lambert2'] = fewer(w['lambert2'], rubber)
    if not metal: d = np.arange(13) * math.pi / 6; q['disc'] = np.array([[(.1, 0, 0), (.1, .37 * math.cos(d[i]), .37 * math.sin(d[i])), (.1, .37 * math.cos(d[i + 1]), .37 * math.sin(d[i + 1]))] for i in range(12)]); q['disc'] = q['disc'] if normal(q['disc'])[0, 0] > 0 else q['disc'][:, ::-1]
    else: k = np.concatenate(list(q.values())); q = {m: seen(t, k, 30) for m, t in q.items()}
    q = [(RUBBER if m == 'lambert2' else GREY, t) for m, t in q.items()] + ([] if rubber else [(RUBBER, tyre(20 if metal else 12))]); L.append(shade(q, 32, False)); print('wheel', sum(len(t) for _, t in q))
G.write(assets + '/Planes/Hangar/fuel_wheel.bytes', L)
