"""Ornament pictures for landmarks, all drawn here: dome tiles, inscription-like bands, frieze, water, spray. python3 -I prep_domes.py texture_folder"""
import sys, os, math
import numpy as np, cv2
OUT = sys.argv[1]
C = lambda *c: np.array(c, 'f4')
TURQ, DTURQ, BLUE, DEEP, WHITE, SAND, GOLD, SKY = C(52, 158, 168), C(34, 122, 140), C(36, 92, 156), C(22, 50, 100), C(230, 228, 218), C(206, 186, 146), C(200, 152, 62), C(110, 186, 198)

def save(n, im, blur=.6):
    os.makedirs(f'{OUT}/{n}', exist_ok=True); im = np.clip(cv2.GaussianBlur(im.astype('f4'), (0, 0), blur), 0, 255).astype('u1'); cv2.imwrite(f'{OUT}/{n}/Color.jpg', cv2.cvtColor(im, cv2.COLOR_RGB2BGR), [1, 94])

def tone(h, w, cell, amt, seed):
    r = np.random.default_rng(seed).normal(1, amt, (h // cell + 1, w // cell + 1)).astype('f4'); return cv2.resize(r, (w, h), interpolation=cv2.INTER_NEAREST)[..., None]

def chorsu(w=512, h=1280):
    """One of 32 dome strips: rib in the middle, bands of triangles and diamonds, darker at the foot. v up."""
    y, x = np.mgrid[0:h, 0:w].astype('f4'); u = x / w * 2 - 1; v = 1 - y / h; im = np.empty((h, w, 3), 'f4'); im[:] = TURQ
    im[(np.abs(u) < .5)] = DTURQ
    for k in range(11):                                     # stacked chevrons
        v0 = .04 + k * .086; d = v - v0 - (1 - np.abs(u)) * .055; im[(d > 0) & (d < .018)] = WHITE; im[(d > .018) & (d < .034)] = [BLUE, GOLD, DEEP][k % 3]
        q = np.abs(u) / .34 + np.abs(v - v0 - .060) / .020; im[q < 1] = [DEEP, BLUE][k % 2]; im[q < .62] = [SKY, WHITE][k % 2]; im[q < .28] = GOLD
    e = 1 - np.abs(u); im[e < .10] = WHITE; im[e < .06] = BLUE; im[v < .022] = WHITE; im[v < .014] = DEEP
    g = ((x % 16) < 1.2) | ((y % 16) < 1.2); im = im * tone(h, w, 16, .07, 3); im[g] *= .80; return im

def ribbed(base, line, w=512, h=768, n=8, seed=5, star=True):
    """Smooth ribbed dome tiles: n ribs, thin light lines, a row of diamonds near the foot."""
    y, x = np.mgrid[0:h, 0:w].astype('f4'); t = (x / w * n) % 1; v = 1 - y / h; r = np.sin(t * math.pi); im = base * (.66 + .42 * r)[..., None]; im = im * tone(h, w, 12, .05, seed)
    if star:
        for v0, s in ((.10, .045), (.20, .03)): q = np.abs(t - .5) / .30 + np.abs(v - v0) / s; im[q < 1] = line; im[q < .66] = base * .6; im[q < .34] = GOLD
        im[(v < .035)] = line; im[(v < .025)] = base * .5
    im[(t < .03) | (t > .97)] = line * .8; return im

def band(w=1024, h=256, bg=DEEP, fg=WHITE, seed=2, n=8, S=4):
    """Tile band: eight pointed stars and flowers on two crossing vines, beads along the edges."""
    W, H = w * S, h * S; im = np.empty((H, W, 3), 'f4'); im[:] = bg; F = lambda c: [float(q) for q in c]; cy = H * .5; st = W / n; A = H * .17
    vine = lambda x, k: cy + math.sin(x / st * math.pi + k * math.pi) * A
    for k in (0, 1):
        pts = np.array([(x, vine(x, k)) for x in range(-20, W + 21, 8)], 'i4'); cv2.polylines(im, [pts], False, F(SKY), int(H * .024), cv2.LINE_AA)
        for i in range(-1, n * 4 + 2):                                # leaves along the vine
            x = (i + .5) * st / 4; y = vine(x, k); d = math.cos(x / st * math.pi + k * math.pi) * A * math.pi / st; a = math.degrees(math.atan(d)); q = 1 if i % 2 else -1
            cv2.ellipse(im, (int(x + 6), int(y + q * H * .045)), (int(H * .050), int(H * .020)), a + q * 38, 0, 360, F(fg if i % 4 < 2 else SKY), -1, cv2.LINE_AA)
    for i in range(-1, n + 1):
        x = (i + 1.0) * st; R = H * (.215 if i % 2 else .165); star = lambda r, t0: np.array([(x + math.cos(t0 + t * math.pi / 8) * (r if t % 2 == 0 else r * .72), cy + math.sin(t0 + t * math.pi / 8) * (r if t % 2 == 0 else r * .72)) for t in range(16)], 'i4')
        if i % 2: cv2.fillPoly(im, [star(R * 1.16, 0)], F(bg), cv2.LINE_AA); cv2.fillPoly(im, [star(R, 0)], F(fg), cv2.LINE_AA); cv2.fillPoly(im, [star(R * .78, 0)], F(TURQ if bg is DEEP else DEEP), cv2.LINE_AA); cv2.circle(im, (int(x), int(cy)), int(R * .38), F(fg), -1, cv2.LINE_AA); cv2.circle(im, (int(x), int(cy)), int(R * .22), F(GOLD), -1, cv2.LINE_AA)
        else:
            cv2.circle(im, (int(x), int(cy)), int(R * 1.02), F(bg), -1, cv2.LINE_AA)
            for t in range(8): a = t * 45; cv2.ellipse(im, (int(x + math.cos(math.radians(a)) * R * .55), int(cy + math.sin(math.radians(a)) * R * .55)), (int(R * .40), int(R * .17)), a, 0, 360, F(GOLD if t % 2 else fg), -1, cv2.LINE_AA)
            cv2.circle(im, (int(x), int(cy)), int(R * .22), F(SKY), -1, cv2.LINE_AA)
    for y0, y1, c in ((0, .055, GOLD), (.055, .075, bg * .55), (.945, 1, GOLD), (.925, .945, bg * .55), (.135, .150, SKY), (.850, .865, SKY)): im[int(H * y0):int(H * y1)] = c
    for i in range(n * 8): [cv2.circle(im, (int((i + .5) * st / 8), int(H * y)), int(H * .017), F(fg), -1, cv2.LINE_AA) for y in (.105, .895)]
    return cv2.resize(im, (w, h), interpolation=cv2.INTER_AREA)

def frieze(n=768, base=(222, 214, 196), dark=(150, 132, 104)):
    """Carved plaster: interlaced stars, light on dark."""
    y, x = np.mgrid[0:n, 0:n].astype('f4') / n * 3; im = np.empty((n, n, 3), 'f4'); im[:] = dark; u, v = (x % 1) - .5, (y % 1) - .5
    for a in np.arange(8) * math.pi / 4: d = np.abs(u * math.cos(a) + v * math.sin(a) - .33); m = d < .035; im[m & (np.hypot(u, v) < .50)] = base
    r = np.hypot(u, v); th = np.arctan2(v, u); im[r < .20 + .06 * np.cos(8 * th)] = base; im[r < .15 + .05 * np.cos(8 * th)] = C(*dark) * 1.1; im[r < .06] = base; e = np.minimum(np.abs(np.abs(u) - .5), np.abs(np.abs(v) - .5)); im[e < .03] = base; return im

def circus(w=256, h=768):
    y, x = np.mgrid[0:h, 0:w].astype('f4'); u = np.abs(x / w * 2 - 1); v = 1 - y / h; im = np.empty((h, w, 3), 'f4'); im[:] = C(44, 112, 176); im[u < .5] = C(56, 130, 192); im = im * tone(h, w, 32, .03, 7); im[(y % 96) < 2.2] *= .85; im[u > .86] = WHITE; im[(v < .05)] = WHITE; im[(v > .05) & (v < .075)] = GOLD; return im

def water(n=512):
    r = np.random.default_rng(3); a = sum(cv2.resize(r.normal(0, 1, (k, k)).astype('f4'), (n, n), interpolation=cv2.INTER_CUBIC) * w for k, w in ((8, .5), (20, .6), (48, .5), (110, .35))); a = (a - a.min()) / (a.max() - a.min()); return C(34, 92, 104) * (.75 + .5 * a)[..., None] + (np.clip(a - .72, 0, 1) * 420)[..., None]

save('orn_chorsu', chorsu()); save('orn_dome_t', ribbed(TURQ, WHITE)); save('orn_dome_b', ribbed(C(60, 150, 204), WHITE, n=8, seed=9, star=False)); save('orn_band', band()); save('orn_band2', band(bg=TURQ * .8, fg=WHITE, seed=6)); save('orn_frieze', frieze()); save('orn_circus', circus()); save('orn_water', water(), 1.2)
p = np.hstack([cv2.resize(cv2.imread(f'{OUT}/{n}/Color.jpg'), (240, 480)) for n in ('orn_chorsu', 'orn_dome_t', 'orn_dome_b', 'orn_band', 'orn_band2', 'orn_frieze', 'orn_circus', 'orn_water')]); cv2.imwrite(f'{OUT}/_panels/orn.jpg', p)
