"""Offices, towers, mall and the big hotel (atlas 'modern')."""
import random
from build_lib import *
import table as T_
ATLAS = None
sz = lambda n: T_.BY_NAME[n]['size']


def roof_flat(k, w, d, y, h=1.0, par='trav', x=0.0, z=0.0, tint=WHITE, roof='roof', edge=.3, outer=True):
    """Plain parapet with cap and roof."""
    r = k.R[par]
    for fr, L, _ in around(w, d, x, y, z) if outer else ():
        n = max(1, round(L / r.wm)) if not k.lod else max(1, round(L / 12)); [k.plate((fr.at(L * i / n, 0), fr.at(L * (i + 1) / n, 0), fr.at(L * (i + 1) / n, h), fr.at(L * i / n, h)), par, (0, 0, r.wm, h), tint) for i in range(n)]
    if k.lod: k.floor(w, d, y + h, roof, x=x, z=z); return
    for fr, L, _ in around(w, d, x, y, z): k.plate((fr.at(0, h, 0), fr.at(L, h, 0), fr.at(L - edge, h, -edge), fr.at(edge, h, -edge)), 'metal'); k.plate((fr.at(L - edge, -.2, -edge), fr.at(edge, -.2, -edge), fr.at(edge, h, -edge), fr.at(L - edge, h, -edge)), par, (0, 0, 2.9, h + .2), tint, .7)
    k.floor(w - .04, d - .04, y + .1, roof, x=x, z=z)


def machines(k, w, d, y, rnd, n=5, x=0.0, z=0.0):
    """Air handling boxes on a roof."""
    if k.lod: return
    for i in range(n): a, b, c = rnd.uniform(1.6, 3.4), rnd.uniform(1.1, 1.9), rnd.uniform(1.4, 2.4); px, pz = x + rnd.uniform(-w / 2 + 3, w / 2 - 3), z + rnd.uniform(-d / 2 + 3, d / 2 - 3); k.box(front(a, c, px, y, pz), 0, 0, -c, a, b, 0, 'metal', 'flrtb', WHITE, .92)


def office_a(lod, v=0):
    w, h, d = sz('office_a'); k = Kit(ATLAS, lod); rnd = random.Random(11 + v); W, D, zc = 35.2, 15.6, -1.1; t = [WHITE, paint(250, 236, 214)][v]
    for fr, L, s in around(W, D, 0, 0, zc):
        n = 12 if s in 'fb' else 5; bw = L / n
        for i in range(n):
            if s in 'fb' and i in (5, 6):
                if i == 5: cell(k, fr, i * bw, 0, 2 * bw, 4.2, 'oa_e', t, (.8, .0, 5.2, 3.5, .5), 'trav')
            else: cell(k, fr, i * bw, 0, bw, 4.2, 'oa_g', t, (.30, .5, 2.70, 3.6, .3), 'trav')
            for f in range(5): cell(k, fr, i * bw, 4.2 + f * 3.5, bw, 3.5, rnd.choice(('oa_1', 'oa_2', 'oa_3', 'oa_2')), t, (.42, .62, 2.58, 3.02, .26), 'trav')
            cell(k, fr, i * bw, 21.7, bw, 1.4, 'oa_c', t)
        ledge(k, fr, L, 22.5, .38, .42, 'trav', t); ledge(k, fr, L, 3.98, .22, .16, 'trav', t)
    for fr in (front(W, D, 0, 0, zc),):
        if not lod: a, b = 4.9 * W / 12, 7.1 * W / 12; k.box(fr, a, 3.35, 0, b, 3.62, 2.2, 'alud', 'flrtd'); [k.box(fr, x, 0, 1.95, x + .12, 3.35, 2.07, 'metal', 'flrb') for x in (a + .1, b - .22)]; k.box(fr, a, 0, 0, b, .15, 2.4, 'gran', 'flrt')
    roof_flat(k, W, D, 23.1, .7, 'trav', z=zc); k.box(front(9, 6, 3, 23.2, zc), 0, 0, -6, 9, 2.0, 0, 'acp', 'flrtb', paint(210, 212, 214)); machines(k, W, D, 23.2, rnd, z=zc); return k.m


