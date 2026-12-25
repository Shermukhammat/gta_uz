"""Brick and Stalin era houses (atlas 'civic')."""
import random
from build_lib import *
from build_homes import wall_grid, entrance, roof_things, FAC, paint, AC as AC_
import build_homes as BH, table as T_
ATLAS = None
SFL = 3.35
K = dict(win=['k_w1', 'k_w2', 'k_w3', 'k_w6', 'k_w7'], low=['k_wg', 'k_wg', 'k_w1', 'k_w3'], bal=['k_b1', 'k_b1', 'k_b2'], stair='k_st', door='k_en', kit='k_w2', blank=['k_bl', 'k_bl'], relief='k_bl')
O = dict(win=['k_w4', 'k_w5', 'k_w8'], low=['k_wg2', 'k_w4', 'k_wg2'], bal=['k_b3', 'k_b3'], stair='k_w5', door='k_w5', kit='k_w5', blank=['k_bl2', 'k_bl2'], relief='k_bl2')
AC_.update(k_w2=(1.90, .12, .80, .55), k_w7=(.02, .18, .80, .55), s_w2=(2.15, .05, .72, .50))
BRICK = dict(sand=(paint(255, 246, 230), paint(188, 196, 190), WHITE), red=(paint(250, 214, 190), paint(170, 190, 200), WHITE), pink=(paint(246, 214, 204), paint(220, 214, 200), WHITE), grey=(paint(236, 236, 232), paint(150, 170, 150), WHITE))


def khrush5(lod, v=0):
    w, h, d = T_.BY_NAME['khrush5']['size']; sc = [BRICK['sand'], BRICK['red'], BRICK['grey']][v]; rnd = random.Random(500 + v); k = Kit(ATLAS, lod); nb = 12; W = w - 1.0; D = 11.4; kx = W / (nb * BAY); kd = D / (4 * BAY); y0 = .8; H = y0 + 5 * FL; zc = -.45
    F, Bk, Rt, Lf = front(W, D, 0, 0, zc), back(W, D, 0, 0, zc), right(W, D, 0, 0, zc), left(W, D, 0, 0, zc)
    for fr, L in ((F, W), (Bk, W), (Rt, D), (Lf, D)): k.band(fr, L, 0, 'pl1', y0, .05, ao=(.62, .62, 1, 1)); k.band(fr, L, H, 'pa3', .35, .10, ao=.9)
    BHw = BH.wall_grid
    BHw(k, F, 'wbwwbw' 'wbwwbw', 5, y0, kx, K, sc, rnd); BHw(k, Bk, 'wkswbw' 'wkswbw', 5, y0, kx, K, sc, rnd); BHw(k, Rt, 'wxxw', 5, y0, kd, K, sc, rnd); BHw(k, Lf, 'wxxw', 5, y0, kd, K, sc, rnd)
    for i in (2, 8): BH.entrance(k, Bk, i * BAY * kx, y0, kx, (paint(236, 230, 216),) * 3, d=1.2)
    if not lod:
        gas = paint(226, 178, 58); yg = y0 + FL - .08
        for a, b in ((0, 1), (2, 4), (5, 7), (8, 10), (11, 12)): k.pipe(F, a * BAY * kx + .05, yg, b * BAY * kx - .05, yg, .035, .10, 'gaspipe', gas)
        for x in (.15, W / 2, W - .15): k.pipe(F, x, .2, x, H, .055, .10, 'metal'); k.pipe(Bk, x, .2, x, H, .055, .10, 'metal')
    k.hip(W, D, H + .35, 2.0, 'slate', z=zc, e=.45)
    if not lod:
        fr = front(W, D, 0, H + .35, zc)
        for i in range(5): x = 4 + i * (W - 8) / 4; k.box(fr, x, .8, -D / 2 - 1.2, x + .9, 2.5, -D / 2 - .5, 'brick', 'flrtb', sc[0]); 
        for i in range(2): x = W * (.3 + .4 * i); k.box(fr, x, .5, -3.4, x + 1.2, 1.55, -2.2, 'plain', 'flrt', paint(200, 200, 196))
    return k.m


