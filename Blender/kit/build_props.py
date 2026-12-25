"""Street furniture (atlas 'props'): lamps, traffic lights, signs, bus stop, benches, fences, bins, billboards."""
import math, random
from build_lib import *
from registry import FR
ATLAS = None; GREEN = None
GREY, DARK, WHITE_, BLUE, GREENP, RED = paint(176, 180, 184), paint(66, 70, 76), paint(236, 236, 232), paint(48, 104, 150), paint(54, 108, 84), paint(180, 40, 40)


class P(Kit):
    def __init__(s, lod): super().__init__(ATLAS, lod); s.m.mat = 'props'
    def b(s, x0, y0, z0, x1, y1, z1, reg='paint', tint=WHITE, faces='flrtb', front=None, back=None, ao=1.0):
        """Box in world axes, front = +Z."""
        s.box(FR, -x1, y0, z0, -x0, y1, z1, reg, faces, tint, ao, front)
        if back and 'b' in faces: pass
    def face(s, x0, y0, x1, y1, z, reg, part=None, tint=WHITE, back=False, ao=1.0):
        """Upright picture facing +Z (or -Z)."""
        q = [(x1, y0, z), (x0, y0, z), (x0, y1, z), (x1, y1, z)] if not back else [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)]; s.plate([V(*p) for p in q], reg, part, tint, ao)
    def pole(s, prof, x=0, z=0, seg=8, reg='paint', tint=GREY, urep=1, smooth=True, ao=1.0): s.m.lathe((x, 0, z), prof, seg, s.R[reg], smooth=smooth, urep=urep, tint=tint, ao=ao)
    def bar(s, pts, r, seg=6, reg='paint', tint=GREY): s.m.tube([V(*p) for p in pts], r, seg, s.R[reg], tint=tint)


def lamp(lod, double):
    k = P(lod); h = 9.8 if double else 9.2; c = DARK if double else GREY; top = h - .45; seg = (8, 5, 4)[lod]
    k.pole([(.105, 0), (.105, 1.0), (.080, 1.12), (.048, top + .12)] if lod < 2 else [(.10, 0), (.048, top)], seg=seg, tint=c)
    if lod == 0: k.b(-.19, 0, -.19, .19, .035, .19, 'galv', faces='flrtb'); k.face(-.07, .35, .07, .85, .108, 'hatch', tint=c); k.pole([(.125, 0), (.125, .05)], tint=c); k.pole([(0.0, top + .20), (.05, top + .12)][::-1], tint=c)
    for s in (1, -1) if double else (1,):
        if lod < 2: k.bar([(0, top - .35, 0), (0, top + .04, s * .30), (0, top + .22, s * .85), (0, top + .30, s * 1.75)], .030, 6 if lod == 0 else 3, tint=c)
        else: k.b(-.03, top - .05, *sorted((0, s * 1.75))[:1], .03, top + .25, sorted((0, s * 1.75))[1], tint=c, faces='lr')
        if double and lod == 0: k.bar([(0, top - .95, 0), (0, top - .55, s * .42), (0, top + .12, s * .62)], .016, 4, tint=c)
        z0, z1 = sorted((s * 1.70, s * 2.42)); y = top + .24
        P_ = lambda x, yy, z: V(x, yy, z); k.under(-.15, z0, .15, z1, y, 'led'); k.b(-.15, y, z0, .15, y + (.09 if lod < 2 else .1), z1, 'paint', DARK if not double else c, 'flrtb')
    return k.m


