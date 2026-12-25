"""Places with a door point and car places: hunting shop, car showroom, patrol post, small clinic (atlas 'props')."""
from build_shops import *
import build_shops as SH
BLUE, LEAFG, GRAPH, OLIVE, ORANGE, SILV = paint(38, 92, 172), paint(20, 146, 90), paint(66, 70, 78), paint(112, 126, 98), paint(222, 104, 40), paint(206, 210, 214)


# ---- small helpers -------------------------------------------------------------------------------
def yard(k, x0, z0, x1, z1, y=.015, reg='yard', s=3.5, ao=.95):
    """Paved ground in whole tiles."""
    s = s if not k.lod else s * 3.2; nx, nz = max(1, round((x1 - x0) / s)), max(1, round((z1 - z0) / s))
    for i in range(nx):
        for j in range(nz): a, b = x1 - (x1 - x0) * i / nx, x1 - (x1 - x0) * (i + 1) / nx; c, e = z1 - (z1 - z0) * j / nz, z1 - (z1 - z0) * (j + 1) / nz; k.plate([V(a, y, c), V(b, y, c), V(b, y, e), V(a, y, e)], reg, None, WHITE, ao)


def places(k, xs, z0, z1, w=2.8):
    """White lines around car places and a stop behind the wheels."""
    for x in sorted({round(c + s * w / 2, 2) for c in xs for s in (-1, 1)}): k.plate([V(x + .05, .028, z1), V(x - .05, .028, z1), V(x - .05, .028, z0), V(x + .05, .028, z0)], 'paint', None, WHT)
    if not k.lod: [k.b_(c - .85, .015, z0 + .22, c + .85, .12, z0 + .36, 'conc', 'flrtb') for c in xs]


def fan(k, fr, pts, z, tint, ao=1.0):
    """Flat painted shape on a wall; points run clockwise as seen from outside."""
    q = k.R['paint'].uv(.3, .3, .7, .7); cx, cy = sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts); n = len(pts); k.m.add([fr.at(cx, cy, z)] + [fr.at(*p, z) for p in pts], [(q[0], q[1])] + [(q[2], q[3])] * n, [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)], [fr.n] * (n + 1), 'props', tint, ao)


def star(k, fr, x, y, r, z, tint=WHT): fan(k, fr, [(x + math.sin(i * math.pi / 5) * r * (1 if i % 2 == 0 else .40), y + math.cos(i * math.pi / 5) * r * (1 if i % 2 == 0 else .40)) for i in range(10)], z, tint)
def round_(k, fr, x, y, r, z, tint, n=20): n = n if not k.lod else 10; fan(k, fr, [(x + math.sin(i * 2 * math.pi / n) * r, y + math.cos(i * 2 * math.pi / n) * r) for i in range(n)], z, tint)


def cross(k, fr, x, y, s, z, d, tint):
    """Plain medical cross as raised boxes, s = size."""
    a = s * .165; k.box(fr, x - a, y - s / 2, z, x + a, y + s / 2, z + d, 'paint', 'flrtd', tint); [k.box(fr, *sorted((x + q * a, x + q * s / 2))[:1], y - a, z, sorted((x + q * a, x + q * s / 2))[1], y + a, z + d, 'paint', 'ftd' + ('r' if q > 0 else 'l'), tint) for q in (-1, 1)]


def pane_(k, fr, x0, y0, x1, y1, tint=WHT, w=.06, mid=0):
    """Window on a plain wall: glass with a raised frame."""
    cell(k, fr, x0, y0, x1 - x0, y1 - y0, 'gl', z=.012)
    if k.lod: return
    for a, b, c, d in ((x0 - w, y0 - w, x1 + w, y0), (x0 - w, y1, x1 + w, y1 + w), (x0 - w, y0, x0, y1), (x1, y0, x1 + w, y1), *[(x0 + (x1 - x0) * (i + 1) / (mid + 1) - w * .4, y0, x0 + (x1 - x0) * (i + 1) / (mid + 1) + w * .4, y1) for i in range(mid)]): k.box(fr, a, b, 0, c, d, .055, 'paint', 'flrtd', tint)


