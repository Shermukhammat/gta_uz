"""Parts for facade modules: windows with rooms and curtains, balconies, air conditioners, dishes, lattices, doors. Metres, z out of the wall."""
import math
import numpy as np
from sheet import Mat

L = lambda r, g, b: tuple((c / 255.0) ** 2.2 for c in (r, g, b))      # sRGB numbers to linear

BASE = dict(
    occ=Mat(None, tint=(.5, .5, .5)),
    glass=Mat(None, tint=(.05, .06, .07), smooth=.95, glass=True, bump=0),
    pvc=Mat(None, tint=L(232, 232, 228), smooth=.5), pvcd=Mat(None, tint=L(196, 196, 190), smooth=.4), gasket=Mat(None, tint=L(40, 40, 42), smooth=.3),
    brownpvc=Mat('Planks012', .8, L(200, 170, 140), smooth=.45, bump=.2, flat=.5, mean=(.16, .075, .035)), wood_white=Mat('Planks012', 1.2, (1, 1, 1), smooth=.3, bump=.5, flat=.7, mean=(.60, .57, .50)),
    wood_blue=Mat('Planks012', 1.2, (1, 1, 1), smooth=.3, bump=.5, flat=.6, mean=(.10, .26, .36)), wood_brown=Mat('Planks012', 1.0, (1, 1, 1), smooth=.3, bump=.5, flat=.4, mean=(.17, .085, .045)),
    wood_green=Mat('Planks012', 1.2, (1, 1, 1), smooth=.3, bump=.5, flat=.6, mean=(.11, .24, .16)), wood=Mat('Planks012', 1.6, (1, 1, 1), smooth=.3, bump=.6, flat=.2, mean=(.26, .15, .08)),
    room=Mat(None, tint=(.36, .32, .27), smooth=.1), room_d=Mat(None, tint=(.16, .14, .12), smooth=.1), tulle=Mat(None, tint=(.72, .71, .68), smooth=.1), drape=Mat(None, tint=(1, 1, 1), smooth=.1),
    foil=Mat(None, tint=(.55, .57, .60), smooth=.7), black=Mat(None, tint=(.012, .012, .013), smooth=.3), dark=Mat(None, tint=(.035, .036, .04), smooth=.35),
    acw=Mat('PaintedMetal012', 1.4, (1, 1, 1), smooth=.45, bump=.1, flat=.82, mean=(.66, .65, .61)), steel=Mat('CorrugatedSteel005', 3, (1, 1, 1), smooth=.5, bump=0, flat=.8, mean=(.35, .36, .37)), iron=Mat(None, tint=(.05, .05, .055), smooth=.4),
    zinc=Mat('Metal032', 1.0, (1, 1, 1), smooth=.55, bump=.2, flat=.4, mean=(.42, .43, .44)), rust=Mat('Rust004', 1.5, (1, 1, 1), smooth=.2, bump=.5),
    conc=Mat('Concrete034', 2.2, (1, 1, 1), smooth=.2, bump=.7, flat=.15, mean=(.44, .42, .38)), concd=Mat('Concrete042A', 2.0, (1, 1, 1), smooth=.2, bump=.7, mean=(.24, .23, .21)),
    paintw=Mat('Plaster001', 2.0, (1, 1, 1), smooth=.2, bump=.5, flat=.35, mean=(.70, .69, .66), paint=1.0), white=Mat('Plaster001', 2.0, (1, 1, 1), smooth=.25, bump=.4, flat=.4, mean=(.74, .73, .70)),
    accent=Mat('Plaster001', 2.0, (1, 1, 1), smooth=.25, bump=.4, flat=.4, mean=(.70, .69, .66), paint=1.0), cloth=Mat(None, tint=(1, 1, 1), smooth=.08), plant=Mat('Grass005', .6, (1, 1, 1), smooth=.2, bump=1, mean=(.08, .15, .035)),
    door=Mat('PaintedMetal012', 2.0, (1, 1, 1), smooth=.42, bump=.12, flat=.75, mean=(.5, .5, .5)), brass=Mat(None, tint=(.45, .32, .12), smooth=.6),
)


