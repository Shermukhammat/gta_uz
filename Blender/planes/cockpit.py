"""The cockpits of the fighters as one sees them from the pilot's seat: panels, switches, screens, seat, stick and gas lever of each real aircraft.
  python3 cockpit.py <Assets> [ids] [--out <folder>]
Takes the crude inside out of the near level of Planes/Models/<id>.kmesh (once; it comes after roof.py, lift.py and surfaces.py) and writes <id>_cockpit.kmesh:
four shapes in corner colours for the material UZ/KitBuilding: 0 everything that stands still, 1 the ejection seat from the hips of who sits in it, 2 the stick from
its joint, 3 the gas lever from its middle place. "cockpit" in <id>.json: eye, joints, where the hands hold, and every screen: left lower corner, its way to the right
and its way up. What the screens show is drawn by the game (JetScreens.cs). With --out nothing of the game changes: all files go to that folder.
What the real ones have: J-10C three colour screens under a wide glass, stick in the middle; Su-57 two large screens side by side, a wide glass, stick in the middle;
F-22 a large screen with one at each side and one below, two small ones at the top, stick at the right; F-35 one screen over the whole width, no glass, stick at the
right, lever that slides. Lettering is only hinted at. Unity space, metres, zero = middle of the plane. Needs bpy and numpy."""
import sys, os, json, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gear as G
from solids import *
V = lambda *a: np.array(a, float)
# ------------------------------------------------------------------ colours (linear)
BLACK, DARK, MID, LIGHT, RUBBER = (.012, .013, .014), (.030, .032, .035), (.085, .09, .095), (.20, .21, .215), (.018, .018, .019)
STEEL, WHITE, YELLOW, RED, GREEN, CLOTH, STRAP = (.34, .35, .36), (.62, .63, .60), (.72, .50, .03), (.50, .02, .015), (.03, .30, .09), (.060, .068, .050), (.16, .17, .13)
JETS = dict(
    # wall, plate under the switches, switch boxes; z behind the seat and where the glass ends in front (from the hips); floor; panel: half width, lower and upper edge, place
    j10=dict(wall=(.13, .17, .18), plate=(.026, .028, .030), tile=(.055, .058, .062), back=-.70, front=1.22, floor=-.32, wide=.315, low=.17, high=.50, z=.74, hood=.535, lean=14, stick='mid', hud=(.29, .27, .525, .80), cloth=(.055, .065, .050), area=(3.95, 5.95, .20, (23,)), box=(3.6, 6.9)),
    su57=dict(wall=(.15, .19, .22), plate=(.040, .046, .052), tile=(.075, .088, .098), back=-.47, front=1.30, floor=-.42, wide=.40, low=.13, high=.44, z=.70, hood=.462, lean=14, stick='mid', hud=(.30, .27, .470, .72), cloth=(.045, .055, .060), area=(6.0, 7.9, -.36, (13, 14)), box=(5.2, 8.6)),
    f22=dict(wall=(.085, .09, .095), plate=(.022, .023, .025), tile=(.046, .048, .051), back=-1.05, front=1.45, floor=-.47, wide=.40, low=.15, high=.49, z=.70, hood=.512, lean=13, stick='side', hud=(.29, .27, .515, .78), cloth=(.060, .066, .048), area=(5.0, 7.3, -.10, (5,)), box=(4.6, 8.0)),
    f35=dict(wall=(.095, .10, .105), plate=(.024, .025, .027), tile=(.050, .052, .055), back=-.60, front=1.45, floor=-.28, wide=.43, low=.17, high=.47, z=.68, hood=.50, lean=16, stick='side', hud=None, cloth=(.052, .056, .046), area=(4.05, 5.95, -.12, ()), box=(3.4, 6.9), strip=((.32, .39, .2), (.40, .48, .70))))


# ------------------------------------------------------------------ the old inside goes
def pieces(p, t):
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    w = np.unique(np.round(p / .0005).astype(int), axis=0, return_inverse=True)[1].ravel(); q = w[t]; n = w.max() + 1
    return connected_components(coo_matrix((np.ones(len(q) * 2), (np.r_[q[:, 0], q[:, 1]], np.r_[q[:, 1], q[:, 2]])), (n, n)), False)[1][q[:, 0]]


def across(T):
    """-> f(y, z, side): how far out the skin is; what lies before it does not count"""
    def f(y, z, side=-1, most=1.):
        x = 0.; last = None
        for _ in range(12):
            h = T.ray_cast(Vector((x, y, z)), Vector((side, 0, 0)), most - abs(x))
            if h[0] is None: break
            x = h[0].x + side * .002
            if h[1].x * side > .12: last = abs(h[0].x)
        return last
    return f


def empty(l, d):
    """the near level without the old inside -> (level, skin of the hull as a function)"""
    p = l['p']; m = np.concatenate([[k] * len(x) for k, x in l['s']]); t = np.concatenate([np.array(x) for _, x in l['s']]); c = pieces(p, t); z0, z1, low, stay = d['area']; old = np.zeros(len(t), bool)
    for i in np.unique(c):
        s = c == i; v = p[t[s]].reshape(-1, 3); a, b = v.min(0), v.max(0)
        if a[0] > -.42 and b[0] < .42 and a[1] > -.33 and a[2] > d['box'][0] - .9 and b[2] < d['box'][1] and i not in stay: old |= s
    old &= m != 'glass'; f = across(BVHTree.FromPolygons(p.tolist(), t[(m != 'glass') & ~old].tolist())); mid = p[t].mean(1)
    for k in np.where((mid[:, 2] > z0) & (mid[:, 2] < z1) & (mid[:, 1] > low) & (mid[:, 1] < 1.5) & (abs(mid[:, 0]) < .62) & (m != 'glass') & ~old & ~np.isin(c, stay))[0]:
        x = f(mid[k, 1], mid[k, 2], -1 if mid[k, 0] <= 0 else 1); old[k] = abs(mid[k, 0]) < (x - .02 if x else 9)
    q = dict(l); q['s'] = [(k, t[(m == k) & ~old]) for k, _ in l['s']]; used = np.zeros(len(p), bool); used[t[~old]] = True; to = np.cumsum(used) - 1
    q.update({k: l[k][used] for k in ('p', 'n', 'u', 'c')}); q['s'] = [(k, to[x]) for k, x in q['s'] if len(x)]; return q, f, int(old.sum())


