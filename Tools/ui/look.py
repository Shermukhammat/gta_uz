#!/usr/bin/env python3
"""Draws the screens that Tools/sim/sim.sh ui has written down, with the pictures and letters of the game.

  Tools/sim/sim.sh ui /tmp/ui phone.music/drive/song drive/stars3 && python3 Tools/ui/look.py /tmp/ui [back=<picture of the game>] [only=<part of a name>]
      [part=x,y,w,h] [wide=1218] [taps]
part: only this piece of the screen, in units of the 1080 high canvas from its lower left corner. taps: what a finger can touch, in red.
Colours are mixed in linear light like in the game, masks have hard edges like there.
"""
import glob, json, math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ASSETS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Game/Assets/')
STEPS = np.linspace(0, 1, 4096, dtype=np.float32)
TO_DARK = np.where(STEPS <= .0031308, 12.92 * STEPS, 1.055 * np.maximum(STEPS, 1e-9) ** (1 / 2.4) - .055).astype(np.float32)
TO_LIGHT = (lambda v: np.where(v <= .04045, v / 12.92, ((v + .055) / 1.055) ** 2.4))(np.arange(256) / 255).astype(np.float32)
light = lambda v: v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4
sheets, fonts = {}, {}


def sheet(path):
    if path not in sheets: sheets[path] = Image.open(ASSETS + path).convert('RGBA')
    return sheets[path]


def font(path, px):
    k = (path, px)
    if k not in fonts: fonts[k] = ImageFont.truetype(ASSETS + path, px) if path else ImageFont.load_default(px)
    return fonts[k]


def fit(im, w, h):
    w, h = max(1, round(w)), max(1, round(h))
    return im if im.size == (w, h) else im.resize((w, h), Image.LANCZOS if w < im.width or h < im.height else Image.BICUBIC)


def sliced(im, border, w, h, k):
    l, b, r, t = border; W, H = max(1, round(w * k)), max(1, round(h * k))
    q = min(1, w / max(1e-6, l + r), h / max(1e-6, b + t))
    xs, ys = [0, l, im.width - r, im.width], [0, t, im.height - b, im.height]
    xd, yd = [0, round(l * q * k), W - round(r * q * k), W], [0, round(t * q * k), H - round(b * q * k), H]
    out = Image.new('RGBA', (W, H))
    for i in range(3):
        for j in range(3):
            if xs[i + 1] > xs[i] and ys[j + 1] > ys[j] and xd[i + 1] > xd[i] and yd[j + 1] > yd[j]:
                out.paste(fit(im.crop((xs[i], ys[j], xs[i + 1], ys[j + 1])), xd[i + 1] - xd[i], yd[j + 1] - yd[j]), (xd[i], yd[j]))
    return out


def filled(im, how):
    method, origin, amount, clock = how; w, h = im.size; A = np.array(im)
    y, x = np.mgrid[0:h, 0:w]; u, v = (x + .5) / w, 1 - (y + .5) / h
    if method == 0: keep = u <= amount if origin == 0 else u >= 1 - amount
    elif method == 1: keep = v <= amount if origin == 0 else v >= 1 - amount
    else:
        cx, cy, whole = (.5, .5, 1.) if method == 4 else ((.5, 0., .5) if method == 3 else ((0, 0, .25), (0, 1, .25), (1, 1, .25), (1, 0, .25))[origin])
        begin = (-90, 0, 90, 180)[origin] if method == 4 else 180
        turn = np.degrees(np.arctan2((v - cy) * h, (u - cx) * w)); turn = (begin - turn if clock else turn - begin) % 360
        keep = turn <= 360 * whole * amount
    A[~keep] = 0
    return Image.fromarray(A)


