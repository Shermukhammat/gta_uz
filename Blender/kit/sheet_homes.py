"""Modules of the 'homes' atlas: painted panels, grey concrete panels and the ribbed tower."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from house_lib import *

R = Reg('homes'); mod = R.mod

# ---- painted panels (series with loggias, sun screens and mosaics) ----------------------------
mod('p_w1')(pw('paw_A', 0, 'pvcT', ('tulle', 'sides')))
mod('p_w2')(pw('paw_B', 1, 'old3', ('half',), wn=W2))
mod('p_w3')(pw('paw_C', 0, 'brnT', ('tulle',), acs=(1.60, .13)))
mod('p_w4')(pw('paw_E', 1, 'pvc3', ('blind',), wn=W2))
mod('p_w5')(pw('paw_D', 0, 'brn2', ('foil',)))
mod('p_w6')(pw('paw_F', 0, 'pvcT', ('half',)))
mod('p_w7')(pw('paw_A', 1, 'wbr3', ('sides',), wn=W2))
mod('p_w8')(pw('paw_C', 1, 'pvc2', ('tulle2',), wn=W2, acs=(.06, .12)))
mod('p_wg')(pw('paw_B', 0, 'pvc2', ('tulle',), bars=0))
mod('p_wg2')(pw('paw_D', 1, 'brn2', ('sides',), wn=W2, bars=2))

@mod('p_k1')
def f(s):
    h = (.95, .92, 2.05, 2.35); photo(s, 'pat_F', 1, [h]); window(s, *h, 'pvc2', ('half',)); ac(s, .10, .30, .72, .5)

@mod('p_lo1')
def f(s):
    loggia(s, 'pat_A', 0); balcony_door(s, .30, .12, -1.2, 'brn', ('tulle',), w=2.45, wallbox=(.12, .10, 2.93, 2.62)); clutter(s, 2.2, 2.9, .1, -1.15, -.5)
    s.rect('room_d', .12, .10, 2.93, 1.05, -.30); girih(s, 'accent', .12, .10, 2.93, 1.05, .47, 0, .055, -.11, -.02, sx=2.81 / (6 * .47)); parapet_frame(s); s.box('trim', .12, .10, -.12, 2.93, .16, 0)
    s.drip(.2, 2.8, .1, .1, .4)

@mod('p_lo2')
def f(s):
    loggia(s, 'pat_D', 1); balcony_door(s, .35, .12, -1.2, 'old', ('half',), w=2.4, wallbox=(.12, .10, 2.93, 2.62)); laundry(s, .2, 2.85, 2.35, -.35, 5); clutter(s, .15, 1.0, .1, -1.1, -.5)
    corrugated(s, 'sheetm', .12, .14, 2.93, 1.08, -.06, .15, .015); parapet_frame(s); s.path('iron', [(.12, 1.16, -.05), (2.93, 1.16, -.05)], .02)

mod('p_lg1')(lambda s: glazed(s, 'pat_C', 0, 'pvc', 4))
mod('p_lg2')(lambda s: glazed(s, 'pat_B', 0, 'old', 5, par='sheetm'))
mod('p_lg3')(lambda s: glazed(s, 'pat_E', 1, 'brn', 3))

@mod('p_st')
def f(s):
    """Stair bay with a pierced sun screen, repeats upwards."""
    photo(s, 'pat_F', 0, [(.36, 0, 2.69, FL)], deep=.5); s.rect('room_d', .36, 0, 2.69, FL, -.9); s.box('conc', .36, 1.30, -.9, 2.69, 1.46, -.25); s.box('conc', .36, 2.78, -.9, 2.69, FL, -.25); s.box('conc', .36, 0, -.9, 2.69, .03, -.25)
    s.rect('room', .36, 1.46, 2.69, 1.75, -.55); girih(s, 'trim', .36, 0, 2.69, FL, .4833, 0, .075, -.13, .05, sx=1.0, col=(1.02, 1, .96))
    for x in (.30, 2.63): s.box('trim', x, 0, -.02, x + .12, FL, .10)

@mod('p_en')
def f(s):
    h = (.62, 0, 2.42, 2.42); photo(s, 'pat_D', 0, [h], deep=.35); s.wall('tilew', .36, 0, 2.68, 2.62, [h], z=.02, deep=.02)
    s.wall('wood_white', *h, [(.74, 0, 1.72, 2.05), (1.80, .55, 2.34, 2.05), (.74, 2.12, 2.34, 2.36)], z=-.25, deep=.08); steel_door(s, .74, .02, 1.72, 2.05, -.30, L(120, 58, 44)); pane(s, 1.80, .55, 2.34, 2.05, -.31); pane(s, .74, 2.12, 2.34, 2.36, -.31); room(s, .8, .2, 2.3, 2.3, -.4, 1.5, True)
    s.box('pvc', .42, 1.35, .02, .58, 1.62, .06); s.rect('dark', .44, 1.95, .56, 2.10, .03); s.box('steel', .15, 1.0, 0, .33, 1.75, .12)

@mod('p_lo3')
def f(s):
    loggia(s, 'pat_C', 0); balcony_door(s, .30, .12, -1.2, 'pvc', ('tulle', 'sides'), w=2.45, wallbox=(.12, .10, 2.93, 2.62)); dish(s, 2.35, 1.75, .33)
    s.box('accent', .12, .10, -.14, 2.93, 1.05, -.03); parapet_frame(s)
    for i in range(5): star = .28 + .562 * i + .0; frame(s, 'accent', star - .10 + .0, .26, star + .34, .92, .0, .05, .04); s.box('accent', star + .03, .50, -.05, star + .21, .68, .0)
    curtain(s, .14, 1.15, .5, 2.6, -.15, 'drape', L(190, 176, 140), 3, .04)

mod('p_bl')(lambda s: photo(s, 'pat_E', 0))
mod('p_bl2')(lambda s: photo(s, 'pat_B', 0))

def star8(s, mat, cx, cy, r, w=.06, z0=-.02, z1=.05, sx=1.0, rot=0.0, **k):
    """Outline of an eight pointed star: two squares turned by 45 degrees, only the outer edge."""
    p = []
    for i in range(16): t = math.radians(i * 22.5 + rot); q = r if i % 2 == 0 else r * .765; p.append((cx + math.cos(t) * q * sx, cy + math.sin(t) * q))
    for i in range(16): slat(s, mat, p[i], p[(i + 1) % 16], w, z0, z1 - .003 * (i % 2), **k)

@mod('p_re')
def f(s):
    """Relief panel with eight pointed stars for blind end walls, repeats both ways."""
    photo(s, 'pat_C', 1); a, b = BAY / 3, FL / 3
    for i in range(3):
        for j in range(3):
            c = ((i + .5) * a, (j + .5) * b); star8(s, 'accent', *c, .40, .055, sx=a / b); star8(s, 'accent', *c, .20, .045, sx=a / b, rot=22.5)
    for i in range(4):
        for j in range(4):
            c = (i * a, j * b); d = .17
            for u, v in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
                q = clip_line((c[0] + u * d, c[1]), (-u * a / b, v), (max(0, min(c[0], c[0] + u * d)), max(0, min(c[1], c[1] + v * d * b / a)), min(BAY, max(c[0], c[0] + u * d)), min(FL, max(c[1], c[1] + v * d * b / a))))
                if q: slat(s, 'accent', q[0], q[1], .05, -.02, .042)

# ---- grey concrete panels ---------------------------------------------------------------------
mod('c_w1')(pw('pnw_A', 0, 'old3', ('tulle',)))
mod('c_w2')(pw('pnw_E', 1, 'pvcT', ('sides',), wn=W2))
mod('c_w3')(pw('pnw_D', 0, 'pvc2', ('tulle', 'sides'), acs=(.05, .14)))
mod('c_w4')(pw('pnw_B', 1, 'brnT', ('half',), wn=W2))
mod('c_w5')(pw('pnw_C', 0, 'pvc3', ('blind',)))
mod('c_w6')(pw('pnw_F', 1, 'blu3', ('half',), wn=W2))
mod('c_wg')(pw('pnw_D', 1, 'pvc2', ('tulle',), wn=W2, bars=1))

mod('c_b1')(lambda s: balcony(s, 'pnl_B', 0, 'sheet'))
mod('c_b2', seed=77)(lambda s: balcony(s, 'pnl_D', 1, 'slab', style='old'))
mod('c_bg')(lambda s: balcony(s, 'pnl_C', 0, 'sheet', 'pvc'))
mod('c_bg2')(lambda s: balcony(s, 'pnl_E', 1, 'slab', 'old'))

@mod('c_st')
def f(s):
    h = (.75, 1.30, 2.30, 2.55); photo(s, 'pnl_F', 1, [h]); window(s, *h, 'oldT', ('none',)); s.rect('room', .75, 1.3, 2.3, 1.6, -.5)

@mod('c_en')
def f(s):
    h = (.70, 0, 2.35, 2.35); photo(s, 'pnl_E', 0, [h], deep=.3); steel_door(s, .70, .02, 1.78, 2.35, -.2, L(70, 84, 76)); s.box('door', 1.78, .02, -.25, 2.35, 2.35, -.2, col=(.36, .44, .38)); s.box('steel', .2, 1.1, 0, .42, 1.75, .1)
    s.rect('acw', 2.5, 1.2, 2.85, 1.75, .02, col=(.9, .9, .8)); s.rect('dark', 2.53, 1.45, 2.82, 1.5, .025); s.rect('dark', 2.53, 1.36, 2.75, 1.40, .025)

mod('c_bl')(lambda s: photo(s, 'pnl_B', 1))
mod('c_bl2')(lambda s: photo(s, 'pnl_E', 0))

# ---- tall tower with ribbed bands -------------------------------------------------------------
def ribs(s, y0, y1, z=.10, mat='rib', pitch=.1525): corrugated(s, mat, 0, y0, BAY, y1, z, pitch, .022); s.rect('conc', 0, y0, BAY, y1, z - .08)
@mod('t_w1')
def f(s):
    h = (0, 1.12, BAY, 2.55); s.wall('rib', 0, 0, BAY, FL, [h], deep=.25); ribs(s, .05, 1.06); s.box('trim', 0, 1.06, -.2, BAY, 1.12, .16); s.box('trim', 0, 0, -.1, BAY, .05, .16)
    for i in range(3): window(s, i * BAY / 3 + .01, 1.12, (i + 1) * BAY / 3 - .01, 2.55, 'pvc1' if i != 1 else 'pvc2', None, .14, None)
    s.drip(0, BAY, 1.05, .8, .35)
@mod('t_w2')
def f(s):
    h = (0, 1.12, BAY, 2.55); s.wall('rib', 0, 0, BAY, FL, [h], deep=.25); ribs(s, .05, 1.06); s.box('trim', 0, 1.06, -.2, BAY, 1.12, .16); s.box('trim', 0, 0, -.1, BAY, .05, .16)
    for i in range(2): window(s, i * BAY / 2 + .01, 1.12, (i + 1) * BAY / 2 - .01, 2.55, 'brnT' if i else 'oldT', None, .14, None)
    ac(s, 1.9, .3, .8, .55); s.drip(0, BAY, 1.05, .8, .35)
@mod('t_lo')
def f(s):
    h = (0, .0, BAY, 2.72); s.wall('rib', 0, 0, BAY, FL, [h], deep=1.2); balcony_door(s, .35, .06, -1.2, 'pvc', None, w=2.4, wallbox=(0, 0, BAY, 2.72)); ribs(s, .05, 1.06, -.02); s.box('trim', 0, 1.06, -.12, BAY, 1.12, .04); s.box('trim', 0, 0, -1.2, BAY, .05, .02); clutter(s, .2, 2.8, 0, -1.1, -.5)
@mod('t_bl')
def f(s): ribs(s, 0, FL, .03)


common(R, 'pl1 pl2 pa1 pa2 pa3 roof plain conc dark gaspipe metal hut ac dish mos_a mos_b giri')
R.A.pack(); A = R.A
if __name__ == '__main__': R.dump(sys.argv[1], sys.argv[2].split(',') if len(sys.argv) > 2 else None)