SHELF = .045                                                                  # m of skin that stay inside the glass, under the rim
def border(d, J, t, glass, sills):
    """where skin and glass meet: z, half width there, height there, height of the inner edge; and over(x, z) = the top of the skin"""
    hips = V(*[J['roof']['seat'][a] for a in 'xyz']); T = tree(t); table = np.array(sills, float).T; zs = np.arange(d['back'], d['front'] + .06, .05) + hips[2]; R = []
    def over(x, z):
        e = float(np.interp(z, *table)); y = e + .16
        for _ in range(6):
            h = T.ray_cast(Vector((x, y, z)), Vector((0, -1, 0)), .5)
            if h[0] is None: return None
            if h[1].y > .25: return h[0].y
            y = h[0].y - .002
    for z in zs:
        g = None
        for x in np.arange(.20, .66, .005):
            y = max((q for q in (over(s * x, z) for s in (-1, 1)) if q), default=None)
            if y is None: continue
            w = glass.ray_cast(Vector((0, y + .008, z)), Vector((1, 0, 0)), 1.)[0]
            if w is not None and w.x <= x: g = (x, y); break
        R.append(g)
    ok = np.array([g is not None for g in R]); G_ = np.array([g for g in R if g]); gx, gy = (np.interp(zs, zs[ok], G_[:, k]) for k in (0, 1)); soft = lambda q: np.convolve(np.pad(np.median(np.stack([np.pad(q, 2, 'edge')[j:j + len(q)] for j in range(5)]), 0), 2, 'edge'), np.ones(5) / 5, 'valid'); gx, gy = soft(gx), soft(gy)
    ey = soft(np.array([max(y, over(-x + SHELF, z) or 0, over(x - SHELF, z) or 0) for x, y, z in zip(gx, gy, zs)])); return dict(z=zs, gx=gx, gy=gy, ey=ey), over


def trim(l, d, J, edge):
    """the skin inside the rim goes: nothing of the hull may hang over the switches"""
    import roof as R; hips = V(*[J['roof']['seat'][a] for a in 'xyz']); z, x = edge['z'], edge['gx'] - SHELF + .006; k = z <= hips[2] + d['front'] - .08; z, x = z[k], x[k]; S = []; T = []; P = []
    for m, t in l['s']:
        q = l['p'][t]; near = (abs(q[..., 0]).min(1) < x.max()) & (q[..., 2].max(1) > z[0]) & (q[..., 2].min(1) < z[-1]) & (q[..., 1].max(1) > edge['gy'].min() - .05) & (q[..., 1].min(1) > hips[1] - .2) & (q[..., 1].mean(1) < np.interp(q[..., 2].mean(1), edge['z'], edge['gy']) + .09) & (m != 'glass')
        if m != 'glass': near &= np.array([not (len(set(np.round(a[:, 2], 2))) == 1) for a in q]) if len(q) else near          # not the wall behind the seat
        S.append((m, t[~near]))
        for c in t[near]:
            Q = R.corners(l, c); a, b = R.split(Q, z[0] - Q[:, 2]); out_ = [a]; Q = b
            if Q is not None: a, Q = R.split(Q, Q[:, 2] - z[-1]); out_.append(a)
            for z0, z1, x0, x1 in zip(z, z[1:], x, x[1:]):
                if Q is None: break
                a, Q = R.split(Q, z1 - Q[:, 2])
                if a is None: continue
                e = x0 + (x1 - x0) * (a[:, 2] - z0) / (z1 - z0); u, v = R.split(a, a[:, 0] - e); out_.append(u)
                if v is not None: out_.append(R.split(v, -v[:, 0] - (x0 + (x1 - x0) * (v[:, 2] - z0) / (z1 - z0)))[0])
            P += [a for a in out_ if a is not None]
    q = dict(l); q['s'] = [(m, t) for m, t in S if len(t)]; return R.add(q, R.level({'body': P})) if P else q


def crumbs(l, d, hips):
    """what is left of the old frames: small loose pieces in the room"""
    p = l['p']; m = np.concatenate([[k] * len(x) for k, x in l['s']]); t = np.concatenate([np.array(x) for _, x in l['s']]); c = pieces(p, t); gone = np.zeros(len(t), bool)
    for i, n in zip(*np.unique(c, return_counts=True)):
        if n < 60:
            s = c == i; v = p[t[s]].reshape(-1, 3) - hips
            if not (m[s] == 'glass').any() and abs(v[:, 0]).max() < .46 and v[:, 1].min() > -.35 and v[:, 2].min() > -1.3 and v[:, 2].max() < 1.3: gone |= s
    if 'strip' in d: v = p[t].mean(1) - hips; v[:, 0] = abs(v[:, 0]); lo, hi = d['strip']; gone |= (v > lo).all(1) & (v < hi).all(1)            # an old frame that hangs on the skin
    print('crumbs', gone.sum()); q = dict(l); q['s'] = [(k, t[(m == k) & ~gone]) for k, _ in l['s'] if ((m == k) & ~gone).any()]; return q


