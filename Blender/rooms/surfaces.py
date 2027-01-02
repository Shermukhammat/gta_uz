"""Pictures for the rooms one can walk into: every surface is one square picture of 512 dots that repeats without a seam, all of them together are
one sheet that Unity reads as an array (one material, one draw call for a whole house, sharp from close by).
    colour = sRGB      alpha = how the surface shines: below half = stone, wood, paint (0 dull .. 127 polished), above = metal (128 dull .. 255 mirror)
    python3 surfaces.py <out.png>          all surfaces, four in a row, in the order of ORDER
Nothing is taken from anywhere: marble, wood and steel are made of noise that closes at its edges, letters from the fonts of this machine."""
import sys, math, subprocess, os
import numpy as np
from scipy.ndimage import map_coordinates, gaussian_filter
from PIL import Image, ImageDraw, ImageFont

N = 512
#        name      metres of one repeat
SIZE = dict(floor=2.0, green=2.0, wood=1.2, stone=2.4, granite=1.2, steel=1.0, boxes=1.2, lattice=1.6, plain=1.0, signs=1.0, seal=1.0, money=1.0)
ORDER = list(SIZE)
COLUMNS = 4
dull = lambda g: round(127 * g)
metal = lambda g: 128 + round(127 * g)
Y, X = np.mgrid[0:N, 0:N].astype(float)


def noise(seed, slope=2.0, low=0.0, high=1e9, sx=1.0, sy=1.0):
    """Clouds that close at the edges, mean 0, deviation 1. slope: big = soft. sx, sy > 1 = stretched along the other axis."""
    f = np.fft.fftfreq(N) * N; k = np.hypot(f[None, :] * sx, f[:, None] * sy); a = np.zeros_like(k); ok = (k > low) & (k < high) & (k > 0); a[ok] = k[ok] ** (-slope)
    z = np.fft.ifft2(np.fft.fft2(np.random.default_rng(seed).standard_normal((N, N))) * a).real; return (z - z.mean()) / z.std()


def bend(z, dx, dy): return map_coordinates(z, [Y + dy, X + dx], mode='grid-wrap', order=1)
def mix(a, b, t): t = np.clip(t, 0, 1)[..., None]; return np.asarray(a, float) * (1 - t) + np.asarray(b, float) * t
def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def picture(rgb, a): return np.dstack([np.clip(rgb, 0, 255), np.broadcast_to(np.asarray(a, float), (N, N))]).round().astype('u1')


def veins(seed, wide, ways, wild=1.6, rough=.35, low=1.0, high=6.0):
    """Lines of a marble. They run through the stone in one direction (ways: how often they cross the picture to the right and upwards), are bent by clouds,
    thin in one place and wide in the next, and end now and then. wide in dots."""
    v = np.zeros((N, N))
    for i, (a, b) in enumerate(ways):
        q = seed + i * 7; z = 2 * math.pi * (a * X + b * Y) / N + wild * noise(q, 2.3, low, high) + rough * noise(q + 1, 1.5, 5, 90); d = np.sin(z / 2 if (a % 2 == 0 and b % 2 == 0) else z); g = np.hypot(*np.gradient(z)) + .004
        w = wide * (.30 + np.clip(noise(q + 3, 2.4, 1, 10) * .7 + .5, 0, 3)); v = np.maximum(v, np.exp(-(d / (g * w)) ** 2) * np.clip(.45 + .55 * noise(q + 4, 1.9, 1, 14), 0, 1))
    return v


def joints(img, n, width=1.2, colour=(120, 112, 100), deep=.75, shift=0, m=None):
    """Joints between n x m slabs; every second row may be shifted by half a slab."""
    m = m or n; d = np.full((N, N), 1e9)
    for j in range(m):
        y = N * j / m; d = np.minimum(d, np.minimum(abs(Y + .5 - y), abs(Y + .5 - y - N)))
    row = np.floor((Y + .5) * m / N); off = (row % 2) * shift * N / n; u = (X + .5 + off) % (N / n); d = np.minimum(d, np.minimum(u, N / n - u))
    return mix(img, colour, smooth(width, width * .4, d) * deep)


