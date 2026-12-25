"""Modules of the 'props' atlas: signs, posters, metal, wood and small parts of street furniture."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from house_lib import *

R = Reg('props', 2048, 6); mod = R.mod
def pic(name, key, w, h, smooth=.45, **k): MATS['fit_' + key] = Mat('sg_' + key, (w, h), smooth=smooth, bump=0, **k)
MATS.update(pmetal=Mat('PaintedMetal012', 1.6, smooth=.48, bump=.1, flat=.86, mean=(.72, .72, .71), paint=1.0), galv=Mat('Metal032', .8, smooth=.5, bump=.3, flat=.35, mean=(.40, .41, .42)), cast=Mat(None, tint=(.035, .038, .038), smooth=.42), castg=Mat(None, tint=(.03, .07, .05), smooth=.42),
            slatw=Mat('Planks023A', 1.6, smooth=.35, bump=.6, flat=.15, mean=(.34, .19, .09)), polec=Mat('Concrete034', 1.5, smooth=.15, bump=.8, mean=(.38, .37, .34)), granite=Mat('Granite002B', 1.2, smooth=.45, bump=.3, mean=(.36, .35, .34)), graniteb=Mat('Granite001B', 1.2, smooth=.4, bump=.3, mean=(.38, .30, .25)),
            plastic=Mat('Plaster001', 1.0, smooth=.42, bump=.25, flat=.8, mean=(.05, .17, .08)), tin=Mat('PaintedMetal012', 2.4, smooth=.35, bump=.2, flat=.45, mean=(.60, .60, .58), paint=1.0), soil=Mat('Ground037', 1.0, smooth=.05, bump=1, mean=(.10, .07, .05)))
for k_, w_, h_ in (('cross', .7, .7), ('speed', .7, .7), ('noentry', .7, .7), ('yield_', .8, .8), ('bb1', 6.2, 3.0), ('bb2', 6.2, 3.0), ('bb3', 6.2, 3.0), ('bb4', 6.2, 3.0), ('route', .5, .87), ('ad0', 1.2, 1.8), ('ad1', 1.2, 1.8), ('s_stop', 4.6, .51)): pic(k_, k_, w_, h_, .55 if w_ < 1 else .35)

for k_, w_, h_ in (('aksiya', .65, .75), ('ochiq', .56, .32), ('menyu', .54, .81), ('film', 1.55, .22), ('chiq', .60, .17), ('yopiq', .56, .32)): pic('', 'p_' + k_, w_, h_, .4)
def leaflet(s, key, x, y, z=-.135, w=None):
    m = MATS['fit_p_' + key]; o = s.fix; s.fix = (-x, -y); s.rect('fit_p_' + key, x, y, x + m.size[0], y + m.size[1], z); s.fix = o


def flatpic(name, key, w, h, ppm, z=0):
    def f(s): s.fix = (0, 0); s.rect('fit_' + key, 0, 0, w, h, z); s.fix = None
    mod(name, w, h, ppm)(f)
for n_, k_, w_, h_, p_ in (('cross', 'cross', .7, .7, 200), ('speed', 'speed', .7, .7, 200), ('noentry', 'noentry', .7, .7, 200), ('yield', 'yield_', .8, .8, 180), ('route', 'route', .5, .87, 200), ('ad0', 'ad0', 1.2, 1.8, 110), ('ad1', 'ad1', 1.2, 1.8, 110), ('stop', 's_stop', 4.6, .51, 80)): flatpic(n_, k_, w_, h_, p_)
for i in (1, 2, 3, 4):
    def f(s, i=i):
        s.fix = (0, 0); s.rect(f'fit_bb{i}', 0, 0, 6.2, 3.0); s.fix = None
        for x in (1.55, 3.1, 4.65): s.box('gasket', x - .006, 0, -.01, x + .006, 3.0, .001, col=(4, 4, 4))
        frame(s, 'galv', 0, 0, 6.2, 3.0, .05, .08, .08); s.drip(0, 6.2, 2.95, 1.2, .25)
    mod(f'bb{i}', 6.2, 3.0, 62)(f)

@mod('paint', 1, 1, 128)
def f(s): s.rect('pmetal', 0, 0, 1, 1)
@mod('galv', 1, 1, 128)
def f(s): s.rect('galv', 0, 0, 1, 1)
@mod('cast', .5, .5, 128)
def f(s): s.rect('cast', 0, 0, .5, .5)
@mod('castg', .5, .5, 128)
def f(s): s.rect('castg', 0, 0, .5, .5)
@mod('conc', 1, 2, 110)
def f(s): s.rect('polec', 0, 0, 1, 2)
@mod('granite', 1.5, 1.5, 110)
def f(s):
    for i in range(2):
        for j in range(3): s.box('granite', i * .75 + .004, j * .5 + .004, -.05, i * .75 + .746, j * .5 + .496, 0, col=(s.rnd.uniform(.88, 1.08),) * 3)
@mod('wood', 1.9, .5, 110)
def f(s):
    for j in range(5): s.box('slatw', 0, j * .1 + .008, -.04, 1.9, j * .1 + .092, 0, col=(s.rnd.uniform(.8, 1.15),) * 3)
    s.rect('black', 0, 0, 1.9, .5, -.05)
@mod('rust', .5, .5, 128)
def f(s): s.rect('rust', 0, 0, .5, .5)
@mod('soil', 1, 1, 96)
def f(s): s.rect('soil', 0, 0, 1, 1)
@mod('tin', 3.0, 1.8, 72)
def f(s): corrugated(s, 'tin', 0, 0, 3.0, 1.8, 0, .15, .014); [s.box('galv', 0, y, 0, 3, y + .05, .03) for y in (.1, 1.6)]
@mod('wbeam', 4.0, .33, 80)
def f(s):
    y = np.array([0, .02, .06, .10, .135, .165, .195, .23, .27, .31, .33]); z = np.array([0, .02, .08, .08, .02, .0, .02, .08, .08, .02, 0]); s.sheetgrid('galv', np.linspace(0, 4, 9)[None, :], y[:, None], z[:, None])
    for x in (.1, 1.0, 2.0, 3.0, 3.9): s.disc('cast', x, .165, .018, .012, 10, col=(4, 4, 4))
    s.box('galv', 0, 0, 0, .004, .33, .085, col=(.4, .4, .4)); s.drip(0, 4, .33, .3, .35)
@mod('refl', .1, .3, 200)
def f(s): s.box('cloth', 0, 0, -.02, .1, .3, 0, col=(.75, .05, .03))

# ---- traffic light parts ----
@mod('sig3', .36, 1.02, 240)
def f(s):
    s.box('cast', .0, .0, -.05, .36, 1.02, 0)
    for i in range(3): y = .17 + i * .34; s.box('cast', .02, y - .158, 0, .34, y + .158, .012, col=(1.5, 1.5, 1.5)); ring(s, 'cast', .18, y, .128, .02, .014, seg=28, col=(1.2, 1.2, 1.2)); s.disc('black', .18, y, .125, .014, 28)
@mod('sig2', .30, .62, 240)
def f(s):
    s.box('cast', .0, .0, -.05, .30, .62, 0)
    for i in range(2): y = .155 + i * .31; s.box('cast', .015, y - .145, 0, .285, y + .145, .012, col=(1.5, 1.5, 1.5)); ring(s, 'cast', .15, y, .108, .02, .012, seg=24, col=(1.2, 1.2, 1.2)); s.disc('black', .15, y, .105, .014, 24)
@mod('hatch', .22, .7, 200)
def f(s): s.rect('pmetal', 0, 0, .22, .7); s.box('pmetal', .04, .12, -.02, .18, .58, .006); frame(s, 'gasket', .035, .115, .185, .585, .001, .005, .01); s.disc('cast', .11, .35, .012, .01, 10)
@mod('led', .30, .72, 200)
def f(s):
    s.box('galv', 0, 0, -.05, .30, .72, 0); s.box('cloth', .04, .08, 0, .26, .64, .004, col=(.80, .80, .74))
    for i in range(4):
        for j in range(10): s.box('cloth', .058 + i * .05, .10 + j * .053, .004, .088 + i * .05, .133 + j * .053, .008, col=(1.0, .98, .86))

# ---- bins ----
@mod('contf', 1.20, 1.30, 120)
def f(s):
    s.box('plastic', 0, .10, -.05, 1.2, 1.18, 0); [s.box('plastic', x, .16, 0, x + .05, 1.04, .02) for x in np.linspace(.08, 1.07, 6)]; s.box('plastic', 0, 1.04, -.05, 1.2, 1.18, .035); s.box('plastic', 0, 1.18, -.05, 1.2, 1.30, .02, col=(.8, .8, .8)); s.box('black', 0, 0, -.1, 1.2, .10, -.04)
    for x in (.12, 1.08): s.disc('black', x, .08, .08, .01, 14); s.disc('galv', x, .08, .03, .015, 10)
    leaflet(s, 'chiq', .30, .62, .024); s.box('plastic', .28, .60, 0, .92, .81, .022); s.drip(0, 1.2, 1.04, .7, .55); s.drip(.42, .78, .5, .5, .3)
@mod('conts', .95, 1.30, 120)
def f(s): s.box('plastic', 0, .10, -.05, .95, 1.18, 0); [s.box('plastic', x, .2, 0, x + .05, 1.0, .015) for x in (.2, .45, .7)]; s.box('plastic', 0, 1.18, -.05, .95, 1.3, .01, col=(.8, .8, .8)); s.box('black', 0, 0, -.1, .95, .1, -.04); s.drip(0, .95, 1.1, .8, .5)
@mod('contt', 1.20, .95, 100)
def f(s): s.rect('plastic', 0, 0, 1.2, .95); [s.box('plastic', x, .05, 0, x + .03, .9, .02) for x in np.linspace(.1, 1.07, 5)]
@mod('urn', .9, .85, 150)
def f(s):
    s.rect('castg', 0, 0, .9, .85, 0, col=(1.4, 1.4, 1.4)); [s.box('castg', x, .06, 0, x + .03, .74, .012, col=(1.8, 1.8, 1.8)) for x in np.arange(.02, .9, .075)]; s.box('castg', 0, .74, 0, .9, .82, .02, col=(1.6, 1.6, 1.6)); s.box('castg', 0, 0, 0, .9, .05, .02)
@mod('bag', .5, .4, 100)
def f(s): s.rect('black', 0, 0, .5, .4, col=(3, 3, 3.4))

# ==== shops ====================================================================================
SF, SH = 3.0, 3.1
MATS.update(ybrick=Mat('Bricks105', 2.2, smooth=.15, bump=.8, flat=.2, mean=(.52, .40, .24), paint=.8, sat=.8), stucco=Mat('PaintedPlaster017', 2.6, smooth=.12, bump=.8, flat=.3, mean=(.70, .69, .66), paint=1.0), clay=Mat('clay_plaster', 2.4, smooth=.06, bump=1.0, mean=(.40, .29, .18), sat=.8), carved=Mat('Planks012', .9, smooth=.35, bump=.5, flat=.25, mean=(.24, .11, .045)), carvedl=Mat('Planks012', .9, smooth=.35, bump=.5, flat=.35, mean=(.40, .22, .10)),
            gate=Mat('PaintedMetal012', 2.6, smooth=.5, bump=.1, flat=.85, mean=(.70, .70, .69), paint=1.0), goldm=Mat(None, tint=(.52, .36, .12), smooth=.6), proof=Mat('box_profile_metal_sheet', 2.0, smooth=.45, bump=.8, flat=.3, mean=(.62, .62, .61), paint=1.0, sat=0), pave=Mat('PavingStones138', 2.0, smooth=.2, bump=.6, flat=.2, mean=(.36, .33, .30)), yard=Mat('Concrete034', 3.0, smooth=.2, bump=.6, flat=.1, mean=(.40, .385, .355)),
            alu=Mat(None, tint=(.46, .47, .48), smooth=.55), alud=Mat(None, tint=(.10, .105, .115), smooth=.5), aluw=Mat(None, tint=(.72, .72, .71), smooth=.45), lampw=Mat(None, tint=(1.0, .95, .84), smooth=.3), rubber=Mat('Concrete042A', .6, smooth=.25, bump=.6, flat=.6, mean=(.022, .022, .023)), siding=Mat('WoodSiding009', 2.0, smooth=.3, bump=.5, flat=.5, mean=(.66, .64, .58), paint=1.0))
for k_ in ('oziq', 'dori', 'non', 'osh', 'choy', 'avto', 'tel', 'kiyim', 'qurilish', 'somsa', 'ovchi', 'avtos', 'patrul', 'shifo'): pic('', 's_' + k_, 6.0, 1.03, .4)
for k_, w_, h_ in (('super', 12.0, 1.97), ('kiosk', 3.2, .42), ('fuel', 9.0, 1.5), ('metro', 3.4, .6)): pic('', 's_' + k_, w_, h_, .4)
PROD = [L(200, 50, 40), L(230, 180, 50), L(60, 130, 70), L(50, 90, 160), L(232, 228, 216), L(214, 110, 40), L(150, 60, 110), L(120, 80, 50), L(90, 170, 180)]


def shelves(s, x0, y0, x1, y1, z, rows=4, pw=.11, cols=PROD):
    """Goods on shelves behind the glass: the same thing stands three to seven times next to each other, as in a real shop."""
    s.rect('room_d' if 'room_d' in MATS else 'room', x0, y0, x1, y1, z - .35); h = (y1 - y0) / rows; r = s.rnd
    for j in range(rows):
        y = y0 + j * h; s.box('wood_white', x0, y - .03, z - .35, x1, y, z); s.rect('cloth', x0, y - .028, x1, y - .004, z + .004, col=r.choice([(.62, .60, .52), (.50, .10, .06), (.55, .42, .10)])); x = x0 + .02
        while x < x1 - pw:
            kind = r.choice(['box', 'box', 'bottle', 'bottle', 'tin', 'bag']); c = r.choice(cols); c2 = r.choice(cols + [L(236, 232, 220)] * 4); k = r.uniform(.55, .95); c = tuple(q * k for q in c); c2 = tuple(q * k for q in c2)
            w = pw * dict(box=r.uniform(.8, 1.45), bottle=.62, tin=.62, bag=r.uniform(1.0, 1.4))[kind]; hh = h * dict(box=r.uniform(.45, .85), bottle=r.uniform(.70, .88), tin=.34, bag=r.uniform(.5, .72))[kind]
            for _ in range(r.randint(3, 7)):
                if x > x1 - w: break
                g = .92 + r.random() * .16; cc = tuple(q * g for q in c); d = z - .04 - r.random() * .07; e = x + w * .93
                if kind == 'bottle': s.box('cloth', x, y, z - .3, e, y + hh * .66, d, col=cc); s.box('cloth', x + w * .28, y + hh * .66, z - .3, x + w * .65, y + hh * .92, d - .02, col=cc); s.box('cloth', x + w * .26, y + hh * .92, z - .3, x + w * .67, y + hh, d - .02, col=c2); s.rect('cloth', x, y + hh * .20, e, y + hh * .48, d + .003, col=c2)
                elif kind == 'tin': [(s.box('cloth', x, y + q * hh * 1.03, z - .3, e, y + q * hh * 1.03 + hh, d, col=cc), s.rect('cloth', x, y + q * hh * 1.03 + hh * .3, e, y + q * hh * 1.03 + hh * .72, d + .003, col=c2)) for q in (0, 1)]
                else: s.box('cloth', x, y, z - .3, e, y + hh, d, col=cc); s.rect('cloth', x + (w * .12 if kind == 'bag' else 0), y + hh * .52, e - (w * .12 if kind == 'bag' else 0), y + hh * (.80 if kind == 'bag' else .70), d + .003, col=c2)
                x += w
            if r.random() < .25: x += r.uniform(.03, .12)


def front_glass(s, x0, x1, door=None, y0=.35, y1=2.65, m='alu', z=-.12, trans=2.15):
    """Aluminium shop window with an optional door (x position of its left edge)."""
    parts = []; w = x1 - x0
    if door is None: n = max(1, round(w / 1.4)); parts = [(x0 + w * i / n, y0, x0 + w * (i + 1) / n, y1) for i in range(n)]
    else:
        if door - x0 > .3: parts.append((x0, y0, door, y1))
        parts.append((door, .06, door + .95, trans)); parts.append((door, trans, door + .95, y1))
        if x1 - door - .95 > .3: parts.append((door + .95, y0, x1, y1))
    for a, b, c, d in parts: frame(s, m, a, b, c, d, z, .06, .08); pane(s, a + .06, b + .06, c - .06, d - .06, z - .03)
    if door is not None: s.box('steel', door + .80, .9, z, door + .84, 1.3, z + .05); None
    return parts


def shop_base(s, mat, holes, plinth='granite'):
    s.wall(mat, 0, 0, SF, SH, holes, deep=.25)
    if plinth: [s.box(plinth, a, 0, -.05, b, .30, .03) for a, b in (((0, holes[0][0]), (holes[-1][2], SF)) if holes else ((0, SF),)) if b - a > .02]

@mod('sf_1', SF, SH, 84)
def f(s):
    h = (.12, .06, 2.88, 2.75); shop_base(s, 'stucco', [h]); s.box('stucco', .12, .06, -.2, 1.55, .5, -.06); front_glass(s, .12, 2.88, 1.75, .5, 2.75); shelves(s, .2, .5, 2.8, 2.35, -.75, 5, .10); room(s, .2, .3, 2.8, 2.6, -.2, 2)
    leaflet(s, 'aksiya', .28, 1.05); leaflet(s, 'ochiq', 1.95, 1.62, -.125); [s.box('lampw' if 'lampw' in MATS else 'wood_white', x, 2.55, -.9, x + .9, 2.60, -.8) for x in (.4, 1.7)]
@mod('sf_2', SF, SH, 84)
def f(s): h = (.12, .45, 2.88, 2.75); shop_base(s, 'stucco', [h]); front_glass(s, .12, 2.88, None, .45, 2.75); shelves(s, .2, .45, 2.8, 2.2, -.55, 4, .13); room(s, .2, .5, 2.8, 2.6, -.2, 2); s.box('stucco', .12, .40, -.1, 2.88, .47, .05); s.rect('cloth', .20, .53, 1.42, .86, -.135, col=L(30, 110, 70)); s.rect('cloth', .20, .86, 1.42, .90, -.135, col=L(236, 214, 120))
@mod('sf_6', SF, SH, 84)
def f(s):
    # food place: dark frames, warm room with set tables, film with the dishes on the glass
    h = (.12, .06, 2.88, 2.75); shop_base(s, 'stucco', [h]); s.box('stucco', .12, .06, -.2, 1.65, .5, -.06); front_glass(s, .12, 2.88, 1.80, .5, 2.75, 'carved' if 'carved' in MATS else 'cast'); s.rect('cloth', -.3, .0, 3.3, 3.2, -2.3, col=L(150, 104, 66)); room(s, .2, .2, 2.8, 2.6, -.2, 2.2)
    for x, z in ((.55, -.8), (1.25, -1.2), (2.35, -1.5)):
        s.box('cloth', x - .32, .92, z - .5, x + .32, .97, z, col=(.72, .70, .64)); s.box('cloth', x - .32, .70, z - .02, x + .32, .92, z, col=L(150, 40, 40)); s.box('carved', x - .05, .1, z - .3, x + .05, .92, z - .2)
        [s.box('carved', x + q * .46 - .03, .1, z - .4, x + q * .46 + .03, 1.25, z - .05) for q in (-1, 1)]; s.box('cloth', x - .07, .97, z - .2, x + .07, 1.10, z - .1, col=L(230, 234, 240)); s.disc('cloth', x, 2.12, .13, z - .15, 14, col=(1.0, .80, .45)); s.box('carved', x - .008, 2.2, z - .16, x + .008, 2.9, z - .15)
    [s.poly('cloth', [(a, .55), (b, .55), (c, 2.7), (d, 2.7)], -.30, -.27, col=L(150, 44, 40)) for a, b, c, d in ((.20, .34, .58, .20), (1.44, 1.56, 1.56, 1.18))]
    leaflet(s, 'film', .185, .60); leaflet(s, 'menyu', 2.02, .96, -.125); leaflet(s, 'ochiq', .30, 2.18)
@mod('sf_3', SF, SH, 80)
def f(s):
    # clothes: two dummies in the window, a rail with things on hangers behind them
    h = (.12, .06, 2.88, 2.75); shop_base(s, 'stucco', [h]); s.box('stucco', 1.3, .06, -.2, 2.88, .4, -.06); front_glass(s, .12, 2.88, .30, .4, 2.75, 'cast'); s.rect('cloth', -.3, .0, 3.3, 3.2, -2.35, col=L(196, 180, 158)); room(s, .2, .2, 2.8, 2.6, -.2, 2.25)
    cl = [L(150, 50, 56), L(50, 70, 116), L(206, 190, 160), L(52, 52, 58), L(100, 124, 104), L(188, 120, 80), L(224, 220, 210), L(90, 60, 100)]; s.bar('steel', (.2, 1.92, -1.5), (2.85, 1.92, -1.5), .016)
    x = .3
    while x < 2.8: w = s.rnd.uniform(.05, .09); ln = s.rnd.uniform(.65, 1.05); s.poly('cloth', [(x, 1.88 - ln), (x + w, 1.88 - ln), (x + w, 1.80), (x + w * .5, 1.88), (x, 1.80)], -1.62, -1.36 - s.rnd.random() * .1, col=s.rnd.choice(cl)); x += w + .012
    for x, c, c2, sk in ((1.72, L(170, 46, 60), L(170, 46, 60), True), (2.42, L(48, 66, 110), L(96, 92, 88), False)):
        k = L(226, 206, 186); z = -.55; s.disc('cloth', x, 2.10, .075, z + .03, 16, col=k); s.box('cloth', x - .03, 1.96, z - .05, x + .03, 2.05, z, col=k)
        s.poly('cloth', [(x - .13, 1.36), (x + .13, 1.36), (x + .19, 1.90), (x + .07, 1.98), (x - .07, 1.98), (x - .19, 1.90)], z - .12, z + .02, col=c); [s.poly('cloth', [(x + q * .20 - .035, 1.40), (x + q * .20 + .035, 1.40), (x + q * .19 + .035, 1.90), (x + q * .19 - .035, 1.90)], z - .08, z, col=c) for q in (-1, 1)]; [s.box('cloth', x + q * .20 - .025, 1.26, z - .06, x + q * .20 + .025, 1.40, z - .02, col=k) for q in (-1, 1)]
        if sk: s.poly('cloth', [(x - .25, .78), (x + .25, .78), (x + .13, 1.37), (x - .13, 1.37)], z - .14, z + .03, col=c2); [s.box('cloth', x + q * .07 - .035, .42, z - .06, x + q * .07 + .035, .80, z - .01, col=k) for q in (-1, 1)]
        else: [s.box('cloth', x + q * .075 - .065, .44, z - .1, x + q * .075 + .065, 1.38, z, col=c2) for q in (-1, 1)]
    leaflet(s, 'ochiq', .45, 1.60, -.125, 0)
@mod('sf_4', SF, SH, 66)
def f(s):
    h = (.15, .06, 2.85, 2.75); shop_base(s, 'stucco', [h])
    for j in range(24): s.box('sheetm', .15, .06 + j * .112, -.12, 2.85, .06 + j * .112 + .104, -.05 - .02 * (j % 2), col=(.72, .74, .76))
    s.box('alu' if 'alu' in MATS else 'steel', .10, .06, -.12, .17, 2.75, .02); s.box('steel', 2.83, .06, -.12, 2.90, 2.75, .02); s.box('steel', 1.35, .12, -.05, 1.65, .18, .0); s.drip(.2, 2.8, 2.7, 1.8, .35)
@mod('sf_5', SF, SH, 80)
def f(s):
    h = (.12, .06, 2.88, 2.75); shop_base(s, 'tilew', [h], None); s.box('pvc', .12, .06, -.2, 1.55, .7, -.06); front_glass(s, .12, 2.88, 1.75, .7, 2.75, 'pvc'); shelves(s, .2, .6, 2.8, 2.5, -.6, 5, .07, [(.7, .7, .68), L(120, 170, 200), L(230, 230, 224), L(90, 160, 110), L(220, 190, 190)]); room(s, .2, .3, 2.8, 2.6, -.2, 2)
    s.rect('cloth', .50, 1.35, .72, 2.01, -.135, col=L(20, 150, 80)); s.rect('cloth', .28, 1.57, .50, 1.79, -.135, col=L(20, 150, 80)); s.rect('cloth', .72, 1.57, .94, 1.79, -.135, col=L(20, 150, 80)); leaflet(s, 'ochiq', 1.94, 1.60, -.125)
@mod('sf_w', SF, SH, 56)
def f(s): shop_base(s, 'stucco', [], 'granite')
@mod('sf_b', SF, SH, 60)
def f(s): s.wall('ybrick', 0, 0, SF, SH); s.box('conc', 0, 0, -.05, SF, .25, .03)
@mod('sf_u', SF, SH, 72)
def f(s): h = (.6, .9, 2.4, 2.4); s.wall('stucco', 0, 0, SF, SH, [h]); window(s, *h, 'pvc2', ('blind',)); s.box('trim', .5, .78, -.1, 2.5, .88, .06); ac(s, 1.9, .12, .8, .52)
@mod('sf_door', 1.5, 2.7, 80)
def f(s): h = (.25, 0, 1.25, 2.2); s.wall('stucco', 0, 0, 1.5, 2.7, [h], deep=.2); steel_door(s, *h, -.12, L(110, 112, 116), intercom=False); s.box('dark', .3, 2.4, 0, 1.2, 2.46, .3)
for k_ in ('oziq', 'dori', 'non', 'osh', 'choy', 'avto', 'tel', 'kiyim', 'qurilish', 'somsa', 'ovchi', 'avtos', 'patrul', 'shifo'): flatpic('s_' + k_, 's_' + k_, 6.0, 1.03, 56)
flatpic('yopiq', 'p_yopiq', .56, .32, 110)

# ==== hunting shop, car showroom, patrol post, clinic =============================================
def rifle(s, x, y, z, k=1.0, wood=(1, 1, 1), scope=True, double=False):
    """Hunting rifle or shotgun standing upright in a rack: wooden stock below, barrel up."""
    X, Y = (lambda v: x + v * k), (lambda v: y + v * k)
    s.poly('carvedl', [(X(-.075), Y(.0)), (X(.050), Y(.015)), (X(.045), Y(.16)), (X(.022), Y(.33)), (X(.026), Y(.44)), (X(-.026), Y(.44)), (X(-.030), Y(.33)), (X(-.052), Y(.18))], z - .035, z, col=wood); s.box('rubber', X(-.076), Y(-.012), z - .036, X(.051), Y(.016), z + .001)
    s.box('cast', X(-.026), Y(.42), z - .03, X(.026), Y(.62), z + .004, col=(3.4, 3.4, 3.6)); s.box('cast', X(.026), Y(.44), z - .012, X(.052), Y(.455), z, col=(2, 2, 2)); s.box('cast', X(.045), Y(.44), z - .012, X(.055), Y(.52), z, col=(2, 2, 2)); s.poly('carvedl', [(X(-.024), Y(.62)), (X(.024), Y(.62)), (X(.018), Y(.86)), (X(-.018), Y(.86))], z - .03, z + .002, col=wood)
    [s.bar('cast', (X(q), Y(.62), z + .004), (X(q), Y(1.20), z + .004), .0125 * k, 6, col=(4.6, 4.6, 5.0)) for q in ((-.013, .013) if double else (0,))]
    if scope: s.bar('cast', (X(-.046), Y(.46), z + .01), (X(-.046), Y(.70), z + .01), .017 * k, 8, col=(1.2, 1.2, 1.2)); [s.bar('cast', (X(-.046), Y(a), z + .01), (X(-.046), Y(b), z + .01), .023 * k, 8, col=(1.4, 1.4, 1.4)) for a, b in ((.44, .50), (.66, .72))]


@mod('sf_7', SF, SH, 84)
def f(s):
    # closed hunting shop: rifles in a rack, antlers above, boots and a flask below, steel bars in front of the glass
    h = (.15, .50, 2.85, 2.72); s.wall('stucco', 0, 0, SF, SH, [h], deep=.25); s.box('conc', 0, 0, -.05, SF, .32, .04); frame(s, 'carved', .06, .41, 2.94, 2.81, .045, .10, .10)
    s.rect('cloth', -.4, 0, 3.4, 3.2, -.95, col=L(92, 106, 82)); [s.box('slatw', x, .3, -.95, x + .10, 2.9, -.93, col=(.9, .8, .7)) for x in (.16, 2.74)]; s.box('slatw', .16, 1.94, -.95, 2.84, 2.02, -.92, col=(.9, .8, .7))
    [s.faces('slatw', [q], [[(0, 0), (.8, 0), (.8, 2.6), (0, 2.6)]], col=(.7, .66, .6)) for q in ([(-.1, .3, -.95), (-.1, .3, -.2), (-.1, 2.9, -.2), (-.1, 2.9, -.95)], [(3.1, .3, -.2), (3.1, .3, -.95), (3.1, 2.9, -.95), (3.1, 2.9, -.2)])]
    for y in (.98, 1.62): s.box('carved', .28, y, -.80, 2.72, y + .075, -.62, col=(1.15, 1.1, 1.05))
    for x in (.28, 2.66): s.box('carved', x, .74, -.80, x + .06, 1.84, -.60)
    s.box('carved', .18, .68, -.90, 2.82, .75, -.45, col=(1.3, 1.2, 1.1)); s.rect('cloth', .22, .69, 2.78, .735, -.448, col=L(120, 96, 52))
    for x, sc, db, wd in ((.47, 1, 0, (1.2, 1.0, .8)), (.84, 0, 1, (1.55, 1.15, .85)), (1.21, 1, 0, (1.0, .85, .7)), (1.79, 0, 1, (1.4, 1.05, .8)), (2.16, 1, 0, (1.6, 1.25, .9)), (2.53, 0, 1, (1.15, .95, .8))): rifle(s, x, .755, -.60, 1.06, wd, bool(sc), bool(db))
    bone = L(214, 196, 160)                                                  # trophy
    s.poly('carved', [(1.36, 2.12), (1.5, 2.02), (1.64, 2.12), (1.66, 2.34), (1.34, 2.34)], -.94, -.88, col=(1.3, 1.1, 1.0))
    for q in (-1, 1):
        P = lambda x, y: (1.5 + q * x, 2.30 + y, -.86); s.path('cloth', [P(.03, -.06), P(.07, .02), P(.22, .06), P(.38, .15), P(.44, .28)], .017, 6, col=bone); s.path('cloth', [P(.07, .02), P(.08, .15)], .012, 6, col=bone); s.path('cloth', [P(.22, .06), P(.22, .22)], .013, 6, col=bone); s.path('cloth', [P(.36, .14), P(.33, .30)], .012, 6, col=bone)
    for x, c in ((.42, L(74, 66, 44)), (.66, L(74, 66, 44))): s.poly('cloth', [(x - .10, .505), (x + .10, .505), (x + .10, .56), (x + .04, .60), (x + .035, .67), (x - .07, .67), (x - .08, .56)], -.42, -.30, col=c)
    s.box('cloth', 1.02, .505, -.42, 1.13, .67, -.32, col=L(52, 84, 56)); s.box('steel', 1.035, .665, -.41, 1.115, .69, -.33); [s.box('cloth', 1.34, .505 + j * .055, -.45, 1.86, .555 + j * .055, -.28, col=c) for j, c in enumerate((L(92, 96, 60), L(110, 92, 58), L(70, 82, 52)))]
    s.box('cloth', 2.06, .505, -.42, 2.30, .62, -.30, col=L(60, 60, 56)); [s.disc('cloth', x, .565, .05, -.295, 12, col=L(24, 26, 30)) for x in (2.12, 2.24)]; s.box('cloth', 2.46, .505, -.42, 2.72, .66, -.30, col=L(150, 62, 34)); s.rect('cloth', 2.49, .55, 2.69, .60, -.298, col=L(232, 216, 170))
    frame(s, 'carved', *h, -.14, .055, .06); s.box('carved', 1.47, .50, -.20, 1.53, 2.72, -.14); pane(s, .205, .555, 1.47, 2.665, -.17); pane(s, 1.53, .555, 2.795, 2.665, -.17)
    for x in np.arange(.15, 2.86, .27): s.bar('cast', (x, .48, -.03), (x, 2.74, -.03), .0095, 6, col=(1.5, 1.5, 1.5))
    for y in (.62, 2.10): s.bar('cast', (.12, y, -.035), (2.88, y, -.035), .0105, 6, col=(1.5, 1.5, 1.5))


KEY = (.80, .02, .80)                                                        # car body: turned into the paint mask by fixes()
def show_car(s, x, y, z):
    """Plain modern saloon seen from the side, 4.5 m, nose to the right."""
    P = lambda *q: [(x + a, y + b) for a, b in q]; K = lambda v: tuple(c * v for c in KEY)
    s.poly('cloth', P((.12, .30), (4.38, .28), (4.50, .42), (4.49, .60), (4.36, .72), (3.60, .86), (2.2, .92), (.60, .98), (.10, .97), (.01, .84), (.02, .46)), z - 1.6, z, col=K(.82)); s.poly('cloth', P((.62, .94), (3.42, .86), (2.72, 1.33), (2.36, 1.42), (1.46, 1.43), (1.02, 1.28)), z - 1.45, z - .10, col=K(1.0))
    s.poly('cloth', P((.04, .74), (4.44, .60), (4.36, .72), (3.60, .86), (2.2, .92), (.60, .98), (.10, .97), (.02, .86)), z - .3, z + .02, col=K(1.12)); s.poly('cloth', P((.60, .30), (3.98, .28), (3.98, .36), (.60, .39)), z - .3, z + .012, col=L(34, 35, 38))
    for g in (((1.98, .95), (3.16, .92), (2.60, 1.29), (2.30, 1.355), (1.98, 1.36)), ((.98, .98), (1.90, .955), (1.90, 1.36), (1.50, 1.36), (1.22, 1.26))): s.poly('cloth', P(*g), z - .2, z - .085, col=L(44, 52, 60))
    for cx in (.90, 3.60):
        s.disc('cloth', x + cx, y + .345, .40, z + .022, 28, col=L(18, 18, 20)); s.disc('rubber', x + cx, y + .33, .335, z + .04, 28); s.disc('steel', x + cx, y + .33, .225, z + .045, 24, col=(1.1, 1.1, 1.1)); s.disc('cloth', x + cx, y + .33, .19, z + .048, 24, col=L(60, 62, 66))
        for i in range(5): a = i * 1.2566 + .3; slat(s, 'steel', (x + cx, y + .33), (x + cx + math.cos(a) * .21, y + .33 + math.sin(a) * .21), .055, z + .046, z + .052)
    s.poly('cloth', P((4.10, .665), (4.47, .60), (4.43, .69), (4.16, .745)), z - .1, z + .03, col=L(232, 238, 242)); s.poly('cloth', P((.03, .80), (.30, .82), (.28, .90), (.05, .92)), z - .1, z + .03, col=L(170, 20, 18))
    for q in (1.94, .98 + 2.10): s.box('black', x + q, y + .42, z, x + q + .010, y + .90, z + .024)
    [s.box('steel', x + q, y + .78, z, x + q + .17, y + .80, z + .035) for q in (1.70, 2.80)]; s.poly('cloth', P((2.93, .93), (3.12, .93), (3.10, 1.03), (2.96, 1.03)), z, z + .10, col=K(.95))


@mod('av_g', 6.0, 4.2, 56)
def f(s):
    # showroom: high glass front, a car stands right behind it. The car takes the paint colour of the bay.
    s.rect('cloth', -.6, -.3, 6.6, 4.6, -3.4, col=(.70, .71, .72)); s.rect('cloth', -.6, 1.95, 6.6, 2.75, -3.38, col=L(214, 96, 34)); s.rect('cloth', -.6, 2.75, 6.6, 2.80, -3.37, col=(.9, .9, .9)); s.rect('cloth', -.6, -.3, 6.6, .10, -3.0, col=(.42, .42, .43))
    s.faces('cloth', [[(-.6, .10, -3.4), (6.6, .10, -3.4), (6.6, .06, -.15), (-.6, .06, -.15)]], [[(0, 0), (6, 0), (6, 3), (0, 3)]], col=(.60, .60, .60)); [s.box('lampw', x, 3.55, -2.6, x + 1.5, 3.62, -2.4) for x in (.4, 2.3, 4.2)]; [s.box('lampw', x, 3.86, -1.4, x + 1.5, 3.95, -1.2) for x in (.4, 2.3, 4.2)]
    s.box('cloth', 5.36, .10, -2.4, 5.70, .50, -2.0, col=(.85, .85, .84)); [s.poly('cloth', [(5.53, .48), (5.53 + a - .05, 1.1 + b), (5.53 + a + .02, 1.25 + b), (5.53 + a + .07, 1.05 + b)], -2.25, -2.2, col=L(52, 104, 48)) for a, b in ((-.26, .0), (-.14, .22), (.0, .34), (.13, .20), (.25, .02))]
    show_car(s, .62, .09, -.55)
    s.box('granite', 0, 0, -.12, 6.0, .10, .03)
    for a, b in ((0, 2.0), (2.0, 4.0), (4.0, 6.0)): [(frame(s, 'alud', a, y0, b, y1, -.02, .045, .10), pane(s, a + .045, y0 + .045, b - .045, y1 - .045, -.06)) for y0, y1 in ((.10, 3.05), (3.05, 4.2))]


@mod('gl_e', SF, SH, 66)
def f(s):
    # clean glass entrance with a double door
    h = (.12, .04, 2.88, 2.80); s.wall('stucco', 0, 0, SF, SH, [h], deep=.2); s.rect('cloth', -.4, 0, 3.4, 3.2, -2.6, col=(.62, .63, .62)); s.rect('cloth', -.4, 0, 3.4, .9, -2.55, col=(.44, .52, .50)); room(s, .2, .2, 2.8, 2.6, -.16, 2.4); [s.box('lampw', x, 2.50, -1.6, x + .8, 2.56, -1.4) for x in (.4, 1.75)]
    s.box('cloth', 1.75, .04, -2.0, 2.75, 1.05, -1.6, col=(.80, .80, .78)); s.box('carvedl', 1.70, 1.05, -2.05, 2.80, 1.11, -1.55)
    for a, b, c, d in ((.12, .04, .58, 2.18), (2.42, .04, 2.88, 2.18), (.12, 2.18, 1.5, 2.80), (1.5, 2.18, 2.88, 2.80)): frame(s, 'aluw', a, b, c, d, -.10, .05, .08); pane(s, a + .05, b + .05, c - .05, d - .05, -.13)
    for a, b in ((.58, 1.50), (1.50, 2.42)): frame(s, 'aluw', a, .04, b, 2.18, -.09, .07, .07); pane(s, a + .07, .11, b - .07, 2.11, -.12); s.rect('cloth', a + .14, 1.36, b - .14, 1.42, -.115, col=(.82, .84, .84))
    [s.bar('steel', (x, .85, -.04), (x, 1.55, -.04), .016, 8) for x in (1.41, 1.59)]


@mod('gl', 1.5, 1.5, 60)
def f(s): s.rect('room_d', -.3, -.3, 1.8, 1.8, -.9, col=(1.3, 1.35, 1.4)); [s.box('cloth', -.1, y, -.30, 1.6, y + .030, -.27, col=(.62, .64, .66)) for y in np.arange(1.02, 1.5, .062)]; s.box('cloth', .15, -.1, -.8, .75, .28, -.5, col=(.20, .21, .23)); pane(s, 0, 0, 1.5, 1.5, -.01)
@mod('stripe', 3.0, .15, 66)
def f(s): [s.rect('cloth', i * .3, 0, i * .3 + .3, .15, 0, col=L(196, 30, 28) if i % 2 == 0 else L(238, 238, 234)) for i in range(10)]


def fixes(n, c, m):
    """Key colour of the showroom car: becomes light grey paint with a full paint mask, also behind the glass."""
    if n != 'av_g': return c, m
    hi = np.maximum(c[..., 0], c[..., 2]); k = np.clip((np.minimum(c[..., 0], c[..., 2]) - c[..., 1] * 1.05) / np.maximum(hi, 1e-4) * 1.35 - .12, 0, 1); g = np.clip(hi * 1.15, 0, .92)[..., None]; k3 = k[..., None]
    c = c * (1 - k3) + g * k3; spill = np.maximum(np.minimum(c[..., 0], c[..., 2]) - c[..., 1] * 1.04, 0); c[..., 0] -= spill; c[..., 2] -= spill; m[..., 0] = np.maximum(m[..., 0], k); return c, m

for k_, w_, h_, p_ in (('super', 12.0, 1.97, 40), ('kiosk', 3.2, .42, 80), ('fuel', 9.0, 1.5, 44), ('metro', 3.4, .6, 64)): flatpic('s_' + k_, 's_' + k_, w_, h_, p_)
def awn(c1, c2):
    def f(s):
        for i in range(12): s.rect('cloth', i * .25, 0, i * .25 + .25, 1.0, 0, col=c1 if i % 2 else c2)
        s.drip(0, 3, 1.0, .8, .25)
    return f
mod('awn_r', 3.0, 1.0, 40)(awn(L(190, 50, 44), (.72, .70, .64))); mod('awn_b', 3.0, 1.0, 40)(awn(L(50, 110, 150), (.72, .70, .64))); mod('awn_g', 3.0, 1.0, 40)(awn(L(70, 130, 80), L(236, 214, 150)))

@mod('sm_g', 5.0, 5.0, 64)
def f(s):
    for i in range(4): a = i * 1.25; frame(s, 'alud' if 'alud' in MATS else 'cast', a, .1, a + 1.25, 2.9, -.08, .06, .08); pane(s, a + .06, .16, a + 1.19, 2.84, -.11); frame(s, 'cast', a, 2.9, a + 1.25, 4.9, -.08, .06, .08); pane(s, a + .06, 2.96, a + 1.19, 4.84, -.11)
    room(s, .5, .6, 4.5, 4.4, -.2, 3.2); shelves(s, .1, .1, 4.9, 2.1, -1.6, 4, .14); [s.box('cloth', .6 + i * 1.3, 3.9, -1.5 - i * .3, 1.4 + i * 1.3, 3.95, -1.3 - i * .3, col=(2.4, 2.4, 2.2)) for i in range(3)]; s.rect('cloth', .35, .5, 1.0, 1.9, -.10, col=L(220, 50, 40)); s.rect('cloth', 3.9, .5, 4.6, 1.9, -.10, col=L(240, 200, 60)); s.box('granite', 0, 0, -.1, 5, .1, .03)
@mod('sm_e', 5.0, 5.0, 64)
def f(s):
    for a, b, c, d in ((0, .1, 1.2, 4.9), (3.8, .1, 5.0, 4.9), (1.2, 2.9, 3.8, 4.9), (1.2, .06, 2.5, 2.7), (2.5, .06, 3.8, 2.7)): frame(s, 'cast', a, b, c, d, -.08, .07, .08); pane(s, a + .07, b + .07, c - .07, d - .07, -.11)
    s.box('cast', 1.1, 2.68, -.1, 3.9, 2.92, .18); room(s, .5, .6, 4.5, 4.4, -.2, 3.2); shelves(s, .1, .1, 4.9, 1.9, -2.2, 4, .16); s.box('granite', 0, 0, -.1, 5, .06, .03)
@mod('sm_p', 5.0, 5.0, 40)
def f(s):
    for i in range(4):
        for j in range(5): s.box('siding', i * 1.25 + .01, j * 1.0 + .01, -.05, i * 1.25 + 1.24, j * 1.0 + .99, 0, col=(s.rnd.uniform(.96, 1.03),) * 3)
    s.rect('black', 0, 0, 5, 5, -.04)

# ==== mahalla houses, garage ====================================================================
@mod('mh_1', 3.0, 3.1, 80)
def f(s):
    h = (.85, .95, 2.15, 2.45); s.wall('stucco', 0, 0, 3.0, 3.1, [h]); window(s, *h, 'wbr2', ('tulle',), depth=.12, sill=None); frame(s, 'carved', .73, .83, 2.27, 2.57, .05, .13, .06); s.box('carved', .65, 2.57, 0, 2.35, 2.72, .10); s.box('carved', .65, .74, 0, 2.35, .83, .12)
    for sg in (0, 1):                                    # open shutters
        x = .23 if sg == 0 else 2.27; s.box('carvedl', x, .92, 0, x + .50, 2.48, .05); frame(s, 'carved', x, .92, x + .50, 2.48, .065, .07, .03); girih(s, 'carved', x + .08, 1.0, x + .42, 1.66, .12, 1, .018, .045, .058); girih(s, 'carved', x + .08, 1.74, x + .42, 2.40, .12, 1, .018, .045, .058)
@mod('mh_2', 3.0, 3.1, 80)
def f(s):
    h = (.70, .85, 2.30, 2.45); s.wall('stucco', 0, 0, 3.0, 3.1, [h]); window(s, *h, 'brnT', ('tulle', 'sides'), depth=.14, sill=None); frame(s, 'ybrick', .54, .69, 2.46, 2.61, .04, .15, .06); s.box('trim', .44, .60, 0, 2.56, .70, .12); s.box('trim', .48, 2.60, 0, 2.52, 2.70, .09)
@mod('mh_3', 3.0, 3.1, 80)
def f(s):
    h = (.62, .80, 2.38, 2.45); s.wall('stucco', 0, 0, 3.0, 3.1, [h]); window(s, *h, 'pvc3', ('tulle',), depth=.12, sill=None); s.box('trim', .50, .68, 0, 2.50, .80, .14); s.box('trim', .52, 2.45, 0, 2.48, 2.55, .06)
@mod('mh_c', 3.0, 3.1, 72)
def f(s):
    h = (1.0, 1.05, 2.0, 2.2); s.wall('clay', 0, 0, 3.0, 3.1, [h]); window(s, *h, 'blu2', ('half',), depth=.12, sill=None); frame(s, 'wood_blue', .90, .95, 2.10, 2.30, .02, .10, .05)
@mod('mh_b', 3.0, 3.1, 72)
def f(s): s.wall('stucco', 0, 0, 3.0, 3.1); s.box('conc', 0, 0, -.05, 3.0, .35, .04); s.drip(0, 3, 3.1, 1, .3)
@mod('mh_k', 3.0, 3.1, 72)
def f(s):
    s.wall('ybrick', 0, 0, 3.0, 3.1); [s.box('ybrick', 0, y, -.05, 3.0, y + .07, .035) for y in (2.55, 2.75, 2.98)]
    for i in range(12): s.box('ybrick', i * .25 + .04, 2.62, -.02, i * .25 + .17, 2.75, .03)
@mod('mh_cl', 3.0, 3.1, 72)
def f(s): s.wall('clay', 0, 0, 3.0, 3.1); s.drip(0, 3, 3.1, 1.2, .4)
def carved_leaf(s, x0, y0, x1, y1, z, m='carvedl', m2='carved'):
    s.box(m, x0, y0, z - .05, x1, y1, z); frame(s, m2, x0, y0, x1, y1, z + .025, .06, .03); h = y1 - y0
    for a, b, k_ in ((.05, .30, 1), (.34, .66, 0), (.70, .95, 1)): girih(s, m2, x0 + .09, y0 + h * a, x1 - .09, y0 + h * b, .16, k_, .020, z - .005, z + .012); frame(s, m2, x0 + .07, y0 + h * a - .02, x1 - .07, y0 + h * b + .02, z + .015, .025, .02)
@mod('mh_d', 1.8, 3.1, 90)
def f(s):
    h = (.30, .0, 1.50, 2.35); s.wall('stucco', 0, 0, 1.8, 3.1, [h], deep=.2); carved_leaf(s, .30, .02, .90, 2.35, -.10); carved_leaf(s, .90, .02, 1.50, 2.35, -.10); frame(s, 'carved', .18, -.1, 1.62, 2.47, .05, .12, .06); s.box('carved', .10, 2.47, 0, 1.70, 2.62, .10); s.disc('goldm', .84, 1.1, .035, -.06, 10); s.disc('goldm', .96, 1.1, .035, -.06, 10)
@mod('gate_1', 3.4, 2.7, 90)
def f(s):
    s.box('gate', 0, 0, -.05, 3.4, 2.7, 0); g = dict(col=(1, 1, 1))
    for x0 in (.0, 1.7): 
        frame(s, 'gate', x0 + .03, .05, x0 + 1.67, 2.65, .04, .07, .05); frame(s, 'gate', x0 + .16, .18, x0 + 1.54, 1.05, .03, .04, .03); frame(s, 'gate', x0 + .16, 1.17, x0 + 1.54, 2.52, .03, .04, .03); cx, cy = x0 + .85, 1.845
        for i in range(8): a = i * math.pi / 4; slat(s, 'goldm', (cx + math.cos(a) * .10, cy + math.sin(a) * .10), (cx + math.cos(a) * .36, cy + math.sin(a) * .36), .03, .03, .045); ring(s, 'goldm', cx + math.cos(a) * .26, cy + math.sin(a) * .26, .075, .04, .010, seg=10)
        ring(s, 'goldm', cx, cy, .42, .04, .014, seg=26); ring(s, 'goldm', cx, cy, .10, .04, .014, seg=14); s.disc('goldm', cx, cy, .06, .045, 12)
        for sx in (-1, 1):
            for sy in (-1, 1): ring(s, 'goldm', cx + sx * .50, cy + sy * .48, .10, .04, .010, seg=12); ring(s, 'goldm', cx + sx * .50, cy + sy * .48, .05, .04, .010, seg=8)
        for i in range(5): slat(s, 'gate', (x0 + .24 + i * .2, .24), (x0 + .24 + i * .2 + .42 if i < 5 else 0, .99), .025, .0, .02) if x0 + .24 + i * .2 + .42 < x0 + 1.52 else None
        for i in range(6): slat(s, 'gate', (x0 + .62 + i * .16, .24) if i < 6 else 0, (x0 + .20 + i * .16, .99), .025, .0, .018) if x0 + .62 + i * .16 < x0 + 1.52 else None
    s.box('cast', 1.685, .05, .0, 1.715, 2.65, .02); s.box('steel', 1.60, 1.0, .02, 1.66, 1.25, .08); s.box('steel', 1.74, 1.0, .02, 1.80, 1.25, .08); s.drip(0, 3.4, 2.6, 1.0, .18)
@mod('gate_2', 3.4, 2.7, 80)
def f(s):
    corrugated(s, 'gate', 0, 0, 3.4, 2.7, 0, .20, .018); [frame(s, 'gate', x, .03, x + 1.68, 2.67, .05, .08, .06) for x in (.01, 1.71)]; [s.box('gate', x + .05, 1.30, 0, x + 1.63, 1.38, .05) for x in (.01, 1.71)]; s.box('steel', 1.60, 1.0, .02, 1.66, 1.25, .08); s.drip(0, 3.4, 2.6, 1.0, .3)
@mod('wood_c', .5, 2.0, 110)
def f(s):
    s.rect('carved', 0, 0, .5, 2.0); [s.box('carvedl', 0, y, 0, .5, y + .05, .02) for y in (.04, .52, 1.46, 1.90)]
    for y in (.12, .60, .84, 1.08, 1.32, 1.56): girih(s, 'carvedl', 0, y, .5, y + .22, .125, 1, .014, 0, .012)
@mod('ceil', 2.0, 2.0, 80)
def f(s):
    s.rect('carved', 0, 0, 2, 2); girih(s, 'carvedl', 0, 0, 2, 2, .5, 1, .04, 0, .03); [s.disc('cloth', .25 + i * .5, .25 + j * .5, .07, .02, 12, col=L(36, 110, 140) if (i + j) % 2 else L(190, 120, 50)) for i in range(4) for j in range(4)]
@mod('wood_p', 2.0, 1.0, 90)
def f(s): [s.box('carvedl', 0, j * .125 + .006, -.02, 2.0, j * .125 + .119, 0, col=(s.rnd.uniform(.8, 1.15),) * 3) for j in range(8)]; s.rect('black', 0, 0, 2, 1, -.02)
for n_, m_, w_, k_ in (('stucco', 'stucco', 3.0, 64), ('ybrick', 'ybrick', 2.2, 80), ('clay', 'clay', 3.0, 56), ('proof', 'proof', 3.0, 64), ('slate', 'slate', 3.0, 56), ('pave', 'pave', 2.0, 72), ('roofb', 'bitumen', 3.0, 40), ('darkin', 'room_d', .5, 64)): mod(n_, w_, w_, k_)(lambda s, m_=m_, w_=w_: s.rect(m_, 0, 0, w_, w_))
@mod('yard', 3.5, 3.5, 64)
def f(s): s.rect('yard', 0, 0, 3.5, 3.5); [s.box('black', *q, -.01, *w_, .001) for q, w_ in (((0, 0), (3.5, .012)), ((0, 0), (.012, 3.5)))]
@mod('gfloor', 3.5, 6.4, 48)
def f(s):
    s.rect('yard', 0, 0, 3.5, 6.4, col=(.86, .86, .87))
    for x, y, r, a in ((1.7, 3.6, .34, .45), (1.9, 3.4, .20, .30), (1.55, 1.9, .16, .5), (2.1, 4.4, .12, .5)): s.disc('yard', x, y, r, .001, 18, col=(a, a, a)); s.disc('yard', x + .02, y + .03, r * .7, .002, 16, col=(a * .7, a * .7, a * .72))
    for x in (.98, 2.52): s.rect('yard', x - .11, .2, x + .11, 6.3, .0005, col=(.74, .74, .75))
@mod('shelf', 2.4, 1.9, 90)
def f(s):
    s.rect('stucco', 0, 0, 2.4, 1.9, -.45); [s.box('steel', x, 0, -.45, x + .04, 1.9, 0, col=(.6, .7, .9)) for x in (0, 1.18, 2.36)]
    for j in range(4):
        y = .10 + j * .45; s.box('steel', 0, y - .03, -.45, 2.4, y, 0, col=(.7, .8, 1)); x = .06
        while x < 2.2:
            w = s.rnd.uniform(.12, .42); h = s.rnd.uniform(.14, .36); c = s.rnd.choice([L(180, 140, 90), L(60, 64, 70), L(190, 50, 40), L(40, 90, 150), L(210, 190, 60), L(150, 150, 146), L(70, 110, 80)])
            if x + w < 2.34: s.box('cloth', x, y, -.40, x + w, y + h, -.04 - s.rnd.random() * .1, col=c); s.rect('cloth', x + w * .2, y + h * .35, x + w * .8, y + h * .65, -.035, col=(.65, .64, .6))
            x += w + s.rnd.uniform(.02, .10)
@mod('toolb', 2.0, 1.2, 110)
def f(s):
    s.box('wood', 0, 0, -.05, 2.0, 1.2, 0)
    for i in range(9): x = .14 + i * .13; L_ = .34 - i * .022; s.box('steel', x, .95 - L_, 0, x + .028, .95, .02); ring(s, 'steel', x + .014, .97, .028, .012, .010, seg=8); ring(s, 'steel', x + .014, .93 - L_, .024, .012, .010, seg=8)
    for i in range(4): x = 1.40 + i * .14; s.box('cloth', x - .02, .60, 0, x + .02, .78, .04, col=[L(200, 50, 40), L(220, 170, 40), L(40, 90, 160), L(50, 130, 70)][i]); s.box('steel', x - .006, .34, 0, x + .006, .60, .02)
    s.box('wood_brown', .20, .12, 0, .60, .15, .03); s.box('steel', .56, .08, 0, .70, .19, .05); s.box('cloth', 1.0, .08, 0, 1.36, .30, .06, col=L(190, 50, 40)); s.box('steel', 1.36, .13, 0, 1.70, .23, .03)
@mod('tyre', 1.0, .22, 128)
def f(s):
    s.rect('rubber', 0, 0, 1, .22); [s.box('rubber', i * .05 + .004, .03, 0, i * .05 + .036, .10, .012, col=(1.6, 1.6, 1.6)) for i in range(20)]; [s.box('rubber', i * .05 + .016, .12, 0, i * .05 + .048, .19, .012, col=(1.6, 1.6, 1.6)) for i in range(20)]
@mod('tyres', .62, .62, 128)
def f(s): s.rect('rubber', 0, 0, .62, .62, col=(1.2, 1.2, 1.2)); [ring(s, 'rubber', .31, .31, r_, .01, .006, seg=30, col=(2, 2, 2)) for r_ in (.29, .25, .20)]; s.disc('black', .31, .31, .165, .004, 24)
@mod('rollup', 3.5, .5, 72)
def f(s): s.rect('sheetm', 0, 0, 3.5, .5, col=(.82, .84, .86)); [s.box('sheetm', 0, y, 0, 3.5, y + .05, .02, col=(.88, .90, .92)) for y in np.arange(.02, .5, .09)]
@mod('fruit_1', 2.8, 1.2, 100)
def f(s): fruit(s, [(L(190, 30, 24), .045), (L(220, 60, 30), .04), (L(230, 150, 30), .045), (L(120, 160, 50), .045)])
@mod('fruit_2', 2.8, 1.2, 100)
def f(s): fruit(s, [(L(214, 170, 60), .10), (L(110, 140, 60), .06), (L(90, 40, 80), .035), (L(210, 90, 30), .05)])
def fruit(s, kinds):
    n = len(kinds); w = 2.8 / n; s.rect('wood', 0, 0, 2.8, 1.2, -.12)
    for i, (c, r) in enumerate(kinds):
        x0 = i * w; frame(s, 'slatw', x0 + .02, .03, x0 + w - .02, 1.17, .05, .03, .12); y = .08
        while y < 1.12:
            x = x0 + .07 + s.rnd.random() * r
            while x < x0 + w - .07: q = r * s.rnd.uniform(.85, 1.1); v = s.rnd.uniform(.75, 1.2); ball(s, 'cloth', x, y, q, s.rnd.uniform(-.02, .03), tuple(a * v for a in c)); x += r * 1.75
            y += r * 1.55
def ball(s, mat, x, y, r, z, c):
    a = np.linspace(0, 2 * math.pi, 11); t = np.linspace(0, math.pi / 2, 4); X = x + r * np.outer(np.cos(t), np.cos(a)); Y = y + r * np.outer(np.cos(t), np.sin(a)); Z = z + r * np.outer(np.sin(t), np.ones(11)); sh = (.62 + .5 * np.outer(np.sin(t), np.ones(11)) + .18 * np.outer(np.cos(t), np.sin(a)))[..., None]; s.sheetgrid(mat, X, Y, Z, col=np.asarray(c)[None, None] * sh)
@mod('pump', .9, 1.9, 120)
def f(s):
    s.box('gate', 0, 0, -.05, .9, 1.9, 0); s.box('cast', .10, 1.25, 0, .80, 1.62, .02); s.box('cloth', .15, 1.46, .02, .75, 1.58, .024, col=L(120, 150, 110)); s.box('cloth', .15, 1.30, .02, .75, 1.42, .024, col=L(120, 150, 110)); s.box('cloth', .1, 1.68, 0, .8, 1.84, .01, col=L(24, 120, 80)); s.box('steel', .08, .12, 0, .82, .75, .01)
    for i, c in enumerate((L(40, 150, 80), L(220, 180, 40), L(200, 50, 40))): x = .18 + i * .22; s.box('cloth', x, .92, 0, x + .12, 1.16, .05, col=c); s.path('cast', [(x + .06, .92, .05), (x + .02, .5, .10), (x + .10, .30, .10), (x + .12, .55, .06)], .016, 6)
@mod('price', 1.6, 4.4, 60)
def f(s):
    s.rect('cloth', 0, 0, 1.6, 4.4, 0, col=L(24, 112, 74)); s.rect('cloth', .1, 3.5, 1.5, 4.25, .002, col=(.8, .8, .78)); s.poly('cloth', [(.35, 3.62), (.80, 3.62), (1.25, 4.12), (.98, 4.12)], 0, .01, col=L(24, 112, 74)); s.poly('cloth', [(.95, 3.62), (1.25, 3.62), (1.1, 3.85)], 0, .012, col=L(230, 170, 40))
    for i in range(4): y = 2.7 - i * .72; s.rect('cast', .1, y, 1.5, y + .55, .003); [s.rect('cloth', .85 + k_ * .13, y + .14, .94 + k_ * .13, y + .42, .006, col=(2.2, .9, .2)) for k_ in range(4)]; s.rect('cloth', .2, y + .16, .66, y + .40, .006, col=(.8, .8, .78))
@mod('pot', .9, .4, 90)
def f(s): s.rect('clay', 0, 0, .9, .4, col=(1.1, .7, .5)); s.box('clay', 0, .32, 0, .9, .4, .03, col=(1.2, .75, .52)); s.box('clay', 0, .12, 0, .9, .15, .01, col=(1.3, .85, .6))

R.A.pack(); A = R.A
if __name__ == '__main__': R.dump(sys.argv[1], sys.argv[2].split(',') if len(sys.argv) > 2 else None)