def stalin_wall(k, fr, cols, floors, y0, kx, sc, rnd):
    """Plaster facade: pediments below, plain frames above, ground floor rusticated."""
    for i, c in enumerate(cols):
        x = i * BAY * kx
        for f in range(floors):
            y = y0 + f * SFL
            if c == 'e' and f == 0: n = 's_en'
            elif c in 'eb' and f > 0: n = 's_b1' if f == 1 or c == 'b' and f == 2 else 's_w1'
            elif c == 'x': n = 's_bl'
            else: n = 's_w3' if f == 0 else rnd.choice(['s_w1', 's_w1', 's_w2'])
            tint = sc[0]; k.flat(fr, x, y, n, tint, kx=kx)
            if n in AC_ and not k.lod: u = AC_[n]; k.ac(fr, x + u[0] * kx, y + u[1], u[2], u[3])
            if n == 's_b1' and not k.lod: k.box(fr, x + .50 * kx, y - .02, 0, x + 2.55 * kx, y + .14, .72, 'conc', 'flrtd', paint(250, 246, 236)); k.sub(fr, 's_b1', x, y, .55, .14, 2.5, 1.06, .68, tint, kx=kx); k.plate((fr.at(x + .5 * kx, y + 1.06, .68), fr.at(x + 2.55 * kx, y + 1.06, .68), fr.at(x + 2.55 * kx, y + 1.06, .50), fr.at(x + .5 * kx, y + 1.06, .50)), 'conc', (0, 0, 2, .2)); [k.box(fr, q - .06, y + .14, .04, q + .06, y + 1.06, .68, 'plain', 'lr') for q in (x + .58 * kx, x + 2.47 * kx)]


def cornice(k, fr, L, y, z=0.0):
    """Moulded band that really sticks out."""
    k.band(fr, L, y, 's_co', .9, z + .06)
    if k.lod < 2: a = .5; k.plate((fr.at(-a, y + .56, z + .06), fr.at(L + a, y + .56, z + .06), fr.at(L + a, y + .56, z + .55), fr.at(-a, y + .56, z + .55)), 'plain', (0, 0, 2.9, .5), WHITE, .45); k.plate((fr.at(-a, y + .56, z + .55), fr.at(L + a, y + .56, z + .55), fr.at(L + a, y + .90, z + .55), fr.at(-a, y + .90, z + .55)), 'plain', (0, 0, 2.9, .34)); k.plate((fr.at(-a, y + .90, z + .55), fr.at(L + a, y + .90, z + .55), fr.at(L, y + .95, z - .1), fr.at(0, y + .95, z - .1)), 'metal')


STUC = dict(ochre=(paint(244, 208, 142),) * 3, rose=(paint(236, 190, 170),) * 3, cream=(paint(246, 234, 206),) * 3, green=(paint(196, 210, 184),) * 3)


def stalin3(lod, v=0):
    w, h, d = T_.BY_NAME['stalin3']['size']; sc = [STUC['ochre'], STUC['cream'], STUC['rose']][v]; rnd = random.Random(300 + v); k = Kit(ATLAS, lod); nb = 11; W = w - 1.2; D = 13.0; kx = W / (nb * BAY); kd = D / (4 * BAY); y0 = .9; H = y0 + 3 * SFL
    for fr, cs, kk, L in ((front(W, D), 'wwewwwwwbww', kx, W), (back(W, D), 'wwwewwwewww', kx, W), (right(W, D), 'wxxw', kd, D), (left(W, D), 'wxxw', kd, D)):
        k.band(fr, L, 0, 'pl1', y0, .07, ao=(.62, .62, 1, 1)); stalin_wall(k, fr, cs, 3, y0, kk, sc, rnd); cornice(k, fr, L, H)
        if not lod: k.box(fr, 0, y0 + SFL - .10, 0, L, y0 + SFL + .08, .09, 'plain', 'ftd', paint(246, 240, 228)); [k.pipe(fr, x, .2, x, H + .4, .06, .12, 'metal') for x in (.35, L - .35)]
    k.hip(W, D, H + .9, 2.6, 'redroof', e=.45)
    if not lod:
        fr = front(W, D, 0, H + .9)
        for i in range(4): x = 5 + i * (W - 10) / 3; k.box(fr, x, 1.0, -D / 2 - 1.6, x + .8, 3.0, -D / 2 - .9, 'brick', 'flrtb', paint(240, 210, 190))
        for x in (W * .28, W * .72): k.box(fr, x - 1.1, .35, -2.6, x + 1.1, 1.75, -1.4, 'plain', 'flr', sc[0]); k.plate((fr.at(x - 1.25, 1.75, -1.3), fr.at(x + 1.25, 1.75, -1.3), fr.at(x + 1.25, 2.1, -3.6), fr.at(x - 1.25, 2.1, -3.6)), 'redroof', (0, 0, 2.5, 2.4))
    return k.m