def rail(k, pts, h=.9):
    """Hand rail with posts along a path on the ground."""
    if k.lod: return
    P = [V(*p) for p in pts]; [k.m.tube([p + V(0, y, 0) for p in P], .022, 5, k.R['galv'], mat='props') for y in (h, h * .55)]; [k.m.tube([p, p + V(0, h, 0)], .022, 5, k.R['galv'], mat='props') for p in P]


# ---- hunting goods, closed today -------------------------------------------------------------------
def ovchi(lod, v=0):
    k = S(lod); W, D, zc, H = 9.0, 7.0, -.65, 3.2; F = front(W, D, 0, 0, zc); wood = paint(200, 176, 150)
    for fr, L, s in around(W, D, 0, 0, zc):
        q = ['sf_7', 'sf_w', 'sf_7'] if s == 'f' else ['sf_w', 'sf_u', 'sf_w'] if s == 'b' else ['sf_w', 'sf_w']; bw = L / len(q); [cell(k, fr, i * bw, 0, bw, H, m, OLIVE) for i, m in enumerate(q)]
        if s == 'b': cell(k, fr, .7, 0, 1.5, 2.75, 'sf_door', OLIVE, z=.02)
    cell(k, F, W / 2 - .80, 0, 1.6, 2.75, 'sf_door', OLIVE, z=.02); cell(k, F, W / 2 - .27, 1.50, .54, .31, 'yopiq', z=.035)
    flat_top(k, W, D, H, 1.45, OLIVE, z=zc); k.box(F, 0, H - .02, 0, W, H + 1.40, .10, 'wood_p', 'flrtd', wood); signboard(k, F, W / 2 - 3.0, H + .20, 6.0, 's_ovchi', 1.03, .24)
    [k.box(F, x, 0, 0, x + .22, H, .12, 'wood_p', 'flr', wood) for x in (0, W / 3 - .11, W * 2 / 3 - .11, W - .22)]
    # little timber roof over the door
    a, b, y, o = W / 2 - 1.35, W / 2 + 1.35, 2.86, 1.15; k.plate((F.at(a, y - .28, o), F.at(b, y - .28, o), F.at(b, y + .22, .1), F.at(a, y + .22, .1)), 'proof', (0, 0, 2.7, 1.25), paint(84, 62, 48)); k.plate((F.at(b, y - .31, o), F.at(a, y - .31, o), F.at(a, y + .19, .1), F.at(b, y + .19, .1)), 'wood_p', (0, 0, 2, 1), wood, .55); k.box(F, a, y - .37, o - .07, b, y - .26, o + .02, 'wood_p', 'flrtdb', wood)
    if not lod:
        for x in (a + .10, b - .16): f = Frame(F.at(x, y - .95, .1), F.r, V(0, .52, 0) + F.n * .85, np.cross(V(0, .52, 0) + F.n * .85, F.r)); u = f.u / np.linalg.norm(f.u); k.m.tube([F.at(x + .03, y - 1.0, .1), F.at(x + .03, y - .36, o - .1)], .045, 4, k.R['wood_p'], mat='props', tint=wood)
        for x in (1.6, W / 2, W - 1.6): k.box(F, x - .02, H + 1.34, .1, x + .02, H + 1.38, .72, 'cast', 'flrtd'); k.box(F, x - .10, H + 1.24, .58, x + .10, H + 1.36, .74, 'cast', 'flrtd')
        acbox(k, back(W, D, 0, 0, zc), 6.6, 2.3); k.b_(-2.55, 0, 3.0, -1.75, .46, 3.42, 'wood_p', 'flrtb', wood); k.b_(-2.45, .46, 3.05, -1.95, .80, 3.38, 'wood_p', 'flrtb', wood)
    yard(k, -W / 2, zc + D / 2, W / 2, zc + D / 2 + 1.4, .02, 'pave', 2.0); return k.m


