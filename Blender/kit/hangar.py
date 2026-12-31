"""The player's own hangar: a steel hall of 66 x 32 m for three jets and six cars, with its doors.
    python3 -I hangar.py <folder>      writes hangar.bytes, jet_door.bytes and car_door.bytes (KitMeshFile reads them, material Kit_props)
Axes: x right, y up, z towards the runway. The jets stand at x -8.25, 8.25 and 24.75 with the nose to the doors (z = +16),
the cars at the left end (x < -16.5), side by side, with their own door in the back wall."""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_lib import *
from kmesh import Region

# Places of the parts in Kit_props_A.png, measured in the picture itself: the sheet was packed before its last shop signs were swapped,
# so sheet_props.py would pack it differently today. name: x, y, width, height in pixels, width and height in metres.
PLACES = dict(tin=(1521, 1385, 216, 130, 3, 1.8), galv=(892, 1386, 128, 128, 1, 1), paint=(1896, 1385, 128, 128, 1, 1), conc=(576, 574, 110, 220, 1, 2), yard=(576, 338, 224, 224, 3.5, 3.5),
              rollup=(748, 1835, 252, 36, 3.5, .5), led=(186, 1237, 60, 144, .3, .72), shelf=(186, 1054, 216, 171, 2.4, 1.9), toolb=(1070, 1385, 220, 132, 2, 1.2), tyres=(298, 1521, 79, 79, .62, .62),
              tyre=(1618, 1837, 128, 28, 1, .22), cast=(1926, 1618, 64, 64, .5, .5), sf_door=(290, 826, 120, 216, 1.5, 2.7), stucco=(1632, 1001, 192, 192, 3, 3), roofb=(1302, 1388, 120, 120, 3, 3), wood_p=(1302, 1520, 180, 90, 2, 1))


class Sheet:
    name = 'props'
    reg = {n: Region(n, 'props', 2048, *q) for n, q in PLACES.items()}


W, D, EAVE, RIDGE = 66.0, 32.0, 9.6, 12.4                # the hall
HW, HD, WALL = W / 2, D / 2, .3
JET0, BAY_W, DOOR = -16.5, 16.5, 8.2                     # the doors for the jets start here, their width and height
CAR0, CAR1, CARH = -25.2, -19.6, 4.2                     # the opening for cars in the back wall
STANDS = [JET0 + BAY_W * (i + .5) for i in range(3)]
CARS = [-12.9 + 4.2 * i for i in range(6)]               # z of the car places, nose towards +x
SHELL, GRAPH, LIGHT, SUN, LINE, GLASS = paint(238, 236, 230), paint(70, 74, 84), paint(222, 224, 226), paint(255, 122, 44), paint(250, 196, 40), paint(196, 222, 236)


def kit(lod): k = Kit(Sheet, lod); k.m.mat = 'props'; k.split = 0; return k


