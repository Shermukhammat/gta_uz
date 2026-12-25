"""Modules of the 'civic' atlas: brick houses, Stalin era plaster, and later the public buildings."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from house_lib import *

R = Reg('civic'); mod = R.mod

# ---- brick houses ------------------------------------------------------------------------------
KW = (.70, .88, 2.35, 2.38)
def kw(style, kind, brick='brk', acs=None, bars=None, wn=KW, col=None, surround=False):
    def f(s):
        s.wall(brick, 0, 0, BAY, FL, [wn], reveal='paintw' if surround else None); window(s, *wn, style, kind, depth=.16, col=col)
        s.box('conc', wn[0] - .14, wn[3], -.1, wn[2] + .14, wn[3] + .16, .012)
        if surround:
            for q in ((wn[0] - .14, wn[1] - .12, wn[0], wn[3]), (wn[2], wn[1] - .12, wn[2] + .14, wn[3]), (wn[0], wn[1] - .12, wn[2], wn[1] - .03)): s.box('trim', q[0], q[1], -.05, q[2], q[3], .025)
        if acs: ac(s, *acs)
        if bars is not None: grille(s, wn[0] - .03, wn[1] - .03, wn[2] + .03, wn[3] + .03, .05, bars, col=(6, 6, 6))
    return f
mod('k_w1')(kw('old3', ('half',)))
mod('k_w2')(kw('pvcT', ('tulle', 'sides'), acs=(1.9, .12)))
mod('k_w3')(kw('blu3', ('sides',)))
mod('k_wg')(kw('pvc2', ('tulle',), bars=0))
mod('k_w4')(kw('pvc3', ('tulle2',), 'brk2', surround=True))
mod('k_w5')(kw('wbrT', ('half',), 'brk2', wn=(.95, .88, 2.1, 2.38), surround=True))


mod('k_w6')(kw('brn2', ('foil',), wn=KW))
mod('k_w7')(kw('oldO', ('tulle',), acs=(.02, .18)))
mod('k_w8')(kw('pvc2', ('tulle2',), 'brk2', surround=True))
mod('k_wg2')(kw('old3', ('half',), 'brk2', bars=2, surround=True))

def kbalc(s, front, glz=None, brick='brk', style='old'):
    h1 = (.42, .16, 1.16, 2.38); h2 = (1.16, .92, 2.56, 2.38); s.wall(brick, 0, 0, BAY, FL, [h1, h2]); occl(s, .95); window(s, *h1, style + '1', None, sill=None); window(s, *h2, style + '2', None); s.box('conc', .36, 2.38, -.1, 2.64, 2.54, .012)
    balcony(s, None, 0, front, glz, style)
mod('k_b1')(lambda s: kbalc(s, 'sheet'))
mod('k_b2')(lambda s: kbalc(s, 'slab', 'old'))
mod('k_b3')(lambda s: kbalc(s, 'bars', None, 'brk2', 'pvc'))

@mod('k_st')
def f(s):
    h = (.85, .95, 2.20, 2.45); s.wall('brk', 0, 0, BAY, FL, [h]); window(s, *h, 'oldH', ('none',), depth=.16); s.box('conc', .7, 2.45, -.1, 2.35, 2.6, .012)
@mod('k_en')
def f(s):
    h = (.78, 0, 2.28, 2.3); s.wall('brk', 0, 0, BAY, FL, [h], deep=.3); steel_door(s, .78, .02, 1.72, 2.3, -.18, L(104, 62, 48)); s.box('door', 1.72, .02, -.23, 2.28, 2.3, -.18, col=(.42, .28, .22)); s.box('conc', .6, 2.3, -.1, 2.46, 2.5, .015); s.box('steel', .15, 1.2, 0, .4, 1.8, .1)
mod('k_bl')(lambda s: s.wall('brk', 0, 0, BAY, FL))
mod('k_bl2')(lambda s: s.wall('brk2', 0, 0, BAY, FL))

# ---- Stalin era plaster ------------------------------------------------------------------------
SW = (.86, .85, 2.19, 2.75); SFL = 3.35
def sbase(s, holes): s.wall('stuc', 0, 0, BAY, SFL, holes, deep=.3, reveal='trim')
def surround(s, w, ped=0):
    x0, y0, x1, y1 = w
    for q in ((x0 - .16, y0 - .02, x0, y1), (x1, y0 - .02, x1 + .16, y1)): s.box('trim', q[0], q[1], -.1, q[2], q[3], .05)
    s.box('trim', x0 - .16, y1, -.1, x1 + .16, y1 + .17, .05); s.box('trim', x0 - .24, y0 - .14, -.1, x1 + .24, y0 - .02, .12); s.box('trim', x0 - .12, y0 - .26, -.1, x0 + .02, y0 - .14, .08); s.box('trim', x1 - .02, y0 - .26, -.1, x1 + .12, y0 - .14, .08)
    if ped == 1: s.box('trim', x0 - .28, y1 + .17, -.1, x1 + .28, y1 + .27, .16)
    if ped == 2:
        c = (x0 + x1) / 2; s.box('trim', x0 - .28, y1 + .15, -.1, x1 + .28, y1 + .21, .16); slat(s, 'trim', (x0 - .28, y1 + .22), (c, y1 + .50), .07, -.1, .16); slat(s, 'trim', (c, y1 + .50), (x1 + .28, y1 + .22), .07, -.1, .16)
    s.drip(x0 - .24, x0 - .1, y0 - .26, .8, .5); s.drip(x1 + .1, x1 + .24, y0 - .26, .8, .5)
@mod('s_w1', BAY, SFL)
def f(s): sbase(s, [SW]); window(s, *SW, 'wbrH', ('tulle',), depth=.2, sill=None); surround(s, SW, 1)
@mod('s_w2', BAY, SFL)
def f(s): sbase(s, [SW]); window(s, *SW, 'pvcH', ('tulle', 'sides'), depth=.2, sill=None); surround(s, SW, 0); ac(s, 2.15, .05, .72, .5)
@mod('s_w3', BAY, SFL)
def f(s): sbase(s, [SW]); window(s, *SW, 'oldH', ('half',), depth=.2, sill=None); surround(s, SW, 2)
@mod('s_b1', BAY, SFL)
def f(s):
    w = (1.02, .14, 2.03, 2.72); sbase(s, [w]); window(s, *w, 'wbrH', ('tulle',), depth=.2, sill=None); surround(s, (w[0], .3, w[2], w[3]), 1); s.box('trim', .55, 0, 0, 2.5, .14, .62)
    for x in np.arange(.66, 2.45, .16): s.bar('trim', (x, .14, .52), (x, .92, .52), .045, 8)
    s.box('trim', .55, .92, .42, 2.5, 1.04, .62)
@mod('s_en', BAY, SFL)
def f(s):
    h = (.72, 0, 2.33, 2.75); sbase(s, [h])
    for i in range(7): s.box('trim', .28, i * .42 + .02, -.05, .72, i * .42 + .39, .07); s.box('trim', 2.33, i * .42 + .02, -.05, 2.77, i * .42 + .39, .07)
    s.box('trim', .2, 2.94, -.05, 2.85, 3.12, .2); s.wall('wood_brown', *h, [(1.0, 2.15, 2.05, 2.62)], z=-.22, deep=.05); pane(s, 1.0, 2.15, 2.05, 2.62, -.25); room(s, 1.2, 2.2, 1.8, 2.5, -.4, 1, True)
    for a, b in ((.80, 1.50), (1.55, 2.25)): frame(s, 'wood_brown', a, .12, b, 1.0, -.19, .07, .04); frame(s, 'wood_brown', a, 1.1, b, 2.0, -.19, .07, .04)
@mod('s_bl', BAY, SFL)
def f(s): sbase(s, [])
@mod('s_ru', BAY, 1.26)
def f(s):
    s.rect('stuc', 0, 0, BAY, 1.26, -.03)
    for j in range(3):
        for i in range(-1, 4):
            x = i * 1.0167 + (.508 if j % 2 else 0); a, b = max(0, x + .012), min(BAY, x + 1.005)
            if b > a: s.box('stuc', a, j * .42 + .012, -.1, b, j * .42 + .408, .0)
@mod('s_co', BAY, .9)
def f(s):
    s.rect('trim', 0, 0, BAY, .9, 0)
    for y0, y1, z in ((.0, .10, .10), (.48, .56, .22), (.56, .70, .36), (.70, .80, .44), (.80, .90, .50)): s.box('trim', 0, y0, -.1, BAY, y1, z)
    for i in range(10): s.box('trim', i * .305 + .06, .34, 0, i * .305 + .22, .48, .16)



# ==== landmarks =================================================================================
from sheet_modern import arch_pts, arch_hole, arch_band, cwall, slabs, office_room
GT = R.gt = {}; BRONZE, BLUEG = ((.62, .42, .20), (.050, .028, .008)), ((.30, .46, .56), (.010, .026, .040))
MATS.update(thb=Mat('Bricks105', 2.0, smooth=.15, bump=.7, flat=.3, mean=(.54, .41, .245), sat=.85), thl=Mat('Bricks103', 2.4, smooth=.18, bump=.5, flat=.35, mean=(.60, .47, .30)), marb=Mat('Marble012', 2.6, smooth=.5, bump=.1, flat=.45, mean=(.72, .72, .71)), marbc=Mat('Marble014', 2.6, smooth=.45, bump=.1, flat=.4, mean=(.66, .62, .54)), redg=Mat('Granite006B' if False else 'Granite001B', 1.4, smooth=.55, bump=.1, mean=(.20, .085, .06)),
            grang=Mat('Granite002B', 1.4, smooth=.5, bump=.2, mean=(.34, .33, .32)), fri=Mat('orn_frieze', 2.4, smooth=.15, bump=0), fit_b1=Mat('orn_band', (6.0, 1.5), smooth=.5, bump=0), fit_b2=Mat('orn_band2', (6.0, 1.5), smooth=.5, bump=0), fit_ch=Mat('orn_chorsu', (4.0, 10.0), smooth=.5, bump=0), fit_dt=Mat('orn_dome_t', (6.0, 9.0), smooth=.5, bump=0), fit_db=Mat('orn_dome_b', (6.0, 9.0), smooth=.5, bump=0), fit_ci=Mat('orn_circus', (3.0, 9.0), smooth=.45, bump=0), wat=Mat('orn_water', 4.0, smooth=.80, bump=0), bronze=Mat('Metal032', .9, smooth=.5, bump=.3, flat=.3, mean=(.085, .095, .075)), goldp=Mat(None, tint=(.62, .42, .13), smooth=.65),
            giriA=Mat('girih_tile', 2.0, smooth=.55, bump=0), giriB=Mat('girih_tile2', 2.0, smooth=.55, bump=0), wdoor=Mat('Planks012', .9, smooth=.35, bump=.4, flat=.3, mean=(.20, .10, .045)))
for k_, w_, h_ in (('s_station', 9.0, 1.55), ('s_circus', 6.0, 1.03)): MATS['fit_' + k_] = Mat('sg_' + k_, (w_, h_), smooth=.35, bump=0)
def fixed(s, m, x0, y0, x1, y1, z=0): s.fix = (0, 0); s.rect(m, x0, y0, x1, y1, z); s.fix = None

# theatre: sandy brick, pointed arches, carved plaster
@mod('th_a', 4.2, 9.0, 50)
def f(s):
    p = arch_pts(2.1, .8, 2.7, 6.7); arch_hole(s, 'thb', 0, 0, 4.2, 9.0, p, deep=.6); arch_band(s, 'thl', p, .22, -.1, .10); s.rect('fri', .7, 5.2, 3.5, 7.6, -.42); cwall(s, .8, .8, 3.4, 5.2, 3, [0, .5, 1.0], -.45, 'wdoor', .08, 'glass', kind='none'); s.box('thl', .7, 5.12, -.5, 3.5, 5.28, -.32)
    for a in ((0, 0, .30, 9), (3.9, 0, 4.2, 9), (.3, 8.45, 3.9, 9.0)): s.box('thl', a[0], a[1], -.05, a[2], a[3], .13)
    s.box('marbc', 0, 0, -.05, 4.2, .8, .16)
@mod('th_b', 4.2, 4.5, 46)
def f(s): p = arch_pts(2.1, 1.0, 1.3, 2.5); arch_hole(s, 'thb', 0, 0, 4.2, 4.5, p, deep=.35); arch_band(s, 'thl', p, .14, -.1, .07); cwall(s, 1.45, 1.0, 2.75, 3.5, 2, 1, -.28, 'wdoor', .06, 'glass', kind='none'); [s.box('thl', *a) for a in ((0, 0, -.05, .2, 4.5, .08), (4.0, 0, -.05, 4.2, 4.5, .08), (0, 4.2, -.05, 4.2, 4.5, .14))]
@mod('th_c', 4.2, 1.8, 50)
def f(s):
    s.rect('thl', 0, 0, 4.2, 1.8); s.rect('fri', 0, .30, 4.2, 1.0, .02); s.box('thl', 0, 1.05, -.05, 4.2, 1.35, .30); s.box('thl', 0, .14, -.05, 4.2, .28, .12)
    for i in range(7): s.poly('thl', [(i * .6 + .06, 1.35), (i * .6 + .54, 1.35), (i * .6 + .54, 1.62), (i * .6 + .30, 1.80), (i * .6 + .06, 1.62)], -.05, .16)
@mod('th_f', 3.0, 3.0, 50)
def f(s): s.rect('fri', 0, 0, 3, 3)
@mod('th_w', 3.0, 3.0, 50)
def f(s): s.rect('thb', 0, 0, 3, 3)
@mod('th_l', 2.0, 2.0, 50)
def f(s): s.rect('thl', 0, 0, 2, 2)
@mod('th_d', 4.0, 6.0, 52)
def f(s): p = arch_pts(2.0, 0, 3.2, 5.6); arch_hole(s, 'fri', 0, 0, 4.0, 6.0, p, deep=.5); arch_band(s, 'thl', p, .20, -.1, .08); s.rect('giriA', .3, 3.4, 3.7, 5.8, -.35); s.box('wdoor', .4, 0, -.5, 3.6, 3.4, -.30); [frame(s, 'wdoor', .45 + i * .78, a, 1.18 + i * .78, b, -.27, .08, .04, col=(1.4, 1.4, 1.4)) for i in range(4) for a, b in ((.1, 1.4), (1.5, 3.3))]; [s.box('goldp', x, 1.2, -.3, x + .04, 1.7, -.2) for x in (1.88, 2.08)]

# station
@mod('st_w', 4.0, 8.0, 46)
def f(s):
    p = arch_pts(2.0, .9, 2.5, 6.6); arch_hole(s, 'marbc', 0, 0, 4.0, 8.0, p, deep=.5); arch_band(s, 'marb', p, .16, -.1, .08); cwall(s, .7, .9, 3.3, 7.4, 3, [0, .35, .6, .8, 1.0], -.4, 'aluw', .07, 'glassc', kind='none'); s.box('grang', 0, 0, -.05, 4.0, .9, .10); [s.box('marb', x, 0, -.05, x + .42, 8.0, .28) for x in (0, 3.58)]; s.box('marb', 0, 7.6, -.05, 4, 8.0, .20)
GT['st_w'] = BLUEG
@mod('st_t', 4.0, 4.0, 46)
def f(s): h = (.75, .7, 3.25, 3.0); s.wall('marbc', 0, 0, 4, 4, [h], deep=.3); cwall(s, *h, 3, 1, -.25, 'aluw', .07, 'glassc', kind='none'); [s.box('marb', x, 0, -.05, x + .42, 4.0, .28) for x in (0, 3.58)]; s.box('giriB', .75, 3.15, 0, 3.25, 3.55, .02); s.box('marb', 0, 3.7, -.05, 4, 4.0, .34)
GT['st_t'] = BLUEG
@mod('st_g', 12.0, 14.0, 30)
def f(s):
    p = arch_pts(6.0, 0, 9.6, 12.6, 14); arch_hole(s, 'marb', 0, 0, 12, 14, p, deep=1.2); arch_band(s, 'goldp', p, .22, -.1, .10); cwall(s, 1.0, 0, 11.0, 12.9, 10, [0, .24, .30, .48, .66, .84, 1.0], -1.0, 'aluw', .10, 'glassc', kind='none'); girih(s, 'aluw', 1.1, 3.9, 10.9, 12.8, 1.6, 1, .09, -1.0, -.84); s.box('aluw', 1.0, 3.1, -1.1, 11.0, 3.8, -.6)
    for a in ((.25, 0, .95, 14), (11.05, 0, 11.75, 14), (.95, 13.1, 11.05, 13.8)): s.rect('giriA', *a, .03)
GT['st_g'] = BLUEG
@mod('s_station', 9.0, 1.55, 36)
def f(s): fixed(s, 'fit_s_station', 0, 0, 9, 1.55)
@mod('s_circus', 6.0, 1.03, 46)
def f(s): fixed(s, 'fit_s_circus', 0, 0, 6, 1.03)

# parliament
@mod('om_g', 4.0, 12.0, 38)
def f(s): cwall(s, 0, 0, 4.0, 12.0, 3, [0, .24, .42, .60, .78, 1.0], -.08, 'goldp', .08, 'glassc', kind='none'); girih(s, 'goldp', .05, 3.0, 3.95, 11.9, 1.3, 0, .06, -.05, .04)
GT['om_g'] = BRONZE
@mod('om_f', 4.0, 3.0, 46)
def f(s): slabs(s, 'marb', 0, 0, 4, 3, 2, 2, vary=.03); [star_ring(s, 1.0 + i * 2, 1.5) for i in range(2)]; s.box('marb', 0, 0, -.05, 4, .18, .10); s.box('marb', 0, 2.75, -.05, 4, 3.0, .18)
def star_ring(s, x, y): [slat(s, 'marb', (x + math.cos(a) * .62, y + math.sin(a) * .62), (x + math.cos(a + 2.356) * .62, y + math.sin(a + 2.356) * .62), .07, 0, .05 - .002 * i) for i, a in enumerate(np.arange(8) * math.pi / 4)]
@mod('dome_b', 6.0, 9.0, 36)
def f(s): fixed(s, 'fit_db', 0, 0, 6, 9)
@mod('dome_t', 6.0, 9.0, 40)
def f(s): fixed(s, 'fit_dt', 0, 0, 6, 9)

# white mosque
@mod('mq_a', 4.5, 7.0, 48)
def f(s):
    p = arch_pts(2.25, .4, 2.9, 5.5); arch_hole(s, 'marb', 0, 0, 4.5, 7.0, p, deep=.5); arch_band(s, 'marb', p, .18, -.1, .09); s.rect('giriB', .8, 4.0, 3.7, 6.2, -.38); s.box('wdoor', .8, .4, -.5, 3.7, 4.0, -.36); girih(s, 'wdoor', .85, .5, 3.65, 3.9, .7, 1, .05, -.36, -.30, col=(1.7, 1.7, 1.7)); fixed(s, 'fit_b1', .3, 6.25, 4.2, 6.75, .02); [s.box('marb', *a) for a in ((0, 0, -.05, .28, 7, .12), (4.22, 0, -.05, 4.5, 7, .12), (0, 6.78, -.05, 4.5, 7.0, .20))]; s.box('grang', 0, 0, -.05, 4.5, .4, .14)
@mod('mq_b', 6.0, 1.5, 56)
def f(s): fixed(s, 'fit_b1', 0, 0, 6, 1.5)
@mod('mq_c', 6.0, 1.5, 48)
def f(s): fixed(s, 'fit_b2', 0, 0, 6, 1.5)
@mod('mq_v', 3.0, 3.0, 52)
def f(s): girih(s, 'marb', 0, 0, 3, 3, .75, 1, .05, -.02, .04); s.rect('giriB', 0, 0, 3, 3, -.02)
@mod('mq_w', 3.0, 5.0, 44)
def f(s): p = arch_pts(1.5, .9, 1.4, 3.2); arch_hole(s, 'marb', 0, 0, 3.0, 5.0, p, deep=.35); arch_band(s, 'goldp', p, .10, -.1, .05); cwall(s, .8, .9, 2.2, 4.1, 2, [0, .6, 1], -.28, 'wdoor', .06, 'glass', kind='none'); s.box('marb', 0, 4.75, -.05, 3, 5.0, .14)
@mod('marb', 3.0, 3.0, 52)
def f(s): slabs(s, 'marb', 0, 0, 3, 3, 2, 3, vary=.03, gap=.008)
@mod('marbc', 3.0, 3.0, 44)
def f(s): slabs(s, 'marbc', 0, 0, 3, 3, 2, 3, vary=.03, gap=.008)
@mod('colm', 1.6, 4.0, 48)
def f(s):
    n = 65; X = np.linspace(0, 1.6, n); z = .035 * np.abs(np.sin(X / .16 * math.pi)); s.sheetgrid('marb', np.broadcast_to(X, (2, n)), np.broadcast_to(np.array([[0], [4.0]]), (2, n)), np.broadcast_to(z - .035, (2, n)), col=np.broadcast_to((.72 + .28 * z[:, None] / .035), (n, 3))[None].repeat(2, 0))

# bazaar dome, circus
@mod('ch_d', 4.0, 10.0, 62)
def f(s): fixed(s, 'fit_ch', 0, 0, 4, 10)
@mod('ch_a', 5.0, 6.5, 46)
def f(s):
    p = arch_pts(2.5, 0, 3.9, 5.6); arch_hole(s, 'thl', 0, 0, 5.0, 6.5, p, deep=.7); arch_band(s, 'trim', p, .22, -.1, .12); cwall(s, .5, 0, 4.5, 5.7, 4, [0, .46, .56, 1.0], -.6, 'alub' if 'alub' in MATS else 'wood_blue', .08, 'glass', kind='none'); girih(s, 'wood_blue', .6, 3.3, 4.4, 5.6, .8, 0, .05, -.6, -.5); s.rect('giriA', 0, 5.75, 5.0, 6.35, .02); s.box('trim', 0, 6.35, -.05, 5, 6.5, .16)
@mod('ci_w', 4.5, 9.0, 40)
def f(s): cwall(s, 0, 0, 4.5, 8.4, 3, [0, .33, .40, .68, .75, 1.0], -.35, 'aluw', .08, 'glassc', spandrel=(1, 3), sp='trim', kind='none'); [s.box('trim', x, 0, -.4, x + .4, 9.0, .30) for x in (0, 4.1)]; s.box('trim', 0, 8.4, -.4, 4.5, 9.0, .10); s.rect('giriB', .4, 8.5, 4.1, 8.9, .11)
GT['ci_w'] = BLUEG
@mod('ci_r', 3.0, 9.0, 36)
def f(s): fixed(s, 'fit_ci', 0, 0, 3, 9)
for n_, m_, w_, k_ in (('gran', 'grang', 3.0, 48), ('redg', 'redg', 2.0, 56), ('bronze', 'bronze', 1.0, 96), ('goldp', 'goldp', 1.0, 32), ('water', 'wat', 4.0, 48), ('silver', 'zinc', 1.0, 64)): mod(n_, w_, w_, k_)(lambda s, m_=m_, w_=w_, n_=n_: slabs(s, m_, 0, 0, w_, w_, 2, 2 if n_ == 'redg' else 3, vary=.05, gap=.008) if n_ in ('gran', 'redg') else s.rect(m_, 0, 0, w_, w_))
def fixes(n, c, m):
    """Water mirrors the sky but is no window glass."""
    if n == 'water': m[..., 2] = 1.0; m[..., 1] = .95
    return c, m

common(R, 'pl1 pa3 roof slate redroof plain conc brick dark gaspipe metal hut ac dish')
R.A.pack(); A = R.A
if __name__ == '__main__': R.dump(sys.argv[1], sys.argv[2].split(',') if len(sys.argv) > 2 else None)
