"""Models facade modules in 3D, laid out like the atlas, and renders them straight from the front with Cycles.
One render per channel: colour, sky light (AO), normal, masks, height. Runs in Blender 5.2 or the bpy module.
Module space: metres, x right, y up, z out of the wall. Everything is collected per material in numpy and becomes one mesh per material."""
import math, os, sys, random, json
import numpy as np


class Mat:
    """tex: folder in the texture library; size: metres covered by the image; tint: colour factor; paint: 0..1 paint mask;
    smooth 0..1 (over 0.75 = glass); bump: normal map strength; gain / flat: brightness and contrast of the texture."""
    def __init__(s, tex=None, size=2.0, tint=(1, 1, 1), paint=0.0, smooth=0.25, bump=0.6, flat=0.0, mean=None, glass=False, sat=1.0, rot=0):
        s.tex, s.size, s.tint, s.paint, s.smooth, s.bump, s.flat, s.mean, s.glass, s.sat, s.rot = tex, size, tint, paint, smooth, bump, flat, mean, glass, sat, rot


class Sheet:
    def __init__(s, mats):
        s.mats = mats; s.g = {}; s.drips = {}; s.cur = None; s.rnd = random.Random(1)

    # ---- placing ---------------------------------------------------------------------------
    def begin(s, reg, seed=0):
        """Start drawing into an atlas region."""
        s.reg = reg; s.k = reg.pw / reg.wm / 100.0; s.x0 = reg.px / 100.0; s.y0 = -(reg.py + reg.ph) / 100.0
        s.rnd = random.Random(seed * 7919 + 13); s.uvo = (s.rnd.random() * 8, s.rnd.random() * 8); s.cur = reg.name; s.dx = s.dy = s.dz = 0.0
        s.drips.setdefault(reg.name, []); s.kx = 1.0; s.col = (1, 1, 1); s.fix = None
        s.clipx = (0.0, reg.wm); s.clipy = (0.0, reg.hm)

    def drip(s, x0, x1, y, length=0.8, strength=0.5): s.drips[s.cur].append([x0 + s.dx, x1 + s.dx, y + s.dy, length, strength])

    def faces(s, mat, quads, uvs, col=None, nrm=None):
        """quads: (n, 4, 3) in module space, uvs: (n, 4, 2) in metres."""
        q = np.asarray(quads, float).reshape(-1, 4, 3); u = np.asarray(uvs, float).reshape(-1, 4, 2)
        P = np.empty_like(q); P[..., 0] = s.x0 + (q[..., 0] + s.dx) * s.k; P[..., 1] = s.y0 + (q[..., 1] + s.dy) * s.k; P[..., 2] = (q[..., 2] + s.dz) * s.k
        c = np.ones((len(q), 4, 3)) * np.asarray(col if col is not None else s.col, float).reshape((-1, 1, 3) if np.ndim(col) == 2 else (1, 1, 3)) if np.ndim(col) < 3 else np.asarray(col, float)
        d = s.g.setdefault(mat, dict(p=[], u=[], c=[], sm=[]))
        d['p'].append(P); d['u'].append(u + np.array(s.uvo if s.fix is None else s.fix if mat.startswith(('pat', 'paw', 'pnl', 'pnw', 'fit')) else s.uvo)); d['c'].append(np.broadcast_to(c, (len(q), 4, 3)).copy()); d['sm'].append(np.zeros(len(q), bool))

    # ---- shapes ----------------------------------------------------------------------------
    def rect(s, mat, x0, y0, x1, y1, z=0.0, **k):
        s.faces(mat, [[(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)]], [[(x0, y0), (x1, y0), (x1, y1), (x0, y1)]], **k)

    def box(s, mat, x0, y0, z0, x1, y1, z1, **k):
        q, u = [], []
        q.append([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]); u.append([(x0, y0), (x1, y0), (x1, y1), (x0, y1)])
        q.append([(x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0)]); u.append([(z0, y0), (z1, y0), (z1, y1), (z0, y1)])
        q.append([(x1, y0, z1), (x1, y0, z0), (x1, y1, z0), (x1, y1, z1)]); u.append([(z1, y0), (z0, y0), (z0, y1), (z1, y1)])
        q.append([(x0, y1, z1), (x1, y1, z1), (x1, y1, z0), (x0, y1, z0)]); u.append([(x0, z1), (x1, z1), (x1, z0), (x0, z0)])
        q.append([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)]); u.append([(x0, z0), (x1, z0), (x1, z1), (x0, z1)])
        s.faces(mat, q, u, **k)

    def poly(s, mat, pts, z0, z1, **k):
        """Extruded convex-ish outline (fan); pts counter-clockwise."""
        n = len(pts); cx, cy = sum(p[0] for p in pts) / n, sum(p[1] for p in pts) / n; q, u = [], []
        for i in range(n):
            a, b = pts[i], pts[(i + 1) % n]
            q.append([(cx, cy, z1), (a[0], a[1], z1), (b[0], b[1], z1), (cx, cy, z1)]); u.append([(cx, cy), a, b, (cx, cy)])
            q.append([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)]); u.append([(a[0], z0), (b[0], z0), (b[0], z1), (a[0], z1)])
        s.faces(mat, q, u, **k)

    def disc(s, mat, x, y, r, z, seg=24, **k):
        a = np.linspace(0, 2 * math.pi, seg + 1); q, u = [], []
        for i in range(seg):
            p, w = (x + math.cos(a[i]) * r, y + math.sin(a[i]) * r), (x + math.cos(a[i + 1]) * r, y + math.sin(a[i + 1]) * r)
            q.append([(x, y, z), (*p, z), (*w, z), (x, y, z)]); u.append([(x, y), p, w, (x, y)])
        s.faces(mat, q, u, **k)

    def bar(s, mat, p0, p1, r, seg=8, **k):
        """Round bar between two points."""
        a, b = np.array(p0, float), np.array(p1, float); d = b - a; L = np.linalg.norm(d); d /= max(L, 1e-9)
        ref = np.array([0, 0, 1.0]) if abs(d[2]) < .9 else np.array([1.0, 0, 0]); x = np.cross(ref, d); x /= np.linalg.norm(x); y = np.cross(d, x)
        t = np.linspace(0, 2 * math.pi, seg + 1); ring = [x * math.cos(v) * r + y * math.sin(v) * r for v in t]; q, u = [], []
        for i in range(seg):
            q.append([a + ring[i], a + ring[i + 1], b + ring[i + 1], b + ring[i]]); u.append([(r * t[i], 0), (r * t[i + 1], 0), (r * t[i + 1], L), (r * t[i], L)])
        s.faces(mat, q, u, **k)

    def path(s, mat, pts, r, seg=8, **k):
        for a, b in zip(pts[:-1], pts[1:]): s.bar(mat, a, b, r, seg, **k)

    def sheetgrid(s, mat, X, Y, Z, col=None, uv=None):
        """Surface over a grid of points, arrays (ny, nx)."""
        X, Y, Z = np.broadcast_arrays(np.asarray(X, float), np.asarray(Y, float), np.asarray(Z, float)); P = np.stack([X, Y, Z], -1)
        q = np.stack([P[:-1, :-1], P[:-1, 1:], P[1:, 1:], P[1:, :-1]], 2).reshape(-1, 4, 3)
        U = np.stack([X, Y], -1) if uv is None else uv; u = np.stack([U[:-1, :-1], U[:-1, 1:], U[1:, 1:], U[1:, :-1]], 2).reshape(-1, 4, 2)
        c = None
        if col is not None:
            C = np.broadcast_to(np.asarray(col, float), (*X.shape, 3)); c = np.stack([C[:-1, :-1], C[:-1, 1:], C[1:, 1:], C[1:, :-1]], 2).reshape(-1, 4, 3)
        s.faces(mat, q, u, col=c)

    def wall(s, mat, x0, y0, x1, y1, holes=(), z=0.0, deep=0.3, reveal=None, **k):
        """Wall front with rectangular holes and their inner sides."""
        xs = sorted({x0, x1, *[min(max(h[0], x0), x1) for h in holes], *[min(max(h[2], x0), x1) for h in holes]}); ys = sorted({y0, y1, *[min(max(h[1], y0), y1) for h in holes], *[min(max(h[3], y0), y1) for h in holes]})
        for i in range(len(xs) - 1):
            for j in range(len(ys) - 1):
                cx, cy = (xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2
                if not any(h[0] < cx < h[2] and h[1] < cy < h[3] for h in holes): s.rect(mat, xs[i], ys[j], xs[i + 1], ys[j + 1], z, **k)
        rv = reveal or mat
        for a, b, c, d in [h[:4] for h in holes]:
            dp = deep; zb = z - dp
            q = [[(a, b, zb), (a, b, z), (a, d, z), (a, d, zb)][::-1], [(c, b, z), (c, b, zb), (c, d, zb), (c, d, z)][::-1], [(a, d, z), (c, d, z), (c, d, zb), (a, d, zb)][::-1], [(a, b, zb), (c, b, zb), (c, b, z), (a, b, z)][::-1]]
            u = [[(zb, b), (z, b), (z, d), (zb, d)][::-1], [(z, b), (zb, b), (zb, d), (z, d)][::-1], [(a, z), (c, z), (c, zb), (a, zb)][::-1], [(a, zb), (c, zb), (c, z), (a, z)][::-1]]
            s.faces(rv, q, u, **k)

    def tex_rect(s, mat, x0, y0, x1, y1, u0, v0, u1, v1, z=0.0, **k):
        """Rectangle with its own picture part (fractions of the image). Works for materials with size 1."""
        o = np.array(s.uvo); s.faces(mat, [[(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)]], np.array([[(u0, v0), (u1, v0), (u1, v1), (u0, v1)]]) - o, **k)

    # ---- to Blender ------------------------------------------------------------------------
    def dump(s, path):
        """Everything as one npz, so the scene can be rendered on another machine."""
        out = {}
        for m, d in s.g.items():
            out[m + '|p'] = np.concatenate(d['p']).astype('f4'); out[m + '|u'] = np.concatenate(d['u']).astype('f4'); out[m + '|c'] = np.concatenate(d['c']).astype('f4')
        np.savez_compressed(path, **out)
        json.dump({k: v.__dict__ for k, v in s.mats.items() if k in s.g}, open(path.replace('.npz', '.json'), 'w'))