def curtain(s, x0, y0, x1, y1, z, mat='tulle', col=(1, 1, 1), folds=9, amp=.02, gather=0.0):
    """Hanging cloth with folds; brightness follows the folds a little."""
    n = max(12, int(folds * 8)); u = np.linspace(0, 1, n); r = s.rnd.random() * 6; f = u * folds * 2 * math.pi + r + .6 * np.sin(u * 7 + r)
    X = x0 + (x1 - x0) * u; Y = np.array([y0, (y0 + y1) / 2, y1])[:, None]
    wob = np.sin(f); Z = z + amp * wob; sh = .80 + .20 * np.cos(f + .7)
    Xg = np.stack([X + (gather * (((x0 + x1) / 2) - X) if j == 1 else 0) for j in range(3)])
    s.sheetgrid(mat, Xg, np.broadcast_to(Y, (3, n)), np.broadcast_to(Z, (3, n)), col=np.broadcast_to((np.asarray(col)[None, None, :] * sh[None, :, None]), (3, n, 3)))


def room(s, x0, y0, x1, y1, z=-.3, d=2.4, dark=False):
    """Dim room behind a window."""
    m = 'room_d' if dark else 'room'; e = .5; s.rect(m, x0 - e, y0 - e, x1 + e, y1 + e, z - d); d += z + .004; z = -.004
    q = [[(x0 - e, y0 - e, z - d), (x0 - e, y0 - e, z), (x0 - e, y1 + e, z), (x0 - e, y1 + e, z - d)], [(x1 + e, y0 - e, z), (x1 + e, y0 - e, z - d), (x1 + e, y1 + e, z - d), (x1 + e, y1 + e, z)],
         [(x0 - e, y1 + e, z), (x1 + e, y1 + e, z), (x1 + e, y1 + e, z - d), (x0 - e, y1 + e, z - d)], [(x0 - e, y0 - e, z - d), (x1 + e, y0 - e, z - d), (x1 + e, y0 - e, z), (x0 - e, y0 - e, z)]]
    s.faces(m, q, np.zeros((4, 4, 2)))
    if s.rnd.random() < .4:                      # wardrobe or picture inside
        w = s.rnd.uniform(.5, .9); a = s.rnd.uniform(x0, max(x0 + .01, x1 - w)); s.box('room_d', a, y0 - .5, z - d + .02, a + w, y0 + s.rnd.uniform(.5, 1.2), z - d + .5)


CURTAIN = [('tulle',), ('tulle', 'sides'), ('half',), ('none',), ('blind',), ('foil',), ('sides',), ('tulle2',)]
CLOTH = [L(150, 60, 50), L(176, 140, 84), L(96, 116, 96), L(110, 96, 128), L(196, 180, 150), L(84, 104, 130), L(170, 120, 96), L(120, 84, 60)]


def inside(s, x0, y0, x1, y1, z, kind=None):
    """Curtains, blinds or foil behind the glass."""
    kind = kind or s.rnd.choice(CURTAIN); w, h = x1 - x0, y1 - y0; room(s, x0, y0, x1, y1, z - .02)
    c = s.rnd.choice(CLOTH)
    if 'foil' in kind: s.rect('foil', x0, y0, x1, y1, z - .015, col=(s.rnd.uniform(.8, 1),) * 3); return
    if 'blind' in kind:
        n = int(h / .035); b = s.rnd.uniform(.0, .5) * h; t = s.rnd.choice([(1, .98, .92), (.86, .84, .8), (.8, .74, .62)])
        for i in range(n):
            y = y1 - (i + 1) * .035
            if y < y0 + b: break
            s.box('tulle', x0, y, z - .06, x1, y + .026, z - .05, col=t)
        return
    if 'tulle' in kind: curtain(s, x0 - .05, y0 - .1, x1 + .05, y1 + .05, z - .10, 'tulle', (.95, .94, .90), folds=w * 7, amp=.02)
    if 'tulle2' in kind: curtain(s, x0 - .05, y0 - .1, x0 + w * .55, y1 + .05, z - .10, 'tulle', (.9, .88, .82), folds=w * 5, amp=.03); curtain(s, x0 + w * .62, y0 - .1, x1 + .05, y1 + .05, z - .10, 'tulle', (.9, .88, .82), folds=w * 3, amp=.03)
    if 'half' in kind: curtain(s, x0 - .05, y0 - .05, x1 + .05, y0 + h * .55, z - .08, 'tulle', (.95, .95, .92), folds=w * 8, amp=.015)
    if 'sides' in kind:
        for a, b in ((x0 - .05, x0 + w * .24), (x1 - w * .24, x1 + .05)): curtain(s, a, y0 - .1, b, y1 + .05, z - .07, 'drape', c, folds=4, amp=.035, gather=.25)
    if s.rnd.random() < .3:                      # flower pots on the sill inside
        for i in range(s.rnd.randint(1, 3)):
            x = s.rnd.uniform(x0 + .1, x1 - .1); s.box('drape', x - .06, y0, z - .10, x + .06, y0 + .11, z - .03, col=L(150, 86, 60)); s.disc('plant', x, y0 + .2, s.rnd.uniform(.08, .13), z - .05, 9)


