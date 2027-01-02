"""Simple solids with corner colours and soft shadows, for what is made in code (truck.py, cockpit.py). Triangles are arrays (n, 3, 3) in Unity space,
clockwise seen from outside; shade() makes a KMSH level of [(colour, triangles)] for the material UZ/KitBuilding. Needs bpy and numpy."""
import os, math, numpy as np
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def mesh(tris, name='m'):
    v, i = np.unique(np.round(tris.reshape(-1, 3), 5), axis=0, return_inverse=True); f = i.reshape(-1, 3); f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])]; m = bpy.data.meshes.new(name); m.from_pydata(v.tolist(), [], f.tolist()); m.update(); return m
def out(m): m.calc_loop_triangles(); v = np.array([x.co for x in m.vertices]); return v[np.array([t.vertices for t in m.loop_triangles])] if len(m.loop_triangles) else np.zeros((0, 3, 3))
def fewer(tris, want):
    if len(tris) <= want or want < 4: return tris
    o = bpy.data.objects.new('o', mesh(tris)); bpy.context.scene.collection.objects.link(o); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = want / len(tris); e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); r = out(e.to_mesh()); e.to_mesh_clear(); bpy.data.objects.remove(o); return r
def ball(k): i = np.arange(k) + .5; y = 1 - 2 * i / k; a = i * 2.39996; r = np.sqrt(1 - y * y); return np.stack([r * np.cos(a), y, r * np.sin(a)], 1)
def tree(tris): return BVHTree.FromPolygons(tris.reshape(-1, 3).tolist(), np.arange(len(tris) * 3).reshape(-1, 3).tolist())
def normal(t): q = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]); return q / np.maximum(np.linalg.norm(q, axis=1, keepdims=True), 1e-12)     # clockwise seen from outside, in a left-handed space
def shade(groups, ways=40, ground=True, reach=1.6):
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
            h = T.ray_cast(Vector(at), Vector(d), reach)
            f = 1. if h[0] is None else min(1., h[3] / reach) ** 1.5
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