def sheet(k, fr, x0, y0, x1, y1, tint, z=0.0, ao=1.0, w=7.0, h=1.0, reg='rollup', upright=False):
    """Ribbed steel sheets. w along the ribs, h across them. upright: the ribs run up. ao: one number or (below, above)."""
    r = k.R[reg]; u0, v0, u1, v1 = r.uv(); a = (ao, ao) if np.isscalar(ao) else ao; X, Y = x1 - x0, y1 - y0
    nx, ny = (max(1, round(X / h)), max(1, round(Y / w))) if upright else (max(1, round(X / w)), max(1, round(Y / h)))
    A = lambda f: a[0] + (a[1] - a[0]) * f; P = fr.at
    for i in range(nx):
        for j in range(ny):
            b, c, d, e = x0 + X * i / nx, x0 + X * (i + 1) / nx, y0 + Y * j / ny, y0 + Y * (j + 1) / ny; lo, hi = A(j / ny), A((j + 1) / ny)
            uv = [(u0, v0), (u0, v1), (u1, v1), (u1, v0)] if upright else [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
            k.m.quad(P(b, d, z), P(c, d, z), P(c, e, z), P(b, e, z), r, uv=uv, tint=tint, ao=(lo, lo, hi, hi))


def slab(k, x0, z0, x1, z1, y, reg, tint=WHITE, ao=1.0, nx=1, nz=1):
    """Flat piece seen from above, in nx x nz whole pictures. ao: one number or f(x, z)."""
    r = k.R[reg]; f = ao if callable(ao) else (lambda x, z: ao)
    for i in range(nx):
        for j in range(nz):
            a, b, c, d = x0 + (x1 - x0) * i / nx, x0 + (x1 - x0) * (i + 1) / nx, z0 + (z1 - z0) * j / nz, z0 + (z1 - z0) * (j + 1) / nz
            k.m.quad((b, y, d), (a, y, d), (a, y, c), (b, y, c), r, uv=r.uv(), tint=tint, ao=(f(b, d), f(a, d), f(a, c), f(b, c)))


def mark(k, x0, z0, x1, z1, tint=LINE, y=.032): r = k.R['paint']; k.m.quad((x1, y, z1), (x0, y, z1), (x0, y, z0), (x1, y, z0), r, uv=r.uv(.2, .3, .6, .7), tint=tint, ao=.95)


# Numbers as stencils: seven bars, read from below (towards -v)
BARS = {1: 'bc', 2: 'abged', 3: 'abgcd', 4: 'fgbc', 5: 'afgcd', 6: 'afgedc'}
def number(k, n, x, z, s, ax, ay, tint=LINE, y=.034):
    """Digit n on the floor, s metres high. ax, ay: directions (x, z) of its right and up."""
    w, t = s * .52, s * .13; h = s / 2; g = t * .3
    R = dict(a=(g, s - t, w - g, s), d=(g, 0, w - g, t), g=(g, h - t / 2, w - g, h + t / 2), f=(0, h + g, t, s - g), b=(w - t, h + g, w, s - g), e=(0, g, t, h - g), c=(w - t, g, w, h - g)); r = k.R['paint']
    p = lambda u, v: (x + ax[0] * (u - w / 2) + ay[0] * (v - h), y, z + ax[1] * (u - w / 2) + ay[1] * (v - h))
    for q in BARS[n]: a, b, c, d = R[q]; k.m.quad(p(a, b), p(c, b), p(c, d), p(a, d), r, uv=r.uv(.2, .3, .6, .7), nrm=np.array([0, 1.0, 0]), tint=tint, ao=.95)


def beam(k, a, b, w, h, tint, ao=.7, faces='lrd', up=(0, 1, 0)):
    """Bar from a to b, w wide and h high, with the wanted sides (l, r, d below, t above)."""
    a, b, up = V(*a), V(*b), V(*up); d = b - a; L = np.linalg.norm(d); d /= L; s = np.cross(up, d); s /= np.linalg.norm(s); u = np.cross(d, s); r = k.R['galv']; q = r.uv(0, 0, 1, min(1, h)); s, u = s * w / 2, u * h / 2
    f = dict(l=(-s - u, -s + u, -s), r=(s - u, s + u, s), d=(-s - u, s - u, -u), t=(-s + u, s + u, u))
    for c in faces: p0, p1, n = f[c]; k.m.quad(a + p0, b + p0, b + p1, a + p1, r, uv=q, nrm=n / np.linalg.norm(n), tint=tint, ao=ao)


def roof_y(z, over=0.0): return RIDGE + over - (RIDGE - EAVE) * abs(z) / HD


def outside(k):
    """Shell seen from outside: walls on a concrete foot, light band under the eaves, roof with light strips."""
    L0 = k.lod == 0; far = k.lod == 2; e = .45
    F, B, R_, L_ = front(W, D), back(W, D), right(W, D), left(W, D); X = lambda x: HW - x       # x in the front frame for a world x
    w, h = (7.0, 1.0) if L0 else (13.0, 2.4) if not far else (33, 9)
    foot = 1.0; b0, b1 = 6.9, 8.5                       # concrete foot, light band
    def wall(fr, x0, x1, band=True, y0=0.0):
        y = y0
        if y0 < foot and not far: n = max(1, round((x1 - x0) / (2.0 if L0 else 9.0))); [k.plate((fr.at(x0 + (x1 - x0) * i / n, y0, .06), fr.at(x0 + (x1 - x0) * (i + 1) / n, y0, .06), fr.at(x0 + (x1 - x0) * (i + 1) / n, foot, .06), fr.at(x0 + (x1 - x0) * i / n, foot, .06)), 'conc', (0, 0, 1, 1), WHITE, (.8, .8, 1, 1)) for i in range(n)]; y = foot
        if L0 and y == foot: k.plate((fr.at(x0, foot, .06), fr.at(x1, foot, .06), fr.at(x1, foot, 0), fr.at(x0, foot, 0)), 'conc', (0, 0, 1, .1))
        if band and not far:
            sheet(k, fr, x0, y, x1, b0, SHELL, w=w, h=h); n = max(1, round((x1 - x0) / (2.75 if L0 else 16))); k.plate((fr.at(x0, b0, 0), fr.at(x1, b0, 0), fr.at(x1, b1, 0), fr.at(x0, b1, 0)), 'paint', (.1, .1, .9, .5), GLASS)
            if L0: [k.box(fr, x0 + (x1 - x0) * i / n - .05, b0, 0, x0 + (x1 - x0) * i / n + .05, b1, .06, 'galv', 'flr', LIGHT) for i in range(n + 1)]; k.box(fr, x0, b0 - .06, 0, x1, b0 + .06, .08, 'galv', 'ftd', LIGHT); k.box(fr, x0, b1 - .06, 0, x1, b1 + .06, .08, 'galv', 'ftd', LIGHT)
            sheet(k, fr, x0, b1, x1, EAVE, SHELL, w=w, h=h)
        else: sheet(k, fr, x0, y, x1, EAVE, SHELL, w=w, h=h)
    # front: the closed part at the cars, the beam over the doors
    wall(F, X(JET0) + .0, W, band=False)
    G = GRAPH; k.m.quad(F.at(0, DOOR, .12), F.at(X(JET0), DOOR, .12), F.at(X(JET0), EAVE, .12), F.at(0, EAVE, .12), k.R['paint'], uv=k.R['paint'].uv(.1, .3, .9, .6), tint=G)
    if not far: k.plate((F.at(0, DOOR, -.5), F.at(X(JET0), DOOR, -.5), F.at(X(JET0), DOOR, .12), F.at(0, DOOR, .12)), 'paint', (.1, .1, .9, .4), G, .45); k.box(F, 0, DOOR - .02, .12, X(JET0), DOOR + .14, .18, 'paint', 'ftd', SUN)
    # back with the car door, sides with their gables
    c0, c1 = CAR0 + HW, CAR1 + HW
    if far: wall(B, 0, W)
    else:
        n = 1 if not L0 else 2; wall(B, 0, c0); wall(B, c1, W); wall(B, c0, c1, y0=CARH) if not L0 else (sheet(k, B, c0, CARH, c1, b0, SHELL, w=w, h=h), k.plate((B.at(c0, b0, 0), B.at(c1, b0, 0), B.at(c1, b1, 0), B.at(c0, b1, 0)), 'paint', (.1, .1, .9, .5), GLASS), sheet(k, B, c0, b1, c1, EAVE, SHELL, w=w, h=h))
        for x0, x1 in ((c0 - .35, c0), (c1, c1 + .35)): k.box(B, x0, 0, -WALL, x1, CARH + .35, .16, 'paint', 'flr', G)
        k.box(B, c0 - .35, CARH, -WALL, c1 + .35, CARH + .35, .16, 'paint', 'ftd', G)
    for fr in (R_, L_):
        wall(fr, 0, D); r = k.R['rollup']; top = RIDGE; n = 4 if L0 else 1
        for i in range(n * 2):                                                      # gable in strips
            a, b = D * i / (n * 2), D * (i + 1) / (n * 2); ha, hb = roof_y(a - HD), roof_y(b - HD); q = r.uv(0, 0, 1, 1); k.m.quad(fr.at(a, EAVE), fr.at(b, EAVE), fr.at(b, hb), fr.at(a, ha), k.R['paint'], uv=k.R['paint'].uv(.1, .1, .6, .5), tint=SHELL)
    if not far:                                                                     # corner posts
        for x in (-HW, HW):
            for z in (-HD, HD): k.box(ground(x, 0, z), -.28, 0, -.28, .28, EAVE + .05, .28, 'paint', 'flrb', G)
        k.box(F, X(JET0) - .3, 0, -.4, X(JET0) + .3, EAVE, .2, 'paint', 'flrb', G)
    # roof: ribs down the slope, a light strip over every second frame
    sl = math.hypot(HD + e, RIDGE - EAVE); up = np.array([0, HD, RIDGE - EAVE]) / math.hypot(HD, RIDGE - EAVE); x0, x1 = -HW - e, HW + e; low = roof_y(HD + e, .18)
    strips = [-24.75, -8.25, 8.25, 24.75] if not far else []
    for s in (1, -1):
        fr = Frame((x1 if s > 0 else x0, low, s * (HD + e)), (-s, 0, 0), (0, (RIDGE + .18 - low) / sl, -s * (HD + e) / sl), (0, up[1], s * up[2])); T_ = x1 - x0; xs = [0.0]
        for q in sorted((x1 - q if s > 0 else q - x0) for q in strips): xs += [q - .8, q + .8]
        xs.append(T_)
        for i in range(len(xs) - 1):
            a, b = xs[i], xs[i + 1]
            if i % 2 == 0: sheet(k, fr, a, 0, b, sl, LIGHT, w=8.2 if L0 else 17, h=1.6 if L0 else 5.0 if not far else 33, upright=True)
            else:
                sheet(k, fr, a, 0, b, 2.6, LIGHT, w=8.2, h=1.6, upright=True); sheet(k, fr, a, sl - 1.6, b, sl, LIGHT, w=8.2, h=1.6, upright=True); r = k.R['paint']; n = 3 if L0 else 1
                for j in range(n): c, d = 2.6 + (sl - 4.2) * j / n, 2.6 + (sl - 4.2) * (j + 1) / n; k.m.quad(fr.at(a, c), fr.at(b, c), fr.at(b, d), fr.at(a, d), r, uv=r.uv(.1, .1, .4, .9), tint=GLASS)
                if L0: [k.box(fr, a, 2.6 + (sl - 4.2) * j / n - .05, 0, b, 2.6 + (sl - 4.2) * j / n + .05, .05, 'galv', 'ftd', LIGHT) for j in range(n + 1)]
        # edge of the roof: gutter with an orange line
        E_ = front(x1 - x0, 2 * (HD + e), 0, 0, 0) if s > 0 else back(x1 - x0, 2 * (HD + e), 0, 0, 0)
        k.m.quad(E_.at(0, low - .32), E_.at(T_, low - .32), E_.at(T_, low), E_.at(0, low), k.R['paint'], uv=k.R['paint'].uv(.1, .3, .9, .5), tint=SUN if s > 0 else G)
        if not far: k.m.quad(E_.at(0, low - .32, -e), E_.at(T_, low - .32, -e), E_.at(T_, low - .32), E_.at(0, low - .32), k.R['paint'], uv=k.R['paint'].uv(.1, .3, .9, .5), tint=G, ao=.5)
    for s in (1, -1):                                                               # boards of the gables
        fr = right(2 * (HW + e), 2 * (HD + e), 0, 0, 0) if s > 0 else left(2 * (HW + e), 2 * (HD + e), 0, 0, 0); T2 = 2 * (HD + e)
        for a, b in ((0, T2 / 2), (T2 / 2, T2)): ya, yb = (roof_y(q - HD - e, .18) for q in (a, b)); k.m.quad(fr.at(a, ya - .34), fr.at(b, yb - .34), fr.at(b, yb), fr.at(a, ya), k.R['paint'], uv=k.R['paint'].uv(.1, .3, .9, .5), tint=G)
    if L0:
        k.box(ground(0, RIDGE + .10, 0), -HW - e, 0, -.35, HW + e, .16, .35, 'galv', 'flrtb', LIGHT)        # ridge cap, turning vents
        for x in (-27, -9, 9, 27): k.m.lathe((x, RIDGE + .24, 0), [(.32, 0), (.32, .25), (.55, .45), (.55, .75), (.34, .98), (0, 1.06)], 10, k.R['galv'], mat='props', tint=LIGHT)
        # little door for people with a roof, lamps, bollards, pipes
        x = X(-29.3); cell(k, F, x - .75, .0, 1.5, 2.7, 'sf_door', WHITE, z=.12); k.box(F, x - 1.1, 2.75, 0, x + 1.1, 2.87, 1.15, 'paint', 'flrtd', SUN); k.box(F, x - 1.0, 0, 0, x + 1.0, .06, 1.3, 'conc', 'flrt')
        for q in [X(v) for v in (0, 16.5)] + [X(JET0) + 8.2]: lamp(k, F, q, DOOR + .55 if q < X(JET0) else 6.2)
        lamp(k, B, (c0 + c1) / 2, CARH + .8)
        for fr, xs in ((F, (X(JET0) + 1.0, .1)), (B, (c0 - .9, c1 + .9))):
            for q in xs: c = fr.at(q, 0, .95); k.m.lathe(c, [(.11, 0), (.11, .95), (.07, 1.04), (0, 1.07)], 8, k.R['paint'], mat='props', tint=LINE); k.m.lathe(c, [(.114, .55), (.114, .75)], 8, k.R['cast'], mat='props')
        for fr, xs in ((F, (X(JET0) + .55, W - .5)), (B, (.5, 22, 44, W - .5))): [k.box(fr, q - .07, 0, .06, q + .07, low - .3, .2, 'galv', 'flr', LIGHT) for q in xs]
        k.box(B, 40, .0, .06, 41.6, 1.5, .9, 'paint', 'flrt', paint(196, 200, 204)); k.box(B, 40.1, .2, .9, 41.5, 1.3, .92, 'rollup', 'f', LIGHT); k.box(B, 47, 1.0, .06, 47.9, 2.2, .3, 'paint', 'flrtd', paint(150, 156, 164))


def lamp(k, fr, x, y): k.box(fr, x - .25, y, .12, x + .25, y + .22, .5, 'cast', 'flrt'); k.box(fr, x - .2, y - .03, .15, x + .2, y, .46, 'led', 'flrd', paint(255, 246, 224))


def inside(k):
    """What one sees through the open doors and when standing in it."""
    t = WALL; hw, hd = HW - t, HD - t; deep = lambda x, z: .62 + .33 * max(0.0, min(1.0, (z + hd) / (2 * hd))) ** .8
    slab(k, -hw, -hd, hw, HD, .02, 'yard', paint(228, 230, 232), deep, 12, 6); slab(k, CAR0, -HD - .1, CAR1, -hd, .02, 'conc', WHITE, .8)
    # floor lines: stands of the jets, places of the cars, way along the doors
    for i, x in enumerate(STANDS):
        mark(k, x - .09, -9.5, x + .09, 15.4); mark(k, x - 1.6, -9.68, x + 1.6, -9.5); mark(k, x - 1.1, 5.2, x + 1.1, 5.38); number(k, i + 1, x + 3.2, 13.0, 2.0, (-1, 0), (0, -1))
        if i: mark(k, x - BAY_W / 2 - .07, -hd + .6, x - BAY_W / 2 + .07, 14.4, paint(236, 236, 232))
    mark(k, JET0 + .6, 14.6, HW - .8, 14.8, SUN); mark(k, JET0 - .1, -hd + .3, JET0 + .1, 14.4)
    for i, z in enumerate(CARS): mark(k, -hw + .5, z - 2.15, -26.7, z - 2.05, paint(236, 236, 232)); number(k, i + 1, -26.0, z, .95, (0, 1), (-1, 0))
    mark(k, -hw + .5, CARS[-1] + 2.05, -26.7, CARS[-1] + 2.15, paint(236, 236, 232))
    # walls from inside
    N = lambda o, r, n: Frame(o, r, (0, 1, 0), n); Bk = N((hw, 0, -hd), (-1, 0, 0), (0, 0, 1)); Lf = N((-hw, 0, -hd), (0, 0, 1), (1, 0, 0)); Rt = N((hw, 0, hd), (0, 0, -1), (-1, 0, 0)); Fr = N((-hw, 0, hd), (1, 0, 0), (0, 0, -1)); IN = paint(226, 228, 230); LO = paint(150, 160, 172)
    b0, b1, TOP = 6.9, 8.5, roof_y(hd) + .04; c0, c1 = hw - CAR1, hw - CAR0
    def wall(fr, x0, x1, ao, y0=0.0):
        if y0 < 2.4: n = max(1, round((x1 - x0) / 6)); sheet(k, fr, x0, y0, x1, 2.4, LO, w=6, h=2.4, reg='stucco', ao=(ao * .82, ao)); y0 = 2.4
        sheet(k, fr, x0, y0, x1, b0, IN, w=9, h=1.5, ao=(ao, ao * .92)); r = k.R['paint']; k.m.quad(fr.at(x0, b0), fr.at(x1, b0), fr.at(x1, b1), fr.at(x0, b1), r, uv=r.uv(.1, .1, .9, .5), tint=GLASS, ao=1.0); sheet(k, fr, x0, b1, x1, TOP, IN, w=9, h=1.5, ao=ao * .7)
    wall(Bk, 0, c0, .66); wall(Bk, c1, 2 * hw, .62); wall(Bk, c0, c1, .64, CARH); wall(Lf, 0, 2 * hd, .7); wall(Rt, 0, 2 * hd, .74)
    sheet(k, Fr, 0, 0, JET0 + hw, 2.4, LO, w=6, h=2.4, reg='stucco', ao=(.6, .7)); sheet(k, Fr, 0, 2.4, JET0 + hw, TOP, IN, w=9, h=1.5, ao=(.7, .5)); sheet(k, Fr, JET0 + hw, DOOR, 2 * hw, TOP, GRAPH, w=9, h=1.4, ao=.6, z=.2)
    for sx, x in ((1, CAR0), (-1, CAR1)): f = N((x, 0, -HD if sx > 0 else -hd), (0, 0, sx), (sx, 0, 0)); k.plate((f.at(0, 0), f.at(t, 0), f.at(t, CARH), f.at(0, CARH)), 'paint', (.1, .1, .4, .9), GRAPH, .7)
    k.under(CAR0, -HD, CAR1, -hd, CARH, 'paint', tint=GRAPH, ao=.5)
    for s in (1, -1):                                                               # gables and roof from below
        f = Rt if s > 0 else Lf; r = k.R['paint']
        for a, b in ((0, hd), (hd, 2 * hd)): k.m.quad(f.at(a, EAVE), f.at(b, EAVE), f.at(b, roof_y(b - hd) if b != hd else RIDGE), f.at(a, roof_y(a - hd) if a != hd else RIDGE), r, uv=r.uv(.1, .1, .6, .5), tint=IN, ao=.5)
        ns = np.array([0, -HD, -s * (RIDGE - EAVE)]) / math.hypot(HD, RIDGE - EAVE); r = k.R['rollup']; q = r.uv(); xs = [-hw]
        for v in (-24.75, -8.25, 8.25, 24.75): xs += [v - .8, v + .8]
        xs.append(hw)
        for i in range(len(xs) - 1):
            a, b = xs[i], xs[i + 1]; glass = i % 2 == 1; m = max(1, round((b - a) / 3.0))
            for j in range(m):
                p, o = a + (b - a) * j / m, a + (b - a) * (j + 1) / m
                for z0, z1, lit in (((0, 1.6, False), (1.6, 13.4, True), (13.4, hd, False)) if glass else ((0, hd / 2, False), (hd / 2, hd, False))):
                    P = [(p, roof_y(z0), s * z0), (o, roof_y(z0), s * z0), (o, roof_y(z1), s * z1), (p, roof_y(z1), s * z1)]; P = P if s > 0 else [P[1], P[0], P[3], P[2]]
                    if lit: g = k.R['paint']; k.m.quad(*P, g, uv=g.uv(.1, .1, .4, .9), nrm=ns, tint=GLASS, ao=1.0)
                    else: k.m.quad(*P, r, uv=[(q[0], q[1]), (q[0], q[3]), (q[2], q[3]), (q[2], q[1])], nrm=ns, tint=paint(206, 210, 214), ao=(.46, .46, .56, .56))
    # steel frames: posts, lower and upper beam, braces; purlins and the big front beam
    ST = paint(196, 202, 210); y0 = EAVE - .35
    for x in (-24.75, -16.5, -8.25, 0, 8.25, 16.5, 24.75):
        beam(k, (x, y0, -hd), (x, y0, hd), .22, .26, ST, .6)
        for s in (1, -1): beam(k, (x, roof_y(hd) - .12, s * hd), (x, RIDGE - .2, 0), .2, .22, ST, .5)
        zs = np.linspace(-hd, hd, 9)
        for i in range(8):
            a, b = zs[i], zs[i + 1]; up_ = i % 2 == (0 if i < 4 else 1); p, q = ((x, y0, a), (x, roof_y(b) - .2, b)) if up_ else ((x, roof_y(a) - .2, a), (x, y0, b)); beam(k, p, q, .1, .12, ST, .55, 'lr')
        k.box(ground(x, 0, -hd), -.17, 0, 0, .17, y0, .42, 'galv', 'flr', ST, .62)
        k.box(ground(x, 0, hd), -.17, 0, -.42, .17, y0, 0, 'galv', 'blr', ST, .62) if x < JET0 else None
    for z in (-13, -9.5, -6, -2.6, 2.6, 6, 9.5, 13): beam(k, (-hw, roof_y(z) - .08, z), (hw, roof_y(z) - .08, z), .12, .16, ST, .5)
    beam(k, (JET0, DOOR + .2, hd - .5), (hw, DOOR + .2, hd - .5), .35, .4, GRAPH, .55); beam(k, (JET0, EAVE - .1, hd - .5), (hw, EAVE - .1, hd - .5), .3, .3, GRAPH, .5)
    for x in np.arange(JET0, hw - 1, 4.125): beam(k, (x, DOOR + .3, hd - .5), (x + 2.06, EAVE - .15, hd - .5), .12, .14, GRAPH, .5, 'lr'); beam(k, (x + 2.06, EAVE - .15, hd - .5), (min(x + 4.125, hw), DOOR + .3, hd - .5), .12, .14, GRAPH, .5, 'lr')
    # lamps
    for x in [-29.2, -21.0] + [v + d for v in STANDS for d in (-4.1, 4.1)]:
        for z in (-9.0, 0.0, 9.0): k.b_(x - .55, y0 - .62, z - .3, x + .55, y0 - .5, z + .3, 'paint', 'flrb', LIGHT); k.under(x - .5, z - .26, x + .5, z + .26, y0 - .625, 'led', part=(.28, .16, .72, .84), tint=WHITE); k.b_(x - .02, y0 - .5, z - .02, x + .02, y0 - .1, z + .02, 'cast', 'fl')
    # work corner in front of the cars: bench, tool boards, shelves, red cabinets, tyres, barrels, compressor
    f = Fr; cell(k, f, .8, .06, 3.0, 2.4, 'shelf', z=.5); k.box(f, .8, .06, 0, 3.8, 2.46, .495, 'cast', 'lrt'); cell(k, f, 6.6, 1.15, 2.7, 1.6, 'toolb', z=.05); cell(k, f, 9.5, 1.15, 2.7, 1.6, 'toolb', z=.05)
    k.box(f, 6.5, .82, 0, 12.3, .92, .8, 'wood_p', 'flrtd'); [k.box(f, x, 0, .06, x + .1, .82, .74, 'galv', 'flrb', ST) for x in (6.6, 9.35, 12.1)]
    for x in (6.95, 10.0):
        k.box(f, x, .05, .1, x + 1.1, .74, .7, 'paint', 'flrt', paint(196, 52, 40)); [k.box(f, x + .04, .12 + j * .2, .7, x + 1.06, .28 + j * .2, .72, 'paint', 'f', paint(222, 76, 60)) for j in range(3)]
    for q, (x, z) in enumerate(((-hw + .75, 14.9 - 2.4), (-hw + .75, 14.9 - 3.15))):
        for i in range(4 - q): k.m.lathe((x, .03 + i * .21, z), [(.17, .0), (.30, .0), (.325, .04), (.325, .17), (.30, .21), (.17, .21)], 14, k.R['tyre'], mat='props', urep=2)
        k.m.disc((x, .035 + (4 - q) * .21, z), .30, 14, k.R['tyres'], mat='props')
    for x, z, c in ((14.0, .6, (58, 98, 152)), (14.75, .6, (58, 98, 152)), (14.35, 1.25, (196, 60, 44))): p = Fr.at(x, .02, z); k.m.lathe(p, [(.29, 0), (.29, .3), (.305, .32), (.29, .34), (.29, .86), (.27, .9), (0, .9)], 12, k.R['paint'], mat='props', tint=paint(*c))
    for z in (-hd + 1.0, 3.0): k.box(Rt, hd - z, 1.0, 0, hd - z + .28, 1.75, .24, 'paint', 'flrt', paint(210, 40, 34)); k.box(Rt, hd - z - .1, 2.0, 0, hd - z + .38, 2.45, .03, 'paint', 'f', paint(226, 44, 36))
    for i, x in enumerate((9.5, 26.5)):                                             # steps and a tug box by the back wall
        o = ground(x - 6, 0, -hd + 2.0); [k.box(o, -.45, 0 if j == 0 else 0, -j * .32 - .32, .45, .28 * (j + 1), -j * .32, 'galv', 'flrt', LINE if j % 2 else LIGHT, .8) for j in range(7)]; [k.box(o, s * .47 - .025, 1.0 + q * .28 * 7 * .0, -2.24, s * .47 + .025, 2.95, -2.19, 'cast', 'flrb') for s in (-1, 1) for q in (0,)]
    k.box(ground(17.0, 0, -hd + 1.4), -1.1, .25, -.7, 1.1, 1.05, .7, 'paint', 'flrtb', SUN, .8); k.box(ground(17.0, 0, -hd + 1.4), -1.0, 1.05, -.6, .1, 1.15, .6, 'cast', 'flrtb'); [k.m.tube([V(17.0 + a, .28, -hd + 1.4 + b * .72 - .09 * b), V(17.0 + a, .28, -hd + 1.4 + b * .72 + .09 * b)], .28, 10, k.R['tyres'], caps=True, mat='props') for a in (-.7, .7) for b in (-1, 1)]


# Kit has no b_ of its own: a box from corner to corner in the room
def b_(s, x0, y0, z0, x1, y1, z1, reg, faces='flrtbd', tint=WHITE, ao=1.0): s.box(ground(0, 0, 0), -x1, y0, z0, -x0, y1, z1, reg, faces, tint, ao)
Kit.b_ = b_


def building(lod):
    k = kit(lod); outside(k)
    if lod == 0: inside(k)
    return k.m


def jet_door(lod):
    """Cloth door of one bay that folds up: hangs from y = 0 down to -DOOR. The game squeezes it upwards to open it."""
    k = kit(lod); w = BAY_W; F = front(w, .3, 0, -DOOR, 0); B = back(w, .3, 0, -DOOR, 0); C = paint(206, 210, 214); n = 8 if lod == 0 else 1
    if lod: [k.m.quad(f.at(0, 0), f.at(w, 0), f.at(w, DOOR), f.at(0, DOOR), k.R['paint'], uv=k.R['paint'].uv(.1, .1, .9, .5), tint=C) for f in (F, B)]; return k.m
    r = k.R['stucco']; h = DOOR / n; deep = .10
    for f, ao in ((F, 1.0), (B, .7)):
        for j in range(n):
            y0, y1, ym = j * h, (j + 1) * h, (j + .5) * h; tint = SUN if j == 1 else C
            for i in range(3):
                a, b = w * i / 3, w * (i + 1) / 3; q = r.uv(0, 0, 1, .22)
                k.m.quad(f.at(a, y0, -deep), f.at(b, y0, -deep), f.at(b, ym, 0), f.at(a, ym, 0), r, uv=q, tint=tint, ao=ao * .92); k.m.quad(f.at(a, ym, 0), f.at(b, ym, 0), f.at(b, y1, -deep), f.at(a, y1, -deep), r, uv=q, tint=tint, ao=ao)
            k.box(f, 0, y0 - .04, -deep, w, y0 + .05, -.01, 'galv', 'ftd', LIGHT, ao)
        for x0, x1 in ((0, .22), (w - .22, w)): k.box(f, x0, 0, -.15, x1, DOOR, .06, 'paint', 'flr', GRAPH, ao)
    k.box(F, 0, 0, -.3, w, .16, .04, 'cast', 'fbd')
    return k.m


def car_door(lod):
    """Steel door of the cars, rolls up: hangs from y = 0 down to -CARH."""
    k = kit(lod); w = CAR1 - CAR0; F = front(w, .12, 0, -CARH, 0); B = back(w, .12, 0, -CARH, 0)
    for f, ao in ((F, .75), (B, 1.0)):
        sheet(k, f, 0, 0, w, CARH, SUN, w=6, h=.6 if lod == 0 else 2.1, ao=ao)
        if lod == 0: k.box(f, 0, 0, 0, w, .12, .03, 'cast', 'ftd'); k.box(f, w / 2 - .25, .9, 0, w / 2 + .25, 1.0, .05, 'cast', 'flrtd')
    return k.m


if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    for name, make, n in (('hangar', building, 3), ('jet_door', jet_door, 2), ('car_door', car_door, 2)):
        L = [make(i).orient().welded() for i in range(n)]; write(f'{out}/{name}.bytes', L); lo, hi = L[0].bounds()
        print(name, 'triangles', [m.tri_count() for m in L], 'vertices', [len(m.p) for m in L], 'size', np.round(lo, 2).tolist(), np.round(hi, 2).tolist(), os.path.getsize(f'{out}/{name}.bytes') // 1024, 'KB')
