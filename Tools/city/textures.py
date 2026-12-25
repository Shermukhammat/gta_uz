# Makes the tileable ground layers and the decal sheet of UZ Drive from noise. No photos, no downloads.
#   python3 textures.py <output folder>
# Output: Ground.png, 4 x 3 tiles of 1024 px, read by Unity as a texture array. RGB = colour, A = smoothness (decals: opacity).
import sys, os
import numpy as np, cv2
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter
N = 1024
rng = np.random.default_rng(1441)

def fft_noise(beta, lo=1, hi=N, seed=0):
    """Tileable noise with a power law spectrum between two frequencies (cycles per tile)."""
    r = np.random.default_rng(seed)
    f = np.fft.fft2(r.normal(size=(N, N)))
    k = np.hypot(*np.meshgrid(np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N))
    a = np.where((k >= lo) & (k <= hi), 1.0 / np.maximum(k, 1) ** beta, 0)
    n = np.real(np.fft.ifft2(f * a))
    return (n - n.mean()) / n.std()
def blur(a, s): return gaussian_filter(a, s, mode='wrap')
def cells(count, seed, jitter=1.0):
    """Distances to the two nearest points and the index of the nearest, wrapped."""
    r = np.random.default_rng(seed)
    g = int(np.sqrt(count)); gx, gy = np.meshgrid(np.arange(g), np.arange(g))
    p = (np.stack([gx, gy], -1).reshape(-1, 2) + 0.5 + (r.random((g * g, 2)) - 0.5) * jitter) * (N / g)
    t = cKDTree(np.mod(p, N), boxsize=N)
    y, x = np.mgrid[0:N, 0:N]; q = np.stack([x, y], -1).reshape(-1, 2).astype(float)
    d, i = t.query(q, k=2)
    return d[:, 0].reshape(N, N), d[:, 1].reshape(N, N), i[:, 0].reshape(N, N), g * g
