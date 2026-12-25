"""Landmarks (atlas 'civic', TV tower in 'modern'): theatre, station, parliament, mosque, bazaar dome, circus, arch, statue, metro, fountain."""
import random
from build_lib import *
import table as T_
PROPS = None
ATLAS = MOD = GREEN = None; STATUE = None
sz = lambda n: T_.BY_NAME[n]['size']


def civ(lod): k = Kit(ATLAS, lod); k.m.mat = 'civic'; k.split = 2.2; return k


def lathe(k, c, prof, seg, reg, **a): k.m.lathe(c, prof, seg, k.R[reg], mat=k.R[reg].atlas, **a)


def dome(k, c, r, h, seg, rings, reg, bulge=1.0, u=4, foot=0.0, rib=0, depth=.0, tip=.02):
    """Dome of tiles with real ribs. bulge > 1 gives the pointed onion shape used on mosques."""
    c = np.asarray(c, float); R = k.R[reg]; prof = []
    for i in range(rings + 1):
        t = i / rings; a = t * math.pi / 2; rr = math.cos(a) ** (1 / bulge) * (1 + (bulge - 1) * .55 * math.sin(math.pi * min(1, t * 1.6)) ** 1.0 * .45); prof.append((max(tip, r * rr), foot + h * (math.sin(a) ** (1.0) * .93 + .07 * t ** 2)))
    n = seg; m = k.m
    def P(i, j):
        q, y = prof[i]; a = 2 * math.pi * j / n; w = 1 - depth * (0.5 + 0.5 * math.cos(rib * a)) * (1 - (i / rings) ** 3) if rib else 1; return V(math.sin(a) * q * w, y, math.cos(a) * q * w)
    G = [[P(i, j) for j in range(n + 1)] for i in range(rings + 1)]; N = [[None] * (n + 1) for _ in range(rings + 1)]
    for i in range(rings + 1):
        for j in range(n + 1): du = P(i, j - 1) - P(i, j + 1); dv = P(min(i + 1, rings), j) - P(max(i - 1, 0), j); q = np.cross(dv, du); q = q if q @ V(G[i][j][0], .2 * r, G[i][j][2]) >= 0 else -q; N[i][j] = q / max(np.linalg.norm(q), 1e-9)
    N[rings] = [V(0, 1, 0)] * (n + 1); L = [0.0]
    for i in range(rings): L.append(L[-1] + math.hypot(prof[i + 1][0] - prof[i][0], prof[i + 1][1] - prof[i][1]))
    for i in range(rings):
        for j in range(n):
            u0 = (j * u / n) % 1; u1 = u0 + u / n; q0 = R.uv(1 - u1, L[i] / L[-1], 1 - u0, L[i + 1] / L[-1]); b = [G[i][j + 1], G[i][j], G[i + 1][j], G[i + 1][j + 1]]; nn = [N[i][j + 1], N[i][j], N[i + 1][j], N[i + 1][j + 1]]
            m.add([q + c for q in b], [(q0[0], q0[1]), (q0[2], q0[1]), (q0[2], q0[3]), (q0[0], q0[3])], [(0, 3, 2), (0, 2, 1)], nn, R.atlas)
    return prof[-1][1] + c[1]


def finial(k, c, s=1.0, seg=8):
    """Gold balls and crescent on a dome."""
    c = np.asarray(c, float); pr = [(.05, 0), (.05, .5), (.32, .8), (.34, .95), (.05, 1.3), (.05, 1.5), (.22, 1.75), (.05, 2.0), (.04, 2.5)]; lathe(k, c, [(a * s, b * s) for a, b in pr] if k.lod == 0 else [(.18 * s, 0), (.05 * s, 2.5 * s)], seg if k.lod == 0 else 4, 'goldp')
    if k.lod == 0:
        R = k.R['goldp'].uv(); n = 8; o = c + V(0, 2.95 * s, 0)
        for i in range(n):
            a0, a1 = math.radians(-60 + 300 * i / n + 120 - 30), math.radians(-60 + 300 * (i + 1) / n + 120 - 30); f = lambda a, t: V(math.cos(a) * .48 * s + (t * .10 * s if False else 0), math.sin(a) * .48 * s, 0); w = lambda q: .03 + .13 * math.sin(math.pi * q)
            p = [o + V(math.cos(a0), math.sin(a0), 0) * (.48 - w(i / n)) * s, o + V(math.cos(a1), math.sin(a1), 0) * (.48 - w((i + 1) / n)) * s, o + V(math.cos(a1), math.sin(a1), 0) * .50 * s, o + V(math.cos(a0), math.sin(a0), 0) * .50 * s]
            for sg in (1, -1): k.m.add([q + V(0, 0, .03 * s * sg) for q in p], [(R[0], R[1]), (R[2], R[1]), (R[2], R[3]), (R[0], R[3])], [(0, 1, 2), (0, 2, 3)] if sg < 0 else [(0, 2, 1), (0, 3, 2)], [V(0, 0, sg)] * 4, 'civic')


def pointed(w, h, n=8, sharp=1.25):
    """Pointed arch from the left foot to the right foot, x from 0 to w."""
    r = w / 2; sp = h - r * sharp; L = [(0.0, 0.0)]
    for i in range(n + 1): t = i / n; a = math.pi / 2 * t; L.append((r - r * math.cos(a) ** .82 if i < n else r, sp + r * sharp * (math.sin(a) * .86 + .14 * t ** 3)))
    return L + [(w - x, y) for x, y in L[-2::-1]]