def head(k, x, y, z, n=3, lod=0, yaw=0):
    """Traffic light housing, lens discs on the material 'lamp' (vertex colour says which lamp)."""
    w, h, dz = (.36, 1.02, .20) if n == 3 else (.30, .62, .17); reg = 'sig3' if n == 3 else 'sig2'; st = h / n; r = .122 if n == 3 else .102
    k.b(x - w / 2, y, z, x + w / 2, y + h, z + dz, 'cast', WHITE, 'lrtb' + ('' if lod == 2 else 'd'), ao=1.0); k.face(x - w / 2, y, x + w / 2, y + h, z + dz, reg)
    if n == 3 and lod < 2: k.b(x - w / 2 - .11, y - .11, z + .04, x + w / 2 + .11, y + h + .11, z + .055, 'cast', WHITE, 'fb'); 
    if n == 3 and lod == 0:
        for a, b, c, d in ((-w / 2 - .11, -.11, -w / 2 - .085, h + .11), (w / 2 + .085, -.11, w / 2 + .11, h + .11), (-w / 2 - .085, h + .085, w / 2 + .085, h + .11), (-w / 2 - .085, -.11, w / 2 + .085, -.085)): k.face(x + a, y + b, x + c, y + d, z + .058, 'paint', (0, 0, .5, .02), WHITE_)
    for i in range(n):
        cy = y + st * (i + .5); lamp_ = {3: ((0, 0, 1), (0, 1, 0), (1, 0, 0)), 2: ((0, 0, 1), (1, 0, 0))}[n][i]; sg = 14 if lod == 0 else 8 if lod == 1 else 4; zz = z + dz + .016; A = np.linspace(0, 2 * math.pi, sg + 1) + (math.pi / 4 if sg == 4 else 0); rr = r * (1.2 if sg == 4 else 1)
        k.m.add([(x, cy, zz)] + [(x - math.cos(a) * rr, cy + math.sin(a) * rr, zz) for a in A], [(.5, .5)] + [(.5 + math.cos(a) * .5, .5 + math.sin(a) * .5) for a in A], [(0, j + 2, j + 1) for j in range(sg)], [(0, 0, 1)] * (sg + 2), 'lamp', lamp_, 1.0)
        if lod == 0:                                         # visor: a short half tube, seen from both sides
            m = 6; B = np.linspace(math.radians(-15), math.radians(195), m + 1); R_ = r + .012; q = k.R['cast'].uv()
            for a, b in zip(B[:-1], B[1:]):
                pa, pb = (x - math.cos(a) * R_, cy + math.sin(a) * R_), (x - math.cos(b) * R_, cy + math.sin(b) * R_); la, lb = .06 + .12 * max(0, math.sin(a)), .06 + .12 * max(0, math.sin(b)); f0, f1, f2, f3 = (*pa, zz - .01), (*pb, zz - .01), (*pb, zz + lb), (*pa, zz + la); n_ = V(-(math.cos(a) + math.cos(b)) / 2, (math.sin(a) + math.sin(b)) / 2, 0); n_ = n_ / np.linalg.norm(n_)
                k.m.add([f0, f1, f2, f3], [(q[0], q[1]), (q[2], q[1]), (q[2], q[3]), (q[0], q[3])], [(0, 1, 2), (0, 2, 3)], [n_] * 4, 'props'); k.m.add([f0, f1, f2, f3], [(q[0], q[1]), (q[2], q[1]), (q[2], q[3]), (q[0], q[3])], [(0, 2, 1), (0, 3, 2)], [-n_] * 4, 'props', ao=.6)


def signal_vehicle(lod):
    k = P(lod); c = GREY; seg = (8, 5, 4)[lod]; k.pole([(.11, 0), (.11, .8), (.085, .9), (.07, 6.0)], seg=seg, tint=c)
    if lod == 0: k.b(-.2, 0, -.2, .2, .035, .2, 'galv'); k.face(-.07, .3, .07, .8, .114, 'hatch', tint=c); k.pole([(.075, 6.0), (0, 6.06)], tint=c)
    if lod < 2: k.bar([(0, 5.62, 0), (.8, 5.80, 0), (2.6, 5.98, 0), (4.95, 6.05, 0)], [.055, .05, .042, .034], 6 if lod == 0 else 4, tint=c)
    else: k.b(0, 5.85, -.035, 4.95, 6.0, .035, tint=c, faces='fbd')
    if lod == 0: k.bar([(0, 6.0, 0), (2.4, 6.0, 0)], .008, 3, 'cast'); [k.b(x - .02, 5.70 if x > 1 else 2.6, .05, x + .02, 6.0 if x > 1 else 3.6, .09, 'galv') for x in (4.8,)]; k.b(-.10, 2.75, .05, .10, 2.80, .10, 'galv'); k.b(-.10, 3.35, .05, .10, 3.40, .10, 'galv')
    head(k, 0, 2.55, .10, 3, lod); head(k, 4.8, 4.93, .06, 3, lod); return k.m