def lerp(a, b, t): return a + (b - a) * t
def S(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def rgb(base, v): return np.array(base, float)[None, None, :] * v[..., None]
def pack(c, a): return np.dstack([np.clip(c, 0, 255), np.clip(a, 0, 1) * 255]).astype(np.uint8)
def cracks(count, seed, width, warp=9, keep=0.5):
    """Thin broken lines along warped cell borders."""
    d1, d2, _, _ = cells(count, seed)
    wx, wy = fft_noise(1.3, 3, 60, seed + 1) * warp, fft_noise(1.3, 3, 60, seed + 2) * warp
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    e = cv2.remap((d2 - d1).astype(np.float32), np.mod(x + wx, N).astype(np.float32), np.mod(y + wy, N).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)
    line = 1 - S(e, 0, width)
    return line * S(fft_noise(1.6, 2, 12, seed + 3), 0.9 - 1.8 * keep, 1.5 - 1.8 * keep)

def asphalt(old):
    grain = fft_noise(0.15, 90, 512, 10 + old); mid = fft_noise(1.0, 8, 90, 12 + old); big = fft_noise(1.6, 1, 7, 14 + old)
    d1, d2, idx, n = cells(150 * 150, 20 + old)
    tone = rng.random(n)[idx]; stone = S(d2 - d1, 0.4, 2.6)
    v = 1 + 0.085 * grain + 0.05 * mid + (0.045 if old else 0.022) * big + (tone - 0.5) * 0.30 * stone - 0.15 * (1 - stone)
    light = (tone > 0.95) * stone * 0.20; v = v + light
    c = rgb((117, 116, 112) if old else (106, 106, 104), v)
    c += rgb((8, 4, -3), S(fft_noise(1.4, 1, 10, 30 + old), 0.2, 1.8))                    # dusty patches
    k = cracks(30, 40, 3.2, 14, 0.42) if old else cracks(12, 43, 2.0, 16, 0.22)
    k2 = cracks(260, 46, 2.2, 6, 0.24) if old else 0 * k
    k = np.clip(k + 0.7 * k2, 0, 1)
    c = c * (1 - 0.62 * k[..., None])
    if old:                                                                               # worn spots where the stones show
        w = S(fft_noise(1.5, 2, 16, 48), 0.9, 2.0)[..., None]; c = c * (1 + 0.10 * w)
    sm = 0.34 + 0.05 * mid - 0.04 * grain - 0.12 * k + 0.08 * light
    return pack(c, sm)

def paving():
    t = 128; y, x = np.mgrid[0:N, 0:N]; ix, iy = x // t, y // t; fx, fy = x % t, y % t
    r = np.random.default_rng(5); tone = r.normal(size=(8, 8)); red = r.random((8, 8)) < 0.17
    e = np.minimum(np.minimum(fx, t - 1 - fx), np.minimum(fy, t - 1 - fy)).astype(float) + fft_noise(1.0, 20, 200, 50) * 0.55
    joint = 1 - S(e, 1.2, 3.6); bevel = 1 - S(e, 2.5, 9)
    v = 1 + 0.055 * tone[iy, ix] + 0.045 * fft_noise(0.25, 60, 512, 51) + 0.045 * fft_noise(1.2, 2, 40, 52)
    c = rgb((163, 155, 144), v); rd = red[iy, ix][..., None]; c = np.where(rd, rgb((158, 128, 112), v), c)
    c *= (1 - 0.13 * bevel)[..., None]
    sand = rgb((112, 100, 84), 1 + 0.12 * fft_noise(0.6, 30, 400, 53))
    c = lerp(c, sand, joint[..., None])
    st = S(fft_noise(1.5, 1, 14, 54), 0.7, 2.0)[..., None]; c = c * (1 - 0.16 * st)
    chip = S(fft_noise(0.9, 30, 120, 55), 2.1, 2.7)[..., None]; c = c * (1 - 0.22 * chip)
    return pack(c, 0.30 + 0.06 * tone[iy, ix] - 0.2 * joint)

def concrete(kerb=False):
    v = 1 + 0.035 * fft_noise(0.3, 50, 512, 60 + kerb) + 0.05 * fft_noise(1.2, 3, 40, 62 + kerb) + 0.045 * fft_noise(1.7, 1, 6, 64 + kerb)
    c = rgb((158, 153, 144), v)
    pores = S(fft_noise(0.5, 80, 300, 66), 2.3, 3.0)[..., None]; c = c * (1 - 0.35 * pores)
    streak = S(cv2.resize(np.random.default_rng(6).normal(size=(8, N)).astype(np.float32), (N, N), interpolation=cv2.INTER_CUBIC), 0.9, 2.4)
    c = c * (1 - 0.10 * blur(streak, 2)[..., None])
    if kerb:
        x = np.arange(N)[None, :] % 256; j = np.minimum(x, 255 - x)
        jt = np.broadcast_to(1 - S(j, 1.0, 3.2), (N, N))[..., None]; c = lerp(c, rgb((84, 76, 66), np.ones((N, N))), jt * 0.9)
        tone = np.random.default_rng(7).normal(size=4)[(np.arange(N) // 256)][None, :, None]; c = c * (1 + 0.05 * tone)
        chip = S(fft_noise(1.0, 14, 90, 68), 1.7, 2.6)[..., None]; c = lerp(c, rgb((136, 124, 108), v), chip * 0.8)
    else: c = c * (1 - 0.35 * cracks(9, 70, 2.0, 18, 0.25))[..., None]
    return pack(c, 0.26 + 0.05 * fft_noise(1.0, 4, 60, 69))

def strokes(img, count, length, width, cols, seed, straight=None):
    """Short curved blades, drawn with wrap-around."""
    r = np.random.default_rng(seed); s = 8
    big = cv2.copyMakeBorder(img, 64, 64, 64, 64, cv2.BORDER_WRAP)
    p = r.random((count, 2)) * N; a = r.random(count) * 2 * np.pi if straight is None else straight + r.normal(size=count) * 0.5
    l = length * (0.5 + r.random(count)); cc = np.array(cols, float)[r.integers(0, len(cols), count)] * (0.72 + 0.5 * r.random((count, 1)))
    for i in range(count):
        d = np.array([np.cos(a[i]), np.sin(a[i])]) * l[i]; q0 = p[i] + 64; q1 = q0 + d * 0.55 + r.normal(size=2) * 1.2; q2 = q0 + d
        for ox in ((0,) if 64 < q0[0] < N else (0, N, -N)):
            cv2.polylines(big, [np.round((np.stack([q0, q1, q2]) + [ox, 0]) * s).astype(np.int32)], False, cc[i].tolist(), width, cv2.LINE_AA, 3)
    return big[64:64 + N, 64:64 + N].copy()

def grass():
    soil = rgb((98, 88, 64), 1 + 0.14 * fft_noise(0.7, 6, 400, 80)); img = np.clip(soil, 0, 255).astype(np.uint8).copy()
    img = strokes(img, 32000, 15, 1, [(56, 74, 32), (68, 90, 38), (88, 98, 48)], 81)
    img = strokes(img, 40000, 13, 1, [(76, 108, 42), (90, 122, 50), (106, 128, 60), (136, 134, 78), (70, 100, 44), (98, 130, 52)], 82)
    c = img.astype(float)
    dry = S(fft_noise(1.6, 1, 14, 83), 0.5, 2.1)[..., None]; c = lerp(c, c * [1.24, 1.06, 0.95] + [12, 7, 2], dry * 0.4)
    lush = S(fft_noise(1.4, 2, 22, 87), 0.4, 1.9)[..., None]; c = lerp(c, c * [0.86, 0.99, 0.84], lush * 0.7)      # clover
    c = lerp(c, np.repeat((c * [0.3, 0.6, 0.1]).sum(-1, keepdims=True), 3, -1), 0.13)
    c *= (1 + 0.08 * fft_noise(1.4, 2, 30, 84))[..., None]
    r = np.random.default_rng(85); cl = np.clip(c, 0, 255).astype(np.uint8).copy()
    for _ in range(170):                                                                  # fallen leaves
        q = tuple(int(v) for v in r.integers(6, N - 6, 2)); cv2.ellipse(cl, q, (int(r.integers(3, 6)), int(r.integers(2, 4))), float(r.random() * 180), 0, 360, [(168, 128, 62), (142, 100, 52), (184, 152, 80)][r.integers(3)], -1, cv2.LINE_AA)
    return pack(cl.astype(float), 0.16 + 0.03 * fft_noise(1, 10, 200, 86))

def soil(base, seed, pebbles=0.985, tracks=0.0):
    v = 1 + 0.07 * fft_noise(0.35, 60, 512, seed) + 0.075 * fft_noise(1.2, 4, 80, seed + 1) + 0.055 * fft_noise(1.7, 1, 6, seed + 2)
    c = rgb(base, v)
    d1, d2, idx, n = cells(90 * 90, seed + 3); tone = np.random.default_rng(seed).random(n)[idx]
    peb = (tone > pebbles) * (1 - S(d1, 1.2 + 260 * (tone - pebbles) * (1 / (1 - pebbles)) * 0.012, 2.4 + 260 * (tone - pebbles) * (1 / (1 - pebbles)) * 0.014)); shade = 1 + 0.25 * (blur(peb, 1) - np.roll(blur(peb, 1), (2, 2), (0, 1))) * 3
    c = lerp(c, rgb((136, 126, 112), 0.8 + 0.45 * np.mod(tone * 977, 1)), 0.85 * peb[..., None]) * shade[..., None]
    k = cracks(120, seed + 5, 2.0, 7, 0.2); c *= (1 - 0.25 * k)[..., None]
    damp = S(fft_noise(1.5, 2, 18, seed + 8), 0.5, 2.0)[..., None]; c *= 1 - 0.10 * damp
    t = np.clip(c, 0, 255).astype(np.uint8).copy(); tuft = S(fft_noise(1.3, 3, 26, seed + 9), 1.0, 1.9); st = strokes(t, 9000, 11, 1, [(96, 108, 56), (118, 122, 68), (80, 94, 46)], seed + 10)
    c = lerp(c, st.astype(float), tuft[..., None])
    return pack(c, 0.14 + 0.03 * fft_noise(1, 10, 200, seed + 7))

def granite():
    t = 1024 / 6; y, x = np.mgrid[0:N, 0:N]; row = (y / t).astype(int); xo = x + (row % 2) * t * 0.5; ix = (np.mod(xo, N) / t).astype(int); fx, fy = np.mod(xo, t), np.mod(y, t)
    r = np.random.default_rng(9); tone = r.normal(size=(6, 6)); e = np.minimum(np.minimum(fx, t - fx), np.minimum(fy, t - fy))
    sp = fft_noise(0.0, 120, 512, 90); v = 1 + 0.045 * tone[row, ix] + 0.05 * sp + 0.03 * fft_noise(1.3, 2, 30, 91)
    c = rgb((176, 170, 162), v); pink = (np.random.default_rng(92).random((6, 6)) < 0.25)[row, ix][..., None]; c = np.where(pink, rgb((176, 158, 146), v), c)
    c = c * (1 - 0.30 * S(sp, 1.7, 2.6))[..., None]
    joint = (1 - S(e, 0.9, 2.4))[..., None]; c = lerp(c, rgb((108, 100, 90), np.ones((N, N))), joint)
    return pack(c, 0.52 + 0.05 * tone[row, ix] - 0.35 * joint[..., 0] - 0.08 * S(fft_noise(1.6, 1, 12, 93), 0.4, 2))

def gravel():
    h = np.zeros((N, N)); c = rgb((70, 64, 58), np.ones((N, N))); col = np.ones((N, N))
    for k, (cnt, sd) in enumerate(((46, 100), (58, 101), (64, 102))):
        d1, d2, idx, n = cells(cnt * cnt, sd); r = np.random.default_rng(sd); tone = 0.72 + 0.5 * r.random(n)[idx]
        f = S(d2 - d1 + fft_noise(0.8, 20, 160, sd + 5) * 0.9, 1.5, 9.0) * (0.4 + 0.6 * r.random(n)[idx]); top = f > h
        h = np.maximum(h, f); col = np.where(top, tone, col)
    g = np.gradient(blur(h, 1.0)); lit = 1 + 1.9 * (-g[1] - g[0])
    c = rgb((132, 126, 120), col * (0.32 + 0.78 * h) * np.clip(lit, 0.55, 1.5))
    return pack(c, 0.2 + 0.08 * h)

def field():
    y, x = np.mgrid[0:N, 0:N]; rows = 0.5 + 0.5 * np.cos(2 * np.pi * x / N * 22 + 0.5 * fft_noise(1.5, 1, 10, 110))
    v = 1 + 0.10 * fft_noise(0.5, 20, 500, 111) + 0.07 * fft_noise(1.5, 1, 10, 112)
    c = lerp(rgb((126, 112, 86), v), rgb((104, 116, 62), v), (S(rows + 0.22 * fft_noise(0.8, 10, 200, 113), 0.35, 0.8))[..., None])
    return pack(c, np.full((N, N), 0.12))

def flatten(t, k=0.8):
    """Takes out the slow light-dark changes inside a tile, so the repetition does not show from a distance."""
    c = t[..., :3].astype(float); low = np.stack([gaussian_filter(c[..., i], 110, mode='wrap') for i in range(3)], -1); mean = c.reshape(-1, 3).mean(0)
    t = t.copy(); t[..., :3] = np.clip(c * (mean / np.maximum(low, 1)) ** k, 0, 255).astype(np.uint8); return t

# ------------------------------------------------------------------ decal sheet, same numbers as DecalSheet in Markings.cs
def decals():
    W = np.zeros((N, N, 3)) + (232, 230, 222); A = np.zeros((N, N))
    y, x = np.mgrid[0:N, 0:N]
    worn = np.clip(1.0 - 0.75 * S(fft_noise(0.9, 10, 220, 120), 0.75, 1.9) - 0.65 * S(fft_noise(1.5, 2, 20, 121), 1.0, 2.1) - 0.9 * cracks(200, 122, 2.0, 5, 0.3), 0, 1) * (0.93 + 0.05 * fft_noise(0.4, 60, 500, 123))
    # paint column 0..128: full width between 8 and 120 px
    e = np.minimum(x - 8, 120 - x) + 1.6 * fft_noise(1.0, 20, 300, 124)
    paint = S(e, 0, 4) * worn; col = x < 128; A[col] = paint[col]
    W[col] = (rgb((226, 224, 216), 1 + 0.05 * fft_noise(0.8, 10, 300, 125)))[col]
    # tyre tracks 128..256
    c = (x >= 128) & (x < 256); u = (x - 128) / 128.0
    tr = sum(np.exp(-((u - m) / 0.095) ** 2) for m in (0.2, 0.8)) + 0.35 * np.exp(-((u - 0.5) / 0.16) ** 2)
    tr *= S(np.minimum(u, 1 - u), 0, 0.08) * (0.75 + 0.18 * fft_noise(1.3, 2, 40, 126)); A[c] = np.clip(tr, 0, 1)[c]; W[c] = (38, 36, 34)
    # bitumen seam 256..320
    c = (x >= 256) & (x < 320); s = np.abs(x - 288 + 5 * fft_noise(1.6, 1, 20, 127)); A[c] = ((1 - S(s, 8, 14)) * (0.85 + 0.15 * S(fft_noise(1, 5, 60, 128), -1, 1)))[c]; W[c] = (34, 33, 33)
    # dust and leaves along the kerb 320..512, dense at the left
    c = (x >= 320) & (x < 512); u = (x - 320) / 192.0
    d = (1 - S(u + 0.13 * fft_noise(1.3, 3, 60, 129) + 0.06 * fft_noise(0.5, 40, 300, 130), 0.12, 0.92)) ** 1.3 * S(u, -0.01, 0.0) * 0.82
    A[c] = np.clip(d, 0, 1)[c]; W[c] = (rgb((146, 128, 102), 1 + 0.10 * fft_noise(0.6, 30, 400, 131)))[c]
    im = np.dstack([np.clip(W, 0, 255), np.clip(A, 0, 1) * 255]).astype(np.uint8).copy()
    r = np.random.default_rng(132)
    for _ in range(170):
        u0 = 322 + int(abs(r.normal()) * 48); q = (min(u0, 500), int(r.integers(5, N - 5))); colr = [(176, 134, 66), (150, 104, 54), (190, 158, 84), (120, 92, 52)][r.integers(4)]
        cv2.ellipse(im, q, (int(r.integers(3, 7)), int(r.integers(2, 4))), float(r.random() * 180), 0, 360, colr + (235,), -1, cv2.LINE_AA)
    # right half: cells measured from the bottom left like uv
    def cell(cx, cy, w, h): return slice(N - cy - h, N - cy), slice(512 + cx, 512 + cx + w)
    im[:, 512:, 3] = 0; im[:, 512:, :3] = (228, 226, 218)
    def arrow(cx, kind):
        w, h = 102, 384; S4 = 4; m = np.zeros((h * S4, w * S4), np.uint8); mid = w // 2
        def pl(p): cv2.fillPoly(m, [np.round(np.array(p, float) * S4).astype(np.int32)], 255, cv2.LINE_AA)
        def head(x0, y0, dx, dy, L=70, B=25):                                            # tip direction (dx, dy)
            n = (-dy, dx); pl([(x0 + dx * L, y0 + dy * L), (x0 + n[0] * B, y0 + n[1] * B), (x0 - n[0] * B, y0 - n[1] * B)])
        if kind in ('S', 'SL', 'SR'): pl([(mid - 6, 372), (mid + 6, 372), (mid + 6, 110), (mid - 6, 110)]); head(mid, 112, 0, -1, 98, 25)
        if kind in ('L', 'R'): pl([(mid - 6, 372), (mid + 6, 372), (mid + 6, 150), (mid - 6, 150)])
        for k, sg in (('L', -1), ('R', 1)):
            if kind.endswith(k) and kind != 'S':
                y0 = 210 if kind[0] == 'S' and len(kind) == 2 else 162
                pl([(mid - sg * 6, y0 + 46), (mid + sg * 6, y0 + 40), (mid + sg * 20, y0 - 6), (mid + sg * 14, y0 - 22), (mid - sg * 6, y0 + 10)])
                pl([(mid + sg * 8, y0 - 48), (mid + sg * 46, y0 - 34 - 44), (mid + sg * 40, y0 + 30 - 14)])
        m = cv2.resize(m, (w, h), interpolation=cv2.INTER_AREA) / 255.0
        ys, xs = cell(cx, 640, w, h); im[ys, xs, 3] = np.clip(m * worn[ys, xs] * 255, 0, 255)
    for i, k in enumerate(('S', 'L', 'R', 'SL', 'SR')): arrow(i * 102, k)
    def put(cx, cy, w, h, col, a): ys, xs = cell(cx, cy, w, h); im[ys, xs, :3] = np.clip(col, 0, 255); im[ys, xs, 3] = np.clip(a, 0, 1) * 255
    for k, cx in enumerate((0, 256)):                                                     # repair patches
        yy, xx = np.mgrid[0:256, 0:256]; ed = np.minimum(np.minimum(xx, 255 - xx), np.minimum(yy, 255 - yy)) + 2.5 * fft_noise(1.2, 8, 120, 140 + k)[:256, :256]
        g = 1 + 0.10 * fft_noise(0.2, 60, 512, 142 + k)[:256, :256]; seal = np.exp(-((ed - 14) / 4.0) ** 2)
        col = rgb((82, 80, 78) if k == 0 else (96, 92, 88), g) * (1 - 0.45 * seal)[..., None]; put(cx, 384, 256, 256, col, S(ed, 7, 14) * 0.92)
    yy, xx = np.mgrid[0:256, 0:256]; rr = np.hypot(xx - 128, yy - 128)
    ck = np.clip(cracks(420, 150, 2.4, 9, 0.8)[300:556, 300:556] + cracks(120, 151, 3.0, 12, 0.9)[300:556, 300:556], 0, 1); put(0, 128, 256, 256, rgb((40, 38, 36), np.ones((256, 256))), ck * (1 - S(rr, 70, 124)) * 0.85)
    yy, xx = np.mgrid[0:128, 0:128]; rr = np.hypot(xx - 63.5, yy - 63.5); an = np.arctan2(yy - 63.5, xx - 63.5)
    grid = ((np.mod(xx, 14) < 8) ^ (np.mod(yy, 14) < 8)); g = np.where(grid, 1.12, 0.82) * (1 + 0.06 * fft_noise(0.4, 40, 500, 152)[:128, :128])
    col = rgb((92, 84, 76), g); rim = (rr > 47) & (rr < 58); col[rim] = (112, 105, 97); col[(rr > 45) & (rr <= 47.5)] = (38, 36, 34); col[(rr > 57) & (rr < 60)] = (52, 48, 45); put(256, 256, 128, 128, col, 1 - S(rr, 59.5, 61.5))
    ed = np.minimum(np.minimum(xx - 6, 121 - xx), np.minimum(yy - 6, 121 - yy)); bars = np.mod(yy - 14, 17) < 8
    col = np.where(bars[..., None] & (ed > 9)[..., None], (22, 21, 20), rgb((98, 90, 82), 1 + 0.07 * fft_noise(0.4, 40, 500, 153)[:128, :128])); put(384, 256, 128, 128, col, S(ed, 0, 1.5))
    for k, cx in enumerate((256, 384)):
        rn = rr / 58.0 + 0.22 * fft_noise(1.6, 6, 60, 155 + k)[:128, :128]; put(cx, 128, 128, 128, rgb((34, 32, 31), np.ones((128, 128))), (1 - S(rn, 0.25, 0.95)) * (0.8 - 0.25 * S(rn, 0.0, 0.3)))
    tri = np.zeros((512, 512), np.uint8); cv2.fillPoly(tri, [np.array([[56, 60], [456, 60], [256, 452]])], 255, cv2.LINE_AA)
    put(0, 0, 128, 128, rgb((228, 226, 218), np.ones((128, 128))), cv2.resize(tri, (128, 128), interpolation=cv2.INTER_AREA) / 255.0 * worn[:128, 700:828])
    lv = np.zeros((128, 256, 4), np.uint8); lv[..., :3] = (150, 118, 66)
    for _ in range(130): q = (int(np.clip(r.normal(128, 52), 8, 248)), int(np.clip(r.normal(64, 26), 6, 122))); cv2.ellipse(lv, q, (int(r.integers(4, 8)), int(r.integers(2, 5))), float(r.random() * 180), 0, 360, [(182, 138, 66, 240), (154, 108, 54, 240), (196, 164, 88, 240), (124, 96, 52, 240)][r.integers(4)], -1, cv2.LINE_AA)
    ys, xs = cell(128, 0, 256, 128); im[ys, xs] = lv
    # let the colour run into the empty pixels so mip maps have no dark rims
    a = im[..., 3:4] / 255.0; num = im[..., :3] * a; fill = np.stack([cv2.GaussianBlur(num[..., k], (0, 0), 6) for k in range(3)], -1) / (cv2.GaussianBlur(a[..., 0], (0, 0), 6)[..., None] + 1e-4)
    mask = (a > 0.02); im[..., :3] = np.where(mask, im[..., :3], np.clip(np.where(cv2.GaussianBlur(a[..., 0], (0, 0), 6)[..., None] > 1e-3, fill, im[..., :3]), 0, 255)).astype(np.uint8)
    return im

if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    layers = [asphalt(0), asphalt(1), paving(), concrete(), grass(), soil((146, 128, 104), 200), granite(), decals(), gravel(), concrete(True), soil((166, 147, 121), 220, 0.978), field()]
    for i in (0, 1, 3, 4, 5, 8, 10, 11): layers[i] = flatten(layers[i])
    rows = [np.hstack(layers[i:i + 4]) for i in range(0, 12, 4)]
    sheet = np.vstack(rows)
    cv2.imwrite(os.path.join(out, 'Ground.png'), cv2.cvtColor(sheet, cv2.COLOR_RGBA2BGRA))
    cv2.imwrite('/tmp/ground_preview.jpg', cv2.resize(cv2.cvtColor(sheet, cv2.COLOR_RGBA2BGR), None, fx=0.5, fy=0.5, interpolation=cv2.INTER_AREA))
    for i, l in enumerate(layers): print(i, l[..., :3].reshape(-1, 3).mean(0).round(), round(l[..., 3].mean() / 255, 2))
