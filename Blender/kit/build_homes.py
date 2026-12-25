"""Panel and tower houses (atlas 'homes'). Every function returns the mesh for one LOD; variants differ in paint, windows and mosaics."""
import random
from build_lib import *
import table as T_

FAC = dict(                                                       # paint schemes: wall, loggia fronts, second accent
    cream=(paint(238, 224, 196), paint(158, 192, 200), paint(206, 150, 92)), peach=(paint(232, 206, 178), paint(186, 118, 92), paint(238, 226, 204)), mint=(paint(214, 224, 212), paint(104, 150, 136), paint(236, 230, 214)),
    white=(paint(243, 240, 232), paint(78, 128, 168), paint(210, 160, 96)), sand=(paint(222, 200, 160), paint(150, 100, 70), paint(236, 224, 200)), grey=(WHITE, paint(170, 190, 200), paint(200, 170, 130)), rose=(paint(228, 196, 184), paint(240, 232, 220), paint(150, 90, 80)),
    beige=(paint(240, 224, 200), paint(176, 150, 118), paint(130, 90, 70)), blue=(paint(206, 220, 232), paint(90, 130, 170), paint(240, 236, 226)), warm=(paint(246, 226, 190), paint(200, 140, 80), paint(240, 236, 226)), olive=(paint(206, 206, 176), paint(130, 146, 104), paint(220, 210, 180)))
OWN = [paint(120, 160, 190), paint(196, 206, 190), paint(214, 190, 150), paint(238, 236, 228), paint(140, 168, 140), paint(176, 128, 100)]      # paint people chose themselves

P = dict(win=['p_w1', 'p_w2', 'p_w3', 'p_w4', 'p_w5', 'p_w6', 'p_w7', 'p_w8'], low=['p_wg', 'p_wg2', 'p_wg', 'p_w1', 'p_w4'], log=['p_lo1', 'p_lo1', 'p_lo3', 'p_lo2', 'p_lg1', 'p_lg1', 'p_lg2', 'p_lg3'], stair='p_st', door='p_en', kit='p_k1', blank=['p_bl', 'p_bl2'], relief='p_re')
C = dict(win=['c_w1', 'c_w2', 'c_w3', 'c_w4', 'c_w5', 'c_w6'], low=['c_wg', 'c_wg', 'c_w2', 'c_w5'], bal=['c_b1', 'c_b2', 'c_b1', 'c_bg', 'c_bg2'], stair='c_st', door='c_en', kit='c_w3', blank=['c_bl', 'c_bl2'], relief='p_re')
AC = dict(p_w3=(1.60, .13, .80, .55), p_k1=(.10, .30, .72, .50), p_w8=(.06, .12, .80, .55), c_w3=(.05, .14, .80, .55), t_w2=(1.90, .30, .80, .55))