def signal_walk(lod):
    k = P(lod); k.pole([(.065, 0), (.05, 3.2)], seg=(8, 5, 4)[lod], tint=GREY)
    if lod == 0: k.b(-.12, 0, -.12, .12, .03, .12, 'galv'); k.pole([(.052, 3.2), (0, 3.25)], tint=GREY); k.b(-.05, 1.05, .05, .05, 1.25, .12, 'paint', paint(230, 190, 50)); k.face(-.03, 1.10, .03, 1.16, .123, 'refl')
    head(k, 0, 2.35, .06, 2, lod); return k.m


def sign(kind, lod):
    k = P(lod); H = 3.0; k.pole([(.030, 0), (.030, H)], seg=(7, 4, 3)[lod], tint=GREY)
    if lod == 0: k.pole([(.07, 0), (.07, .02), (.032, .05)], seg=8, tint=GREY); k.b(-.05, 2.40, .02, .05, 2.43, .045, 'galv'); k.b(-.05, 2.75, .02, .05, 2.78, .045, 'galv')
    z = .048
    if kind == 'cross': k.b(-.35, 2.27, z - .012, .35, 2.97, z, 'galv', faces='lrtdb'); k.face(-.35, 2.27, .35, 2.97, z + .001, 'cross')
    else:
        tri = kind == 'yield'; sg = 3 if tri else (22, 12, 8)[lod]; cy = 2.62; pts = [(-.40, 2.98), (.40, 2.98), (0, 2.98 - .693)] if tri else [(-math.cos(2 * math.pi * i / sg) * .35, cy + math.sin(2 * math.pi * i / sg) * .35) for i in range(sg)]
        r = k.R[kind]; f = lambda p: ((r.uv(.5 - p[0] / .8, (p[1] - 2.98 + .8) / .8, 1, 1)) if tri else r.uv(.5 - p[0] / .7, .5 + (p[1] - cy) / .7, 1, 1))[:2]; c = (sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts)); n = len(pts)
        k.m.add([(*c, z)] + [(*p, z) for p in pts], [f(c)] + [f(p) for p in pts], [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)], [(0, 0, 1)] * (n + 1), 'props'); g = k.R['galv'].uv(); k.m.add([(*c, z - .012)] + [(*p, z - .012) for p in pts], [((g[0] + g[2]) / 2, (g[1] + g[3]) / 2)] + [(g[0] + (g[2] - g[0]) * (p[0] + .5), g[1] + (g[3] - g[1]) * (p[1] - 2.1)) for p in pts], [(0, 1 + (i + 1) % n, 1 + i) for i in range(n)], [(0, 0, -1)] * (n + 1), 'props')
    k.m.orient(); return k.m