def office_b(lod, v=0):
    k = Kit(ATLAS, lod); rnd = random.Random(21 + v); W, D, zc = 25.0, 18.6, -1.5; t = [paint(236, 238, 240), paint(120, 128, 138)][v]
    for fr, L, s in around(W, D, 0, 0, zc):
        n = 7 if s in 'fb' else 5; c = 1.5; bw = (L - 2 * c) / n
        for f in range(8):
            y = 4.6 + f * 3.6
            for a in (0, L - c): cell(k, fr, a, y, c, 3.6, 'ob_p', t)
            for i in range(n): cell(k, fr, c + i * bw, y, bw, 3.6, rnd.choice(('ob_1', 'ob_2', 'ob_3', 'ob_1')))
        for i in range(n): cell(k, fr, c + i * bw, 0, bw, 4.6, 'ob_l', t, (0, .3, 3.2, 4.3, .8) if lod == 0 else None, 'acp'); cell(k, fr, c + i * bw, 33.4, bw, 2.4, 'ob_c', t)
        for a in (0, L - c): k.box(fr, a, 0, -.01, a + c, 4.6, 0, 'gran', 'f'); cell(k, fr, a, 33.4, c, 2.4, 'ob_p', t)
        if not lod:                                   # upright fins
            for i in range(n + 1): x = c + i * bw; k.box(fr, x - .06, 4.6, 0, x + .06, 35.8, .32, 'alud', 'flr', WHITE)
        ledge(k, fr, L, 4.35, .4, .5 if s == 'f' else .2, 'acp', t)
    if not lod: fr = front(W, D, 0, 0, zc); k.box(fr, W * .32, 3.4, 0, W * .68, 3.7, 3.0, 'alud', 'flrtd'); [k.box(fr, x, 0, 2.6, x + .16, 3.4, 2.76, 'metal', 'flrb') for x in (W * .34, W * .65)]
    roof_flat(k, W, D, 35.8, .6, 'acp', tint=t, z=zc); k.box(front(8, 7, 0, 35.9, zc), 0, 0, -7, 8, 1.0, 0, 'acp', 'flrtb', t) if lod else machines(k, W, D, 35.9, rnd, 4, z=zc); return k.m


def office_c(lod, v=0):
    k = Kit(ATLAS, lod); rnd = random.Random(31 + v); W, D, zc = 43.0, 14.4, -2.0; t = [WHITE, paint(255, 240, 222)][v]
    for fr, L, s in around(W, D, 0, 0, zc):
        n = 12 if s in 'fb' else 4; bw = L / n
        for i in range(n):
            cell(k, fr, i * bw, 0, bw, 5.0, 'oc_g', t); cell(k, fr, i * bw, 5.0, bw, 7.2, 'oc_a', t); cell(k, fr, i * bw, 12.2, bw, 3.2, 'oc_t', t); cell(k, fr, i * bw, 15.4, bw, 1.6, 'oc_c', t)
            if not lod: x = i * bw; k.box(fr, x - .15 if i else 0, 5.0, 0, x + .15, 15.4, .22, 'trav', 'flr', t)
        ledge(k, fr, L, 4.72, .28, .30, 'trav', t); ledge(k, fr, L, 16.5, .34, .50, 'trav', t); ledge(k, fr, L, 12.2, .22, .16, 'trav', t) if not lod else None
    if not lod:                                       # free standing arcade over the main door
        fr = front(W, D, 0, 0, zc); a, b = 4 * W / 12, 8 * W / 12; k.box(fr, a, 5.0, 0, b, 5.6, 3.0, 'trav', 'flrtd', t); [k.box(fr, x - .3, 0, 2.3, x + .3, 5.0, 2.9, 'trav', 'flrb', t) for x in np.linspace(a + .4, b - .4, 5)]; [k.box(fr, a - .3, i * .15, 0, b + .3, i * .15 + .15, 4.2 - i * .4, 'gran', 'flrt') for i in range(3)]
    roof_flat(k, W, D, 17.0, .9, 'trav', tint=t, z=zc); k.m.lathe((0, 17.1, zc), [(4.4, 0), (4.4, 1.0)], 20 if not lod else 8, k.R['trav'], tint=t, mat='modern'); k.m.lathe((0, 18.1, zc), [(4.5 * math.cos(a), 1.35 * math.sin(a)) for a in np.linspace(0, math.pi / 2, 5 if not lod else 3)], 20 if not lod else 8, k.R['gold'], tint=paint(40, 140, 170) if False else WHITE, mat='modern'); machines(k, W, D, 17.1, rnd, 3, z=5.5) if False else None; return k.m