def wall_grid(k, fr, cols, floors, y0, kx, S, scheme, rnd, own=.12, fy=1.0):
    """One facade: a column code for every bay, floor by floor."""
    wall, acc, _ = scheme; last = {}
    for i, c in enumerate(cols):
        x = i * BAY * kx
        for f in range(floors):
            y = y0 + f * FL; a = acc if rnd.random() > own else rnd.choice(OWN)
            def pick(pool):
                q = [n for n in pool if n != last.get((i - 1, f)) and n != last.get((i, f - 1))] or pool; n = rnd.choice(q); last[(i, f)] = n; return n
            if c == 'w': n = pick(S['low'] if f == 0 else S['win']); k.flat(fr, x, y, n, wall, kx=kx)
            elif c == 'k': n = S['kit'] if rnd.random() < .7 else pick(S['win']); k.flat(fr, x, y, n, wall, kx=kx)
            elif c == 'l': n = pick(S['log']); k.loggia(fr, x, y, n, wall, a, kx) if n.startswith('p_lo') else (k.sub(fr, n, x, y, 0, 0, BAY, LOG['par'] - .06, 0, a, kx=kx), k.sub(fr, n, x, y, 0, LOG['par'] - .06, BAY, FL, 0, wall, kx=kx))
            elif c == 'b':
                if f == 0: n = pick(S['low']); k.flat(fr, x, y, n, wall, kx=kx)
                else: n = pick(S['bal']); k.balcony(fr, x, y, n, wall, a, kx, S['blank'][0], n in ('c_bg', 'c_bg2'), f == floors - 1)
            elif c == 's': n = S['door'] if f == 0 else S['stair']; k.flat(fr, x, y, n, wall, kx=kx)
            elif c == 'x': n = S['blank'][(i + f) % 2]; k.flat(fr, x, y, n, wall, kx=kx)
            elif c == 'r': n = S['relief']; k.flat(fr, x, y, n, wall, kx=kx)
            if n in AC and not k.lod: u = AC[n]; k.ac(fr, x + u[0] * kx, y + u[1], u[2], u[3])
            if not k.lod and f > 0 and c in 'wb' and rnd.random() < .035: k.dish(fr, x + (.35 if c == 'w' else 2.8) * kx, y + 2.2 * rnd.uniform(.9, 1.1), .42, .40 if c == 'w' else 1.1)


def entrance(k, fr, x, y0, kx, scheme, w=3.2, d=1.3):
    """Canopy on two side walls and a step in front of the house door."""
    if k.lod: k.box(fr, x - .05, 2.62 + y0 - .9, 0, x + w * kx + .05, 2.80 + y0 - .9, d, 'conc', 'flrtd'); return
    a, b = x - .02, x + BAY * kx + .02; top = y0 + 2.62
    k.box(fr, a, top, 0, b, top + .18, d, 'conc', 'flrtd'); k.box(fr, a + .05, 0, 0, a + .25, top, d - .15, 'plain', 'flr', scheme[0], (.6, .8, 1, .9)); k.box(fr, b - .25, 0, 0, b - .05, top, d - .15, 'plain', 'flr', scheme[0], (.6, .8, 1, .9))
    for i, (h, e) in enumerate(((y0 * .98, .55), (y0 * .65, .85), (y0 * .33, 1.15))): k.box(fr, a + .3, 0, 0, b - .3, h, e, 'conc', 'ft')


def roof_things(k, w, d, y, rnd, scheme, huts=(), z=0.0):
    for x in huts: k.hut(x, z, y, wall=scheme[0]) if not k.lod else k.box(front(2.6, 3.4, x, y, z), 0, 0, -3.4, 2.6, 2.5, 0, 'plain', 'flrtb', scheme[0])
    if k.lod: return
    for i in range(int(w / 9)):
        x = -w / 2 + 5 + i * 9 + rnd.uniform(-1.5, 1.5)
        if all(abs(x - h) > 3 for h in huts): k.box(front(1.1, .7, x, y, z + rnd.uniform(-2.5, 2.5)), 0, 0, -.7, 1.1, rnd.uniform(.9, 1.3), 0, 'conc', 'flrtb', WHITE, .9)
    fr = front(w, d, 0, y, z)
    for i in range(3):
        x = rnd.uniform(3, w - 3); s = rnd.uniform(1.3, 1.9); k.box(fr, x, 0, -1.2, x + .04, s, -1.16, 'metal', 'flr'); [k.box(fr, x - .45, s - .15 - j * .25, -1.2, x + .45, s - .12 - j * .25, -1.17, 'metal', 'ft') for j in range(3)]


