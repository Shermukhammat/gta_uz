"""The paint of the four fighters: writes Planes/Models/<id>_albedo.png and <id>_mask.png. Every spot of the picture knows where it lies on the plane, so colours, plates and dirt
run on over all seams:    python3 Blender/planes/paint.py <Assets> [ids] [out=<folder>]
Takes the whole skin from the first version of the models (git show WHOLE:...), before doors, roofs and flaps were cut out of it; the places in the picture have stayed the same. Small
patches of plain colour (wheels, cockpit, pipes) are not touched. Both sides of a plane share parts of the picture, so the pattern is the same left and right and the number reads
the same from both sides. Can be run again at any time. Needs numpy, scipy, Pillow.
mask: green = metal, blue = shines by itself, alpha = smooth."""
import sys, os, io, subprocess, tempfile, numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as nd
H = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, H)
import gear as G
WHOLE, W, HI, SS = '8069d1b', 2048, 1024, 2
C = lambda *a: np.array(a, float)

# colours as they look in flat light (0..255). fin = (lowest y, smallest |x|) of the upright fins. hot = (z from, z to, |x| middle, y middle, radius): burnt metal round the engines
JET = dict(
    j10=dict(was=(168, 179, 184), top=C(112, 121, 129), low=C(146, 155, 161), camo='soft', dark=C(92, 101, 109), nose=(6.95, C(70, 74, 78)), edge=C(128, 134, 138), band=.16, fin=(.95, 0), line=.30, metal=10, smooth=.30,
             number='88', hot=[(-7.3, -5.4, 0, .05, 1.0)], round=[('top', 3.3, -3.3, .46)], lights=[], grey=.25, seed=4),
    su57=dict(was=(176, 190, 199), top=C(126, 142, 156), low=C(136, 152, 165), camo='pixel', dark=C(58, 72, 88), mid=C(92, 108, 124), nose=(9.7, C(146, 154, 160)), edge=C(112, 119, 124), band=.20, fin=(.55, 1.5), line=.24, metal=14, smooth=.30,
              number='808', hot=[(-7.9, -3.9, 1.35, 0, .95)], round=[('top', 5.0, -3.6, .46), ('low', 5.0, -3.6, .46)], lights=[], rest=[(0, 0, 1626, 845), (1626, 570, 2036, 716)], grey=.15, seed=9),
    f22=dict(was=(143, 151, 156), top=C(112, 118, 123), low=C(108, 114, 119), camo='blobs', patches=[(0, 7.6, 1.2, 1.1), (1.0, 2.6, 2.0, 1.7), (4.0, -2.6, 1.9, 1.7), (0, -2.6, 1.5, 1.8), (3.6, -7.0, 1.3, 1.2), (2.4, -5.0, .8, 1.1)], dark=C(78, 84, 90), nose=(9.3, C(98, 104, 109)), edge=C(134, 139, 142), band=.22, fin=(.75, 1.2), line=.22, metal=50, smooth=.34,
             number='080', hot=[(-7.2, -4.7, .56, .1, .75)], round=[('top', 4.7, -2.4, .44), ('low', 4.7, -2.4, .44)], lights=[('side', 6.9, 7.8, .0, .07)], grey=.5, seed=11),
    f35=dict(was=(150, 158, 163), top=C(92, 97, 100), low=C(90, 95, 98), camo='none', dark=C(80, 85, 88), nose=(7.6, C(84, 89, 92)), edge=C(106, 110, 112), band=.20, fin=(.75, .9), line=.16, tape=C(109, 113, 115), metal=50, smooth=.33,
             number='808', hot=[(-7.2, -6.0, 0, .1, .8)], round=[('top', 3.9, -2.2, .40), ('low', 3.9, -2.2, .40)], lights=[], grey=.5, seed=7))


def old(path):
    """A file of the first version, out of git."""
    return subprocess.run(['git', '-C', H, 'show', f'{WHOLE}:Game/Assets/Planes/Models/{path}'], capture_output=True, check=True).stdout


def whole(i):
    with tempfile.NamedTemporaryFile(suffix='.kmesh') as f: f.write(old(i + '.kmesh')); f.flush(); return G.read(f.name)[0]


