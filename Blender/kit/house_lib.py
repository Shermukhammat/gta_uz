"""Shared by the house sheets: materials, wall bases, loggias, balconies and common parts (plinths, roofs). One bay = 3.05 m, one floor = 2.9 m."""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from sheet import Sheet, Mat
from atlas import Atlas
from mods_lib import *

BAY, FL, PPM = 3.05, 2.9, 80
LOG = dict(x0=.12, x1=2.93, y0=.10, y1=2.62, par=1.12, deep=1.2)            # open loggia
BAL = dict(x0=.10, x1=2.95, slab=.14, par=1.12, out=.95)                     # balcony sticking out
WIN = (.75, .82, 2.61, 2.43)                                                 # usual window hole

MATS = dict(BASE)
for k in 'ABCDEF':
    MATS[f'pat_{k}'] = Mat(f'pat_{k}', (6.1, 2.9), paint=1.0, smooth=.18, bump=.7); MATS[f'pnl_{k}'] = Mat(f'pnl_{k}', (6.1, 2.9), paint=.55, smooth=.16, bump=.9)
    MATS[f'paw_{k}'] = Mat(f'paw_{k}', (6.1, 2.9), paint=1.0, smooth=.18, bump=.7); MATS[f'pnw_{k}'] = Mat(f'pnw_{k}', (6.1, 2.9), paint=.55, smooth=.16, bump=.9)
MATS.update(
    brk=Mat('Bricks086', 2.2, smooth=.15, bump=.9, flat=.25, mean=(.50, .36, .24), paint=1.0, sat=.75), brk2=Mat('Bricks090', 2.4, smooth=.15, bump=.9, flat=.2, mean=(.52, .40, .30), paint=1.0, sat=.6),
    stuc=Mat('Plaster004', 3.0, smooth=.15, bump=.6, flat=.2, mean=(.62, .60, .54), paint=1.0), trim=Mat('Plaster001', 2.0, smooth=.18, bump=.4, flat=.3, mean=(.70, .68, .62), paint=0.0), stone=Mat('Travertine009', 2.0, smooth=.25, bump=.6, flat=.2, mean=(.42, .38, .31)),
    rib=Mat('Concrete046', 3.0, smooth=.18, bump=.4, flat=.2, mean=(.62, .61, .56), paint=1.0), tilew=Mat('Tiles107', 1.2, smooth=.55, bump=.5, flat=.3, mean=(.60, .59, .55)), tileb=Mat('Tiles132A', 1.6, smooth=.55, bump=.5, flat=.3, mean=(.12, .34, .42)),
    bitumen=Mat('bitumen', 4.0, smooth=.25, bump=.7, mean=(.115, .11, .105)), slate=Mat('asbestos_sheet', 1.9, smooth=.15, bump=.9, mean=(.33, .32, .29), sat=.5), redroof=Mat('box_profile_metal_sheet', 2.0, smooth=.45, bump=.8, mean=(.30, .085, .055)),
    sheetm=Mat('PaintedMetal012', 2.2, smooth=.4, bump=.1, flat=.72, mean=(.62, .62, .60), paint=1.0), fit_ma=Mat('mosaic_A', (12.0, 11.6), smooth=.5, bump=0), fit_mb=Mat('mosaic_B', (12.0, 11.6), smooth=.5, bump=0), parap=Mat('Concrete037', 1.6, smooth=.15, bump=.8, mean=(.34, .22, .14), sat=.7),
    plinth=Mat('Concrete047A', 2.4, smooth=.15, bump=.8, mean=(.30, .28, .24)), asph=Mat('Concrete042A', 3, smooth=.15, bump=.6, mean=(.22, .21, .2)), giri=Mat('girih_tile', 2.0, smooth=.55, bump=0), giri2=Mat('girih_tile2', 2.0, smooth=.55, bump=0),
)



