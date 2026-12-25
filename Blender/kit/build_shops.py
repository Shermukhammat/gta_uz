"""Shops, food places, fuel station and mahalla houses (atlas 'props')."""
import random
from build_lib import *
from build_modern import machines
import table as T_
ATLAS = GREEN = None
sz = lambda n: T_.BY_NAME[n]['size']
CREAM, SAND, WHT, GREY, ROSE, MINT, TERRA, SKYB = paint(244, 232, 206), paint(228, 204, 162), paint(246, 244, 238), paint(206, 208, 208), paint(236, 206, 190), paint(212, 226, 210), paint(190, 112, 82), paint(196, 216, 228)
REDP, BLUEP, GREENP, BROWN, DARK = paint(176, 52, 44), paint(52, 104, 158), paint(62, 118, 88), paint(112, 72, 50), paint(74, 78, 84)


def S(lod): k = Kit(ATLAS, lod); k.m.mat = 'props'; k.split = 1.7; return k


def flat_top(k, W, D, y, h, tint, x=0.0, z=0.0, reg='stucco', cap='galv', roof='roofb', e=.22):
    """Low parapet, cap and roof of a small building."""
    for fr, L, _ in around(W, D, x, y, z):
        r_ = k.R[reg]; n = max(1, math.ceil(L / max(3.0, r_.wm))) if not k.lod else max(1, math.ceil(L / 9.0)); [k.plate((fr.at(L * i / n, 0), fr.at(L * (i + 1) / n, 0), fr.at(L * (i + 1) / n, h), fr.at(L * i / n, h)), reg, (0, 0, r_.wm, min(h, r_.hm)), tint) for i in range(n)]
        if not k.lod: k.plate((fr.at(-.05, h, .05), fr.at(L + .05, h, .05), fr.at(L - e, h, -e), fr.at(e, h, -e)), cap); k.plate((fr.at(L - e, h - .65, -e), fr.at(e, h - .65, -e), fr.at(e, h, -e), fr.at(L - e, h, -e)), reg, (0, 0, min(2.1, r_.wm), .65), tint, .7)
    k.floor(W - .04, D - .04, y + h - .35, roof, x=x, z=z) if not k.lod else k.floor(W, D, y + h - .02, roof, x=x, z=z)


def awning(k, fr, x0, x1, y, out, reg, drop=.55):
    """Sloping cloth awning with a short valance."""
    n = max(1, round((x1 - x0) / 3.0)); P = fr.at
    for i in range(n):
        a, b = x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n; k.plate((P(a, y - drop, out), P(b, y - drop, out), P(b, y, .02), P(a, y, .02)), reg, (0, .15, 3, 1.0)); k.plate((P(a, y - drop - .20, out), P(b, y - drop - .20, out), P(b, y - drop, out), P(a, y - drop, out)), reg, (0, 0, 3, .15))
        if not k.lod: k.plate((P(b, y - drop - .01, out), P(a, y - drop - .01, out), P(a, y - .01, .02), P(b, y - .01, .02)), reg, (0, .15, 3, 1.0), WHITE, .45)
    if not k.lod: [k.plate((P(x, y - drop, 0 if s < 0 else out), P(x, y - drop, out if s < 0 else 0), P(x, y, .02), P(x, y, .02)), reg, (0, 0, .25, 1), WHITE, .8) for x, s in ((x0, -1), (x1, 1))]


def signboard(k, fr, x, y, w, reg, h=None, z=.14):
    """Shop sign box."""
    r = k.R[reg]; h = h or w * r.hm / r.wm; cell(k, fr, x, y, w, h, reg, z=z); k.box(fr, x, y, 0, x + w, y + h, z - .004, 'cast', 'lrtd') if not k.lod else None