def mall(lod, v=0):
    k = Kit(ATLAS, lod); rnd = random.Random(41 + v); W, D = 71.0, 41.0; H = 13.5; g, r = paint(228, 230, 232), [paint(196, 62, 48), paint(44, 108, 150)][v]; z0 = -3.4
    for fr, L, s in around(W, D, 0, 0, z0):
        if s == 'f':
            for i, (n_, w_) in enumerate((('ma_p', 6), ('ma_g', 6), ('ma_g', 6), ('ma_p', 6))): cell(k, fr, i * w_ * 71 / 72, 0, w_ * 71 / 72, 9.0, n_, g) if n_ == 'ma_g' else [cell(k, fr, i * w_ * 71 / 72, j * 4.5, w_ * 71 / 72, 4.5, n_, g) for j in (0, 1)]
            for i, n_ in enumerate(('ma_p', 'ma_g', 'ma_g', 'ma_p')): x = (48 + i * 6) * 71 / 72; cell(k, fr, x, 0, 6 * 71 / 72, 9.0, n_, g) if n_ == 'ma_g' else [cell(k, fr, x, j * 4.5, 6 * 71 / 72, 4.5, n_, g) for j in (0, 1)]
            for i in range(12):
                if not 4 <= i < 8: cell(k, fr, i * 71 / 12, 9.0, 71 / 12, 4.5, 'ma_r' if i % 3 == 1 else 'ma_p', r if i % 3 == 1 else g)
        else:
            n = round(L / 6)
            for i in range(n):
                for j in range(3): c = (i + j) % 5 == 2; cell(k, fr, i * L / n, j * 4.5, L / n, 4.5, 'ma_r' if c else 'ma_p', r if c else g)
            if not lod and s == 'b': [k.box(fr, x, 0, -.05, x + 4, 4.2, .02, 'metal', 'f', paint(150, 154, 160)) for x in (10, 20, 46)]
    # tall front block with the entrance
    bw, bd, bh = 26.0, 14.0, 16.6; F = front(bw, bd, 0, 0, z0 + D / 2 - bd / 2 + 3.2)
    for fr, L, s in around(bw, bd, 0, 0, z0 + D / 2 - bd / 2 + 3.2):
        if s == 'f':
            cell(k, fr, 0, 0, 8.5, 5.0, 'ma_e'); cell(k, fr, 8.5, 0, 9.0, 5.0, 'ma_e'); cell(k, fr, 17.5, 0, 8.5, 5.0, 'ma_e')
            for i in range(4): cell(k, fr, i * 6.5, 5.0, 6.5, 7.6, 'ma_g')
            for i in range(4): cell(k, fr, i * 6.5, 12.6, 6.5, 4.0, 'ma_r', r)
            cell(k, fr, 6.0, 13.6, 14.0, 2.0, 'ma_s', z=.30); k.box(fr, 6.0, 13.6, 0, 20.0, 15.6, .30, 'alud', 'lrtd')
        else: [cell(k, fr, i * L / 2 if s != 'b' else i * L / 4, y, L / (2 if s != 'b' else 4), 4.15, 'ma_p' if j < 3 else 'ma_r', g if j < 3 else r) for j, y in enumerate((0, 4.15, 8.3, 12.45)) for i in range(2 if s != 'b' else 4) if s != 'b' or y > 12]
    k.box(F, 3.0, 4.75, 0, 23.0, 5.25, 4.2, 'acp', 'flrtd', r); [k.box(F, x, 0, 3.6, x + .3, 4.75, 3.9, 'metal', 'flrb') for x in (3.4, 9.0, 16.7, 22.3)] if not lod else None
    roof_flat(k, W, D, H, .8, 'acp', z=z0, tint=g); roof_flat(k, bw, bd, bh, .7, 'acp', z=z0 + D / 2 - bd / 2 + 3.2, tint=r); machines(k, W, D - 12, H + .1, rnd, 9, z=z0 - 5); return k.m


