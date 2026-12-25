"""Trees, bushes, hedges and flowers: a few round branches plus leaf cards whose normals point out of the crown. Atlas 'green'."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, cv2
from kmesh import *
from atlas import Atlas
from build_lib import paint, sq
import table as T_

CARD = dict(chinar=['chinar1', 'chinar2', 'chinar3'], poplar=['poplar1', 'poplar2'], mulb=['mulb1', 'mulb2'], pine=['pine1', 'pine2'], bush=['bush1', 'bush2'])
FAR = dict(chinar_a=(13.4, 15.2, 20), chinar_b=(9.9, 11.6, 24), poplar=(4.6, 17.2, 20), pine=(6.6, 11.8, 24), mulberry=(7.2, 6.8, 32), bush=(1.8, 1.4, 90))

A = Atlas('green', 2048, 6)
for g in CARD.values():
    for n in g: A.add(n, 2, 2, px=(404, 404) if n[:4] in ('chin',) else (330, 330) if n[:4] in ('popl', 'mulb', 'pine') else (250, 250))
for n, (w, h, k) in FAR.items():
    for v in 'ab': A.add(f'{n}_{v}', w, h, k)
A.add('hedge', 2.0, 1.05, px=(360, 190)); A.add('flowers', 1.5, .5, px=(300, 100)); A.add('grass', 1.0, .5, px=(200, 100)); A.add('spray', 1.0, 2.0, px=(128, 256)); A.add('lawn', 2.0, 2.0, px=(300, 300))
for n in ('b_chinar', 'b_poplar', 'b_pine', 'b_mulb', 'b_white', 'b_twig'): A.add(n, 1.0, 1.6, px=(120, 192))
A.pack(); R = A.reg


def fill_atlas(tex):
    """Leaf photos, hedge face, flowers and bark into the atlas (far pictures come later)."""
    leaves = f'{tex}/_leaves'
    def rd(p): return cv2.cvtColor(cv2.imread(p, cv2.IMREAD_UNCHANGED), cv2.COLOR_BGRA2RGBA)
    for g in CARD.values():
        for n in g: r = R[n]; A.put(n, cv2.resize(rd(f'{leaves}/{n}.png'), (r.pw, r.ph), interpolation=cv2.INTER_AREA)); clear_pad(n)
    # hedge: many bush photos over each other, closed except for a ragged top edge
    r = R['hedge']; W, H = r.pw * 2, r.ph * 2; im = np.zeros((H, W, 4), 'f4'); im[..., :3] = (30, 42, 18); im[int(H * .14):, :, 3] = 255; rn = random.Random(5); b = [rd(f'{leaves}/{n}.png').astype('f4') for n in CARD['bush']]
    for i in range(120):
        s = rn.randint(230, 330); q = cv2.resize(rn.choice(b), (s, s), interpolation=cv2.INTER_AREA); M = cv2.getRotationMatrix2D((s / 2, s / 2), rn.uniform(0, 360), 1); al = cv2.warpAffine(q[..., 3], M, (s, s)); q = cv2.warpAffine(q[..., :3], M, (s, s), borderMode=cv2.BORDER_REPLICATE); t = i / 120; y = int(H * (.10 + .95 * (1 - t) * rn.random() ** .7)) - s // 4; x = rn.randint(-s // 2, W - s // 2); y = max(-s // 8, min(y, H - s // 2)); lum = .45 + .70 * t
        for dx in (-W, 0, W):
            xa, xb, ya, yb = max(0, x + dx), min(W, x + dx + s), max(0, y), min(H, y + s)
            if xa >= xb or ya >= yb: continue
            a = al[ya - y:yb - y, xa - x - dx:xb - x - dx, None] / 255; c = q[ya - y:yb - y, xa - x - dx:xb - x - dx] * lum; d = im[ya:yb, xa:xb]; d[..., :3] = d[..., :3] * (1 - a) + c * a; d[..., 3:] = np.maximum(d[..., 3:], a * 255)
    im[..., :3] *= np.linspace(1.12, .62, H)[:, None, None]; A.put('hedge', np.clip(cv2.resize(im, (r.pw, r.ph), interpolation=cv2.INTER_AREA), 0, 255).astype('u1'))
    # flowers: dots on a leafy base
    r = R['flowers']; W, H = r.pw * 3, r.ph * 3; im = np.zeros((H, W, 4), 'f4'); im[..., :3] = (44, 64, 24); hd = cv2.resize(np.array(A.col[R['hedge'].py:R['hedge'].py + R['hedge'].ph, R['hedge'].px:R['hedge'].px + R['hedge'].pw]), (W, int(H * 1.2))).astype('f4'); im[:] = hd[:H]; cols = [(196, 40, 44), (226, 176, 40), (224, 224, 214), (206, 84, 130), (150, 60, 150)]
    for i in range(420):
        x, y = rn.uniform(0, W), H * (.10 + .8 * rn.random()); s = rn.uniform(9, 17); c = np.array(cols[int(x / W * 5 + rn.uniform(-.35, .35)) % 5], 'f4') * rn.uniform(.75, 1.1)
        for k in range(5): a = k * 1.2566 + rn.random(); cv2.circle(im, (int(x + math.cos(a) * s * .55), int(y + math.sin(a) * s * .5)), int(s * .5), (*[float(q) for q in c * rn.uniform(.85, 1.08)], 255), -1, cv2.LINE_AA)
        cv2.circle(im, (int(x), int(y)), int(s * .28), (210, 170, 60, 255), -1, cv2.LINE_AA)
    A.put('flowers', np.clip(cv2.resize(im, (r.pw, r.ph), interpolation=cv2.INTER_AREA), 0, 255).astype('u1'))
    r = R['grass']; W, H = r.pw * 4, r.ph * 4; im = np.zeros((H, W, 4), 'u1'); im[..., :3] = (74, 92, 38)
    for i in range(900):
        x = rn.uniform(0, W); h = H * rn.uniform(.35, .95); l = rn.uniform(-.35, .35) * h; b_ = rn.uniform(.6, 1.2); c = tuple(int(min(255, v * b_)) for v in (92, 112, 48)); p = np.array([(x - 4, H), (x + 4, H), (x + l * .4 + 3, H - h * .6), (x + l, H - h), (x + l * .4 - 3, H - h * .6)], 'i4'); cv2.fillPoly(im, [p], (*c, 255), cv2.LINE_AA)
    A.put('grass', cv2.resize(im, (r.pw, r.ph), interpolation=cv2.INTER_AREA)); clear_pad('grass')
    # fountain spray: drops that get thinner towards the top and the sides
    r = R['spray']; W, H = r.pw * 3, r.ph * 3; im = np.zeros((H, W, 4), 'u1'); im[..., :3] = (226, 236, 240)
    for i in range(5200):
        t = rn.random() ** .8; x = W * (.5 + rn.gauss(0, .05 + .13 * t)); y = H * (1 - t * .97); q = rn.uniform(1.0, 4.2) * (1.25 - .55 * t); b = rn.randint(200, 255); cv2.ellipse(im, (int(x), int(y)), (max(1, int(q * .8)), max(1, int(q * 1.9))), 0, 0, 360, (b - 14, b - 5, b, 255), -1, cv2.LINE_AA)
    A.put('spray', cv2.resize(im, (r.pw, r.ph), interpolation=cv2.INTER_AREA)); clear_pad('spray')
    r = R['lawn']; g4, g5 = (cv2.resize(cv2.cvtColor(cv2.imread(f'{tex}/{n}/Color.jpg'), cv2.COLOR_BGR2RGB), (r.pw, r.ph), interpolation=cv2.INTER_AREA).astype('f4') for n in ('Grass004', 'Grass005')); im = (g4 * .55 + g5 * .45) * np.array([.92, .90, .80]); A.put('lawn', np.dstack([np.clip(im, 0, 255), np.full(im.shape[:2], 255.)]).astype('u1'))
    for n, (t, w, mean, crop) in dict(b_chinar=('japanese_sycamore', 1.0, (158, 152, 136), 1), b_poplar=('Bark007', .85, (142, 142, 120), 1), b_pine=('pine_bark', .55, (92, 66, 50), 1), b_mulb=('Bark012', .7, (108, 92, 70), 1), b_white=('Bark012', .6, (216, 214, 204), 1), b_twig=('Bark012', 1.1, (84, 70, 54), 1)).items():
        r = R[n]; im = cv2.cvtColor(cv2.imread(f'{tex}/{t}/Color.jpg'), cv2.COLOR_BGR2RGB).astype('f4'); S = min(im.shape[:2]); im = im[:S, :S]; im = np.vstack([im, im]); im = im[:int(S * 1.6)]; im = cv2.resize(im, (r.pw, r.ph), interpolation=cv2.INTER_AREA); k = 1.0 if n == 'b_chinar' else .8; g = im.mean((0, 1)); im = (im - g) * (w if n != 'b_white' else .35) * k * 1.25 + np.array(mean); f = 14; al = np.linspace(0, 1, f)[None, :, None]; im[:, :f] = im[:, :f] * al + im[:, -f:][:, ::-1] * (1 - al) * .5 + im[:, :f] * (1 - al) * .5
        A.put(n, np.dstack([np.clip(im, 0, 255), np.full(im.shape[:2], 255.)]).astype('u1'))


def clear_pad(n):
    """Cut-out pictures must not repeat their border into the padding."""
    r = R[n]; P = A.pad; a = A.col[r.py - P:r.py + r.ph + P, r.px - P:r.px + r.pw + P, 3]; k = a[P:-P, P:-P].copy(); a[:] = 0; k[:2] = 0; k[-2:] = 0; k[:, :2] = 0; k[:, -2:] = 0; a[P:-P, P:-P] = k


class Tree:
    def __init__(s, seed): s.m = Mesh(); s.m.mat = 'green'; s.r = random.Random(seed); s.n = np.random.default_rng(seed)

    def limb(s, pts, r0, r1, seg, bark, tint=(1, 1, 1), ao=.9, rep=1.6):
        """Branch along points; the bark picture repeats every rep metres."""
        pts = [np.asarray(p, float) for p in pts]; L = [0.0]
        for a, b in zip(pts[:-1], pts[1:]): L.append(L[-1] + np.linalg.norm(b - a))
        reg = R[bark]; i = 0
        # cut into pieces of at most one repeat, so the picture does not have to wrap
        cut = sorted({0.0, L[-1], *L, *[k * rep for k in range(1, int(L[-1] / rep) + 1)]}); cut = [c for k, c in enumerate(cut) if k == 0 or c - cut[k - 1] > .02]; at = lambda t: np.array([np.interp(t, L, [p[j] for p in pts]) for j in range(3)])
        P = [at(c) for c in cut]; rr = [r0 + (r1 - r0) * (c / L[-1]) ** .8 for c in cut]; ref = V(1, 0, 0); rings = []; N = []
        for k, p in enumerate(P):
            d = P[min(k + 1, len(P) - 1)] - P[max(k - 1, 0)]; d /= max(np.linalg.norm(d), 1e-9); x = ref - d * ref.dot(d); x /= max(np.linalg.norm(x), 1e-9); y = np.cross(d, x); ref = x
            a = np.linspace(0, 2 * math.pi, seg + 1); nn = [x * math.cos(t) + y * math.sin(t) for t in a]; N.append(nn); rings.append([p + q * rr[k] for q in nn])
        for k in range(len(P) - 1):
            v0 = (cut[k] % rep) / rep; v1 = v0 + (cut[k + 1] - cut[k]) / rep; v1 = min(v1, 1.0)
            for j in range(seg):
                q = reg.uv(j / seg, v0, (j + 1) / seg, v1); a0 = ao if np.isscalar(ao) else np.interp([cut[k], cut[k + 1]], [0, L[-1]], ao); lo, hi = (a0, a0) if np.isscalar(a0) else a0
                s.m.add([rings[k][j], rings[k][j + 1], rings[k + 1][j + 1], rings[k + 1][j]], [(q[0], q[1]), (q[2], q[1]), (q[2], q[3]), (q[0], q[3])], [(0, 1, 2), (0, 2, 3)], [N[k][j], N[k][j + 1], N[k + 1][j + 1], N[k + 1][j]], 'green', tint, (lo, lo, hi, hi))

    def leaf(s, name, c, out, size, up=None, tint=(1, 1, 1), ao=1.0, centre=None, bend=.28, flat=False, asp=1.0, roll=None):
        """Leaf card at c, facing about 'out', bent like a roof; normals follow the crown."""
        out = out / max(np.linalg.norm(out), 1e-9); up = V(0, 1, 0) if up is None else up; x = np.cross(up, -out); x = x / np.linalg.norm(x) if np.linalg.norm(x) > .05 else V(1, 0, 0); y = np.cross(-out, x); y = y / np.linalg.norm(y); t = s.r.uniform(-.7, .7) if roll is None else roll; x, y = x * math.cos(t) + y * math.sin(t), y * math.cos(t) - x * math.sin(t); h = size / 2; w = h * asp; q = R[name].uv(); fl = s.r.random() < .5; u0, u1 = (q[2], q[0]) if fl else (q[0], q[2])
        pts, uvs = [], []
        cols = 2 if flat else 3
        for j in (0, 1):
            for i in range(cols):
                f = i / (cols - 1); pts.append(c + x * (f * 2 - 1) * w + y * (j * 2 - 1) * h - out * (abs(f * 2 - 1) * bend * w)); uvs.append((u0 + (u1 - u0) * f, q[1] if j == 0 else q[3]))
        cc = c - out if centre is None else centre; nn = []
        for p in pts: d = p - cc; d = d / max(np.linalg.norm(d), 1e-6) + V(0, .15, 0); nn.append(d / np.linalg.norm(d))
        tr = [(0, 2, 3), (0, 3, 1)] if cols == 2 else [(0, 3, 4), (0, 4, 1), (1, 4, 5), (1, 5, 2)]
        a = [ao * (.94 if j == 0 else 1.0) for j in (0, 1) for _ in range(cols)] if np.isscalar(ao) else ao
        s.m.add(pts, uvs, tr, nn, 'green', tint, a)


def crown(t, lobes, n, size, cards, tint, seedtint=.055, inner=.30, squash=1.0, lowdark=.55, core=.32, fl=False):
    """Leaf cards over a few ball shaped lobes: (centre, radius xyz)."""
    vol = [l[1][0] * l[1][1] + l[1][0] * l[1][2] for l in lobes]; allc = np.array([l[0] for l in lobes]); lo = min(l[0][1] - l[1][1] for l in lobes); hi = max(l[0][1] + l[1][1] for l in lobes); mid = np.average(allc, axis=0, weights=vol); placed = []
    for li, (c, r) in enumerate(lobes):
        c, r = np.asarray(c, float), np.asarray(r, float); k = max(2, int(round(n * vol[li] / sum(vol)))); g = (1 + 5 ** .5) / 2
        for i in range(k):
            y = 1 - 2 * (i + .5) / k; th = 2 * math.pi * i / g + t.r.uniform(-.35, .35) + li; q = math.sqrt(max(0, 1 - y * y)); d = V(math.cos(th) * q, y, math.sin(th) * q); depth = t.r.random() < inner; f = t.r.uniform(.40, .68) if depth else t.r.uniform(.78, 1.0); p = c + d * r * f
            # inside another lobe: hidden, use it as filling
            hid = any(lj != li and (((p - np.asarray(o[0])) / np.asarray(o[1])) ** 2).sum() < .55 for lj, o in enumerate(lobes))
            if hid and t.r.random() < .7: continue
            h = (p[1] - lo) / max(hi - lo, 1e-6); a = (core + (1 - core) * min(1, f ** 1.8 * (0.62 if hid else 1.05))) * (lowdark + (1 - lowdark) * min(1, h * 1.5 + .12 + .25 * max(0, d[1]))); z = 1 + t.r.gauss(0, seedtint); hue = t.r.gauss(0, seedtint * .6); col = sq([min(1.0, max(0.02, v)) for v in (tint[0] * z * (1 + hue), tint[1] * z, tint[2] * z * (1 - hue))])
            o = d * .8 + V(t.r.gauss(0, .62), t.r.gauss(0, .50) + .1, t.r.gauss(0, .62)); t.leaf(t.r.choice(cards), p, o, size * t.r.uniform(.8, 1.2), tint=col, ao=min(1.0, a), centre=mid * .35 + c * .65, flat=fl)


def tree(name, lod):
    if lod == 2: return billboard(name)
    w, h, d = T_.BY_NAME[name]['size']; full = lod == 0; t = Tree(hash_(name)); r = t.r
    if name in ('chinar_a', 'chinar_b'):
        big = name == 'chinar_a'; th = h * (.30 if big else .27); R0 = .40 if big else .27; sg = 8 if full else 5; b = 'b_chinar'
        t.limb([(0, -.1, 0), (.05, th * .5, .04), (.0, th, .0)], R0 * 1.12, R0 * .78, sg, b, ao=(.62, .85)); lob = []; nb = 5 if big else 4; H = h * .985; cy = th + (H - th) * .52
        for i in range(nb):
            a = 2 * math.pi * i / nb + r.uniform(-.3, .3); el = r.uniform(.55, .8); L = w * .30; e = V(math.cos(a) * L, th + (H - th) * r.uniform(.36, .52), math.sin(a) * L); m = V(e[0] * .42, th + (e[1] - th) * .55, e[2] * .42); t.limb([(0, th * .93, 0), m, e], R0 * .52, R0 * .16, 6 if full else 3, b, ao=(.75, .5)); rr = w * r.uniform(.23, .27); lob.append((e + V(0, .3, 0), (rr, rr * .84, rr)))
        t.limb([(0, th * .95, 0), (r.uniform(-.4, .4), th + (H - th) * .35, r.uniform(-.4, .4)), (r.uniform(-.3, .3), H * .80, r.uniform(-.3, .3))], R0 * .62, R0 * .14, 6 if full else 3, b, ao=(.75, .5))
        lob += [((0, H - w * .24, 0), (w * .27, w * .24, w * .27)), ((0, cy, 0), (w * .36, (H - th) * .36, w * .36))]
        for i in range(3): a = 2 * math.pi * (i + .5) / 3 + .4; lob.append(((math.cos(a) * w * .20, H * .74, math.sin(a) * w * .20), (w * .22, w * .19, w * .22)))
        crown(t, lob, (250 if big else 230) if full else 74, (2.55 if big else 2.05) * (1.0 if full else 1.62), CARD['chinar'], (.74, .82, .66), fl=not full)
    elif name == 'poplar':
        t.limb([(0, -.1, 0), (.03, h * .45, .02), (0, h * .93, 0)], .24, .04, 8 if full else 4, 'b_poplar', ao=(.65, .4)); lob = []; N = 9
        for i in range(N): f = i / (N - 1); y = h * (.13 + .77 * f); rr = w * .47 * (math.sin(math.pi * (.16 + .74 * (1 - f) ** .8)) ** .8); a = i * 2.4; lob.append(((math.cos(a) * .22, y, math.sin(a) * .22), (rr, h * .085, rr)))
        lob.append(((0, h * .94, 0), (w * .13, h * .055, w * .13)))
        for i in range(8 if full else 0): f = .10 + .07 * i; a = i * 2.2; t.limb([(0, h * f, 0), (math.cos(a) * w * .20, h * (f + .10), math.sin(a) * w * .20)], .055, .02, 4, 'b_poplar', ao=.5)
        crown(t, lob, 330 if full else 96, 1.34 * (1 if full else 1.62), CARD['poplar'], (.80, .88, .62), inner=.25, fl=True, lowdark=.72, core=.40)
    elif name == 'pine':
        t.limb([(0, -.1, 0), (.05, h * .5, .03), (0, h * .95, 0)], .20, .035, 8 if full else 4, 'b_pine', ao=(.65, .35)); lay = 17 if full else 9; tint = (.80, .92, .84)
        for i in range(lay):
            f = i / (lay - 1); y = h * (.15 + .765 * f); L = w * .43 * (1 - f) ** .80 + .38; k = max(4 if full else 3, int(round((8 if full else 5) * (1 - f * .45))))
            for j in range(k):
                a = 2 * math.pi * (j + .5 * (i % 2)) / k + r.uniform(-.16, .16); el = max(-.34 + .62 * f + r.uniform(-.07, .07), -(y - .55) / (L * 1.25)); dr = V(math.cos(a) * math.cos(el), math.sin(el), math.sin(a) * math.cos(el)); L_ = L * r.uniform(.88, 1.10); side = V(-math.sin(a), 0, math.cos(a)); upn = np.cross(side, dr); upn = upn if upn[1] > 0 else -upn
                z = 1 + r.gauss(0, .09); col = sq([min(1, max(.05, v * z)) for v in tint]); ce = V(0, y - .9 * L, 0); sz = max(L_ * (1.12 if full else 1.25), .95); p = V(0, y, 0) + dr * L_ * .54; a_ = tuple(min(1.0, (.42 + .62 * f_) * (.70 + .38 * f)) for f_ in (0, 0, 1, 1)); tl = r.uniform(.45, .8) * (1 if j % 2 else -1)
                t.leaf(r.choice(CARD['pine']), p, upn + side * tl, sz, up=dr, tint=col, ao=a_, centre=ce, roll=0, flat=True, asp=1.0 if full else 1.3)
                if full or j % 2 == 0: t.leaf(r.choice(CARD['pine']), p - V(0, .10 * sz, 0), side + upn * r.uniform(-.3, .3), sz * .92, up=dr, tint=col, ao=tuple(v * .86 for v in a_), centre=ce, roll=0, flat=True)
        for q in range(4 if full else 2): a = q * math.pi / (4 if full else 2); t.leaf('pine2', V(0, h - .72, 0), V(math.cos(a), .15, math.sin(a)), 1.45, tint=sq(tint), ao=1.0, centre=V(0, h - 2.5, 0), roll=0, flat=True)
    elif name == 'mulberry':
        th = h * .33; t.limb([(0, -.1, 0), (.06, .62, .02), (.10, 1.25, .04)], .25, .21, 8 if full else 5, 'b_white', ao=(.7, .95)); t.limb([(.10, 1.25, .04), (.06, th, .02)], .21, .22, 8 if full else 5, 'b_mulb', ao=(.9, .7)); lob = []
        for i in range(5):
            a = 2 * math.pi * i / 5 + r.uniform(-.2, .2); e = V(math.cos(a) * w * .29, h * r.uniform(.56, .66), math.sin(a) * w * .29); t.limb([(.06, th * .95, .02), e * V(.45, .86, .45), e], .13, .04, 5 if full else 3, 'b_mulb', ao=(.7, .45)); rr = w * r.uniform(.21, .25); lob.append((e, (rr, rr * .85, rr)))
        lob += [((0, h * .70, 0), (w * .32, h * .26, w * .32))]; crown(t, lob, 210 if full else 64, 1.42 * (1 if full else 1.7), CARD['mulb'], (.78, .84, .62), fl=not full)
    elif name == 'bush':
        lob = [((0, .62, 0), (.68, .62, .68)), ((.34, .50, .2), (.46, .46, .46)), ((-.32, .52, -.18), (.48, .48, .48)), ((-.1, .55, .38), (.42, .42, .42))]; crown(t, lob, 92 if full else 26, .66 * (1 if full else 1.5), CARD['bush'], (.86, .94, .72), inner=.2, lowdark=.6, fl=True)
    m = t.m.orient_cards(); return m


def hash_(s): return sum((i + 3) * ord(c) for i, c in enumerate(s)) % 9973


def _orient(s): return s
Mesh.orient_cards = _orient


def billboard(name):
    """Last LOD: two crossed cards with pictures of the full tree."""
    m = Mesh(); m.mat = 'green'; w, h, k = FAR[name]; a, b = R[f'{name}_a'], R[f'{name}_b']
    for reg, x, n in ((a, V(-1, 0, 0), V(0, 0, 1)), (b, V(0, 0, 1), V(1, 0, 0))):
        q = reg.uv(); W = w / 2; pts = [x * -W, x * W, x * W + V(0, h, 0), x * -W + V(0, h, 0)]; nn = [x * sx * .55 + n * .45 + V(0, up, 0) for sx, up in ((-1, .15), (1, .15), (1, .75), (-1, .75))]; nn = [v / np.linalg.norm(v) for v in nn]; m.add(pts, [(q[0], q[1]), (q[2], q[1]), (q[2], q[3]), (q[0], q[3])], [(0, 3, 2), (0, 2, 1)], nn, 'green', sq((.74, .80, .76)), 1.0)    # darker: near trees also shade themselves
    return m


def hedge(lod):
    """Clipped hedge, 2 m long, ends meet the next piece."""
    m = Mesh(); m.mat = 'green'; w, h, d = 2.0, 1.05, .85; r = R['hedge']; q = r.uv(); t = (.92, .96, .88); fr = Frame((1, 0, d / 2), (-1, 0, 0), (0, 1, 0), (0, 0, 1)); bk = Frame((-1, 0, -d / 2), (1, 0, 0), (0, 1, 0), (0, 0, -1))
    for f in (fr, bk): m.quad(f.at(0, 0, 0), f.at(2, 0, 0), f.at(2, h, -.06), f.at(0, h, -.06), r, tint=t, ao=(.5, .5, 1, 1), nrm=[f.n * .9 + f.u * .1, f.n * .9 + f.u * .1, f.n * .6 + f.u * .7, f.n * .6 + f.u * .7])
    n_ = 2 if lod == 0 else 1; ty = h - .12; v0, v1 = r.uv(0, .12, 1, .80)[1], r.uv(0, .12, 1, .80)[3]
    m.quad((1, ty, d / 2 - .04), (-1, ty, d / 2 - .04), (-1, ty, -d / 2 + .04), (1, ty, -d / 2 + .04), r, uv=(q[0], v0, q[2], v1), tint=(1, 1, .95), ao=1.0)
    if lod < 2:
        for x, s_ in ((1, 1), (-1, -1)): f = Frame((x, 0, -d / 2 * s_), (0, 0, s_), (0, 1, 0), (s_, 0, 0)); u = r.uv(0, 0, .42, 1); m.quad(f.at(0, 0), f.at(d, 0), f.at(d, h - .02), f.at(0, h - .02), r, uv=u, tint=t, ao=(.5, .5, 1, 1))
    if lod == 0:
        rn = random.Random(4)
        for i in range(9): u = r.uv(rn.uniform(0, .6), .55, 1, 1); x = 1 - i * .18; z = (rn.random() - .5) * d * .5; m.quad((x, h - .2, z), (x - .55, h - .2, z + .1), (x - .55, h + .05, z + .1), (x, h + .05, z), r, uv=(u[0], u[1], min(u[2], u[0] + (q[2] - q[0]) * .3), u[3]), tint=t, ao=1, nrm=V(0, 1, 0))
    return m


TREES = ['chinar_a', 'chinar_b', 'poplar', 'pine', 'mulberry', 'bush']