class Reg:
    """Collects the modules of one atlas and writes the sheet."""
    def __init__(s, name, size=2048, pad=6): s.A = Atlas(name, size, pad); s.B = {}; s.S = {}
    def mod(s, name, w=BAY, h=FL, ppm=PPM, seed=None):
        def deco(f): s.A.add(name, w, h, ppm); s.B[name] = f; s.S[name] = seed if seed is not None else len(s.B); return f
        return deco
    def dump(s, out, only=None):
        import json
        S = Sheet(MATS)
        for n, f in s.B.items():
            if only and n not in only: continue
            S.begin(s.A.reg[n], s.S[n]); f(S)
        S.dump(out + '.npz'); json.dump(S.drips, open(out + '_drips.json', 'w'))
        print('regions', len(s.B), 'height used', round(s.A.used, 3), 'quads', sum(sum(len(p) for p in d['p']) for d in S.g.values()), 'materials', len(S.g))

def photo(s, tex, half, holes=(), **k):
    """Wall from a half of a photographed panel (each photo shows two bays)."""
    s.fix = (half * BAY, 0.0); s.wall(tex, 0, 0, BAY, FL, holes, reveal='paintw' if tex[:2] == 'pa' else 'conc', **k); s.fix = None

def occl(s, out=.95, y=FL, x0=0.0, x1=BAY):
    """Slab of the balcony above: only seen by the sky light."""
    s.box('occ', x0, y + .01, 0, x1, y + .12, out)

def loggia(s, tex, half):
    L_ = LOG; photo(s, tex, half, [(L_['x0'], L_['y0'], L_['x1'], L_['y1'])], deep=L_['deep']); occl(s, .05)
def parapet_frame(s, m='trim'): s.box('trim', LOG['x0'], LOG['par'] - .07, -.12, LOG['x1'], LOG['par'], .0)

def glazed(s, tex, half, style, n, col=None, par='accent', kinds=None, z=-.04):
    L_ = LOG; photo(s, tex, half, [(L_['x0'], L_['y0'], L_['x1'], L_['y1'])], deep=.5); occl(s, .05)
    s.box(par, L_['x0'], L_['y0'], -.2, L_['x1'], L_['par'] - .05, z); w = (L_['x1'] - L_['x0']) / n
    for i in range(n):
        a = L_['x0'] + i * w; m = {'pvc': 'pvc', 'brn': 'brownpvc', 'old': 'wood_white', 'blu': 'wood_blue', 'wbr': 'wood_brown'}[style]; op = i in (1, n - 1)
        frame(s, m, a, L_['par'] - .05, a + w, L_['y1'], z, .045 + .02 * op, .06, **(dict(col=col) if col else {}))
        if style != 'pvc': s.box(m, a, 2.12, z - .05, a + w, 2.16, z - .005)
        pane(s, a + .05, L_['par'], a + w - .05, L_['y1'] - .05, z - .03)
    room(s, L_['x0'] + .5, L_['y0'] + .5, L_['x1'] - .5, L_['y1'] - .5, -.45, 1.1); s.box('trim', L_['x0'], L_['par'] - .07, -.1, L_['x1'], L_['par'] - .02, z + .05)
    s.drip(.15, 2.9, L_['par'] - .08, .8, .3)
    for i in range(3 if kinds is None else kinds):
        a = s.rnd.uniform(.2, 2.2); w = s.rnd.uniform(.3, .8); c = s.rnd.choice([(.5, .48, .44), L(150, 110, 80), L(120, 130, 140), (.62, .6, .55)]); s.rect('cloth', a, .9, a + w, s.rnd.uniform(1.4, 2.3), -.40 + i * .01, col=c)
    if s.rnd.random() < .7: curtain(s, .2, 1.0, 1.3, 2.6, -.28, 'tulle', (.8, .78, .72), 7, .03)