def hotel(lod, v=0):
    """Wide slab, bent like an open book, wrapped in a pierced concrete lattice."""
    w, h, d = sz('hotel_uzbekistan'); k = Kit(ATLAS, lod); rnd = random.Random(51); N = 36; FLr = 17; fh = 3.3; T = 14.5; y0 = 5.2; H = y0 + FLr * fh; sag = d - T - 3.6; W = w - 1.0
    X = lambda f: W / 2 - f * W; Zf = lambda f: d / 2 - 1.8 - sag * (1 - (2 * f - 1) ** 2); step = 1 if lod == 0 else 2
    def fr_(f0, f1, back_=False):
        a, b = V(X(f0), 0, Zf(f0)), V(X(f1), 0, Zf(f1))
        if back_: a, b = V(X(f1), 0, Zf(f1) - T), V(X(f0), 0, Zf(f0) - T)
        r = (b - a) / np.linalg.norm(b - a); return Frame(a, r, (0, 1, 0), np.cross(V(0, 1, 0), r)), np.linalg.norm(b - a)
    for i in range(N):
        for bk in (False, True):
            fr, L = fr_(i / N, (i + 1) / N, bk)
            for f in range(FLr): cell(k, fr, 0, y0 + f * fh, L, fh, rnd.choice(('ho_1', 'ho_2', 'ho_3')))
            if not lod: k.box(fr, -.10, y0, 0, .10, H + 1.0, .32, 'ho', 'flr')
            if i % 2 == 0: f2, L2 = fr_(i / N, (i + 2) / N, bk); cell(k, f2, 0, 0, L2, y0, 'ho_g', z=-1.4)
            k.plate((fr.at(0, H, 0), fr.at(L, H, 0), fr.at(L, H + 1.0, 0), fr.at(0, H + 1.0, 0)), 'ho', (0, 0, 2.7, 1.0))
            k.plate((fr.at(0, y0, -1.4), fr.at(L, y0, -1.4), fr.at(L, y0, 0), fr.at(0, y0, 0)), 'ho', (0, 0, 2.7, 1.4), WHITE, .4) if i % step == 0 or True else None
        a, b = i / N, (i + 1) / N; k.plate((V(X(a), H + .95, Zf(a)), V(X(b), H + .95, Zf(b)), V(X(b), H + .95, Zf(b) - T), V(X(a), H + .95, Zf(a) - T)), 'roof', (0, 0, 2.7, 6))
    for s, f in ((1, 0.0), (-1, 1.0)):
        x, z = X(f), Zf(f); fr = Frame((x, 0, z - T), (0, 0, 1), (0, 1, 0), (1, 0, 0)) if s > 0 else Frame((x, 0, z), (0, 0, -1), (0, 1, 0), (-1, 0, 0))
        for j in range(FLr):
            for i in range(3): cell(k, fr, i * T / 3, y0 + j * fh, T / 3, fh, 'ho_s')
        k.plate((fr.at(0, H), fr.at(T, H), fr.at(T, H + 1), fr.at(0, H + 1)), 'ho', (0, 0, 2.9, 1)); k.plate((fr.at(1.4, 0), fr.at(T - 1.4, 0), fr.at(T - 1.4, y0), fr.at(1.4, y0)), 'gran', (0, 0, 2.9, 2.9)); k.plate((fr.at(0, y0, 0), fr.at(T, y0, 0), fr.at(T, y0 + .01, 0), fr.at(0, y0 + .01, 0)), 'ho')
    # name on the roof, lift rooms, low lobby building in front
    zc = Zf(.5); F = front(24, 1, 0, H + 1.0, zc - 2.0); k.box(F, 4, .5, -.4, 20, 3.0, 0, 'alud', 'lrtdb'); cell(k, F, 4, .5, 16, 2.5, 'ho_n', z=.01); [k.box(F, x, 0, -.3, x + .15, .5, -.1, 'metal', 'flr') for x in (5, 12, 19)] if not lod else None
    for x in (-22, 22): k.box(front(7, 6, x, H + .95, Zf(.5 - x / W) - 7), 0, 0, -6, 7, 2.6, 0, 'ho', 'flrtb')
    LW, LD = 34.0, 9.0; lz = zc + LD / 2 - 2.5
    for fr, L, s in around(LW, LD, 0, 0, lz):
        if s == 'b': continue
        n = 6 if s == 'f' else 2; [cell(k, fr, i * L / n, .3, L / n, 4.7, 'ho_g') for i in range(n)]; ledge(k, fr, L, 5.0, .7, 1.2, 'ho')
    k.box(front(LW, LD, 0, 0, lz), -2, 0, -LD, LW + 2, .3, 2.2, 'gran', 'flrt'); k.floor(LW, LD, 5.68, 'roof', z=lz); return k.m