def bus_stop(lod):
    k = P(lod); w, d = 5.4, 2.0; c = DARK; z0 = -d / 2; X = (-2.5, -.85, .85, 2.5)
    k.b(-w / 2, 2.52, z0 - .05, w / 2, 2.70, z0 + d, 'paint', c, 'flrb'); zb_, zf_ = z0 - .05, z0 + d; k.plate([V(-w / 2, 2.70, zb_), V(w / 2, 2.70, zb_), V(w / 2, 2.855, zb_), V(-w / 2, 2.855, zb_)], 'paint', None, c); k.plate([V(w / 2, 2.70, zb_), V(w / 2, 2.70, zf_), V(w / 2, 2.71, zf_), V(w / 2, 2.855, zb_)], 'paint', None, c); k.plate([V(-w / 2, 2.70, zf_), V(-w / 2, 2.70, zb_), V(-w / 2, 2.855, zb_), V(-w / 2, 2.71, zf_)], 'paint', None, c); k.plate([V(w / 2, 2.70, z0 + d + .05), V(-w / 2, 2.70, z0 + d + .05), V(-w / 2, 2.86, z0 - .10), V(w / 2, 2.86, z0 - .10)], 'paint', (0, 0, 1, 1), BLUE); k.plate([V(w / 2, 2.52, z0 - .05), V(-w / 2, 2.52, z0 - .05), V(-w / 2, 2.52, z0 + d), V(w / 2, 2.52, z0 + d)], 'paint', (0, 0, 1, 1), WHITE_, .55)
    if lod == 2: k.face(-2.3, 2.42, 2.3, 2.86, z0 + d + .05, 'stop'); k.b(-2.55, 0, z0 + .05, 2.55, 2.5, z0 + .1, 'paint', paint(150, 170, 180), 'fb'); return k.m
    k.face(-2.3, 2.40, 2.3, 2.90, z0 + d + .06, 'stop'); k.b(-2.32, 2.39, z0 + d, 2.32, 2.91, z0 + d + .055, 'paint', DARK, 'lrtdb')
    for x in X: k.b(x - .04, 0, z0 + .02, x + .04, 2.54, z0 + .10, 'paint', c, 'flrb')
    for x in (X[0], X[3]): k.b(x - .04, 0, z0 + d - .45, x + .04, 2.54, z0 + d - .37, 'paint', c, 'flrb')
    # back wall: poster, timetable, painted panels
    glass = paint(150, 176, 188)
    for i, (a, b) in enumerate(zip(X[:-1], X[1:])): k.b(a + .05, .25, z0 + .05, b - .05, 2.3, z0 + .07, 'paint', glass, 'fbtd'); k.b(a + .04, 2.28, z0 + .03, b - .04, 2.34, z0 + .09, 'paint', c, 'fbtd') if lod == 0 else None
    k.face(X[1] - 1.42, .42, X[1] - .22, 2.18, z0 + .075, 'ad0'); k.face(X[3] - 1.42, .42, X[3] - .22, 2.18, z0 + .075, 'ad1'); k.face(X[3] - 1.42, .42, X[3] - .22, 2.18, z0 + .045, 'ad1', back=True); k.face(-.30, 1.05, .20, 1.92, z0 + .075, 'route')
    # side wall with poster
    for sx, reg in ((-1, 'ad1'), (1, 'ad0')):
        x = sx * 2.5; a, b = z0 + .14, z0 + 1.34
        for off, s_ in ((.02, 1), (-.02, -1)):
            q = [V(x + off, .42, a), V(x + off, .42, b), V(x + off, 2.18, b), V(x + off, 2.18, a)]; q = q if s_ > 0 else [q[1], q[0], q[3], q[2]]; k.plate(q, reg)
        k.b(x - .03, .36, a - .04, x + .03, .42, b + .04, 'paint', c, 'flrtd'); k.b(x - .03, 2.18, a - .04, x + .03, 2.24, b + .04, 'paint', c, 'flrtd'); k.b(x - .03, .36, b, x + .03, 2.24, b + .05, 'paint', c, 'flr')
    k.b(-1.9, .40, z0 + .22, 1.9, .45, z0 + .66, 'wood', faces='flrtd'); [k.b(x - .03, 0, z0 + .28, x + .03, .40, z0 + .60, 'cast', faces='flrb') for x in (-1.5, 0, 1.5)]
    if lod == 0: k.b(2.62, 0, z0 + d - .40, 2.68, 2.7, z0 + d - .34, 'paint', c, 'flrbt') if False else None
    return k.m


def bench(lod):
    k = P(lod); w = 1.9
    if lod == 2: k.b(-w / 2, .40, -.24, w / 2, .45, .24, 'wood', faces='flrt'); k.b(-w / 2, .5, -.30, w / 2, .88, -.27, 'wood', faces='fbt'); return k.m
    n = 4 if lod == 0 else 1; dz = .48 / n
    for i in range(n): z = -.22 + i * dz; k.b(-w / 2, .415, z, w / 2, .45, z + dz * (.80 if n > 1 else 1), 'wood', faces='flrtdb' if lod == 0 else 'flrtb')
    for i in range(3 if lod == 0 else 1): y = .54 + i * .125; zz = -.27 - i * .03; k.b(-w / 2, y, zz - .03, w / 2, y + (.095 if lod == 0 else .34), zz, 'wood', faces='flrtb')
    for x in (-.72, .72):
        k.b(x - .03, 0, .14, x + .03, .41, .20, 'cast', faces='flrb'); k.b(x - .03, 0, -.26, x + .03, .41, -.20, 'cast', faces='flrb'); k.b(x - .03, .37, -.26, x + .03, .415, .22, 'cast', faces='flrd')
        if lod == 0: k.m.quad(V(x + .03, .41, -.24), V(x + .03, .41, -.29), V(x + .03, .90, -.385), V(x + .03, .90, -.335), k.R['cast']); k.m.quad(V(x - .03, .41, -.29), V(x - .03, .41, -.24), V(x - .03, .90, -.335), V(x - .03, .90, -.385), k.R['cast']); k.m.quad(V(x - .03, .41, -.29), V(x + .03, .41, -.29), V(x + .03, .90, -.385), V(x - .03, .90, -.385), k.R['cast']) if False else k.m.quad(V(x - .03, .41, -.30), V(x + .03, .41, -.30), V(x + .03, .90, -.388), V(x - .03, .90, -.388), k.R['cast']); k.b(x - .035, .60, -.27, x + .035, .635, .24, 'cast', faces='flrtd'); k.b(x - .03, .43, .19, x + .03, .62, .24, 'cast', faces='flrb')
    return k.m


