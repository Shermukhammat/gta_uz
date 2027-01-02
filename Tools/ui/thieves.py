"""The painted things of the thieves' garage: Game/Assets/World/Signs/thieves.png, 1024 x 512. Blender/kit/thieves.py knows the places:
    board "VULKANIZATSIYA" over the open garage     x 0-1024, y 0-150      3.60 x 0.53 m
    wall full of number plates inside it            x 0-1024, y 154-500    3.00 x 1.01 m
    python3 thieves.py [file.png]"""
import math, os, random, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, '..', '..'); K = 3
FONT = os.path.join(ROOT, 'Game', 'Assets', 'UI', 'Fonts', 'BarlowCondensed-SemiBold.ttf')
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, 'Game', 'Assets', 'World', 'Signs', 'thieves.png')
R = random.Random(7); N = np.random.default_rng(7)


def noise(w, h, cell, k=3):
    """Soft grey clouds, 0..1."""
    a = np.zeros((h, w))
    for i in range(k):
        c = max(2, cell >> i); s = Image.fromarray((N.random((h // c + 3, w // c + 3)) * 255).astype('u1')).resize((w, h), Image.BICUBIC); a += np.asarray(s, float) / 255 / 2 ** i
    return (a - a.min()) / (a.max() - a.min())


def text(d, x, cy, s, high, colour, spread=0.0):
    f = ImageFont.truetype(FONT, int(high / .7)); b = d.textbbox((0, 0), 'H', font=f)
    for ch in s: d.text((x, cy - (b[1] + b[3]) / 2), ch, font=f, fill=colour); x += d.textlength(ch, font=f) + spread
    return x - spread


def wide(s, high, spread=0.0): d = ImageDraw.Draw(Image.new('RGB', (8, 8))); return text(d, 0, 0, s, high, 0, spread)


def tyre(d, x, y, r):
    d.ellipse((x - r, y - r, x + r, y + r), fill=(30, 31, 34)); d.ellipse((x - r * .58, y - r * .58, x + r * .58, y + r * .58), fill=(226, 222, 208)); d.ellipse((x - r * .2, y - r * .2, x + r * .2, y + r * .2), fill=(30, 31, 34))
    for i in range(18):
        a = i * math.pi / 9; d.line((x + math.cos(a) * r * .86, y + math.sin(a) * r * .86, x + math.cos(a) * r * 1.03, y + math.sin(a) * r * 1.03), fill=(226, 222, 208), width=max(1, round(r * .07)))


def board():
    """Painted by hand on a sheet of steel long ago: yellow, letters with a shadow, rust where the screws are."""
    w, h = 1024 * K, 150 * K; im = Image.new('RGB', (w, h), (222, 168, 44)); d = ImageDraw.Draw(im)
    d.rectangle((9 * K, 9 * K, w - 9 * K, h - 9 * K), outline=(34, 52, 104), width=5 * K)
    word, high, gap = 'VULKANIZATSIYA', 84 * K, 4.2 * K; full = wide(word, high, gap); x0 = (w - full) / 2; y = h * .505
    text(d, x0 + 4 * K, y + 4 * K, word, high, (120, 84, 20), gap); text(d, x0, y, word, high, (34, 52, 104), gap)
    for s in (1, -1): tyre(d, w / 2 + s * (full / 2 + 64 * K), h / 2, 45 * K)
    im = im.resize((1024, 150), Image.LANCZOS); a = np.asarray(im, float)
    dirt = noise(1024, 150, 90); a *= (1 - .30 * np.clip(dirt - .35, 0, 1))[..., None]                                  # faded and dusty
    run = np.zeros((150, 1024))
    for x, y in [(18, 16), (1006, 16), (18, 134), (1006, 134), (340, 14), (690, 14), (512, 138)]:                        # rust from the screws
        n = np.hypot(*np.meshgrid(np.arange(1024) - x, np.arange(150) - y)); run = np.maximum(run, np.clip(1.25 - n / 11, 0, 1)); col = np.clip(1 - np.abs(np.arange(1024) - x) / R.uniform(2.5, 5), 0, 1); down = np.clip((np.arange(150) - y) / 3, 0, 1) * np.clip(1 - (np.arange(150) - y) / R.uniform(50, 120), 0, 1); run = np.maximum(run, .75 * down[:, None] * col[None])
    chip = noise(1024, 150, 26, 3); run = np.maximum(run, np.clip((chip - .80) * 9, 0, 1)); run *= .55 + .45 * noise(1024, 150, 8, 2)
    rust = np.array([96, 50, 26]) * (.75 + .5 * noise(1024, 150, 14))[..., None]; a = a * (1 - run[..., None]) + rust * run[..., None]
    return Image.fromarray(np.clip(a, 0, 255).astype('u1'))


def plate(s):
    """One number plate, 177 x 38 pixels (0.52 x 0.11 m), drawn larger."""
    k = 6; im = Image.new('RGB', (177 * k, 38 * k), (20, 20, 22)); d = ImageDraw.Draw(im); q = lambda *v: [x * k for x in v]
    d.rounded_rectangle(q(1, 1, 176, 37), 4 * k, fill=(228, 228, 222)); d.rounded_rectangle(q(2.4, 2.4, 174.6, 35.6), 3.2 * k, outline=(24, 24, 26), width=round(1.1 * k)); d.line(q(36, 3, 36, 35), fill=(24, 24, 26), width=round(1.1 * k))
    ink = (22, 23, 26); text(d, (19.5 * k - wide(s[:2], 21 * k, k) / 2), 19 * k, s[:2], 21 * k, ink, k)
    rest = s[2:] if s[2].isdigit() else s[2] + ' ' + s[3:6] + ' ' + s[6:]; text(d, 36 * k + (117 * k - wide(rest, 24 * k, 1.5 * k)) / 2, 19 * k, rest, 24 * k, ink, 1.5 * k)
    for y0, y1, c in ((8, 12, (0, 125, 190)), (12, 15.5, (250, 250, 250)), (15.5, 19.5, (25, 140, 65))): d.rectangle(q(156, y0, 170, y1), fill=c)
    text(d, 157 * k, 26 * k, 'UZ', 8.5 * k, (25, 60, 140), .3 * k)
    return im


def number():
    a = lambda: R.choice('ABCDEFGHJKLMNOPQRSTUVXYZ'); reg = R.choice(['01'] * 6 + ['10', '10', '20', '30', '40', '60', '70', '80', '90'])
    return reg + (f'{R.randint(100, 999)}{a()}{a()}{a()}' if R.random() < .16 else f'{a()}{R.randint(1, 999):03d}{a()}{a()}')


def wall():
    """Plywood with five plates in a row. Some have gone, their nails are still there."""
    W, H = 1024, 346; g = noise(W, H, 200); v = np.asarray(Image.fromarray((N.random((H // 2, 14)) * 255).astype('u1')).resize((W, H), Image.BICUBIC), float) / 255
    a = np.array([118, 86, 54]) * (.80 + .22 * g + .16 * v)[..., None]; im = Image.fromarray(np.clip(a, 0, 255).astype('u1')); d = ImageDraw.Draw(im)
    for x in (340, 683): d.line((x, 0, x, H), fill=(52, 36, 24), width=2)
    for r in range(6):
        for c in range(5):
            x, y = 110 + c * 201 + R.uniform(-4, 4), 31 + r * 56.5 + R.uniform(-3, 3); turn = R.gauss(0, 1.1)
            if R.random() < .14:
                for s in (-1, 1): d.ellipse((x + s * 62 - 2, y - 2, x + s * 62 + 2, y + 2), fill=(30, 26, 24))
                continue
            if R.random() < .07: turn = R.choice((-1, 1)) * R.uniform(9, 16)                                             # hangs on one nail
            p = plate(number()).convert('RGBA'); dirt = noise(p.width, p.height, 300, 2); q = np.asarray(p, float).copy(); q[..., :3] *= (1 - R.uniform(.05, .34) * dirt)[..., None]; p = Image.fromarray(q.astype('u1'), 'RGBA')
            p = p.rotate(turn, Image.BICUBIC, expand=True).resize((round(0.5 + (177 * math.cos(math.radians(turn)) + 38 * abs(math.sin(math.radians(turn))))), round(.5 + (38 * math.cos(math.radians(turn)) + 177 * abs(math.sin(math.radians(turn)))))), Image.LANCZOS)
            sh = Image.new('RGBA', p.size, (0, 0, 0, 0)); sh.putalpha(p.split()[3].point(lambda z: z * 150 // 255)); sh = sh.filter(ImageFilter.GaussianBlur(1.6))
            at = (round(x - p.width / 2), round(y - p.height / 2)); im.paste(sh, (at[0] + 2, at[1] + 3), sh); im.paste(p, at, p)
    return im


if __name__ == '__main__':
    im = Image.new('RGB', (1024, 512), (60, 46, 34)); im.paste(board(), (0, 0)); im.paste(wall(), (0, 154)); im.save(OUT, optimize=True); print(OUT, im.size, os.path.getsize(OUT) // 1024, 'KB')
