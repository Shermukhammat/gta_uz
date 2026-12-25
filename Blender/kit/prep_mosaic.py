"""Original mosaic and tile pictures in the spirit of Tashkent panel houses, drawn with numpy (no source material)."""
import sys, os, math
import numpy as np, cv2
OUT = sys.argv[1]
def rgb(*c): return np.array(c, 'f4')
WHITE, CREAM, BLUE, DEEP, TURQ, OCHRE, BRICK, GREEN, BLACK, SKY = rgb(232, 228, 214), rgb(214, 196, 160), rgb(38, 92, 160), rgb(24, 52, 104), rgb(56, 156, 168), rgb(206, 146, 52), rgb(160, 68, 44), rgb(70, 120, 84), rgb(46, 42, 44), rgb(126, 176, 200)

def grid(w, h):
    y, x = np.mgrid[0:h, 0:w].astype('f4'); return x / w * 12.0 - 6.0, (h - y) / h * 11.6 - 5.8        # metres from the middle

def tess(img, cell, seed=1, grout=(150, 144, 132), jitter=.10):
    """Break a picture into small tiles: one colour a tile, thin grout, slightly uneven tone."""
    h, w = img.shape[:2]; r = np.random.default_rng(seed); ny, nx = h // cell, w // cell
    c = cv2.resize(img, (nx, ny), interpolation=cv2.INTER_AREA); near = cv2.resize(img[cell // 2::cell, cell // 2::cell][:ny, :nx], (nx, ny), interpolation=cv2.INTER_NEAREST)
    c = near * (1 + r.normal(0, jitter, (ny, nx, 1))) + r.normal(0, 5, (ny, nx, 3)); big = cv2.resize(c.astype('f4'), (w, h), interpolation=cv2.INTER_NEAREST)
    yy, xx = np.mgrid[0:h, 0:w]; g = ((yy % cell) == 0) | ((xx % cell) == 0); big[g] = big[g] * .55 + np.array(grout) * .45 * .8
    return big

def star(th, r, n, R0, R1, rot=0.0):
    """Radius limit of an n pointed star."""
    t = np.abs(((th + rot) / (2 * math.pi) * n) % 1 - .5) * 2; return r < R0 + (R1 - R0) * t

def petals(th, r, n, R, sharp=1.0, rot=0.0): return r < R * np.abs(np.cos((th + rot) * n / 2)) ** sharp

def lay(img, m, c): img[m] = c

def mosaic_a(w=1032, h=998):
    x, y = grid(w, h); im = np.empty((h, w, 3), 'f4'); im[:] = CREAM; r = np.hypot(x, y); th = np.arctan2(y, x)
    d = (np.abs(((x + y) * .62) % 1 - .5) < .10) | (np.abs(((x - y) * .62) % 1 - .5) < .10); lay(im, d, OCHRE * .92)
    lay(im, r < 5.25, DEEP); lay(im, (r < 5.05) & (r > 4.75), WHITE)
    lay(im, star(th, r, 16, 3.5, 4.7), OCHRE); lay(im, star(th, r, 16, 3.3, 4.45), BLUE)
    lay(im, petals(th, r, 16, 4.1, .6), WHITE); lay(im, petals(th, r, 16, 3.85, .7), TURQ)
    lay(im, star(th, r, 8, 2.15, 3.2, math.pi / 8), BRICK); lay(im, star(th, r, 8, 1.95, 2.95, math.pi / 8), CREAM); lay(im, star(th, r, 8, 1.75, 2.65), BLUE); lay(im, star(th, r, 8, 1.6, 2.4), SKY)
    lay(im, petals(th, r, 8, 1.95, .55, math.pi / 8), DEEP); lay(im, petals(th, r, 8, 1.7, .6, math.pi / 8), OCHRE); lay(im, r < .62, WHITE); lay(im, r < .48, BRICK); lay(im, r < .2, OCHRE)
    for sx in (-1, 1):
        for sy in (-1, 1):
            u, v = x - sx * 5.0, y - sy * 4.8; q = np.hypot(u, v); t = np.arctan2(v, u); lay(im, star(t, q, 8, .8, 1.2), DEEP); lay(im, star(t, q, 8, .6, .95), TURQ); lay(im, petals(t, q, 8, .6, .6), WHITE)
    b = np.maximum(np.abs(x) / 6.0, np.abs(y) / 5.8); lay(im, b > .955, BLUE); lay(im, (b > .945) & (b < .955), WHITE); lay(im, (b > .955) & ((np.abs(((x + y) * 1.6) % 1 - .5)) < .2), WHITE)
    return tess(im, 6, 3)

def mosaic_b(w=1032, h=998):
    x, y = grid(w, h); im = np.empty((h, w, 3), 'f4'); im[:] = WHITE * .97
    # rows of tall pointed arches with suns and flowers, 1970s style
    for i in range(-2, 3):
        cx = i * 2.4; u = x - cx; col = [BRICK, BLUE, OCHRE, TURQ, DEEP][(i + 2) % 5]; c2 = [OCHRE, SKY, BRICK, WHITE, TURQ][(i + 2) % 5]
        arch = (np.abs(u) < 1.12) & (y < 3.4 - 1.5 * (np.abs(u) / 1.12) ** 1.6 * 1.3) & (y > -5.5); lay(im, arch, col)
        a2 = (np.abs(u) < .94) & (y < 3.1 - 1.4 * (np.abs(u) / .94) ** 1.6 * 1.3) & (y > -5.3); lay(im, a2, CREAM); a3 = (np.abs(u) < .80) & (y < 2.85 - 1.3 * (np.abs(u) / .8) ** 1.6 * 1.3) & (y > -5.15); lay(im, a3, c2 * .9 + 10)
        stem = (np.abs(u + .12 * np.sin(y * 1.6)) < .07) & (y > -5.1) & (y < 1.1); lay(im, stem & a3, GREEN)
        for k in range(5):
            yy = -4.4 + k * 1.05
            for s in (-1, 1):
                p, q = (u * s) * .85 + (y - yy) * .52, -(u * s) * .52 + (y - yy) * .85; leaf = (np.abs(q) < .17 * np.sqrt(np.clip(1 - ((p - .36) / .36) ** 2, 0, 1))) & (p > 0); lay(im, leaf & a3, GREEN if k % 2 else DEEP)
        r = np.hypot(u, y - 1.35); t = np.arctan2(y - 1.35, u); lay(im, star(t, r, 12, .46, .74) & a3, WHITE); lay(im, petals(t, r, 6, .56, .5) & a3, col); lay(im, (r < .2) & a3, OCHRE)
    r = np.hypot(x, y - 4.75); t = np.arctan2(y - 4.75, x)
    for i in range(-3, 4):
        r = np.hypot(x - i * 1.9, y - 4.6); t = np.arctan2(y - 4.6, x - i * 1.9); lay(im, star(t, r, 8, .55, .85), [DEEP, BRICK][i % 2]); lay(im, star(t, r, 8, .38, .62, math.pi / 8), [TURQ, OCHRE][i % 2]); lay(im, r < .2, WHITE)
    b = np.maximum(np.abs(x) / 6.0, np.abs(y) / 5.8); lay(im, b > .965, BRICK); lay(im, (b > .955) & (b < .965), WHITE)
    return tess(im, 6, 5)

def tiles_girih(n=1024, c=(36, 96, 150), c2=(226, 224, 214), c3=(62, 164, 176), c4=(196, 146, 60)):
    """Majolica tile, 2 x 2 m, repeats in both directions: eight pointed stars and crosses."""
    y, x = np.mgrid[0:n, 0:n].astype('f4') / n * 4; im = np.empty((n, n, 3), 'f4'); im[:] = c
    u, v = (x % 1) - .5, (y % 1) - .5; s = (np.maximum(np.abs(u), np.abs(v)) < .335) | (np.abs(u) + np.abs(v) < .474); s2 = (np.maximum(np.abs(u), np.abs(v)) < .30) | (np.abs(u) + np.abs(v) < .425)
    im[s] = c2; im[s2] = c3; r = np.hypot(u, v); t = np.arctan2(v, u); im[petals(t, r, 8, .27, .6)] = c2; im[petals(t, r, 8, .22, .8)] = c4; im[r < .07] = c
    p, q = ((x + .5) % 1) - .5, ((y + .5) % 1) - .5; r = np.hypot(p, q); t = np.arctan2(q, p); im[petals(t, r, 4, .20, .7)] = c2; im[petals(t, r, 4, .15, .8)] = c4
    e = np.minimum(np.minimum((x * 5) % 1, 1 - (x * 5) % 1), np.minimum((y * 5) % 1, 1 - (y * 5) % 1)); rr = np.random.default_rng(4); tone = cv2.resize(rr.normal(1, .05, (20, 20)).astype('f4'), (n, n), interpolation=cv2.INTER_NEAREST)[..., None]
    im = im * tone; im[e < .03] *= .72; return im

def save(name, im):
    os.makedirs(f'{OUT}/{name}', exist_ok=True); cv2.imwrite(f'{OUT}/{name}/Color.jpg', cv2.cvtColor(np.clip(cv2.GaussianBlur(im, (0, 0), .6), 0, 255).astype('u1'), cv2.COLOR_RGB2BGR), [1, 94])
save('mosaic_A', mosaic_a()); save('mosaic_B', mosaic_b()); save('girih_tile', tiles_girih()); save('girih_tile2', tiles_girih(c=(224, 220, 208), c2=(40, 110, 160), c3=(224, 220, 208), c4=(56, 150, 160)))
s = np.hstack([cv2.resize(cv2.imread(f'{OUT}/{n}/Color.jpg'), (600, 580)) for n in ('mosaic_A', 'mosaic_B', 'girih_tile', 'girih_tile2')]); cv2.imwrite(f'{OUT}/_panels/mosaics.jpg', s)
