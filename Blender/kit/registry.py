"""Which function builds which piece, with paint variants, simple far shapes and colliders."""
import os
import numpy as np
from kmesh import *
import table as T_

FR = Frame((0, 0, 0), (-1, 0, 0), (0, 1, 0), (0, 0, 1))


class Shape(Mesh):
    """Untextured simple mass; pictures are projected on it. core = box whose sides are the facade planes."""
    def bx(s, x0, y0, z0, x1, y1, z1, faces='flrtb', ao=None):
        P = lambda x, y, z: V(x, y, z); lo = .8 if y0 < .1 else 1.0
        def q(a, b, c, d, n): s.add([a, b, c, d], [(0, 0)] * 4, [(0, 3, 2), (0, 2, 1)], [V(*n)] * 4, 'far', (1, 1, 1), (lo, lo, 1, 1) if n[1] == 0 else 1.0)
        if 'f' in faces: q(P(x1, y0, z1), P(x0, y0, z1), P(x0, y1, z1), P(x1, y1, z1), (0, 0, 1))
        if 'b' in faces: q(P(x0, y0, z0), P(x1, y0, z0), P(x1, y1, z0), P(x0, y1, z0), (0, 0, -1))
        if 'r' in faces: q(P(x1, y0, z0), P(x1, y0, z1), P(x1, y1, z1), P(x1, y1, z0), (1, 0, 0))
        if 'l' in faces: q(P(x0, y0, z1), P(x0, y0, z0), P(x0, y1, z0), P(x0, y1, z1), (-1, 0, 0))
        if 't' in faces: q(P(x1, y1, z1), P(x0, y1, z1), P(x0, y1, z0), P(x1, y1, z0), (0, 1, 0))
        if 'd' in faces: s.add([P(x1, y0, z0), P(x0, y0, z0), P(x0, y0, z1), P(x1, y0, z1)], [(0, 0)] * 4, [(0, 3, 2), (0, 2, 1)], [V(0, -1, 0)] * 4, 'far', (1, 1, 1), .45)
        if not hasattr(s, 'core'): s.core = ((x0, y0, z0), (x1, y1, z1))
        return s
    def tri4(s, a, b, c, d):
        """Free face, seen from outside: bottom left, bottom right, top right, top left."""
        a, b, c, d = (V(*q) for q in (a, b, c, d)); n = np.cross(d - a, c - a); n = n if np.linalg.norm(n) > 1e-6 else np.cross(c - a, b - a); n = n / np.linalg.norm(n); s.add([a, b, c, d], [(0, 0)] * 4, [(0, 3, 2), (0, 2, 1)], [n] * 4, 'far', (1, 1, 1), 1.0); return s
    def hip(s, x, z, w, d, y, h, e=.45, ridge=None):
        W, D = w + 2 * e, d + 2 * e; r = max(.4, W - D) if ridge is None else ridge; A, B, C, E = (x + W / 2, y, z + D / 2), (x - W / 2, y, z + D / 2), (x - W / 2, y, z - D / 2), (x + W / 2, y, z - D / 2); p, q = (x + r / 2, y + h, z), (x - r / 2, y + h, z)
        s.tri4(A, B, q, p); s.tri4(C, E, p, q); s.tri4(E, A, p, p); s.tri4(B, C, q, q); s.add([V(*E), V(*C), V(*B), V(*A)], [(0, 0)] * 4, [(0, 3, 2), (0, 2, 1)], [V(0, -1, 0)] * 4, 'far', (1, 1, 1), .45); return s


    def ring(s, c, prof, n, core=None):
        """Turned mass around the vertical axis."""
        a = [2 * np.pi * j / n for j in range(n + 1)]; P = lambda r, y, t: (c[0] + np.sin(t) * r, c[1] + y, c[2] + np.cos(t) * r)
        for (r0, y0), (r1, y1) in zip(prof[:-1], prof[1:]):
            for j in range(n): q = [P(r0, y0, a[j + 1]), P(r0, y0, a[j]), P(r1, y1, a[j]), P(r1, y1, a[j + 1])]; s.tri4(*(q if r0 > 1e-6 else [q[0], q[1], q[2], q[3]]))
        if core: s.core = core
        return s


def boxes(*b, core=None):
    s = Shape()
    for q in b: s.bx(*q)
    if core: s.core = core
    return s


