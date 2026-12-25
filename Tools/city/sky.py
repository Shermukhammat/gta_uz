# Clouds, the Chimgan mountains on the horizon and water waves. Everything is computed, nothing is taken from photos.
#   python3 sky.py <output folder>
import sys, os
import numpy as np, cv2
from scipy.ndimage import gaussian_filter

def fft_noise(shape, beta, lo, hi, seed, aniso=(1, 1)):
    r = np.random.default_rng(seed); h, w = shape
    f = np.fft.fft2(r.normal(size=shape)); ky, kx = np.meshgrid(np.fft.fftfreq(h) * h * aniso[1], np.fft.fftfreq(w) * w * aniso[0], indexing='ij')
    k = np.hypot(kx, ky); a = np.where((k >= lo) & (k <= hi), 1.0 / np.maximum(k, 1) ** beta, 0)
    n = np.real(np.fft.ifft2(f * a)); return (n - n.mean()) / n.std()
def S(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def clouds(n=1024):
    base = fft_noise((n, n), 1.75, 2, 200, 1); puff = np.abs(fft_noise((n, n), 1.2, 8, 300, 2))
    wx, wy = fft_noise((n, n), 1.6, 2, 30, 3) * 14, fft_noise((n, n), 1.6, 2, 30, 4) * 14
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    b = cv2.remap(base.astype(np.float32), np.mod(x + wx, n).astype(np.float32), np.mod(y + wy, n).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)
    r = np.clip(0.5 + 0.20 * b - 0.075 * (puff - 0.8), 0, 1)
    g = np.clip(0.42 + 0.22 * fft_noise((n, n), 1.35, 2, 260, 5, (1.0, 0.22)), 0, 1)
    return np.dstack([r, g, np.zeros_like(r)])

def mountains(w=2048, h=256):
    """A strip of real terrain seen from the city: foothills, dark ridges and high snow peaks behind them."""
    depth = 1000; v = np.linspace(0, 1, depth)[:, None]; u = np.linspace(-1, 1, w)[None, :]
    ridge = np.zeros((depth, w))
    for o, (f, a) in enumerate(((4, 1.0), (8, 0.58), (17, 0.34), (35, 0.19), (70, 0.10), (140, 0.05))):
        n = fft_noise((depth, w), 0.7, f * 0.6, f * 1.7, 20 + o, (1.0, 1.15)); ridge += a * (1 - np.abs(n) * 0.9)
    ridge = (ridge - ridge.min()) / (ridge.max() - ridge.min())
    warp = 0.05 * fft_noise((depth, w), 1.4, 1, 9, 50, (1.0, 0.8))
    def tops(l):
        t = np.zeros((depth, w))
        for c, k, s_ in l: t = np.maximum(t, k * np.exp(-np.abs((u + warp - c) / s_) ** 1.35))
        return t
    high = tops([(0.02, 1.0, 0.15), (0.17, 0.84, 0.11), (-0.19, 0.70, 0.13), (-0.50, 0.80, 0.16), (0.43, 0.80, 0.14), (0.66, 0.66, 0.13), (-0.80, 0.55, 0.14), (0.88, 0.5, 0.12)])
    mid = tops([(-0.36, 1.0, 0.16), (0.29, 0.95, 0.16), (0.03, 0.62, 0.14), (0.76, 0.85, 0.17), (-0.70, 0.85, 0.17)])
    G = lambda c, s_: np.exp(-((v - c) / s_) ** 2)
    hgt = 0.95 * G(0.84, 0.17) * (0.24 + 0.76 * high) * (0.42 + 0.80 * ridge ** 1.25) + 0.36 * G(0.50, 0.13) * (0.30 + 0.70 * mid) * (0.35 + 0.90 * ridge ** 1.2) + 0.13 * G(0.24, 0.12) * (0.35 + 0.9 * ridge)
    gy, gx = np.gradient(gaussian_filter(hgt, 1.2)); gx = gx * w / 4.6; gy = gy * depth / 2.6
    nrm = np.stack([-gx, np.ones_like(gx), -gy], -1); nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    sun = np.array([-0.62, 0.50, -0.60]); lit = np.clip((nrm * sun).sum(-1), 0, 1)
    alt = hgt + 0.045 * fft_noise((depth, w), 1.0, 8, 220, 31); snow = S(alt, 0.33, 0.52) * np.maximum(S(nrm[..., 1], 0.20, 0.50), 0.55 * S(alt, 0.55, 0.8))
    el = hgt / (1.0 + v * 0.9); el = el / el.max() * 0.985                               # angle above the horizon
    out = np.zeros((h, w, 4)); top = np.full(w, -1.0); cols = np.arange(w)
    for i in range(depth):
        e = el[i]; up = e > top
        r0 = np.floor(np.maximum(top, 0) * (h - 1)).astype(int); r1 = np.floor(e * (h - 1)).astype(int)
        for c in cols[up]: out[r0[c]:r1[c] + 1, c] = (0, snow[i, c], 0.20 + 0.80 * lit[i, c], 1)
        top = np.where(up, e, top)
    out = cv2.GaussianBlur(out, (0, 0), 0.6)
    # colour runs up over the outline so mip levels keep a clean edge
    for c in range(w):
        t = int(top[c] * (h - 1)); out[min(t, h - 1):, c, :3] = out[max(t - 2, 0), c, :3]
    return out[::-1]                                                                     # row 0 of the picture = sky

def waves(n=512):
    z = fft_noise((n, n), 1.25, 5, 120, 41); dx = (np.roll(z, -1, 1) - np.roll(z, 1, 1)); dy = (np.roll(z, -1, 0) - np.roll(z, 1, 0)); s = 3.2 * dx.std()
    return np.dstack([0.5 + 0.5 * np.clip(dx / s, -1, 1), 0.5 + 0.5 * np.clip(dy / s, -1, 1), np.full((n, n), 0.5)])

if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    save = lambda f, a: cv2.imwrite(os.path.join(out, f), np.clip(a[..., [2, 1, 0] + ([3] if a.shape[2] == 4 else [])] * 255 + 0.5, 0, 255).astype(np.uint8))
    save('Clouds.png', clouds()); m = mountains(); save('Range.png', m); save('Waves.png', waves())
    prev = m[..., 3:4] * (np.array([0.40, 0.43, 0.50]) * (1 - m[..., 1:2]) + np.array([1, .97, .93]) * m[..., 1:2]) * (0.5 + 0.6 * m[..., 2:3]) + (1 - m[..., 3:4]) * np.array([0.62, 0.74, 0.88])
    cv2.imwrite('/tmp/range.jpg', np.clip(prev[..., ::-1] * 255, 0, 255).astype(np.uint8))