# ---------------------------------------------------------------- where each spot of the picture lies
def spread(l, large=False):
    """-> covered (h, w), place and normal of each spot, triangles that are painted, triangles with plain colour. Where two parts share a spot the outer one counts, or with large the larger one, and what looks up before the rest."""
    w, h = W * SS, HI * SS; T = np.concatenate([t for m, t in l['s'] if m != 'glass']); u = l['u'][T] * [w, -h] + [0, h]; e, f = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]; size = np.abs(e[:, 0] * f[:, 1] - e[:, 1] * f[:, 0]) / 2; span = np.ptp(u, axis=1).max(1)
    p = l['p'][T]; real = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1) / 2; big = (size > 1e-3) & (size / np.maximum(real, 1e-9) > 150); P = np.zeros((h, w, 3), 'f4'); N = np.zeros((h, w, 3), 'f4'); best = np.full((h, w), -9., 'f4')
    flat = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]); flat /= np.maximum(np.linalg.norm(flat, axis=1, keepdims=True), 1e-9)
    for k in np.nonzero(big)[0]:
        t = u[k]; x0, y0 = np.maximum(np.floor(t.min(0) - 1).astype(int), 0); x1, y1 = np.minimum(np.ceil(t.max(0) + 1).astype(int), [w - 1, h - 1]); a = e[k, 0] * f[k, 1] - e[k, 1] * f[k, 0]; X, Y = np.meshgrid(np.arange(x0, x1 + 1) + .5 - t[0, 0], np.arange(y0, y1 + 1) + .5 - t[0, 1])
        b = (X * f[k, 1] - Y * f[k, 0]) / a; c = (Y * e[k, 0] - X * e[k, 1]) / a; edge = max(1.2 / max(span[k], 1), .002); q = np.stack([1 - b - c, b, c], -1); inside = q.min(-1) > -edge
        if not inside.any(): continue
        q = np.clip(q, 0, 1); q /= q.sum(-1, keepdims=True); pos = q @ p[k]; far = pos @ flat[k] if not large else np.full(b.shape, size[k] * (1 + 20 * max(flat[k][1], 0))); s = (slice(y0, y1 + 1), slice(x0, x1 + 1)); new = inside & (far > best[s]); best[s][new] = far[new]; P[s][new] = pos[new]; n = q @ l['n'][T[k]]; N[s][new] = n[new]
    N /= np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-6); return best > -9, P, N, T[big], T[~big]


def open_sky(l, P, N, many=90, cell=.07, near=.16):
    """How much of the sky each spot sees, 0 to 1: maps of depth from many sides."""
    T = np.concatenate([t for _, t in l['s']]); p = l['p'][T]; area = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1) / 2; rnd = np.random.default_rng(1); n = np.ceil(area / .0012).astype(int) + 1; k = np.repeat(np.arange(len(T)), n); a, b = rnd.random((2, len(k))); s = a + b > 1; a[s], b[s] = 1 - a[s], 1 - b[s]
    Q = (p[k, 0] + a[:, None] * (p[k, 1] - p[k, 0]) + b[:, None] * (p[k, 2] - p[k, 0])).astype('f4'); i = np.arange(many) + .5; y = 1 - 2 * i / many; r = np.sqrt(1 - y * y); g = np.pi * (1 + 5 ** .5) * i; see = np.zeros(len(P), 'f4'); all_ = np.full(len(P), 1e-6, 'f4')
    for d in np.stack([np.cos(g) * r, y, np.sin(g) * r], 1).astype('f4'):
        s = np.cross(d, [0, 1, 0] if abs(d[1]) < .9 else [1, 0, 0]); s /= np.linalg.norm(s); t = np.cross(d, s); M = np.stack([s, t], 1).astype('f4'); q = Q @ M; lo = q.min(0) - .3; size = np.ceil((np.ptp(q, axis=0) + .6) / cell).astype(int) + 1; at = ((q - lo) / cell).astype(int); D = np.full(size[0] * size[1], -99., 'f4'); np.maximum.at(D, at[:, 0] * size[1] + at[:, 1], Q @ d)
        face = N @ d; on = face > .05; at = np.clip(((P[on] @ M - lo) / cell).astype(int), 0, size - 1); free = P[on] @ d >= D[at[:, 0] * size[1] + at[:, 1]] - near; see[on] += face[on] * free; all_[on] += face[on]
    return see / all_


# ---------------------------------------------------------------- patterns on a flat sheet, 100 dots a metre
DOTS = 100