def bin_(lod):
    k = P(lod); s = (12, 7, 5)[lod]; k.pole([(.19, .06), (.23, .80), (.25, .82), (.25, .88), (.20, .89)], seg=s, reg='urn', tint=WHITE); k.m.disc((0, .87, 0), .235, s, k.R['cast'], ao=.5)
    if lod == 0: k.pole([(.12, 0), (.12, .08)], seg=8, reg='cast', tint=WHITE); [k.b(x - .02, .5, -.02, x + .02, 1.05, .02, 'cast') for x in (-.265, .265)]; k.b(-.28, 1.02, -.02, .28, 1.05, .02, 'cast', faces='flrtbd')
    return k.m


def billboard(lod, v=0):
    k = P(lod); w, h = 6.4, 3.2; y = 5.1; k.pole([(.24, 0), (.24, .5), (.19, .6), (.17, y + .4)], seg=(10, 6, 4)[lod], tint=GREY)
    k.b(-w / 2, y, -.17, w / 2, y + h, .17, 'paint', GREY, 'lrtd'); a, b = f'bb{v + 1}', f'bb{(v + 1) % 4 + 1}'; k.face(-w / 2, y, w / 2, y + h, .17, a); k.face(-w / 2, y, w / 2, y + h, -.17, b, back=True)
    if lod == 0:
        k.b(-.45, 0, -.45, .45, .12, .45, 'conc', faces='flrtb'); k.b(-w / 2, y - .10, .17, w / 2, y - .06, .46, 'galv', faces='flrtd')
        for x in (-2.2, 0, 2.2): k.bar([(x, y - .08, .15), (x, y - .22, .52), (x, y - .05, .66)], .018, 4, tint=DARK); k.b(x - .16, y - .06, .58, x + .16, y + .04, .68, 'cast', faces='flrtbd')
        for x in (-2.6, 2.6): k.b(x - .05, y + .2, -.10, x + .05, y + .3, .1, 'galv', faces='d')
    return k.m


def fence(lod, c=GREENP):
    k = P(lod); w, h = 3.0, 1.12; post = lambda x: k.b(x - .03, 0, -.03, x + .03, h + .03, .03, 'paint', c, 'flrbt' if lod == 0 else 'flrb')
    for x in ((-w / 2 + .03, 0, w / 2 - .03) if lod < 2 else (-w / 2 + .03, w / 2 - .03)): post(x)
    for y in ((.14, .30, .92, 1.06) if lod == 0 else (.18, 1.02)): k.b(-w / 2, y, -.015, w / 2, y + .035, .015, 'paint', c, 'ftb' if lod else 'ftbd')
    n = {0: 24, 1: 14, 2: 8}[lod]
    for i in range(1, n):
        x = -w / 2 + w * i / n; r = {0: .009, 1: .012, 2: .017}[lod]; k.b(x - r, .16, -r if lod == 0 else -.002, x + r, 1.06, r if lod == 0 else .002, 'paint', c, 'flrb' if lod == 0 else 'fb')
    if lod == 0:                                             # row of diamonds on top and in the middle of each half
        for i in range(12): x = -w / 2 + .125 + i * .25; q = [V(x, 1.06, .012), V(x - .07, .99, .012), V(x, .94, .012), V(x + .07, .99, .012)]; [k.m.quad(V(a[0], a[1] - .01, z_), V(b_[0], b_[1] - .01, z_), V(b_[0], b_[1] + .01, z_), V(a[0], a[1] + .01, z_), k.R['paint'], uv=k.R['paint'].uv(0, 0, .1, .02), tint=paint(214, 190, 90)) for l, r_, z_ in ((q[3], q[1], .016), (q[1], q[3], -.016)) for a, b_ in ((l, q[2]), (q[2], r_), (l, q[0]), (q[0], r_))]
        for x in (-.75, .75): ring3(k, x, .60, .17, .014, paint(214, 190, 90))
    return k.m