# ---- car showroom -----------------------------------------------------------------------------------
def avtosalon(lod, v=0, poles=True):
    """Glass hall with cars behind the front, canopy with lamps, three banners, four places for cars on the yard."""
    k = S(lod); W, D, zc, H, T = 25.2, 11.6, -5.0, 4.2, 6.2; zf = zc + D / 2; F = front(W, D, 0, 0, zc); G = 5.4; car = [paint(238, 240, 242), paint(182, 34, 34), paint(40, 84, 152), paint(150, 156, 162), paint(236, 190, 60), paint(52, 58, 64)]
    for fr, L, s in around(W, D, 0, 0, zc):
        if s == 'f': [cell(k, fr, x, 0, G, H, 'av_g', car[i], flip=bool(i % 2)) for i, x in enumerate((0, G, 2 * G, 3 * G + 3.6))]; continue
        n = 5 if s == 'b' else 2; bw = L / n
        for i in range(n):
            g = (s == 'r' and i == n - 1) or (s == 'l' and i == 0); cell(k, fr, i * bw, 0, bw, H, 'av_g' if g else 'sm_p', car[4 if s == 'r' else 5] if g else SILV, flip=s == 'l')
        if s == 'b': cell(k, fr, 3.2, 0, 3.6, 3.6, 'sf_4', SILV, z=.03); cell(k, fr, 9.0, 0, 1.5, 2.75, 'sf_door', SILV, z=.03)
    # entrance: orange portal
    e0, e1 = 3 * G, 3 * G + 3.6; cell(k, F, e0, 0, 3.6, 3.15, 'gl_e', WHT); k.box(F, e0 - .02, 3.15, 0, e1 + .02, H, .95, 'paint', 'flrd', ORANGE); [k.box(F, x, 0, 0, x + .32, 3.15, .95, 'paint', 'flr', ORANGE) for x in (e0 - .02, e1 - .30)]
    if not lod: k.under(F.at(e1 - .5, 0)[0], zf + .25, F.at(e0 + .5, 0)[0], zf + .55, 3.145, 'led', 2, 1)
    # canopy band, dark fascia, sign
    k.box(F, -.30, H, 0, W + .30, H + .32, 1.45, 'paint', 'flrtd', GRAPH); flat_top(k, W, D, H, T - H, GRAPH, z=zc, reg='sm_p'); signboard(k, F, 3.1, H + .42, 9.6, 's_avtos', 1.48, .22)
    if not lod:
        [k.under(x - .55, zf + .55, x + .55, zf + .75, H - .005, 'led') for x in np.linspace(-11, 11, 9)]; machines2(k, W, D, T - .35, zc, 4); [k.box(F, x - .03, H + .32, 1.2, x + .03, H + .36, 1.36, 'cast', 'flrtd') for x in (4.5, 7.9, 11.3)]
    # yard, car places, banners in a planted bed
    yard(k, -13.0, zf, 13.0, 10.9); places(k, (1.6, 4.4, 7.2, 10.0), 2.2, 7.4)
    k.b_(-12.7, 0, 9.0, -7.7, .42, 10.2, 'conc', 'flrb'); k.plate([V(-7.8, .40, 10.1), V(-12.6, .40, 10.1), V(-12.6, .40, 9.1), V(-7.8, .40, 9.1)], 'soil'); [k.b_(*q, 'conc', 't') for q in ((-12.7, .41, 10.08, -7.7, .42, 10.2), (-12.7, .41, 9.0, -7.7, .42, 9.12), (-12.7, .41, 9.12, -12.58, .42, 10.08), (-7.82, .41, 9.12, -7.7, .42, 10.08))]
    for x, t in ((-12.0, ORANGE), (-10.2, paint(74, 78, 86)), (-8.4, ORANGE)) if poles else ():
        k.m.lathe((x, .4, 9.6), [(.07, 0), (.045, 7.7)] if lod else [(.11, 0), (.075, .12), (.04, 7.75), (.07, 7.80), (0, 7.92)], 7 if not lod else 4, k.R['galv'], mat='props'); banner(k, x, 9.6, 8.0, t)
    if not lod:
        fl = SH.GREEN['flowers']; [k.m.quad(V(x + 1.55, .38, z), V(x, .38, z), V(x, .80, z - .06), V(x + 1.55, .80, z - .06), fl, uv=fl.uv(), nrm=V(0, .8, .6), ao=(.6, .6, 1, 1)) for z in (9.95, 9.5) for x in (-12.5, -10.95, -9.4)]
        k.b_(-6.6, .015, zf + .1, -4.2, .03, zf + .95, 'cast', 't', paint(120, 122, 126))
    return k.m


