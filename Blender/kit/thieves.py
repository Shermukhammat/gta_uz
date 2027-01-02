"""The thieves' garage: three old steel garages side by side at the end of a yard way. The middle one is open, says that it repairs tyres,
and has a wall full of number plates. On the red one somebody has sprayed a mask.
    python3 -I thieves.py <folder>      writes thieves.bytes (KitMeshFile reads it); then windows.py <Assets> only=thieves
Materials: props = Kit_props; room = the same pictures, but BRIGHT times as light, because a lamp burns in there; rubber = the same, RUBBER times;
thieves = World/Signs/thieves.png (Tools/ui/thieves.py), as bright as the room. Seen in the city before Unity has built it: Tools/shade/place.py.
Axes: x right, y up, z towards the yard. (0, 0, 0) lies on the floor in the door of the middle garage. Editor/City/ThievesBuilder.cs puts it up."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_lib import *
from kmesh import Region, T
from hangar import PLACES, sheet, slab, cell

MORE = dict(gate=(6, 826, 272, 216, 3.4, 2.7), rust=(1543, 1771, 62, 62, .5, .5), tin=(1521, 1405, 216, 96, 3, 1.33))   # two door leaves of ribbed steel, rust, old sheets without their bare edges


class Sheet:
    name = 'props'
    reg = {n: Region(n, 'props', 2048, *q) for n, q in {**PLACES, **MORE}.items()}
    reg['board'], reg['plates'] = Region('board', 'thieves', 1024, 0, 0, 1024, 150, 3.6, .53), Region('plates', 'thieves', 1024, 0, 154, 1024, 346, 3.0, 1.01)


for _n in ('board', 'plates'): Sheet.reg[_n].hsize = 512
BRIGHT, RUBBER = 6.0, 2.6                                                                               # the same numbers stand in ThievesBuilder.cs
UNDER = .12                                                                                             # the roof from below lies so much lower than from above: the sun's shadow needs that much
RED, BLUE, GREEN = paint(146, 74, 58), paint(108, 130, 146), paint(106, 130, 110)                        # old paint of the three
CREAM, DARK, WOOD, BRASS, INK = paint(236, 230, 212), paint(66, 64, 62), paint(214, 196, 168), paint(206, 166, 88), paint(40, 40, 44)
# left and right end, depth, height of the walls, of the ridge, how far back its front stands, paint
A, B, C = (-5.30, -1.85, 6.1, 2.45, 2.80, -.14, RED), (-1.75, 1.95, 6.4, 2.65, 3.06, 0.0, BLUE), (2.05, 5.30, 5.8, 2.35, 2.68, -.26, GREEN)
LAMP = np.array([.1, 2.20, -4.1])                                                                       # the lamp inside
R = random.Random(5)


def kit(lod): k = Kit(Sheet, lod); k.m.mat = 'props'; k.split = 0; return k


def worn(c, by=.07): f = 1 + R.uniform(-by, by * .6); return tuple(min(1.0, v * f) for v in c)


def steel(k, fr, x0, y0, x1, y1, tint, ao=(.62, 1.0), w=1.5):
    """A wall of old sheets, every one a little different."""
    n = max(1, round((x1 - x0) / w)) if k.lod == 0 else 1
    for i in range(n): sheet(k, fr, x0 + (x1 - x0) * i / n, y0, x0 + (x1 - x0) * (i + 1) / n, y1, worn(tint), ao=ao, w=3.0, h=1.33, reg='tin')


def leaf(k, fr, w, h, side, tint, inner):
    """One open door leaf: fr stands in its hinge, w goes along it (negative to the other side). Outside and inside have the same picture."""
    r = k.R['gate']; u = (.02, .497) if side > 0 else (.503, .98); q = r.uv(u[0], .02, u[1], .98); a, b = min(0, w), max(0, w); P = fr.at; t = .045
    k.m.quad(P(a, .05, 0), P(b, .05, 0), P(b, h, 0), P(a, h, 0), r, uv=q, tint=tint, ao=(.75, .75, 1, 1)); k.m.quad(P(b, .05, -t), P(a, .05, -t), P(a, h, -t), P(b, h, -t), r, uv=(q[2], q[1], q[0], q[3]), tint=inner, ao=(.6, .6, .85, .85))
    if k.lod < 2: k.box(fr, a, .05, -t, b, h, 0, 'paint', 'lrt', inner, .8)
    if k.lod == 0:
        for y in (.35, h * .5, h - .4): k.box(fr, -.035, y, -.07, .035, y + .16, .03, 'rust', 'flrt')
        k.box(fr, w * .93 - .02, 1.0, 0, w * .93 + .02, 1.22, .05, 'rust', 'flrtd')


def mask(k, fr, x, y, s, tint, eye):
    """Sprayed through a stencil onto the closed doors: the same mask as its sign on the map."""
    def curve(p): a, b, c, d = (np.array(q, float) for q in p); t = np.linspace(0, 1, 12)[:, None]; return (1 - t) ** 3 * a + 3 * (1 - t) ** 2 * t * b + 3 * (1 - t) * t * t * c + t ** 3 * d
    top = np.vstack([curve(((6, 36), (20, 26), (38, 28), (50, 37))), curve(((50, 37), (62, 28), (80, 26), (94, 36)))]); low = np.vstack([curve(((6, 36), (5, 54), (14, 70), (30, 70))), curve(((30, 70), (40, 70), (44, 60), (50, 60))), curve(((50, 60), (56, 60), (60, 70), (70, 70))), curve(((70, 70), (86, 70), (95, 54), (94, 36)))])
    r = k.R['paint']; q = r.uv(.2, .3, .6, .7); F = lambda px, py, z=.006: fr.at(x + (50 - px) * s, y + (50 - py) * s, z); up, dn = (lambda px: np.interp(px, top[:, 0], top[:, 1])), (lambda px: np.interp(px, *(np.maximum.accumulate(low[:, 0]), low[:, 1])))
    for a, b in ((6.2, 49.3), (50.7, 93.8)):                                                             # the gap between the door leaves stays free
        xs = np.linspace(a, b, 13)
        for c, d in zip(xs[:-1], xs[1:]): k.m.quad(F(d, dn(d)), F(c, dn(c)), F(c, up(c)), F(d, up(d)), r, uv=q, tint=tint, nrm=fr.n)
    for e in (-1, 1):
        cs, sn = math.cos(-.16 * e), math.sin(-.16 * e); p = [(50 + 21 * e + 12 * math.cos(t) * cs - 7.4 * math.sin(t) * sn, 49 + 12 * math.cos(t) * sn + 7.4 * math.sin(t) * cs) for t in np.linspace(0, 2 * math.pi, 15)[:-1]]
        for i in range(0, 12, 2): k.m.quad(F(50 + 21 * e, 49, .010), F(*p[i], .010), F(*p[i + 1], .010), F(*p[(i + 2) % 14], .010), r, uv=q, tint=eye, nrm=fr.n)
        k.m.quad(F(50 + 21 * e, 49, .010), F(*p[12], .010), F(*p[13], .010), F(*p[0], .010), r, uv=q, tint=eye, nrm=fr.n)
    for px, n, w in ((24, 15, 1.1), (33, 30, 1.3), (63, 11, .9), (72, 24, 1.2)): y0 = dn(px) - .6; k.m.quad(F(px + w * .5, y0 + n), F(px - w * .5, y0 + n), F(px - w, y0), F(px + w, y0), r, uv=q, tint=tint, nrm=fr.n)


def padlock(k, fr, x, y): k.box(fr, x - .10, y + .05, 0, x + .10, y + .10, .03, 'rust', 'flrtd'); k.box(fr, x - .045, y - .06, .02, x + .045, y + .035, .055, 'galv', 'flrtd', BRASS); k.box(fr, x - .03, y + .03, .03, x + .03, y + .075, .042, 'galv', 'flrt')


def garage(k, g, opened=False):
    """Walls, roof and front of one garage."""
    x0, x1, D, E, top, z, tint = g; w, xm = x1 - x0, (x0 + x1) / 2; F, Bk, Rt, Lf = front(w, 0, xm, 0, z), back(w, 0, xm, 0, z - D), right(w, D, xm, 0, z - D / 2), left(w, D, xm, 0, z - D / 2); edge = worn(tint, .1); far = k.lod == 2
    steel(k, Bk, 0, 0, w, E, tint); p = k.R['paint']; q = p.uv(.1, .1, .7, .4)
    for fr, own in ((Rt, x1 > 5 or opened), (Lf, x0 < -5 or opened)):                                   # the walls between them cannot be seen, only the piece above the neighbour
        if own: steel(k, fr, 0, 2.2 if opened else 0, D, E, tint, (.72, 1.0) if not opened else 1.0)
    for fr, ao in ((F, 1.0), (Bk, .9)): k.m.quad(fr.at(0, E), fr.at(w, E), fr.at(w / 2, top), fr.at(w / 2, top), k.R['tin'], uv=k.R['tin'].uvm(0, 0, 3.0, top - E), tint=tint, ao=ao)
    # roof: two slopes of sheets, a little wider than the walls
    e, o = .11, .16; rise = top - E; sl = math.hypot(w / 2 + e, rise * (w / 2 + e) / (w / 2)); c, s = (w / 2) / math.hypot(w / 2, rise), rise / math.hypot(w / 2, rise); low = top + .045 - sl * s; grey = paint(150, 146, 140)
    for sx in (1, -1):
        fr = Frame((xm + sx * (w / 2 + e), low, z - D - .06 if sx > 0 else z + o), (0, 0, sx), (-sx * c, s, 0), (sx * s, c, 0)); n = 4 if k.lod == 0 else 1; L = D + o + .06
        for i in range(n): sheet(k, fr, L * i / n, 0, L * (i + 1) / n, sl, worn(grey, .12), ao=(.95, 1), w=1.33, h=3.0, reg='tin')
        if not far: k.plate((fr.at(0, 0, -.05), fr.at(L, 0, -.05), fr.at(L, 0), fr.at(0, 0)), 'rust', (0, .1, .5, .2))
        a, b = (F.at(-e if sx > 0 else w + e, low - .06, o), F.at(w / 2, top - .015, o)) if True else 0; h = V(0, .07, 0); k.m.quad(*((a, b, b + h, a + h) if sx > 0 else (b, a, a + h, b + h)), k.R['rust'], uv=k.R['rust'].uvm(0, 0, .5, .07))   # edge of the gable
        if not far: k.plate((fr.at(0 if sx < 0 else L - o, 0, -.03), fr.at(o if sx < 0 else L, 0, -.03), fr.at(o if sx < 0 else L, sl, -.03), fr.at(0 if sx < 0 else L - o, sl, -.03))[::-1], 'tin', (0, 0, .3, 1.33), DARK, .5)
    # steel frame of the front, rusty at its feet
    P, H = .13, E - .20
    if far: k.m.wall(F, 0, 0, w, E, k.R['gate'], uv=(.02, .02, .98, .98), tint=tint if not opened else INK, ao=.9); return
    for a, b in ((0, P), (w - P, w)):
        k.box(F, a, 0, -.10, b, E, .03, 'paint', 'flr', edge, .9)
        if k.lod == 0: k.box(F, a - .004, 0, 0, b + .004, .17, .036, 'rust', 'flrt')
    k.box(F, P, H, -.10, w - P, E, .03, 'paint', 'ftd', edge)
    if opened: return F, P, H
    r = k.R['gate']; k.m.quad(F.at(P, .04, -.035), F.at(w - P, .04, -.035), F.at(w - P, H, -.035), F.at(P, H, -.035), r, uv=r.uv(.02, .02, .98, .98), tint=tint, ao=(.72, .72, .95, .95)); k.plate((F.at(P, 0, -.06), F.at(w - P, 0, -.06), F.at(w - P, .04, -.035), F.at(P, .04, -.035)), 'cast')
    if k.lod == 0:
        for x in (P, w - P): [k.box(F, x - .035, y, -.035, x + .035, y + .17, .04, 'rust', 'flrtd') for y in (.32, H * .5, H - .5)]
        k.box(F, P + .1, .05, -.035, w - P - .1, .13, -.018, 'rust', 'ft'); padlock(k, F.moved(0, 0, -.035), w / 2, 1.02)
    return F, P, H


def tyre(k, M, r=.325, h=.21, seg=12, whole=True):
    """A tyre lying on its side at the origin, put where the matrix says. whole=False: another one lies on it."""
    m = Mesh(); m.mat = 'props'; f = r / .325; P = [(.17 * f, 0), (.30 * f, 0), (r, .04), (r, h - .04), (.30 * f, h), (.17 * f, h)]; m.lathe((0, 0, 0), P if whole else P[1:5], seg, k.R['tyre'], mat='props', urep=2)
    if whole: m.lathe((0, 0, 0), [(.17 * f, h), (.165 * f, h / 2), (.17 * f, 0)], seg, k.R['cast'], mat='props')
    m.f['rubber'] = m.f.pop('props')                                                                    # as black as in the picture it would be a hole in the shade
    k.m.merge(m, M)


def stack(k, x, y, z, n):
    for i in range(n): tyre(k, T(x + R.uniform(-.03, .03), y + i * .208, z + R.uniform(-.03, .03), R.uniform(0, 90)), whole=i == n - 1)
    k.m.disc((x, y + n * .208 - .1, z), .18, 10, k.R['cast'], mat='props')


def can(k, x, y, z, c, r=.085, h=.17): k.m.lathe((x, y, z), [(r, 0), (r, h * .16)], 9, k.R['galv'], mat='props'); k.m.lathe((x, y, z), [(r + .001, h * .16), (r + .001, h * .9)], 9, k.R['paint'], mat='props', tint=paint(*c)); k.m.lathe((x, y, z), [(r, h * .9), (r, h), (0, h * .97)], 9, k.R['galv'], mat='props')


def room(k):
    """What stands in the open garage. Its light is written into the corners afterwards (see glow)."""
    x0, x1, D, E, top, z, _ = B; E, top, x0, x1, zb, zf = E - UNDER, top - UNDER, x0 + .07, x1 - .07, -D + .07, -.10; w, d, xm = x1 - x0, zf - zb, (x0 + x1) / 2; full = k.lod == 0; nx, nz, ny = (4, 6, 3) if full else (2, 2, 1); N = lambda o, r, n: Frame(o, r, (0, 1, 0), n)
    Bk, Lf, Rt = N((x1, 0, zb), (-1, 0, 0), (0, 0, 1)), N((x0, 0, zb), (0, 0, 1), (1, 0, 0)), N((x1, 0, zf), (0, 0, -1), (-1, 0, 0)); wall = paint(206, 200, 184)   # Lf is measured from the back wall, Rt from the door
    def side(fr, L, n, reg='stucco'):
        for i in range(n):
            for j in range(ny): k.m.wall(fr, L * i / n, E * j / ny, L * (i + 1) / n, E * (j + 1) / ny, k.R[reg], uv=(.05, .05, .95, .95), tint=wall)
    side(Bk, w, nx); side(Lf, d, nz); side(Rt, d, nz); k.m.quad(Bk.at(0, E), Bk.at(w, E), Bk.at(w / 2, top - .03), Bk.at(w / 2, top - .03), k.R['stucco'], uv=k.R['stucco'].uvm(0, 0, 3, .5), tint=wall)
    for sx in (1, -1):                                                                                  # the roof from below, its frames
        for i in range(nz):
            a, b = zb + (d + .1) * i / nz, zb + (d + .1) * (i + 1) / nz; P = [(xm, top - .03, b), (xm, top - .03, a), (xm + sx * w / 2, E - .01, a), (xm + sx * w / 2, E - .01, b)]; k.m.quad(*(P if sx < 0 else [P[1], P[0], P[3], P[2]]), k.R['tin'], uv=k.R['tin'].uvm(0, 0, d / nz, 1.33), tint=paint(196, 186, 170), nrm=V(0, 0, -1))
    if full:
        for q in (-1.6, -3.3, -5.0): k.box(ground(xm, 0, q), -w / 2, E - .10, -.03, w / 2, E - .03, .03, 'rust', 'fbd')
    # the wall of number plates, between two boards
    a = (w - 3.0) / 2; k.m.wall(Bk, a, 1.28, a + 3.0, 2.29, k.R['plates'], z=.03)
    if not full: k.box(Bk, .25, .80, 0, w - .25, .88, .62, 'wood_p', 'ftd', WOOD); return
    for y in (1.22, 2.29): k.box(Bk, a - .05, y, 0, a + 3.05, y + .06, .045, 'wood_p', 'flrtd', WOOD)
    # bench along the back wall: vice, paint cans, a plate that is being made
    k.box(Bk, .25, .80, 0, w - .25, .88, .62, 'wood_p', 'flrtd', WOOD); [k.box(Bk, x, 0, .04, x + .08, .80, .58, 'rust', 'flrb') for x in (.30, w / 2 - .04, w - .38)]; k.box(Bk, .38, .22, .05, w - .38, .26, .55, 'wood_p', 'ftd', WOOD)
    k.box(Bk, .62, .88, .38, .80, 1.02, .60, 'paint', 'flrt', paint(52, 84, 120)); k.box(Bk, .58, .98, .48, .84, 1.05, .54, 'cast', 'flrtd')
    for i, (x, f, c) in enumerate(((1.10, .20, (196, 40, 32)), (1.31, .16, (238, 238, 232)), (1.20, .36, (28, 30, 34)), (1.52, .22, (36, 78, 160)), (2.72, .18, (226, 168, 40)), (2.93, .22, (60, 122, 74)))): p = Bk.at(x, .88, f); can(k, *p, c)
    for i, (x, c) in enumerate(((.55, (150, 46, 40)), (.78, (70, 74, 80)), (1.02, (214, 206, 186)))): p = Bk.at(x, .26, .30); can(k, *p, c, .10, .22)
    r = k.R['plates']; k.m.quad(Bk.at(1.86, .885, .50), Bk.at(2.38, .885, .46), Bk.at(2.39, .885, .35), Bk.at(1.87, .885, .39), r, uv=r.uv(.0215, .843, .198, .955), nrm=V(0, 1, 0))
    # left: tool board, red cabinet. right: shelf, tyres
    cell(k, Lf, 1.0, 1.08, 2.2, 1.3, 'toolb', z=.03); k.box(Lf, 1.0, 0, .02, 1.9, .92, .52, 'paint', 'flrt', paint(176, 44, 34)); [k.box(Lf, 1.04, .08 + j * .20, .52, 1.86, .25 + j * .20, .54, 'paint', 'f', paint(206, 64, 50)) for j in range(4)]; [k.box(Lf, 1.30, .19 + j * .20, .54, 1.60, .21 + j * .20, .56, 'galv', 'ftd') for j in range(4)]
    cell(k, Rt, 2.7, .04, 2.3, 1.95, 'shelf', z=.42); k.box(Rt, 2.7, .04, 0, 5.0, 1.99, .415, 'paint', 'lrt', paint(96, 106, 112))
    stack(k, x1 - .42, .005, -1.55, 4); tyre(k, T(x1 - .25, .31, -2.30, 90, 1, 78))
    # air for the spray gun: red tank on feet
    c = V(x0 + .36, .34, -3.1); k.m.tube([c - V(0, 0, .46), c - V(0, 0, .38), c + V(0, 0, .38), c + V(0, 0, .46)], [.11, .19, .19, .11], 10, k.R['paint'], caps=True, mat='props', tint=paint(188, 52, 38)); k.box(ground(c[0], 0, c[2]), -.10, .50, -.16, .10, .70, .16, 'cast', 'flrtb'); [k.box(ground(c[0], 0, c[2] + q), -.15, 0, -.02, .15, .20, .02, 'cast', 'flrb') for q in (-.3, .3)]
    # the lamp under the roof
    x, y, q = LAMP; k.m.tube([V(x, top - .04, q), V(x, y + .17, q)], .008, 4, k.R['cast'], mat='props'); k.m.lathe((x, y, q), [(.19, 0), (.15, .07), (.05, .13), (.03, .19)], 12, k.R['paint'], mat='props', tint=paint(40, 84, 70)); k.m.lathe((x, y, q), [(.03, .18), (.05, .12), (.15, .065), (.188, .002)], 12, k.R['paint'], mat='props', tint=CREAM)


def blot(k, x, z, s):
    """Oil on the floor."""
    r = k.R['cast']; q = [V(x + math.sin(a) * s * f, .008, z + math.cos(a) * s * f) for a, f in ((i * math.pi / 8, R.uniform(.72, 1.12)) for i in range(16))]
    for i in range(0, 16, 2): k.m.quad(V(x, .008, z), q[i], q[i + 1], q[(i + 2) % 16], r, uv=r.uv(.1, .1, .9, .9), nrm=V(0, 1, 0))


def floor(k):
    """The floor of the open garage is not as bright as the room: in the afternoon the sun lies on it."""
    x0, x1, D = B[:3]; full = k.lod == 0; nx, nz = (4, 6) if full else (2, 2); xs, zs = np.linspace(x0 + .07, x1 - .07, nx + 1), np.linspace(-D + .07, .06, nz + 1); r = k.R['stucco']
    for i in range(nx):
        for j in range(nz): k.m.quad(V(xs[i + 1], .004, zs[j + 1]), V(xs[i], .004, zs[j + 1]), V(xs[i], .004, zs[j]), V(xs[i + 1], .004, zs[j]), r, uv=r.uv(.05, .05, .95, .95), tint=paint(150, 146, 138))
    if full: [blot(k, *q) for q in ((.35, -1.9, .42), (.80, -2.45, .2), (-.45, -3.6, .3))]


def glow(m, more=1.0, sky=1.0):
    """Lamp light and the daylight that comes in through the door, written into the corners of the room: brightness into the last number, its warm colour into the paint.
    1 = a wall outside in the shade. What is never lighter than that keeps the plain material (the sun may lie on it), the rest gets the bright one.
    sky: the shader gives everything that looks up the blue of the sky. There is none in here: so much of it is taken out again."""
    from PIL import Image
    A = np.array(Image.open(os.path.dirname(os.path.abspath(__file__)) + '/../../Game/Assets/Kit/Textures/Kit_props_A.png').getchannel('A')); lum = np.zeros(len(m.p)); own = {i for name, f in m.f.items() if name != 'thieves' for i in f}
    for i, (p, n) in enumerate(zip(m.p, m.n)):
        p, n = np.array(p), np.array(n); v = LAMP - V(0, .05, 0) - p; d = math.sqrt(v @ v) + 1e-6; face = max(0.0, n @ v / d); up = 1.0 if p[1] < LAMP[1] + .02 else .45
        lamp = up * (.30 + .70 * face) / (1 + (d / 2.3) ** 2) * 9.0; day = .85 * max(0.0, 1 + p[2] / 5.2) ** 2 * (.6 + .4 * max(0.0, n[2] * .8 + n[1] * .3)); a = lum[i] = min(BRIGHT, (.12 + lamp + day) * more); warm = min(1.0, lamp * more / a)
        c = m.c[i]; blue = sky * max(0.0, n[1]); tone = [(1 - warm * q) * (1 - blue * b) for q, b in ((0.0, 0.0), (.15, .33), (.42, .61))]; m.c[i] = (*(c[j] * math.sqrt(tone[j]) for j in range(3)), a)
    faces = [(name, f[i:i + 3]) for name, f in m.f.items() for i in range(0, len(f), 3)]; m.f.clear(); again = {}
    for name, f in faces:                                                                               # a corner that belongs to both materials becomes two
        if name == 'rubber': name = 'room'
        bright = name == 'props' and max(lum[i] for i in f) > 1; to = 'room' if bright or name == 'room' else name; g = []
        for i in f:
            j = again.get((i, to))
            if j is None:
                j = again[i, to] = len(m.p); m.p.append(m.p[i]); m.n.append(m.n[i]); m.t.append(m.t[i]); a = min(1.0, lum[i] / (1 if to == 'props' else BRIGHT)); u, v = m.t[i]
                paints = i in own and A[min(2047, int((1 - v) * 2048)), min(2047, int(u * 2048))] > 128    # darker paint is also darker in the sun, a smaller last number is not
                m.c.append((*(q * math.sqrt(a) for q in m.c[i][:3]), 1.0) if paints else (*m.c[i][:3], a))
            g.append(j)
        m.f.setdefault(to, []).extend(g)


def yard(k):
    """In front of them: old concrete, tyres, barrels, lamp on an arm."""
    slab(k, -5.45, -.30, 5.45, 2.30, 0.0, 'yard', paint(196, 192, 184), 1.0, 3 if k.lod == 0 else 1, 1)
    F = front(10.9, 0, 0, 0, 2.30); k.plate((F.at(0, -.5), F.at(10.9, -.5), F.at(10.9, 0), F.at(0, 0)), 'conc', (0, 0, 1, .5)); [k.plate((f.at(0, -.5), f.at(2.6, -.5), f.at(2.6, 0), f.at(0, 0)), 'conc', (0, 0, 1, .5)) for f in (right(10.9, 2.6, 0, 0, 1.0), left(10.9, 2.6, 0, 0, 1.0))]
    bk = back(10.9, 0, 0, 0, -6.5); k.plate((bk.at(0, -.5), bk.at(10.9, -.5), bk.at(10.9, .02), bk.at(0, .02)), 'conc', (0, 0, 1, .5)); [k.plate((f.at(0, -.5), f.at(6.3, -.5), f.at(6.3, .02), f.at(0, .02)), 'conc', (0, 0, 1, .5)) for f in (right(10.6, 6.3, 0, 0, -3.35), left(10.6, 6.3, 0, 0, -3.35))]
    # the board over the open door, on two irons
    x0, x1, D, E, top, z, _ = B; b = front(3.6, 0, (x0 + x1) / 2, E + .02, .17); k.m.wall(b, 0, 0, 3.6, .53, k.R['board'], z=.03, tint=(BRIGHT ** -.5,) * 3); k.box(b, 0, 0, -.01, 3.6, .53, .028, 'rust', 'lrt'); k.m.quad(b.at(3.6, 0, -.01), b.at(0, 0, -.01), b.at(0, .53, -.01), b.at(3.6, .53, -.01), k.R['rust'], uv=k.R['rust'].uv())
    if k.lod: return
    for x in (.5, 3.1): k.box(b, x - .02, -.10, -.14, x + .02, .45, -.01, 'rust', 'lrb')
    # lamp on an arm between the red and the open garage
    a = V(-1.80, 2.30, .02); k.m.tube([a, a + V(0, .55, 0), a + V(0, .74, .12), a + V(0, .78, .55), a + V(0, .70, .66)], .018, 5, k.R['cast'], mat='props'); q = a + V(0, .50, .68); k.m.lathe(q, [(.20, 0), (.17, .06), (.06, .12), (.045, .22)], 12, k.R['paint'], mat='props', tint=paint(58, 104, 86)); k.m.lathe(q, [(.05, .11), (.165, .055), (.197, .003)], 12, k.R['paint'], mat='props', tint=CREAM); k.m.disc(q + V(0, .03, 0), .09, 8, k.R['led'], up=-1, uv=(.3, .3, .7, .7), mat='props', tint=paint(255, 236, 200))
    # tyres: the sign of every tyre repair, a stack at both sides, one truck tyre leaning
    for x, q, n in ((-4.85, .55, 5), (-4.12, .48, 3), (4.95, .42, 4)): stack(k, x, 0, q, n)
    tyre(k, T(3.05, .50, .06, 0, 1, 76), .50, .27, 16); tyre(k, T(-3.0, .30, .33, 20, 1, 73))
    for x, q, s, c in ((2.20, .50, 1, (52, 92, 128)), (5.0, 1.25, 0, None)): k.m.lathe((x, 0, q), [(.29, 0), (.29, .3), (.305, .32), (.29, .34), (.29, .6), (.305, .62), (.29, .64), (.29, .88), (.27, .9)] + ([(0, .88)] if s else [(.26, .6)]), 12, k.R['paint' if c else 'rust'], mat='props', tint=paint(*c) if c else WHITE, urep=1 if c else 3)
    k.m.disc((5.0, .6, 1.25), .262, 10, k.R['cast'], mat='props')
    # three tyres keep the roof of the green one where it is
    x0, x1, D, E, top, z, _ = C; t = math.degrees(math.atan2(top - E, (x1 - x0) / 2)); xm = (x0 + x1) / 2
    for dx, q in ((.75, -1.3), (-.8, -2.6), (.7, -4.3)): tyre(k, T(xm + dx, top + .05 - abs(dx) * math.tan(math.radians(t)), q, 0, 1, 0, -t if dx > 0 else t))


def building(lod):
    R.seed(5); k = kit(lod); Fa, P, H = garage(k, A) or (None, 0, 0); garage(k, C)
    if lod == 0: mask(k, Fa.moved(0, 0, -.035), (A[1] - A[0]) / 2, 1.42, .0148, paint(226, 222, 206), tuple(v * .93 for v in RED))
    got = garage(k, B, True); yard(k)
    if lod < 2:
        F, P, H = got; w = B[1] - B[0]; L = (w - 2 * P) / 2 - .01; inner = paint(128, 138, 142)
        leaf(k, F.moved(P, 0, .035).turned(-106), L, H, 1, BLUE, inner); leaf(k, F.moved(w - P, 0, .035).turned(97), -L, H, -1, BLUE, inner)
        i = kit(lod); floor(i); i.m.orient(); glow(i.m, 1.0, .75); k.m.merge(i.m)
        i = kit(lod); room(i); i.m.orient(); glow(i.m); k.m.merge(i.m)
    return k.m


if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); L = [building(i).orient().welded() for i in range(3)]
    for m in L:                                                                                         # the sheet of the signs has no windows that shine: its three lowest bits stay empty
        for i in set(m.f.get('thieves', [])): m.c[i] = (*((round(v * 255) & 248) / 255 for v in m.c[i][:3]), m.c[i][3])
    write(f'{out}/thieves.bytes', L); lo, hi = L[0].bounds()
    print('thieves triangles', [m.tri_count() for m in L], 'vertices', [len(m.p) for m in L], 'size', np.round(lo, 2).tolist(), np.round(hi, 2).tolist(), os.path.getsize(f'{out}/thieves.bytes') // 1024, 'KB')