def glass_box(k, x, z, w, d, y0, fl, fh, mods, rnd, bw=3.4, stripe=None, sw=1.7, sides='frbl', tint=WHITE):
    """Tower volume of glass modules; stripe = module of the upright bands at the corners and in the middle."""
    for fr, L, s in around(w, d, x, 0, z):
        if s not in sides: continue
        e = sw if stripe else 0.0; n = max(1, round((L - 2 * e) / bw)); b = (L - 2 * e) / n
        for f in range(fl):
            y = y0 + f * fh
            if stripe: cell(k, fr, 0, y, e, fh, stripe); cell(k, fr, L - e, y, e, fh, stripe)
            for i in range(n): cell(k, fr, e + i * b, y, b, fh, rnd.choice(mods), tint)


def nest_one(lod, v=0):
    k = Kit(ATLAS, lod); rnd = random.Random(61); M = ('ne_1', 'ne_2', 'ne_3', 'ne_1'); fh = 3.5; P0 = 15.0
    # podium
    PW, PD, pz = 50.4, 41.0, -1.9
    for fr, L, s in around(PW, PD, 0, 0, pz):
        n = round(L / 6)
        for i in range(n): [cell(k, fr, i * L / n, j * 5.0, L / n, 5.0, 'ne_b') for j in range(3)]
        ledge(k, fr, L, P0 - .2, .9, .5, 'gold')
    roof_flat(k, PW, PD, P0 + .7, .4, 'gran', z=pz); F = front(PW, PD, 0, 0, pz); k.box(F, PW * .32, 4.6, 0, PW * .68, 5.1, 3.8, 'alud', 'flrtd')
    # main shaft with set backs
    fine = 1 if lod == 0 else 2
    def shaft(x, z, w, d, y, fl): glass_box(k, x, z, w, d, y, fl, fh, M, rnd, 3.4, 'ne_s'); return y + fl * fh
    a = shaft(0, 0, 27.0, 27.0, P0, 27); roof_flat(k, 27, 27, a, .9, 'gold'); b = shaft(0, 0, 20.4, 20.4, a, 7); roof_flat(k, 20.4, 20.4, b, .9, 'gold'); c = shaft(0, 0, 13.6, 13.6, b, 4)
    for x, z in ((14.6, 0), (-14.6, 0), (0, 14.6), (0, -14.6)): w, d = (2.6, 11.0) if x else (11.0, 2.6); glass_box(k, x, z, w, d, P0, 23, fh, ('ne_s',), rnd, 2.2, None); k.floor(w, d, P0 + 23 * fh, 'gold', x=x, z=z)
    roof_flat(k, 13.6, 13.6, c, 1.2, 'gold'); s = 8 if lod == 0 else 5; k.m.lathe((0, c, 0), [(4.2, 0), (4.2, 3.0), (2.0, 4.0), (1.3, 7.0), (.5, 7.2), (.22, 167.8 - c)], s, k.R['alud'], mat='modern'); return k.m