def patch(d, k):
    """picture of one thing, k pixels for a unit, and the rectangle it covers"""
    x, y, w, h = d['r']
    if 'lines' in d:
        high, up = d['high']; al = d['align']; n = len(d['lines']); face = lambda px: font(d['font'], max(1, round(px * k)))
        top = y + h if al < 3 else y + h / 2 + n * high / 2 if al < 6 else y + n * high
        lines = []; pad = d['px'] * .3
        for i, runs in enumerate(d['lines']):
            wide = sum(face(r[1]).getlength(r[0]) for r in runs) / k
            lines.append((runs, x if al % 3 == 0 else x + w / 2 - wide / 2 if al % 3 == 1 else x + w - wide, top - i * high - up, wide))
        x0, x1 = min(l[1] for l in lines) - pad, max(l[1] + l[3] for l in lines) + pad; y1, y0 = top + pad, top - n * high - pad
        size = (max(1, math.ceil((x1 - x0) * k)), max(1, math.ceil((y1 - y0) * k))); out = Image.new('RGBA', size, (255, 255, 255, 0))
        for runs, lx, base, wide in lines:
            at = (lx - x0) * k
            for r in runs:
                m = Image.new('L', size); ImageDraw.Draw(m).text((at, (y1 - base) * k), r[0], font=face(r[1]), fill=255, anchor='ls'); at += face(r[1]).getlength(r[0])
                out.paste(Image.new('RGBA', size, tuple(round(255 * c) for c in (r[2] if len(r) > 2 else (1, 1, 1))) + (255,)), (0, 0), m)
        return out, (x0, y1 - size[1] / k, size[0] / k, size[1] / k)
    if 'mesh' in d:
        v = d['mesh']; x0, y0, x1, y1 = min(p[0] for p in v) if v else 0, min(p[1] for p in v) if v else 0, max(p[0] for p in v) if v else 1, max(p[1] for p in v) if v else 1
        q = 3; im = Image.new('RGBA', (max(1, math.ceil((x1 - x0) * k)) * q, max(1, math.ceil((y1 - y0) * k)) * q)); g = ImageDraw.Draw(im); T = d['tris']
        for i in range(0, len(T), 3):
            a = [v[j] for j in T[i:i + 3]]; g.polygon([((p[0] - x0) * k * q, (y1 - p[1]) * k * q) for p in a], fill=tuple(round(255 * c) for c in a[0][2:]))
        im = im.resize((im.width // q, im.height // q), Image.BOX)
        return im, (x0, y1 - im.height / k, im.width / k, im.height / k)
    if w * k < .5 or h * k < .5: return None, None
    if not d.get('pic'): im = Image.new('RGBA', (1, 1), (255, 255, 255, 255))
    else:
        s = sheet(d['pic'])
        if 'cut' in d: cx, cy, cw, ch = d['cut']; im = s.crop((round(cx), round(s.height - cy - ch), round(cx + cw), round(s.height - cy)))
        elif 'uv' in d and d['uv'] != [0, 0, 1, 1]: ux, uy, uw, uh = d['uv']; im = s.crop((round(ux * s.width), round((1 - uy - uh) * s.height), round((ux + uw) * s.width), round((1 - uy) * s.height)))
        else: im = s
    if d.get('keep'):
        q = min(w / im.width, h / im.height); nw, nh = im.width * q, im.height * q; x, y, w, h = x + (w - nw) / 2, y + (h - nh) / 2, nw, nh
    im = sliced(im, d['slice'], w, h, k) if 'slice' in d and any(d['slice']) else fit(im, w * k, h * k)
    if 'fill' in d: im = filled(im, d['fill'])
    return im, (x, y, w, h)


def draw(path, back, out, wide, part, taps):
    J = json.load(open(path)); W, H = J['size']; px0, py0, pw, ph = part or (0, 0, W, H); K = wide / pw; w, h = round(pw * K), round(ph * K)
    bg = Image.open(back).convert('RGB') if back else Image.new('RGB', (8, 8), (92, 104, 112))
    bg = bg.resize((round(W * K), round(H * K)), Image.LANCZOS).crop((round(px0 * K), round((H - py0 - ph) * K), round(px0 * K) + w, round((H - py0 - ph) * K) + h))
    C = TO_LIGHT[np.array(bg)]; masks = {}; touch = []
    for d in J['draw']:
        a, b, c, e, mx, my = d['m']; k = math.sqrt(abs(a * e - b * c)) * K
        if k < 1e-4: continue
        im, rect = patch(d, k)
        if im is None:
            if 'mask' in d: masks[d['mask']] = np.zeros((h, w), np.float32)
            continue
        for dx, dy, col in ([(s[0], s[1], s[2:]) for s in [d['shadow']]] if 'shadow' in d and ('lines' in d or 'pic' in d) else []) + [(0, 0, [1, 1, 1, d['all']] if 'mesh' in d else d['c'])]:
            x, y, rw, rh = rect; x, y = x + dx, y + dy
            # from a pixel of the screen back to a pixel of the patch
            P = lambda u, v: ((a * u + c * v + mx - px0) * K, h - (b * u + e * v + my - py0) * K)
            ox, oy = P(x, y + rh); ux, uy = (P(x + rw, y + rh)[0] - ox) / im.width, (P(x + rw, y + rh)[1] - oy) / im.width; vx, vy = (P(x, y)[0] - ox) / im.height, (P(x, y)[1] - oy) / im.height
            q = [(ox + ux * i * im.width + vx * j * im.height, oy + uy * i * im.width + vy * j * im.height) for i in (0, 1) for j in (0, 1)]
            x0, x1, y0, y1 = max(0, math.floor(min(p[0] for p in q))), min(w, math.ceil(max(p[0] for p in q))), max(0, math.floor(min(p[1] for p in q))), min(h, math.ceil(max(p[1] for p in q)))
            if 'clip' in d:
                cl = d['clip']; x0, x1 = max(x0, round((cl[0] - px0) * K)), min(x1, round((cl[2] - px0) * K)); y0, y1 = max(y0, round(h - (cl[3] - py0) * K)), min(y1, round(h - (cl[1] - py0) * K))
            inside = x1 > x0 and y1 > y0
            if inside:
                det = ux * vy - vx * uy; i00, i01, i10, i11 = vy / det, -vx / det, -uy / det, ux / det
                t = im.transform((x1 - x0, y1 - y0), Image.AFFINE, (i00, i01, i00 * (x0 - ox) + i01 * (y0 - oy), i10, i11, i10 * (x0 - ox) + i11 * (y0 - oy)), Image.BILINEAR)
                A = np.array(t); al = A[..., 3].astype(np.float32) / 255 * col[3]; full = A[..., 3] > 0
            if 'mask' in d and (dx, dy) == (0, 0):
                m = np.zeros((h, w), np.float32)
                if inside: m[y0:y1, x0:x1] = full
                if 'in' in d: m *= masks[d['in']]
                masks[d['mask']] = m
                if not d['seen']: continue
            if not inside: continue
            if 'in' in d: al = al * masks[d['in']][y0:y1, x0:x1]
            L = TO_LIGHT[A[..., :3]] * np.array([light(v) for v in col[:3]], np.float32)
            C[y0:y1, x0:x1] += (L - C[y0:y1, x0:x1]) * al[..., None]
        if d.get('tap'): touch.append((a, b, c, e, mx, my, d['r'], d['n']))
    im = Image.fromarray((np.interp(np.clip(C, 0, 1), STEPS, TO_DARK) * 255 + .5).astype(np.uint8))
    if taps:
        g = ImageDraw.Draw(im)
        for a, b, c, e, mx, my, (x, y, rw, rh), n in touch:
            if rw > .9 * W: continue
            g.polygon([((a * u + c * v + mx - px0) * K, h - (b * u + e * v + my - py0) * K) for u, v in ((x, y), (x + rw, y), (x + rw, y + rh), (x, y + rh))], outline=(255, 60, 60))
    im.save(out)


if __name__ == '__main__':
    opt = dict(a.split('=', 1) for a in sys.argv[2:] if '=' in a); taps = 'taps' in sys.argv
    for p in sorted(glob.glob(sys.argv[1] + '/*.json')):
        if opt.get('only', '') not in p: continue
        part = [float(v) for v in opt['part'].split(',')] if 'part' in opt else None
        draw(p, opt.get('back'), p[:-5] + '.png', int(opt.get('wide', 1218)), part, taps); print(p[:-5] + '.png')