def pane(s, x0, y0, x1, y1, z):
    """One glass pane, slightly out of true, so every pane reflects another bit of sky."""
    a, b = s.rnd.gauss(0, .006), s.rnd.gauss(0, .006); w, h = (x1 - x0) / 2, (y1 - y0) / 2
    Z = lambda sx, sy: z + sx * w * a + sy * h * b
    s.faces('glass', [[(x0, y0, Z(-1, -1)), (x1, y0, Z(1, -1)), (x1, y1, Z(1, 1)), (x0, y1, Z(-1, 1))]], [[(x0, y0), (x1, y0), (x1, y1), (x0, y1)]])


def frame(s, mat, x0, y0, x1, y1, z, w=.055, d=.05, **k):
    s.box(mat, x0, y0, z - d, x0 + w, y1, z, **k); s.box(mat, x1 - w, y0, z - d, x1, y1, z, **k); s.box(mat, x0 + w, y0, z - d, x1 - w, y0 + w, z, **k); s.box(mat, x0 + w, y1 - w, z - d, x1 - w, y1, z, **k)


def window(s, x0, y0, x1, y1, style='pvc2', kind=None, depth=.13, sill='zinc', col=None):
    """Window set into a hole of the wall. style: pvc / brown / old + layout."""
    z = -depth; mat = {'pvc': 'pvc', 'brn': 'brownpvc', 'old': 'wood_white', 'blu': 'wood_blue', 'wbr': 'wood_brown', 'grn': 'wood_green'}[style[:3]]; lay = style[3:] or '2'
    w, h = x1 - x0, y1 - y0; k = dict(col=col) if col else {}
    frame(s, mat, x0, y0, x1, y1, z, .06, .07, **k); a0, b0, a1, b1 = x0 + .055, y0 + .055, x1 - .055, y1 - .055
    cells = []
    if lay == '1': cells = [(a0, b0, a1, b1, 1)]
    elif lay == '2': m = a0 + (a1 - a0) * .5; cells = [(a0, b0, m, b1, 1), (m, b0, a1, b1, 0)]
    elif lay == '3': t = (a1 - a0) / 3; cells = [(a0 + i * t, b0, a0 + (i + 1) * t, b1, i == 1) for i in range(3)]
    elif lay == 'T': m = a0 + (a1 - a0) * .36; t = b0 + (b1 - b0) * .68; cells = [(a0, b0, m, t, 1), (a0, t, m, b1, 1), (m, b0, a1, b1, 0)]          # small vent on top of a narrow sash
    elif lay == 'O': t = (a1 - a0) / 3; v = b0 + (b1 - b0) * .70; cells = [(a0, b0, a0 + t, b1, 1), (a0 + t, b0, a0 + 2 * t, v, 1), (a0 + t, v, a0 + 2 * t, b1, 1), (a0 + 2 * t, b0, a1, b1, 1)]
    elif lay == 'D': m = a0 + (a1 - a0) * .42; cells = [(a0, b0, m, b1, 1), (m, b0 + (b1 - b0) * .40, a1, b1, 0)]
    elif lay == 'H': v = b0 + (b1 - b0) * .72; m = (a0 + a1) / 2; cells = [(a0, b0, m, v, 1), (m, b0, a1, v, 1), (a0, v, a1, b1, 0)]
    for c in cells:
        f = .05 if c[4] else .022; zz = z + (.012 if c[4] else -.01)
        frame(s, mat, c[0], c[1], c[2], c[3], zz, f, .06, **k)
        g = .008; frame(s, 'gasket', c[0] + f - .002, c[1] + f - .002, c[2] - f + .002, c[3] - f + .002, zz - .012, g, .02)
        pane(s, c[0] + f, c[1] + f, c[2] - f, c[3] - f, zz - .025)
        if c[4] and lay not in ('1',): s.box('pvcd', c[2] - .04, (c[1] + c[3]) / 2 - .05, zz, c[2] - .02, (c[1] + c[3]) / 2 + .05, zz + .02)
    inside(s, x0, y0, x1, y1, z - .08, kind)
    if sill:
        s.box(sill, x0 - .05, y0 - .035, z, x1 + .05, y0 + .008, .05); s.drip(x0 - .02, x0 + .16, y0 - .04, .9, .55); s.drip(x1 - .16, x1 + .02, y0 - .04, .9, .55); s.drip(x0, x1, y0 - .04, .45, .25)