def tower_a(lod, v=0):
    k = Kit(ATLAS, lod); rnd = random.Random(71 + v); M = ('ca_1', 'ca_2', 'ca_1'); fh = 3.4; S = 30.0; c = 5.0; t = [WHITE, paint(230, 214, 190)][v]; H = 5.0 + 26 * fh; pts = [(S / 2 - c, S / 2), (-S / 2 + c, S / 2), (-S / 2, S / 2 - c), (-S / 2, -S / 2 + c), (-S / 2 + c, -S / 2), (S / 2 - c, -S / 2), (S / 2, -S / 2 + c), (S / 2, S / 2 - c)]
    for a, b in zip(pts, pts[1:] + pts[:1]):
        A, B = V(a[0], 0, a[1]), V(b[0], 0, b[1]); L = np.linalg.norm(B - A); r = (B - A) / L; fr = Frame(A, r, (0, 1, 0), np.cross(V(0, 1, 0), r)); n = max(1, round(L / 3.1)); bw = L / n
        for i in range(n):
            cell(k, fr, i * bw, 0, bw, 5.0, 'ca_l', t)
            for f in range(26): cell(k, fr, i * bw, 5.0 + f * fh, bw, fh, rnd.choice(M), t)
        k.plate((fr.at(0, H), fr.at(L, H), fr.at(L, H + 2.6), fr.at(0, H + 2.6)), 'acp', (0, 0, 2.9, 2.6), t)
        if not lod: [k.box(fr, i * bw - .05, 5.0, 0, i * bw + .05, H + 2.6, .22, 'alud', 'flr') for i in range(0, n + 1, 2)]; ledge(k, fr, L, 4.6, .5, .9, 'acp', t, ends=False)
    k.floor(S - .1, S - 2 * c, H + 1.4, 'roof', cell=9); [k.plate((V(sg * (S / 2 - c), H + 1.4, sg * S / 2), V(-sg * (S / 2 - c), H + 1.4, sg * S / 2), V(-sg * S / 2, H + 1.4, sg * (S / 2 - c)), V(sg * S / 2, H + 1.4, sg * (S / 2 - c))), 'roof') for sg in (1, -1)]; k.box(front(12, 12, 0, H + 1.4, 0), 0, 0, -12, 12, 2.9, 0, 'acp', 'flrtb', t); k.m.tube([V(0, H + 4, 0), V(0, 97.8, 0)], .12, 4, k.R['alud']) if not lod and H + 4 < 97 else None; return k.m


def tower_b(lod, v=0):
    k = Kit(ATLAS, lod); rnd = random.Random(81 + v); fh = 3.3; t = [WHITE, paint(230, 236, 240)][v]
    for x, z, w, d, fl in ((-7.0, -1.6, 25.0, 20.0, 21), (12.6, 2.0, 14.0, 19.5, 17)):
        H = 4.6 + fl * fh
        for fr, L, s in around(w, d, x, 0, z):
            n = max(1, round(L / 3.3)); bw = L / n
            for i in range(n):
                cell(k, fr, i * bw, 0, bw, 4.6, 'ca_l', t); bal = s in 'fb' and i % 4 in (1, 2) or s in 'lr' and i in (1, n - 2)
                for f in range(fl):
                    y = 4.6 + f * fh; m = 'cb_3' if bal else rnd.choice(('cb_1', 'cb_2'))
                    if bal and lod == 0:
                        cell(k, fr, i * bw, y, bw, fh, 'cb_2', t); P = fr.at; a, b = i * bw + .1, (i + 1) * bw - .1; o = 1.0; r = k.R['cb_3']; k.plate((P(a, y, o), P(b, y, o), P(b, y + 1.18, o), P(a, y + 1.18, o)), 'cb_3', (.1, 0, 3.2, 1.18)); k.plate((P(a, y, 0), P(a, y, o), P(a, y + 1.18, o), P(a, y + 1.18, 0)), 'cb_3', (.1, 0, 1.1, 1.18)); k.plate((P(b, y, o), P(b, y, 0), P(b, y + 1.18, 0), P(b, y + 1.18, o)), 'cb_3', (.1, 0, 1.1, 1.18)); k.plate((P(a, y, 0), P(b, y, 0), P(b, y, o), P(a, y, o)), 'conc', (0, 0, 2.9, 1), WHITE, .5); k.plate((P(a, y + .2, o), P(b, y + .2, o), P(b, y + .2, 0), P(a, y + .2, 0)), 'dark')
                    else: cell(k, fr, i * bw, y, bw, fh, m, t)
            k.plate((fr.at(0, H), fr.at(L, H), fr.at(L, H + 1.4), fr.at(0, H + 1.4)), 'acp', (0, 0, 2.9, 1.4), paint(238, 238, 236)); ledge(k, fr, L, 4.3, .45, .5, 'acp', paint(238, 238, 236)) if not lod else None
        roof_flat(k, w, d, H + .5, .9, 'acp', x=x, z=z, outer=False); k.box(front(7, 5, x, H + .6, z), 0, 0, -5, 7, 2.2, 0, 'acp', 'flrtb', paint(200, 202, 206))
    return k.m


MODERN = dict(office_a=(office_a, 2), office_b=(office_b, 2), office_c=(office_c, 2), mall=(mall, 2), hotel_uzbekistan=(hotel, 1), nest_one=(nest_one, 1), city_tower_a=(tower_a, 2), city_tower_b=(tower_b, 2))
