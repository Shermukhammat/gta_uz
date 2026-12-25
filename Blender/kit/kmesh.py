"""Light mesh builder for the city kit. Works directly in Unity space: metres, X right, Y up, Z forward, clockwise faces.
All walls are written in a Frame: x = right as seen from outside, y = up, z = out of the wall."""
import math, struct
import numpy as np

V = lambda *a: np.array(a, dtype=float)


class Frame:
    """Local axes of a wall. at(x, y, z) gives the world point."""
    def __init__(s, o, r, u, n):
        s.o, s.r, s.u, s.n = V(*o), V(*r), V(*u), V(*n)

    def at(s, x, y, z=0.0): return s.o + s.r * x + s.u * y + s.n * z
    def moved(s, x=0, y=0, z=0): return Frame(s.at(x, y, z), s.r, s.u, s.n)

    def turned(s, deg):
        """Turn around the up axis: +90 looks to the wall's right side (r becomes the new normal)."""
        a = math.radians(deg); c, k = math.cos(a), math.sin(a)
        n = s.n * c + s.r * k; r = s.r * c - s.n * k
        return Frame(s.o, r, s.u, n)

    def lying(s):
        """Frame of a horizontal face above the wall: normal = up, y goes into the building."""
        return Frame(s.o, s.r, -s.n, s.u)


def front(w, d, x=0, y=0, z=0): return Frame((x + w / 2, y, z + d / 2), (-1, 0, 0), (0, 1, 0), (0, 0, 1))
def back(w, d, x=0, y=0, z=0): return Frame((x - w / 2, y, z - d / 2), (1, 0, 0), (0, 1, 0), (0, 0, -1))
def right(w, d, x=0, y=0, z=0): return Frame((x + w / 2, y, z - d / 2), (0, 0, 1), (0, 1, 0), (1, 0, 0))
def left(w, d, x=0, y=0, z=0): return Frame((x - w / 2, y, z + d / 2), (0, 0, -1), (0, 1, 0), (-1, 0, 0))
def ground(x=0, y=0, z=0): return Frame((x, y, z), (-1, 0, 0), (0, 1, 0), (0, 0, 1))   # wall-like frame in the middle, facing +Z


class Region:
    """A rectangle in an atlas. Pixels from the top left, sizes in metres."""
    def __init__(s, name, atlas, size, px, py, pw, ph, wm, hm):
        s.name, s.atlas, s.size, s.px, s.py, s.pw, s.ph, s.wm, s.hm = name, atlas, size, px, py, pw, ph, wm, hm; s.hsize = None

    def uv(s, x0=0.0, y0=0.0, x1=1.0, y1=1.0, inset=0.5):
        """Corner uvs for fractions of the region, y up."""
        S = s.size; SH = s.hsize or S
        l, r = s.px + inset, s.px + s.pw - inset
        t, b = s.py + inset, s.py + s.ph - inset
        u = lambda f: (l + (r - l) * f) / S
        v = lambda f: 1.0 - (b + (t - b) * f) / SH
        return u(x0), v(y0), u(x1), v(y1)

    def uvm(s, x0, y0, x1, y1):
        """Same in metres."""
        return s.uv(x0 / s.wm, y0 / s.hm, x1 / s.wm, y1 / s.hm)


