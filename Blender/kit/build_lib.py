"""Turns facade modules into house meshes. A module is one picture of a whole bay; LOD0 puts its parts at their real depth
(loggias go in, balconies stick out), LOD1 keeps simple boxes, LOD2 is made later from pictures of LOD0."""
import math, random
import numpy as np
from kmesh import *
from house_lib import BAY, FL, LOG, BAL

sq = lambda c: tuple(math.sqrt(max(0.0, v)) for v in c)                      # vertex colours are stored as square roots
def paint(r, g, b): return sq([(v / 255.0) ** 2.2 for v in (r, g, b)])       # sRGB numbers of a paint
WHITE = (1.0, 1.0, 1.0)


class Kit:
    """Drawing helpers bound to one atlas and one mesh."""
    def __init__(s, atlas, lod=0): s.R, s.m, s.lod = atlas.reg, Mesh(), lod; s.m.mat = atlas.name; s.bw = BAY; s.split = 0       # split: cut boxes longer than so many pictures

    def sub(s, fr, reg, x, y, x0, y0, x1, y1, z=0.0, tint=WHITE, ao=1.0, kx=1.0, flip=False):
        """Part (x0..y1, metres inside the module) of a module that stands at x, y on the wall."""
        r = s.R[reg]; q = r.uvm(x0, y0, x1, y1); a, b = x + x0 * kx, x + x1 * kx
        if flip: q = (q[2], q[1], q[0], q[3]); W = r.wm * kx; a, b = x + W - x1 * kx, x + W - x0 * kx
        s.m.quad(fr.at(a, y + y0, z), fr.at(b, y + y0, z), fr.at(b, y + y1, z), fr.at(a, y + y1, z), r, uv=q, tint=tint, ao=ao)

    def plate(s, pts, reg, part=None, tint=WHITE, ao=1.0):
        """Free quad with a part (metres) of a region."""
        r = s.R[reg]; q = r.uvm(part[0], part[1], min(part[2], r.wm), min(part[3], r.hm)) if part else r.uv(); s.m.quad(*pts, r, uv=q, tint=tint, ao=ao)

    def under(s, x0, z0, x1, z1, y, reg, nx=1, nz=1, tint=WHITE, ao=1.0, part=None):
        """Horizontal face that is seen from below. ao: one value or (at z0, at z1)."""
        r = s.R[reg]; q = r.uv(*part) if part else r.uv(); A = (lambda f: ao) if np.isscalar(ao) else (lambda f: ao[0] + (ao[1] - ao[0]) * f)
        for i in range(nx):
            for j in range(nz): a, b = x0 + (x1 - x0) * i / nx, x0 + (x1 - x0) * (i + 1) / nx; f0, f1 = j / nz, (j + 1) / nz; c, e = z0 + (z1 - z0) * f0, z0 + (z1 - z0) * f1; s.m.quad(V(b, y, c), V(a, y, c), V(a, y, e), V(b, y, e), r, uv=q, tint=tint, ao=(A(f0), A(f0), A(f1), A(f1)))

    def box(s, fr, x0, y0, z0, x1, y1, z1, reg, faces='flrtd', tint=WHITE, ao=1.0, front=None):
        """Box with parts of a plain region at true scale; front = (region, part) for the face to the street."""
        r = s.R[reg]; P = fr.at; w, h, d = x1 - x0, y1 - y0, z1 - z0
        if s.split and not s.lod and not front:                 # long bars are cut so that wood and stone keep their size
            if w > r.wm * s.split * 1.03:
                n = max(2, math.ceil(w / (r.wm * s.split) - .01)); [s.box(fr, x0 + w * i / n, y0, z0, x0 + w * (i + 1) / n, y1, z1, reg, ''.join(f for f in faces if f in 'ftbd' or (f == 'l' and i == 0) or (f == 'r' and i == n - 1)), tint, ao) for i in range(n)]; return
            if d > r.wm * s.split * 1.03:
                n = max(2, math.ceil(d / (r.wm * s.split) - .01)); [s.box(fr, x0, y0, z0 + d * i / n, x1, y1, z0 + d * (i + 1) / n, reg, ''.join(f for f in faces if f in 'lrtd' or (f == 'b' and i == 0) or (f == 'f' and i == n - 1)), tint, ao) for i in range(n)]; return
        c = lambda a, b: r.uvm(0, 0, min(a, r.wm), min(b, r.hm)); k = dict(tint=tint, ao=ao)
        if 'f' in faces:
            q = s.R[front[0]].uvm(*front[1]) if front else c(w, h); s.m.quad(P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1), r, uv=q, **k)
        if 'l' in faces: s.m.quad(P(x0, y0, z0), P(x0, y0, z1), P(x0, y1, z1), P(x0, y1, z0), r, uv=c(d, h), **k)
        if 'r' in faces: s.m.quad(P(x1, y0, z1), P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), r, uv=c(d, h), **k)
        if 't' in faces: s.m.quad(P(x0, y1, z1), P(x1, y1, z1), P(x1, y1, z0), P(x0, y1, z0), r, uv=c(w, d), **k)
        if 'd' in faces: s.m.quad(P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1), r, uv=c(w, d), tint=tint, ao=ao * .6 if np.isscalar(ao) else ao)
        if 'b' in faces: s.m.quad(P(x1, y0, z0), P(x0, y0, z0), P(x0, y1, z0), P(x1, y1, z0), r, uv=c(w, h), **k)

    # ---- bays ------------------------------------------------------------------------------
    def flat(s, fr, x, y, reg, tint, ao=1.0, kx=1.0, h=None):
        r = s.R[reg]; s.sub(fr, reg, x, y, 0, 0, r.wm, h or r.hm, 0, tint, ao, kx)

    def loggia(s, fr, x, y, reg, wall, acc, kx=1.0, plain='plain'):
        L = LOG; x0, x1, y0, y1, p, d = L['x0'], L['x1'], L['y0'], L['y1'], L['par'], L['deep']
        if s.lod: s.sub(fr, reg, x, y, 0, p, BAY, FL, 0, wall, kx=kx); s.sub(fr, reg, x, y, 0, 0, BAY, p, 0, acc, kx=kx); return
        s.sub(fr, reg, x, y, 0, 0, x0, FL, 0, wall, kx=kx); s.sub(fr, reg, x, y, x1, 0, BAY, FL, 0, wall, kx=kx); s.sub(fr, reg, x, y, x0, y1, x1, FL, 0, wall, kx=kx)
        s.sub(fr, reg, x, y, x0, 0, x1, p, 0, acc, kx=kx); s.recess(fr, x + x0 * kx, y + p - .16, x + x1 * kx, y + y1, d, reg, (x0, p, x1, y1), wall, plain)

    def recess(s, fr, a, b, c, e, d, reg, part, wall, plain='plain'):
        """Open box behind the wall plane: back picture, sides, ceiling, dark floor."""
        P = fr.at; t = 1.0
        s.plate((P(a, b, -d), P(c, b, -d), P(c, e, -d), P(a, e, -d)), reg, part, wall if False else WHITE)
        h = min(e - b, 2.9); s.plate((P(a, b, 0), P(a, b, -d), P(a, e, -d), P(a, e, 0)), plain, (0, 0, d, h), wall, (.62, .34, .26, .50)); s.plate((P(c, b, -d), P(c, b, 0), P(c, e, 0), P(c, e, -d)), plain, (0, 0, d, h), wall, (.34, .62, .50, .26))
        w = min(c - a, 2.9); s.plate((P(a, e, -d), P(c, e, -d), P(c, e, 0), P(a, e, 0)), plain, (0, 0, w, d), wall, (.22, .22, .42, .42)); s.plate((P(a, b, 0), P(c, b, 0), P(c, b, -d), P(a, b, -d)), 'dark')

    def balcony(s, fr, x, y, reg, wall, acc, kx=1.0, blank=None, glazed=False, top=False):
        B = BAL; x0, x1, p, o = B['x0'], B['x1'], B['par'], B['out']; P = fr.at; a, c = x + x0 * kx, x + x1 * kx; H = FL if glazed else p; lo = y - .0
        if s.lod == 1:
            s.sub(fr, reg, x, y, 0, 0, BAY, FL, 0, wall, kx=kx)
            if s.fine: s.sub(fr, reg, x, y, x0, 0, x1, H, o, acc, kx=kx); s.sides(fr, reg, a, c, y, o, H, acc)
            return
        s.sub(fr, reg, x, y, x0, 0, x1, p, o, acc, kx=kx)
        if glazed: s.sub(fr, reg, x, y, x0, p, x1, FL, o, WHITE, kx=kx)
        s.sides(fr, reg, a, c, y, o, H, acc)
        s.plate((P(a, y, 0), P(c, y, 0), P(c, y, o), P(a, y, o)), 'conc', (0, 0, 2.9, o), WHITE, (.38, .38, .62, .62))
        if glazed:
            if top: s.plate((P(a, y + H, o), P(c, y + H, o), P(c, y + H, 0), P(a, y + H, 0)), 'metal')
            s.sub(fr, blank, x, y, 0, 0, x0, FL, 0, wall, kx=kx); s.sub(fr, blank, x, y, x1, 0, BAY, FL, 0, wall, kx=kx)
        else:
            s.plate((P(a, y + p - .14, o - .03), P(c, y + p - .14, o - .03), P(c, y + p - .14, 0), P(a, y + p - .14, 0)), 'dark')
            s.sub(fr, reg, x, y, 0, p - .14, BAY, FL, 0, wall, kx=kx); s.sub(fr, blank, x, y, 0, 0, BAY, p - .14, 0, wall, .8, kx=kx)
    fine = True

    def sides(s, fr, reg, a, c, y, o, H, acc):
        P = fr.at; x0 = BAL['x0']; u = (x0, 0, x0 + o, H)
        s.plate((P(a, y, 0), P(a, y, o), P(a, y + H, o), P(a, y + H, 0)), reg, u, acc, (.7, 1, 1, .75)); s.plate((P(c, y, o), P(c, y, 0), P(c, y + H, 0), P(c, y + H, o)), reg, u, acc, (1, .7, .75, 1))

    def ac(s, fr, x, y, w=.8, h=.55, d=.32, reg='ac'):
        """Real box over a painted unit."""
        if s.lod: return
        s.box(fr, x, y, 0, x + w, y + h, d, 'metal', 'flrtd', (.98, .98, .96), 1.0); 
        r = s.R[reg]; f = s.m.f[r.atlas]; b = len(s.m.p) - 20; q = r.uvm(.02, .02, .90, .60)
        for i, uv in enumerate(((q[0], q[1]), (q[2], q[1]), (q[2], q[3]), (q[0], q[3]))): s.m.t[b + i] = uv

    def dish(s, fr, x, y, r=.4, z=.35, turn=.35):
        if s.lod: return
        R = s.R['dish'].uvm(.09, .09, .81, .81); cu, cv, ru, rv = (R[0] + R[2]) / 2, (R[1] + R[3]) / 2, (R[2] - R[0]) / 2, (R[3] - R[1]) / 2; n = 8
        pts = [fr.at(x, y, z - .12)] + [fr.at(x + math.cos(2 * math.pi * i / n) * r, y + math.sin(2 * math.pi * i / n) * r, z + math.cos(2 * math.pi * i / n) * r * turn) for i in range(n)]
        uv = [(cu, cv)] + [(cu + math.cos(2 * math.pi * i / n) * ru, cv + math.sin(2 * math.pi * i / n) * rv) for i in range(n)]
        nn = fr.n * .9 + fr.u * .3 - fr.r * turn; nn = nn / np.linalg.norm(nn)
        s.m.add(pts, uv, [(0, 1 + (i + 1) % n, 1 + i) for i in range(n)], [nn] * (n + 1), s.R['dish'].atlas); s.m.add(pts, uv, [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)], [-nn] * (n + 1), s.R['dish'].atlas, ao=.7)

    def pipe(s, fr, x0, y0, x1, y1, r=.05, z=.10, reg='gaspipe', tint=WHITE):
        """Square-ish pipe on the wall (3 faces)."""
        if s.lod: return
        if abs(x1 - x0) > abs(y1 - y0): s.box(fr, min(x0, x1), y0 - r, z - r, max(x0, x1), y0 + r, z + r, reg, 'ftd', tint)
        else: s.box(fr, x0 - r, min(y0, y1), z - r, x0 + r, max(y0, y1), z + r, reg, 'flr', tint)

    # ---- roofs, plinths --------------------------------------------------------------------
    def band(s, fr, w, y, reg, h=None, z=0.0, tint=WHITE, ao=1.0, x=0.0):
        """Strip along the whole wall from a long region, true scale."""
        r = s.R[reg]; n = max(1, round(w / r.wm)) if w > r.wm * .75 else 1; k = w / n
        for i in range(n): f = 1.0 if w > r.wm * .75 else w / r.wm; q = r.uv(0, 0, f, 1); s.m.quad(fr.at(x + i * k, y, z), fr.at(x + (i + 1) * k, y, z), fr.at(x + (i + 1) * k, y + (h or r.hm), z), fr.at(x + i * k, y + (h or r.hm), z), r, uv=q, tint=tint, ao=ao)

    def floor(s, w, d, y, reg='roof', x=0.0, z=0.0, tint=WHITE, ao=1.0, cell=None):
        """Horizontal face made of whole repeats."""
        r = s.R[reg]; nx, nz = (max(1, round(v / (cell or r.wm))) for v in (w, d)) if not s.lod else (max(1, round(w / 14)), 1)
        if s.lod: pass
        for i in range(nx):
            for j in range(nz):
                a, b = x + w / 2 - w * i / nx, x + w / 2 - w * (i + 1) / nx; c, e = z + d / 2 - d * j / nz, z + d / 2 - d * (j + 1) / nz
                s.m.quad((a, y, c), (b, y, c), (b, y, e), (a, y, e), r, uv=r.uv(), tint=tint, ao=ao)

    def flat_roof(s, w, d, y, par='pa3', h=.75, tint=WHITE, x=0.0, z=0.0, edge=.25, out=.06):
        """Parapet all around and roofing felt inside."""
        for fr, L in ((front(w + 2 * out, d + 2 * out, x, y, z), w + 2 * out), (back(w + 2 * out, d + 2 * out, x, y, z), w + 2 * out), (right(w + 2 * out, d + 2 * out, x, y, z), d + 2 * out), (left(w + 2 * out, d + 2 * out, x, y, z), d + 2 * out)):
            s.band(fr, L, 0, par, h, tint=tint)
            if not s.lod:
                s.plate((fr.at(0, h, 0), fr.at(L, h, 0), fr.at(L - edge, h, -edge), fr.at(edge, h, -edge)), 'metal'); s.plate((fr.at(L - edge, h - .85, -edge), fr.at(edge, h - .85, -edge), fr.at(edge, h, -edge), fr.at(L - edge, h, -edge)), 'plain', (0, 0, 2.9, .85), WHITE, .7)          # deeper than the roof: no light gap in the shadow
        s.floor(w + (2 * out - .04 if not s.lod else 0), d + (2 * out - .04 if not s.lod else 0), y + (h - .55 if not s.lod else h - .02), x=x, z=z)

    def hip(s, w, d, y, h, reg, x=0.0, z=0.0, e=.5, under='plain', ridge=None, tint=WHITE, cell=3.0, thick=.12):
        """Hipped roof with an eave, tiles running down the slope."""
        W, D = w + 2 * e, d + 2 * e; rl = max(.4, W - D) if ridge is None else ridge; r = s.R[reg]; P = lambda px, py, pz: V(x + px, y + py, z + pz)
        sl = math.hypot(D / 2, h); nu = max(1, round(W / cell)) if not s.lod else max(1, round(W / 12))
        for sg in (1, -1):                                  # long sides, cut into strips so the tiles keep their size
            for i in range(nu):
                f0, f1 = i / nu, (i + 1) / nu; xa, xb = (W / 2 - W * f0) * sg, (W / 2 - W * f1) * sg
                def top(xx): return max(0.0, min(1.0, 1 - max(0.0, abs(xx) - rl / 2) / max(W / 2 - rl / 2, 1e-6)))
                cuts = [xa, xb]
                for kx in (rl / 2, -rl / 2):
                    if min(xa, xb) + 1e-3 < kx < max(xa, xb) - 1e-3: cuts.append(kx)
                cuts.sort(reverse=sg > 0)
                for u, v in zip(cuts[:-1], cuts[1:]):
                    tu, tv = top(u), top(v); fu, fv = abs(u - xa) / abs(xb - xa), abs(v - xa) / abs(xb - xa); rep = max(1, round(sl / cell)) if not s.lod else 1
                    for q in range(rep):
                        a0, a1 = min(tu, q / rep), min(tu, (q + 1) / rep); b0, b1 = min(tv, q / rep), min(tv, (q + 1) / rep)
                        if a1 - a0 < 1e-4 and b1 - b0 < 1e-4: continue
                        pt = lambda xx, t: P(xx, h * t, sg * D / 2 * (1 - t)); uv = lambda f, t: r.uv(f, 0, f, 1)[0:1] + (r.uv(0, 0, 1, max(0, min(1, t * rep - q)))[3],)
                        s.m.quad(pt(u, a0), pt(v, b0), pt(v, b1), pt(u, a1), r, uv=[uv(fu, a0), uv(fv, b0), uv(fv, b1), uv(fu, a1)], nrm=np.array([0, D / 2, sg * h]) / math.hypot(D / 2, h), tint=tint)
        he = max(W / 2 - rl / 2, 1e-3); sh = math.hypot(he, h)
        for sg in (1, -1):                                  # hips
            nz = max(1, round(D / cell / 2) * 2) if not s.lod else 2
            for i in range(nz):
                za, zb = (-D / 2 + D * i / nz) * sg, (-D / 2 + D * (i + 1) / nz) * sg; ta, tb = 1 - abs(za) / (D / 2), 1 - abs(zb) / (D / 2); rep = max(1, round(sh / cell)) if not s.lod else 1
                for q in range(rep):
                    a0, a1 = min(ta, q / rep), min(ta, (q + 1) / rep); b0, b1 = min(tb, q / rep), min(tb, (q + 1) / rep)
                    if a1 - a0 < 1e-4 and b1 - b0 < 1e-4: continue
                    pt = lambda zz, t: P(sg * (W / 2 - he * t), h * t, zz); v = lambda t: r.uv(0, 0, 1, max(0, min(1, t * rep - q)))[3]; u0, u1 = r.uv()[0], r.uv()[2]
                    s.m.quad(pt(za, a0), pt(zb, b0), pt(zb, b1), pt(za, a1), r, uv=[(u0, v(a0)), (u1, v(b0)), (u1, v(b1)), (u0, v(a1))], nrm=np.array([sg * h, he, 0]) / sh, tint=tint)
        if e > 0.05:
            for fr, L in ((front(W, D, x, y, z), W), (back(W, D, x, y, z), W), (right(W, D, x, y, z), D), (left(W, D, x, y, z), D)):
                n = max(1, round(L / (1.6 * s.R[under].wm))) if not s.lod and s.split else 1; X = lambda f, i_: min(max(L * f, i_), L - i_)
                for i in range(n): a, b = i / n, (i + 1) / n; s.plate((fr.at(L * a, -thick, 0), fr.at(L * b, -thick, 0), fr.at(L * b, 0, 0), fr.at(L * a, 0, 0)), under, (0, 0, 2.9, thick)); s.plate((fr.at(X(a, e), -thick, -e), fr.at(X(b, e), -thick, -e), fr.at(L * b, -thick, 0), fr.at(L * a, -thick, 0)), under, (0, 0, 2.9, e), WHITE, (.35, .35, .6, .6))

    def hut(s, x, z, y, w=2.6, d=3.4, h=2.4, wall=WHITE, plain='plain'):
        """Stair head or lift room on the roof."""
        s.sub(front(w, d, x, y, z), 'hut', 0, 0, 0, 0, 2.6, 2.4, 0, wall, kx=w / 2.6)
        for fr, L in ((back(w, d, x, y, z), w), (right(w, d, x, y, z), d), (left(w, d, x, y, z), d)): s.plate((fr.at(0, 0), fr.at(L, 0), fr.at(L, h), fr.at(0, h)), plain, (0, 0, min(L, 2.9), h), wall)
        fr = front(w + .3, d + .3, x, y + h, z); s.box(fr, 0, 0, -d - .3, w + .3, .16, 0, 'conc', 'flrtb')