def brick3u(lod, v=0):
    w, h, d = T_.BY_NAME['brick3u']['size']; sc = [STUC['rose'], STUC['green']][v]; rnd = random.Random(330 + v); k = Kit(ATLAS, lod); D = 12.2; W = w - 1.2; LZ = d - 1.2; y0 = .8; H = y0 + 3 * SFL - .3; zb = -LZ / 2 + D / 2
    nb = 20; kx = W / (nb * BAY); wing = D; nw = 4; kw_ = wing / (nw * BAY); inner = LZ - D; ni = 5; ki = inner / (ni * BAY); nin = 12; kin = (W - 2 * wing) / (nin * BAY); xw = W / 2 - wing / 2; zw = -LZ / 2 + D + inner / 2; all_ = LZ; na = 9; ka = LZ / (na * BAY)
    W_ = [(back(W, D, 0, 0, zb), 'wwwwewwwwwwwwwwewwww', kx, W), (front(W - 2 * wing, D, 0, 0, zb), 'wwwewwwwewww', kin, W - 2 * wing), (right(W, LZ), 'wwwwwwwww', ka, LZ), (left(W, LZ), 'wwwwwwwww', ka, LZ),
          (front(wing, inner, xw, 0, zw), 'wbbw', kw_, wing), (front(wing, inner, -xw, 0, zw), 'wbbw', kw_, wing), (left(wing, inner, xw, 0, zw), 'wwwww', ki, inner), (right(wing, inner, -xw, 0, zw), 'wwwww', ki, inner)]
    for fr, cs, kk, L in W_:
        k.band(fr, L, 0, 'pl1', y0, .07, ao=(.62, .62, 1, 1)); stalin_wall(k, fr, cs, 3, y0, kk, sc, rnd); k.band(fr, L, H + .3, 's_co', .6, .06)
        k.plate((fr.at(-.4, H + .9, .45), fr.at(L + .4, H + .9, .45), fr.at(L + .4, H + .9, -.1), fr.at(-.4, H + .9, -.1)), 'metal'); k.plate((fr.at(-.4, H + .72, .45), fr.at(L + .4, H + .72, .45), fr.at(L + .4, H + .9, .45), fr.at(-.4, H + .9, .45)), 'plain', (0, 0, 2.9, .18)); k.plate((fr.at(-.4, H + .72, .06), fr.at(L + .4, H + .72, .06), fr.at(L + .4, H + .72, .45), fr.at(-.4, H + .72, .45)), 'plain', (0, 0, 2.9, .4), WHITE, .45)
    k.hip(W, D, H + .9, 2.2, 'redroof', z=zb, e=.35)
    for sx in (1, -1): wing_roof(k, sx * xw, zb, wing, LZ / 2, H + .9, 2.2)
    return k.m


def wing_roof(k, x, z0, w, z1, y, h):
    """Roof of a wing: ridge along z, hipped at the street end, runs into the main roof."""
    e = .35; W = w / 2 + e; ze = z1 + e; r = k.R['redroof']; nz = max(1, round((ze - z0) / 3)) if not k.lod else 2
    for sg in (1, -1):
        for i in range(nz):
            a, b = z0 + (ze - z0) * i / nz, z0 + (ze - z0) * (i + 1) / nz; top = lambda z: min(1.0, (ze - z) / W); rep = 2 if not k.lod else 1; sl = math.hypot(W, h)
            for q in range(rep):
                f0, f1 = q / rep, (q + 1) / rep; P = lambda z, f: V(x + sg * W * (1 - min(f, top(z))), y + h * min(f, top(z)), z); v = lambda z, f: r.uv(0, 0, 1, max(0, min(1, min(f, top(z)) * rep - q)))[3]; u0, u1 = r.uv()[0], r.uv()[2]
                if top(a) <= f0 and top(b) <= f0: continue
                A_, B_ = (a, b) if sg > 0 else (b, a); k.m.quad(P(A_, f0), P(B_, f0), P(B_, f1), P(A_, f1), r, uv=[(u0, v(A_, f0)), (u1, v(B_, f0)), (u1, v(B_, f1)), (u0, v(A_, f1))], nrm=np.array([sg * h, W, 0]) / sl)
    n = 4 if not k.lod else 2
    for i in range(n):
        a, b = x + W - 2 * W * i / n, x + W - 2 * W * (i + 1) / n; t = lambda xx: 1 - abs(xx - x) / W; P = lambda xx, f: V(xx, y + h * f, ze - W * f); u0, u1 = r.uv()[0], r.uv()[2]; v = lambda f: r.uv(0, 0, 1, max(0.0, min(1.0, f)))[3]; k.m.quad(P(a, 0), P(b, 0), P(b, t(b)), P(a, t(a)), r, uv=[(u0, v(0)), (u1, v(0)), (u1, v(t(b))), (u0, v(t(a)))], nrm=np.array([0, W, h]) / math.hypot(W, h))