def balcony(s, tex, half, front, glz=None, style='pvc'):
    """Balcony on a wall: slab, front panel, door and window behind it."""
    b = BAL; h1 = (.42, .16, 1.16, 2.38); h2 = (1.16, .92, 2.56, 2.38); o = b['out']
    if tex: photo(s, tex, half, [h1, h2]); occl(s, o); window(s, *h1, style + '1', None, sill=None); window(s, *h2, style + '2', None)
    s.box('conc', b['x0'], 0, 0, b['x1'], b['slab'], o)
    if front == 'sheet':
        corrugated(s, 'sheetm', b['x0'] + .04, .16, b['x1'] - .04, 1.04, o - .04, .15, .016); s.path('iron', [(b['x0'] + .03, 1.10, o - .03), (b['x1'] - .03, 1.10, o - .03)], .022)
        for x in np.linspace(b['x0'] + .04, b['x1'] - .04, 4): s.bar('iron', (x, .14, o - .02), (x, 1.1, o - .02), .014, 6)
    elif front == 'slab':
        s.box('accent', b['x0'], .14, o - .08, b['x1'], 1.06, o - .01); s.box('trim', b['x0'], 1.06, o - .1, b['x1'], 1.12, o + .02)
        for i in range(4): x = b['x0'] + .12 + i * .69; frame(s, 'accent', x, .26, x + .58, .96, o + .012, .05, .03)
    elif front == 'bars':
        s.path('iron', [(b['x0'] + .03, 1.10, o - .03), (b['x1'] - .03, 1.10, o - .03)], .022); s.path('iron', [(b['x0'] + .03, .24, o - .03), (b['x1'] - .03, .24, o - .03)], .012)
        for x in np.arange(b['x0'] + .04, b['x1'], .115): s.bar('iron', (x, .14, o - .03), (x, 1.1, o - .03), .009, 6)
    if glz:
        m = {'pvc': 'pvc', 'old': 'wood_white', 'brn': 'brownpvc'}[glz]; n = 4; w = (b['x1'] - b['x0']) / n
        for i in range(n): a = b['x0'] + i * w; frame(s, m, a, 1.08, a + w, 2.86, o - .01, .05, .06); pane(s, a + .05, 1.13, a + w - .05, 2.81, o - .04)
        s.box('trim', b['x0'] - .04, 2.84, 0, b['x1'] + .04, FL, o + .05); s.box('room', b['x0'], 1.1, .05, b['x0'] + .03, 2.86, o - .06); s.box('room', b['x1'] - .03, 1.1, .05, b['x1'], 2.86, o - .06)
        curtain(s, .2, 1.1, 1.5, 2.8, o - .22, 'tulle', (.8, .78, .7), 8, .03); clutter(s, 1.6, 2.8, .9, .1, .6)
    elif front == 'sheet' and s.rnd.random() < .6: laundry(s, .2, 2.8, 2.45, o - .1, 4)
    s.drip(b['x0'], b['x1'], .02, .3, .3)
W2 = (.44, .82, 2.30, 2.43)                                                 # the same in the right half of a photographed panel
def pw(tex, half, style, kind, acs=None, wn=WIN, bars=None, col=None):
    def f(s):
        photo(s, tex, half, [wn]); window(s, *wn, style, kind, col=col)
        if acs: ac(s, *acs)
        if bars is not None: grille(s, wn[0] - .04, wn[1] - .04, wn[2] + .04, wn[3] + .04, .05, bars, col=(3, 3, 3))
    return f

def common(R, names):
    """Registers shared parts (plinths, parapets, roofs, plain walls) in an atlas."""
    for n in names.split(): w, h, ppm, f = COMMON[n]; R.mod(n, w, h, ppm)(f)

COMMON = {}
def part(name, w, h, ppm=PPM):
    def deco(f): COMMON[name] = (w, h, ppm, f); return f
    return deco
# ---- shared parts ------------------------------------------------------------------------------
@part('pl1', 6.1, .9)
def f(s):
    s.wall('plinth', 0, 0, 6.1, .9, [(1.2, .35, 1.75, .62), (4.3, .35, 4.85, .62)], deep=.25); [s.rect('black', x, .35, x + .55, .62, -.2) for x in (1.2, 4.3)]; [grille(s, x, .35, x + .55, .62, -.05, 0) for x in (1.2, 4.3)]; s.box('conc', 0, .84, -.1, 6.1, .9, .06); s.drip(0, 6.1, .84, .8, .25)