def pieces():
    import sheet_homes, sheet_civic, build_homes as H, build_old as O
    H.ATLAS = sheet_homes.R.A; O.ATLAS = sheet_civic.R.A; P = {}
    sz = lambda n: T_.BY_NAME[n]['size']
    def slab(n, nb, floors, par, huts, sch, depth=4, out=.95, off=None, hd=3.4):
        w, h, d = sz(n); W, D = w - .3 - (1.9 if n == 'panel9b' else 0), depth * 3.05; zc = d / 2 - out - D / 2 if off is None else off; top = .9 + floors * 2.9 + par
        def shape(v):
            s = Shape().bx(-W / 2, 0, zc - D / 2, W / 2, top, zc + D / 2)
            for x in huts: s.bx(x - 1.3, top - .55, zc - hd / 2, x + 1.3, top + 2.0, zc + hd / 2)
            return s
        fn, nv = H.HOMES[n]; P[n] = dict(f=fn, nv=nv, shape=shape, main=lambda v: H.FAC[sch[v]][0], col=lambda v: [[0, top / 2, zc, W, top, D]])
    slab('panel4', 18, 4, .75, (), ['cream', 'white', 'peach'], out=.06); slab('panel5', 15, 5, .75, (), ['grey', 'beige', 'blue']); slab('panel7', 12, 7, .85, (-6.3, 6.3), ['grey', 'warm']); slab('panel9a', 14, 9, .75, (-10.5, 10.5), ['warm', 'mint', 'white'], out=.06); slab('panel9b', 8, 9, 1.7, (0,), ['olive', 'rose'], 5, off=0.0)
    def tower(v): s = Shape().bx(-13.75, 0, -8.7, 13.75, 48.8, 8.7); [s.bx(x - 1.3, 48, -1.7, x + 1.3, 50.8, 1.7) for x in (-5, 5)]; return s
    P['tower16'] = dict(f=H.HOMES['tower16'][0], nv=2, shape=tower, main=lambda v: H.FAC[['white', 'sand'][v]][0], col=lambda v: [[0, 24.4, 0, 28.0, 48.8, 18.2]])
    # brick and Stalin era
    w, h, d = sz('khrush5'); P['khrush5'] = dict(f=O.khrush5, nv=3, main=lambda v: O.BRICK[['sand', 'red', 'grey'][v]][0], shape=lambda v: Shape().bx(-19.2, 0, -6.15, 19.2, 15.65, 5.25).hip(0, -.45, 38.4, 11.4, 15.65, 2.0), col=lambda v: [[0, 7.8, -.45, 38.4, 15.6, 11.4]])
    P['stalin3'] = dict(f=O.stalin3, nv=3, main=lambda v: O.STUC[['ochre', 'cream', 'rose'][v]][0], shape=lambda v: Shape().bx(-16.7, 0, -6.5, 16.7, 11.85, 6.5).hip(0, 0, 33.4, 13.0, 11.85, 2.6), col=lambda v: [[0, 5.9, 0, 33.4, 11.8, 13.0]])
    def u3(v):
        s = Shape().bx(-30.4, 0, -14.4, 30.4, 11.45, -2.2, 'flrb'); s.core = ((-30.4, 0, -14.4), (30.4, 11.45, 14.4))
        for sx in (-1, 1): a, b = sorted((sx * 18.2, sx * 30.4)); s.bx(a, 0, -2.2, b, 11.45, 14.4, 'flr')
        s.hip(0, -8.3, 60.8, 12.2, 11.45, 2.2, .35)
        for sx in (-1, 1):
            x = sx * 24.3; W = 6.45; y, h_ = 11.45, 2.2; s.tri4((x + W, y, 14.75), (x - W, y, 14.75), (x, y + h_, 14.75 - W), (x, y + h_, 14.75 - W)); s.tri4((x + W, y, -8.3), (x + W, y, 14.75), (x, y + h_, 14.75 - W), (x, y + h_, -8.3)); s.tri4((x - W, y, 14.75), (x - W, y, -8.3), (x, y + h_, -8.3), (x, y + h_, 14.75 - W))
        return s
    P['brick3u'] = dict(f=O.brick3u, nv=2, main=lambda v: O.STUC[['rose', 'green'][v]][0], shape=u3, col=lambda v: [[0, 5.7, -8.3, 60.8, 11.4, 12.2], [-24.3, 5.7, 6.1, 12.2, 11.4, 16.6], [24.3, 5.7, 6.1, 12.2, 11.4, 16.6]])
    def arch(v):
        s = Shape(); W, D, H_, r, sp = 35.5, 12.9, 16.3, 3.0, 4.2
        for sg in (-1, 1):
            a, b = sorted((sg * r, sg * W / 2)); s.bx(a, 0, -D / 2, b, H_, D / 2, 'fblr')
        s.core = ((-W / 2, 0, -D / 2), (W / 2, H_, D / 2)); n = 4; A = [math.pi * i / n for i in range(n + 1)]
        for t0, t1 in zip(A[:-1], A[1:]):
            x0, y0, x1, y1 = r * math.cos(t0), sp + r * math.sin(t0), r * math.cos(t1), sp + r * math.sin(t1); s.tri4((x0, y0, D / 2), (x1, y1, D / 2), (x1, H_, D / 2), (x0, H_, D / 2)); s.tri4((x1, y1, -D / 2), (x0, y0, -D / 2), (x0, H_, -D / 2), (x1, H_, -D / 2)); b = len(s.p); s.tri4((x0, y0, D / 2), (x0, y0, -D / 2), (x1, y1, -D / 2), (x1, y1, D / 2)); s.c[b:] = [(1, 1, 1, .4)] * 4
        s.tri4((W / 2, H_, D / 2), (-W / 2, H_, D / 2), (-W / 2, H_, -D / 2), (W / 2, H_, -D / 2)); return s
    P['oldsoviet5'] = dict(f=O.oldsoviet5, nv=2, main=lambda v: O.BRICK[['pink', 'red'][v]][0], shape=arch, col=lambda v: [[-10.4, 8.1, 0, 14.7, 16.2, 12.9], [10.4, 8.1, 0, 14.7, 16.2, 12.9], [0, 11.6, 0, 6.2, 9.0, 12.9]] + [dict(kind='box', c=[sx * 2.75, 6.6, 0], s=[1.2, 1.6, 12.9], roll=sx * 35.0) for sx in (-1, 1)])
    # offices, towers, landmarks
    import sheet_modern, build_modern as M, build_land as B, trees as TR; M.ATLAS = B.MOD = sheet_modern.R.A; B.ATLAS = O.ATLAS; B.GREEN = TR.R; import sheet_props as SP_; B.PROPS = SP_.R.A.reg; st = np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'statue.npz')); B.STATUE = [(st[f'p{i}'], st[f'n{i}'], st[f'f{i}']) for i in (0, 1)]
    ALL = dict(r='f', b='f', l='f')
    def reg(n, shape, col, **k): fn, nv = (M.MODERN.get(n) or B.LAND.get(n)); P[n] = dict(f=fn, nv=nv, shape=shape, col=col, **k)
    B1 = lambda *b: (lambda v: boxes(*b)); C1 = lambda *c: (lambda v: [list(q) if not isinstance(q, dict) else q for q in c])
    reg('office_a', B1((-17.6, 0, -8.9, 17.6, 23.8, 6.7), (-1.5, 23, -4.1, 7.5, 25.2, 1.9)), C1([0, 11.9, -1.1, 35.2, 23.8, 15.6]), same=dict(b='f', l='r'))
    reg('office_b', B1((-12.5, 0, -10.8, 12.5, 36.4, 7.8)), C1([0, 18.2, -1.5, 25.0, 36.4, 18.6]), same=dict(b='f', l='r'))
    reg('office_c', lambda v: boxes((-21.5, 0, -9.2, 21.5, 17.9, 5.2)).ring((0, 17.8, -2), [(4.5, 0), (4.4, 1), (3, 2), (0, 2.4)], 8), C1([0, 8.9, -2, 43.0, 17.8, 14.4], *[[x_, 2.5, 7.8, .6, 5, .6] for x_ in (-6.77, -3.38, 0, 3.38, 6.77)], [0, 5.3, 6.7, 14.4, .6, 3.0]), same=dict(b='f', l='r'))
    reg('mall', B1((-35.5, 0, -23.9, 35.5, 14.3, 17.1), (-13, 0, 6.3, 13, 17.3, 20.3)), C1([0, 7.1, -3.4, 71, 14.2, 41], [0, 8.6, 13.3, 26, 17.2, 14.0], [0, 5, 22.4, 20, .5, 4.2]))
    def hot(v):
        s = Shape(); n, W, d, T, sag, H = 8, 97.0, 27.0, 14.5, 8.9, 62.3; X = lambda f: W / 2 - f * W; Z = lambda f: d / 2 - 1.8 - sag * (1 - (2 * f - 1) ** 2)
        for i in range(n): a, b = i / n, (i + 1) / n; s.tri4((X(a), 0, Z(a)), (X(b), 0, Z(b)), (X(b), H, Z(b)), (X(a), H, Z(a))); s.tri4((X(b), 0, Z(b) - T), (X(a), 0, Z(a) - T), (X(a), H, Z(a) - T), (X(b), H, Z(b) - T)); s.tri4((X(a), H, Z(a)), (X(b), H, Z(b)), (X(b), H, Z(b) - T), (X(a), H, Z(a) - T))
        s.tri4((X(0), 0, Z(0) - T), (X(0), 0, Z(0)), (X(0), H, Z(0)), (X(0), H, Z(0) - T)); s.tri4((X(1), 0, Z(1)), (X(1), 0, Z(1) - T), (X(1), H, Z(1) - T), (X(1), H, Z(1))); zc = Z(.5); s.bx(-8, H, zc - 2.5, 8, H + 2.2, zc - 1.9, 'fblr'); s.core = ((-W / 2, 0, -3), (W / 2, H, d / 2 - 6)); s.bx(-17, 0, zc - 1, 17, 5.7, zc + 6.5); return s
    reg('hotel_uzbekistan', hot, lambda v: [dict(kind='box', c=[x, 31, z], s=[24.6, 62, 14.8], yaw=y) for x, z, y in ((36.4, 1.6, -15.5), (12.2, -4.0, -5.2), (-12.2, -4.0, 5.2), (-36.4, 1.6, 15.5))] + [[0, 2.8, 6.1, 34, 5.7, 9]])
    reg('nest_one', lambda v: boxes((-25.2, 0, -22.4, 25.2, 15.7, 18.6), (-13.5, 15, -13.5, 13.5, 110.4, 13.5), (-10.2, 110, -10.2, 10.2, 134.9, 10.2), (-6.8, 134, -6.8, 6.8, 149, 6.8), (-15.9, 15, -5.5, 15.9, 95.5, 5.5), (-5.5, 15, -15.9, 5.5, 95.5, 15.9), core=((-13.5, 0, -13.5), (13.5, 110, 13.5))).ring((0, 148, 0), [(4.2, 0), (4.2, 3), (1.3, 7), (.4, 8), (.2, 19.8)], 5), C1([0, 7.8, -1.9, 50.4, 15.6, 41], [0, 55, 0, 27, 110, 27], [0, 75, 0, 20, 150, 20]), same=dict(b='f', l='r'), lod1='far')
    def oct_(v):
        s = Shape(); S, c, H = 15.0, 5.0, 96.0; p = [(S - c, S), (-S + c, S), (-S, S - c), (-S, -S + c), (-S + c, -S), (S - c, -S), (S, -S + c), (S, S - c)]
        for a, b in zip(p, p[1:] + p[:1]): s.tri4((a[0], 0, a[1]), (b[0], 0, b[1]), (b[0], H, b[1]), (a[0], H, a[1]))
        s.tri4((S, H - 1.2, S - c), (-S, H - 1.2, S - c), (-S, H - 1.2, -S + c), (S, H - 1.2, -S + c)); s.tri4((S - c, H - 1.2, S), (-S + c, H - 1.2, S), (-S + c, H - 1.2, -S), (S - c, H - 1.2, -S)); s.core = ((-S, 0, -S), (S, H, S)); return s
    reg('city_tower_a', oct_, C1([0, 48, 0, 30, 96, 20], [0, 48, 0, 20, 96, 30]), same=ALL, lod1='far')
    reg('city_tower_b', B1((-19.5, 0, -11.6, 5.5, 75.3, 8.4), (5.6, 0, -7.75, 19.6, 62.1, 11.75)), C1([-7, 37.6, -1.6, 25, 75.2, 20], [12.6, 31, 2, 14, 62, 19.5]), lod1='far')
    reg('school', B1((-30.6, 0, -9.2, 30.6, 12.55, 4.4), (-4.6, 0, 4.4, 4.6, 4.25, 7.6)), C1([0, 6.3, -2.4, 61.2, 12.6, 13.6], [0, .45, 6.2, 9.2, .9, 4.0], [0, 4.1, 6.0, 9.2, .4, 3.2]))
    reg('hospital', B1((-32.7, 0, -10.4, 32.7, 25.9, 5.0), (-2.5, 25, -5.7, 2.5, 27.9, .3), (-7.6, 0, 5.0, 7.6, 4.9, 9.9)), C1([0, 13, -2.7, 65.4, 25.9, 15.4], [0, .4, 6.7, 15.2, .8, 3.6], [0, 4.55, 7.5, 15.2, .6, 5.0]))
    zc = 0.0; reg('navoi_theatre', B1((-25, 0, -30, 25, 14, 30), (-27, 0, 28.8, 27, 18.6, 40.8), (-13, 14, -22, 13, 22.6, -2), (-21, 0, -38, 21, 5, -30)), C1([0, 7, -.5, 50, 14, 61], [0, 9, 31.3, 54, 18, 1.8], [0, 2.5, -34, 42, 5, 8], [0, 16.8, 34.8, 54, 3.6, 12], [0, .45, 36, 54, .9, 9.6], [0, .22, 37, 54, .45, 9.8], *[[x, 9, 40.0, w_, 18, 2.4] for x, w_ in ((25.7, 2.6), (17.6, 6.6), (5.7, 5.6), (-5.7, 5.6), (-17.6, 6.6), (-25.7, 2.6))], *[[s_ * 26.6, 9, 34.8, .8, 18, 12] for s_ in (-1, 1)], dict(kind='box', c=[0, .1, 37.4], s=[56.0, .9, 10.8], pitch=0.0)))
    reg('station', lambda v: boxes((-55, 0, -13, 55, 12.1, 11), (-13, 0, -15, 13, 19.6, 15)).ring((0, 19.4, 0), [(6.5, 0), (6.5, 1.8), (5.4, 3.4), (3.2, 4.6), (0, 5.1)], 10), C1([0, 6, -1, 110, 12, 24], [0, 9.8, 0, 26, 19.6, 30], [0, .12, 15.2, 28, .24, 1.6]), same=dict(l='r'))
    Q = 1.13; reg('oliy_majlis', lambda v: boxes((-34 * Q, 0, -31 * Q, 34 * Q, 2.4, 31 * Q), (-29.8 * Q, 2.4, -27.8 * Q, 29.8 * Q, 14.4, 27.8 * Q), (-36 * Q, 14.4, -34 * Q, 36 * Q, 17.7, 34 * Q, 'flrtbd'), core=((-29.8 * Q, 0, -27.8 * Q), (29.8 * Q, 17, 27.8 * Q))).ring((0, 17, 0), [(16.4 * Q, 0), (16.2 * Q, 2.8), (14.6 * Q, 6.6), (11 * Q, 10), (6 * Q, 12.2), (0, 13)], 14),
        C1([0, 1.2, 0, 68 * Q, 2.4, 62 * Q], [0, .4, 0, 74.4 * Q, .8, 68.4 * Q], [0, .8, 0, 71.2 * Q, 1.6, 65.2 * Q], [0, 8.4, 0, 52 * Q, 12, 48 * Q], [0, 16, 0, 72 * Q, 3.3, 68 * Q], *[[sx * 29.8 * Q, 8.4, z_ * Q, 1.6, 12, 1.6] for sx in (-1, 1) for z_ in np.linspace(-27.8, 27.8, 9)], *[[x_ * Q, 8.4, sz_ * 27.8 * Q, 1.6, 12, 1.6] for sz_ in (-1, 1) for x_ in np.linspace(-29.8, 29.8, 9)[1:-1]]), same=dict(b='f', l='r'))
    def mos(v):
        s = boxes((-28, 0, -27, 28, .9, 23), (-25, .9, -26, 25, 10.1, 16), (-8.5, .9, 12.5, 8.5, 19.2, 20), (-13.5, 9, -21.5, 13.5, 12.4, 5.5), core=((-25, 0, -26), (25, 10, 16))); s.ring((0, 12.4, -8), [(11.4, 0), (11.4, 6.6), (12.2, 9.5), (10.6, 14), (6, 18), (0, 20.6)], 14)
        for x in (-28.6, 28.6): s.ring((x, 0, 19), [(2.3, 0), (1.75, 29.5), (2.9, 31), (2.9, 32.2), (1.35, 32.2), (1.35, 36.6), (1.7, 38), (0, 41.5)], 6)
        return s
    reg('minor_mosque', mos, C1([0, .45, -2, 56, .9, 50], [0, .22, -2, 58.6, .45, 52.6], [0, 5.5, -5, 50, 9.2, 42], [-6.6, 10, 16.3, 3.6, 18, 7.5], [6.6, 10, 16.3, 3.6, 18, 7.5], [0, 16.6, 16.3, 17, 5, 7.5], [0, 14, -8, 23, 18, 23], *[dict(kind='capsule', c=[x, 16, 19], s=[2.3, 32]) for x in (-28.6, 28.6)]), same=dict(l='r'))
    reg('chorsu_dome', lambda v: Shape().ring((0, 0, 0), [(38.6, 0), (38.4, .5), (34.2, .5), (34.2, 6.3), (37.2, 7.0), (33.2, 13.8), (23.4, 22.8), (5.9, 28.5), (5.4, 30), (0, 31.6)], 20, core=((-35, 0, -35), (35, 30, 35))), lambda v: [dict(kind='box', c=[0, 3.7, 0], s=[68.6, 7.4, 13.6], yaw=a) for a in np.arange(0, 180, 22.5)] + [dict(kind='box', c=[0, .22, 0], s=[76.6, .44, 31.0], yaw=a) for a in (0, 45, 90, 135)] + [[0, 14, 0, 40, 14, 40]], same=ALL)
    reg('circus', lambda v: Shape().ring((0, 0, 0), [(36.6, 0), (36.2, .6), (35.2, .6), (35.2, 9.6), (36.2, 9.7), (36.4, 11.4), (21.6, 19.1), (8.8, 25.6), (8.4, 27.2), (0, 29)], 20, core=((-35, 0, -35), (35, 28, 35))), lambda v: [dict(kind='box', c=[0, 5.8, 0], s=[70.4, 11.6, 14.0], yaw=a) for a in np.arange(0, 180, 22.5)] + [dict(kind='box', c=[0, .3, 0], s=[72.4, .6, 30.0], yaw=a) for a in (0, 45, 90, 135)] + [[0, 16, 0, 36, 14, 36], [0, 5.7, 35.6, 20, 1.8, 3.4]], same=dict(b='r', l='r'))
    def arc(v):
        s = Shape(); s.core = ((-30, 0, -2.3), (30, 13, 2.3)); [s.bx(x - .6, .45, -1.95, x + .6, 10.1, 1.95, 'flrb') for x in (-28.6, -25.0, -18.4, -14.8, -8.2, -4.6, 4.6, 8.2, 14.8, 18.4, 25.0, 28.6)]; s.bx(-31, 0, -3, 31, .45, 3); s.bx(-30, 10.05, -2.3, 30, 12.5, 2.3, 'flrtbd'); s.bx(-5.6, 12.5, -1.2, 5.6, 13.6, 1.2); s.ring((0, 13.6, 0), [(.9, 0), (.4, 1), (.9, 2.2), (0, 3)], 6); return s
    reg('ezgulik_arch', arc, C1([0, .22, 0, 61.2, .45, 5.6], [0, 11.3, 0, 60, 2.5, 4.6], *[[x, 5.2, 0, 1.2, 9.6, 3.9] for x in (-28.6, -25.0, -18.4, -14.8, -8.2, -4.6, 4.6, 8.2, 14.8, 18.4, 25.0, 28.6)]), same=dict(b='f', l='r'))
    for n, c in dict(temur_statue=[[0, .36, 0, 15, .72, 15], [0, 4.0, 0, 5.0, 8.0, 8.2], [0, 10, 0, 2.2, 6.4, 5.6]], metro_entrance=[[-3.2, 1.55, -.3, .25, 3.1, 11], [3.2, 1.55, -.3, .25, 3.1, 11], [0, 1.55, -5.7, 6.6, 3.1, .25], [0, 1.55, -1.4, 6.6, 3.1, .3], [0, 3.3, -.1, 7.2, .55, 12]], fountain=[dict(kind='box', c=[0, .36, 0], s=[17.9, .72, 7.4], yaw=a) for a in (0, 45, 90, 135)] + [[0, 1.9, 0, 2.6, 3.8, 2.6]]).items(): P[n] = dict(f=B.LAND[n][0], nv=1, col=lambda v, c=c: c, f3=True)
    def tv(v):
        s = Shape(); s.core = ((-4, 0, -4), (4, 230, 4)); s.ring((0, 0, 0), [(13, 0), (13.4, 5.8), (5.4, 6.6), (4.4, 66), (9.6, 69.2), (9.8, 73), (4.2, 75.5), (7.6, 78.7), (7.8, 82.4), (3.2, 85), (3.1, 130), (6.6, 133.4), (6.6, 137.4), (2.4, 139.6), (2.9, 154), (1.4, 155.5)], 6); s.ring((0, 155, 0), [(1.4, 0), (1.0, 32), (.42, 48), (.15, 74.6)], 4)
        for i in range(3):
            t = 2 * np.pi * i / 3; d = V(np.sin(t), 0, np.cos(t)); q = V(np.cos(t), 0, -np.sin(t)); a, b = d * 27.0, d * 3.6 + V(0, 74, 0)
            for u, w_ in ((-q, d), (q, -d), (d, q), (-d, -q)): s.tri4(a - u * 2.5 + w_ * 2.5, a + u * 2.5 + w_ * 2.5, b + u * 1.4 + w_ * 1.4, b - u * 1.4 + w_ * 1.4)
        return s
    reg('tv_tower', tv, lambda v: [[0, 80, 0, 9, 160, 9], [0, 2.9, 0, 24, 5.8, 24]] + [dict(kind='box', c=[float(np.sin(a) * 26.5), 1.1, float(np.cos(a) * 26.5)], s=[9.0, 2.2, 9.0], yaw=float(np.degrees(a))) for a in (0, 2 * np.pi / 3, 4 * np.pi / 3)] + [dict(kind='box', c=[float(np.sin(a) * 21.5), 14, float(np.cos(a) * 21.5)], s=[5.4, 32, 5.4], yaw=float(np.degrees(a)), pitch=-17.5) for a in (0, 2 * np.pi / 3, 4 * np.pi / 3)], ppm=4.2, same=dict(b='f', l='r'))
    # street furniture
    import sheet_props, trees, build_props as S
    S.ATLAS = sheet_props.R.A; S.GREEN = trees.R
    for n, (f, nv, col) in S.PROPS.items(): P[n] = dict(f=f, nv=nv, col=lambda v, c=col: c, f3=True)
    # shops, food, fuel and mahalla houses
    import build_shops as SH; SH.ATLAS = sheet_props.R.A; SH.GREEN = trees.R
    def shp(n, shape, col, **k): fn, nv = SH.SHOPS[n]; P[n] = dict(f=fn, nv=nv, shape=shape, col=col, **k)
    def row(n, H, **k): w, h, d = sz(n); W, D = w - .4, d - 1.5; shp(n, B1((-W / 2, 0, -.6 - D / 2, W / 2, H, -.6 + D / 2)), C1([0, H / 2, -.6, W, H, D], [0, .05, -.6 + D / 2 + .4, W + .2, .1, .9]), **k)
    row('shop_a', 4.55); row('shop_b', 4.95); row('shop_d', 4.75)
    w, h, d = sz('shop_c'); W, D = w - .4, d - 2.3; shp('shop_c', B1((-W / 2, 0, -.05 - D / 2, W / 2, 8.3, -.05 + D / 2)), C1([0, 4.15, -.05, W, 8.3, D], [-3.2, 1.6, -5.4, 5.4, 3.2, 1.0], [0, .05, -.05 + D / 2 + .4, W + .2, .1, .9]))
    shp('supermarket', B1((-16.7, 0, -13.3, 16.7, 7.3, 10.3), (-7.2, 6.5, 9.7, 7.2, 8.9, 10.65)), C1([0, 3.65, -1.5, 33.4, 7.3, 23.6], [0, 7.7, 10.2, 14.4, 2.4, 1.0], [0, 3.17, 11.6, 22, .35, 2.6], [0, .06, 11.5, 33.4, .12, 2.4], [-7.45, .5, -14.4, 9.5, 1.0, 2.2]))
    shp('choyxona', lambda v: Shape().bx(-9.4, 0, -7.4, 9.4, 3.72, -.4, 'flrb').bx(-9.4, 0, -.4, 9.4, .32, 6.2, 'flrt').hip(0, -.6, 18.8, 13.6, 3.72, 2.5, .5), C1([0, 1.7, -3.9, 18.8, 3.4, 7.0], [0, .16, 2.9, 18.8, .32, 6.6], [0, .08, 6.45, 2.8, .16, .5], [0, 3.55, -.6, 19.8, .5, 14.6], *[[float(x), 1.8, 5.9, .24, 3.2, .24] for x in np.linspace(-9.1, 9.1, 7)]))
    shp('fuel_station', lambda v: boxes((-12.5, 5.35, -1.9, 12.5, 6.35, 9.1, 'flrtbd'), (-6.5, 0, -10.5, 6.5, 4.3, -4.3), (11.8, 0, 9.5, 13.4, 5.7, 9.9), *[(x - .45, 0, .4, x + .45, 5.4, 6.8, 'flrb') for x in (-6.8, 6.8)], core=((-12.5, 0, -10.5), (12.5, 6.35, 9.1))), C1([0, 5.85, 3.6, 25.1, 1.0, 11.1], [0, 2.15, -7.4, 13, 4.3, 6.2], [0, .06, -3.8, 13, .12, 1.0], [12.6, 2.85, 9.7, 1.6, 5.7, .35], *[[x, .085, 3.6, 1.5, .17, 8.4] for x in (-6.8, 6.8)], *[[x, 2.7, 3.6 + z, .46, 5.4, .46] for x in (-6.8, 6.8) for z in (-3.2, 3.2)], *[[x, 1.1, 3.6 + z, .6, 1.9, .95] for x in (-6.8, 6.8) for z in (-1.5, 1.5)]))
    shp('kiosk', B1((-1.6, 0, -1.4, 1.6, 3.1, .8)), C1([0, 1.55, -.3, 3.3, 3.1, 2.4], [-1.0, .5, 1.2, .9, 1.0, .6]))
    P['market_stall'] = dict(f=SH.stall, nv=3, col=C1([0, .5, .62, 3.0, 1.0, 1.3], *[[x, 1.2, z, .08, 2.4, .08] for x in (-1.52, 1.52) for z in (-1.3, 1.25)]), f3=True)
    GX = lambda x, w_, z, h_=2.95: [x, h_ / 2, z, w_, h_, .4]
    shp('house_a', lambda v: boxes((-2.6, 0, -5.2, 6.8, 3.2, 4.2), (-6.9, 0, -5.4, -2.6, 2.6, 4.2)).hip(2.1, -.5, 9.4, 9.4, 3.2, 1.9), C1([2.1, 1.6, -.5, 9.4, 3.2, 9.4], [-4.7, 1.5, 4.1, 4.4, 3.0, .5], [-6.85, 1.2, -.5, .3, 2.4, 9.6], [-4.7, 1.2, -5.25, 4.4, 2.4, .3]))
    shp('house_b', lambda v: boxes((-5.4, 0, -5.05, 5.4, 6.7, 1.95), (-5.4, 3.1, 1.95, 5.4, 4.3, 4.05, 'flrtbd'), (-5.9, 0, 5.05, .9, 1.55, 5.3), (-5.9, 0, 5.05, -1.2, 2.7, 5.3)).hip(0, -.5, 10.8, 9.1, 6.7, 1.75), C1([0, 3.35, -1.55, 10.8, 6.7, 7.0], [0, 3.2, 3.0, 10.8, .3, 2.1], [0, 6.75, 3.0, 11, .4, 2.6], *[[x, 1.55, 3.85, .3, 3.1, .3] for x in (-5.2, 0, 5.2)], [2.6, .8, 5.18, 6.6, 1.6, .3], [-3.4, 1.4, 5.15, 4.4, 2.8, .45]))
    shp('house_c', lambda v: boxes((-3.0, 0, -5.1, 7.8, 3.4, 3.5), (-7.7, 0, -5.3, -3.0, 2.9, 5.2), (-3.0, 0, 5.0, 7.8, 1.5, 5.2)).hip(2.4, -.8, 10.8, 8.6, 3.4, 2.0, .5), C1([2.4, 1.7, -.8, 10.8, 3.4, 8.6], [-5.4, 1.65, 5.1, 4.7, 3.3, .45], [2.4, 1.05, 5.08, 10.9, 2.1, .3], [-7.7, 1.2, -.1, .3, 2.4, 10.4], [-5.3, 1.2, -5.3, 4.7, 2.4, .3], [1.05, .15, 4.0, 2.4, .3, 1.0]))
    shp('house_d', B1((-5.2, 0, -4.5, 5.2, 3.65, 3.1)), C1([0, 1.83, -.7, 10.4, 3.65, 7.6], *[[x, 1.25, 4.65, .2, 2.5, .2] for x in (4.4, 1.7, -1.0)]))
    P['wall_3m'] = dict(f=SH.wall_3m, nv=3, col=C1([0, 1.3, 0, 3.0, 2.6, .32]), f3=True)
    P['wall_gate'] = dict(f=SH.wall_gate, nv=3, col=C1([0, 1.55, -.05, 4.4, 3.1, .5]), f3=True)
    def home(v):
        s = boxes((-.45, 0, -8.4, 11.95, 3.45, -.1, 'flrb'), (-12.0, 0, -8.5, -.5, 3.3, -1.85), (-.2, 0, 8.2, 2.2, 1.3, 8.45), (3.8, 0, 8.2, 12.0, 1.3, 8.45), (-12.0, 0, -1.85, -11.8, 1.5, 8.4, 'flrt'), core=((-12, 0, -8.5), (12, 4, 8.5))); s.hip(5.75, -3.0, 12.4, 10.8, 3.45, 2.05, .5)
        s.tri4((-.3, .02, 8.5), (-11.8, .02, 8.5), (-11.8, .02, -1.85), (-.3, .02, -1.85)); s.tri4((12, .03, 8.2), (-.3, .03, 8.2), (-.3, .03, -.1), (12, .03, -.1)); return s
    shp('home_garage', home, C1([5.75, 1.75, -4.25, 12.4, 3.5, 8.3], [-6.25, 1.45, -8.4, 11.5, 2.9, .22], [-11.88, 1.45, -5.2, .24, 2.9, 6.6], [-6.25, 3.05, -5.2, 11.5, .66, 6.6], *[[x, 1.38, -1.98, .27, 2.76, .27] for x in (-.62, -4.38, -8.12, -11.88)], [5.75, 3.45, 1.1, 12.6, .3, 2.6], *[[float(x), 1.6, 2.18, .2, 3.2, .2] for x in (-.25, 2.1, 4.55, 6.95, 9.35, 11.75)], [9.4, .43, 2.18, 4.9, .86, .12], [1.0, .75, 8.33, 2.4, 1.5, .3], [7.9, .75, 8.33, 8.2, 1.5, .3], [11.95, .65, 5.3, .22, 1.3, 5.9], [-.4, .28, 5.5, .22, .56, 5.6], [-11.9, .85, 3.3, .3, 1.7, 10.4]))
    # second version: hunting shop, car showroom, patrol post, clinic
    import build_extra as EX
    def ext(n, shape, col): fn, nv = EX.EXTRA[n]; P[n] = dict(f=fn, nv=nv, shape=shape, col=col)
    def pave(s, x0, z0, x1, z1, y=.02): s.tri4((x1, y, z1), (x0, y, z1), (x0, y, z0), (x1, y, z0)); return s
    ext('shop_ovchi', lambda v: pave(boxes((-4.5, 0, -4.15, 4.5, 4.65, 2.85)), -4.5, 2.85, 4.5, 4.25), C1([0, 2.32, -.65, 9.0, 4.64, 7.0], [2.15, .4, 3.2, .8, .8, .42]))
    ext('avtosalon', lambda v: pave(boxes((-12.6, 0, -10.8, 12.6, 6.2, .8), (-12.9, 4.2, .8, 12.9, 4.52, 2.25, 'flrtbd')), -13, .8, 13, 10.9), C1([0, 3.1, -5.0, 25.2, 6.2, 11.6], [0, 4.36, 1.5, 25.8, .32, 1.45], [-10.2, .21, 9.6, 5.0, .42, 1.2], [-3.75, 1.6, 1.28, .32, 3.2, .95], [-7.05, 1.6, 1.28, .32, 3.2, .95], *[[x, 4.2, 9.6, .14, 7.6, .14] for x in (-12.0, -10.2, -8.4)]))
    P['avtosalon']['farf'] = lambda: EX.avtosalon(0, 0, False)          # no banners in the far picture
    ext('patrul_post', lambda v: pave(boxes((1.2, 0, -4.0, 6.8, 2.95, -.2), (.78, 2.95, -4.42, 7.22, 3.19, .22, 'flrtbd'), (1.7, 3.19, -.12, 6.3, 4.04, .12)), -7.2, -4.5, 7.2, 4.5), C1([4.0, 1.5, -2.1, 5.6, 3.0, 3.8], [4.0, .075, -2.0, 6.1, .15, 4.5], [4.0, 3.07, -2.1, 6.44, .24, 4.64], [4.0, 3.65, 0, 4.6, .8, .24], [-.15, .55, 3.3, .36, 1.1, .36], [-6.28, .48, 3.48, .1, .96, .1]))
    ext('shifoxona', lambda v: pave(boxes((-9, 0, -5.8, 9, 7.55, 3.2), (-2.85, 3.6, 3.2, -.15, 8.75, 3.62), (-3.5, 3.12, 3.2, .5, 3.3, 5.2, 'flrtbd')), -9.2, 3.2, 9.2, 6.5), C1([0, 3.78, -1.3, 18.0, 7.55, 9.0], [-.85, .15, -6.15, 1.9, .3, .7], [-1.5, 6.2, 3.4, 2.7, 5.1, .42], [-1.5, 3.21, 4.2, 4.0, .18, 2.0], [-1.5, .15, 4.0, 4.2, .3, 1.6], [-1.5, .075, 4.98, 3.2, .15, .36], *[[x, 1.7, 4.66, .12, 2.8, .12] for x in (.3, -3.3)], dict(kind='box', c=[-5.2, .07, 3.86], s=[3.25, .16, 1.2], roll=5.36)))
    return P


_cap = lambda r, h: [dict(kind='capsule', c=[0, h / 2, 0], s=[r, h])]
OWN = dict(chinar_a=_cap(.42, 5), chinar_b=_cap(.30, 4), poplar=_cap(.26, 5), pine=_cap(.24, 4), mulberry=_cap(.27, 3), bush=[], hedge_2m=[dict(kind='box', c=[0, .5, 0], s=[2.0, 1.0, .75])])       # built by make_trees.py