# ------------------------------------------------------------------ solids in a frame
class Kit:
    """Solids by colour. at(o, x, y, z) sets the frame: z is the way out of the surface."""
    def __init__(s): s.g = {}; s.at((0, 0, 0))
    def at(s, o, x=(1, 0, 0), y=(0, 1, 0), z=(0, 0, 1)): s.o = V(*o); s.m = np.array([x, y, z], float); s.flip = np.linalg.det(s.m) < 0; return s
    def add(s, c, t):
        t = np.array(t, float).reshape(-1, 3, 3) @ s.m + s.o; s.g.setdefault(tuple(c), []).append(t[:, ::-1] if s.flip else t)
    def quad(s, c, q, way):
        q = np.array(q, float); n = np.cross(q[1] - q[0], q[2] - q[0]); q = q if n @ V(*way) > 0 else q[::-1]; s.add(c, [q[[0, 1, 2]], q[[0, 2, 3]]])
    def slab(s, c, x, y, w, h, d, b=.0015, z=0.):
        """a plate with bevelled edges that lies on the surface"""
        a = [V(x + i * w / 2, y + j * h / 2, z) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; u = [p + V(0, 0, d - b) for p in a]; v = [V(x + i * (w / 2 - b), y + j * (h / 2 - b), z + d) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; r = [(v[0], v[1], v[2]), (v[0], v[2], v[3])]
        for i in range(4): j = (i + 1) % 4; r += [(a[i], a[j], u[j]), (a[i], u[j], u[i]), (u[i], u[j], v[j]), (u[i], v[j], v[i])]
        s.add(c, outward(r, V(x, y, z + d * .4)))
    def knob(s, c, x, y, r, h, n=10, z=0., top=.82):
        a = np.arange(n) * 2 * math.pi / n; e = np.stack([np.cos(a), np.sin(a)], 1); ring = lambda k, q: np.c_[e * k + (x, y), np.full(n, z + q)]; R = [ring(r, 0), ring(r, h * .8), ring(r * top, h)]; t = []
        for p, q in zip(R, R[1:]): t += [x_ for i in range(n) for x_ in ((p[i], p[(i + 1) % n], q[(i + 1) % n]), (p[i], q[(i + 1) % n], q[i]))]
        t += [(R[2][0], R[2][i], R[2][i + 1]) for i in range(1, n - 1)]; s.add(c, outward(t, V(x, y, z + h * .4)))
    def switch(s, x, y, tip=STEEL, way=1):
        s.knob(MID, x, y, .0055, .003, 6); a = V(x, y, .003); b = V(x, y + .007 * way, .019); w = .0022; q = [a + (-w, -w, 0), a + (w, -w, 0), a + (w, w, 0), a + (-w, w, 0)]; r = [b + (-w, -w, 0), b + (w, -w, 0), b + (w, w, 0), b + (-w, w, 0)]
        t = [(r[0], r[1], r[2]), (r[0], r[2], r[3])] + [x_ for i in range(4) for x_ in ((q[i], q[(i + 1) % 4], r[(i + 1) % 4]), (q[i], r[(i + 1) % 4], r[i]))]; s.add(tip, outward(t, (a + b) / 2))
    def mark(s, x, y, w, h=.0022, c=WHITE, z=.0): s.quad(c, [(x - w / 2, y - h / 2, z + .0008), (x + w / 2, y - h / 2, z + .0008), (x + w / 2, y + h / 2, z + .0008), (x - w / 2, y + h / 2, z + .0008)], (0, 0, 1))
    def pipe(s, c, P, r, n=8):
        P = np.array(P, float); r = np.broadcast_to(np.array(r, float), len(P)); D = np.gradient(P, axis=0); D /= np.linalg.norm(D, axis=1, keepdims=True); up = V(0, 1, 0) if abs(D[0, 1]) < .9 else V(1, 0, 0); R = []
        for p, d, q in zip(P, D, r): e = np.cross(d, up); e /= np.linalg.norm(e); f = np.cross(e, d); a = np.arange(n) * 2 * math.pi / n; R.append(p + q * (np.cos(a)[:, None] * e + np.sin(a)[:, None] * f))
        for i in range(len(P) - 1):
            t = [x for k in range(n) for x in ((R[i][k], R[i][(k + 1) % n], R[i + 1][(k + 1) % n]), (R[i][k], R[i + 1][(k + 1) % n], R[i + 1][k]))]; s.add(c, outward(t, (P[i] + P[i + 1]) / 2))
        for p, q, d in ((R[0], P[0], -D[0]), (R[-1], P[-1], D[-1])): s.add(c, outward([(q, p[k], p[(k + 1) % n]) for k in range(n)], q - d))
    def soft(s, c, mid, half, turn=0., b=.25, n=2):
        """a cushion: a box with round edges; turn = degrees about x, its top goes forward"""
        half = V(*half); k = np.linspace(-1, 1, 2 * n + 2); t = []; r = min(half) * 2 * b if b < .5 else min(half)
        for a in range(3):
            i, j = (a + 1) % 3, (a + 2) % 3
            for e in (-1, 1):
                g = np.zeros((len(k), len(k), 3)); g[..., a] = e; g[..., i], g[..., j] = np.meshgrid(k, k, indexing='ij'); q = g * half; core = np.clip(q, -half + r, half - r); d = q - core; L = np.linalg.norm(d, axis=-1, keepdims=True); q = core + d / np.maximum(L, 1e-9) * np.minimum(L, r)
                for x in range(len(k) - 1):
                    for y in range(len(k) - 1): A, B, C, D_ = q[x, y], q[x + 1, y], q[x + 1, y + 1], q[x, y + 1]; t += [(A, B, C), (A, C, D_)]
        t = outward(t, V(0, 0, 0)); u = math.radians(turn); R = np.array([[1, 0, 0], [0, math.cos(u), -math.sin(u)], [0, math.sin(u), math.cos(u)]]); s.add(c, t @ R.T + V(*mid))
    def level(s, ways=32, reach=.55): return shade([(c, np.concatenate(t)) for c, t in s.g.items()], ways, False, reach)
    def count(s): return sum(len(x) for t in s.g.values() for x in t)


def screen(k, c, w, h, buttons, rim=.017, deep=.012, tile=MID):
    """the frame of a screen with its keys; the frame of k lies in the panel, c = its middle"""
    x, y = c
    for a, b, p, q in ((0, h / 2 + rim / 2, w + 2 * rim, rim), (0, -h / 2 - rim / 2, w + 2 * rim, rim), (-w / 2 - rim / 2, 0, rim, h), (w / 2 + rim / 2, 0, rim, h)): k.slab(DARK, x + a, y + b, p, q, deep, .002)
    k.quad(BLACK, [(x - w / 2, y - h / 2, .002), (x + w / 2, y - h / 2, .002), (x + w / 2, y + h / 2, .002), (x - w / 2, y + h / 2, .002)], (0, 0, 1))
    n, m = buttons
    for i in range(n):
        u = x + (i - (n - 1) / 2) * w / (n + .4)
        for e in (-1, 1): k.slab(LIGHT if n < 9 else tile, u, y + e * (h / 2 + rim / 2), .0115, .0085, .0035, .001, deep)
    for i in range(m):
        v = y + (i - (m - 1) / 2) * h / (m + .4)
        for e in (-1, 1): k.slab(LIGHT if n < 9 else tile, x + e * (w / 2 + rim / 2), v, .0085, .0115, .0035, .001, deep)


def box_of_switches(k, x0, x1, y0, y1, tile, rng, kind=None):
    """one box of a side console: plate, screws, switches, knobs or keys and a hint of letters"""
    w, h = x1 - x0, y1 - y0; x, y = (x0 + x1) / 2, (y0 + y1) / 2; k.slab(tile, x, y, w - .003, h - .003, .006, .0015); o = k.o.copy(); k.o = o + k.m[2] * .006; kind = kind or rng.choice(['switches', 'knobs', 'keys', 'mixed'])
    for a in (-1, 1):
        for b in (-1, 1): k.knob(MID, x + a * (w / 2 - .007), y + b * (h / 2 - .007), .003, .0008, 5)
    k.mark(x, y1 - .0095, w * .34)
    nx = max(1, int((w - .03) / .030)); ny = max(1, int((h - .030) / .036)); X = [x + (i - (nx - 1) / 2) * (w - .03) / max(nx, 1) for i in range(nx)]; Y = [y - .004 + (i - (ny - 1) / 2) * .036 for i in range(ny)]
    if kind == 'keys':
        nx, ny = max(2, int((w - .024) / .018)), max(2, int((h - .03) / .018))
        for i in range(nx):
            for j in range(ny): k.slab(LIGHT if (i + j) % 7 else GREEN, x + (i - (nx - 1) / 2) * .018, y - .004 + (j - (ny - 1) / 2) * .018, .0135, .0135, .004, .001)
    else:
        for j, b in enumerate(Y):
            for a in X:
                q = kind if kind != 'mixed' else ('switches', 'knobs')[j % 2]
                if q == 'switches': k.switch(a, b - .004, RED if rng.random() < .07 else STEEL, 1 if rng.random() < .6 else -1); k.mark(a, b + .0135, .011); k.mark(a, b - .017, .008)
                else:
                    r = .0105 if rng.random() < .6 else .008; k.knob(BLACK, a, b - .002, r, .013, 10); u = rng.random() * 6.28; p = V(math.cos(u), math.sin(u)); e = V(-p[1], p[0]) * .0009; z = .0136
                    k.quad(WHITE, [(*(V(a, b - .002) + p * .001 + e), z), (*(V(a, b - .002) + p * r * .78 + e), z), (*(V(a, b - .002) + p * r * .78 - e), z), (*(V(a, b - .002) + p * .001 - e), z)], (0, 0, 1)); k.mark(a, b + .0135, .013)
    k.o = o


def chair(d):
    """the ejection seat, zero = the hips"""
    k = Kit(); c = d['cloth']; k.soft(c, (0, -.155, .13), (.205, .055, .235), 6, .45); k.soft(DARK, (0, -.30, .09), (.225, .11, .25), 0, .12)
    k.soft(c, (0, .26, -.215), (.185, .30, .045), -12, .45); k.soft(c, (0, .10, -.165), (.17, .085, .035), -12, .5); k.soft(DARK, (0, .28, -.285), (.235, .50, .05), -12, .15); k.soft(DARK, (0, .80, -.375), (.185, .155, .075), -12, .25); k.soft(RUBBER, (0, .80, -.300), (.125, .095, .030), -12, .5)
    for s in (-1, 1):
        k.soft(DARK, (.225 * s, -.13, .06), (.022, .10, .24), 0, .4); k.pipe(STEEL, [(.19 * s, -.40, -.19), (.19 * s, .92, -.475)], .020, 6)                                            # its rails
        k.soft(STRAP, (.085 * s, .30, -.160), (.024, .24, .006), -12, .5, 1); k.soft(STEEL, (.085 * s, .44, -.185), (.028, .018, .010), -12, .3, 1); k.pipe(STEEL, [(.145 * s, .72, -.285), (.145 * s, .90, -.325)], .016, 8)
        k.soft(RED if s > 0 else MID, (.225 * s, -.02, .22), (.014, .012, .045), 0, .4, 1)
    P = [(-.052, -.115, .345), (-.050, -.03, .36), (-.030, .005, .365), (.030, .005, .365), (.050, -.03, .36), (.052, -.115, .345)]; k.pipe(YELLOW, P, .0095, 8)
    for a, b in zip(P, P[1:]): q = (V(*a) + V(*b)) / 2; u = (V(*b) - V(*a)) * .16; k.pipe(BLACK, [q - u, q + u], .0102, 8)
    for s in (-1, 1):                                                          # the face curtain's two yellow and black edges on the head box
        for i in range(5): k.soft(YELLOW if i % 2 == 0 else BLACK, (s * .178, .70 + i * .045, -.335 - i * .0095), (.010, .0225, .012), -12, .2, 1)
    return k


def grip(k, o, s=1.):
    """the handle of a stick: o = its foot; about 15 cm high, leans a little forward"""
    o = V(*o); k.pipe(RUBBER, [o, o + (0, .02, 0), o + (0, .045, .004), o + (0, .085, .010), o + (0, .115, .010), o + (0, .135, .004)], [.021, .019, .0165, .0195, .024, .020], 10); k.soft(BLACK, o + (0, .135, .004), (.027, .019, .027), 8, .45); k.soft(BLACK, o + (0, .012, 0), (.031, .009, .034), 0, .45)
    k.knob(STEEL, 0, 0, .001, .001, 3, -9); old = (k.o.copy(), k.m.copy(), k.flip); k.at(o + (0, .152, .002), (1, 0, 0), (0, 0, 1), (0, 1, 0)); k.knob(MID, -.010, -.004, .0075, .007, 8); k.knob(RED, .012, -.006, .0055, .006, 8); k.knob(LIGHT, .002, .014, .006, .005, 8); k.o, k.m, k.flip = old
    k.soft(RED, o + (0, .108, .033), (.006, .014, .006), 20, .4, 1)            # the trigger


def sticks(d):
    """-> stick and lever from their joints, and where his wrist is when the hand lies on each"""
    k = Kit()
    if d['stick'] == 'mid':
        k.soft(RUBBER, (0, .02, 0), (.052, .030, .052), 0, .5); k.soft(RUBBER, (0, .055, -.004), (.034, .022, .034), 0, .5); k.pipe(DARK, [(0, .04, 0), (0, .12, -.022), (0, .20, -.034)], .0135, 8); grip(k, (0, .19, -.033)); hold = V(.072, .250, -.045)
    else: k.soft(RUBBER, (0, .008, 0), (.040, .018, .040), 0, .5); grip(k, (0, .018, 0)); hold = V(.082, .096, -.036)
    g = Kit(); g.pipe(STEEL, [(-.022, -.005, 0), (-.022, .05, 0)], .010, 8); g.pipe(STEEL, [(.022, -.005, 0), (.022, .05, 0)], .010, 8); g.soft(RUBBER, (0, .066, 0), (.036, .024, .060), -4, .42); g.soft(BLACK, (-.002, .076, .050), (.033, .024, .022), 14, .45)
    g.at((.036, .070, .02), (0, 0, 1), (0, 1, 0), (1, 0, 0)); g.knob(MID, 0, 0, .0085, .007, 8); g.knob(RED, -.026, .003, .0055, .006, 8); g.knob(LIGHT, .024, .004, .0055, .006, 8); return k, g, hold, V(-.006, .072, -.022)


def inside(i, d, J, hull, glass, edge, over):
    """everything that stands still -> (kit, places)"""
    hips = V(*[J['roof']['seat'][a] for a in 'xyz']); R = ROOFS[i]; rng = np.random.default_rng(7); k = Kit(); k.at(hips); F = d['floor']; Z0, Z1 = d['back'], d['front']
    skin = lambda y, z: min((x for s in (-1, 1) for x in [hull(y + hips[1], z + hips[2], s)] if x), default=None); W = {}
    zs, gx, gy, ey = (edge[a] for a in ('z', 'gx', 'gy', 'ey')); zs = zs - hips[2]; gy = gy - hips[1]; ey = ey - hips[1]; seam, side = (lambda z: float(np.interp(z, zs, gx))), (lambda z: float(np.interp(z, zs, gx)) - SHELF); sill = lambda z: float(np.interp(z, zs, ey)); low = lambda z: float(np.interp(z, zs, gy))
    def wall(y, z):
        """half the room at this height, a little inside the skin; above the sill what the glass leaves"""
        q = (round(y, 2), round(z, 2))
        if q not in W:
            g = glass.ray_cast(Vector((0, q[0] + hips[1], q[1] + hips[2])), Vector((1, 0, 0)), 1.)[0]; s = skin(*q); e = sill(q[1])
            W[q] = (s - .022 if s else None) if q[0] < e - .015 else (g.x - .018 if g else s - .03 if s else None)
        return W[q]
    rows = np.linspace(0, 1, 6)
    def at(z, v):
        e = sill(z) - .012; y = F + (e - F) * v; x = min([.50, side(z) + .012 + .9 * max(0., e - y)] + [q for q in (skin(y, z),) if q]) - .024; return V(x, y, z)
    for a, b in zip(zs, zs[1:]):
        for v, w in zip(rows, rows[1:]):
            q = [at(a, v), at(b, v), at(b, w), at(a, w)]
            for s in (-1, 1): k.quad(d['wall'], [p * V(s, 1, 1) for p in q], (-s, 0, 0))
        for s in (-1, 1):                                                     # the rim over the edge of the hull: a rubber seal and a dark ledge
            ea, eb = sill(a), sill(b); xa, xb = side(a), side(b); L = lambda x, y, z: V(s * x, y, z); ya, yb = at(a, 1), at(b, 1)
            k.quad(DARK, [L(seam(a) + .004, low(a) + .010, a), L(seam(b) + .004, low(b) + .010, b), L(xb, eb + .012, b), L(xa, ea + .012, a)], (0, 1, 0)); k.quad(RUBBER, [L(xa, ea + .012, a), L(xb, eb + .012, b), L(xb - .016, eb + .002, b), L(xa - .016, ea + .002, a)], (-s * .5, 1, 0))
            k.quad(RUBBER, [L(xa - .016, ea + .002, a), L(xb - .016, eb + .002, b), L(xb - .016, eb - .022, b), L(xa - .016, ea - .022, a)], (-s, 0, 0)); k.quad(DARK, [L(xa - .016, ea - .022, a), L(xb - .016, eb - .022, b), L(yb[0] + .004, eb - .024, b), L(ya[0] + .004, ea - .024, a)], (0, -1, 0))
    k.quad(d['wall'], [(-.5, F, Z0), (.5, F, Z0), (.5, F, Z1), (-.5, F, Z1)], (0, 1, 0)); zb = -.46; ys = sill(zb) - .02; x = at(zb, .9)[0]                                         # floor; the wall behind the seat and the deck behind that
    k.quad(d['wall'], [(-x, F, -.34), (x, F, -.34), (x, ys, zb), (-x, ys, zb)], (0, 0, 1))
    for a, b in zip(zs, zs[1:]):
        if a < zb: k.quad(DARK, [(-at(a, 1)[0], min(sill(a) - .02, ys), a), (at(a, 1)[0], min(sill(a) - .02, ys), a), (at(b, 1)[0], min(sill(b) - .02, ys), b), (-at(b, 1)[0], min(sill(b) - .02, ys), b)], (0, 1, 0))
    k.quad(d['wall'], [(-.5, F, 1.10), (.5, F, 1.10), (.5, d['low'] + .1, 1.10), (-.5, d['low'] + .1, 1.10)], (0, 0, -1))
    for s in (-1, 1):                                                         # pedals
        k.soft(STEEL, (.115 * s, F + .13, .99), (.048, .062, .008), 24, .3, 1); k.pipe(DARK, [(.115 * s, F + .10, 1.0), (.115 * s, F + .22, 1.09)], .010, 6)
        for q in range(3): k.soft(RUBBER, (.115 * s, F + .095 + q * .034, .972 + q * .015), (.042, .005, .005), 24, .3, 1)
    # ---- the consoles at both sides
    C = .165; C0, C1 = -.28, d['z'] - .01; inner = .248; places = {}
    for s in (-1, 1):
        z = np.arange(C0, C1 + .07, .08); z[-1] = C1; o = [max(inner + .05, at(q, np.clip((C - F) / (sill(q) - .012 - F), 0, 1))[0] + .004) for q in z]
        for a, b, p, q in zip(z, z[1:], o, o[1:]): k.quad(d['plate'], [(s * inner, C, a), (s * p, C, a), (s * q, C, b), (s * inner, C, b)], (0, 1, 0)); k.quad(d['wall'], [(s * inner, F, a), (s * inner, C, a), (s * inner, C, b), (s * inner, F, b)], (-s, 0, 0))
        k.soft(RUBBER, (s * inner, C - .004, (C0 + C1) / 2), (.008, .010, (C1 - C0) / 2), 0, .5, 1); k.quad(d['wall'], [(s * inner, F, C0), (s * o[0], F, C0), (s * o[0], C, C0), (s * inner, C, C0)], (0, 0, -1)); out_ = lambda q: float(np.interp(q, z, o)) - .006
        busy = [(.20, .50)] if s < 0 or d['stick'] == 'side' else []; q = C0 + .01; kinds = ['switches', 'knobs', 'mixed', 'keys', 'switches', 'mixed', 'knobs', 'keys']; n = 0 if s < 0 else 3; gaps = []; a = q
        while a < C1 - .05:
            b = min(a + (.085, .11, .075, .10)[(n + (s > 0)) % 4], C1 - .004)
            for u, v in busy:
                if a < u < b: b = u
                elif u <= a < v: b = v; gaps.append((a, b))
            if not any(a >= u - 1e-6 and a < v for u, v in busy) and b - a > .035:
                w = min(out_(a), out_(b)); k.at(hips + (0, C, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0)); two = w - inner > .16; m = (inner + .012, (inner + .012 + w) / 2, w) if two else (inner + .012, w)
                for e, g in zip(m, m[1:]): box_of_switches(k, *((e, g) if s > 0 else (-g, -e)), a, b, d['tile'], rng, kinds[n % 8]); n += 1
                k.at(hips)
            a = b
        for a, b in gaps:                                                     # the bed of the lever or of the stick at the side
            w = min(out_(a), out_(b)); x = (inner + w) / 2; k.soft(d['tile'], (s * x, C + .012, (a + b) / 2), ((w - inner) / 2 - .004, .018, (b - a) / 2 - .003), 0, .3); places[s] = V(s * (inner + .050), C + .030, (a + b) / 2)
            if s < 0: k.soft(BLACK, (s * (inner + .050), C + .0295, (a + b) / 2), (.032, .003, .125), 0, .5, 1); [k.soft(WHITE, (s * (inner + .010), C + .0295, (a + b) / 2 - .11 + q * .055), (.006, .0016, .0012), 0, .3, 0) for q in range(5)]
    if d['stick'] == 'side': k.soft(RUBBER, (places[1][0] + .005, C + .030, .06), (.045, .026, .115), 0, .45)                                                                       # the rest for his arm
    else: places[1] = V(0, -.02, .395); k.soft(d['tile'], (0, F + .10, .425), (.075, .14, .085), 0, .2)
    k.pipe(RUBBER, [(.0 - at(z, .78)[0] + .004, at(z, .74)[1], z) for z in np.arange(-.25, C1, .12)], .012, 6); k.pipe(MID, [(at(z, .78)[0] - .004, at(z, .74)[1], z) for z in np.arange(-.25, C1, .12)], .009, 6)
    # ---- the panel
    t = math.radians(d['lean']); Y = V(0, math.cos(t), math.sin(t)); N = V(0, math.sin(t), -math.cos(t)); o = V(0, d['low'], d['z']); high = (d['high'] - d['low']) / math.cos(t); P = lambda u, v, n=0.: o + V(u, 0, 0) + Y * v + N * n; rim = []
    for v in np.linspace(-.02, high, 8): p = P(0, v); rim.append((v, max(.20, min(.52, (wall(p[1], p[2] - .03) or .47) - .002, side(p[2]) - .012 + .8 * max(0., sill(p[2]) - .03 - p[1])))))
    wide = lambda v: float(np.interp(v, *np.array(rim).T)); panel = lambda: k.at(hips + o, (1, 0, 0), Y, N)
    for (a, wa), (b, wb) in zip(rim, rim[1:]): k.quad(d['plate'], [P(-wa, a), P(wa, a), P(wb, b), P(-wb, b)], N)
    a = rim[0]; k.quad(DARK, [P(-a[1], a[0]), P(a[1], a[0]), (a[1], C - .03, 1.08), (-a[1], C - .03, 1.08)], (0, -1, 0)); S = []
    def show(kind, u, v, w, h, n=.0035): q = hips + P(u - w / 2, v - h / 2, n); S.append(dict(kind=kind, at=q, right=V(w, 0, 0), up=Y * h))
    panel(); r = lambda u0, u1, v0, v1, kind: box_of_switches(k, u0, u1, v0, v1, d['tile'], rng, kind)
    if i == 'j10':
        for kind, u, v, w, h in (('fly', -.180, .150, .135, .185), ('map', 0, .122, .145, .190), ('jet', .180, .150, .135, .185)): screen(k, (u, v), w, h, (4, 5)); show(kind, u, v, w, h)
        k.slab(d['tile'], 0, .291, .190, .082, .020, .003); k.o = k.o + N * .020
        for q in range(12): k.slab(LIGHT, -.030 + (q % 4) * .020, .271 + (q // 4) * .020, .0155, .0155, .004, .001)
        k.knob(BLACK, -.072, .285, .012, .014); k.knob(BLACK, .072, .285, .012, .014); show('pad', 0, .3245 - .0, .100, .012, .0215); panel(); r(-.305, -.283, .03, .28, 'keys') if wide(.15) > .30 else None
    elif i == 'su57':
        for kind, u in (('fly', -.168), ('map', .168)): screen(k, (u, .168), .300, .225, (10, 7)); show(kind, u, .168, .300, .225)
        screen(k, (.245, -.005), .105, .065, (0, 0), .010); show('mini', .245, -.005, .105, .065); r(-.335, -.215, -.040, .030, 'switches'); r(-.205, -.085, -.040, .030, 'keys'); r(.075, .180, -.040, .030, 'knobs'); k.slab(d['tile'], 0, .303, .26, .030, .012, .002); k.o = k.o + N * .012
        for q in range(11): k.slab(LIGHT, (q - 5) * .021, .303, .016, .015, .004, .001)
        panel()
    elif i == 'f22':
        screen(k, (0, .150), .200, .200, (5, 5)); show('map', 0, .150, .200, .200)
        for kind, u in (('fly', -.215), ('jet', .215)): screen(k, (u, .125), .156, .156, (5, 5)); show(kind, u, .125, .156, .156)
        for kind, u in (('mini', -.152), ('air', .152)): screen(k, (u, .295), .098, .070, (0, 0), .010); show(kind, u, .295, .098, .070)
        k.slab(d['tile'], 0, .303, .165, .078, .018, .003); k.o = k.o + N * .018
        for q in range(10): k.slab(LIGHT, -.048 + (q % 5) * .024, .283 + (q // 5) * .020, .018, .0155, .004, .001)
        show('pad', 0, .326, .120, .015, .0195); panel(); k.at(hips + (0, .0, .735), (1, 0, 0), Y, N); k.soft(DARK, (0, .035, -.06), (.096, .10, .06), 0, .12, 1); screen(k, (0, .030), .150, .150, (5, 5), .015); q = hips + V(0, 0, .735) + V(-.075, 0, 0) + Y * -.045 + N * .0035; S.append(dict(kind='air', at=q, right=V(.150, 0, 0), up=Y * .150)); panel(); S[3]['kind'] = 'mini'; S[4]['kind'] = 'gear'
    else:
        screen(k, (0, .165), .508, .203, (0, 0), .014, .010); show('wide', 0, .165, .508, .203); screen(k, (0, .012), .100, .062, (0, 0), .010); show('mini', 0, .012, .100, .062); r(-.250, -.130, -.018, .038, 'switches'); r(.130, .250, -.018, .038, 'keys'); k.slab(d['tile'], 0, .291, .30, .022, .010, .002)
    k.at(hips); q = P(-wide(.03) + .030, -.004); k.pipe(STEEL, [q, q + N * .05 + (0, .012, 0)], .005, 6); k.at(hips + q + N * .055 + (0, .012, 0), Y, (0, 0, 1), (1, 0, 0)); k.knob(WHITE, 0, 0, .017, .012, 12, -.006, .9); k.knob(RED, 0, 0, .006, .002, 8, .006); k.at(hips)                     # the lever of the wheels is a small wheel itself
    # ---- the hood over the panel, down to the edge of the hull under the windscreen
    top = P(0, high); H = d['hood']; grid = []; zz = np.r_[top[2] - .055, np.linspace(top[2] - .02, Z1, 9)]
    end = over(0., Z1 + hips[2]); end = max(end - hips[1] + .008 if end else 0, sill(Z1) + .012)
    for z in zz:                                                              # up along the glass at the left, over to the right, down again
        f = np.clip((z - top[2]) / (Z1 - top[2]), 0, 1); roof = glass.ray_cast(Vector((0, sill(z) + hips[1] + .02, z + hips[2])), Vector((0, 1, 0)), 2.)[0]; e = sill(z) + .008; y = H - (H - end) * f ** 1.6; y = max(e + .004, min(y, (roof.y - hips[1] - .05) if roof else y)); up = []; last = seam(z) - .003
        for v in np.linspace(0, 1, 5): yy = e + (y - .022 - e) * v; last = min(last, (wall(yy + .01, z) or last) if yy > e + .015 else last); up.append((max(last, .10), yy))
        xt = up[-1][0]; row = [(-a, b) for a, b in up] + [(-xt * .93, y - .006), (-xt * .75, y), (-xt * .35, y + .004), (0, y + .005), (xt * .35, y + .004), (xt * .75, y), (xt * .93, y - .006)] + up[::-1]; grid.append([V(a, b, z) for a, b in row])
    for a, b in zip(grid, grid[1:]):
        for p, q, c, e in zip(a, a[1:], b[1:], b): k.quad(RUBBER, [p, q, c, e], (0, 1, .15))
    for p, q in zip(grid[0], grid[0][1:]): k.quad(DARK, [p, q, q - (0, .016, -.004), p - (0, .016, -.004)], (0, 0, -1)); k.quad(BLACK, [p - (0, .016, -.004), q - (0, .016, -.004), q * V(1, 1, 0) + V(0, -.016, top[2] + .03), p * V(1, 1, 0) + V(0, -.016, top[2] + .03)], (0, -1, 0))
    k.quad(BLACK, [(grid[1][4][0] - .01, top[1] - .03, top[2] + .004), (-grid[1][4][0] + .01, top[1] - .03, top[2] + .004), (-grid[1][4][0], H + .002, top[2] + .004), (grid[1][4][0], H + .002, top[2] + .004)], (0, 0, -1))
    if d['hud']:                                                              # the glass the signs float on: two posts, the lamp under it; the glass itself is drawn with the signs
        w, h, y, z = d['hud']; k.soft(BLACK, (0, y - .012, z + .07), (w * .40, .022, .085), 0, .25); k.soft(DARK, (0, y + .012, z + .075), (w * .26, .006, .050), 0, .3, 1); u = V(0, math.cos(.70), -math.sin(.70))
        for s in (-1, 1): q = V(s * (w / 2 + .005), y - .01, z + .045); k.pipe(DARK, [q, q + u * (h * .60)], .0045, 6); k.pipe(DARK, [q + (0, 0, .07), q + u * (h * .42)], .0035, 6)
        S.append(dict(kind='hud', at=hips + V(-w / 2, y, z + .045), right=V(w, 0, 0), up=u * h))
    else: S.append(dict(kind='hud', at=hips + V(-.20, .56, .88), right=V(.40, 0, 0), up=V(0, .24, 0)))
    for s in (-1, 1) if i != 'j10' else (1,): z = .50; q = at(z, 1); k.pipe(STEEL, [(s * (side(a) - .024), sill(a) - .035 - .012 * b, a) for a, b in ((z - .10, 0), (z - .085, 1.6), (z + .085, 1.6), (z + .10, 0))], .007, 6)      # handles to pull himself up; in the narrow J-10 the lever's hand is there
    return k, places, S, hips


def make(A, i, O):
    d = JETS[i]; L = G.read(A + i + '.kmesh'); J = json.load(open(A + i + '.json')); roof = G.read(A + i + '_roof.kmesh')[0]; h = V(*[J['roof']['hinge'][a] for a in 'xyz']); l = L[0]
    q = np.concatenate([l['p'][np.array(t)] for m, t in l['s'] if m == 'glass'] + [(roof['p'] + h)[np.array(t)] for m, t in roof['s']]); glass = tree(q); new, hull, n = empty(l, d)
    if 'cockpit' in J: n = 0; new = l
    skin_ = np.concatenate([new['p'][np.array(t)] for m, t in new['s'] if m != 'glass']); edge, over = border(d, J, skin_, glass, ROOFS[i]); print(i, 'edge', [f'{a - J["roof"]["seat"]["z"]:.2f} {b:.2f} {c - J["roof"]["seat"]["y"]:.2f}' for a, b, c in zip(edge['z'], edge['gx'], edge['gy'])][::3])
    if n: new = crumbs(trim(new, d, J, edge), d, V(*[J['roof']['seat'][a] for a in 'xyz']))
    k, places, S, hips = inside(i, d, J, hull, glass, edge, over); stick, lever, hs, hl = sticks(d); parts = [k.level(), chair(d).level(), stick.level(24, .2), lever.level(24, .2)]; say = [x.count() for x in (k, chair(d), stick, lever)]
    J['cockpit'] = dict(eye=G.xyz(hips + (0, .70, -.06)), stick=G.xyz(hips + places[1]), stickHold=G.xyz(hs), lever=G.xyz(hips + places[-1]), leverHold=G.xyz(hl), middle=d['stick'] == 'mid', screens=[dict(kind=s['kind'], at=G.xyz(s['at']), right=G.xyz(s['right']), up=G.xyz(s['up'])) for s in S])
    L[0] = new; G.write(O + i + '.kmesh', L); G.write(O + i + '_cockpit.kmesh', parts); [J['ladder'].update({a: G.xyz(hips + b)}) for a, b in (('stick', places[1] + hs), ('lever', places[-1] + hl + (0, 0, -.085)))]; json.dump(J, open(O + i + '.json', 'w'), indent=1, ensure_ascii=False); print(i, 'old inside', n, 'triangles away; new', say, 'sum', sum(say), 'corners', [len(x['p']) for x in parts], [s['kind'] for s in S])


if __name__ == '__main__':
    from roof import ROOFS as R_; ROOFS = {i: R_[i]['sill'] for i in JETS}; a = sys.argv[1:]; O = None
    if '--out' in a: n = a.index('--out'); O = a[n + 1] + '/'; os.makedirs(O, exist_ok=True); a = a[:n] + a[n + 2:]
    A = a[0] + '/Planes/Models/'
    for i in a[1:] or JETS: make(A, i, O or A)