def ring3(k, x, y, r, t, tint, n=14):
    for i in range(n):
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; P_ = lambda q, rr, z: V(x - math.cos(q) * rr, y + math.sin(q) * rr, z); uv = k.R['paint'].uv(0, 0, .08, .02)
        k.m.quad(P_(b, r - t, .02), P_(a, r - t, .02), P_(a, r + t, .02), P_(b, r + t, .02), k.R['paint'], uv=uv, tint=tint, nrm=V(0, 0, 1)); k.m.quad(P_(a, r - t, -.02), P_(b, r - t, -.02), P_(b, r + t, -.02), P_(a, r + t, -.02), k.R['paint'], uv=uv, tint=tint, nrm=V(0, 0, -1))


def guardrail(lod):
    k = P(lod); w = 4.0; r = k.R['wbeam']; ys = [.45, .47, .51, .545, .58, .61, .64, .675, .71, .76, .78]; zs = [.03, .05, .11, .11, .05, .03, .05, .11, .11, .05, .03]
    if lod == 2: k.face(-w / 2, .45, w / 2, .78, .09, 'wbeam'); k.face(-w / 2, .45, w / 2, .78, .05, 'galv', (0, 0, 1, .33), back=True); [k.b(x - .05, 0, -.10, x + .05, .72, .03, 'galv', faces='flrb') for x in (-1, 1)]; return k.m
    idx = range(len(ys) - 1) if lod == 0 else None; pr = list(zip(ys, zs)) if lod == 0 else [(.45, .03), (.525, .11), (.61, .03), (.695, .11), (.78, .03)]
    for (y0, z0), (y1, z1) in zip(pr[:-1], pr[1:]):
        q = r.uvm(0, y0 - .45, 4, y1 - .45); k.m.quad(V(w / 2, y0, z0), V(-w / 2, y0, z0), V(-w / 2, y1, z1), V(w / 2, y1, z1), r, uv=q); g = k.R['galv'].uvm(0, 0, 1, .1); k.m.quad(V(-w / 2, y0, z0 - .006), V(w / 2, y0, z0 - .006), V(w / 2, y1, z1 - .006), V(-w / 2, y1, z1 - .006), r, uv=g, ao=.8)
    for x in (-1, 1): k.b(x - .055, 0, -.16, x + .055, .74, -.03, 'galv', faces='flrbt'); k.b(x - .05, .52, -.03, x + .05, .70, .04, 'galv', faces='lrtd')
    return k.m


def bollard(lod):
    k = P(lod); s = (10, 6, 4)[lod]; c = paint(58, 60, 64); k.pole([(.12, 0), (.12, .06), (.085, .10), (.075, .76), (.09, .80), (.09, .86), (.05, .93), (0, .95)] if lod == 0 else [(.10, 0), (.08, .82), (0, .95)], seg=s, tint=c)
    if lod < 2: k.pole([(.078, .60), (.078, .70)], seg=s, tint=WHITE_)
    return k.m


def utility_pole(lod):
    k = P(lod); s = (8, 5, 4)[lod]
    for a, b in ((0, 1.9), (1.9, 3.8), (3.8, 5.7), (5.7, 7.4), (7.4, 8.8)) if lod == 0 else ((0, 8.8),): f = lambda y: .175 - .075 * y / 8.8; k.pole([(f(a), a), (f(b), b)], seg=s, reg='conc', tint=WHITE, ao=(1.0))
    if lod == 0: k.m.disc((0, 8.8, 0), .10, 8, k.R['conc'])
    for y, w in ((8.35, .92), (7.65, .70)):
        k.b(-w, y, -.13 if lod == 0 else -.04, w, y + .07, -.06 if lod == 0 else .04, 'galv', faces='flrtbd' if lod == 0 else 'fb')
        if lod < 2:
            for x in (-w + .06, -w * .42, w * .42, w - .06): k.m.lathe((x, y + .07, -.095), [(.012, .0), (.05, .07), (.045, .14), (0, .20)] if lod == 0 else [(.045, 0), (.04, .18)], 5 if lod == 0 else 3, k.R['paint'], tint=paint(236, 236, 230) if y > 8 else paint(96, 60, 44))
    if lod < 2: k.bar([(0, 6.6, .10), (0, 6.95, .7), (0, 7.0, 1.15)], .024, 5 if lod == 0 else 3, tint=GREY); k.b(-.11, 6.93, 1.05, .11, 7.05, 1.52, 'paint', GREY, 'flrtb'); k.under(-.11, 1.05, .11, 1.52, 6.93, 'led'); k.b(-.12, 1.6, .15, .12, 1.95, .28, 'paint', GREY)
    return k.m


