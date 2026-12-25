"""Atlas book-keeping: packs named rectangles, keeps colour / detail images, writes PNGs."""
import numpy as np
from PIL import Image
from kmesh import Region


class Atlas:
    def __init__(s, name, size, pad=8, height=None):
        s.name, s.size, s.pad, s.height = name, size, pad, height or size
        s.reg = {}; s.want = []
        s.col = None; s.det = None

    def add(s, name, wm, hm, ppm=None, px=None):
        """Ask for a rectangle of wm x hm metres. ppm = pixels per metre, or px = (w, h) in pixels."""
        w, h = px if px else (int(round(wm * ppm)), int(round(hm * ppm)))
        s.want.append((name, wm, hm, w, h)); return name

    def pack(s):
        """Skyline packing, tallest first."""
        P = s.pad; W = s.size
        sky = [(0, 0, W)]                                     # x, y, width
        for name, wm, hm, w, h in sorted(s.want, key=lambda q: (-q[4], -q[3])):
            bw, bh = w + 2 * P, h + 2 * P; best = None
            for i in range(len(sky)):
                x = sky[i][0]
                if x + bw > W: break
                y, rest, j = 0, bw, i
                while rest > 0: y = max(y, sky[j][1]); rest -= sky[j][2]; j += 1
                if y + bh <= s.height and (best is None or (y + bh, x) < best[:2]): best = (y + bh, x, y)
            if best is None: raise RuntimeError(f'atlas {s.name} full at {name} ({w}x{h})')
            y1, x, y = best; new = []
            for sx, sy, sw in sky:
                if sx + sw <= x or sx >= x + bw: new.append((sx, sy, sw)); continue
                if sx < x: new.append((sx, sy, x - sx))
                if sx + sw > x + bw: new.append((x + bw, sy, sx + sw - x - bw))
            new.append((x, y1, bw)); new.sort(); sky = []
            for q in new:
                if sky and sky[-1][1] == q[1]: sky[-1] = (sky[-1][0], q[1], sky[-1][2] + q[2])
                else: sky.append(q)
            s.reg[name] = Region(name, s.name, W, x + P, y + P, w, h, wm, hm); s.reg[name].hsize = s.height
        s.used = max(q[1] for q in sky) / s.height
        s.col = np.zeros((s.height, W, 4), np.uint8); s.col[...] = (128, 128, 128, 0)
        s.det = np.zeros((s.height, W, 4), np.uint8); s.det[...] = (128, 128, 60, 128)
        return s

    def put(s, name, col=None, det=None):
        """Write pixels (h, w, 4 uint8) and repeat the border into the padding."""
        r = s.reg[name]; P = s.pad
        for img, dst in ((col, s.col), (det, s.det)):
            if img is None: continue
            if isinstance(img, Image.Image): img = np.array(img)
            if img.shape[:2] != (r.ph, r.pw): raise ValueError(f'{name}: got {img.shape}, want {(r.ph, r.pw)}')
            e = np.pad(img, ((P, P), (P, P), (0, 0)), mode='edge')
            dst[r.py - P:r.py + r.ph + P, r.px - P:r.px + r.pw + P] = e

    def save(s, folder):
        Image.fromarray(s.col, 'RGBA').save(f'{folder}/Kit_{s.name}_A.png', compress_level=6)
        Image.fromarray(s.det, 'RGBA').save(f'{folder}/Kit_{s.name}_N.png', compress_level=6)