class Mesh:
    def __init__(s):
        s.p, s.n, s.t, s.c, s.f = [], [], [], [], {}
        s.tint = (1.0, 1.0, 1.0); s.ao = 1.0; s.mat = 'homes'

    # ---- basics ---------------------------------------------------------------------------
    def tri_count(s): return sum(len(v) // 3 for v in s.f.values())

    def add(s, pts, uvs, tris, nrms, mat=None, tint=None, ao=None):
        b = len(s.p); tint = tint or s.tint; ao = s.ao if ao is None else ao
        for i, p in enumerate(pts):
            s.p.append(tuple(float(q) for q in p)); s.n.append(tuple(float(q) for q in nrms[i])); s.t.append((float(uvs[i][0]), float(uvs[i][1])))
            s.c.append((*tint, ao if np.isscalar(ao) else ao[i]))
        s.f.setdefault(mat or s.mat, []).extend(b + i for t in tris for i in t)
        return b

    def quad(s, a, b, c, d, reg=None, uv=None, nrm=None, **k):
        """a bottom left, b bottom right, c top right, d top left, seen from outside."""
        a, b, c, d = (np.asarray(q, float) for q in (a, b, c, d))
        if nrm is None:
            nrm = np.cross(d - a, c - a); L = np.linalg.norm(nrm)
            if L < 1e-9: nrm = np.cross(c - a, b - a); L = np.linalg.norm(nrm)
            nrm = nrm / max(L, 1e-9)
        if uv is None: uv = reg.uv()
        if len(uv) == 4 and np.isscalar(uv[0]): u0, v0, u1, v1 = uv; uv = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        nn = [nrm] * 4 if np.ndim(nrm) == 1 else nrm
        s.add([a, b, c, d], uv, [(0, 3, 2), (0, 2, 1)], nn, reg.atlas if reg is not None and 'mat' not in k else k.pop('mat', None), **{q: k[q] for q in k if q != 'mat'})

    def wall(s, fr, x0, y0, x1, y1, reg, z=0.0, uv=None, flip=False, **k):
        """Rectangle on the wall plane. uv: fractions of the region."""
        q = reg.uv(*(uv or (0, 0, 1, 1)))
        if flip: q = (q[2], q[1], q[0], q[3])
        s.quad(fr.at(x0, y0, z), fr.at(x1, y0, z), fr.at(x1, y1, z), fr.at(x0, y1, z), reg, uv=q, **k)

    def tiled(s, fr, x0, y0, x1, y1, reg, z=0.0, ox=0.0, oy=0.0, nx=None, ny=None, **k):
        """Fill a rectangle with whole repeats of a region (stretched a little to fit)."""
        w, h = x1 - x0, y1 - y0
        nx = nx or max(1, round(w / reg.wm)); ny = ny or max(1, round(h / reg.hm))
        for j in range(ny):
            for i in range(nx):
                s.wall(fr, x0 + w * i / nx, y0 + h * j / ny, x0 + w * (i + 1) / nx, y0 + h * (j + 1) / ny, reg, z, **k)

    def crop(s, fr, x0, y0, x1, y1, reg, z=0.0, ox=0.0, oy=0.0, **k):
        """Fill a rectangle at true texture scale, cutting repeats at the edges."""
        y = y0
        while y < y1 - 1e-4:
            hy = min(reg.hm - ((y - y0 + oy) % reg.hm), y1 - y); vy = ((y - y0 + oy) % reg.hm)
            x = x0
            while x < x1 - 1e-4:
                wx = min(reg.wm - ((x - x0 + ox) % reg.wm), x1 - x); vx = ((x - x0 + ox) % reg.wm)
                s.quad(fr.at(x, y, z), fr.at(x + wx, y, z), fr.at(x + wx, y + hy, z), fr.at(x, y + hy, z), reg, uv=reg.uvm(vx, vy, vx + wx, vy + hy), **k)
                x += wx
            y += hy

    def box(s, fr, x0, y0, z0, x1, y1, z1, reg, faces='flrtbd', top=None, side=None, under=None, uvf=None, scale=True, **k):
        """Box in frame axes. faces: f front, b back, l left, r right, t top, d under. scale: keep texture scale in metres."""
        P = fr.at; w, h, d = x1 - x0, y1 - y0, z1 - z0
        def uv(rg, a, b):
            if not scale: return rg.uv()
            return rg.uvm(0, 0, min(a, rg.wm), min(b, rg.hm))
        top = top or reg; side = side or reg; under = under or reg
        if 'f' in faces: s.quad(P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1), reg, uv=uvf or uv(reg, w, h), **k)
        if 'b' in faces: s.quad(P(x1, y0, z0), P(x0, y0, z0), P(x0, y1, z0), P(x1, y1, z0), reg, uv=uv(reg, w, h), **k)
        if 'l' in faces: s.quad(P(x0, y0, z0), P(x0, y0, z1), P(x0, y1, z1), P(x0, y1, z0), side, uv=uv(side, d, h), **k)
        if 'r' in faces: s.quad(P(x1, y0, z1), P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), side, uv=uv(side, d, h), **k)
        if 't' in faces: s.quad(P(x0, y1, z1), P(x1, y1, z1), P(x1, y1, z0), P(x0, y1, z0), top, uv=uv(top, w, d), **k)
        if 'd' in faces: s.quad(P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1), under, uv=uv(under, w, d), **k)

    def lathe(s, c, prof, seg, reg, a0=0.0, a1=360.0, smooth=True, urep=1, vfit=True, uv=None, mat=None, scallop=None, **k):
        """Turn a profile [(radius, y), ...] (from bottom to top) around the vertical axis at c. u runs around, v along the profile."""
        c = np.asarray(c, float); prof = [(max(r, 0.0), y) for r, y in prof]
        L = [0.0]
        for i in range(1, len(prof)): L.append(L[-1] + math.hypot(prof[i][0] - prof[i - 1][0], prof[i][1] - prof[i - 1][1]))
        tot = max(L[-1], 1e-6); q = uv or (0, 0, 1, 1)
        def P(i, a):
            r, y = prof[i]
            if scallop: r = r * scallop(a, i / (len(prof) - 1))
            return V(c[0] + math.sin(a) * r, c[1] + y, c[2] + math.cos(a) * r)
        A = [math.radians(a0 + (a1 - a0) * j / seg) for j in range(seg + 1)]
        sl = []                                       # slope normal of each profile piece (radial, up)
        for i in range(len(prof) - 1):
            dr, dy = prof[i + 1][0] - prof[i][0], prof[i + 1][1] - prof[i][1]; m = math.hypot(dr, dy) or 1
            sl.append((dy / m, -dr / m))
        def N(i, a, seg_i):
            if smooth:
                e = [sl[q_] for q_ in (i - 1, i) if 0 <= q_ < len(sl)]
                e = [w for w in e if w[0] * sl[seg_i][0] + w[1] * sl[seg_i][1] > 0.5] or [sl[seg_i]]
                nr, ny = sum(w[0] for w in e), sum(w[1] for w in e)
            else: nr, ny = sl[seg_i]
            m = math.hypot(nr, ny) or 1
            return V(math.sin(a) * nr / m, ny / m, math.cos(a) * nr / m)
        for i in range(len(prof) - 1):
            for j in range(seg):
                # seen from outside: right side = smaller angle? viewer at +Z looks to -Z, right = -X = smaller sin
                a, b = A[j + 1], A[j]
                fu = lambda jj: ((jj * urep / seg) % 1.0)
                uL, uR = 1 - (j + 1) * urep / seg, 1 - j * urep / seg
                base = math.floor(uL + 1e-6); uL -= base; uR -= base
                if uR > 1 + 1e-6: uR = 1.0
                v0, v1 = L[i] / tot, L[i + 1] / tot
                x0, y0, x1, y1 = q[0] + (q[2] - q[0]) * uL, q[1] + (q[3] - q[1]) * v0, q[0] + (q[2] - q[0]) * uR, q[1] + (q[3] - q[1]) * v1
                R = reg.uv(x0, y0, x1, y1)
                p = [P(i, a), P(i, b), P(i + 1, b), P(i + 1, a)]
                n = [N(i, a, i), N(i, b, i), N(i + 1, b, i), N(i + 1, a, i)] if smooth else None
                if not smooth:
                    am = (a + b) / 2; n = [V(math.sin(am) * sl[i][0], sl[i][1], math.cos(am) * sl[i][0])] * 4
                tr = []
                if prof[i + 1][0] > 1e-6 or prof[i][0] > 1e-6:
                    if prof[i + 1][0] <= 1e-6: tr = [(0, 3, 1)]; 
                    elif prof[i][0] <= 1e-6: tr = [(0, 3, 2)]
                    else: tr = [(0, 3, 2), (0, 2, 1)]
                s.add(p, [(R[0], R[1]), (R[2], R[1]), (R[2], R[3]), (R[0], R[3])], tr, n, mat or reg.atlas, **k)

    def disc(s, c, r, seg, reg, up=1, uv=None, a0=0, a1=360, **k):
        """Flat round cap."""
        c = np.asarray(c, float); q = uv or (0, 0, 1, 1); R = reg.uv(*q)
        um, vm, ur, vr = (R[0] + R[2]) / 2, (R[1] + R[3]) / 2, (R[2] - R[0]) / 2, (R[3] - R[1]) / 2
        pts, uvs = [c], [(um, vm)]
        for j in range(seg + 1):
            a = math.radians(a0 + (a1 - a0) * j / seg)
            pts.append(c + V(math.sin(a) * r, 0, math.cos(a) * r)); uvs.append((um + math.sin(a) * ur, vm + math.cos(a) * vr))
        tr = [(0, j + 1, j + 2) if up > 0 else (0, j + 2, j + 1) for j in range(seg)]
        s.add(pts, uvs, tr, [V(0, up, 0)] * len(pts), k.pop('mat', reg.atlas), **k)

    def tube(s, path, r, seg, reg, caps=False, uv=None, smooth=True, **k):
        """Round bar along points. r may be a list."""
        path = [np.asarray(p, float) for p in path]; rr = r if hasattr(r, '__len__') else [r] * len(path)
        q = uv or (0, 0, 1, 1); rings = []; ns = []
        prev = None
        for i, p in enumerate(path):
            d = path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]; d = d / (np.linalg.norm(d) or 1)
            if prev is None:
                ref = V(0, 0, 1) if abs(d[2]) < 0.9 else V(0, 1, 0)
                x = np.cross(ref, d)
            else: x = prev - d * np.dot(prev, d)
            x = x / (np.linalg.norm(x) or 1); y = np.cross(d, x); prev = x
            rings.append([p + (x * math.cos(t) + y * math.sin(t)) * rr[i] for t in np.linspace(0, 2 * math.pi, seg + 1)])
            ns.append([x * math.cos(t) + y * math.sin(t) for t in np.linspace(0, 2 * math.pi, seg + 1)])
        L = [0.0]
        for i in range(1, len(path)): L.append(L[-1] + np.linalg.norm(path[i] - path[i - 1]))
        for i in range(len(path) - 1):
            for j in range(seg):
                R = reg.uv(q[0] + (q[2] - q[0]) * j / seg, q[1] + (q[3] - q[1]) * L[i] / L[-1], q[0] + (q[2] - q[0]) * (j + 1) / seg, q[1] + (q[3] - q[1]) * L[i + 1] / L[-1])
                P = [rings[i][j], rings[i][j + 1], rings[i + 1][j + 1], rings[i + 1][j]]
                N = [ns[i][j], ns[i][j + 1], ns[i + 1][j + 1], ns[i + 1][j]]
                if not smooth: m = (N[0] + N[1]) / 2; N = [m / np.linalg.norm(m)] * 4
                s.add(P, [(R[0], R[1]), (R[2], R[1]), (R[2], R[3]), (R[0], R[3])], [(0, 1, 2), (0, 2, 3)], N, k.get('mat', reg.atlas), k.get('tint'), k.get('ao'))
        s._fix(len(path) > 1)
        if caps:
            for i, sg in ((0, -1), (len(path) - 1, 1)):
                d = path[1] - path[0] if i == 0 else path[-1] - path[-2]; d = d / np.linalg.norm(d) * sg
                R = reg.uv(q[0], q[1], q[2], q[3]); cu, cv = (R[0] + R[2]) / 2, (R[1] + R[3]) / 2
                pts = [path[i]] + rings[i]; tr = [(0, j + 2, j + 1) if sg < 0 else (0, j + 1, j + 2) for j in range(seg)]
                b = np.cross(np.asarray(pts[tr[0][1]]) - pts[0], np.asarray(pts[tr[0][2]]) - pts[0])
                if np.dot(b, d) < 0: tr = [(x, z, y) for x, y, z in tr]
                s.add(pts, [(cu, cv)] * len(pts), tr, [d] * len(pts), k.get('mat', reg.atlas), k.get('tint'), k.get('ao'))

    def _fix(s, _):
        """Tube faces: make the winding agree with the normals."""
        for m, idx in s.f.items():
            pass

    def orient(s):
        """Flip every triangle whose winding disagrees with its vertex normals."""
        P = np.array(s.p); N = np.array(s.n)
        for m in s.f:
            t = np.array(s.f[m], int).reshape(-1, 3)
            if not len(t): continue
            fn = np.cross(P[t[:, 1]] - P[t[:, 0]], P[t[:, 2]] - P[t[:, 0]]); vn = N[t].sum(1)
            bad = (fn * vn).sum(1) < 0
            t[bad] = t[bad][:, [0, 2, 1]]
            area = np.linalg.norm(fn, axis=1) > 1e-9
            s.f[m] = t[area].reshape(-1).tolist()
        return s

    # ---- whole mesh ------------------------------------------------------------------------
    def merge(s, o, M=None):
        """Append another mesh, optionally moved by a 4x4 matrix."""
        b = len(s.p); P = np.array(o.p).reshape(-1, 3); N = np.array(o.n).reshape(-1, 3)
        if M is not None:
            M = np.asarray(M, float); P = P @ M[:3, :3].T + M[:3, 3]; N = N @ np.linalg.inv(M[:3, :3]); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        s.p += [tuple(q) for q in P]; s.n += [tuple(q) for q in N]; s.t += o.t; s.c += o.c
        for m, idx in o.f.items(): s.f.setdefault(m, []).extend(b + i for i in idx)

    def shift(s, dx, dy, dz): s.p = [(x + dx, y + dy, z + dz) for x, y, z in s.p]

    def bounds(s):
        P = np.array(s.p); return P.min(0), P.max(0)

    def welded(s):
        """Share equal vertices."""
        key = {}; remap = []; o = Mesh()
        for i in range(len(s.p)):
            k = (tuple(round(q, 4) for q in s.p[i]), tuple(round(q, 2) for q in s.n[i]), tuple(round(q, 5) for q in s.t[i]), tuple(round(q, 2) for q in s.c[i]))
            j = key.get(k)
            if j is None: j = key[k] = len(o.p); o.p.append(s.p[i]); o.n.append(s.n[i]); o.t.append(s.t[i]); o.c.append(s.c[i])
            remap.append(j)
        for m, idx in s.f.items():
            t = np.array([remap[i] for i in idx], int).reshape(-1, 3)
            if len(t): t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
            if len(t): o.f[m] = t.reshape(-1).tolist()
        return o