def grille(s, x0, y0, x1, y1, z=.04, pattern=0, mat='iron', col=None):
    """Steel window bars, as on most ground floors."""
    k = dict(col=col) if col else {}; r = .008
    for x in (x0, x1): s.bar(mat, (x, y0, z), (x, y1, z), r * 1.4, 6, **k)
    for y in (y0, y1, y0 + (y1 - y0) * .5): s.bar(mat, (x0, y, z), (x1, y, z), r * 1.2, 6, **k)
    n = max(3, int((x1 - x0) / .13))
    if pattern == 0:
        for i in range(1, n): x = x0 + (x1 - x0) * i / n; s.bar(mat, (x, y0, z), (x, y1, z), r, 6, **k)
    elif pattern == 1:                            # rays from the lower corner
        for i in range(1, 9): a = math.radians(i * 10); d = 3; ex, ey = x0 + math.cos(a) * d, y0 + math.sin(a) * d; t = min((x1 - x0) / max(ex - x0, 1e-6), (y1 - y0) / max(ey - y0, 1e-6), 1); s.bar(mat, (x0, y0, z), (x0 + (ex - x0) * t, y0 + (ey - y0) * t, z), r, 6, **k)
        for q in (.35, .7): ring(s, mat, x0, y0, q, z, r, 0, 90, **k)
    else:                                         # diamonds
        st = .22; w, h = x1 - x0, y1 - y0
        for i in range(-int(h / st) - 1, int(w / st) + 1):
            for sg in (1, -1):
                p = clip_line((x0 + i * st, y0 if sg > 0 else y1), (1, sg), (x0, y0, x1, y1))
                if p: s.bar(mat, (*p[0], z), (*p[1], z), r, 6, **k)


def ring(s, mat, x, y, R, z, r=.01, a0=0, a1=360, seg=None, **k):
    n = seg or max(6, int((a1 - a0) / 15)); a = np.radians(np.linspace(a0, a1, n + 1))
    s.path(mat, [(x + math.cos(t) * R, y + math.sin(t) * R, z) for t in a], r, 6, **k)


def clip_line(p, d, box):
    """Line p + t d cut to a box."""
    t0, t1 = -1e9, 1e9
    for i in range(2):
        lo, hi = box[i], box[i + 2]
        if abs(d[i]) < 1e-9:
            if not lo <= p[i] <= hi: return None
        else:
            a, b = (lo - p[i]) / d[i], (hi - p[i]) / d[i]; t0, t1 = max(t0, min(a, b)), min(t1, max(a, b))
    return None if t1 - t0 < 1e-4 else ((p[0] + d[0] * t0, p[1] + d[1] * t0), (p[0] + d[0] * t1, p[1] + d[1] * t1))


def slat(s, mat, a, b, w, z0, z1, **k):
    """Flat bar along a line in the wall plane."""
    d = np.array(b, float) - np.array(a, float); d /= max(np.linalg.norm(d), 1e-9); n = np.array([-d[1], d[0]]) * w / 2; e = d * w * .0
    p = [tuple(np.array(a) - n), tuple(np.array(b) - n), tuple(np.array(b) + n), tuple(np.array(a) + n)]; q, u = [], []
    q.append([(*c, z1) for c in p]); u.append(p)
    for i in range(4): c, f = p[i], p[(i + 1) % 4]; q.append([(*c, z0), (*f, z0), (*f, z1), (*c, z1)]); u.append([(c[0], z0), (f[0], z0), (f[1], z1), (c[1], z1)])
    s.faces(mat, q, u, **k)