def flower_bed(lod):
    k = P(lod); w, d, h = 3.0, 1.45, .42; k.b(-w / 2, 0, -d / 2, w / 2, h, d / 2, 'granite', faces='flrb', ao=1.0); t = .12
    for a in ((-w / 2 - .03, d / 2 - t, w / 2 + .03, d / 2 + .03), (-w / 2 - .03, -d / 2 - .03, w / 2 + .03, -d / 2 + t), (-w / 2 - .03, -d / 2 + t, -w / 2 + t, d / 2 - t), (w / 2 - t, -d / 2 + t, w / 2 + .03, d / 2 - t)): k.b(a[0], h, a[1], a[2], h + .05, a[3], 'granite', faces='flrtb' if lod == 0 else 'flrt', tint=paint(250, 246, 240))
    k.plate([V(w / 2 - t, h - .02, d / 2 - t), V(-w / 2 + t, h - .02, d / 2 - t), V(-w / 2 + t, h - .02, -d / 2 + t), V(w / 2 - t, h - .02, -d / 2 + t)], 'soil', (0, 0, 1, 1), WHITE, .7)
    G = GREEN['flowers']; rows = {0: (-.48, -.25, 0, .25, .48), 1: (-.4, 0, .4), 2: (0,)}[lod]; H = .46
    for i, z in enumerate(rows):
        for j in range(2):
            a, b = (w / 2 - t) * (1 - j), (w / 2 - t) * (-j); q = G.uv(); f = (i + j) % 2; uv = (q[2], q[1], q[0], q[3]) if f else q; tilt = .10; k.m.quad(V(a, h - .04, z), V(b, h - .04, z), V(b, h + H, z - tilt), V(a, h + H, z - tilt), G, uv=uv, nrm=[V(0, .7, .7)] * 2 + [V(0, 1, .2)] * 2, ao=(.55, .55, 1, 1))
    if lod < 2:
        for i in range(4 if lod == 0 else 2): x = -1.2 + i * (.8 if lod == 0 else 2.0); q = G.uv(.1, 0, .9, 1); k.m.quad(V(x, h - .04, .58), V(x + .1, h - .04, -.58), V(x + .1, h + H, -.58), V(x, h + H, .58), G, uv=q, nrm=[V(.5, .8, 0)] * 4, ao=(.55, .55, 1, 1))
        k.plate([V(w / 2 - t, h + .16, d / 2 - t - .04), V(-w / 2 + t, h + .16, d / 2 - t - .04), V(-w / 2 + t, h + .16, -d / 2 + t + .04), V(w / 2 - t, h + .16, -d / 2 + t + .04)], 'soil', (0, 0, 1, 1), paint(110, 130, 70), .7) if False else None
        g2 = GREEN['hedge']; q = g2.uv(0, .15, 1, .8); k.m.quad(V(w / 2 - t, h + .15, d / 2 - t - .02), V(-w / 2 + t, h + .15, d / 2 - t - .02), V(-w / 2 + t, h + .15, -d / 2 + t + .02), V(w / 2 - t, h + .15, -d / 2 + t + .02), g2, uv=q, ao=.75)
    return k.m