def banner(k, x, z, y, tint, w=1.05, h=3.1):
    """Tall flag on a pole, a little wind in it."""
    n = 4 if not k.lod else 1; r = k.R['paint']; X = lambda f: x + .05 + w * f; Z = lambda f: z + .15 * math.sin(f * 4.6) * f; q = r.uv(.1, .1, .9, .9)
    for i in range(n):
        a, b = i / n, (i + 1) / n; sh = 1 - .16 * math.cos(a * 4.6) * (1 if n > 1 else 0); L = [V(X(b), y - h - .10 * b, Z(b)), V(X(a), y - h - .10 * a, Z(a)), V(X(a), y, Z(a)), V(X(b), y - .06 * b, Z(b))]; k.m.quad(*L, r, uv=q, tint=tint, ao=sh); k.m.quad(L[1], L[0], L[3], L[2], r, uv=q, tint=tint, ao=sh * .92)


# ---- patrol post (invented, no real service) --------------------------------------------------------
def patrul(lod, v=0):
    k = S(lod); W, D, H, xc, zc = 5.6, 3.8, 2.95, 4.0, -2.1; y0 = .15; F = front(W, D, xc, 0, zc); zf = zc + D / 2; wh = paint(242, 244, 246)
    yard(k, -7.2, -4.5, 7.2, 4.5); k.b_(xc - W / 2 - .25, 0, zc - D / 2 - .25, xc + W / 2 + .25, y0, zf + .45, 'conc', 'flrtb')
    for fr, L, s in around(W, D, xc, 0, zc):
        n = 2 if not lod else 1; [k.plate((fr.at(L * i / n, .95), fr.at(L * (i + 1) / n, .95), fr.at(L * (i + 1) / n, H), fr.at(L * i / n, H)), 'stucco', (0, 0, 2.9, 2.0), wh) for i in range(n)]; [k.plate((fr.at(L * i / n, y0), fr.at(L * (i + 1) / n, y0), fr.at(L * (i + 1) / n, .95), fr.at(L * i / n, .95)), 'stucco', (0, 0, 2.9, .8), BLUE, (.7, .7, 1, 1)) for i in range(n)]
        for a, b in dict(f=((.35, 2.05), (2.20, 3.90)), r=((.30, 1.80), (2.00, 3.50)), l=((.30, 1.80),), b=())[s]: pane_(k, fr, a, 1.12, b, 2.42, wh, mid=1)
        if s in 'lb': x = 2.85 if s == 'l' else L / 2; round_(k, fr, x, 1.85, .50, .015, BLUE); star(k, fr, x, 1.85, .40, .025)
    # door
    k.box(F, 4.22, y0, 0, 5.18, 2.35, .05, 'paint', 'flrt', BLUE); cell(k, F, 4.42, 1.25, .56, .85, 'gl', z=.058); k.box(F, 4.30, 1.02, .05, 4.34, 1.20, .10, 'galv', 'flrtd') if not lod else None
    # roof slab with a blue edge, sign, lamps, aerial
    o = .42; R0 = front(W + 2 * o, D + 2 * o, xc, H, zc); k.box(R0, 0, 0, -(D + 2 * o), W + 2 * o, .24, 0, 'paint', 'flrtb', wh); k.under(xc - W / 2 - o, zc - D / 2 - o, xc + W / 2 + o, zf + o, H, 'paint', 1, 1, wh, .6)
    for fr, L, s in around(W + 2 * o, D + 2 * o, xc, H, zc): k.plate((fr.at(0, .07, .008), fr.at(L, .07, .008), fr.at(L, .17, .008), fr.at(0, .17, .008)), 'paint', None, BLUE)
    k.floor(W + 2 * o - .3, D + 2 * o - .3, H + .245, 'roofb', x=xc, z=zc); S0 = front(4.6, .24, xc, H + .30, zf + .20); k.box(S0, 0, 0, -.24, 4.6, .79, -.004, 'cast', 'lrtd'); cell(k, S0, 0, 0, 4.6, .79, 's_patrul'); cell(k, back(4.6, .24, xc, H + .30, zf + .20), 0, 0, 4.6, .79, 's_patrul')
    if not lod:
        [k.b_(xc + q - .04, H + .20, zf + .16, xc + q + .04, H + .32, zf + .24, 'galv', 'flrb') for q in (-1.7, 1.7)]; k.under(xc - .9, zf + .08, xc + .9, zf + .28, H - .005, 'led', 2, 1); acbox(k, right(W, D, xc, 0, zc), 1.45, .30)
        k.b_(xc + 1.45, H + .245, zc - .75, xc + 2.45, H + .33, zc - .45, 'cast', 'flrtb'); [k.m.lathe((xc + q, H + .33, zc - .6), [(.14, 0), (.13, .12), (.08, .17), (0, .18)], 8, k.R['paint'], mat='props', tint=paint(40, 110, 235)) for q in (1.66, 2.24)]
        k.m.tube([V(xc - 2.2, H + .2, zc - 1.2), V(xc - 2.2, H + 2.3, zc - 1.2)], .02, 4, k.R['galv'], mat='props'); [k.m.tube([V(xc - 2.2 - q, H + y, zc - 1.2), V(xc - 2.2 + q, H + y, zc - 1.2)], .012, 3, k.R['galv'], mat='props') for y, q in ((1.6, .35), (1.9, .25))]
    # barrier, open: the way out of the two car places
    places(k, (-2.0, -4.8), -4.1, 1.1); px, pz, ln, an = -.15, 3.3, 6.0, math.radians(48); k.b_(px - .18, .015, pz - .18, px + .18, 1.08, pz + .18, 'paint', 'flrtb', wh); k.b_(px - .185, .70, pz - .185, px + .185, .90, pz + .185, 'paint', 'flrb', BLUE)
    c, s_ = math.cos(an), math.sin(an); B = Frame((px, .95, pz + .22), (-c, s_, 0), (s_, c, 0), (0, 0, 1)); k.box(B, -.1, -.055, -.03, ln, .055, .03, 'stripe', 'flrtdb'); k.box(B, -.75, -.11, -.04, -.1, .11, .04, 'cast', 'flrtdb'); k.b_(-6.32, .015, pz + .14, -6.24, .92, pz + .22, 'galv', 'flrtb'); k.b_(-6.40, .92, pz + .10, -6.16, .97, pz + .26, 'galv', 'flrtd')
    if not lod:
        for x, z in ((.75, 3.7), (1.35, 3.85)): k.b_(x - .17, .015, z - .17, x + .17, .05, z + .17, 'cast', 'flrtb'); [k.m.lathe((x, .05, z), [(a, y), (b, t)], 8, k.R['paint'], mat='props', tint=tt) for a, y, b, t, tt in ((.13, 0, .095, .18, ORANGE), (.095, .18, .07, .32, WHT), (.07, .32, .03, .52, ORANGE))]
    return k.m