def plates(rnd, a, b, least=.32, most=1.5):
    """Plates of the skin: rectangles cut again and again. -> (line 0..1, tone -1..1) on a sheet a x b metres"""
    L, tone = np.zeros((int(a * DOTS), int(b * DOTS)), 'f4'), np.zeros((int(a * DOTS), int(b * DOTS)), 'f4'); todo = [(0, a, 0, b, 0)]
    while todo:
        x0, x1, z0, z1, deep = todo.pop(); dx, dz = x1 - x0, z1 - z0; stop = max(dx, dz) < most and rnd.random() < .45 or min(max(dx, dz) / 2, 9) < least
        if stop: tone[int(x0 * DOTS):int(x1 * DOTS), int(z0 * DOTS):int(z1 * DOTS)] = rnd.normal(0, .5); continue
        long_ = dz > dx * rnd.uniform(.7, 1.5); c = rnd.uniform(.35, .65); strong = 1 if deep < 4 else rnd.choice([.35, .7, 1])
        if long_: m = z0 + dz * c; L[int(x0 * DOTS):int(x1 * DOTS), int(m * DOTS):int(m * DOTS) + 2] = strong; todo += [(x0, x1, z0, m, deep + 1), (x0, x1, m, z1, deep + 1)]
        else: m = x0 + dx * c; L[int(m * DOTS):int(m * DOTS) + 2, int(z0 * DOTS):int(z1 * DOTS)] = strong; todo += [(x0, m, z0, z1, deep + 1), (m, x1, z0, z1, deep + 1)]
    im = Image.fromarray((L * 255).astype('u1')); d = ImageDraw.Draw(im)
    for _ in range(int(a * b * .55)):                                         # small lids with a round or square edge
        x, z, r = rnd.uniform(0, b), rnd.uniform(0, a), rnd.uniform(.05, .13); q = [x * DOTS - r * DOTS, z * DOTS - r * DOTS * .7, x * DOTS + r * DOTS, z * DOTS + r * DOTS * .7]; (d.ellipse if rnd.random() < .4 else d.rectangle)(q, outline=int(rnd.choice([110, 170, 220])), width=2)
    return np.asarray(im).astype('f4') / 255, np.clip(tone, -1, 1)


def look(sheet, a, b):
    return nd.map_coordinates(sheet, [np.asarray(a) * DOTS, np.asarray(b) * DOTS], order=1, mode='nearest')


def cloud(rnd, P, size, seed_axis=0):
    """Soft spots in space, about -2 to 2; the same left and right."""
    q = np.abs(P) if seed_axis else np.c_[np.abs(P[:, 0]), P[:, 1:]]; lo = q.min(0) - size; n = np.ceil((q.max(0) - lo) / size).astype(int) + 3; A = nd.gaussian_filter(rnd.normal(0, 1, n), .7, mode='wrap'); A /= A.std(); return nd.map_coordinates(A, ((q - lo) / size).T, order=2, mode='nearest')


def outline(l, pick, axes, lo, hi, dots=40):
    """How far each dot of a flat view lies inside the edge of the chosen triangles, in metres"""
    n = np.ceil((np.array(hi) - lo) * dots).astype(int); im = Image.new('L', (n[1], n[0])); d = ImageDraw.Draw(im); T = np.concatenate([t for _, t in l['s']]); p = l['p'][T]; p = p[pick(p)]
    for t in p[:, :, axes]: d.polygon([(float((b - lo[1]) * dots), float((a - lo[0]) * dots)) for a, b in t], fill=1)
    return nd.distance_transform_edt(np.asarray(nd.binary_closing(np.pad(np.asarray(im), 2), iterations=2))[2:-2, 2:-2]) / dots