def cell(k, fr, x, y, w, h, reg, tint=WHITE, deep=None, reveal='plain', ao=1.0, z=0.0, flip=False):
    """Whole module stretched to w x h. deep = (x0, y0, x1, y1, depth) in module metres: that part really goes in (LOD0 only)."""
    r = k.R[reg]; sx, sy = w / r.wm, h / r.hm; P = fr.at
    def q(a, b, c, d, zz=0.0):
        if c - a < 1e-4 or d - b < 1e-4: return
        u = r.uvm(a, b, c, d); A, C = (x + a * sx, x + c * sx)
        if flip: A, C = x + w - c * sx, x + w - a * sx; u = (u[2], u[1], u[0], u[3])
        k.m.quad(P(A, y + b * sy, z + zz), P(C, y + b * sy, z + zz), P(C, y + d * sy, z + zz), P(A, y + d * sy, z + zz), r, uv=u, tint=tint, ao=ao)
    if not deep or k.lod: q(0, 0, r.wm, r.hm); return
    a, b, c, d, dp = deep; q(0, 0, a, r.hm); q(c, 0, r.wm, r.hm); q(a, 0, c, b); q(a, d, c, r.hm); q(a, b, c, d, -dp)
    if flip: a, c = r.wm - c, r.wm - a
    X0, X1, Y0, Y1 = x + a * sx, x + c * sx, y + b * sy, y + d * sy; hh = min(2.9, Y1 - Y0); ww = min(2.9, X1 - X0); K = dict(tint=tint)
    k.plate((P(X0, Y0, z), P(X0, Y0, z - dp), P(X0, Y1, z - dp), P(X0, Y1, z)), reveal, (0, 0, max(.05, dp), hh), tint, (.85, .5, .4, .7)); k.plate((P(X1, Y0, z - dp), P(X1, Y0, z), P(X1, Y1, z), P(X1, Y1, z - dp)), reveal, (0, 0, max(.05, dp), hh), tint, (.5, .85, .7, .4))
    k.plate((P(X0, Y1, z - dp), P(X1, Y1, z - dp), P(X1, Y1, z), P(X0, Y1, z)), reveal, (0, 0, ww, max(.05, dp)), tint, (.32, .32, .6, .6))
    if Y0 > y + .05: k.plate((P(X0, Y0, z), P(X1, Y0, z), P(X1, Y0, z - dp), P(X0, Y0, z - dp)), reveal, (0, 0, ww, max(.05, dp)), tint, (.95, .95, .6, .6))