# ---- small clinic with a pharmacy --------------------------------------------------------------------
def shifoxona(lod, v=0):
    k = S(lod); W, D, zc, H, y0 = 18.0, 9.0, -1.3, 3.2, .30; zf = zc + D / 2; F = front(W, D, 0, 0, zc); wall = paint(244, 244, 236); top = y0 + 2 * H
    up = dict(f=['sf_u', 'mh_3', 'sf_u', 'mh_3', 'mh_3', 'sf_u'], b=['mh_3', 'sf_u', 'mh_3', 'mh_3', 'sf_u', 'mh_3'], r=['mh_3', 'sf_u', 'mh_3'], l=['sf_u', 'mh_3', 'mh_3']); lo = dict(f=['sf_5', 'sf_5', 'mh_3', 'gl_e', 'mh_3', 'sf_u'], b=['sf_u', 'mh_3', 'sf_w', 'mh_3', 'mh_3', 'sf_u'], r=['mh_3', 'mh_3', 'sf_w'], l=['mh_3', 'sf_w', 'mh_3'])
    for fr, L, s in around(W, D, 0, 0, zc):
        n = len(lo[s]); bw = L / n; [(cell(k, fr, i * bw, y0, bw, H, lo[s][i], wall), cell(k, fr, i * bw, y0 + H, bw, H, up[s][i], wall)) for i in range(n)]; k.box(fr, 0, 0, 0, L, y0, .06, 'conc', 'ft'); k.box(fr, 0, y0 + H - .13, 0, L, y0 + H + .13, .07, 'paint', 'ftd', LEAFG)
        if s == 'b': cell(k, fr, 7.4, y0, 1.5, 2.75, 'sf_door', wall, z=.02); k.box(fr, 7.2, 0, 0, 9.1, y0, .7, 'conc', 'flrt')
    flat_top(k, W, D, top, .85, wall, z=zc); machines2(k, W, D, top + .5, zc, 3, 8)
    for fr, L, s in around(W, D, 0, top, zc): k.box(fr, 0, .57, 0, L, .80, .06, 'paint', 'ftd', LEAFG)
    # white wall slab with the green cross above the entrance, signs
    c = 10.5; k.box(F, c - 1.35, y0 + H + .13, 0, c + 1.35, 8.75, .42, 'paint', 'flrtdb', paint(250, 252, 250)); cross(k, F, c, 6.55, 2.0, .42, .10, LEAFG)
    signboard(k, F, c + 1.55, top - .10, 5.7, 's_shifo', .98, .16); signboard(k, F, .55, y0 + H - .06, 4.9, 's_dori', .84, .20)
    # entrance: roof on two posts, platform with steps and a ramp
    P = 1.6; k.box(F, c - 2.0, 3.12, 0, c + 2.0, 3.30, 2.0, 'paint', 'flrtd', LEAFG); [k.box(F, x - .06, y0, 1.80, x + .06, 3.12, 1.92 if lod else 1.92, 'galv', 'flrb') for x in (c - 1.8, c + 1.8)] if False else [k.b_(9 - x - .06, y0, zf + 1.40, 9 - x + .06, 3.12, zf + 1.52, 'galv', 'flrb') for x in (c - 1.8, c + 1.8)]
    k.box(F, c - 2.1, 0, 0, c + 2.1, y0, P, 'conc', 'flrt'); k.box(F, c - 1.6, 0, P, c + 1.6, y0 / 2, P + .36, 'conc', 'flrt'); a, b = c + 2.1, c + 5.3; k.plate((F.at(b, .02, 1.25), F.at(b, .02, .07), F.at(a, y0, .07), F.at(a, y0, 1.25)), 'conc', (0, 0, 1, 2)); k.plate((F.at(a, 0, 1.25), F.at(b, 0, 1.25), F.at(b, .02, 1.25), F.at(a, y0, 1.25)), 'conc', (0, 0, 1, .3), WHITE, .9)
    if not lod:
        X = lambda x: 9 - x; rail(k, [(X(b), .02, zf + 1.20), (X((a + b) / 2), y0 / 2, zf + 1.20), (X(a), y0, zf + 1.20), (X(c + 2.05), y0, zf + P - .08)]); rail(k, [(X(c - 2.05), y0, zf + .12), (X(c - 2.05), y0, zf + P - .08)]); k.under(X(c + .9), zf + .7, X(c - .9), zf + .95, 3.115, 'led', 2, 1)
    # cross on the corner, seen along the street
    x_ = 8.5; g = Frame((x_ + .09, 0, zf), (0, 0, 1), (0, 1, 0), (1, 0, 0)); h = Frame((x_ - .09, 0, zf), (0, 0, -1), (0, 1, 0), (-1, 0, 0)); [cross(k, f, q * .85, 5.0, 1.05, -.09, .09, LEAFG) for f, q in ((g, 1), (h, -1))]; k.b_(x_ - .04, 4.96, zf, x_ + .04, 5.04, zf + .34, 'cast', 'lrtd') if not lod else None
    yard(k, -9.2, zf, 9.2, 6.5, .012, 'pave', 2.0); return k.m


EXTRA = dict(shop_ovchi=(ovchi, 1), avtosalon=(avtosalon, 1), patrul_post=(patrul, 1), shifoxona=(shifoxona, 1))