# ---------------------------------------------------------------- one plane
def paint(i, out, A):
    s = JET[i]; rnd = np.random.default_rng(s['seed']); l = whole(i); on, P, N, painted, plain = spread(l, i == 'j10'); p, n = P[on].astype(float), N[on].astype(float); x, y, z = p.T; X = np.abs(x); lo, hi = l['p'].min(0), l['p'].max(0); L = hi[2] - lo[2]; now = Image.open(f'{A}/Planes/Models/{i}_albedo.png').convert('RGB'), Image.open(f'{A}/Planes/Models/{i}_mask.png').convert('RGBA')
    up = np.clip((n[:, 1] + .12) / .24, 0, 1); upright = (np.abs(n[:, 1]) < .62); fin = upright & (y > s['fin'][0]) & (X >= s['fin'][1]) & (z < -1.5); flat = ~upright
    col = s['low'] * (1 - up[:, None]) + s['top'] * up[:, None]; col[fin] = s['top']
    mix = lambda c, k: col * (1 - np.asarray(k)[:, None]) + c * np.asarray(k)[:, None]
    # --- the pattern
    if s['camo'] == 'pixel':                                                  # squares: dense on the back, loose towards the edges
        cell = C(.27, .5, .27); q = np.floor(np.c_[X, y + .22, z - lo[2]] / cell).astype(int); q -= q.min(0); m = q.max(0) + 1; R = nd.gaussian_filter(rnd.normal(0, 1, m), (.9, .8, 1.2)); R /= R.std(); R = R[q[:, 0], q[:, 1], q[:, 2]]; body = 1.5 - (X / 2.6) ** 1.3 - np.clip((z - 8.3) / 1.2, 0, 3) + .9 * np.clip(np.sin(z * .8 + 1.1), -.6, 1) * (X > 1.2)
        body = np.where(fin, .25 + .5 * np.sin(z * 1.7 + y * 1.3), body); body = np.where(up > .5, body, np.where(fin, body, -1.9)); col = mix(s['mid'], (R * .75 + body > -.25) * 1.); col = mix(s['dark'], (R * .75 + body > .75) * 1.)
    elif s['camo'] == 'blobs':
        R = np.full(len(p), -9.)                                                 # the real pattern: large patches, one over the intakes, one in each wing, one between the fins
        for a, b, ra, rb in s['patches']: R = np.maximum(R, 1 - np.hypot((X - a) / ra, (z - b) / rb))
        R += .24 * cloud(rnd, p * C(1, .3, 1), .9); col = mix(s['dark'], np.clip(R * 5 + .5, 0, 1) * (.35 + .65 * np.maximum(up, fin)))
    elif s['camo'] == 'soft': col = mix(s['dark'], np.clip((cloud(rnd, p * C(1, .5, 1), 2.4) - .25) * 2 + .5, 0, 1) * up * .8)
    # --- plates, one sheet from above, one from the side
    La, Ta = plates(rnd, hi[0] + .5, L + 1); Lb, Tb = plates(rnd, hi[1] - lo[1] + 1, L + 1); Lc, Tc = plates(rnd, hi[0] + .5, L + 1); zz = z - lo[2] + .3; pick = lambda a, b, c: np.where(upright, look(b, y - lo[1] + .2, zz), np.where(n[:, 1] > 0, look(a, X, zz), look(c, X, zz)))
    line, tone = pick(La, Lb, Lc), pick(Ta, Tb, Tc); col *= (1 + .030 * tone)[:, None]
    if 'tape' in s: soft = lambda a: np.clip(nd.gaussian_filter(nd.maximum_filter(a, 5), 1.2), 0, 1); col = mix(s['tape'], pick(soft(La), soft(Lb), soft(Lc)) * .55)
    # --- edges of wings and fins
    top = outline(l, lambda q: np.ones(len(q), bool), [0, 2], (lo[0] - .2, lo[2] - .2), (hi[0] + .2, hi[2] + .2)); side = outline(l, lambda q: (q[:, :, 1].min(1) > s['fin'][0] - .25) & (q[:, :, 2].max(1) < -1) & (np.abs(q[:, :, 0]).min(1) >= s['fin'][1] - .3), [1, 2], (lo[1] - .2, lo[2] - .2), (hi[1] + .2, hi[2] + .2))
    away = lambda D, a, b: nd.map_coordinates(D, [a * 40, b * 40], order=1, mode='nearest'); w = np.where(fin, away(side, y - lo[1] + .2, z - lo[2] + .2), np.where(flat | (X > 1.6), away(top, x - lo[0] + .2, z - lo[2] + .2), 9.)); fuselage = ~fin & (X < 1.05) | fin & (y < s['fin'][0] + .15); w[fuselage] = 9; band = np.clip((s['band'] - w) * 45 + .5, 0, 1); col = mix(s['edge'], band * .6); line = np.maximum(line * (1 - band * .8), np.clip(1 - np.abs(w - s['band']) / .012, 0, 1) * .8)
    col = mix(s['nose'][1], np.clip((z - s['nose'][0]) * 30 + .5, 0, 1)); line *= z < s['nose'][0]; line = np.maximum(line, np.clip(1 - np.abs(z - s['nose'][0]) / .013, 0, 1))
    # --- wear: streaks that the wind draws, faded and dirty places, soot behind the engines
    wind = cloud(rnd, p * C(9, 9, .55), 1.); spots = cloud(rnd, p, .55); fine = cloud(rnd, p * C(1, 1, .4), .13); col *= (1 + .022 * np.clip(wind, -2, 2) + .020 * np.clip(spots, -2, 2) + .010 * np.clip(fine, -2, 2))[:, None]
    metal, smooth, glow = np.full(len(p), float(s['metal'])), s['smooth'] * 255 - 12 * np.clip(spots, -1.5, 1.5) - 30 * line, np.zeros(len(p))
    col *= (1 - s['line'] * line * (.35 if 'tape' in s else 1))[:, None]
    for z0, z1, mx, my, r in s['hot']:
        d = np.hypot(X - mx, y - my); k = np.clip((r - d) / .12, 0, 1) * np.clip((z1 - z) / .35, 0, 1) * np.clip((z - z0 + 9), 0, 1) * ~fin; t = np.clip((z1 - z) / (z1 - z0), 0, 1)[:, None]; steel = C(120, 116, 110) * (1 - t) + C(74, 70, 72) * t; steel = steel * (1 + .05 * np.sin(z * 11))[:, None] + C(-6, 0, 12) * np.sin(z * 4.2 + 1)[:, None]; col = mix(steel, k * .9); metal = np.maximum(metal, 170 * k); smooth = smooth * (1 - k) + 120 * k
        col *= (1 - .30 * np.clip(1 - np.abs(z - z1) / .9, 0, 1) * np.clip((r + .35 - d) / .35, 0, 1) * (1 - k) * np.clip(.7 + .3 * wind, 0, 1))[:, None]
    # --- signs
    c = Image.new('RGBA', (256, 256)); q = ImageDraw.Draw(c)
    for f, cl in ((1, (236, 238, 238)), (.92, (40, 118, 160)), (.68, (236, 238, 238)), (.60, (52, 134, 82))): q.ellipse([128 - 126 * f] * 2 + [128 + 126 * f] * 2, fill=cl)
    c = np.asarray(c).astype(float); sheet = np.zeros(len(p))
    for where, a, b, r in s['round']:
        here = (n[:, 1] > .4 if where == 'top' else n[:, 1] < -.4) & ~fin; v = np.stack([(z - b) / r, (X - a) / r], 1); ins = here & (np.hypot(*v.T) < 1); g = np.stack([nd.map_coordinates(c[..., k], ((v[ins] + 1) * 127.5).T[::-1], order=1) for k in range(3)], 1); col[ins] = col[ins] * (.12 + s['grey'] * .6) + g * (.88 - s['grey'] * .6) * (1 - .12 * s['grey'])
    font = ImageFont.truetype(f'{A}/UI/Fonts/BarlowCondensed-SemiBold.ttf', 200); im = Image.new('L', (500, 220)); q = ImageDraw.Draw(im); q.text((250, 110), s['number'], font=font, fill=255, anchor='mm'); im = np.asarray(im).astype('f4') / 255
    f = fin & (np.abs(n[:, 1]) < .62); F = p[f]
    if len(F):                                                                 # the number in the middle of the fin, some small writing below
        tall = F[:, 1].max() - s['fin'][0]; cy = s['fin'][0] + tall * .56; r = F[np.abs(F[:, 1] - cy) < .1]; cz = (r[:, 2].min() + r[:, 2].max()) / 2; size = min(.62, (np.ptp(r[:, 2]) - .5) / 1.15); k = nd.map_coordinates(im, [110 - (y - cy) / size * 150, 250 + (z - cz) / size * 150], order=1, cval=0) * f; ink = C(228, 231, 232) if s['grey'] < .3 else s['dark'] * .62; col = mix(ink, k * .85)
    for k in range(45):                                                        # lines of tiny writing, too small to read
        j = rnd.integers(len(p)); c0 = p[j]; near = (np.abs(z - c0[2]) < .11) & (np.abs(y - c0[1]) < .05) & (np.abs(X - abs(c0[0])) < .25) & upright if upright[j] else (np.abs(z - c0[2]) < .11) & (np.abs(X - abs(c0[0])) < .05) & flat & (n[:, 1] * n[j, 1] > 0)
        v = ((y if upright[j] else X)[near] - (c0[1] if upright[j] else abs(c0[0]))) / .05; h = (z[near] - c0[2]) / .11; word = (np.sin(h * 37 + k) + np.sin(h * 61 + 2 * k) > -.3) & (np.abs((v * 1.5 + 1.5) % 1 - .5) < .3); col[near] = np.where(word[:, None], col[near] * .72 + (C(150, 40, 34) * .28 if k % 9 == 0 else C(30, 33, 36) * .28), col[near])
    for where, z0, z1, y0, y1 in s['lights']:                                  # the pale strips that shine a little at night
        k = upright & (fin == (where == 'fin')) & (z > z0) & (z < z1) & (y > y0) & (y < y1); col[k] = C(178, 190, 128); glow[k] = 26; metal[k] = 0
    # --- corners lie in shade
    sky = open_sky(l, p.astype('f4'), n.astype('f4')); S = np.zeros(on.shape, 'f4'); S[on] = sky; M = nd.gaussian_filter(on.astype('f4'), 2.5); sky = (nd.gaussian_filter(S, 2.5) / np.maximum(M, 1e-3))[on]; col *= (.50 + .50 * np.clip(sky * 1.12, 0, 1))[:, None]
    # --- into the picture: half the size, colour runs on outside the shape, patches of plain colour stay
    full = np.zeros(on.shape + (6,), 'f4'); full[on] = np.c_[np.clip(col, 0, 255), metal, glow, np.clip(smooth, 0, 255)]; cut = lambda a: a.reshape(HI, SS, W, SS, -1).mean((1, 3)); k = cut(on[..., None].astype('f4'))[..., 0]; v = cut(full) / np.maximum(k, 1e-6)[..., None]; dist, idx = nd.distance_transform_edt(k < .2, return_indices=True); v = v[idx[0], idx[1]]; take = dist < 14
    keep = np.zeros((HI, W), bool); cur = G.read(f'{A}/Planes/Models/{i}.kmesh') + [q for e in ('_move', '_roof', '_gear', '_lift') if os.path.exists(f'{A}/Planes/Models/{i}{e}.kmesh') for q in G.read(f'{A}/Planes/Models/{i}{e}.kmesh')]
    for q in cur:                                                              # spots that plain triangles of today's parts use
        T = np.concatenate([t for m, t in q['s'] if m != 'glass'] or [np.zeros((0, 3), int)]); u = q['u'][T] * [W, -HI] + [0, HI]; dot = u[(np.ptp(u, axis=1).max(1) < .05)][:, 0]; a = np.clip(dot.astype(int), 0, [W - 1, HI - 1]); keep[a[:, 1], a[:, 0]] = True
    keep = nd.binary_dilation(keep, iterations=5) & (dist > 7); take &= ~keep; a, m = np.array(now[0]).astype(float), np.array(now[1]).astype(float); same = ~take & (np.abs(a - C(*s['was'])).max(-1) < 20); a[same] = s['top'] * 1.06; m[same, 3] = s['smooth'] * 255          # plain parts in the old body colour
    for x0, y0, x1, y1 in s.get('rest', []): b = np.zeros_like(take); b[y0:y1, x0:x1] = True; b &= ~take & ~keep; a[b] = s['top']; m[b, 3] = s['smooth'] * 255                  # torn white triangles of the old picture round the shape: cut flaps touch them
    a[take] = v[take][:, :3]; m[take] = np.c_[0 * v[take][:, 3], v[take][:, 3:]]
    a, m = np.clip(np.round(a), 0, 255).astype('u1'), np.clip(np.round(m), 0, 255).astype('u1'); Image.fromarray(a).save(f'{out}/{i}_albedo.png', optimize=True); Image.fromarray(m).save(f'{out}/{i}_mask.png', optimize=True); print(i, 'spots', len(p), 'open sky', sky.mean().round(2), flush=True)


if __name__ == '__main__':
    A = os.path.abspath(sys.argv[1]); opt = dict(a.split('=') for a in sys.argv[2:] if '=' in a); ids = [a for a in sys.argv[2:] if '=' not in a] or list(JET); out = opt.get('out', A + '/Planes/Models'); os.makedirs(out, exist_ok=True)
    for i in ids: paint(i, out, A)
