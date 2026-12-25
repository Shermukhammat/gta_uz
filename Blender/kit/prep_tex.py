"""Prepares extra texture sets for the module sheets: concrete panels cut from the photo texture of the downloaded 7 storey house
(Colin.Greenall, CC BY 4.0), the same panels painted, mosaics and small prints made here."""
import os, sys, math
import numpy as np, cv2
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
SRC, OUT = sys.argv[1], sys.argv[2]          # folder with 0.jpg / 2.jpg of panel7, texture library folder

def pick(n):
    for e in ('jpg', 'png'):
        if os.path.exists(f'{SRC}/{n}.{e}'): return Image.open(f'{SRC}/{n}.{e}').convert('RGB')
col, nrm = pick(0), pick(2)
R = [195, 798, 1406, 2016, 2618, 3226, 3837]; C = [(45, 1321), (1519, 2795), (2992, 4268), (4464, 5741), (5939, 7214)]
W, H = 1280, 608
HO = [(165, 540), (740, 1116)]; HY = (104, 432)          # window holes in the cut panel

def cut(r, c):
    b = (C[c][0], R[r], C[c][1], R[r + 1])
    a = np.asarray(col.crop(b).transpose(Image.FLIP_TOP_BOTTOM).resize((W, H), Image.LANCZOS)).astype('f4')
    n = np.asarray(nrm.crop(b).transpose(Image.FLIP_TOP_BOTTOM).resize((W, H), Image.LANCZOS)).astype('f4'); n[..., 1] = 255 - n[..., 1]
    return a, n

def fill(a, b):
    """Close the window holes with mirrored strips of the wall between and beside the windows."""
    out = a.copy(); y0, y1 = HY[0] - 24, HY[1] + 44
    for k, (x0, x1) in enumerate(HO):
        x0 -= 26; x1 += 26; w = x1 - x0
        s0, s1 = (570, 712); sw = s1 - s0
        idx = np.arange(w) + (0 if k == 0 else 47); m = idx % (2 * sw); m = np.where(m < sw, m, 2 * sw - 1 - m)
        src = b[y0:y1, s0 + m]
        # keep the tone of both sides
        L = cv2.GaussianBlur(a[y0:y1, max(0, x0 - 60):x0].mean(1), (1, 41), 0)[:, None]; Rr = cv2.GaussianBlur(a[y0:y1, x1:x1 + 60].mean(1), (1, 41), 0)[:, None]; t = np.linspace(0, 1, w)[None, :, None]
        base = cv2.GaussianBlur(b[y0:y1, s0:s1].mean(1), (1, 41), 0)[:, None]
        src = src - base + (L * (1 - t) + Rr * t)
        f = 24; al = np.ones((y1 - y0, w, 1), 'f4'); r = np.linspace(0, 1, f); al[:, :f, 0] *= r; al[:, -f:, 0] *= r[::-1]; al[:f, :, 0] *= r[:, None]; al[-f:, :, 0] *= r[::-1][:, None]
        out[y0:y1, x0:x1] = out[y0:y1, x0:x1] * (1 - al) + src * al
    return out

def save(name, a, n):
    os.makedirs(f'{OUT}/{name}', exist_ok=True)
    cv2.imwrite(f'{OUT}/{name}/Color.jpg', cv2.cvtColor(np.clip(a, 0, 255).astype('u1'), cv2.COLOR_RGB2BGR), [1, 94]); cv2.imwrite(f'{OUT}/{name}/NormalGL.jpg', cv2.cvtColor(np.clip(n, 0, 255).astype('u1'), cv2.COLOR_RGB2BGR), [1, 94])

def painted(a, strength=0.85):
    """Light neutral paint that keeps stains, drips and joints of the photo."""
    g = a.mean(2, keepdims=True); big = cv2.GaussianBlur(g[..., 0], (0, 0), 160)[..., None]; rel = np.clip(g / big, .25, 1.35)
    dirt = np.clip(1 - rel, 0, 1) * strength; warm = np.array([1.0, .93, .84])
    base = 214 * (1 + (np.clip(rel, .9, 1.2) - 1) * .5)
    joint = np.clip((0.55 - rel) * 4, 0, 1)
    out = base * (1 - dirt) * (warm * dirt + (1 - dirt)) + (a - g) * .35
    return out * (1 - joint) + (a * .9) * joint

SETS = dict(A=(0, 0), B=(0, 1), C=(1, 0), D=(1, 1), E=(2, 0), F=(3, 1))
for k, (r, c) in SETS.items():
    a, n = cut(r, c); f, fn = fill(a, a), fill(n, n)
    save(f'pnl_{k}', f, fn); save(f'pnw_{k}', a, n); save(f'pat_{k}', painted(f), fn); save(f'paw_{k}', painted(a), n)
# brown parapet strip and bare concrete strip: 7169 px = 34.3 m long
save('parapet', np.asarray(col.crop((45, 3850, 7214, 4090)).transpose(Image.FLIP_TOP_BOTTOM).resize((2048, 70), Image.LANCZOS)).astype('f4'), np.full((70, 2048, 3), (128, 128, 255), 'f4'))
print('panels ok')