def T(x=0, y=0, z=0, yaw=0, scale=1.0, pitch=0, roll=0):
    """Move matrix: scale, then turn (Unity angles, degrees), then shift."""
    cy, sy = math.cos(math.radians(yaw)), math.sin(math.radians(yaw)); cp, sp = math.cos(math.radians(pitch)), math.sin(math.radians(pitch)); cr, sr = math.cos(math.radians(roll)), math.sin(math.radians(roll))
    Y = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]); X = np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]]); Z = np.array([[cr, -sr, 0], [sr, cr, 0], [0, 0, 1]])
    S = np.diag(scale if hasattr(scale, '__len__') else (scale,) * 3)
    M = np.eye(4); M[:3, :3] = Y @ X @ Z @ S; M[:3, 3] = (x, y, z); return M


def write(path, lods):
    """Binary mesh file read by KitMeshFile.cs."""
    with open(path, 'wb') as f:
        f.write(b'KMSH'); f.write(struct.pack('<ii', 1, len(lods)))
        for m in lods:
            n = len(m.p); mats = [k for k in m.f if len(m.f[k])]
            f.write(struct.pack('<ii', n, len(mats)))
            f.write(np.array(m.p, '<f4').reshape(-1, 3).tobytes())
            nn = np.array(m.n, float).reshape(-1, 3); nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9)
            f.write(np.hstack([np.round(nn * 127), np.zeros((n, 1))]).astype('i1').tobytes())
            f.write(np.array(m.t, '<f4').reshape(-1, 2).tobytes())
            f.write(np.clip(np.round(np.array(m.c, float).reshape(-1, 4) * 255), 0, 255).astype('u1').tobytes())
            for k in mats:
                b = k.encode(); f.write(struct.pack('<i', len(b))); f.write(b)
                f.write(struct.pack('<i', len(m.f[k]))); f.write(np.array(m.f[k], '<u4').tobytes())