def girih(s, mat, x0, y0, x1, y1, cell=.5, kind=0, w=.05, z0=-.08, z1=.0, sx=1.0, **k):
    """Pierced screen made of straight bands: 0 = six pointed stars, 1 = eight pointed stars, 2 = diamonds and squares."""
    x0, x1 = x0 / sx, x1 / sx; box = (x0, y0, x1, y1); cx, cy = (x0 + x1) / 2, (y0 + y1) / 2; R = max(x1 - x0, y1 - y0)
    if kind == 0: fam = [(0, cell, .5), (60, cell, .5), (120, cell, .5)]
    elif kind == 1: a = cell; fam = [(0, a, .29), (0, a, -.29), (90, a, .29), (90, a, -.29), (45, a / math.sqrt(2), 0.41), (45, a / math.sqrt(2), -.41), (135, a / math.sqrt(2), .41), (135, a / math.sqrt(2), -.41)]
    else: fam = [(45, cell / math.sqrt(2), 0), (135, cell / math.sqrt(2), 0), (0, cell, .5), (90, cell, .5)]
    for fi, (ang, sp, off) in enumerate(fam):
        zf = z1 - fi * .004; t = math.radians(ang); d = (math.cos(t), math.sin(t)); nrm = (-d[1], d[0]); N = int(R / sp) + 3
        for i in range(-N, N + 1):
            o = (i + off) * sp; p = clip_line((cx + nrm[0] * o, cy + nrm[1] * o), d, box)
            if p: slat(s, mat, (p[0][0] * sx, p[0][1]), (p[1][0] * sx, p[1][1]), w, z0, zf, **k)


def ac(s, x, y, w=.80, h=.55, d=.30, col=(1, 1, 1), hose=1):
    """Outdoor unit of an air conditioner with fan grille, bracket and hose."""
    s.box('acw', x, y, .06, x + w, y + h, d + .04, col=col); fx, fy, r = x + w * .40, y + h * .5, h * .41
    s.disc('black', fx, fy, r, d + .042, 28)
    for q in (.98, .8, .62, .44, .26): ring(s, 'acw', fx, fy, r * q, d + .047, .006, seg=20, col=(.8, .8, .8))
    for i in range(4): t = math.radians(45 + 90 * i); s.bar('acw', (fx, fy, d + .05), (fx + math.cos(t) * r, fy + math.sin(t) * r, d + .05), .007, 5, col=(.8, .8, .8))
    s.box('dark', x + w * .82, y + h * .25, d + .04, x + w * .95, y + h * .75, d + .043)
    for q in (.12, .88): s.box('iron', x + w * q - .015, y - .05, 0, x + w * q + .015, y - .01, d); s.box('iron', x + w * q - .015, y - .35, 0, x + w * q + .015, y - .05, .02)
    if hose: s.path('pvcd', [(x + w, y + h * .3, .12), (x + w + .10, y + h * .3, .06), (x + w + .10, y + h + .25, .04), (x + w + .02, y + h + .33, -.02)], .022, 7)
    s.drip(x + .1, x + w - .1, y - .05, 1.1, .8)


def dish(s, x, y, r=.38, col=(1, 1, 1)):
    """Satellite dish, turned a little to the side."""
    a = np.linspace(0, 2 * math.pi, 25); rr = np.linspace(0, 1, 5); X = x + r * np.outer(rr, np.cos(a)); Y = y + r * np.outer(rr, np.sin(a)); Z = .30 + .16 * (np.outer(rr, np.ones(25)) ** 2) + (X - x) * .35
    s.sheetgrid('acw', X[::-1], Y[::-1], Z[::-1], col=col); s.bar('iron', (x, y - r * .9, .3), (x + .05, y, .72), .012, 6); s.box('dark', x + .02, y - .04, .68, x + .09, y + .04, .76); s.bar('iron', (x, y, 0), (x, y, .3), .03, 8)