def arch_wall(k, fr, x0, x1, y0, y1, aw, ah, blank, tint, seg=10):
    """Wall piece x0..x1, y0..y1 with a round arch (width aw, crown ah) in the middle."""
    c = (x0 + x1) / 2; r = aw / 2; sp = ah - r; rg = k.R[blank]; T = lambda a, b, u0, v0: rg.uvm((u0 % rg.wm), (v0 % rg.hm), min((u0 % rg.wm) + a, rg.wm), min((v0 % rg.hm) + b, rg.hm))
    def q(xa, ya, xb, yb):
        n = max(1, math.ceil((yb - ya) / rg.hm - .01)); 
        for i in range(n): a, b = ya + (yb - ya) * i / n, ya + (yb - ya) * (i + 1) / n; k.m.quad(fr.at(xa, a), fr.at(xb, a), fr.at(xb, b), fr.at(xa, b), rg, uv=rg.uvm(0, 0, min(rg.wm, xb - xa), min(rg.hm, b - a)), tint=tint)
    q(x0, y0, c - r, y1); q(c + r, y0, x1, y1)
    A = [math.pi - math.pi * i / seg for i in range(seg + 1)]
    for a, b in zip(A[:-1], A[1:]):
        xa, ya, xb, yb = c + r * math.cos(a), sp + r * math.sin(a), c + r * math.cos(b), sp + r * math.sin(b); u = lambda x, y: rg.uvm(min(rg.wm, max(0, x - (c - r)) % rg.wm), min(rg.hm, max(0, (y - sp) / (y1 - sp)) * rg.hm), 0, 0)[:2]
        k.m.quad(fr.at(xa, ya), fr.at(xb, yb), fr.at(xb, y1), fr.at(xa, y1), rg, uv=[rg.uv((xa - c + r) / aw * .95, (ya - sp) / (y1 - sp), 1, 1)[:2], rg.uv((xb - c + r) / aw * .95, (yb - sp) / (y1 - sp), 1, 1)[:2], rg.uv((xb - c + r) / aw * .95, 1, 1, 1)[:2], rg.uv((xa - c + r) / aw * .95, 1, 1, 1)[:2]], tint=tint)
        if not k.lod:                                             # stone ring
            o = r + .55; Xa, Ya, Xb, Yb = c + o * math.cos(a), sp + o * math.sin(a), c + o * math.cos(b), sp + o * math.sin(b); z = .10; k.plate((fr.at(xa, ya, z), fr.at(xb, yb, z), fr.at(Xb, Yb, z), fr.at(Xa, Ya, z)), 'plain', (0, 0, .9, .55), paint(226, 220, 204)); k.plate((fr.at(Xa, Ya, z), fr.at(Xb, Yb, z), fr.at(Xb, Yb, 0), fr.at(Xa, Ya, 0)), 'plain', (0, 0, .9, .1), paint(226, 220, 204), .8)
    if not k.lod:
        for s in (-1, 1): a, b = sorted((c + s * r, c + s * (r + .55))); k.box(fr, a, 0, 0, b, sp, .10, 'plain', 'flr', paint(226, 220, 204))
    return A, c, r, sp