def container_bins(lod):
    k = P(lod); w, d = 4.4, 1.9; k.b(-w / 2, 0, -d / 2, w / 2, .06, d / 2, 'conc', faces='flrt'); tin = paint(120, 150, 130); H = 1.75
    for x0, z0, x1, z1 in ((-w / 2 + .02, -d / 2 + .02, w / 2 - .02, -d / 2 + .05),): k.b(x0, .1, z0, x1, H, z1, 'tin', tin, 'fbt')
    for x in (-w / 2 + .02, w / 2 - .05): k.b(x, .1, -d / 2 + .05, x + .03, H, d / 2 - .3, 'tin', tin, 'flrt')
    if lod < 2:
        for x in (-w / 2, -.03, w / 2 - .06): k.b(x, 0, -d / 2, x + .06, H + .06, -d / 2 + .06, 'galv', faces='flrtb')
        for x in (-w / 2, w / 2 - .06): k.b(x, 0, d / 2 - .34, x + .06, H + .06, d / 2 - .28, 'galv', faces='flrtb')
    for i, x in enumerate((-1.36, 0, 1.36)):
        z0, z1 = -.62 + .05 * i, .30 + .05 * i; a, b = x - .58, x + .58; k.face(a, .06, b, 1.30, z1, 'contf'); y = 1.30
        k.plate([V(b, .06, z0), V(b, .06, z1), V(b, y, z1), V(b, y, z0)], 'conts'); k.plate([V(a, .06, z1), V(a, .06, z0), V(a, y, z0), V(a, y, z1)], 'conts'); open_ = i == 1 and lod == 0
        if open_: k.plate([V(b, y - .12, z1 - .03), V(a, y - .12, z1 - .03), V(a, y - .12, z0), V(b, y - .12, z0)], 'bag'); k.plate([V(b, y, z0), V(a, y, z0), V(a, y + .55, z0 - .12), V(b, y + .55, z0 - .12)], 'contt'); [k.b(x + q - .2, y - .16, z0 + .2 + abs(q) * .5, x + q + .2, y + .08 + q * .3, z0 + .62, 'bag', paint(90, 110, 150) if q > 0 else WHITE, 'flrtb') for q in (-.25, .22)]
        else: k.plate([V(b, y, z1), V(a, y, z1), V(a, y + .10, z0), V(b, y + .10, z0)], 'contt'); k.b(a, y - .02, z0, b, y, z1 + .03, 'contt', faces='flr')
    if lod == 0: k.b(1.75, .06, .35, 2.05, .40, .70, 'bag', faces='flrtb'); k.b(-2.0, .06, .42, -1.62, .34, .74, 'bag', paint(120, 130, 160), 'flrtb')
    return k.m


cap = lambda r, h, x=0.0, z=0.0, y=0.0: dict(kind='capsule', c=[x, y + h / 2, z], s=[r, h])
PROPS = dict(
    lamp_single=(lambda l, v: lamp(l, False), 1, [cap(.13, 9.0)]), lamp_double=(lambda l, v: lamp(l, True), 1, [cap(.13, 9.6)]), signal_vehicle=(lambda l, v: signal_vehicle(l), 1, [cap(.13, 6.0)]), signal_walk=(lambda l, v: signal_walk(l), 1, [cap(.08, 3.2)]),
    bus_stop=(lambda l, v: bus_stop(l), 1, [[0, 1.3, -.92, 5.1, 2.6, .12], [-2.5, 1.3, -.25, .1, 2.6, 1.3], [2.5, 1.3, -.25, .1, 2.6, 1.3], [0, 2.68, 0, 5.4, .3, 2.1], [0, .22, -.56, 3.8, .45, .45]]), bench=(lambda l, v: bench(l), 1, [[0, .23, -.02, 1.9, .46, .5], [0, .66, -.31, 1.9, .5, .12]]), bin=(lambda l, v: bin_(l), 1, [cap(.25, 1.0)]),
    billboard=(billboard, 4, [cap(.24, 5.4), [0, 6.7, 0, 6.4, 3.2, .4]]), fence_3m=(lambda l, v: fence(l, [GREENP, DARK, WHITE_][v]), 3, [[0, .56, 0, 3.0, 1.12, .08]]), guardrail_4m=(lambda l, v: guardrail(l), 1, [[0, .4, -.02, 4.0, .8, .24]]), bollard=(lambda l, v: bollard(l), 1, [cap(.11, .95)]), utility_pole=(lambda l, v: utility_pole(l), 1, [cap(.17, 8.8)]),
    sign_crosswalk=(lambda l, v: sign('cross', l), 1, [cap(.05, 3.0)]), sign_speed60=(lambda l, v: sign('speed', l), 1, [cap(.05, 3.0)]), sign_give_way=(lambda l, v: sign('yield', l), 1, [cap(.05, 3.0)]), sign_no_entry=(lambda l, v: sign('noentry', l), 1, [cap(.05, 3.0)]),
    flower_bed=(lambda l, v: flower_bed(l), 1, [[0, .25, 0, 3.0, .5, 1.45]]), container_bins=(lambda l, v: container_bins(l), 1, [[0, .9, -.92, 4.4, 1.8, .1], [-2.18, .9, -.1, .08, 1.8, 1.7], [2.18, .9, -.1, .08, 1.8, 1.7], [0, .68, -.15, 3.95, 1.36, 1.0]]))