def shop_row(name, lod, bays, wall, reg, signs, par=1.35, awn=(), side='sf_w', seed=0, back_z=None, H=3.2):
    """One storey row: bays = module of every front bay, signs = (first bay, last bay, sign)."""
    w, h, d = sz(name); k = S(lod); rnd = random.Random(seed); W, D = w - .4, d - 1.5; zc = -.6; n = len(bays)
    for fr, L, s in around(W, D, 0, 0, zc):
        m = n if s == 'f' else round(L / 3.0); bw = L / m
        for i in range(m):
            q = bays[i] if s == 'f' else side if s in 'lr' else ('sf_u' if i % 3 == 1 else side); cell(k, fr, i * bw, 0, bw, H, q, wall)
        if s == 'b' and not lod: cell(k, fr, L * .72, 0, 1.5, 2.75, 'sf_door', wall, z=.02)
    flat_top(k, W, D, H, par, wall, z=zc, reg=reg); F = front(W, D, 0, 0, zc); bw = W / n
    k.box(F, 0, H - .06, 0, W, H + .06, .35 if not lod else .2, 'cast', 'flrtd')
    for a, b, sg in signs: L = (b - a) * bw - .5; sw = min(L, 6.6); signboard(k, F, a * bw + ((b - a) * bw - sw) / 2, H + .16, sw, sg, min(par - .3, sw * 1.03 / 6.0))
    for a, b, q in awn: awning(k, F, a * bw + .1, b * bw - .1, H - .05, 1.15, q)
    k.box(F, -.1, 0, 0, W + .1, .10, .9, 'conc', 'flrt')
    if not lod:
        for i in range(max(1, n // 3)): x = W * (i + .5) / max(1, n // 3); acbox(k, back(W, D, 0, 0, zc), x, 2.2)
        k.box(front(1.2, .8, W * .2, H + par - .3, zc), 0, 0, -.8, 1.2, .7, 0, 'galv', 'flrtb'); [k.box(F, x, H + .06, .3, x + .05, H + .10, .7, 'cast', 'flrtd') for x in np.linspace(.8, W - .8, max(2, n))]
    return k


def acbox(k, fr, x, y): k.box(fr, x, y, 0, x + .8, y + .55, .32, 'paint', 'flrtd', paint(236, 234, 226)); k.plate((fr.at(x + .08, y + .06, .325), fr.at(x + .50, y + .06, .325), fr.at(x + .50, y + .49, .325), fr.at(x + .08, y + .49, .325)), 'tyres', (.12, .12, .50, .50))


def shop_a(lod, v=0): return shop_row('shop_a', lod, *[(['sf_2', 'sf_1', 'sf_2'], CREAM, 'stucco', [(0, 3, 's_oziq')], 1.35, ()), (['sf_5', 'sf_5', 'sf_2'], WHT, 'stucco', [(0, 3, 's_dori')], 1.35, ()), (['sf_1', 'sf_2', 'sf_w'], SAND, 'ybrick', [(0, 2.4, 's_non')], 1.35, [(0, 2, 'awn_g')]), (['sf_3', 'sf_3', 'sf_3'], ROSE, 'stucco', [(0, 3, 's_kiyim')], 1.35, [(0, 3, 'awn_r')])][v], side='sf_b' if v == 2 else 'sf_w', seed=v).m
def shop_b(lod, v=0): return shop_row('shop_b', lod, *[(['sf_6', 'sf_6', 'sf_6', 'sf_6'], SAND, 'ybrick', [(0, 2, 's_osh'), (2, 4, 's_somsa')], 1.75, [(0, 2, 'awn_g'), (2, 4, 'awn_r')]), (['sf_3', 'sf_3', 'sf_2', 'sf_4'], GREY, 'stucco', [(0, 2, 's_kiyim'), (2, 4, 's_tel')], 1.75, ()), (['sf_5', 'sf_5', 'sf_1', 'sf_2'], MINT, 'stucco', [(0, 2, 's_dori'), (2, 4, 's_oziq')], 1.75, [(2, 4, 'awn_b')])][v], side=['sf_b', 'sf_w', 'sf_w'][v], seed=10 + v).m
def shop_d(lod, v=0): return shop_row('shop_d', lod, *[(['sf_1', 'sf_2', 'sf_5', 'sf_5', 'sf_2', 'sf_4', 'sf_1'], CREAM, 'stucco', [(0, 2, 's_oziq'), (2, 4, 's_dori'), (4, 7, 's_avto')], 1.55, [(0, 2, 'awn_b')]), (['sf_4', 'sf_1', 'sf_3', 'sf_3', 'sf_1', 'sf_2', 'sf_4'], SKYB, 'stucco', [(0, 2, 's_qurilish'), (2, 4, 's_kiyim'), (4, 6.2, 's_tel')], 1.55, ()), (['sf_1', 'sf_2', 'sf_2', 'sf_4', 'sf_2', 'sf_2', 'sf_1'], SAND, 'ybrick', [(0, 2, 's_non'), (2, 4, 's_tel'), (4, 7, 's_oziq')], 1.55, [(0, 2, 'awn_g'), (4, 7, 'awn_r')])][v], side=['sf_w', 'sf_w', 'sf_b'][v], seed=20 + v).m


def shop_c(lod, v=0):
    """Two floors: shop below, rooms above."""
    w, h, d = sz('shop_c'); k = S(lod); W, D, zc = w - .4, d - 2.3, -.05; wall, sg, base, aw = [(CREAM, 's_kiyim', 'sf_3', 'awn_b'), (TERRA, 's_avto', 'sf_2', 'awn_r'), (WHT, 's_dori', 'sf_5', 'awn_g')][v]; H = 3.3
    for fr, L, s in around(W, D, 0, 0, zc):
        n = round(L / 3.0); bw = L / n
        for i in range(n): cell(k, fr, i * bw, 0, bw, H, (base if i != 1 else 'sf_1') if s == 'f' else 'sf_w', wall); cell(k, fr, i * bw, H + 1.0, bw, 3.1, ('mh_2' if v == 1 else 'mh_3') if s == 'f' else 'sf_u' if (i + (s == 'b')) % 2 else 'mh_b', wall)
        k.plate((fr.at(0, H), fr.at(L, H), fr.at(L, H + 1.0), fr.at(0, H + 1.0)), 'stucco', (0, 0, 2.99, 1), wall)
    F = front(W, D, 0, 0, zc); k.box(F, 0, H + 1.0, 0, W, H + 1.14, .25, 'stucco', 'flrtd', WHT); signboard(k, F, W / 2 - 3.0, H + .02, 6.0, sg, .95); awning(k, F, .1, W - .1, H - .05, 1.1, aw); flat_top(k, W, D, H + 4.1, .9, wall, z=zc); k.box(F, -.1, 0, 0, W + .1, .10, .9, 'conc', 'flrt')
    if not lod:
        for x in (.6, 3.6, 9.0): acbox(k, F, x, H + 1.25)
        [k.box(back(W, D, 0, 0, zc), i * .28, i * .19, .1, i * .28 + .30, i * .19 + .05, 1.1, 'galv', 'flrtd') for i in range(18)]; k.box(back(W, D, 0, 0, zc), 5.0, 3.3, 0, 7.0, 3.4, 1.2, 'galv', 'flrtd'); cell(k, back(W, D, 0, 0, zc), 5.3, 3.4, 1.5, 2.7, 'sf_door', wall, z=.02)
    return k.m


def supermarket(lod, v=0):
    w, h, d = sz('supermarket'); k = S(lod); W, D, zc = 33.4, 23.6, -1.5; H = 6.6; c = [GREY, CREAM][v]; r = [REDP, GREENP][v]
    for fr, L, s in around(W, D, 0, 0, zc):
        if s == 'f':
            n = 6; bw = W / n
            for i in range(n):
                if 1 <= i <= 4: cell(k, fr, i * bw, 0, bw, 5.0, 'sm_e' if i in (2,) else 'sm_g'); k.plate((fr.at(i * bw, 5.0), fr.at((i + 1) * bw, 5.0), fr.at((i + 1) * bw, H), fr.at(i * bw, H)), 'sm_p', (0, 0, 5, 1.6), r)
                else: cell(k, fr, i * bw, 0, bw, 5.0, 'sm_p', c); k.plate((fr.at(i * bw, 5.0), fr.at((i + 1) * bw, 5.0), fr.at((i + 1) * bw, H), fr.at(i * bw, H)), 'sm_p', (0, 0, 5, 1.6), c)
        else:
            n = 6 if s == 'b' else 5; bw = L / n
            for i in range(n): cell(k, fr, i * bw, 0, bw, 5.0, 'sm_p', c); k.plate((fr.at(i * bw, 5.0), fr.at((i + 1) * bw, 5.0), fr.at((i + 1) * bw, H), fr.at(i * bw, H)), 'sm_p', (0, 0, 5, 1.6), r)
            if s == 'b' and not lod: [cell(k, fr, x, .1, 3.4, 3.4, 'sf_4', c, z=.03) for x in (5, 10)]; k.box(fr, 4.5, 0, 0, 14, 1.0, 2.2, 'conc', 'flrt')
    F = front(W, D, 0, 0, zc); k.box(F, W / 6 + .2, 3.0, 0, W * 5 / 6 - .2, 3.35, 2.6, 'paint', 'flrtd', r); [k.box(F, x, 0, 2.2, x + .18, 3.0, 2.38, 'galv', 'flrb') for x in np.linspace(W / 6 + .6, W * 5 / 6 - .8, 5)] if not lod else None
    k.box(F, W / 2 - 7.2, H - .1, -.6, W / 2 + 7.2, 8.9, .35, 'sm_p', 'flrtb', r); signboard(k, F, W / 2 - 6.0, H + .15, 12.0, 's_super', 1.95, .5); flat_top(k, W, D, H, .7, c, z=zc, reg='sm_p' if False else 'paint'); machines2(k, W, D, H + .4, zc, 6); k.box(F, 0, 0, 0, W, .12, 2.4, 'conc', 'flrt'); return k.m


def frieze(k, w, d, x, y, z, h, reg='wood_p', tint=WHITE):
    """Wooden band between the wall and the eave."""
    for fr, L, _ in around(w, d, x, y, z):
        n = max(1, round(L / 3)) if not k.lod else 1; [k.plate((fr.at(L * i / n, 0), fr.at(L * (i + 1) / n, 0), fr.at(L * (i + 1) / n, h), fr.at(L * i / n, h)), reg, (0, 0, 2, h), tint, .7) for i in range(n)]


def machines2(k, w, d, y, z, n, seed=5):
    if k.lod: return
    r = random.Random(seed)
    for i in range(n): a, b, c = r.uniform(1.4, 2.8), r.uniform(.9, 1.5), r.uniform(1.2, 2.0); k.box(front(a, c, r.uniform(-w / 2 + 3, w / 2 - 3), y, z + r.uniform(-d / 2 + 3, d / 2 - 4)), 0, 0, -c, a, b, 0, 'galv', 'flrtb', WHITE, .92)


def column(k, x, z, h, s=1.0, y=0.0, tint=WHITE):
    """Carved wooden post of an ayvon: narrow foot, round belly, slim shaft, bracket on top."""
    if k.lod: k.m.lathe((x, y, z), [(.09 * s, 0), (.08 * s, h)], 4, k.R['wood_c'], mat='props', tint=tint); return
    k.m.lathe((x, y, z), [(.15, 0), (.15, .16), (.075, .24), (.135, .52), (.075, .82), (.095, .94), (.062, h - .42), (.12, h - .28), (.09, h - .22)] if s == 1 else [(a * s, b * h / 2.8) for a, b in ((.15, 0), (.075, .24), (.135, .52), (.075, .82), (.062, 2.4), (.12, 2.55))], 8, k.R['wood_c'], mat='props', tint=tint, urep=1); f = front(1, .16, x, y + h - .24, z); k.box(f, .02, .08, -.16, .98, .24, 0, 'wood_p', 'flrtdb', tint); k.box(f, .24, 0, -.16, .76, .08, 0, 'wood_p', 'flrdb', tint)


def topchan(k, x, z, yaw=0, s=2.0):
    """Raised wooden seat with rails, blankets and a low table."""
    a = s / 2; c = [paint(170, 60, 56), paint(58, 104, 140), paint(190, 150, 70)][int(abs(x) * 3) % 3]; k.b_(x - a, .36, z - a, x + a, .46, z + a, 'wood_p', 'flrtd')
    k.plate([V(x + a - .08, .475, z + a - .08), V(x - a + .08, .475, z + a - .08), V(x - a + .08, .475, z - a + .08), V(x + a - .08, .475, z - a + .08)], 'awn_r', (0, 0, 3, 1), c)
    if k.lod: k.b_(x - a, .46, z - a, x + a, .85, z - a + .05, 'wood_p', 'fb'); return
    for px in (-1, 1):
        for pz in (-1, 1): k.b_(x + px * a - .045, 0, z + pz * a - .045, x + px * a + .045, .92, z + pz * a + .045, 'wood_p', 'flrtb')
    for q in ((x - a, z - a - .02, x + a, z - a + .02), (x - a - .02, z - a, x - a + .02, z + a), (x + a - .02, z - a, x + a + .02, z + a)): k.b_(q[0], .80, q[1], q[2], .87, q[3], 'wood_p', 'flrtdb'); k.b_(q[0], .60, q[1], q[2], .64, q[3], 'wood_p', 'flrtdb')
    k.b_(x - .5, .47, z - .32, x + .5, .74, z + .32, 'wood_p', 'flrt', tint=paint(240, 226, 206)); k.m.lathe((x + .1, .74, z), [(.10, 0), (.12, .08), (.05, .15), (0, .17)], 7, k.R['paint'], mat='props', tint=paint(60, 100, 170)); [k.m.lathe((x + dx, .74, z + dz), [(.03, 0), (.055, .05)], 6, k.R['paint'], mat='props', tint=WHT) for dx, dz in ((-.25, .1), (.3, -.12))]


def _b(s, x0, y0, z0, x1, y1, z1, reg, faces='flrtb', tint=WHITE, ao=1.0): s.box(Frame((0, 0, 0), (-1, 0, 0), (0, 1, 0), (0, 0, 1)), -x1, y0, z0, -x0, y1, z1, reg, faces, tint, ao)
Kit.b_ = _b


def choyxona(lod, v=0):
    w, h, d = sz('choyxona'); k = S(lod); W, D, zc = 18.8, 7.0, -3.9; H = 3.4; wall = [SAND, SKYB][v]; rf = [GREENP, BLUEP][v]
    for fr, L, s in around(W, D, 0, 0, zc):
        n = round(L / 3.0); bw = L / n
        for i in range(n): m = ('mh_1' if i not in (1, 4) else 'mh_b') if s == 'f' else 'mh_k' if s == 'b' else 'mh_1' if i == 0 else 'mh_b'; cell(k, fr, i * bw, 0, bw, H, m, wall)
        if s == 'f': [cell(k, fr, i * bw + bw / 2 - .95, 0, 1.9, 3.2, 'mh_d', wall, z=.03) for i in (1, 4)]
    zf = zc + D / 2; A = 6.6; frieze(k, W, D, 0, H, zc, .26)
    cz = (zc - D / 2 + zf + A) / 2; k.hip(W, D + A, H + .32, 2.5, 'proof', z=cz, e=.5, under='wood_p', tint=rf)
    # terrace: floor, ceiling, posts, beam, rail
    k.b_(-W / 2, 0, zf, W / 2, .32, zf + A, 'ybrick', 'flrb'); n = 9 if not lod else 3; [k.plate([V(W / 2 - W * i / n, .33, zf + A), V(W / 2 - W * (i + 1) / n, .33, zf + A), V(W / 2 - W * (i + 1) / n, .33, zf), V(W / 2 - W * i / n, .33, zf)], 'pave', None, WHITE, (.95, .95, .5, .5)) for i in range(n)]
    k.under(-W / 2, zf, W / 2, zf + A, H + .2, 'ceil', 9 if not lod else 3, 3 if not lod else 1, WHITE, (.35, .7))
    X = np.linspace(-W / 2 + .3, W / 2 - .3, 7 if not lod else 7); [column(k, x, zf + A - .3, H - .32 + .1, y=.32) for x in X]; [column(k, sx * (W / 2 - .3), z, H - .22, y=.32) for sx in (-1, 1) for z in (zf + 2.1, zf + 4.2)] if not lod else None
    k.b_(-W / 2, H + .10, zf + A - .42, W / 2, H + .34, zf + A - .18, 'wood_p', 'flrtdb'); [k.b_(sx * (W / 2 - .3) - .12, H + .10, zf, sx * (W / 2 - .3) + .12, H + .34, zf + A - .3, 'wood_p', 'lrd') for sx in (-1, 1)]
    F = front(W, 1, 0, 0, zf + A - .5 + .35); signboard(k, F, W / 2 - 3.0, H + .30, 6.0, 's_choy', 1.0, .16); k.b_(-1.4, 0, zf + A, 1.4, .16, zf + A + .5, 'conc', 'flrt')
    for i, x in enumerate((-7.6, -4.7, 4.7, 7.6) if not lod else (-7.4, 4.8)): topchan(k, x, zf + A - 1.9 - .4 * (i % 2)); 
    if not lod:
        for a, b in zip(X[:-1], X[1:]):
            if not (a < 0 < b or abs(a + b) < 3.2): k.b_(a + .1, .85, zf + A - .33, b - .1, .92, zf + A - .27, 'wood_p', 'flrtdb'); [k.b_(q - .02, .33, zf + A - .32, q + .02, .85, zf + A - .28, 'wood_p', 'flrb') for q in np.linspace(a + .35, b - .35, 7)]
        k.b_(W * .28, H + 1.2, cz - 2.4, W * .28 + .8, H + 3.1, cz - 1.8, 'ybrick', 'flrtb')
    return k.m


def fuel(lod, v=0):
    w, h, d = sz('fuel_station'); k = S(lod); zc = 3.6; CW, CD = 25.0, 11.0; g = paint(24, 118, 78)
    n = 8 if not lod else 2; [k.plate([V(14 - 28 * i / n, .015, 11 - 22 * j / 6), V(14 - 28 * (i + 1) / n, .015, 11 - 22 * j / 6), V(14 - 28 * (i + 1) / n, .015, 11 - 22 * (j + 1) / 6), V(14 - 28 * i / n, .015, 11 - 22 * (j + 1) / 6)], 'yard', None, WHITE, .95) for i in range(n) for j in range(6)]
    # canopy
    for fr, L, s in around(CW, CD, 0, 5.35, zc):
        k.box(fr, 0, 0, -.1, L, 1.0, .05, 'paint', 'f', WHT); k.plate((fr.at(0, .10, .056), fr.at(L, .10, .056), fr.at(L, .38, .056), fr.at(0, .38, .056)), 'paint', None, g)
        if s in 'fb': cell(k, fr, L / 2 - 3.0, -.05, 6.6, 1.1, 's_fuel', z=.10)
    k.under(-CW / 2, zc - CD / 2, CW / 2, zc + CD / 2, 5.35, 'paint', 1, 1, WHT, .62); k.floor(CW, CD, 6.34, 'roofb', z=zc)
    if not lod: [k.under(x - .5, z - .5, x + .5, z + .5, 5.335, 'led') for x in np.linspace(-10, 10, 5) for z in (zc - 3, zc, zc + 3)]
    for x in (-6.8, 6.8):
        for z in (zc - 3.2, zc + 3.2): k.b_(x - .22, .15, z - .22, x + .22, 5.36, z + .22, 'paint', 'flrb', WHT); k.b_(x - .24, .15, z - .24, x + .24, 1.1, z + .24, 'paint', 'flrtb', g) if not lod else None
        k.b_(x - .75, .0, zc - 4.2, x + .75, .17, zc + 4.2, 'conc', 'flrtb'); 
        for z in (zc - 1.5, zc + 1.5):
            k.b_(x - .28, .17, z - .45, x + .28, 2.05, z + .45, 'paint', 'fbt', WHT); [cell(k, Frame((x + s * .281, .17, z + s * -.45 if s > 0 else z + .45), (0, 0, s), (0, 1, 0), (s, 0, 0)), 0, 0, .9, 1.88, 'pump') for s in (1, -1)]
        if not lod: [k.m.lathe((x, .17, z), [(.07, 0), (.07, .85), (0, .9)], 6, k.R['paint'], mat='props', tint=paint(230, 180, 40)) for z in (zc - 4.0, zc + 4.0)]
    # shop
    W, D, z2 = 13.0, 6.2, -7.4
    for fr, L, s in around(W, D, 0, 0, z2):
        m = round(L / 3.2); bw = L / m; [cell(k, fr, i * bw, 0, bw, 3.4, ('sf_2', 'sf_1', 'sf_2', 'sf_3')[i] if s == 'f' else 'sf_w', WHT) for i in range(m)]
    flat_top(k, W, D, 3.4, .9, g, z=z2, reg='paint' if False else 'stucco'); k.b_(-W / 2, 0, z2 + D / 2, W / 2, .12, z2 + D / 2 + 1.0, 'conc', 'flrt'); signboard(k, front(W, D, 0, 0, z2), 3.5, 3.45, 6.0, 's_oziq', .8, .12)
    # price board at the street corner
    P0 = Frame((13.4, 0, 9.9), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); x = 12.6; k.b_(x - .8, 0, 9.55, x + .8, 1.3, 9.85, 'paint', 'flrtb', DARK); cell(k, Frame((x + .8, 1.3, 9.86), (-1, 0, 0), (0, 1, 0), (0, 0, 1)), 0, 0, 1.6, 4.4, 'price'); cell(k, Frame((x - .8, 1.3, 9.54), (1, 0, 0), (0, 1, 0), (0, 0, -1)), 0, 0, 1.6, 4.4, 'price'); k.b_(x - .8, 1.3, 9.54, x + .8, 5.7, 9.86, 'paint', 'lrt', g); return k.m


def kiosk(lod, v=0):
    w, h, d = sz('kiosk'); k = S(lod); W, D, zc = 3.2, 2.2, -.3; c = [BLUEP, GREENP, REDP][v]; H = 2.6
    for fr, L, s in around(W, D, 0, .12, zc):
        if s == 'f': cell(k, fr, 0, 0, W, H, 'sf_2', c)
        else: k.plate((fr.at(0, 0), fr.at(L, 0), fr.at(L, H), fr.at(0, H)), 'tin' if s == 'b' else 'paint', None, c if s != 'b' else WHT)
    k.b_(-W / 2 - .15, H + .12, zc - D / 2 - .15, W / 2 + .15, H + .66, zc + D / 2 + .25, 'paint', 'flrtbd', WHT); F = front(W, D + .5, 0, 0, zc); signboard(k, F, .0, H + .18, 3.2, 's_kiosk', .42, .02); awning(k, front(W, D, 0, 0, zc), 0, W, H + .05, .95, ['awn_b', 'awn_g', 'awn_r'][v], .35); k.b_(-W / 2, 0, zc - D / 2, W / 2, .12, zc + D / 2 + .1, 'conc', 'flrt')
    if not lod: k.b_(-1.45, .0, zc + D / 2 + .11, -.55, 1.0, zc + D / 2 + .65, 'paint', 'flrb', WHT); k.b_(-1.47, 1.0, zc + D / 2 + .09, -.53, 1.06, zc + D / 2 + .67, 'paint', 'flrt', c); k.b_(.4, .0, zc + D / 2 + .11, 1.3, .55, zc + D / 2 + .5, 'wood_p', 'flrb'); k.plate([V(1.3, .56, zc + D / 2 + .5), V(.4, .56, zc + D / 2 + .5), V(.4, .56, zc + D / 2 + .1), V(1.3, .56, zc + D / 2 + .1)], 'fruit_1', (0, 0, 1.4, 1.2))
    return k.m


def stall(lod, v=0):
    w, h, d = sz('market_stall'); k = S(lod); X, Z = w / 2 - .08, d / 2 - .1; aw = ['awn_r', 'awn_b', 'awn_g'][v]; fr_ = ['fruit_1', 'fruit_2', 'fruit_1'][v]
    for x in (-X, X):
        for z, y in ((-Z, 2.35), (Z, 2.15)): k.b_(x - .03, 0, z - .03, x + .03, y, z + .03, 'galv', 'flrb')
    P = [V(w / 2, 2.12, d / 2), V(-w / 2, 2.12, d / 2), V(-w / 2, 2.88, -.1), V(w / 2, 2.88, -.1)]; k.plate(P, aw, (0, .1, 3, 1)); k.plate([P[1], P[0], P[3], P[2]], aw, (0, .1, 3, 1), WHITE, .5); Q = [V(-w / 2, 2.3, -d / 2), V(w / 2, 2.3, -d / 2), V(w / 2, 2.88, -.1), V(-w / 2, 2.88, -.1)]; k.plate(Q, aw, (0, .1, 3, 1)); k.plate([Q[1], Q[0], Q[3], Q[2]], aw, (0, .1, 3, 1), WHITE, .5); k.plate([V(w / 2, 1.95, d / 2 + .01), V(-w / 2, 1.95, d / 2 + .01), V(-w / 2, 2.12, d / 2 + .01), V(w / 2, 2.12, d / 2 + .01)], aw, (0, 0, 3, .15))
    k.b_(-X, 0, .0, X, .62, Z - .05, 'wood_p', 'flrb'); k.plate([V(X, .62, Z - .05), V(-X, .62, Z - .05), V(-X, 1.02, .0), V(X, 1.02, .0)], fr_, (0, 0, 2.8, 1.2)); k.plate([V(-X, .6, 0), V(X, .6, 0), V(X, 1.02, 0), V(-X, 1.02, 0)], 'wood_p', (0, 0, 2, .5)); k.plate([V(-w / 2, 1.95, d / 2), V(w / 2, 1.95, d / 2), V(w / 2, 2.12, d / 2), V(-w / 2, 2.12, d / 2)], aw, (0, 0, 3, .15), WHITE, .6); k.plate([V(X, .62, 0), V(X, .62, Z - .05), V(X, .625, Z - .05), V(X, 1.02, 0)], 'wood_p', (0, 0, 1, .4)); k.plate([V(-X, .62, Z - .05), V(-X, .62, 0), V(-X, 1.02, 0), V(-X, .625, Z - .05)], 'wood_p', (0, 0, 1, .4))
    k.m.shift(0, 0, -.12) if False else None
    if not lod: [k.b_(x - .28, 0, Z + .02, x + .28, .28, Z + .32, 'wood_p', 'flrb') for x in (-.9, .1)]; [k.plate([V(x + .28, .30, Z + .32), V(x - .28, .30, Z + .32), V(x - .28, .30, Z + .02), V(x + .28, .30, Z + .02)], 'fruit_2', (.02 + i * .7, .3, .66 + i * .7, .8)) for i, x in enumerate((-.9, .1))]; k.b_(.75, 1.02, .02, 1.1, 1.25, .3, 'paint', 'flrtb', paint(200, 204, 206)); k.b_(-1.1, 0, -1.0, -.7, .45, -.6, 'wood_p', 'flrtb')
    return k.m


# ---- mahalla -------------------------------------------------------------------------------------
def gate(k, fr, x, w, h, tint, reg='gate_1', z=-.12, post='ybrick', ptint=WHITE, cap=True, pw=.45):
    """Two leaf metal gate between posts with a small roof."""
    cell(k, fr, x, .04, w, h, reg, tint, z=z); cell(k, Frame(fr.at(x + w, 0, z - .04), -fr.r, fr.u, -fr.n), 0, .04, w, h, 'gate_2', tint)
    for a in (x - pw, x + w): k.box(fr, a, 0, -.30, a + pw, h + .35, .10, post, 'flrb', ptint); k.box(fr, a - .06, h + .35, -.36, a + pw + .06, h + .47, .16, 'conc', 'flrtdb') if not k.lod else None
    k.box(fr, x, h + .04, -.24, x + w, h + .35, .04, post, 'flrtdb', ptint)
    if cap and not k.lod: k.plate((fr.at(x - pw, h + .47, .45), fr.at(x + w + pw, h + .47, .45), fr.at(x + w + pw, h + .80, -.15), fr.at(x - pw, h + .80, -.15)), 'proof', (0, 0, 3, 1), BROWN); k.plate((fr.at(x + w + pw, h + .45, .45), fr.at(x - pw, h + .45, .45), fr.at(x - pw, h + .78, -.15), fr.at(x + w + pw, h + .78, -.15)), 'wood_p', None, WHITE, .5); k.plate((fr.at(x + w + pw, h + .47, -.75), fr.at(x - pw, h + .47, -.75), fr.at(x - pw, h + .80, -.15), fr.at(x + w + pw, h + .80, -.15)), 'proof', (0, 0, 3, 1), BROWN); k.plate((fr.at(x - pw, h + .45, -.75), fr.at(x + w + pw, h + .45, -.75), fr.at(x + w + pw, h + .78, -.15), fr.at(x - pw, h + .78, -.15)), 'wood_p', None, WHITE, .5); k.plate((fr.at(x - pw, h + .45, .45), fr.at(x + w + pw, h + .45, .45), fr.at(x + w + pw, h + .47, .45), fr.at(x - pw, h + .47, .45)), 'wood_p', (0, 0, 2, .06)); [k.plate((fr.at(a_, h + .45, z0_), fr.at(a_, h + .45, z1_), fr.at(a_, h + .80, -.15), fr.at(a_, h + .80, -.15)), 'wood_p', (0, 0, 1, .4), WHITE, .8) for a_, z0_, z1_ in ((x - pw, -.75, .45), (x + w + pw, .45, -.75))]


def yard_wall(k, fr, L, h, reg, tint=WHITE, t=.25, cap='conc'):
    n = max(1, round(L / 3)) if not k.lod else 1; r = k.R[reg]
    for i in range(n):
        a, b = L * i / n, L * (i + 1) / n; k.plate((fr.at(a, 0), fr.at(b, 0), fr.at(b, h), fr.at(a, h)), reg, (0, 0, min(r.wm, b - a), min(r.hm, h)), tint, (.8, .8, 1, 1)); k.plate((fr.at(b, 0, -t), fr.at(a, 0, -t), fr.at(a, h, -t), fr.at(b, h, -t)), reg, (0, 0, min(r.wm, b - a), min(r.hm, h)), tint, (.8, .8, 1, 1))
    k.box(fr, -.02, h, -t - .05, L + .02, h + .08, .05, cap, 'flrtb')


def mahalla(k, W, D, x, zc, H, front_, side, back_, wall, roof, rtint, rh, e=.45, base=None):
    """House body with hip roof. front_/side/back_: modules per bay."""
    for fr, L, s in around(W, D, x, 0, zc):
        q = front_ if s == 'f' else back_ if s == 'b' else side; n = len(q); bw = L / n; [cell(k, fr, i * bw, 0, bw, H, m, wall) for i, m in enumerate(q)]
        if base and not k.lod: k.box(fr, 0, 0, 0, L, .38, .06, base, 'ft')
    k.hip(W, D, H + .10, rh, roof, x=x, z=zc, e=e, under='wood_p', tint=rtint)


def chimney(k, x, z, y0, y1): k.b_(x - .28, y0, z - .22, x + .28, y1, z + .22, 'ybrick', 'flrb') if not k.lod else None; (k.b_(x - .34, y1, z - .28, x + .34, y1 + .08, z + .28, 'conc', 'flrtb') if not k.lod else None)


def house_a(lod, v=0):
    k = S(lod); wall, gt, rf, rt = [(CREAM, paint(60, 120, 96), 'slate', WHITE), (SKYB, paint(60, 100, 160), 'proof', paint(120, 56, 44)), (SAND, paint(110, 74, 52), 'slate', WHITE)][v]
    W, D = 9.4, 9.4; x0 = 2.1; mahalla(k, W, D, x0, -.5, 3.1, ['mh_1', 'mh_1', 'mh_1'] if v != 1 else ['mh_3', 'mh_3', 'mh_3'], ['mh_b', 'mh_b', 'mh_b'], ['mh_b', 'mh_3', 'mh_b'], wall, rf, rt, 1.9, base='ybrick'); chimney(k, x0 + 2.0, -1.5, 4.2, 5.5)
    F = Frame((-2.6, 0, 4.2), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); gate(k, F, .42, 3.35, 2.6, gt, 'gate_1' if v != 2 else 'gate_2', post='ybrick'); yard_wall(k, Frame((-6.75, 0, -5.2), (0, 0, 1), (0, 1, 0), (1, 0, 0)), 9.3, 2.3, 'stucco', wall); 
    fr = Frame((-6.85, 0, 4.05), (0, 0, -1), (0, 1, 0), (-1, 0, 0)); yard_wall(k, Frame((-2.6, 0, -5.15), (-1, 0, 0), (0, 1, 0), (0, 0, 1)), 4.2, 2.3, 'stucco', wall); k.plate([V(-2.6, .02, 4.1), V(-6.7, .02, 4.1), V(-6.7, .02, -5.1), V(-2.6, .02, -5.1)], 'yard', None, WHITE, .8)
    if not lod:                                   # vine over the yard
        [k.b_(-6.6, 2.55, z - .03, -2.6, 2.61, z + .03, 'wood_p', 'flrtdb') for z in (-3, -.5, 2.0)]; vines(k, -6.6, -4.4, -2.7, 3.0, 2.68)
    return k.m


def vines(k, x0, z0, x1, z1, y, n=None, seed=3):
    """Grape leaves on a trellis (leaf cards)."""
    r = random.Random(seed); G = [GREEN['mulb1'], GREEN['mulb2'], GREEN['chinar2']]; n = n or int((x1 - x0) * (z1 - z0) / 1.5)
    for i in range(n):
        g = r.choice(G); q = g.uv(); x, z = r.uniform(x0 + .4, x1 - .4), r.uniform(z0 + .4, z1 - .4); s = r.uniform(.75, 1.15); a = r.uniform(0, 6.28); u, w = V(math.cos(a), r.uniform(-.22, .22), math.sin(a)) * s, V(-math.sin(a), r.uniform(-.22, .22), math.cos(a)) * s; c = V(x, y + r.uniform(-.12, .22), z); t = sq((.62, .74, .50)); nn = np.cross(w, u); nn = nn if nn[1] > 0 else -nn; k.m.add([c - u - w, c + u - w, c + u + w, c - u + w], [(q[0], q[1]), (q[2], q[1]), (q[2], q[3]), (q[0], q[3])], [(0, 1, 2), (0, 2, 3)], [nn / np.linalg.norm(nn)] * 4, 'green', t, r.uniform(.7, 1.0))


def house_b(lod, v=0):
    """Two floors, open wooden gallery upstairs."""
    k = S(lod); wall, rt = [(SAND, paint(50, 108, 92)), (WHT, paint(120, 56, 44))][v]; W, D, H = 10.8, 7.0, 3.1; zc = -1.55
    for fr, L, s in around(W, D, 0, 0, zc):
        q = ['mh_2', 'mh_b', 'mh_2', 'mh_2'] if s == 'f' else ['mh_b', 'mh_3', 'mh_b', 'mh_3'] if s == 'b' else ['mh_b', 'mh_b']; n = len(q); bw = L / n; [cell(k, fr, i * bw, 0, bw, H, m, wall) for i, m in enumerate(q)]; q2 = ['mh_1', 'mh_b', 'mh_1', 'mh_1'] if s == 'f' else q; [cell(k, fr, i * bw, H + .2, bw, H, m, wall) for i, m in enumerate(q2)]; k.box(fr, 0, H, 0, L, H + .2, .06, 'ybrick', 'ftd')
        if s == 'f': cell(k, fr, bw * 1.5 - .9, 0, 1.8, 3.0, 'mh_d', wall, z=.03); cell(k, fr, bw * 1.5 - .9, H + .2, 1.8, 3.0, 'mh_d', wall, z=.03)
    zf = zc + D / 2; A = 2.1; frieze(k, W, D, 0, 2 * H + .2, zc, .24); k.hip(W, D + A, 2 * H + .5, 1.75, 'proof', z=zc + A / 2, e=.45, under='wood_p', tint=rt); k.b_(-W / 2, H + .02, zf, W / 2, H + .22, zf + A, 'wood_p', 'flrt'); k.under(-W / 2, zf, W / 2, zf + A, H + .02, 'wood_p', 4 if not lod else 1, 2 if not lod else 1, WHITE, (.4, .7))
    X = np.linspace(-W / 2 + .2, W / 2 - .2, 5); [column(k, x, zf + A - .2, H - .0, y=H + .22) for x in X]; [k.b_(x - .14, 0, zf + A - .34, x + .14, H + .02, zf + A - .06, 'ybrick', 'flrb') for x in X[[0, 2, 4]]]; k.b_(-W / 2, 2 * H + .2, zf + A - .3, W / 2, 2 * H + .42, zf + A - .1, 'wood_p', 'flrdb')
    k.under(-W / 2, zf, W / 2, zf + A, 2 * H + .42, 'ceil', 5 if not lod else 1, 1, WHITE, (.35, .65)); k.b_(-W / 2, H + 1.08, zf + A - .24, W / 2, H + 1.16, zf + A - .16, 'wood_p', 'flrtdb')
    if not lod: [k.b_(x - .025, H + .22, zf + A - .22, x + .025, H + 1.08, zf + A - .18, 'wood_p', 'flrb') for x in np.linspace(-W / 2 + .35, W / 2 - .35, 34)]; chimney(k, 3.2, zc - 1, 2 * H + 1.2, 2 * H + 2.7)
    else: k.b_(-W / 2, H + .22, zf + A - .21, W / 2, H + 1.08, zf + A - .19, 'wood_c' if False else 'wood_p', 'fb', ao=.75)
    F = Frame((5.9, 0, 5.3), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); yard_wall(k, F, 6.6, 1.5, 'ybrick'); gate(k, F, 7.1, 3.5, 2.35, [paint(60, 120, 96), paint(116, 70, 44)][v], pw=.42) if True else None; k.plate([V(5.9, .02, 5.2), V(-5.9, .02, 5.2), V(-5.9, .02, zf), V(5.9, .02, zf)], 'pave', None, WHITE, .85); return k.m


def house_c(lod, v=0):
    """Newer brick house with a tall ornamental gate."""
    k = S(lod); rt, gt = [(paint(112, 62, 46), paint(120, 78, 50)), (paint(58, 92, 132), paint(70, 96, 140))][v]; W, D = 10.8, 8.6; x0 = 2.4; H = 3.3; zc = -.8; tint = [WHITE, paint(255, 226, 206)][v]
    mahalla(k, W, D, x0, zc, H, ['mh_2', 'mh_k', 'mh_2', 'mh_2'], ['mh_k'] * 3, ['mh_k', 'mh_2', 'mh_k', 'mh_k'], tint if v else WHITE, 'proof', rt, 2.0, e=.5); F = front(W, D, x0, 0, zc); cell(k, F, W * .375 - .9, 0, 1.8, 3.2, 'mh_d', CREAM, z=.05); k.box(F, W * .375 - 1.2, 0, 0, W * .375 + 1.2, .3, 1.0, 'conc', 'flrt')
    if not lod: [k.box(F, x - .16, 0, 0, x + .16, H, .14, 'ybrick', 'flr') for x in (.16, W / 4, W / 2, W * .75, W - .16)]; chimney(k, x0 + 3.2, -2, 4.4, 6.0)
    G = Frame((-3.1, 0, 5.2), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); gate(k, G, .5, 3.6, 2.9, gt, post='ybrick', pw=.5); L = Frame((x0 + W / 2, 0, 5.2), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); yard_wall(k, L, W + .1, 1.25, 'ybrick')
    if not lod: [k.box(L, x, 1.33, -.14, x + .03, 2.05, -.11, 'cast', 'flrb') for x in np.linspace(.2, W - .2, 48)]; k.box(L, 0, 1.95, -.145, W, 1.99, -.105, 'cast', 'flrtd'); [k.box(L, x - .2, 0, -.33, x + .2, 2.15, .08, 'ybrick', 'flrtb') for x in (.2, W / 2, W - .1)]
    k.plate([V(7.8, .02, 5.0), V(-7.6, .02, 5.0), V(-7.6, .02, zc + D / 2), V(7.8, .02, zc + D / 2)], 'pave', None, WHITE, .85); k.plate([V(-3.0, .02, zc + D / 2), V(-7.7, .02, zc + D / 2), V(-7.7, .02, -5.1), V(-3.0, .02, -5.1)], 'yard', None, WHITE, .75); yard_wall(k, Frame((-7.65, 0, -5.3), (0, 0, 1), (0, 1, 0), (1, 0, 0)), 10.4, 2.3, 'ybrick'); yard_wall(k, Frame((-3.0, 0, -5.2), (-1, 0, 0), (0, 1, 0), (0, 0, 1)), 4.7, 2.3, 'ybrick'); return k.m


def house_d(lod, v=0):
    """Old clay house with a flat earth roof and wooden beam ends."""
    k = S(lod); W, D, H = 10.4, 7.6, 3.1; zc = -.7; t = [WHITE, paint(255, 240, 220)][v]
    for fr, L, s in around(W, D, 0, 0, zc): q = ['mh_c', 'mh_cl', 'mh_c', 'mh_cl'] if s == 'f' else ['mh_cl'] * (4 if s == 'b' else 3); n = len(q); bw = L / n; [cell(k, fr, i * bw, 0, bw, H, m, t) for i, m in enumerate(q)]
    F = front(W, D, 0, 0, zc); cell(k, F, W * .375 - .9, 0, 1.8, 3.0, 'mh_d', paint(196, 168, 128), z=.04); flat_top(k, W, D, H, .55, t, z=zc, reg='clay', cap='clay', roof='clay')
    if not lod: [k.box(fr, x - .06, H - .15, 0, x + .06, H - .03, .32, 'wood_p', 'flrtd') for fr in (F, back(W, D, 0, 0, zc)) for x in np.linspace(.5, W - .5, 13)]; k.box(F, 1.0, 0, 0, 2.6, .42, .5, 'wood_p', 'flrt'); chimney(k, -3.4, -2.5, 3.2, 4.5)
    # shade roof on posts in front of the door
    P0 = zc + D / 2; k.plate([V(1.9, 2.55, P0 + 1.9), V(-2.4, 2.55, P0 + 1.9), V(-2.4, 2.9, P0), V(1.9, 2.9, P0)] if False else [V(4.6, 2.5, P0 + 1.7), V(-1.2, 2.5, P0 + 1.7), V(-1.2, 2.85, P0), V(4.6, 2.85, P0)], 'slate', None); k.plate([V(-1.2, 2.49, P0 + 1.7), V(4.6, 2.49, P0 + 1.7), V(4.6, 2.84, P0), V(-1.2, 2.84, P0)], 'wood_p', None, WHITE, .5); [column(k, x, P0 + 1.55, 2.5, .8) for x in (4.4, 1.7, -1.0)]; return k.m


def wall_3m(lod, v=0):
    k = S(lod); reg, t, cap = [('clay', WHITE, 'clay'), ('stucco', CREAM, 'ybrick'), ('ybrick', WHITE, 'conc')][v]; w, H = 3.0, 2.42
    for fr in (front(w, .26), back(w, .26)): r = k.R[reg]; k.plate((fr.at(0, 0), fr.at(w, 0), fr.at(w, H), fr.at(0, H)), reg, (0, 0, min(r.wm, w), min(r.hm, H)), t, (.72, .72, 1, 1))
    for fr in (right(w, .26), left(w, .26)): k.plate((fr.at(0, 0), fr.at(.26, 0), fr.at(.26, H), fr.at(0, H)), reg, (0, 0, .26, 2.0), t, (.72, .72, 1, 1))
    f = front(w, .38, 0, H, 0); k.box(f, 0, 0, -.38, w, .10, 0, cap, 'flrbd', t if cap == 'clay' else WHITE); [k.plate((g.at(0, .10, 0), g.at(w, .10, 0), g.at(w, .18, -.19), g.at(0, .18, -.19)), cap, (0, 0, 2.1, .3), t if cap == 'clay' else WHITE) for g in (f, back(w, .38, 0, H, 0))]
    if v == 1 and not lod: [k.box(front(w, .26), 0, 0, 0, w, .35, .05, 'ybrick', 'ft'), k.box(back(w, .26), 0, 0, 0, w, .35, .05, 'ybrick', 'ft')]
    return k.m


def wall_gate(lod, v=0):
    k = S(lod); w = 4.4; F = Frame((w / 2, 0, .12), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); gate(k, F, .5, 3.4, 2.55, [paint(62, 122, 98), paint(64, 100, 152), paint(118, 78, 52)][v], ['gate_1', 'gate_1', 'gate_2'][v], z=-.10, pw=.5); B = Frame((-w / 2, 0, -.18), (1, 0, 0), (0, 1, 0), (0, 0, -1)); cell(k, B, .5, .04, 3.4, 2.55, 'gate_2', [paint(62, 122, 98), paint(64, 100, 152), paint(118, 78, 52)][v], z=-.16); return k.m


# ---- the player's house ------------------------------------------------------------------------------
def home_garage(lod, v=0):
    """Tidy hovli house with a covered terrace and an open garage for three cars."""
    k = S(lod); L0 = lod == 0; W, D, H = 12.4, 8.3, 3.25; x0, zc = 5.75, -4.25; wall = paint(248, 240, 222); rt = paint(126, 62, 48); A = 2.5; zf = zc + D / 2
    # ---- house ----
    for fr, L, s in around(W, D, x0, 0, zc):
        q = ['mh_2', 'mh_b', 'mh_2', 'mh_2'] if s == 'f' else ['mh_b', 'mh_3', 'mh_b', 'mh_b'] if s == 'b' else ['mh_b', 'mh_2', 'mh_b']; n = len(q); bw = L / n
        for i, m in enumerate(q): cell(k, fr, i * bw, 0, bw, H, m, wall, (.70, .85, 2.30, 2.45, .14) if m == 'mh_2' else None, 'stucco')
        k.box(fr, 0, 0, 0, L, .45, .07, 'ybrick', 'ft'); 
        if L0: [k.box(fr, a, .45, 0, a + .36, H, .07, 'ybrick', 'flr') for a in (0, L - .36)]; k.box(fr, 0, H - .22, 0, L, H, .07, 'ybrick', 'fd')
        k.plate((fr.at(0, H, .0 if not L0 else .07), fr.at(L, H, .0 if not L0 else .07), fr.at(L, H + .24, .0 if not L0 else .07), fr.at(0, H + .24, .0 if not L0 else .07)), 'wood_p', (0, 0, 2, .24), WHITE, .7)
    F = front(W, D, x0, 0, zc); dx = W * .375; cell(k, F, dx - .9, .0, 1.8, 3.05, 'mh_d', wall, z=.05); k.box(F, dx - 1.0, 0, .05, dx + 1.0, .14, .75, 'conc', 'flrt')
    k.hip(W, D + A, H + .22, 2.05, 'proof', x=x0, z=zc + A / 2, e=.5, under='wood_p', tint=rt)
    # terrace
    nx, nz = (6, 2) if L0 else (2, 1); X0, X1 = x0 - W / 2, x0 + W / 2
    for i in range(nx):
        for j in range(nz): a, b = X1 - W * i / nx, X1 - W * (i + 1) / nx; c, e = zf + A - A * j / nz, zf + A - A * (j + 1) / nz; k.plate([V(a, .02, c), V(b, .02, c), V(b, .02, e), V(a, .02, e)], 'pave', None, paint(255, 236, 214), (.95, .95, .62, .62) if j == nz - 1 else .95)
    k.under(X0, zf, X1, zf + A, H + .12, 'ceil', 6 if L0 else 1, 1, WHITE, (.45, .75))
    posts = [X0 + .2, X0 + 2.55, X0 + 5.0, X0 + 7.4, X0 + 9.8, X1 - .2]; [column(k, x, zf + A - .22, H - .10) for x in posts]; k.b_(X0, H - .06, zf + A - .34, X1, H + .16, zf + A - .10, 'wood_p', 'flrdb'); [k.b_(x - .10, H - .06, zf, x + .10, H + .14, zf + A - .3, 'wood_p', 'lrd') for x in (X0 + .12, X1 - .12)]
    for a, b in zip(posts[:-1], posts[1:]):
        if a > X0 + 5.5:                                # rail on the garden side, the door side stays open
            k.b_(a + .1, .78, zf + A - .25, b - .1, .86, zf + A - .19, 'wood_p', 'flrtdb'); k.b_(a + .1, .12, zf + A - .24, b - .1, .17, zf + A - .20, 'wood_p', 'flrtdb') if L0 else None; [k.b_(x - .022, .17, zf + A - .24, x + .022, .78, zf + A - .20, 'wood_p', 'flrb') for x in np.linspace(a + .3, b - .3, 9)] if L0 else None
    if L0:                                              # lamp by the door, chimney, gutter, pots, seat
        lx = x0 + W / 2 - dx - 1.25; k.b_(lx - .06, 2.15, zf + .05, lx + .06, 2.30, zf + .12, 'cast'); k.b_(lx - .09, 1.98, zf + .10, lx + .09, 2.24, zf + .28, 'led', 'flrtbd', paint(255, 240, 206)); k.b_(lx - .11, 2.24, zf + .08, lx + .11, 2.28, zf + .30, 'cast')
        chimney(k, x0 + 2.6, -5.0, 4.6, 5.9); [k.m.tube([V(x, H + .12, zf + A + .46), V(x, H - .25, zf + A - .05), V(x, .1, zf + A - .05)], .045, 6, k.R['galv'], mat='props', tint=rt) for x in (X0 + .06, X1 - .06)]; k.b_(X0 - .5, H + .06, zf + A + .44, X1 + .5, H + .18, zf + A + .56, 'paint', 'flrtd', rt)
        for i, (x, z, s, g) in enumerate(((X0 + 3.4, zf + A - .6, .8, 'bush1'), (X0 + 5.6, zf + .55, .62, 'bush2'), (X1 - 1.0, zf + .6, .7, 'flowers'), (X0 + .75, zf + .5, .7, 'bush1'), (X0 + 1.2, zf + A + .75, .85, 'bush2'), (X0 + 9.0, zf + A + .6, .75, 'flowers'))): pot(k, x, z, s, g, i)
        topchan(k, X1 - 2.6, zf + 1.18, s=1.9); [k.b_(x, .0, 7.4, x + .5, .02, 7.9, 'pave') for x in ()]
    # ---- garage: three open bays ----
    gx0, gx1, gz0, gz1, gh = -12.0, -.5, -8.5, -1.85, 2.72; wi = paint(240, 238, 230)
    gt = gh + .52; B_ = Frame((gx0, 0, gz0), (1, 0, 0), (0, 1, 0), (0, 0, -1)); [k.plate((B_.at(i * 11.5 / 4, 0), B_.at((i + 1) * 11.5 / 4, 0), B_.at((i + 1) * 11.5 / 4, gt), B_.at(i * 11.5 / 4, gt)), 'stucco', (0, 0, 2.99, 2.99), wall, (.75, .75, 1, 1)) for i in range(4)]; k.box(B_, -.05, gt, -.2, 11.5, gt + .1, .07, 'conc', 'flrtdb')
    L_ = Frame((gx0, 0, gz1), (0, 0, -1), (0, 1, 0), (-1, 0, 0)); [k.plate((L_.at(i * 3.325, 0), L_.at((i + 1) * 3.325, 0), L_.at((i + 1) * 3.325, gt), L_.at(i * 3.325, gt)), 'stucco', (0, 0, 2.99, 2.99), wall, (.75, .75, 1, 1)) for i in range(2)]; k.box(L_, 0, gt, -.2, 6.65, gt + .1, .07, 'conc', 'flrtdb'); k.box(L_, 0, 0, 0, 6.65, .45, .05, 'ybrick', 'ft')
    I = Frame((gx1 - .25, 0, gz0 + .25), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); n = 6 if L0 else 3; [k.plate((I.at(i * 11.0 / n, 0), I.at((i + 1) * 11.0 / n, 0), I.at((i + 1) * 11.0 / n, gh), I.at(i * 11.0 / n, gh)), 'stucco', (0, 0, min(2.9, 11 / n), 2.7), wi, (.62, .62, .55, .55)) for i in range(n)]
    for s, x in ((1, gx0 + .25), (-1, gx1 - .25)):
        f = Frame((x, 0, gz0 + .25 if s > 0 else gz1 - .25), (0, 0, s), (0, 1, 0), (s, 0, 0)); [k.plate((f.at(i * 3.075, 0), f.at((i + 1) * 3.075, 0), f.at((i + 1) * 3.075, gh), f.at(i * 3.075, gh)), 'stucco', (0, 0, 2.9, 2.7), wi, ((.62, .8, .7, .55) if (i == 0) == (s > 0) else (.8, .95, .85, .7)) if s > 0 else ((.95, .8, .7, .85) if i == 0 else (.8, .62, .55, .7))) for i in range(2)]
    for i, cx in enumerate((-10.0, -6.25, -2.5)): k.plate([V(cx + 1.875, .012, gz1), V(cx - 1.875, .012, gz1), V(cx - 1.875, .012, gz0 + .25), V(cx + 1.875, .012, gz0 + .25)], 'gfloor', None, WHITE, (.95, .95, .58, .58)); k.under(cx - 1.875, gz0 + .25, cx + 1.875, gz1, gh, 'stucco', 1, 2 if L0 else 1, wi, (.5, .78))
    G = Frame((gx1, 0, gz1), (-1, 0, 0), (0, 1, 0), (0, 0, 1))
    for a, b in ((0, .25), (3.75, 4.0), (7.5, 7.75), (11.25, 11.5)): k.box(G, a, 0, -.25, b, gh + .05, 0, 'ybrick', 'flrb'); k.box(G, a - .03, 0, -.28, b + .03, .3, .03, 'conc', 'flrtb') if L0 else None
    k.box(G, 0, gh, -.25, 11.5, gh + .52, .02, 'stucco', 'fdb', wall); k.box(G, -.05, gh + .52, -.35, 11.55, gh + .62, .12, 'conc', 'flrtdb'); k.box(G, 0, gh + .10, .02, 11.5, gh + .20, .06, 'ybrick', 'ftd') if L0 else None
    for i in range(3):                                   # rolled up doors and rails
        a = .25 + i * 3.75; q = [(.17, 0)]; k.m.tube([G.at(a, gh - .19, -.46), G.at(a + 3.5, gh - .19, -.46)], .17, 9 if L0 else 5, k.R['rollup'], mat='props', uv=(0, 0, 1, 1)); k.box(G, a, gh - .42, -.31, a + 3.5, gh - .16, -.27, 'rollup', 'fbd'); [k.box(G, x, 0, -.32, x + .06, gh - .2, -.26, 'galv', 'flrb') for x in (a, a + 3.44)] if L0 else None
    k.floor(11.4, 6.55, gh + .42, 'roofb', x=-6.25, z=-5.2)
    if L0:                                               # inside: shelf, tool board, bench, tyres, lamps
        cell(k, I, .5, .05, 2.4, 1.95, 'shelf', z=.40); k.box(I, .5, .05, 0, 2.9, 2.0, .395, 'cast', 'lrt'); cell(k, I, 4.35, 1.15, 2.4, 1.35, 'toolb', z=.04); k.box(I, 4.3, .78, 0, 6.8, .86, .62, 'wood_p', 'flrtd'); [k.box(I, x, 0, .05, x + .08, .78, .56, 'galv', 'flrb') for x in (4.4, 6.65)]; k.box(I, 4.6, .0, .1, 5.5, .62, .55, 'paint', 'flrt', paint(180, 50, 44)); [k.box(I, 4.62, .10 + j * .17, .55, 5.48, .24 + j * .17, .565, 'paint', 'f', paint(205, 70, 60)) for j in range(3)]
        for i in range(4): k.m.lathe((-11.2, .012 + i * .205, -7.85), [(.17, .0), (.29, .0), (.315, .04), (.315, .165), (.29, .205), (.17, .205)], 14, k.R['tyre'], mat='props', urep=2); k.m.disc((-11.2, .22 + i * .205, -7.85), .0, 3, k.R['cast'], mat='props') if False else None
        k.m.disc((-11.2, .834, -7.85), .29, 14, k.R['tyres'], mat='props'); lean = Frame((-11.72, .31, -6.6), (0, 0, 1), (0, 1, 0), (1, 0, 0)); [k.m.add([lean.at(0, 0, .28)] + [lean.at(math.cos(t) * .31, math.sin(t) * .31, .28 - math.sin(t) * .06) for t in np.linspace(0, 2 * math.pi, 15)], [(k.R['tyres'].uv(.5, .5, 1, 1)[:2])] + [k.R['tyres'].uv(.5 + .5 * math.cos(t), .5 + .5 * math.sin(t), 1, 1)[:2] for t in np.linspace(0, 2 * math.pi, 15)], [(0, j + 2, j + 1) for j in range(14)], [(1, 0, 0)] * 16, 'props')]
        for cx in (-10.0, -6.25, -2.5): k.b_(cx - .60, gh - .09, -4.6, cx + .60, gh - .02, -4.45, 'paint', 'flrb', WHT); k.under(cx - .56, -4.60, cx + .56, -4.45, gh - .095, 'led', part=(.3, .2, .7, .8))
        k.b_(-.98, .0, -7.9, -.80, 1.5, -7.0, 'paint', 'flrt', paint(150, 154, 160)); k.m.lathe((-1.25, .012, -6.3), [(.2, 0), (.2, .55), (.18, .6), (0, .6)], 10, k.R['paint'], mat='props', tint=paint(60, 96, 150)); k.b_(-8.45, .9, -2.12, -8.10, 1.45, -2.09, 'route') if False else None
    # ---- yard, front wall, trellis ----
    n = (4, 4) if L0 else (2, 2)
    for i in range(n[0]):
        for j in range(n[1]): a, b = -.5 - 11.5 * i / n[0], -.5 - 11.5 * (i + 1) / n[0]; c, e = 8.5 - 10.35 * j / n[1], 8.5 - 10.35 * (j + 1) / n[1]; k.plate([V(a, .008, c), V(b, .008, c), V(b, .008, e), V(a, .008, e)], 'yard', None, WHITE, .97)
    for a, b in ((-.2, 2.2), (3.8, 12.0)):
        fr = Frame((b, 0, 8.45), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); yard_wall(k, fr, b - a, .62, 'ybrick', t=.24)
        if L0: m = int((b - a) / .13); [k.box(fr, x - .010, .70, -.13, x + .010, 1.28, -.11, 'cast', 'flrb') for x in np.linspace(.15, b - a - .15, m)]; [k.box(fr, 0, y, -.14, b - a, y + .03, -.10, 'cast', 'flrtdb') for y in (.78, 1.16)]
        for x in ((0, b - a) if b - a < 4 else (0, (b - a) / 2, b - a)): x_ = min(max(x, .18), b - a - .18); k.box(fr, x_ - .18, 0, -.30, x_ + .18, 1.42, .06, 'ybrick', 'flrb'); k.box(fr, x_ - .23, 1.42, -.35, x_ + .23, 1.52, .11, 'conc', 'flrtdb') if L0 else None
    s_ = Frame((11.98, 0, 8.3), (0, 0, -1), (0, 1, 0), (-1, 0, 0)); yard_wall(k, Frame((12.0, 0, zf + A), (0, 0, 1), (0, 1, 0), (1, 0, 0)), 8.3 - zf - A, 1.2, 'ybrick', t=.2); a_ = Frame((-.45, 0, 8.3), (0, 0, -1), (0, 1, 0), (-1, 0, 0)); yard_wall(k, a_, 5.6, .5, 'ybrick', t=.2)
    [k.plate([V(3.75, .014, 8.3 - i * .98), V(2.25, .014, 8.3 - i * .98), V(2.25, .014, 7.36 - i * .98), V(3.75, .014, 7.36 - i * .98)], 'pave', None, WHITE, .95) for i in range(6)] if L0 else k.plate([V(3.75, .014, 8.3), V(2.25, .014, 8.3), V(2.25, .014, zf + A), V(3.75, .014, zf + A)], 'pave')
    if L0:
        for x in (4.4, 7.4): [k.b_(x - .05, 0, z - .05, x + .05, 2.35, z + .05, 'wood_p', 'flrb') for z in (3.4, 7.4)]; k.b_(x - .05, 2.35, 3.1, x + .05, 2.45, 7.7, 'wood_p', 'flrtdb')
        [k.b_(4.1, 2.45, z - .03, 7.7, 2.51, z + .03, 'wood_p', 'flrtdb') for z in np.linspace(3.3, 7.5, 6)]; vines(k, 4.0, 3.0, 7.8, 7.8, 2.62, 26); G2 = GREEN['mulb1']; q = G2.uv()
        for x, z in ((4.4, 3.4), (7.4, 7.4), (7.4, 3.4)): [k.m.add([V(x, y, z) + u * -.42 + V(0, -.5, 0), V(x, y, z) + u * .42 + V(0, -.5, 0), V(x, y, z) + u * .42 + V(0, .5, 0), V(x, y, z) + u * -.42 + V(0, .5, 0)], [(q[0], q[1]), (q[2], q[1]), (q[2], q[3]), (q[0], q[3])], [(0, 1, 2), (0, 2, 3)], [V(-u[2], .4, u[0])] * 4, 'green', sq((.60, .72, .48)), .85) for y in (1.0, 1.8) for u in (V(1, 0, 0), V(0, 0, 1))]
        fl = GREEN['flowers']; [k.m.quad(V(x + 1.6, .0, z), V(x, .0, z), V(x, .55, z - .05), V(x + 1.6, .55, z - .05), fl, uv=fl.uv(), nrm=V(0, .8, .6), ao=(.6, .6, 1, 1)) for x, z in ((8.4, 7.9), (10.1, 7.9), (8.4, 7.6), (10.1, 7.6), (4.4, 7.95), (6.0, 7.95))]; hd = GREEN['hedge']
        g = GREEN['grass']; [k.m.quad(V(x + 1.0, 0, z), V(x, 0, z), V(x, .30, z), V(x + 1.0, .30, z), g, uv=g.uv(), nrm=V(0, 1, 0), ao=(.55, .55, .95, .95)) for x, z in ((9.0, 6.5), (10.2, 5.2), (8.6, 4.4), (10.6, 3.5), (.4, 6.4), (1.0, 4.4))]
    lw = GREEN['lawn']
    def lawn(x0, z0, x1, z1):
        nx, nz = max(1, round((x1 - x0) / 2.4)), max(1, round((z1 - z0) / 2.4))
        if not L0: nx = nz = 1
        for i in range(nx):
            for j in range(nz): a, b, c, e = x1 - (x1 - x0) * i / nx, x1 - (x1 - x0) * (i + 1) / nx, z1 - (z1 - z0) * j / nz, z1 - (z1 - z0) * (j + 1) / nz; k.m.quad(V(a, .03, c), V(b, .03, c), V(b, .03, e), V(a, .03, e), lw, uv=lw.uv(), nrm=V(0, 1, 0), mat='green', tint=(1, 1, 1), ao=.95)
    lawn(3.75, zf + A + .0, 11.9, 8.2); lawn(-.4, zf + A + .0, 2.25, 8.2)
    # wall to the neighbour on the garage side
    N_ = Frame((-11.80, 0, 8.45), (0, 0, -1), (0, 1, 0), (1, 0, 0)) if False else Frame((-11.80, 0, gz1), (0, 0, 1), (0, 1, 0), (1, 0, 0)); yard_wall(k, N_, 10.2, 1.45, 'stucco', wall, t=.2)
    for q in (0.0, 3.3, 6.6, 9.9) if L0 else (9.9,): k.box(N_, q, 0, -.24, q + .32, 1.68, .06, 'ybrick', 'flrb'); k.box(N_, q - .05, 1.68, -.29, q + .37, 1.78, .11, 'conc', 'flrtdb') if L0 else None
    if L0: k.box(N_, 0, 0, 0, 10.2, .30, .04, 'ybrick', 'ft')
    return k.m


def pot(k, x, z, s, g, i):
    """Clay pot with a plant (two crossed cards)."""
    k.m.lathe((x, .02, z), [(.13 * s + .03, 0), (.20 * s + .03, .30 * s), (.22 * s + .03, .34 * s), (.18 * s, .34 * s)], 9, k.R['pot'], mat='props'); k.m.disc((x, .02 + .32 * s, z), .19 * s, 9, k.R['soil'], mat='props', ao=.7); G = GREEN[g]; q = G.uv(); h, w = (.95 * s, .48 * s) if g != 'flowers' else (.42 * s, .36 * s)
    for u in (V(1, 0, .2), V(-.2, 0, 1)): c = V(x, .02 + .30 * s, z); k.m.add([c - u * w, c + u * w, c + u * w + V(0, h, 0), c - u * w + V(0, h, 0)], [(q[0], q[1]), (q[2], q[1]), (q[2], q[3]), (q[0], q[3])], [(0, 1, 2), (0, 2, 3)], [V(-.3, .9, .3)] * 4, 'green', (1, 1, 1), (.65, .65, 1, 1))


SHOPS = dict(shop_a=(shop_a, 4), shop_b=(shop_b, 3), shop_c=(shop_c, 3), shop_d=(shop_d, 3), supermarket=(supermarket, 2), choyxona=(choyxona, 2), fuel_station=(fuel, 1), kiosk=(kiosk, 3), market_stall=(stall, 3), house_a=(house_a, 3), house_b=(house_b, 2), house_c=(house_c, 2), house_d=(house_d, 2), wall_3m=(wall_3m, 3), wall_gate=(wall_gate, 3), home_garage=(home_garage, 1))