@part('pl2', 6.1, .9)
def f(s): s.wall('tilew', 0, 0, 6.1, .9, [(2.7, .3, 3.3, .62)], deep=.25); s.rect('black', 2.7, .3, 3.3, .62, -.2); grille(s, 2.7, .3, 3.3, .62, -.05, 0); s.box('conc', 0, .84, -.1, 6.1, .9, .05)
@part('pa1', 6.1, .75)
def f(s): s.rect('parap', 0, 0, 6.1, .75, 0); s.box('zinc', 0, .68, -.1, 6.1, .75, .05); [s.box('gasket', x, 0, -.02, x + .02, .68, .004) for x in (0.0, 3.04)]; s.drip(0, 6.1, .68, .6, .4)
@part('pa2', 6.1, .75)
def f(s): corrugated(s, 'rib', 0, 0, 6.1, .68, .02, .305, .035); s.box('zinc', 0, .66, -.1, 6.1, .75, .08); s.drip(0, 6.1, .66, .6, .5)
@part('pa3', 6.1, .75)
def f(s): s.rect('paintw', 0, 0, 6.1, .75, 0); s.box('trim', 0, .60, -.1, 6.1, .75, .10); s.box('trim', 0, 0, -.1, 6.1, .06, .04); s.drip(0, 6.1, .6, .6, .5)
@part('roof', 6.0, 6.0, 40)
def f(s):
    s.rect('bitumen', 0, 0, 6, 6)
    for x in np.arange(.02, 6, 1.0): s.box('bitumen', x, 0, 0, x + .07, 6, .012, col=(.8, .8, .8))
@part('slate', 3.0, 3.0, 64)
def f(s): s.rect('slate', 0, 0, 3, 3)
@part('redroof', 3.0, 3.0, 56)
def f(s): s.rect('redroof', 0, 0, 3, 3)
@part('plain', 3.0, 3.0, 56)
def f(s): s.rect('paintw', 0, 0, 3, 3)
@part('conc', 3.0, 3.0, 56)
def f(s): s.rect('conc', 0, 0, 3, 3)
@part('brick', 3.0, 3.0, 64)
def f(s): s.rect('brk', 0, 0, 3, 3)
@part('dark', .5, .5, 64)
def f(s): s.rect('room_d', 0, 0, .5, .5)
@part('gaspipe', 2.0, .24, 64)
def f(s): s.rect('sheetm', 0, 0, 2, .24)
@part('metal', 1.0, 1.0, 64)
def f(s): s.rect('zinc', 0, 0, 1, 1)
@part('hut', 2.6, 2.4, 64)
def f(s): h = (.7, 0, 1.7, 2.0); s.wall('paintw', 0, 0, 2.6, 2.4, [h], deep=.15); steel_door(s, *h, -.1, L(90, 92, 94), intercom=False); s.box('zinc', 0, 2.3, 0, 2.6, 2.4, .1)
@part('ac', .92, .62, 100)
def f(s): s.rect('dark', 0, 0, .92, .62, .0); s.dz = -.3; ac(s, .02, .02, .88, .58, hose=0); s.dz = 0
@part('dish', .9, .9, 64)
def f(s): s.rect('acw', 0, 0, .9, .9, 0, col=(.9, .9, .9)); s.disc('acw', .45, .45, .36, .02, 24, col=(.95, .95, .95)); s.box('dark', .40, .40, .02, .50, .50, .1)

def mosaic(s, m):
    s.fix = (0, 0); s.rect(m, 0, 0, 12, 11.6); s.fix = None
    for y in (2.9, 5.8, 8.7): s.box('gasket', 0, y - .012, -.02, 12, y + .012, .002, col=(2, 2, 2))
    for x in (3, 6, 9): s.box('gasket', x - .012, 0, -.02, x + .012, 11.6, .002, col=(2, 2, 2))
    s.drip(0, 12, 11.6, 2.5, .35)
part('mos_a', 12.0, 11.6, 40)(lambda s: mosaic(s, 'fit_ma'))
part('mos_b', 12.0, 11.6, 40)(lambda s: mosaic(s, 'fit_mb'))
@part('giri', 3.05, 2.9, 64)
def f(s): s.rect('giri2', 0, 0, 3.05, 2.9)

