"""Turns the rendered passes of a sheet into the two atlas textures: colour + paint mask, and normal + smoothness + height."""
import os, json, sys
os.environ['OPENCV_IO_ENABLE_OPENEXR'] = '1'
import numpy as np, cv2


def load(prefix, ps): 
    a = cv2.imread(f'{prefix}_{ps}.png', cv2.IMREAD_UNCHANGED); 
    if a is None: raise FileNotFoundError(f'{prefix}_{ps}.png')
    a = a[..., :3][..., ::-1].astype('f4'); return a / (65535 if a.max() > 255 else 255)


def to_lin(c): return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
def to_srgb(c): c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def streaks(shape, reg, drips, seed):
    """Dirty water marks below sills, ledges and units: 0 = clean, 1 = dark."""
    h, w = shape; k = reg.pw / reg.wm; r = np.random.default_rng(seed); out = np.zeros((h, w), 'f4'); yy = np.arange(h, dtype='f4')[:, None]
    for x0, x1, y, ln, st in drips:
        a, b = int(np.clip(x0 * k, 0, w)), int(np.clip(x1 * k, 0, w))
        if b - a < 2: continue
        n = b - a; prof = np.interp(np.arange(n), np.linspace(0, n, max(3, n // 5)), r.random(max(3, n // 5))) * .55 + r.random(n) * .45
        prof = np.clip(cv2.GaussianBlur(prof.astype('f4')[None], (0, 0), .8)[0] * 1.5 - .45, 0, 1); lens = ln * k * (.35 + .65 * np.interp(np.arange(n), np.linspace(0, n, max(3, n // 7)), r.random(max(3, n // 7))))
        t0 = h - y * k; t = (yy - t0) / np.maximum(lens[None], 1); v = np.where((t >= 0) & (t < 1), (1 - t) ** 1.4, 0) * prof[None] * st
        out[:, a:b] = np.maximum(out[:, a:b], v.astype('f4'))
    return cv2.GaussianBlur(out, (0, 0), .7)


def finish(A, prefix, folder, drips, sheet_seeds, gamma=1.55, dirt=(.62, .55, .47), size=None, fixes=None, gt=None):
    """A: packed Atlas, prefix: rendered passes, folder: where the textures go."""
    col, ao, nrm, msk, hgt = (load(prefix, p) for p in ('col', 'ao', 'nrm', 'msk', 'hgt'))
    col = to_lin(col); a = np.clip(ao.mean(2) / .82, 0, 1.0)
    # Shade is darker than sky light alone says, because sunlight does not get there either.
    sh = a ** gamma; col = col * sh[..., None] * (1 + (1 - sh[..., None]) * np.array([-.02, .0, .04]))
    for i, (n, r) in enumerate(A.reg.items()):
        y0, y1, x0, x1 = r.py, r.py + r.ph, r.px, r.px + r.pw; c = col[y0:y1, x0:x1].copy(); m = msk[y0:y1, x0:x1].copy(); nn = nrm[y0:y1, x0:x1]; hh = hgt[y0:y1, x0:x1, 0]
        d = streaks(c.shape[:2], r, drips.get(n, []), i + 11); d = d * (m[..., 2] < .5)
        c = c * (1 - d[..., None] * (1 - np.array(dirt)) * 1.15); m[..., 1] *= 1 - d * .4
        if fixes: c, m = fixes(n, c, m)
        glass = np.clip(m[..., 2], 0, 1); sm = np.clip(m[..., 1] * (1 - glass) * .72 / .95 + glass * np.maximum(m[..., 1], .95), 0, 1)           # only glass goes above 0.75, coated glass is 1.0
        if gt and n in gt: mu, ad = gt[n]; g_ = glass[..., None]; c = c * (1 - g_) + (c * np.array(mu) + np.array(ad)) * g_        # coloured glass
        z = np.clip(nn * 2 - 1, -1, 1); q = np.clip(z / np.maximum(np.linalg.norm(z, axis=2, keepdims=True), 1e-4), -1, 1)
        rgba = np.dstack([to_srgb(c), m[..., 0]]); det = np.dstack([q[..., 0] * .5 + .5, q[..., 1] * .5 + .5, sm, hh])
        A.put(n, np.round(np.clip(rgba, 0, 1) * 255).astype('u1'), np.round(np.clip(det, 0, 1) * 255).astype('u1'))
    os.makedirs(folder, exist_ok=True); A.save(folder)