def laundry(s, x0, x1, y, z, n=5):
    s.bar('iron', (x0, y, z), (x1, y, z), .004, 5); x = x0 + .1
    for i in range(n):
        w = s.rnd.uniform(.22, .5); h = s.rnd.uniform(.35, .75)
        if x + w > x1 - .05: break
        c = s.rnd.choice([(.75, .74, .72), (.7, .72, .76), L(180, 70, 66), L(90, 120, 170), L(206, 190, 120), L(80, 92, 90), (.8, .8, .8)]); curtain(s, x, y - h, x + w, y, z, 'cloth', c, folds=2.2, amp=.02); x += w + s.rnd.uniform(.03, .15)


def corrugated(s, mat, x0, y0, x1, y1, z, pitch=.075, amp=.012, col=None):
    n = int((x1 - x0) / pitch * 8) + 1; X = np.linspace(x0, x1, n); t = np.clip(np.sin((X - x0) / pitch * 2 * math.pi) * 1.7, -1, 1)
    s.sheetgrid(mat, np.broadcast_to(X, (2, n)), np.broadcast_to(np.array([[y0], [y1]]), (2, n)), np.broadcast_to(z + amp * t, (2, n)), col=col)


def balcony_door(s, x0, y0, z=-1.2, style='old', kind=None, w=2.3, h=2.25, mat='paintw', wallbox=None):
    """Back wall of a loggia: door on one side, window on the other."""
    X0, Y0, X1, Y1 = wallbox; s.dz += z; dw = .72
    holes = [(x0, y0 + .02, x0 + dw, y0 + h), (x0 + dw, y0 + .85, x0 + w, y0 + h)]
    s.wall(mat, X0, Y0, X1, Y1, holes, deep=.12)
    window(s, *holes[0][:2], *holes[0][2:], style + '1', kind, .07, None); window(s, *holes[1][:2], *holes[1][2:], style + ('2' if style in ('pvc', 'brn') else '2'), kind, .07, None)
    s.box('pvc' if style == 'pvc' else 'wood_brown' if style in ('brn', 'wbr') else 'wood_white', x0 + .06, y0 + .06, -.12, x0 + dw - .06, y0 + .75, -.09)
    s.dz -= z


def clutter(s, x0, x1, y0, z0, z1):
    """Things people keep on balconies."""
    for i in range(s.rnd.randint(1, 4)):
        w, h = s.rnd.uniform(.25, .6), s.rnd.uniform(.9, 1.7); x = s.rnd.uniform(x0, x1 - w); c = s.rnd.choice([L(170, 130, 90), L(190, 186, 176), L(96, 110, 124), L(140, 90, 70), L(120, 120, 116)])
        s.box('cloth', x, y0, z0, x + w, y0 + h, s.rnd.uniform(z0 + .3, z1), col=c)


def pipe(s, x, y0, y1, z=.07, r=.045, mat='zinc', col=None):
    k = dict(col=col) if col else {}
    s.bar(mat, (x, y0, z), (x, y1, z), r, 10, **k)
    for y in np.arange(y0 + .5, y1, 1.45): s.box(mat, x - r * 1.35, y, 0, x + r * 1.35, y + .04, z + r * 1.2, **k)


def steel_door(s, x0, y0, x1, y1, z=-.12, col=L(96, 70, 56), panels=2, intercom=True):
    s.box('door', x0, y0, z - .05, x1, y1, z, col=tuple(c * 2 for c in col)); w = x1 - x0; h = y1 - y0; frame(s, 'door', x0, y0, x1, y1, z + .02, .05, .05, col=tuple(c * 1.6 for c in col))
    for i in range(panels):
        a = y0 + .12 + i * (h - .16) / panels; frame(s, 'door', x0 + .14, a, x1 - .14, a + (h - .16) / panels - .1, z + .012, .02, .02, col=tuple(c * 1.7 for c in col))
    s.box('steel', x1 - .16, y0 + 1.0, z, x1 - .12, y0 + 1.16, z + .05)
    if intercom: s.box('steel', x1 + .10, y0 + 1.25, 0, x1 + .24, y0 + 1.55, .02); s.box('dark', x1 + .12, y0 + 1.42, .02, x1 + .22, y0 + 1.52, .025)