def slabs(make, n, seed, tone=.05, m=None, shift=0):
    """Every slab is cut from another place of the same stone and turned."""
    m = m or n; r = np.random.default_rng(seed); out = np.zeros((N, N, 3)); w, h = N // n, N // m
    for j in range(m):
        for i in range(n):
            a, b = r.integers(0, N, 2); q = np.roll(make, (a, b), (0, 1)); q = q[::-1] if r.random() < .5 else q; q = q[:, ::-1] if r.random() < .5 else q
            if n == m and r.random() < .5: q = q.transpose(1, 0, 2)
            x0 = (i * w - (w // 2 if shift and j % 2 else 0)) % N; cols = (np.arange(w) + x0) % N; out[j * h:(j + 1) * h][:, cols] = q[:h, :w] * (1 + r.uniform(-tone, tone))
    return out


def cream():
    base = mix((226, 220, 209), (207, 200, 188), .5 + .32 * bend(noise(3, 2.0, 1), noise(4) * 30, noise(5) * 30)); v = veins(11, 7.0, ((1, 2), (1, 1)), 2.0, .30); w = veins(51, 1.5, ((2, 3), (-1, 2)), 2.6, .5); soft = gaussian_filter(v, 9, mode='wrap')
    return mix(mix(mix(base, (190, 180, 166), soft * .9), (160, 147, 130), v * .55), (128, 113, 96), w * .55)


def floor(): return picture(joints(slabs(cream(), 2, 1, .035), 2, 1.3, (128, 118, 104)), dull(.90))


def jade():
    base = mix((18, 52, 41), (38, 84, 66), .5 + .36 * bend(noise(23, 1.8, 1), noise(24) * 50, noise(25) * 50)); v = veins(31, 5.0, ((2, 1), (1, -2), (1, 3)), 3.4, .6, 1, 9); w = veins(71, 1.3, ((3, 2), (-2, 3), (1, 4)), 4.2, .9, 1, 12)
    return mix(mix(base, (104, 146, 126), v * .50), (196, 214, 200), w * .50)


def green(): return picture(joints(slabs(jade(), 2, 2, .05), 2, 1.1, (12, 30, 24)), dull(.94))


def wood():
    """Walnut: two boards side by side, cut from one trunk, the grain runs upwards."""
    def board(seed, mirror):
        u = (X / (N / 2)) % 1.0; u = 1 - u if mirror else u; way = bend(noise(seed, 2.2, 1, 9, 1, 3.5), 0 * X, 0 * X) * .16
        ring = np.sin((u * 2.1 + .55 * np.sin(u * 2.4 + 1) + way) * 2 * math.pi * 3.2); fine = noise(seed + 1, .7, 6, 1e9, 1, 26); pore = noise(seed + 2, .35, 50, 1e9, 1, 40)
        z = mix((104, 66, 41), (66, 39, 24), .5 + .34 * ring + .16 * fine); z = mix(z, (134, 90, 58), np.clip(.35 * noise(seed + 3, 2.0, 1, 12, 1, 4), 0, 1)); return mix(z, (38, 22, 14), np.clip(pore - 1.5, 0, 1) * .55)
    z = np.where((X < N / 2)[..., None], board(81, False), board(91, True)); z = joints(z, 2, 1.4, (26, 15, 10), .9, m=1); return picture(z, dull(.42))


def stone():
    """Travertine: soft layers and small holes, sawn in slabs of 1.2 x 0.6 m."""
    lay = bend(noise(101, 1.5, 1, 90, 1.0, .12), 0 * X, noise(102, 2.4, 1, 8) * 9); z = mix((221, 208, 185), (196, 180, 154), .5 + .36 * lay); z = mix(z, (232, 222, 203), np.clip(noise(103, 1.6, 2, 60, 1, .2) * .4, 0, 1))
    hole = np.clip(noise(104, .8, 10, 130, 1.0, .35) - 1.75, 0, 1) * np.clip(noise(105, 2.0, 1, 10, 1, .4) + .8, 0, 1.4); z = mix(z, (128, 110, 88), np.clip(hole * 1.5, 0, .85))
    z = slabs(z, 2, 6, .05, 4, 1); return picture(joints(z, 2, 1.25, (118, 104, 84), .8, .5, 4), dull(.22))


def granite():
    """Grey granite, sawn: paving, steps, the foot of the house. Slabs of 0.6 m."""
    a, b, c = noise(111, .15, 20), noise(112, .5, 12), noise(113, .3, 30); z = mix((136, 133, 130), (164, 160, 154), .5 + .3 * b); z = mix(z, (74, 74, 78), np.clip(a - .7, 0, 1)); z = mix(z, (196, 188, 178), np.clip(c - 1.0, 0, 1) * .7)
    return picture(joints(slabs(z, 2, 4, .07), 2, 1.5, (70, 68, 66), .85), dull(.30))


def steel():
    """Brushed steel plates with a row of screws at their edges."""
    z = mix((158, 162, 167), (184, 188, 192), .5 + .26 * noise(121, .35, 2, 1e9, .03, 1) + .12 * noise(122, 2.0, 1, 6)); z = joints(z, 1, 2.2, (54, 57, 62), .95); a = np.full((N, N), float(metal(.50)))
    for i in range(4):
        for x, y in ((18, 64 + i * 128), (N - 18, 64 + i * 128), (64 + i * 128, 18), (64 + i * 128, N - 18)):
            d = np.hypot(X + .5 - x, Y + .5 - y); z = mix(z, (92, 96, 102), smooth(7.4, 6.0, d)); z = mix(z, (204, 208, 212), smooth(5.6, 4.6, d) * (.75 - .25 * (Y - y) / 5)); z = mix(z, (70, 74, 80), (abs((X - x) * .8 + (Y - y) * .6) < .9) & (d < 4.4))
    return picture(z, a)


def font(name, px): return ImageFont.truetype(subprocess.run(['fc-match', '-f', '%{file}', name], capture_output=True, text=True).stdout, int(px))


def boxes():
    """A wall of deposit boxes: four wide, two of them double; number, two locks, a handle. The doors stand 4 mm in front of their frame."""
    z = mix((150, 152, 152), (172, 174, 173), .5 + .28 * noise(131, .3, 2, 1e9, 1, .03)).copy(); a = np.full((N, N), float(metal(.46))); r = np.random.default_rng(5); w, h = N // 4, N // 8; im = Image.new('L', (N, N), 0); d = ImageDraw.Draw(im); f = font('Inter Display:bold', 17)
    brass = np.zeros((N, N)); dark = np.zeros((N, N)); light = np.zeros((N, N)); no = 101
    for i in range(4):
        j = 0
        while j < 8:
            tall = 2 if (i, j) in ((0, 6), (1, 2), (2, 6), (3, 0), (3, 4)) else 1; x0, y0, x1, y1 = i * w, j * h, (i + 1) * w, (j + tall) * h; q = (X >= x0) & (X < x1) & (Y >= y0) & (Y < y1); e = np.minimum(np.minimum(X - x0, x1 - 1 - X), np.minimum(Y - y0, y1 - 1 - Y))
            z[q] *= 1 + r.uniform(-.05, .05); dark += q * smooth(3.4, 1.6, e); light += q * ((Y - y0 > 3) & (Y - y0 < 6) & (e > 2.5)) * .5; dark += q * ((y1 - 1 - Y > 3) & (y1 - 1 - Y < 5) & (e > 2.5)) * .35
            cy = (y0 + y1) / 2; brass += q * (abs(X - x0 - 32) < 21) * (abs(Y - cy) < 12); d.text((x0 + 32, cy), str(no), 255, f, 'mm'); no += 1
            for k in (74, 92): c = np.hypot(X - x0 - k, Y - cy); brass += (c < 7); dark += (c < 7) * (c > 5.8) * .6 + (abs(X - x0 - k) < 1.2) * (abs(Y - cy) < 3.6)
            c = np.hypot(X - x0 - 112, (Y - cy) * .55); light += (c < 5.5) * .7; dark += (c < 7) * (c > 5.5) * .7; j += tall
    z = mix(z, (196, 158, 88), np.clip(brass, 0, 1)); z = mix(z, (236, 238, 238), np.clip(light, 0, 1) * .6); z = mix(z, (26, 28, 30), np.clip(dark, 0, 1)); z = mix(z, (40, 30, 16), np.array(im) / 255.0); a -= 60 * np.clip(dark, 0, 1); return picture(z, np.clip(a, 128, 255))


def petal(px, py, length, back=0.0, grow=0.0):
    """How far inside a petal a point lies, negative = outside. A petal is the overlap of two equal circles, as is the pointed arch of the front: length from tip to tip, its foot at 0."""
    half = length / 2; w = half / math.sqrt(3); R = (half * half + w * w) / (2 * w); y = py - back - half; return np.minimum(R - np.hypot(px - (R - w), y), R - np.hypot(px + (R - w), y)) + grow


def flower(px, py, r, inner=.42):
    """The sign of the bank: a boychechak seen from above, six petals and six small ones between them. Returns big petals, small petals, heart as distances inside (in the same unit)."""
    big = np.full(np.shape(px), -1e9); small = big.copy()
    for i in range(6):
        t = i * math.pi / 3; c, s = math.cos(t), math.sin(t); big = np.maximum(big, petal(px * c - py * s, px * s + py * c, r)); t += math.pi / 6; c, s = math.cos(t), math.sin(t); small = np.maximum(small, petal(px * c - py * s, px * s + py * c, r * inner, r * .10))
    return big, small, r * .085 - np.hypot(px, py)


def lattice():
    """Panjara: brass rings that cross each other, six petals in every ring, in front of dark glass."""
    s, h = N / 7.0, N / 4.0; d = np.full((N, N), 1e9)                                                # seven to four is nearly the root of three: every ring goes through the middle of its six neighbours
    for i in range(-2, 10):
        for j in range(-2, 7):
            for o in (0, .5): d = np.minimum(d, abs(np.hypot(X + .5 - (i + o) * s, (Y + .5 - (j + o) * h) * s * math.sqrt(3) / h) - s))
    bar = smooth(4.6, 3.2, d); hi = smooth(2.2, 0, d); z = mix((20, 24, 24), (150, 112, 56), bar); z = mix(z, (222, 184, 112), hi * .8); return picture(z, np.where(bar > .5, metal(.55), dull(.8)))


#   plain colours, 8 x 8 cells of 64 dots: name, colour, shine
PLAIN = [('white', (238, 236, 230), dull(.25)), ('ceiling', (240, 238, 233), dull(.05)), ('cream', (226, 217, 200), dull(.20)), ('grey', (128, 128, 126), dull(.25)), ('dark', (52, 52, 54), dull(.40)), ('black', (22, 22, 24), dull(.70)), ('rubber', (30, 30, 31), dull(.05)), ('ink', (16, 38, 32), dull(.5)),
         ('brass', (214, 170, 92), metal(.80)), ('bronze', (112, 84, 54), metal(.55)), ('darkbronze', (58, 48, 40), metal(.45)), ('chrome', (214, 218, 222), metal(.92)), ('iron', (96, 98, 102), metal(.45)), ('satin', (172, 176, 180), metal(.60)), ('gold', (240, 190, 82), metal(.86)), ('copper', (176, 104, 66), metal(.7)),
         ('leather', (40, 84, 66), dull(.45)), ('cognac', (142, 84, 48), dull(.45)), ('felt', (34, 62, 54), dull(.02)), ('carpet', (58, 74, 68), dull(.0)), ('red', (176, 36, 30), dull(.5)), ('redlamp', (255, 60, 40), dull(.5)), ('lamp', (255, 255, 255), dull(.2)), ('warmlamp', (255, 236, 204), dull(.2)),
         ('leaf', (58, 96, 44), dull(.35)), ('leaf2', (92, 128, 58), dull(.35)), ('earth', (62, 48, 36), dull(.0)), ('clay', (196, 186, 170), dull(.3)), ('paper', (244, 241, 232), dull(.1)), ('blue', (44, 78, 120), dull(.3)), ('plastic', (206, 206, 202), dull(.45)), ('bag', (44, 46, 50), dull(.15)),
         ('screenback', (34, 36, 40), dull(.5)), ('walnut', (84, 52, 33), dull(.42)), ('darkwalnut', (54, 33, 22), dull(.42)), ('glassgreen', (70, 104, 92), dull(.95)), ('darkglass', (18, 24, 25), dull(1.0)), ('sand', (206, 190, 160), dull(.1)), ('roof', (134, 130, 124), dull(.05)), ('moss', (78, 104, 52), dull(.05))]
CELL = {n: i for i, (n, *_) in enumerate(PLAIN)}


def plain():
    z = np.zeros((N, N, 4)); g = noise(141, 1.0, 4) * 1.2
    for i, (n, c, a) in enumerate(PLAIN): x, y = i % 8 * 64, i // 8 * 64; z[y:y + 64, x:x + 64] = (*c, a); z[y:y + 64, x:x + 64, :3] *= 1 + g[y:y + 64, x:x + 64, None] * .008
    return np.clip(z, 0, 255).round().astype('u1')


#   pictures: name -> x, y, w, h in dots of their sheet
SIGNS = dict(kassa1=(0, 0, 128, 44), kassa2=(128, 0, 128, 44), kassa3=(256, 0, 128, 44), kassa4=(384, 0, 128, 44), rates=(0, 46, 200, 150), atm=(202, 46, 150, 190), plan=(354, 46, 158, 104), vault=(354, 152, 158, 40), exit=(354, 194, 110, 42), service=(0, 198, 200, 38), head=(0, 238, 200, 38),
             screen=(0, 278, 168, 104), poster1=(170, 238, 110, 156), poster2=(282, 238, 110, 156), poster3=(394, 238, 118, 156), clock=(0, 384, 128, 128), keys=(130, 396, 120, 40), panel=(252, 396, 84, 116), logo=(338, 396, 116, 116), frost=(456, 396, 56, 116), sheet=(130, 438, 120, 74))
MONEY = dict(top=(0, 0, 256, 180), side=(0, 182, 256, 120), end=(0, 304, 180, 120), gold=(258, 0, 160, 76), goldend=(258, 78, 90, 76), heaptop=(258, 156, 254, 180), coins=(182, 340, 120, 120), band=(304, 340, 120, 60))
INK, CREAM, BRASS, GREEN, DEEP = (20, 44, 36), (244, 239, 226), (206, 164, 88), (28, 96, 72), (14, 40, 32)


class Draw:
    """Drawn four times as large and made smaller, so that edges are soft."""
    K = 4

    def __init__(s, back, a): s.im = Image.new('RGB', (N * s.K, N * s.K), back); s.a = Image.new('L', (N * s.K, N * s.K), a); s.d, s.e = ImageDraw.Draw(s.im), ImageDraw.Draw(s.a)
    def box(s, x0, y0, x1, y1, c, a=None, r=0):
        q = [v * s.K for v in (x0, y0, x1, y1)]; q[2] -= 1; q[3] -= 1; s.d.rounded_rectangle(q, r * s.K, c)
        if a is not None: s.e.rounded_rectangle(q, r * s.K, a)
    def text(s, x, y, words, px, c, name='Inter Display:semibold', anchor='mm', track=0, most=None):
        f = font(name, px * s.K); w = sum(f.getlength(q) for q in words) + track * s.K * (len(words) - 1)
        if most and w > most * s.K: return s.text(x, y, words, px * most * s.K / w, c, name, anchor, track)
        if not track: s.d.text((x * s.K, y * s.K), words, c, f, anchor); return
        q = x * s.K - (w / 2 if anchor[0] == 'm' else 0)
        for ch in words: s.d.text((q, y * s.K), ch, c, f, 'l' + anchor[1]); q += f.getlength(ch) + track * s.K
    def flower(s, x, y, r, c, heart=None):
        K = s.K; n = int(r * K) + 2; v, u = np.mgrid[-n:n + 1, -n:n + 1].astype(float); big, small, mid = flower(u, -v, r * K); m = np.clip(np.maximum(np.where(big > .018 * r * K, big, -9) - 0, 0) * 1.0, 0, 1); gap = (small > -.03 * r * K) & (small < .02 * r * K); m = np.where(gap, 0, np.maximum(m, np.clip(small - .02 * r * K, 0, 1)))
        ring = np.hypot(u, v); m = np.where(ring < r * K * .135, 0, m); m = np.maximum(m, np.clip(mid, 0, 1)); s.im.paste(Image.new('RGB', (2 * n + 1,) * 2, c), (int(x * K) - n, int(y * K) - n), Image.fromarray((m * 255).astype('u1')))
    def done(s): return np.dstack([np.array(s.im.resize((N, N), Image.LANCZOS)), np.array(s.a.resize((N, N), Image.BOX))])


SERIF = 'Bitstream Charter:bold'


def signs():
    s = Draw((40, 40, 42), dull(.3))
    for i in range(4): x, y, w, h = SIGNS[f'kassa{i + 1}']; s.box(x, y, x + w, y + h, DEEP, dull(.6)); s.text(x + 12, y + h / 2 + 1, 'KASSA', 24, CREAM, SERIF, 'lm', 1); s.text(x + w - 20, y + h / 2 + 1, str(i + 1), 34, BRASS, SERIF)
    x, y, w, h = SIGNS['rates']; s.box(x, y, x + w, y + h, (10, 14, 14), dull(.7)); s.box(x, y, x + w, y + 28, DEEP); s.text(x + 10, y + 14, 'VALYUTA KURSI', 15, CREAM, 'Inter Display:bold', 'lm'); s.text(x + 104, y + 39, 'OLISH', 10, (150, 170, 160)); s.text(x + 166, y + 39, 'SOTISH', 10, (150, 170, 160))
    for i, (n, a, b) in enumerate((('USD', '12 640', '12 720'), ('EUR', '13 610', '13 790'), ('RUB', '148', '159'), ('KZT', '23,1', '25,4'))): q = y + 58 + i * 24; s.text(x + 12, q, n, 17, CREAM, 'Inter Display:bold', 'lm'); s.text(x + 104, q, a, 16, (255, 190, 90)); s.text(x + 166, q, b, 16, (255, 190, 90))
    # the front of a cash machine: screen, slot, keys
    x, y, w, h = SIGNS['atm']; s.box(x, y, x + w, y + h, (196, 200, 202), metal(.35)); s.box(x, y, x + w, y + 30, GREEN, dull(.6)); s.text(x + w / 2, y + 15, 'BANKOMAT', 19, CREAM, 'Inter Display:bold', most=130); s.box(x + 14, y + 38, x + 106, y + 108, (22, 24, 26), dull(.9), 3); s.box(x + 20, y + 44, x + 100, y + 102, (22, 92, 72)); s.text(x + 60, y + 60, 'Kartani', 13, CREAM); s.text(x + 60, y + 76, 'kiriting', 13, CREAM); s.flower(x + 60, y + 92, 8, BRASS)
    s.box(x + 114, y + 44, x + 140, y + 52, (20, 20, 22), dull(.2), 2); s.box(x + 114, y + 60, x + 140, y + 64, (70, 190, 130)); s.box(x + 114, y + 82, x + 140, y + 88, (20, 20, 22), dull(.2), 2); s.box(x + 14, y + 166, x + 136, y + 180, (26, 28, 30), dull(.3), 3)
    for i in range(12): s.box(x + 34 + i % 3 * 20, y + 116 + i // 3 * 12, x + 50 + i % 3 * 20, y + 126 + i // 3 * 12, (236, 236, 232) if i < 9 or i == 10 else (190, 50, 40) if i == 9 else (60, 150, 90), dull(.4), 1.5)
    x, y, w, h = SIGNS['plan']; s.box(x, y, x + w, y + h, (18, 60, 48), dull(.8)); s.text(x + 10, y + 20, 'NAVBAT', 13, (170, 200, 186), anchor='lm'); s.text(x + 10, y + 58, 'A 047', 40, CREAM, 'Inter Display:bold', 'lm'); s.text(x + 10, y + 90, '2-kassaga', 16, (255, 196, 96), anchor='lm')
    x, y, w, h = SIGNS['vault']; s.box(x, y, x + w, y + h, DEEP, dull(.6)); s.text(x + w / 2, y + h / 2 + 1, 'XAZINA', 26, BRASS, SERIF, track=4)
    x, y, w, h = SIGNS['exit']; s.box(x, y, x + w, y + h, (22, 128, 74), dull(.5)); s.text(x + w / 2, y + h / 2, 'CHIQISH', 23, (250, 255, 250), 'Inter Display:bold')
    for n, t in (('service', 'XIZMAT XONASI'), ('head', 'DIREKTOR')): x, y, w, h = SIGNS[n]; s.box(x, y, x + w, y + h, (196, 158, 90), metal(.6)); s.text(x + w / 2, y + h / 2 + 1, t, 20, (36, 26, 12), SERIF, track=1.5)
    x, y, w, h = SIGNS['screen']; s.box(x, y, x + w, y + h, (236, 240, 238), dull(.7)); s.box(x, y, x + w, y + 14, GREEN); s.box(x, y + 14, x + 34, y + h, (216, 226, 220)); [s.box(x + 5, y + 22 + i * 12, x + 29, y + 27 + i * 12, (150, 172, 162)) for i in range(6)]; [s.box(x + 42, y + 22 + i * 10, x + 42 + (110, 92, 118, 76, 104, 88)[i], y + 27 + i * 10, (120, 132, 128) if i else (30, 60, 50)) for i in range(6)]; s.box(x + 120, y + 84, x + 160, y + 97, (232, 150, 40), r=3)
    # three posters: savings, a loan for a car, a card
    x, y, w, h = SIGNS['poster1']; s.box(x, y, x + w, y + h, (16, 62, 50), dull(.5)); s.flower(x + 55, y + 56, 42, BRASS); s.text(x + 55, y + 116, 'Omonat', 22, CREAM, SERIF); s.text(x + 55, y + 138, 'yiliga 22 %', 14, (255, 206, 120))
    x, y, w, h = SIGNS['poster2']; s.box(x, y, x + w, y + h, (238, 232, 216), dull(.5)); s.box(x, y + 96, x + w, y + h, (186, 56, 36)); s.d.polygon([(q[0] * 4, q[1] * 4) for q in ((x + 14, y + 78), (x + 20, y + 62), (x + 38, y + 58), (x + 50, y + 44), (x + 76, y + 44), (x + 88, y + 60), (x + 98, y + 66), (x + 98, y + 78))], (30, 60, 52)); [s.d.ellipse([(x + q - 9) * 4, (y + 69) * 4, (x + q + 9) * 4, (y + 87) * 4], (24, 24, 26), (200, 200, 196), 10) for q in (32, 80)]; s.text(x + 55, y + 116, 'Avtokredit', 19, CREAM, SERIF); s.text(x + 55, y + 137, '60 oygacha', 14, (255, 224, 190)); s.text(x + 55, y + 22, 'Yangi mashina', 13, (40, 50, 46))
    x, y, w, h = SIGNS['poster3']; s.box(x, y, x + w, y + h, (226, 158, 62), dull(.5)); s.box(x + 16, y + 30, x + 102, y + 84, (20, 72, 58), r=6); s.flower(x + 84, y + 48, 11, (240, 200, 120)); s.box(x + 24, y + 44, x + 38, y + 54, (230, 196, 120), r=2); s.text(x + 24, y + 72, '8600 •••• 4701', 8, CREAM, anchor='lm'); s.text(x + 59, y + 110, 'Karta', 24, (40, 24, 8), SERIF); s.text(x + 59, y + 134, 'bir kunda', 15, (70, 40, 12))
    # clock, ten past ten
    x, y, w, h = SIGNS['clock']; c = (x + 64, y + 64); s.d.ellipse([(c[0] - 62) * 4, (c[1] - 62) * 4, (c[0] + 62) * 4, (c[1] + 62) * 4], (196, 158, 90)); s.d.ellipse([(c[0] - 55) * 4, (c[1] - 55) * 4, (c[0] + 55) * 4, (c[1] + 55) * 4], (244, 240, 230))
    for i in range(12): t = i * math.pi / 6; r0 = 38 if i % 3 == 0 else 44; s.d.line([((c[0] + math.sin(t) * r) * 4, (c[1] - math.cos(t) * r) * 4) for r in (r0, 50)], INK, 14 if i % 3 == 0 else 7)
    for t, r, b in ((-.96, 28, 20), (1.05, 42, 13)): s.d.line([(c[0] * 4, c[1] * 4), ((c[0] + math.sin(t) * r) * 4, (c[1] - math.cos(t) * r) * 4)], INK, b)
    x, y, w, h = SIGNS['keys']; s.box(x, y, x + w, y + h, (46, 48, 52), dull(.3)); [s.box(x + 4 + i * 8.1, y + 4 + j * 8.4, x + 10.6 + i * 8.1, y + 10.8 + j * 8.4, (84, 88, 94), r=1) for i in range(14) for j in range(4)]
    # the key panel beside the vault door
    x, y, w, h = SIGNS['panel']; s.box(x, y, x + w, y + h, (60, 64, 68), metal(.4)); s.box(x + 8, y + 8, x + 76, y + 36, (12, 40, 26), dull(.9)); s.text(x + 42, y + 22, 'YOPIQ', 16, (90, 240, 140), 'JetBrains Mono:bold'); [s.box(x + 12 + i % 3 * 22, y + 44 + i // 3 * 17, x + 28 + i % 3 * 22, y + 57 + i // 3 * 17, (206, 210, 212), dull(.4), 2) for i in range(12)]
    x, y, w, h = SIGNS['logo']; s.box(x, y, x + w, y + h, DEEP, dull(.7)); s.flower(x + 58, y + 58, 52, BRASS)
    x, y, w, h = SIGNS['frost']; s.box(x, y, x + w, y + h, (188, 200, 196), dull(.6)); [s.box(x, y + 40 + i * 9, x + w, y + 44 + i * 9, (214, 222, 219)) for i in range(5)]
    x, y, w, h = SIGNS['sheet']; s.box(x, y, x + w, y + h, (246, 244, 238), dull(.1)); [s.box(x + 8, y + 10 + i * 7, x + (110, 104, 96, 108, 70, 100, 90, 60)[i], y + 12 + i * 7, (130, 134, 138)) for i in range(8)]
    return s.done()


def seal():
    """The round floor of the hall: the flower in brass and light stone on green marble. Outside the circle lies the stone of the floor."""
    c = N / 2; px, py = X + .5 - c, c - Y - .5; r = np.hypot(px, py); R = c - 1; g, f = jade(), cream(); z = np.where((r < R)[..., None], g, floor()[..., :3].astype(float)); a = np.full((N, N), float(dull(.92))); big, small, mid = flower(px, py, R * .74)
    def put(m, colour, shine=None): nonlocal z, a; z = mix(z, colour, m); a = np.where(m > .5, shine, a) if shine is not None else a
    light = f; line = lambda d, w: smooth(w + .8, w - .4, abs(d))
    z = mix(z, light, smooth(-.5, .5, big)); put(line(big, 2.0), (214, 170, 92), metal(.72)); z = mix(z, np.roll(g, 90, 0) * 1.25, smooth(-.5, .5, small)); put(line(small, 1.7), (214, 170, 92), metal(.72)); put(smooth(-.5, .5, mid), (214, 170, 92), metal(.72))
    put(line(r - R * .80, 2.2), (214, 170, 92), metal(.72)); z = np.where((r > R * .86)[..., None] & (r < R)[..., None], light, z); put(line(r - R * .86, 1.8), (214, 170, 92), metal(.72)); put(line(r - R * .985, 2.0), (214, 170, 92), metal(.72)); return picture(z, a)


def money():
    """Bundles of our own invented notes (only numbers, a frame and the flower), gold bars, coins."""
    s = Draw((60, 60, 58), dull(.2)); note, edge = (150, 186, 168), (206, 216, 204)
    def one(x, y, w, h, c=note): s.box(x, y, x + w, y + h, edge); s.box(x + 2, y + 2, x + w - 2, y + h - 2, c); s.box(x + 5, y + 5, x + w - 5, y + h - 5, tuple(int(v * .86) for v in c)); s.flower(x + w * .76, y + h / 2, h * .34, edge); s.text(x + w * .255, y + h * .52, '100 000', h * .30, (24, 62, 50), 'Inter Display:bold', most=w * .36); s.box(x + w * .47, y, x + w * .60, y + h, (236, 226, 190)); s.box(x + w * .47, y, x + w * .485, y + h, (190, 120, 60))
    x, y, w, h = MONEY['top']; [one(x + i * 128 + 1, y + j * 60 + 1, 126, 58, (150, 186, 168) if (i + j) % 3 else (158, 190, 160)) for i in range(2) for j in range(3)]
    x, y, w, h = MONEY['side']; s.box(x, y, x + w, y + h, (216, 220, 206))
    for j in range(6):
        for i in range(2): q = (x + i * 128, y + j * 20); [s.box(q[0] + 1, q[1] + 1 + k * 2, q[0] + 127, q[1] + 1.8 + k * 2, (158, 178, 162)) for k in range(9)]; s.box(q[0] + 60, q[1], q[0] + 76, q[1] + 19, (236, 226, 190)); s.box(q[0], q[1] + 19, q[0] + 128, q[1] + 20, (70, 84, 76)); s.box(q[0] + 127, q[1], q[0] + 128, q[1] + 20, (70, 84, 76))
    x, y, w, h = MONEY['end']; s.box(x, y, x + w, y + h, (216, 220, 206))
    for j in range(6):
        for i in range(3): q = (x + i * 60, y + j * 20); [s.box(q[0] + 1, q[1] + 1 + k * 2, q[0] + 59, q[1] + 1.8 + k * 2, (158, 178, 162)) for k in range(9)]; s.box(q[0], q[1] + 19, q[0] + 60, q[1] + 20, (70, 84, 76)); s.box(q[0] + 59, q[1], q[0] + 60, q[1] + 20, (70, 84, 76))
    for n in ('gold', 'goldend'): x, y, w, h = MONEY[n]; s.box(x, y, x + w, y + h, (206, 154, 58), metal(.8)); s.box(x + 5, y + 5, x + w - 5, y + h - 5, (238, 188, 84), metal(.86), 3)
    x, y, w, h = MONEY['gold']; s.flower(x + 30, y + 38, 20, (196, 142, 50)); s.text(x + 102, y + 28, 'OLTIN', 20, (176, 122, 36), SERIF); s.text(x + 102, y + 52, '999,9', 18, (176, 122, 36), SERIF)
    x, y, w, h = MONEY['heaptop']; r = np.random.default_rng(3); [one(x + r.uniform(0, w - 100), y + r.uniform(0, h - 48), 98, 46, (150, 186, 168) if k % 3 else (190, 176, 150)) for k in range(34)]
    x, y, w, h = MONEY['coins']; s.box(x, y, x + w, y + h, (120, 92, 48)); [s.d.ellipse([q * 4 for q in (a, b, a + 20, b + 20)], (222, 184, 104), (120, 90, 40), 6) for a, b in zip(r.uniform(x, x + w - 20, 90), r.uniform(y, y + h - 20, 90))]
    x, y, w, h = MONEY['band']; s.box(x, y, x + w, y + h, (236, 226, 190)); return s.done()


def sheet():
    """All surfaces, four in a row, in the order of ORDER: the first one top left."""
    rows = -(-len(ORDER) // COLUMNS); out = np.zeros((rows * N, COLUMNS * N, 4), 'u1')
    for i, n in enumerate(ORDER): x, y = i % COLUMNS * N, i // COLUMNS * N; out[y:y + N, x:x + N] = globals()[n]()
    return out


if __name__ == '__main__':
    z = sheet(); Image.fromarray(z).save(sys.argv[1], optimize=True); print('surfaces', z.shape, os.path.getsize(sys.argv[1]) // 1024, 'KB')