def oldsoviet5(lod, v=0):
    w, h, d = T_.BY_NAME['oldsoviet5']['size']; sc = [BRICK['pink'], BRICK['red']][v]; rnd = random.Random(520 + v); k = Kit(ATLAS, lod); W = w - .9; D = 12.9; y0 = .9; H = y0 + 5 * FL + .6; aw, ah = 6.0, 7.2; mid = 9.15; side = (W - mid) / 2; ns = 4; ks = side / (ns * BAY); zc = 0.0
    F, Bk, Rt, Lf = front(W, D), back(W, D), right(W, D), left(W, D); kd = D / (4 * BAY)
    for fr, cl, cr in ((F, 'bwww', 'wwwb'), (Bk, 'bwww', 'wwwb')):
        for x0, cs in ((0, cl), (side + mid, cr)):
            sub = fr.moved(x0); k.band(sub, side, 0, 'pl1', y0, .06, ao=(.62, .62, 1, 1)); BH.wall_grid(k, sub, cs, 5, y0, ks, O, sc, rnd, own=0)
        arch_wall(k, fr, side, side + mid, 0, y0 + 2 * FL + 1.45, aw, ah, 'k_bl2', sc[0]); m = fr.moved(side); km = mid / (3 * BAY); yy = y0 + 2 * FL + 1.45
        for i in range(3): k.sub(m, 'k_bl2', i * BAY * km, y0 + 2 * FL, 0, 1.45, BAY, FL, 0, sc[0], kx=km)
        BH.wall_grid(k, m, 'wbw', 2, y0 + 3 * FL, km, dict(O, low=O['win']), sc, rnd, own=0)
        cornice(k, fr, W, H - .6)
        if not lod: k.box(fr, 0, y0 + FL - .12, 0, side, y0 + FL + .06, .10, 'plain', 'ftd', paint(214, 160, 146)); k.box(fr, side + mid, y0 + FL - .12, 0, W, y0 + FL + .06, .10, 'plain', 'ftd', paint(214, 160, 146)); [k.pipe(fr, x, .2, x, H - .3, .06, .12, 'metal') for x in (.3, W - .3)]
    for fr in (Rt, Lf): k.band(fr, D, 0, 'pl1', y0, .06, ao=(.62, .62, 1, 1)); BH.wall_grid(k, fr, 'xwwx', 5, y0, kd, O, sc, rnd, own=0); cornice(k, fr, D, H - .6)
    # passage: walls and round vault
    r = aw / 2; sp = ah - r; n = 8 if not lod else 4; N = 3 if not lod else 1
    for s in (-1, 1):
        f = Frame((s * -r, 0, -D / 2 * s), (0, 0, s), (0, 1, 0), (s, 0, 0))
        for i in range(N): a, b = D * i / N, D * (i + 1) / N; k.m.quad(f.at(a, 0), f.at(b, 0), f.at(b, sp), f.at(a, sp), k.R['k_bl2'], uv=k.R['k_bl2'].uv(), tint=sc[0], ao=(.6, .6, .6, .6) if N == 1 else tuple(.35 + .5 * abs(2 * q / D - 1) for q in (a, b, b, a)))
    for i in range(n):
        a, b = math.pi * i / n, math.pi * (i + 1) / n
        for j in range(N):
            za, zb = -D / 2 + D * j / N, -D / 2 + D * (j + 1) / N; P = lambda t, z: V(r * math.cos(t), sp + r * math.sin(t), z); nn = [V(-math.cos(t), -math.sin(t), 0) for t in (a, a, b, b)]; ao = tuple(.25 + .5 * abs(2 * z / D) for z in (za, zb, zb, za)); k.m.quad(P(a, zb), P(a, za), P(b, za), P(b, zb), k.R['plain'], uv=k.R['plain'].uvm(0, 0, 2.9, 1.2), nrm=nn, tint=paint(226, 214, 196), ao=(ao[1], ao[0], ao[3], ao[2]))
    k.floor(W, D, H + .32, 'roof')
    if not lod:
        fr = front(W, D, 0, H + .3)
        for x in (6, 13, W - 13, W - 6): k.box(fr, x - .6, 0, -D / 2 - .5, x + .6, 1.9, -D / 2 + .3, 'brick', 'flrtb', sc[0])
        BH.roof_things(k, W, D, H + .3, rnd, sc)
    return k.m


OLD = dict(khrush5=(khrush5, 3), stalin3=(stalin3, 3), brick3u=(brick3u, 2), oldsoviet5=(oldsoviet5, 2))
