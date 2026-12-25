"""Modules of the 'modern' atlas: offices, glass towers, mall and the lattice of the big hotel."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from house_lib import *

R = Reg('modern', 2048, 6); mod = R.mod; PM = 70
GT = R.gt = {}                                                               # glass colour of a module: factor, added light
BLUEG, DEEPG, GREYG, GREENG, CLEAR = ((.30, .46, .56), (.010, .026, .040)), ((.20, .30, .40), (.006, .014, .026)), ((.40, .44, .46), (.014, .018, .020)), ((.34, .48, .46), (.010, .024, .024)), ((.72, .80, .82), (.004, .008, .010))
MATS.update(glassc=Mat(None, tint=(.05, .06, .07), smooth=1.0, glass=True, bump=0), alu=Mat(None, tint=(.46, .47, .48), smooth=.55), alud=Mat(None, tint=(.10, .105, .115), smooth=.5), aluw=Mat(None, tint=(.72, .72, .71), smooth=.45), gold=Mat(None, tint=(.50, .33, .16), smooth=.5),
            trav=Mat('Travertine009', 2.4, smooth=.28, bump=.5, flat=.35, mean=(.56, .49, .39)), travd=Mat('Travertine003', 2.4, smooth=.28, bump=.5, flat=.3, mean=(.40, .32, .24)), gran=Mat('Granite002B', 1.6, smooth=.5, bump=.2, mean=(.20, .19, .19)), acp=Mat('PaintedMetal012', 5, smooth=.45, bump=0, flat=.93, mean=(.62, .63, .64), paint=1.0),
            ceil=Mat(None, tint=(.50, .50, .48), smooth=.1), lampw=Mat(None, tint=(3.0, 2.9, 2.6), smooth=.1), desk=Mat(None, tint=(.22, .16, .11), smooth=.2), ho=Mat('Concrete046', 3.0, smooth=.2, bump=.3, flat=.3, mean=(.66, .63, .55), paint=.6), terr=Mat('Bricks103', 2.6, smooth=.2, bump=.6, flat=.3, mean=(.44, .27, .18)),
            girit=Mat('girih_tile', 2.0, smooth=.55, bump=0))
for k_, w_, h_ in (('s_mall', 14.0, 2.0), ('s_hotel', 16.0, 2.75)): MATS['fit_' + k_] = Mat('sg_' + k_, (w_, h_), smooth=.35, bump=0)


def office_room(s, x0, y0, x1, y1, z, kind=None):
    """Office behind the glass: ceiling lamps, blinds, sometimes a cupboard."""
    room(s, x0, y0, x1, y1, z, 3.2, True); r = s.rnd; k = kind or r.choice(('blind', 'open', 'open', 'part', 'none'))
    s.rect('ceil', x0 - .4, y1 - .02, x1 + .4, y1 + .3, z - .02); q = [[(x0 - .4, y1 + .02, z - 3), (x1 + .4, y1 + .02, z - 3), (x1 + .4, y1 + .02, z), (x0 - .4, y1 + .02, z)]]; s.faces('ceil', q, np.zeros((1, 4, 2)))
    if k in ('open', 'part'):
        for i in range(2): x = x0 + (x1 - x0) * (.28 + .45 * i); s.box('lampw', x - .12, y1 - .06, z - 1.4 - i * .5, x + .5, y1 - .02, z - 1.3 - i * .5)
        a = r.uniform(x0, x1 - .8); s.box('desk', a, y0 - .1, z - 1.2, a + r.uniform(.7, 1.4), y0 + r.uniform(.4, .9), z - .5)
    if k in ('blind', 'part'):
        a, b = (x0, x1) if k == 'blind' else (x0, x0 + (x1 - x0) * .45); n = int((y1 - y0) / .05); c = r.choice([(.8, .8, .78), (.7, .68, .62), (.62, .66, .70)]); m = int(n * r.uniform(.35, 1))
        for i in range(m): s.box('tulle', a, y1 - (i + 1) * .05, z - .10, b, y1 - i * .05 - .012, z - .09, col=c)


def cwall(s, x0, y0, x1, y1, nx, ny, z=-.12, mull='alu', mw=.055, glass='glassc', spandrel=(), sp='alud', fin=0.0, rooms=True, kind=None):
    """Curtain wall: mullion grid, panes a little out of true, rooms behind. spandrel: rows without a view."""
    X = np.linspace(x0, x1, nx + 1); Y = np.linspace(y0, y1, ny + 1) if np.isscalar(ny) else y0 + (y1 - y0) * np.array(ny); keep = MATS['glass']
    for i in range(nx):
        for j in range(len(Y) - 1):
            a, b, c, d = X[i], Y[j], X[i + 1], Y[j + 1]; m = MATS; r1, r2 = s.rnd.gauss(0, .0045), s.rnd.gauss(0, .0045); Z = lambda u, v: z - .03 + u * (c - a) / 2 * r1 + v * (d - b) / 2 * r2
            s.faces(glass, [[(a, b, Z(-1, -1)), (c, b, Z(1, -1)), (c, d, Z(1, 1)), (a, d, Z(-1, 1))]], [[(a, b), (c, b), (c, d), (a, d)]])
            if j in spandrel: s.rect(sp, a, b, c, d, z - .10, col=(s.rnd.uniform(.85, 1.15),) * 3)
    if rooms:
        vis = [j for j in range(len(Y) - 1) if j not in spandrel]
        if vis:
            for i in range(max(1, nx // 2)): a, c = X[int(i * nx / max(1, nx // 2))], X[int((i + 1) * nx / max(1, nx // 2))]; office_room(s, a, Y[vis[0]], c, Y[vis[-1] + 1], z - .14, kind)
    for x in X: s.box(mull, max(x0, x - mw / 2), y0, z - .06, min(x1, x + mw / 2), y1, z + .03 + fin)
    for y in Y: s.box(mull, x0, max(y0, y - mw / 2), z - .06, x1, min(y1, y + mw / 2), z + .02)


def slabs(s, mat, x0, y0, x1, y1, nx, ny, holes=(), z=0.0, gap=.012, vary=.06):
    """Stone or metal cladding with open joints."""
    s.wall('black', x0, y0, x1, y1, holes, z=z - .035, deep=.02); X, Y = np.linspace(x0, x1, nx + 1), np.linspace(y0, y1, ny + 1)
    for i in range(nx):
        for j in range(ny):
            a, b, c, d = X[i] + gap / 2, Y[j] + gap / 2, X[i + 1] - gap / 2, Y[j + 1] - gap / 2; h = [(max(q[0], a), max(q[1], b), min(q[2], c), min(q[3], d)) for q in holes if q[0] < c and q[2] > a and q[1] < d and q[3] > b]; v = s.rnd.uniform(1 - vary, 1 + vary); s.uvo = (s.rnd.random() * 9, s.rnd.random() * 9); s.wall(mat, a, b, c, d, h, z=z, deep=.03, col=(v, v, v))


def arch_pts(cx, y0, w, h, n=8, sharp=1.25):
    """Pointed Uzbek arch outline from left foot over the top to right foot."""
    r = w / 2; sp = h - r * sharp; L = [(cx - r, y0)]
    for i in range(n + 1): t = i / n; a = math.pi / 2 * t; L.append((cx - r * math.cos(a) ** .82 if i < n else cx, y0 + sp + r * sharp * (math.sin(a) * .86 + .14 * t ** 3)))
    return L + [(2 * cx - x, y) for x, y in L[-2::-1]]


def arch_hole(s, mat, x0, y0, x1, y1, pts, z=0.0, deep=.35, reveal=None, **k):
    """Wall with an arched opening; pts from left foot to right foot."""
    q, u = [], []; top = max(p[1] for p in pts); m = len(pts) // 2
    for a, b in zip(pts[:-1], pts[1:]):
        if abs(b[0] - a[0]) > 1e-6: q.append([(a[0], a[1], z), (b[0], b[1], z), (b[0], y1, z), (a[0], y1, z)]); u.append([a, b, (b[0], y1), (a[0], y1)])
        q.append([(b[0], b[1], z), (a[0], a[1], z), (a[0], a[1], z - deep), (b[0], b[1], z - deep)]); u.append([(b[1], 0), (a[1], 0), (a[1], deep), (b[1], deep)])
    s.faces(mat, q, u, **k); s.rect(mat, x0, y0, pts[0][0], y1, z, **k); s.rect(mat, pts[-1][0], y0, x1, y1, z, **k)
    if pts[0][1] > y0 + 1e-6: s.rect(mat, pts[0][0], y0, pts[-1][0], pts[0][1], z, **k)


def arch_band(s, mat, pts, w, z0, z1, **k):
    """Raised frame along an arch."""
    for a, b in zip(pts[:-1], pts[1:]): slat(s, mat, a, b, w, z0, z1, **k)

# ---- office_a: travertine with deep windows --------------------------------------------------
def oa(s, kind, acs=False):
    h = (.42, .62, 2.58, 3.02); slabs(s, 'trav', 0, 0, 3.0, 3.5, 2, 4, [h]); cwall(s, *h, 2, [0, .30, 1.0], -.26, 'alud', .06, 'glass', kind=kind); s.box('alu', .36, .56, -.2, 2.64, .62, .07); s.box('alud', .30, .50, -.1, .42, 3.14, .22); s.box('alud', 2.58, .50, -.1, 2.70, 3.14, .22); s.box('alud', .30, 3.02, -.1, 2.70, 3.14, .22); s.drip(.3, 2.7, .5, .9, .35)
mod('oa_1', 3.0, 3.5, PM)(lambda s: oa(s, 'blind')); mod('oa_2', 3.0, 3.5, PM)(lambda s: oa(s, 'open')); mod('oa_3', 3.0, 3.5, PM)(lambda s: oa(s, 'part')); GT.update(oa_1=GREENG, oa_2=GREENG, oa_3=GREENG)
@mod('oa_g', 3.0, 4.2, PM)
def f(s): h = (.30, .5, 2.70, 3.6); slabs(s, 'travd', 0, 0, 3.0, 4.2, 2, 4, [h]); cwall(s, *h, 2, [0, .72, 1.0], -.3, 'alud', .07, 'glass', kind='part'); s.box('gran', 0, 0, -.05, 3.0, .5, .05); s.box('travd', 0, 3.98, -.05, 3.0, 4.2, .14)
@mod('oa_e', 6.0, 4.2, PM)
def f(s):
    h = (.8, .0, 5.2, 3.5); slabs(s, 'travd', 0, 0, 6.0, 4.2, 4, 4, [h]); cwall(s, *h, 5, [0, .66, 1.0], -.5, 'alud', .07, 'glass', kind='open'); [s.box('steel', x, 1.0, -.45, x + .03, 1.6, -.38) for x in (2.75, 3.22)]; s.box('travd', 0, 3.98, -.05, 6.0, 4.2, .14)
@mod('oa_c', 3.0, 1.4, PM)
def f(s): s.rect('trav', 0, 0, 3, 1.4); [s.box('trav', 0, a, -.05, 3.0, b, z) for a, b, z in ((0, .12, .12), (.80, .92, .22), (.92, 1.16, .40), (1.16, 1.4, .10))]; [s.box('trav', .1 + i * .5, .55, 0, .4 + i * .5, .80, .16) for i in range(6)]; s.drip(0, 3, .92, .5, .4)

# ---- office_b: blue glass ---------------------------------------------------------------------
for i, k_ in enumerate(('open', 'blind', 'part')): mod(f'ob_{i + 1}', 3.2, 3.6, PM)(lambda s, k_=k_: cwall(s, 0, 0, 3.2, 3.6, 2, [0, .24, .62, 1.0], -.05, 'alu', .05, spandrel=(0,), sp='alud', kind=k_)); GT[f'ob_{i + 1}'] = BLUEG
@mod('ob_p', 1.6, 3.6, PM)
def f(s): slabs(s, 'acp', 0, 0, 1.6, 3.6, 1, 3, vary=.02)
@mod('ob_l', 3.2, 4.6, PM)
def f(s): cwall(s, 0, .3, 3.2, 4.3, 2, [0, .62, 1.0], -.05, 'alud', .06, 'glass', kind='open'); s.box('gran', 0, 0, -.1, 3.2, .3, .03); s.box('acp', 0, 4.3, -.1, 3.2, 4.6, .10)
GT['ob_l'] = GREYG
@mod('ob_c', 3.2, 2.4, PM)
def f(s):
    s.rect('alud', 0, 0, 3.2, 2.4, -.25)
    for i in range(12): s.box('alu', 0, .1 + i * .17, -.12, 3.2, .16 + i * .17, .02)
    for x in (0, 1.57, 3.12): s.box('alu', x, 0, -.15, x + .08, 2.4, .05)
    s.box('acp', 0, 2.2, -.1, 3.2, 2.4, .10)

# ---- office_c: arches in national style ---------------------------------------------------------
@mod('oc_g', 3.6, 5.0, PM)
def f(s):
    p = arch_pts(1.8, .45, 2.5, 3.9); arch_hole(s, 'trav', 0, 0, 3.6, 5.0, p, deep=.5); arch_band(s, 'trim', p, .16, -.1, .07); cwall(s, .55, .45, 3.05, 4.4, 3, [0, .55, .8, 1.0], -.42, 'brownpvc', .06, 'glass', kind='open'); s.box('gran', 0, 0, -.1, 3.6, .45, .06); s.box('trim', 0, 4.72, -.05, 3.6, 5.0, .16)
@mod('oc_a', 3.6, 7.2, PM)
def f(s):
    p = arch_pts(1.8, .5, 2.4, 6.1); arch_hole(s, 'trav', 0, 0, 3.6, 7.2, p, deep=.55); arch_band(s, 'trim', p, .18, -.1, .09); cwall(s, .6, .5, 3.0, 2.95, 2, [0, .3, 1.0], -.45, 'brownpvc', .06, 'glass', kind='blind'); cwall(s, .6, 3.95, 3.0, 6.7, 2, [0, .28, 1.0], -.45, 'brownpvc', .06, 'glass', kind='part')
    s.rect('girit', .6, 2.95, 3.0, 3.95, -.36); s.box('trim', .6, 2.90, -.45, 3.0, 2.98, -.30); s.box('trim', .6, 3.92, -.45, 3.0, 4.0, -.30)
    for x in (0, 3.32): s.box('trim', x, 0, -.05, x + .28, 7.2, .14)
    for sg in (0, 1): star = (.62 if sg == 0 else 2.98, 6.72); s.disc('girit', star[0], star[1], .20, .02, 16)
@mod('oc_t', 3.6, 3.2, PM)
def f(s):
    p = arch_pts(1.8, .7, 1.5, 1.95); arch_hole(s, 'trav', 0, 0, 3.6, 3.2, p, deep=.4); arch_band(s, 'trim', p, .12, -.1, .06); cwall(s, 1.05, .7, 2.55, 2.7, 2, 1, -.32, 'brownpvc', .06, 'glass', kind='blind'); [s.box('trim', x, 0, -.05, x + .28, 3.2, .14) for x in (0, 3.32)]; s.box('trim', 0, 0, -.05, 3.6, .22, .12)
@mod('oc_c', 3.6, 1.6, PM)
def f(s):
    s.rect('trav', 0, 0, 3.6, 1.6); s.rect('girit', 0, .12, 3.6, .62, .02)
    for i in range(9): q = arch_pts(.2 + i * .4, .66, .34, .42, 5); s.box('trim', i * .4 + .02, .66, 0, i * .4 + .05, 1.12, .14); arch_band(s, 'trim', q, .06, 0, .20)
    s.box('trim', 0, .06, -.05, 3.6, .14, .08); s.box('trim', 0, .60, -.05, 3.6, .68, .10); s.box('trim', 0, 1.12, -.05, 3.6, 1.40, .42); s.box('trim', 0, 1.40, -.05, 3.6, 1.6, .30); s.drip(0, 3.6, 1.12, .5, .35)
GT.update(oc_g=DEEPG, oc_a=DEEPG, oc_t=DEEPG)

# ---- mall ---------------------------------------------------------------------------------------
@mod('ma_p', 6.0, 4.5, 56)
def f(s): slabs(s, 'acp', 0, 0, 6.0, 4.5, 3, 5, vary=.03); s.drip(0, 6, 4.5, 1.2, .2)
@mod('ma_r', 6.0, 4.5, 56)
def f(s):
    slabs(s, 'acp', 0, 0, 6.0, 4.5, 4, 3, vary=.02)
    for i in range(13): s.box('acp', .2 + i * .46, 0, 0, .28 + i * .46, 4.5, .18)
@mod('ma_g', 6.0, 9.0, 56)
def f(s):
    cwall(s, 0, 0, 6.0, 9.0, 4, [0, .20, .42, .50, .72, 1.0], -.05, 'alud', .07, 'glassc', spandrel=(2,), kind='open')
    for i in range(3): c = s.rnd.choice([L(200, 60, 50), L(230, 190, 80), L(60, 110, 170), L(210, 206, 196)]); x = .6 + i * 1.8; s.rect('cloth', x, 1.4, x + 1.1, 3.4, -.5, col=c)
GT['ma_g'] = GREYG
@mod('ma_e', 9.0, 5.0, 56)
def f(s):
    cwall(s, 0, 0, 9.0, 5.0, 8, [0, .56, 1.0], -.05, 'alud', .07, 'glass', kind='open'); [s.box('steel', x, 1.0, -.02, x + .03, 1.7, .05) for x in (3.3, 4.4, 5.5)]; s.box('alud', 3.2, 2.72, -.05, 5.8, 2.95, .25)
    for i in range(4): c = s.rnd.choice([L(200, 60, 50), L(230, 190, 80), L(60, 110, 170), L(210, 206, 196)]); x = .4 + i * 2.2; s.rect('cloth', x, .4, x + .8, 2.2, -.4, col=c)
GT['ma_e'] = CLEAR
@mod('ma_s', 14.0, 2.0, 36)
def f(s): s.fix = (0, 0); s.rect('fit_s_mall', 0, 0, 14, 2); s.fix = None

# ---- the big hotel: concrete lattice ------------------------------------------------------------
def lattice(s, kind):
    w, h = 2.72, 3.3; hole = (.22, .28, 2.50, 3.02); s.rect('room_d', 0, 0, w, h, -1.4); s.wall('ho', 0, 0, w, h, [(.10, .16, 2.62, 3.16)], z=-.62, deep=.2)
    s.wall('ho', .10, .16, 2.62, 3.16, [hole], z=-.70, deep=.1); window(s, *hole, 'pvcD' if kind else 'brnD', ('tulle',) if kind == 1 else ('sides',) if kind == 2 else None, depth=.80, sill=None)
    # deep frame with a pointed arch, thin upright in the middle of the lower half
    p = arch_pts(w / 2, .10, 2.44, 3.06, 9, 1.0); arch_hole(s, 'ho', 0, 0, w, h, p, z=.0, deep=.60); arch_band(s, 'ho', p, .10, -.05, .05)
    s.box('ho', .06, 0, -.6, 2.66, .10, .03); s.box('ho', .14, .86, -.5, 2.58, .96, -.06)
    for i in range(1, 8): x = .14 + i * .305; s.box('ho', x - .025, .10, -.38, x + .025, .86, -.18)
mod('ho_1', 2.72, 3.3, PM)(lambda s: lattice(s, 1)); mod('ho_2', 2.72, 3.3, PM)(lambda s: lattice(s, 0)); mod('ho_3', 2.72, 3.3, PM)(lambda s: lattice(s, 2))
@mod('ho_g', 5.44, 5.0, PM)
def f(s): cwall(s, 0, 0, 5.44, 4.4, 4, [0, .60, 1.0], -.6, 'alud', .07, 'glass', kind='open'); s.box('ho', 0, 4.4, -.6, 5.44, 5.0, .0); [s.box('ho', x, 0, -.7, x + .5, 4.4, -.02) for x in (0, 4.94)]
@mod('ho_s', 5.0, 3.3, PM)
def f(s): corrugated(s, 'ho', 0, 0, 5.0, 3.3, 0, .5, .05); s.box('ho', 0, 0, -.1, 5.0, .16, .10)
@mod('ho_n', 16.0, 2.75, 30)
def f(s): s.fix = (0, 0); s.rect('fit_s_hotel', 0, 0, 16, 2.75); s.fix = None
GT.update(ho_g=GREYG)

# ---- glass towers ------------------------------------------------------------------------------
for i, k_ in enumerate(('open', 'blind', 'none')): mod(f'ne_{i + 1}', 3.4, 3.5, PM)(lambda s, k_=k_: cwall(s, 0, 0, 3.4, 3.5, 3, [0, .22, 1.0], -.04, 'alud', .045, spandrel=(0,), sp='alud', kind=k_)); GT[f'ne_{i + 1}'] = BLUEG
@mod('ne_s', 1.7, 3.5, PM)
def f(s): s.rect('gold', 0, 0, 1.7, 3.5, -.1, col=(.75, .75, .75)); [s.box('gold', x, 0, -.1, x + .12, 3.5, .10) for x in (.02, .42, .80, 1.18, 1.56)]; s.box('alud', 0, 0, -.1, 1.7, .10, -.02)
@mod('ne_b', 6.0, 5.0, 56)
def f(s): cwall(s, 0, .4, 6.0, 4.4, 4, [0, .6, 1.0], -.10, 'alud', .07, 'glassc', kind='open'); s.box('gran', 0, 0, -.1, 6, .4, .04); s.box('gold', 0, 4.4, -.1, 6, 5.0, .12)
GT['ne_b'] = GREYG
for i, k_ in enumerate(('open', 'blind')):
    def f(s, k_=k_): cwall(s, 0, .75, 3.1, 3.4, 2, [0, .30, 1.0], -.10, 'alud', .05, kind=k_); s.box('aluw', 0, 0, -.1, 3.1, .75, .05); s.box('alud', 0, .36, 0, 3.1, .39, .055)
    mod(f'ca_{i + 1}', 3.1, 3.4, PM)(f); GT[f'ca_{i + 1}'] = DEEPG
@mod('ca_l', 3.1, 5.0, 60)
def f(s): cwall(s, 0, 0, 3.1, 4.5, 2, [0, .56, 1.0], -.15, 'alud', .07, 'glass', kind='open'); s.box('aluw', 0, 4.5, -.1, 3.1, 5.0, .08)
GT['ca_l'] = GREYG
def cb(s, kind, bal=0):
    h = (.35, .30, 2.95, 2.85); s.wall('terr', 0, 0, 3.3, 3.3, [h], deep=.3); cwall(s, *h, 3, 1, -.2, 'alud', .06, 'glass', kind=kind); s.box('aluw', 0, 3.06, -.05, 3.3, 3.3, .06)
    if bal: s.box('aluw', .1, .0, 0, 3.2, .16, .60); s.rect('glassc', .1, .16, 3.2, 1.15, .58); s.box('alu', .1, 1.13, .55, 3.2, 1.18, .62)
mod('cb_1', 3.3, 3.3, PM)(lambda s: cb(s, 'blind')); mod('cb_2', 3.3, 3.3, PM)(lambda s: cb(s, 'part')); mod('cb_3', 3.3, 3.3, PM)(lambda s: cb(s, 'open', 1)); GT.update(cb_1=GREYG, cb_2=GREYG, cb_3=GREYG)


# ---- school, hospital, TV tower ------------------------------------------------------------------
MATS.update(plas=Mat('Plaster004', 3.0, smooth=.15, bump=.5, flat=.45, mean=(.66, .64, .58), paint=1.0), tilw=Mat('Tiles107', 1.6, smooth=.45, bump=.4, flat=.4, mean=(.62, .62, .60)), steelw=Mat('PaintedMetal012', 3.0, smooth=.4, bump=0, flat=.8, mean=(.62, .61, .58)))
for k_, w_, h_ in (('s_school', 6.0, 1.03), ('s_hosp', 6.0, 1.03)): MATS['fit_' + k_] = Mat('sg_' + k_, (w_, h_), smooth=.35, bump=0)
@mod('sc_w', 3.4, 3.4, 58)
def f(s): h = (.40, .75, 3.0, 2.95); s.wall('plas', 0, 0, 3.4, 3.4, [h], deep=.2); window(s, h[0], h[1], 1.70, h[3], 'pvcH', ('half',), depth=.15, sill=None); window(s, 1.70, h[1], h[2], h[3], 'pvcH', None, depth=.15, sill=None); s.box('white', .30, .64, -.1, 3.1, .75, .08); s.rect('fit_x' if 'fit_x' in MATS else 'white', 0, 3.22, 3.4, 3.4, .012); s.drip(.3, 3.1, .64, .9, .4)
@mod('sc_v', 3.4, 3.4, 58)
def f(s): h = (.40, .75, 3.0, 2.95); s.wall('plas', 0, 0, 3.4, 3.4, [h], deep=.2); window(s, h[0], h[1], 1.70, h[3], 'pvcH', ('tulle',), depth=.15, sill=None); window(s, 1.70, h[1], h[2], h[3], 'pvcH', ('half',), depth=.15, sill=None); s.box('white', .30, .64, -.1, 3.1, .75, .08); s.rect('white', 0, 3.22, 3.4, 3.4, .012); ac(s, 1.3, .06, .8, .5); s.drip(.3, 3.1, .64, .9, .4)
@mod('sc_e', 6.8, 3.4, 50)
def f(s): h = (1.2, 0, 5.6, 2.8); s.wall('plas', 0, 0, 6.8, 3.4, [h], deep=.4); cwall(s, *h, 6, [0, .78, 1.0], -.35, 'aluw', .07, 'glass', kind='none'); [s.box('steel', x, 1.0, -.3, x + .03, 1.5, -.22) for x in (3.2, 3.6)]
@mod('hp_w', 3.3, 3.4, 58)
def f(s): h = (0, 1.0, 3.3, 2.75); s.wall('tilw', 0, 0, 3.3, 3.4, [h], deep=.2); [window(s, i * 1.1 + .01, 1.0, (i + 1) * 1.1 - .01, 2.75, 'pvc1' if i != 1 else 'pvc2', ('blind',) if i == 0 else ('half',), .14, None) for i in range(3)]; s.box('aluw', 0, .92, -.1, 3.3, 1.0, .07); s.drip(0, 3.3, .92, .8, .3)
@mod('hp_v', 3.3, 3.4, 58)
def f(s): h = (0, 1.0, 3.3, 2.75); s.wall('tilw', 0, 0, 3.3, 3.4, [h], deep=.2); [window(s, i * 1.65 + .01, 1.0, (i + 1) * 1.65 - .01, 2.75, 'pvcT', None, .14, None) for i in range(2)]; s.box('aluw', 0, .92, -.1, 3.3, 1.0, .07); ac(s, 2.0, .28, .8, .52); s.drip(0, 3.3, .92, .8, .3)
@mod('hp_e', 6.6, 3.8, 50)
def f(s): cwall(s, 0, 0, 6.6, 3.4, 6, [0, .74, 1.0], -.12, 'aluw', .07, 'glass', kind='open'); s.box('aluw', 0, 3.4, -.1, 6.6, 3.8, .12)
GT['hp_e'] = CLEAR
for k_ in ('school', 'hosp'):
    def f(s, k_=k_): s.fix = (0, 0); s.rect('fit_s_' + k_, 0, 0, 6, 1.03); s.fix = None
    mod('s_' + k_, 6.0, 1.03, 50)(f)
@mod('plas', 3.0, 3.0, 48)
def f(s): s.rect('plas', 0, 0, 3, 3)
@mod('tv_l', 5.0, 10.0, 34)
def f(s):
    """Steel lattice in front of the shaft."""
    s.rect('alud', 0, 0, 5, 10, -.9, col=(.8, .85, .95)); [s.box('steelw', x - .16, 0, -.2, x + .16, 10, .0) for x in (.16, 2.5, 4.84)]; [s.box('steelw', 0, y - .11, -.2, 5, y + .11, -.02) for y in (.12, 2.5, 5.0, 7.5, 9.9)]
    for j in range(4):
        for i in range(2): a, b = (i * 2.34 + .16, j * 2.5), (i * 2.34 + 2.5, j * 2.5 + 2.5); slat(s, 'steelw', a, b, .13, -.2, -.06); slat(s, 'steelw', (a[0], b[1]), (b[0], a[1]), .13, -.2, -.05)
@mod('tv_d', 5.0, 3.0, 50)
def f(s): cwall(s, 0, .5, 5.0, 2.5, 5, 1, -.10, 'aluw', .09, 'glassc', kind='none'); s.box('aluw', 0, 0, -.1, 5, .5, .06); s.box('aluw', 0, 2.5, -.1, 5, 3.0, .06)
GT['tv_d'] = BLUEG
@mod('tv_a', 2.0, 8.0, 40)
def f(s): [s.box('cloth', 0, j * 2, -.05, 2, j * 2 + 2, 0, col=L(196, 44, 36) if j % 2 else (.72, .72, .70)) for j in range(4)]; [s.box('steelw', x, 0, 0, x + .12, 8, .06, col=(.6, .6, .6)) for x in (.4, 1.5)]
@mod('steelw', 2.0, 2.0, 40)
def f(s): s.rect('steelw', 0, 0, 2, 2)

for n_, m_, k_ in (('trav', 'trav', 64), ('gran', 'gran', 56), ('acp', 'acp', 48), ('gold', 'gold', 40), ('alud', 'alud', 32), ('ho', 'ho', 56)): mod(n_, 3.0, 3.0, k_)(lambda s, m_=m_, n_=n_: slabs(s, m_, 0, 0, 3, 3, 2, 3) if n_ in ('trav', 'gran', 'acp') else s.rect(m_, 0, 0, 3, 3))
common(R, 'roof plain conc dark metal hut pa3')
R.A.pack(); A = R.A
if __name__ == '__main__': R.dump(sys.argv[1], sys.argv[2].split(',') if len(sys.argv) > 2 else None)