def slab(name, lod, nb, nd, floors, front_, back_, lend, rend, S, scheme, seed, plinth='pl1', par='pa3', parh=.75, huts=(), partint=None, stripe=None, off=None):
    """Long panel house. front_/back_: column codes from left to right as seen from outside; lend/rend: 'a'/'b' mosaic, or codes."""
    w, h, d = T_.BY_NAME[name]['size']; rnd = random.Random(seed); k = Kit(ATLAS, lod); W = w - .3 - (2 * BAL['out'] if 'b' in lend[1:] else 0); D = nd * BAY; kx = W / (nb * BAY); y0 = .9; H = y0 + floors * FL
    out_f = BAL['out'] if 'b' in front_ else .06; zc = d / 2 - out_f - D / 2 if off is None else off          # facade plane so that the front edge of the balconies is the front of the box
    F, Bk, Rt, Lf = front(W, D, 0, 0, zc), back(W, D, 0, 0, zc), right(W, D, 0, 0, zc), left(W, D, 0, 0, zc)
    for fr, L in ((F, W), (Bk, W), (Rt, D), (Lf, D)): k.band(fr, L, 0, plinth, y0, .05, ao=(.62, .62, 1, 1))
    wall_grid(k, F, front_, floors, y0, kx, S, scheme, rnd); wall_grid(k, Bk, back_, floors, y0, kx, S, scheme, rnd)
    for fr, e in ((Rt, rend), (Lf, lend)):
        if e in ('a', 'b'):                                    # mosaic picture over four floors, plain or relief panels above
            m = 'mos_' + e; k.sub(fr, m, 0, y0, 0, 0, 12, 11.6, 0, kx=D / 12.0)
            for f in range(4, floors):
                for i in range(nd): k.flat(fr, i * BAY, y0 + f * FL, S['relief'], scheme[0])
        else: wall_grid(k, fr, e, floors, y0, 1.0, S, scheme, rnd)
    for i, c in enumerate(back_):
        if c == 's': entrance(k, Bk, i * BAY * kx, y0, kx, scheme)
    for i, c in enumerate(front_):
        if c == 's': entrance(k, F, i * BAY * kx, y0, kx, scheme)
    # gas pipe above the ground floor windows, rain pipes at the section joints
    if not lod:
        gas = paint(226, 178, 58); yg = y0 + FL - .10
        for fr, cs in ((F, front_), (Bk, back_)):
            run = 0
            for i in range(len(cs) + 1):
                if i == len(cs) or cs[i] in 'bs': 
                    if i > run: k.pipe(fr, run * BAY * kx + .1, yg, i * BAY * kx - .1, yg, .035, .10, 'gaspipe', gas)
                    run = i + 1
            for i in range(0, len(cs) + 1, 6): x = min(max(i * BAY * kx, .12), W - .12); k.pipe(fr, x, .2, x, H - .1, .055, .10, 'metal')
        k.pipe(Rt, .25, .1, .25, yg, .035, .10, 'gaspipe', gas)
    k.flat_roof(W, D, H, par, parh, partint or scheme[0], z=zc); roof_things(k, W, D, H + parh - .55, rnd, scheme, huts, zc)
    return k.m


def panel4(lod, v=0):
    sc = [FAC['cream'], FAC['white'], FAC['peach']][v]; return slab('panel4', lod, 18, 4, 4, 'wllwwl' 'lwwwwl' 'lwwllw', 'wlsklw' 'wksklw' 'wlsklw', 'ab'[v % 2], 'r' + 'xwr' if v == 2 else 'ba'[v % 2], P, sc, 40 + v, par='pa3')
def panel5(lod, v=0):
    sc = [FAC['grey'], FAC['beige'], FAC['blue']][v]; return slab('panel5', lod, 15, 4, 5, 'wbwbw' 'wbwbw' 'wbwbw', 'wbsww' 'wbsww' 'wbsww', 'xwwx', 'xwwx', C, sc, 50 + v, 'pl1', 'pa1', .75, partint=WHITE)
def panel7(lod, v=0):
    sc = [FAC['grey'], FAC['warm']][v]; return slab('panel7', lod, 12, 4, 7, 'wwbwww' 'wwwbww', 'wwswww' 'wwwsww', 'xwwx', 'xwwx', C, sc, 70 + v, 'pl1', 'pa1', .85, (-6.3, 6.3), partint=WHITE)