def ledge(k, fr, L, y, h, out, reg='plain', tint=WHITE, ends=True, under=.45, z=0.0):
    """Band that sticks out along a wall; ends run around the corners."""
    e = out if ends else 0.0; k.band(fr, L + 2 * e, y, reg, h, z + out, tint, x=-e) if False else None
    P = fr.at; n = max(1, int(L / 12)) if not k.lod else 1; a, b = -e, L + e; r = k.R[reg]
    for i in range(n): u, v = a + (b - a) * i / n, a + (b - a) * (i + 1) / n; k.m.quad(P(u, y, z + out), P(v, y, z + out), P(v, y + h, z + out), P(u, y + h, z + out), r, uv=r.uvm(0, 0, r.wm, min(h, r.hm)), tint=tint)
    k.plate((P(a, y + h, z + out), P(b, y + h, z + out), P(b if not ends else b - e, y + h, z), P(a if not ends else a + e, y + h, z)), reg, (0, 0, r.wm, max(.05, min(out, r.hm))), tint); k.plate((P(a if not ends else a + e, y, z), P(b if not ends else b - e, y, z), P(b, y, z + out), P(a, y, z + out)), reg, (0, 0, r.wm, max(.05, min(out, r.hm))), tint, (under * .7, under * .7, under * 1.3, under * 1.3))


def around(w, d, x=0.0, y=0.0, z=0.0): return ((front(w, d, x, y, z), w, 'f'), (right(w, d, x, y, z), d, 'r'), (back(w, d, x, y, z), w, 'b'), (left(w, d, x, y, z), d, 'l'))