def arch_front(k, fr, x0, x1, y1, w, h, reg, tint=WHITE, seg=8, depth=0.0, inner=None, z=0.0, ring=None, ringw=.35, ringz=.12, two=False):
    """Wall x0..x1, 0..y1 with a real pointed opening in the middle; depth = thickness shown in the opening."""
    seg = max(3, seg // (1 if k.lod == 0 else 2)); c0 = (x0 + x1) / 2 - w / 2; A = [(c0 + x, y) for x, y in pointed(w, h, seg)]; r = k.R[reg]; inner = inner or reg; g = lambda a, b, c, d: r.uvm(0, 0, min(r.wm, c - a), min(r.hm, d - b))
    def q(a, b, c, d):
        n = max(1, math.ceil((d - b) / r.hm - .01)) if k.lod == 0 else 1
        for i in range(n): e, f = b + (d - b) * i / n, b + (d - b) * (i + 1) / n; k.m.quad(fr.at(a, e, z), fr.at(c, e, z), fr.at(c, f, z), fr.at(a, f, z), r, uv=g(a, e, c, f), tint=tint)
    q(x0, 0, c0, y1); q(c0 + w, 0, x1, y1)
    for (xa, ya), (xb, yb) in zip(A[:-1], A[1:]):
        if abs(xb - xa) > 1e-4: s = lambda x, y: r.uv(((x - c0) / r.wm) % 1.0 if w > r.wm else (x - c0) / r.wm, min(1, max(0, (y1 - y) / r.hm)) if y1 - y < r.hm else ((y1 - y) / max(y1 - A[0][1], .1)), 1, 1)[:2]; k.m.quad(fr.at(xa, ya, z), fr.at(xb, yb, z), fr.at(xb, y1, z), fr.at(xa, y1, z), r, uv=[r.uv((xa - c0) / w, (ya - (h - w * .7)) / max(.1, y1 - h + w * .7) if ya > h - w * .7 else 0, 1, 1)[:2], r.uv((xb - c0) / w, max(0, (yb - (h - w * .7)) / max(.1, y1 - h + w * .7)), 1, 1)[:2], r.uv((xb - c0) / w, 1, 1, 1)[:2], r.uv((xa - c0) / w, 1, 1, 1)[:2]], tint=tint)
        if depth:
            e = V(0, 0, 0); a, b = fr.at(xa, ya, z), fr.at(xb, yb, z); c, d = fr.at(xb, yb, z - depth), fr.at(xa, ya, z - depth); n_ = np.cross(b - a, d - a); mid = fr.at((x0 + x1) / 2, h * .4, z - depth / 2); n_ = n_ if n_ @ (mid - a) > 0 else -n_; n_ = n_ / max(np.linalg.norm(n_), 1e-9); R = k.R[inner]; ln = min(R.hm, math.hypot(xb - xa, yb - ya)); uv = R.uvm(0, 0, min(R.wm, depth), ln); top = min(1.0, .45 + .5 * (1 - (ya + yb) / 2 / h)); b0 = len(k.m.p)
            k.m.add([a, b, c, d], [(uv[2], uv[1]), (uv[2], uv[3]), (uv[0], uv[3]), (uv[0], uv[1])], [(0, 1, 2), (0, 2, 3)], [n_] * 4, R.atlas, tint, (top, top, top * .6, top * .6))
        if ring and k.lod == 0:
            cx, cy = c0 + w / 2, h - w / 2; o = lambda x, y: (x + (x - cx) / max(math.hypot(x - cx, max(0, y - cy)), 1e-6) * ringw, y + max(0, y - cy) / max(math.hypot(x - cx, max(0, y - cy)), 1e-6) * ringw * 1.1); (Xa, Ya), (Xb, Yb) = o(xa, ya), o(xb, yb); R = k.R[ring]; ln = min(R.wm, math.hypot(xb - xa, yb - ya)); zz = z + ringz
            k.m.quad(fr.at(xa, ya, zz), fr.at(xb, yb, zz), fr.at(Xb, Yb, zz), fr.at(Xa, Ya, zz), R, uv=R.uvm(0, 0, ln, min(R.hm, ringw)), nrm=fr.n); k.m.quad(fr.at(Xa, Ya, zz), fr.at(Xb, Yb, zz), fr.at(Xb, Yb, z), fr.at(Xa, Ya, z), R, uv=R.uvm(0, 0, ln, min(R.hm, ringz)), ao=.8)
    return A


def steps(k, x0, z0, x1, z1, n, h, run, reg='gran', sides='flr'):
    """Flight of steps growing outward from a rectangle."""
    for i in range(n): e = run * (n - 1 - i); k.box(front(1, 1, 0, 0, 0), .5 - x1 - (e if 'l' in sides else 0), h * i, z0 - .5 - (e if 'b' in sides else 0), .5 - x0 + (e if 'r' in sides else 0), h * (i + 1), z1 - .5 + (e if 'f' in sides else 0), reg, 'flrt' + ('b' if 'b' in sides else ''))


def navoi(lod, v=0):
    w, h, d = sz('navoi_theatre'); k = civ(lod); Z1 = d / 2; W, bd, H = 50.0, 60.0, 14.0; zc = Z1 - 12.0 - bd / 2
    for fr, L, s in around(W, bd, 0, 0, zc):
        n = round(L / 4.2)
        if s == 'f': continue
        for i in range(n):
            bw = L / n
            if s == 'b' and 3 <= i < n - 3: [cell(k, fr, i * bw, y, bw, 4.5, 'th_b') for y in (0, 4.5)]; cell(k, fr, i * bw, 9.0, bw, 3.2, 'th_b')
            else: cell(k, fr, i * bw, 0, bw, 9.0, 'th_a'); cell(k, fr, i * bw, 9.0, bw, 3.2, 'th_b')
            cell(k, fr, i * bw, 12.2, bw, 1.8, 'th_c')
        ledge(k, fr, L, 13.25, .30, .45, 'th_l'); ledge(k, fr, L, 8.7, .3, .22, 'th_l') if not lod else None
    roof_(k, W, bd, H, .3, zc)
    # front block with three great arches, behind them the carved porch
    fw, fd, fh = 54.0, 12.0, 18.6; F = Frame((fw / 2, 0, Z1 - 1.2), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); D_ = 1.6
    pan = [(0, 9.0, 4.4, 9.4), (9.0, 20.5, 7.2, 12.6), (20.5, 33.5, 8.8, 14.6), (33.5, 45.0, 7.2, 12.6), (45.0, 54.0, 4.4, 9.4)]
    for a, b, aw, ah in pan: arch_front(k, F, a, b, fh - 1.8, aw, ah, 'th_w', seg=8, depth=D_, inner='th_f', ring='th_l', ringw=.5, ringz=.18)
    for i in range(12): cell(k, F, i * fw / 12, fh - 1.8, fw / 12, 1.8, 'th_c')
    ledge(k, F, fw, fh - .8, .34, .55, 'th_l', ends=False)
    for x in (0, 9.0, 20.5, 33.5, 45.0, 54.0): a = min(max(x, .7), fw - .7); k.box(F, a - .7, 0, 0, a + .7, fh - 1.8, .42, 'th_w', 'flr'); k.box(F, a - .85, 0, 0, a + .85, 1.0, .58, 'marbc', 'flrt'); k.box(F, a - .8, fh - 2.6, 0, a + .8, fh - 1.9, .56, 'th_l', 'flrtd') if not lod else None
    # porch: back wall with doors, side walls, ceiling
    zb = Z1 - 1.2 - 8.5; B = Frame((fw / 2, 0, zb), (-1, 0, 0), (0, 1, 0), (0, 0, 1))
    for i in range(13): x = i * fw / 13; m = 'th_d' if i in (3, 6, 9) else 'th_f'; cell(k, B, x, .9, fw / 13, 6.0, 'th_d', ao=.62) if m == 'th_d' else k.plate((B.at(x, .9), B.at(x + fw / 13, .9), B.at(x + fw / 13, 6.9), B.at(x, 6.9)), 'th_w', None, WHITE, .60); k.plate((B.at(x, 6.9), B.at(x + fw / 13, 6.9), B.at(x + fw / 13, fh - 2), B.at(x, fh - 2)), 'th_f', None, WHITE, (.55, .55, .32, .32))
    k.plate((V(fw / 2, fh - 2, zb), V(-fw / 2, fh - 2, zb), V(-fw / 2, fh - 2, Z1 - 1.2), V(fw / 2, fh - 2, Z1 - 1.2)), 'th_l', None, WHITE, .3)
    for s in (1, -1):
        f = Frame((s * fw / 2, 0, (Z1 - 1.2) if s < 0 else Z1 - 1.2 - fd), (0, 0, s), (0, 1, 0), (s, 0, 0)); [cell(k, f, i * 4.0, 0, 4.0, 9.0, 'th_a') for i in range(3)]; [cell(k, f, i * 4.0, 9.0, 4.0, fh - 10.8, 'th_b') for i in range(3)]; [cell(k, f, i * 4.0, fh - 1.8, 4.0, 1.8, 'th_c') for i in range(3)]
        g = Frame((s * (fw / 2 - .1), .9, zb if s < 0 else Z1 - 1.2), (0, 0, -s), (0, 1, 0), (-s, 0, 0)); g = Frame((s * (fw / 2 - .1), .9, Z1 - 1.2 if s > 0 else zb), (0, 0, -s), (0, 1, 0), (-s, 0, 0)); k.plate((g.at(0, 0), g.at(8.5, 0), g.at(8.5, fh - 3), g.at(0, fh - 3)), 'th_w', None, WHITE, .5)
        for tz in (Z1 - 2.4,): x = s * (fw / 2 - .4); lathe(k, (x, fh - .1, tz), [(1.5, 0), (1.5, .5), (1.15, .7), (1.1, 2.6), (1.35, 2.75), (1.35, 3.0)], 8, 'th_l', smooth=False); dome(k, (x, fh + 2.9, tz), 1.25, 1.9, 8 if not lod else 6, 5 if not lod else 3, 'dome_t', 1.2, u=1); 
    f = Frame((-fw / 2, 0, Z1 - 1.2 - fd), (1, 0, 0), (0, 1, 0), (0, 0, -1)); k.plate((f.at(0, H - 1), f.at(fw, H - 1), f.at(fw, fh), f.at(0, fh)), 'th_w'); k.plate((V(fw / 2, fh - .02, Z1 - 1.2), V(-fw / 2, fh - .02, Z1 - 1.2), V(-fw / 2, fh - .02, Z1 - 1.2 - fd), V(fw / 2, fh - .02, Z1 - 1.2 - fd)), 'roof')
    steps(k, -fw / 2, zb, fw / 2, Z1 - 1.2 + 1.0, 6 if not lod else 2, .15 if not lod else .45, .42 if not lod else 1.2, 'gran', 'f')
    # stage tower
    for fr, L, s in around(26.0, 20.0, 0, H, zc - 12):
        n = round(L / 4.2); [cell(k, fr, i * L / n, 0, L / n, 6.8, 'th_a') for i in range(n)]; [cell(k, fr, i * L / n, 6.8, L / n, 1.8, 'th_c') for i in range(n)]
    roof_(k, 26.0, 20.0, H + 8.6, .3, zc - 12)
    for fr, L, s in around(W - 8, 8.0, 0, 0, zc - bd / 2 - 4):                             # low service wing at the back
        if s == 'f': continue
        n = round(L / 4.2); [cell(k, fr, i * L / n, 0, L / n, 5.0, 'th_b') for i in range(n)]
    k.floor(W - 8, 8.0, 5.0, 'roof', z=zc - bd / 2 - 4); return k.m


def roof_(k, w, d, y, e=.3, z=0.0, x=0.0, reg='roof', cap='th_l'):
    if not k.lod:
        for fr, L, _ in around(w, d, x, y, z): k.plate((fr.at(0, 0, 0), fr.at(L, 0, 0), fr.at(L - e, 0, -e), fr.at(e, 0, -e)), cap); k.plate((fr.at(L - e, -1.0, -e), fr.at(e, -1.0, -e), fr.at(e, 0, -e), fr.at(L - e, 0, -e)), cap, None, WHITE, .7)
        k.floor(w - .04, d - .04, y - .7, reg, x=x, z=z)
    else: k.floor(w, d, y - .02, reg, x=x, z=z)


def station(lod, v=0):
    w, h, d = sz('station'); k = civ(lod); W, D = 110.0, 24.0; zc = -1.0; H = 12.0
    for fr, L, s in around(W, D, 0, 0, zc):
        n = round(L / 4.0); bw = L / n
        for i in range(n):
            if s in 'fb' and 11 <= i <= 15: continue
            cell(k, fr, i * bw, 0, bw, 8.0, 'st_w', deep=(.75, .9, 3.25, 6.3, .4) if False else None); cell(k, fr, i * bw, 8.0, bw, 4.0, 'st_t')
        for a, b in (((0, 11 * bw), (16 * bw, L)) if s in 'fb' else ((0, L),)): sub = fr.moved(a); ledge(k, sub, b - a, 11.7, .4, .55, 'marb'); ledge(k, sub, b - a, 7.6, .4, .32, 'marb')
    roof_(k, W, D, H + .1, .3, zc, cap='marb')
    # middle block with the arch portal
    bw, bd, bh = 26.0, 30.0, 19.5; z2 = 0.0
    for fr, L, s in around(bw, bd, 0, 0, z2):
        if s in 'fb':
            cell(k, fr, 7.0, 0, 12.0, 14.0, 'st_g'); [cell(k, fr, a, y, 3.5, 7.0, 'st_w') for a in (0, 3.5, 19.0, 22.5) for y in (0, 7.0)]
            for i in range(4): k.plate((fr.at(i * 6.5, 14.0), fr.at(i * 6.5 + 6.5, 14.0), fr.at(i * 6.5 + 6.5, 18.0), fr.at(i * 6.5, 18.0)), 'marb')
            cell(k, fr, 8.5, 14.7, 9.0, 1.55, 's_station', z=.25); k.box(fr, 8.4, 14.6, 0, 17.6, 16.35, .24, 'gran', 'lrtd')
            if s == 'f': lathe(k, fr.at(13.0, 17.15, .15), [(0, 0)], 3, 'marb') if False else None
        else:
            n = round(L / 6); [k.plate((fr.at(i * L / n, y), fr.at((i + 1) * L / n, y), fr.at((i + 1) * L / n, y + 6), fr.at(i * L / n, y + 6)), 'marb') for i in range(n) for y in (0, 6, 12)]
        for i in range(4): cell(k, fr, i * L / 4, 18.0, L / 4, 1.5, 'mq_b')
        ledge(k, fr, L, 17.7, .35, .4, 'marb'); ledge(k, fr, L, 19.3, .3, .55, 'marb')
    roof_(k, bw, bd, bh + .1, .3, z2, cap='marb'); lathe(k, (0, bh, 0), [(6.4, 0), (6.4, 1.6), (6.6, 1.7)], 20 if not lod else 10, 'marb', urep=4); top = dome(k, (0, bh + 1.7, 0), 6.4, 3.2, 24 if not lod else 12, 6 if not lod else 3, 'dome_t', 1.0, u=4)
    F = front(bw, bd, 0, 0, z2); k.box(F, 3.0, 4.6, 0, 23.0, 5.1, 1.0, 'marb', 'flrtd'); steps(k, -14, bd / 2 - 1, 14, bd / 2 + .2, 3, .12, .35, 'gran', 'f') if not lod else None; return k.m


def majlis(lod, v=0):
    w, h, d = sz('oliy_majlis'); k = civ(lod); S, T = 62.0, 58.0; y0 = 2.4; n = 6 if not lod else 2; steps(k, -34, -31, 34, 31, n, y0 / n, .75 if not lod else 2.2, 'gran', 'flrb'); H = 12.0
    for fr, L, s in around(52.0, 48.0, 0, y0): n_ = round(L / 4.0); [cell(k, fr, i * L / n_, 0, L / n_, H, 'om_g', ao=.72) for i in range(n_)]
    # columns all around
    for fr, L, s in around(S, T, 0, y0):
        n_ = 9
        for i in range(n_ if s in 'fb' else n_ - 1):
            j = i if s in 'fb' else i + 1
            if s in 'lr' and j == n_ - 1: continue
            p = fr.at(1.2 + (L - 2.4) * j / (n_ - 1), 0, -1.2); lathe(k, p, [(1.0, 0), (.95, .45), (.72, .8), (.62, 10.6), (1.12, 12.0)] if not lod else [(.8, 0), (.65, 10.8), (1.1, 12.0)], 10 if not lod else 5, 'colm', urep=1)
    # wide flat roof
    RW, RD = 72.0, 68.0
    for fr, L, s in around(RW, RD, 0, y0 + H): m_ = round(L / 4.0); [cell(k, fr, i * L / m_, 0, L / m_, 3.2, 'om_f') for i in range(m_)]; ledge(k, fr, L, 2.9, .4, .5, 'marb')
    k.under(-RW / 2, -RD / 2, RW / 2, RD / 2, y0 + H, 'marb', 12 if not lod else 1, 11 if not lod else 1, WHITE, .55); roof_(k, RW, RD, y0 + H + 3.3, .4, cap='marb', reg='conc')
    y = y0 + H + 2.6; lathe(k, (0, y, 0), [(16.4, 0), (16.4, 2.4), (15.6, 2.8)], 32 if not lod else 16, 'marb', urep=8); top = dome(k, (0, y + 2.8, 0), 15.2, 10.2, 64 if not lod else 24, 8 if not lod else 5, 'dome_b', 1.0, u=8, rib=32 if not lod else 0, depth=.035); lathe(k, (0, top - .1, 0), [(1.5, 0), (1.3, .5), (.5, .8)], 10 if not lod else 6, 'goldp')
    k.m.tube([V(0, top, 0), V(0, 36.9, 0)], .10, 5 if not lod else 3, k.R['silver']); flag(k, V(0, 36.8, 0)); k.m.p = [(x * 1.13, y_, z * 1.13) for x, y_, z in k.m.p]; return k.m          # a little wider than drawn


def flag(k, p):
    """Plain sky blue, white and green flag bands."""
    n = 5 if not k.lod else 2
    for j, c in enumerate((paint(60, 150, 80), paint(240, 240, 238), paint(40, 150, 200))):
        for i in range(n):
            x = lambda q: -.15 - 3.2 * q / n; z = lambda q: .22 * math.sin(q * 1.9) * (q / n + .3); a = [V(p[0] + x(i), p[1] - 1.6 + j * .53, p[2] + z(i)), V(p[0] + x(i + 1), p[1] - 1.6 + j * .53, p[2] + z(i + 1)), V(p[0] + x(i + 1), p[1] - 1.07 + j * .53, p[2] + z(i + 1)), V(p[0] + x(i), p[1] - 1.07 + j * .53, p[2] + z(i))]; k.m.quad(*a, k.R['plain'], uv=k.R['plain'].uv(), tint=c); k.m.quad(a[1], a[0], a[3], a[2], k.R['plain'], uv=k.R['plain'].uv(), tint=c)


def minaret(k, x, z, H):
    s = 16 if not k.lod else 7; lathe(k, (x, 0, z), [(2.5, 0), (2.5, 2.2), (2.1, 2.6), (1.95, 13.0)], s, 'marb', urep=4); lathe(k, (x, 13.0, z), [(1.98, 0), (1.95, 1.5)], s, 'mq_b', urep=2); lathe(k, (x, 14.5, z), [(1.92, 0), (1.72, 13.5)], s, 'marb', urep=4); lathe(k, (x, 28.0, z), [(1.76, 0), (1.72, 1.5)], s, 'mq_b', urep=2)
    lathe(k, (x, 29.5, z), [(1.7, 0), (1.9, .5), (2.9, 1.5), (2.95, 1.7), (2.95, 2.7), (2.75, 2.7), (2.75, 1.75)] if not k.lod else [(1.7, 0), (2.9, 1.5), (2.9, 2.6)], s, 'marb', urep=4); lathe(k, (x, 31.2, z), [(1.35, 0), (1.30, 5.0)], s, 'mq_w', urep=4); lathe(k, (x, 36.2, z), [(1.4, 0), (1.75, .5), (1.75, .9), (1.45, 1.0)], s, 'marb', urep=4); t = dome(k, (x, 37.2, z), 1.5, 3.6, 16 if not k.lod else 8, 6 if not k.lod else 3, 'dome_t', 1.25, u=1); finial(k, (x, t - .15, z), .9)


def minor(lod, v=0):
    w, h, d = sz('minor_mosque'); k = civ(lod); W, D, H = 50.0, 42.0, 9.0; zc = -5.0; y0 = .9; steps(k, -W / 2 - 3, zc - D / 2 - 1, W / 2 + 3, zc + D / 2 + 7.0, 5 if not lod else 2, .18 if not lod else .45, .4 if not lod else 1.0, 'gran', 'flr')
    for fr, L, s in around(W, D, 0, y0, zc):
        n = 11 if s in 'fb' else 9
        for i in range(n):
            if s == 'f' and 4 <= i <= 6: continue
            cell(k, fr, i * L / n, 0, L / n, 7.0, 'mq_a'); k.plate((fr.at(i * L / n, 7.0), fr.at((i + 1) * L / n, 7.0), fr.at((i + 1) * L / n, H - 1.0), fr.at(i * L / n, H - 1.0)), 'marb', (0, 0, 3, 1))
        m_ = round(L / 6); [cell(k, fr, i * L / m_, H - 1.0, L / m_, 1.0, 'mq_b') for i in range(m_)]; ledge(k, fr, L, H - .1, .35, .5, 'marb')
    roof_(k, W, D, y0 + H + .3, .3, zc, cap='marb', reg='conc')
    # great portal
    pw, pd, ph = 17.0, 7.5, 17.6; zf = zc + D / 2 + 4.0; F = Frame((pw / 2, y0, zf), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); aw, ah = 9.6, 13.4; e = 1.7; arch_front(k, F, e, pw - e, ph - e, aw, ah, 'mq_v', seg=10, depth=4.6, inner='mq_v', ring='goldp', ringw=.26, ringz=.10)
    for a, b, c_, d_, reg in ((0, 0, e, ph, 'x'), (pw - e, 0, pw, ph, 'x')):                                         # upright bands
        for i in range(3): r = k.R['mq_b']; u = r.uv(); y1, y2 = ph * i / 3, ph * (i + 1) / 3; k.m.quad(F.at(a, y1, .12), F.at(c_, y1, .12), F.at(c_, y2, .12), F.at(a, y2, .12), r, uv=[(u[0], u[3]), (u[0], u[1]), (u[2], u[1]), (u[2], u[3])])
        k.box(F, a, 0, 0, c_, ph, .12, 'marb', 'lr')
    for i in range(3): cell(k, F, e + i * (pw - 2 * e) / 3, ph - e, (pw - 2 * e) / 3, e, 'mq_b', z=.12)
    k.box(F, -.25, ph, -pd, pw + .25, ph + .7, .4, 'marb', 'flrtdb'); [k.box(F, .3 + i * 1.65, ph + .7, -.3, 1.4 + i * 1.65, ph + 1.4, .2, 'marb', 'flrtb') for i in range(10)] if not lod else None
    B = Frame((pw / 2, y0, zf - 4.6), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); cell(k, B, pw / 2 - 3.4, 0, 6.8, 8.4, 'mq_a', ao=.6); k.plate((B.at(3.0, 8.4), B.at(pw - 3.0, 8.4), B.at(pw - 3.0, ah + .4), B.at(3.0, ah + .4)), 'mq_v', None, WHITE, (.5, .5, .3, .3)); [k.plate((B.at(a, 0), B.at(b, 0), B.at(b, 8.4), B.at(a, 8.4)), 'marb', None, WHITE, .5) for a, b in ((3.0, pw / 2 - 3.4), (pw / 2 + 3.4, pw - 3.0))]
    for s in (1, -1):
        f = Frame((s * pw / 2, y0, zf if s < 0 else zf - pd), (0, 0, s), (0, 1, 0), (s, 0, 0)); [k.plate((f.at(0, y), f.at(pd, y), f.at(pd, y + ph / 5), f.at(0, y + ph / 5)), 'marb') for y in np.arange(5) * ph / 5]
    f = Frame((-pw / 2, y0, zf - pd), (1, 0, 0), (0, 1, 0), (0, 0, -1)); k.plate((f.at(0, H - .5), f.at(pw, H - .5), f.at(pw, ph), f.at(0, ph)), 'marb')
    # dome on a drum
    s = 32 if not lod else 14; y = y0 + H + .3; z = zc - 3.0; R_ = 11.2
    for fr, L, sd in around(27.0, 27.0, 0, y - .5, z): [k.plate((fr.at(i * 9, 0), fr.at(i * 9 + 9, 0), fr.at(i * 9 + 9, 3.0), fr.at(i * 9, 3.0)), 'marb') for i in range(3)]; ledge(k, fr, L, 2.7, .3, .35, 'marb')
    k.floor(27.0, 27.0, y + 2.5, 'conc', z=z); y += 2.5; lathe(k, (0, y, z), [(R_, 0), (R_, 5.0)], s, 'mq_w', urep=16 if not lod else 7); lathe(k, (0, y + 5.0, z), [(R_ + .05, 0), (R_ + .45, .35), (R_ + .45, 1.55), (R_ + .1, 1.7)], s, 'mq_b', urep=8)
    t = dome(k, (0, y + 6.6, z), R_ + .1, 13.4, 64 if not lod else 20, 11 if not lod else 6, 'dome_t', 1.18, u=8, rib=32 if not lod else 0, depth=.03); finial(k, (0, t - .3, z), 1.7)
    for x in (-1, 1): minaret(k, x * 28.6, zc + D / 2 + 3.0, 44)
    for x in (-1, 1):
        for zz in (zc + D / 2 - 5.5,): lathe(k, (x * 18.5, y0 + H, zz), [(3.2, 0), (3.2, 1.8)], 12 if not lod else 8, 'mq_c', urep=3); q = dome(k, (x * 18.5, y0 + H + 1.8, zz), 3.2, 4.0, 24 if not lod else 10, 6 if not lod else 3, 'dome_t', 1.18, u=2); finial(k, (x * 18.5, q - .15, zz), .8)
    return k.m


def chorsu(lod, v=0):
    k = civ(lod); R_ = 37.0; n = 32; nn = 1; WH = 6.8; y0 = .45; lathe(k, (0, 0, 0), [(38.9, 0), (38.9, .22), (38.2, .22), (38.2, .45)] if not lod else [(38.9, 0), (38.5, .45)], 64 if not lod else 24, 'gran', urep=48 if not lod else 24); k.m.disc((0, .45, 0), 38.2, 32 if not lod else 16, k.R['gran'], mat='civic')
    A = lambda j: 2 * math.pi * j / n; P = lambda r, y, a: V(math.sin(a) * r, y, math.cos(a) * r); Ri = 34.0
    for j in range(n):                                       # ring of arches
        a, b = P(Ri, y0, A(j + 1)), P(Ri, y0, A(j)); L = np.linalg.norm(b - a); r = (b - a) / L; fr = Frame(a, r, (0, 1, 0), np.cross(r, V(0, 1, 0))); fr = Frame(a, r, (0, 1, 0), P(1, 0, A(j + .5))); cell(k, fr, 0, 0, L, WH, 'ch_a')
        if not lod: k.box(fr, -.35, 0, 0, .35, WH, .75, 'marbc', 'flr')
    # dome: folded strips, every strip a shallow ridge, zigzag eave
    prof = [(R_, 0), (36.0, 1.6), (33.0, 6.2), (28.6, 11.0), (23.0, 15.2), (16.5, 18.4), (10.0, 20.3), (6.2, 21.0)] if not lod else [(R_, 0), (33.0, 6.2), (23.0, 15.2), (6.2, 21.0)]; reg = k.R['ch_d']; yb = y0 + WH; Ln = [0.0]
    for (r0, h0), (r1, h1) in zip(prof[:-1], prof[1:]): Ln.append(Ln[-1] + math.hypot(r1 - r0, h1 - h0))
    for j in range(n):
        for i in range(len(prof) - 1):
            (r0, h0), (r1, h1) = prof[i], prof[i + 1]; v0, v1 = Ln[i] / Ln[-1], Ln[i + 1] / Ln[-1]; f0, f1 = 1.05 * (1 - v0) + .18, 1.05 * (1 - v1) + .18                   # ridge height
            for side in (0, 1):
                a0, a1 = A(j + side * .5), A(j + .5 + side * .5); e0, e1 = (0, 1) if side == 0 else (1, 0); q = [P(r0 + f0 * e1 * .4, yb + h0 + f0 * e1 + (-1.1 if i == 0 and e1 == 0 else 0), a1), P(r0 + f0 * e0 * .4, yb + h0 + f0 * e0 + (-1.1 if i == 0 and e0 == 0 else 0), a0), P(r1 + f1 * e0 * .4, yb + h1 + f1 * e0, a0), P(r1 + f1 * e1 * .4, yb + h1 + f1 * e1, a1)]; uL, uR = (.5, 1.0) if side == 0 else (0.0, .5); u = reg.uv(uL, v0, uR, v1); k.m.quad(*q, reg, uv=u)
        a0, am, a1 = A(j), A(j + .5), A(j + 1)               # underside of the zigzag eave
        for x0, x1, q0, q1 in ((a0, am, P(R_, yb - 1.1, a0), P(R_ + .49, yb + 1.23, am)), (am, a1, P(R_ + .49, yb + 1.23, am), P(R_, yb - 1.1, a1))):
            Q = [P(Ri, yb, x1), P(Ri, yb, x0), q0, q1]; n_ = np.cross(Q[3] - Q[0], Q[2] - Q[0]); out = P(1, 0, am) - V(0, 1.5, 0); Q = Q if n_ @ out > 0 else [Q[1], Q[0], Q[3], Q[2]]; k.m.quad(*Q, k.R['plain'], uv=k.R['plain'].uv(), ao=(.5, .5, .8, .8))
    y = yb + 21.0; s = 16 if not lod else 8; lathe(k, (0, y - .4, 0), [(5.6, 0), (5.4, 1.4)], s, 'mq_c', urep=4); y1 = dome(k, (0, y + 1.0, 0), 5.5, 2.4, s, 4 if not lod else 2, 'dome_t', 1.0, u=2); k.m.disc((0, y - .4 + 0, 0), 7.4, s, k.R['conc'], mat='civic') if False else None; return k.m


def circus(lod, v=0):
    k = civ(lod); R_ = 34.5; n = 44 if not lod else 22; H = 9.0; y0 = .6; A = lambda j: 2 * math.pi * j / n; P = lambda r, y, a: V(math.sin(a) * r, y, math.cos(a) * r); lathe(k, (0, 0, 0), [(36.9, 0), (36.9, .3), (36.2, .3), (36.2, .6)] if not lod else [(36.9, 0), (36.4, .6)], n, 'gran', urep=n); k.m.disc((0, .6, 0), 36.2, n, k.R['gran'], mat='civic')
    for j in range(n):
        a, b = P(R_, y0, A(j + 1)), P(R_, y0, A(j)); L = np.linalg.norm(b - a); fr = Frame(a, (b - a) / L, (0, 1, 0), P(1, 0, A(j + .5))); m = 1 if not lod else 2; [cell(k, fr, i * L / m, 0, L / m, H, 'ci_w') for i in range(m)]
        if not lod: k.box(fr, -.22, 0, 0, .22, H + .8, .9, 'marbc', 'flr')
        k.m.quad(P(R_ + 1.5, y0 + H, A(j)), P(R_ + 1.5, y0 + H, A(j + 1)), P(R_, y0 + H, A(j + 1)), P(R_, y0 + H, A(j)), k.R['plain'], ao=.45)
    lathe(k, (0, y0 + H, 0), [(R_ + 1.5, 0), (R_ + 1.9, 1.7)], n, 'plain', urep=n // 2, tint=paint(238, 236, 228)); lathe(k, (0, y0 + H + 1.7, 0), [(R_ + 1.9, 0), (R_ + .2, .15)], n, 'marbc', urep=n // 2)
    # roof: shallow cone that rises to a crown ring, ribs stand out
    pr = [(R_ + .2, 0), (28.5, 3.4), (21.5, 7.6), (14.5, 11.6), (8.6, 14.2)] if not lod else [(R_ + .2, 0), (21.5, 7.6), (8.6, 14.2)]; reg = k.R['ci_r']; yb = y0 + H + 1.85; Ln = [0.0]
    for (a, b), (c, d_) in zip(pr[:-1], pr[1:]): Ln.append(Ln[-1] + math.hypot(a - c, b - d_))
    for j in range(n):
        for i in range(len(pr) - 1): (r0, h0), (r1, h1) = pr[i], pr[i + 1]; k.m.quad(P(r0, yb + h0, A(j + 1)), P(r0, yb + h0, A(j)), P(r1, yb + h1, A(j)), P(r1, yb + h1, A(j + 1)), reg, uv=reg.uv(0, Ln[i] / Ln[-1], 1, Ln[i + 1] / Ln[-1]))
        if not lod and j % 2 == 0:
            a = A(j); t = P(1, 0, a + math.pi / 2) * .20
            for i in range(len(pr) - 1): (r0, h0), (r1, h1) = pr[i], pr[i + 1]; q0, q1 = P(r0, yb + h0, a), P(r1, yb + h1, a); up = V(0, .42, 0); k.m.quad(q0 + t + up, q0 - t + up, q1 - t + up, q1 + t + up, k.R['plain'], tint=paint(240, 240, 236)); [k.m.quad(q0 + t * s1, q0 + t * s1 + up, q1 + t * s1 + up, q1 + t * s1, k.R['plain'], nrm=t * s1 / .2, tint=paint(240, 240, 236), ao=.8) for s1 in (1, -1)]
    y = yb + 14.2; lathe(k, (0, y - .2, 0), [(8.8, 0), (8.8, 1.6), (8.2, 1.8)], n // 2, 'mq_c', urep=6); dome(k, (0, y + 1.5, 0), 8.3, 1.9, n // 2, 3, 'dome_b', 1.0, u=3)
    F = front(20, 1, 0, 0, R_ - .8); k.box(F, 0, 4.8, 0, 20, 6.6, 3.0, 'plain', 'flrtd', paint(36, 96, 150)); cell(k, F, 7.0, 5.2, 6.0, 1.03, 's_circus', z=3.02); [k.box(F, x, y0, 2.3, x + .5, 4.8, 2.8, 'marbc', 'flrb') for x in (.6, 6.0, 13.5, 18.9)]; k.m.orient(); return k.m


def stork(k, c, yaw, s=1.0, lift=0.0):
    """Flying stork: body, neck, legs, two bent wings with feather steps."""
    M = T(c[0], c[1], c[2], yaw, s); m = Mesh(); m.mat = 'civic'; R = k.R['silver']; full = k.lod == 0
    m.tube([V(0, 0, -.9), V(0, .05, -.5), V(0, .08, 0), V(0, .10, .5), V(0, .22, .85), V(0, .34, 1.35), V(0, .30, 1.95)], [.03, .14, .20, .15, .06, .05, .015], 6 if full else 4, R)
    for x in (-.05, .05): m.tube([V(x, .02, -.6), V(x, -.02, -1.75)], .018, 3, R)
    for sd in (1, -1):
        pts = [(0.12, .10, .35, -.40), (.70, .42, .42, -.42), (1.40, .55 + lift, .30, -.38), (2.05, .40 + lift, .02, -.34), (2.45, .22 + lift, -.18, -.42)]
        for (x0, y0, f0, b0), (x1, y1, f1, b1) in zip(pts[:-1], pts[1:]):
            q = [V(sd * x0, y0, b0), V(sd * x1, y1, b1), V(sd * x1, y1 + .02, f1), V(sd * x0, y0 + .02, f0)]; m.quad(*q, R); m.quad(q[1], q[0], q[3], q[2], R, ao=.7)
    m.orient() if False else None; k.m.merge(m, M)


def ezgulik(lod, v=0):
    w, h, d = sz('ezgulik_arch'); k = civ(lod); W = 60.0; y0 = .45; steps(k, -W / 2 - .6, -2.6, W / 2 + .6, 2.6, 3 if not lod else 1, .15 if not lod else .45, .45, 'gran', 'flrb'); X = [-28.6, -25.0, -18.4, -14.8, -8.2, -4.6, 4.6, 8.2, 14.8, 18.4, 25.0, 28.6]; HC = 9.6
    for x in X:
        for z in (-1.35, 1.35): lathe(k, (x, y0, z), [(.80, 0), (.78, .34), (.60, .62), (.50, HC - 1.1), (.86, HC - .15), (.86, HC)] if not lod else [(.72, 0), (.55, .6), (.50, HC - 1.1), (.84, HC)], 11 if not lod else 5, 'colm')
    f0 = Frame((W / 2, y0 + HC, 2.3), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); b0 = Frame((-W / 2, y0 + HC, -2.3), (1, 0, 0), (0, 1, 0), (0, 0, -1))
    for fr, L in ((f0, W), (b0, W), (Frame((W / 2, y0 + HC, -2.3), (0, 0, 1), (0, 1, 0), (1, 0, 0)), 4.6), (Frame((-W / 2, y0 + HC, 2.3), (0, 0, -1), (0, 1, 0), (-1, 0, 0)), 4.6)):
        n = max(1, round(L / 6)); [k.plate((fr.at(i * L / n, 0), fr.at((i + 1) * L / n, 0), fr.at((i + 1) * L / n, .5), fr.at(i * L / n, .5)), 'marb', (0, 0, 3, .5)) for i in range(n)]; [cell(k, fr, i * L / n, .5, L / n, 1.5, 'mq_c') for i in range(n)]; ledge(k, fr, L, 2.0, .45, .45, 'marb'); ledge(k, fr, L, .35, .15, .10, 'marb') if not lod else None
    k.under(-W / 2, -2.3, W / 2, 2.3, y0 + HC, 'marb', 12 if not lod else 1, 1, WHITE, .55); k.floor(W, 4.6, y0 + HC + 2.45, 'marb', cell=4.6)
    # middle gable with lattice, storks on top
    y = y0 + HC + 2.45; G = Frame((5.6, y, 1.2), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); k.box(G, 0, 0, -2.4, 11.2, 1.1, 0, 'marb', 'flrtb'); [cell(k, g, 1.1 + i * 3.0, .1, 3.0, .9, 'mq_c', z=.02) for g in (G, Frame((-5.6, y, -1.2), (1, 0, 0), (0, 1, 0), (0, 0, -1))) for i in range(3)]; lathe(k, (0, y + 1.1, 0), [(.9, 0), (.5, .3), (.25, 1.0), (.55, 1.4), (.9, 2.0), (.75, 2.7), (0, 2.95)], 14 if not lod else 7, 'goldp')
    for x, yy, z, yaw, s, l in ((0, 4.25 if False else 3.6, .2, 90, .72, .10), (-3.3, 2.1, .35, 70, .80, -.05), (3.3, 2.1, -.35, -70, .80, .08)): stork(k, (x, y + yy, z), yaw, s, l); (k.m.tube([V(x, y + 1.0, z), V(x, y + yy, z)], .035, 4, k.R['silver']) if x else None)
    return k.m


def temur(lod, v=0):
    k = civ(lod); S = 15.0
    n = 4 if not lod else 1; [k.box(front(S - i * 1.1, S - i * 1.1, 0, i * .18, 0), 0, 0, -(S - i * 1.1), S - i * 1.1, .18, 0, 'gran', 'flrtb') for i in range(n)] if not lod else k.box(front(S - 1.6, S - 1.6), 0, 0, -(S - 1.6), S - 1.6, .72, 0, 'gran', 'flrtb')
    y = .72; W, D = 3.5, 6.6
    for a, b, h0, h1 in ((W + 1.6, D + 1.6, 0, .55), (W + .9, D + .9, .55, 1.0), (W, D, 1.0, 5.6), (W + .5, D + .5, 5.6, 5.95), (W + .2, D + .2, 5.95, 6.25)): k.box(front(a, b, 0, y + h0, 0), 0, 0, -b, a, h1 - h0, 0, 'redg', 'flrtb' + ('d' if h0 == 5.6 else ''))
    if not lod:
        F = front(W, D, 0, y, 0); k.box(F, .55, 2.6, 0, W - .55, 4.4, .05, 'goldp', 'flrtd', paint(150, 128, 96)); [k.box(F, W / 2 - q_, 3.98 - i * .34, .05, W / 2 + q_, 4.06 - i * .34, .07, 'redg', 'flrtd', paint(120, 96, 70)) for i, q_ in enumerate((.55, .95, .80, .40))]
        for fr in (left(W, D, 0, y, 0), right(W, D, 0, y, 0)): cell(k, fr, .8, 2.2, D - 1.6, 2.4, 'mq_v', paint(190, 150, 110), z=.04)
    st = STATUE[0 if not lod else 1]; m = Mesh(); R = k.R['bronze']; P, N, F_ = st; q = R.uv(); lo, hi = P.min(0), P.max(0); uv = np.stack([q[0] + (q[2] - q[0]) * ((P[:, 2] * .45 + P[:, 0] * .3) % 1), q[1] + (q[3] - q[1]) * ((P[:, 1] * .45) % 1)], 1); y2 = y + 6.25; ao = np.clip(.55 + .5 * (N[:, 1] * .5 + .5), 0, 1); m.p = [tuple(p + V(0, y2, 0)) for p in P]; m.n = [tuple(v_) for v_ in N]; m.t = [tuple(t) for t in uv]; m.c = [(1, 1, 1, float(a)) for a in ao]; m.f = {'civic': F_.reshape(-1).tolist()}; k.m.merge(m); return k.m


def sign_(k, fr, x, y, w, h, reg, z):
    """Sign from the props atlas on a civic building."""
    r = PROPS[reg]; k.m.quad(fr.at(x, y, z), fr.at(x + w, y, z), fr.at(x + w, y + h, z), fr.at(x, y + h, z), r, uv=r.uv())


def metro(lod, v=0):
    w, h, d = sz('metro_entrance'); k = civ(lod); W, D = 6.6, 11.0; z0 = -.3; b = paint(40, 92, 160)
    # glazed pavilion, the stairs go down inside
    for fr, L, s in around(W, D, 0, 0, z0):
        if s == 'f': continue
        k.box(fr, 0, 0, -.25, L, 1.0, 0, 'gran', 'ftb'); n = round(L / 2.2)
        for i in range(n): x = i * L / n; k.box(fr, x, 1.0, -.12, x + .10, 3.05, 0, 'silver', 'flrb'); 
        k.box(fr, L - .10, 1.0, -.12, L, 3.05, 0, 'silver', 'flrb')
        k.box(fr, 0, 2.55, -.08, L, 2.62, -.02, 'silver', 'fbtd') if not lod else None
    k.box(front(W + .6, D + 1.0, 0, 3.05, z0 + .2), 0, 0, -D - 1.0, W + .6, .55, 0, 'plain', 'flrtdb', b); F = front(W + .6, D + 1.0, 0, 3.05, z0 + .2); sign_(k, F, 1.9, -.02, 3.4, .60, 's_metro', .03); sign_(k, Frame(F.at(W + .6, 0, -D / 2 + 1.2), (0, 0, -1), (0, 1, 0), (-1, 0, 0)), 0, -.02, 3.4, .60, 's_metro', .03); sign_(k, Frame(F.at(0, 0, -D / 2 - 2.2), (0, 0, 1), (0, 1, 0), (1, 0, 0)), 0, -.02, 3.4, .60, 's_metro', .03)
    # dark stairwell seen from the front: steps painted on a falling plane is not possible above ground, so the inside ends at a back wall
    k.plate((V(W / 2 - .25, .012, z0 + D / 2), V(-W / 2 + .25, .012, z0 + D / 2), V(-W / 2 + .25, .012, z0 - D / 2 + .25), V(W / 2 - .25, .012, z0 - D / 2 + .25)), 'gran', None, WHITE, (.75, .75, .3, .3))
    B = Frame((W / 2 - .3, 0, z0 - 1.0), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); k.plate((B.at(0, 0), B.at(W - .6, 0), B.at(W - .6, 3.05), B.at(0, 3.05)), 'marbc', None, WHITE, (.42, .42, .3, .3)); cell(k, B, 1.6, 0, 2.8, 2.5, 'th_d', paint(150, 160, 170), ao=.35, z=.02) if False else k.plate((B.at(.9, 0, .02), B.at(W - 1.5, 0, .02), B.at(W - 1.5, 2.45, .02), B.at(.9, 2.45, .02)), 'dark', None, WHITE, .7); k.plate((B.at(W - .6, 0, -.15), B.at(0, 0, -.15), B.at(0, 3.05, -.15), B.at(W - .6, 3.05, -.15)), 'marbc', None, WHITE, (.55, .55, .5, .5)); [k.plate((B.at(x_, 0, za_), B.at(x_, 0, zb_), B.at(x_, 3.05, zb_), B.at(x_, 3.05, za_)), 'marbc', (0, 0, .15, 3)) for x_, za_, zb_ in ((0, -.15, 0), (W - .6, 0, -.15))]
    for x in (-W / 2 + .1, W / 2 - .2): k.box(front(1, 1, 0, 0, 0), .5 - x - .1, 0, z0 + D / 2 - .5 - .1, .5 - x, 3.05, z0 + D / 2 - .5, 'silver', 'flrb')
    k.box(front(1, 1, 0, 0, 0), .5 - .05, 0, z0 + D / 2 - 5.0, .5 + .05, 1.0, z0 + D / 2 - .6, 'silver', 'flrt') if not lod else None
    k.box(front(.7, .7, -W / 2 + .6 - .9, 0, D / 2 + .1), 0, 0, -.12, .12, 3.5, 0, 'silver', 'flrb') if False else None; return k.m


def fountain(lod, v=0):
    k = civ(lod); s = 40 if not lod else 16; R_ = 9.0; lathe(k, (0, 0, 0), [(R_, 0), (R_, .16), (8.7, .20), (8.7, .55), (8.95, .60), (8.95, .72), (8.25, .72), (8.25, .30)] if not lod else [(R_, 0), (8.9, .72), (8.25, .72), (8.25, .3)], s, 'gran', urep=18 if not lod else 16, smooth=False)
    for i in range(s): a, b = 2 * math.pi * i / s, 2 * math.pi * (i + 1) / s; r = k.R['water']; f = lambda x, z: r.uv(.5 + x / 17.4, .5 + z / 17.4, 1, 1)[:2]; P = lambda a_: V(math.sin(a_) * 8.3, .48, math.cos(a_) * 8.3); p, q = P(a), P(b); k.m.add([V(0, .48, 0), p, q], [f(0, 0), f(p[0], p[2]), f(q[0], q[2])], [(0, 1, 2)], [(0, 1, 0)] * 3, 'civic')
    lathe(k, (0, .3, 0), [(1.5, 0), (1.5, .35), (.75, .7), (.6, 1.5), (1.4, 1.9), (2.7, 2.25), (2.85, 2.40), (2.6, 2.42), (.5, 2.2), (.42, 3.0), (.9, 3.2), (1.45, 3.45), (1.35, 3.5), (.2, 3.4), (.12, 3.8), (0, 3.85)] if not lod else [(1.5, 0), (.6, 1.5), (2.8, 2.3), (.5, 2.3), (.45, 3.1), (1.4, 3.45), (0, 3.8)], 20 if not lod else 9, 'marbc')
    k.m.disc((0, 2.68, 0), 2.6, 16 if not lod else 8, k.R['water'], mat='civic')
    # jets: soft cards from the leaf atlas
    G = GREEN['spray']; q = G.uv()
    def jet(x, z, h, w, lean=(0, 0), n=2):
        for i in range(n): a = math.pi * i / n + .4 + x; t = V(math.cos(a), 0, math.sin(a)) * w / 2; b = V(x, .45, z); c = V(x + lean[0], .45 + h, z + lean[1]); k.m.quad(b - t, b + t, c + t, c - t, G, uv=q, nrm=V(0, 1, 0), mat='green', tint=(.78, .82, .86))
    def arc(a, r0, r1, h, w):
        """Thin stream from the rim to the middle, two crossed strips."""
        d = V(math.sin(a), 0, math.cos(a)); t = V(d[2], 0, -d[0]); n = 6 if not lod else 3; C = [d * (r0 + (r1 - r0) * f) + V(0, .5 + h * 4 * f * (1 - f), 0) for f in (i / n for i in range(n + 1))]
        for i in range(n):
            f0, f1 = i / n, (i + 1) / n; w0 = w1 = w; u0, u1 = q[0], q[2]; v0, v1 = q[1] + (q[3] - q[1]) * (.10 + .84 * f0), q[1] + (q[3] - q[1]) * (.10 + .84 * f1); dn = (C[i + 1] - C[i]) / np.linalg.norm(C[i + 1] - C[i]); up = np.cross(t, dn)
            for e in ((t, up) if not lod else (up,)): k.m.quad(C[i] - e * w0 / 2, C[i] + e * w0 / 2, C[i + 1] + e * w1 / 2, C[i + 1] - e * w1 / 2, G, uv=[(u0, v0), (u1, v0), (u1, v1), (u0, v1)], nrm=V(0, 1, 0), mat='green', tint=(.74, .79, .83))
    jet(0, 0, 5.0, 2.2, n=2 if lod else 3)
    for i in range(16 if not lod else 8): arc(2 * math.pi * i / (16 if not lod else 8), 7.6, 2.9, 1.9, .62)
    return k.m


def tv_tower(lod, v=0):
    """Three leaning legs hold a lattice shaft; two deck groups, red and white mast. 230 m."""
    k = Kit(MOD, lod); k.m.mat = 'modern'; s = 12 if not lod else 6; L = k.R; st = 'steelw'; w = paint(232, 228, 218)
    def ring(y, r0, r1, h, reg, u, seg=None, **a): lathe(k, (0, y, 0), [(r0, 0), (r1, h)], seg or s, reg, urep=u, **a)
    ys = [0, 14, 28, 42, 56, 70, 84, 98, 112, 126, 138] if not lod else [0, 28, 56, 84, 112, 138]; rad = lambda y: 5.6 - 2.6 * min(1, y / 138)
    for a, b in zip(ys[:-1], ys[1:]): ring(a, rad(a), rad(b), b - a, 'tv_l', 4)
    for i in range(3):
        t = 2 * math.pi * i / 3; d = V(math.sin(t), 0, math.cos(t)); foot, top = d * 27.0, d * 3.6 + V(0, 74, 0); ax = (top - foot) / np.linalg.norm(top - foot); side = np.cross(ax, d); side /= np.linalg.norm(side); up = np.cross(side, ax); N = 6 if not lod else 2
        for j in range(N):
            f0, f1 = j / N, (j + 1) / N; p0, p1 = foot + (top - foot) * f0, foot + (top - foot) * f1; w0, w1 = 2.5 - 1.1 * f0, 2.5 - 1.1 * f1
            for u_, v_ in ((side, -up), (up, side), (-side, up), (-up, -side)): q = [p0 - u_ * w0 + v_ * w0, p0 + u_ * w0 + v_ * w0, p1 + u_ * w1 + v_ * w1, p1 - u_ * w1 + v_ * w1]; r = L['tv_l']; n_ = v_; k.m.quad(q[0], q[1], q[2], q[3], r, uv=r.uv(), nrm=n_)
        k.box(Frame(foot + side * 4 * 0 + V(0, 0, 0) + d * 4 - np.cross(V(0, 1, 0), d) * 0 + np.cross(d, V(0, 1, 0)) * -4.5, np.cross(d, V(0, 1, 0)), (0, 1, 0), d), 0, 0, -9, 9, 2.2, 0, 'gran', 'flrtb')
    ring(0, 13, 13, 5.2, 'tv_d', 12 if not lod else 6, 24 if not lod else 12); lathe(k, (0, 5.2, 0), [(13.4, 0), (13.4, .6), (4.0, 1.4)], 24 if not lod else 12, 'steelw', urep=4)
    def deck(y, R_, n): lathe(k, (0, y, 0), [(rad(y), 0), (R_, 3.2)], n, st, urep=6, tint=w, ao=.7); lathe(k, (0, y + 3.2, 0), [(R_, 0), (R_ + .2, 3.4)], n, 'tv_d', urep=10 if not lod else 6); lathe(k, (0, y + 6.6, 0), [(R_ + .1, 0), (R_ + .5, 0), (R_ + .5, .7), (R_ - 1.0, .9), (rad(y) + .6, 2.4)], n, st, urep=6, tint=w)
    deck(66, 9.6, 24 if not lod else 12); deck(75.5, 7.6, 24 if not lod else 12); deck(130, 6.4, 20 if not lod else 10)
    y = 139.5; lathe(k, (0, y, 0), [(2.6, 0), (2.2, 14)], s, 'tv_l', urep=2); lathe(k, (0, y + 14, 0), [(2.9, 0), (2.9, 1.2), (1.5, 1.6)], s, st, urep=3, tint=w)
    segs = [(155, 1.45, 171, 1.30), (171, 1.1, 187, 1.0), (187, .75, 203, .65), (203, .42, 219, .36), (219, .18, 229.6, .10)]
    for a, r0, b, r1 in segs: lathe(k, (0, a, 0), [(r0, 0), (r1, b - a)], max(5, s // 2) if not lod else 4, 'tv_a', urep=1)
    return k.m


def school(lod, v=0):
    k = Kit(MOD, lod); rnd = random.Random(91); W, D = 61.2, 13.6; fh = 3.6; y0 = .9; t = [paint(248, 226, 180), paint(224, 236, 240)][v]; H = y0 + 3 * fh; zc = -2.4
    for fr, L, s in around(W, D, 0, 0, zc):
        n = round(L / 3.4); bw = L / n; k.plate((fr.at(0, 0, .05), fr.at(L, 0, .05), fr.at(L, y0, .05), fr.at(0, y0, .05)), 'gran', (0, 0, 3, .9), WHITE, (.62, .62, 1, 1))
        for i in range(n):
            for f in range(3):
                if s == 'f' and f == 0 and i in (8, 9): 
                    if i == 8: cell(k, fr, i * bw, y0, 2 * bw, fh, 'sc_e', t)
                    continue
                if s in 'lr' and i not in (0, n - 1): k.plate((fr.at(i * bw, y0 + f * fh), fr.at((i + 1) * bw, y0 + f * fh), fr.at((i + 1) * bw, y0 + (f + 1) * fh), fr.at(i * bw, y0 + (f + 1) * fh)), 'plas', None, t); continue
                cell(k, fr, i * bw, y0 + f * fh, bw, fh, 'sc_v' if rnd.random() < .22 else 'sc_w', t)
        k.band(fr, L, H, 'pa3', .85, .10, t)
        if not lod: [k.box(fr, i * L / 6 - .25 if 0 < i < 6 else (0 if i == 0 else L - .5), y0, 0, i * L / 6 + .25 if 0 < i < 6 else (.5 if i == 0 else L), H, .22, 'plas', 'flr', paint(250, 248, 240)) for i in range(7)] if s in 'fb' else None
    roof2(k, W, D, H + .85, zc); F = front(W, D, 0, 0, zc); a, b = 8 * W / 18, 10 * W / 18; k.box(F, a - 1.2, y0 + 3.0, 0, b + 1.2, y0 + 3.35, 3.2, 'acp', 'flrtd', paint(52, 110, 170)); cell(k, F, (a + b) / 2 - 3, y0 + 3.45, 6.0, 1.03, 's_school', z=.35); k.box(F, (a + b) / 2 - 3, y0 + 3.45, 0, (a + b) / 2 + 3, y0 + 4.48, .34, 'alud', 'lrtd'); [k.box(F, x, 0, 2.7, x + .3, y0 + 3.0, 3.0, 'acp', 'flrb') for x in (a - 1.0, b + .7)]
    for i in range(6 if not lod else 2): n = 6 if not lod else 2; k.box(F, a - 1.2 - .3 * (n - 1 - i) * 0, y0 / n * i, 0, b + 1.2, y0 / n * (i + 1), 3.2 + (n - 1 - i) * (.32 if not lod else .9), 'gran', 'flrt')
    return k.m


def roof2(k, W, D, y, z, x=0.0, cap='metal'):
    if not k.lod:
        for fr, L, _ in around(W, D, x, y, z): k.plate((fr.at(0, 0, .1), fr.at(L, 0, .1), fr.at(L - .3, 0, -.3), fr.at(.3, 0, -.3)), cap); k.plate((fr.at(L - .3, -.7, -.3), fr.at(.3, -.7, -.3), fr.at(.3, 0, -.3), fr.at(L - .3, 0, -.3)), 'plain', (0, 0, 2.9, .7), WHITE, .7)
        k.floor(W - .6, D - .6, y - .7, 'roof', x=x, z=z)
    else: k.floor(W, D, y - .02, 'roof', x=x, z=z)


def hospital(lod, v=0):
    k = Kit(MOD, lod); rnd = random.Random(97); W, D = 65.4, 15.4; fh = 3.4; y0 = .8; H = y0 + 3.8 + 6 * fh; zc = -2.7; bl = paint(120, 170, 200)
    for fr, L, s in around(W, D, 0, 0, zc):
        n = round(L / 3.3); bw = L / n; k.plate((fr.at(0, 0, .05), fr.at(L, 0, .05), fr.at(L, y0, .05), fr.at(0, y0, .05)), 'gran', (0, 0, 3, .9), WHITE, (.62, .62, 1, 1))
        for i in range(n):
            if not (s == 'f' and 8 <= i < 12): cell(k, fr, i * bw, y0, bw, 3.8, 'hp_v')
            elif i in (8, 10): cell(k, fr, i * bw, y0, 2 * bw, 3.8, 'hp_e')
            for f in range(6): cell(k, fr, i * bw, y0 + 3.8 + f * fh, bw, fh, rnd.choice(('hp_w', 'hp_w', 'hp_v'))) if not (s in 'lr' and i not in (2,)) else k.plate((fr.at(i * bw, y0 + 3.8 + f * fh), fr.at((i + 1) * bw, y0 + 3.8 + f * fh), fr.at((i + 1) * bw, y0 + 3.8 + (f + 1) * fh), fr.at(i * bw, y0 + 3.8 + (f + 1) * fh)), 'acp', (0, 0, 3, 3), WHITE if i % 2 else bl)
        k.band(fr, L, H, 'pa3', .9, .10)
        if s in 'fb': [k.box(fr, x, y0, 0, x + 2.2, H + 1.6, .5, 'acp', 'flrt', bl) for x in (6 * bw - 1.1, 14 * bw - 1.1)]
    roof2(k, W, D, H + .9, zc); F = front(W, D, 0, 0, zc); a, b = 8 * W / 20 - 1, 12 * W / 20 + 1; k.box(F, a, y0 + 3.5, 0, b, y0 + 4.0, 5.0, 'acp', 'flrtd', paint(240, 242, 244)); cell(k, F, (a + b) / 2 - 3.6, y0 + 4.0, 7.2, 1.24, 's_hosp', z=4.9); k.box(F, (a + b) / 2 - 3.6, y0 + 4.0, 4.6, (a + b) / 2 + 3.6, y0 + 5.24, 4.88, 'acp', 'lrtb'); [k.box(F, x, 0, 4.2, x + .35, y0 + 3.5, 4.55, 'acp', 'flrb') for x in (a + .3, b - .65)]
    k.box(F, a, 0, 0, b, y0, 3.2, 'gran', 'flrt'); [k.box(F, a, 0, 3.2, b, y0 * (3 - i) / 4, 3.55 + i * .35, 'gran', 'flrt') for i in range(3)] if not lod else None; [k.box(front(3.2, 2.0, x, H + .2, zc), 0, 0, -2, 3.2, 1.7, 0, 'metal', 'flrtb') for x in (-22, -9, 8, 21)] if not lod else None; k.hut(0, zc, H + .2, 5.0, 6.0, 2.6); return k.m


LAND = dict(navoi_theatre=(navoi, 1), station=(station, 1), oliy_majlis=(majlis, 1), minor_mosque=(minor, 1), chorsu_dome=(chorsu, 1), circus=(circus, 1), ezgulik_arch=(ezgulik, 1), temur_statue=(temur, 1), metro_entrance=(metro, 1), fountain=(fountain, 1), tv_tower=(tv_tower, 1), school=(school, 2), hospital=(hospital, 1))