def panel9a(lod, v=0):
    sc = [FAC['warm'], FAC['mint'], FAC['white']][v]; return slab('panel9a', lod, 14, 4, 9, 'lwlrwlwwlwrlwl', 'wlswklwwlkwslw', 'ab'[v % 2], 'ba'[v % 2], P, sc, 90 + v, 'pl2', 'pa2', .75, (-10.5, 10.5))
def panel9b(lod, v=0):
    sc = [FAC['olive'], FAC['rose']][v]; return slab('panel9b', lod, 8, 5, 9, 'wbwwwwbw', 'wbwsswbw'.replace('ss', 'sw'), 'xbwbx', 'xbwbx', C, sc, 95 + v, 'pl1', 'pa2', 1.7, (0,), partint=paint(214, 200, 180), off=0.0)


def tower16(lod, v=0):
    w, h, d = T_.BY_NAME['tower16']['size']; sc = [FAC['white'], FAC['sand']][v]; rnd = random.Random(160 + v); k = Kit(ATLAS, lod); W = w - .9; D = 17.4; kx = W / (9 * BAY); kd = D / (6 * BAY); y0 = .9 + FL; H = y0 + 15 * FL
    F, Bk, Rt, Lf = front(W, D), back(W, D), right(W, D), left(W, D); T = dict(win=['t_w1', 't_w2', 't_w1'], low=['t_w1', 't_w2'], blank=['t_bl', 't_bl'])
    for fr, L in ((F, W), (Bk, W), (Rt, D), (Lf, D)): k.band(fr, L, 0, 'pl2', .9, .05, ao=(.62, .62, 1, 1))
    for fr, cs, kk in ((F, 'wwLwwwLww', kx), (Bk, 'wwLwwwLww', kx), (Rt, 'xxwxxx', kd), (Lf, 'xxxwxx', kd)):
        for i, c in enumerate(cs):
            x = i * BAY * kk
            for f in range(-1, 15):
                y = y0 + f * FL; wall = sc[0] if (f + 1) % 16 else sc[1]
                if c == 'w' or f == -1 and c == 'L': n = rnd.choice(T['win']); k.flat(fr, x, y, n if not (f == -1 and i == 4 and fr in (F, Bk)) else 'p_en', wall, kx=kk); (n in AC and not (f == -1 and i == 4)) and k.ac(fr, x + AC[n][0] * kk, y + AC[n][1], .8, .55)
                elif c == 'L':
                    if k.lod: k.flat(fr, x, y, 't_lo', wall, kx=kk)
                    else: k.sub(fr, 't_lo', x, y, 0, 0, BAY, 1.12, 0, wall, kx=kk); k.sub(fr, 't_lo', x, y, 0, 2.72, BAY, FL, 0, wall, kx=kk); k.recess(fr, x, y + .95, x + BAY * kk, y + 2.72, 1.2, 't_lo', (0, 1.12, BAY, 2.72), wall)
                else: k.flat(fr, x, y, 't_bl', wall, kx=kk)
        # concrete piers over the full height
        if len(cs) == 9:
            for i in (0, 2, 3, 6, 7, 9): x = min(max(i * BAY * kk, .22), W - .22); k.box(fr, x - .22, .9, 0, x + .22, H + 1.5, .40, 'conc', 'flrt' if lod == 0 else 'flr', (.98, .97, .95), 1.0)
    entrance(k, F, 4 * BAY * kx, .9, kx, sc, d=1.0) if not lod else None
    k.flat_roof(W, D, H, 'pa3', 1.5, sc[0]); roof_things(k, W, D, H + .95, rnd, sc, (-5.0, 5.0)); return k.m


ATLAS = None
HOMES = dict(panel4=(panel4, 3), panel5=(panel5, 3), panel7=(panel7, 2), panel9a=(panel9a, 3), panel9b=(panel9b, 2), tower16=(tower16, 2))
