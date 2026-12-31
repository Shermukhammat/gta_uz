"""Number plates. The top 180 of the 1024 pixel rows of every <id>_albedo.png belong to them: an empty plate and the figures 0-9, A-Z.
The shader (UZCarPlate.hlsl) writes the number of the car on the empty plate, so every car in the city can have its own.

    python3 plates.py <Assets folder> [id...]      puts the strip into the pictures of these cars (all when none is named)
    python3 plates.py --look <file.png>            only draws the strip

Layout in pixels (the shader has the same numbers):
    empty plate          x 0-256, y 0-60: border, line behind the region, flag, UZ
    figure k (0..35)     in the middle of a field 64 wide and 59 high: 12 fields beside the empty plate, then 16 in each row.
                         At most 29 wide and 44 high: the empty room around them keeps the neighbours out of the smaller copies of the picture
"""
import glob, os, sys
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
FONT = os.path.join(HERE, '..', '..', 'Game', 'Assets', 'UI', 'Fonts', 'BarlowCondensed-SemiBold.ttf')
SIGNS = '0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ'
W, H, S = 64, 59, 8                                                 # field of a figure, drawn 8 times larger
GROUND, INK = (229, 229, 224), (17, 18, 20)


def figure(c):
    """One figure, 44 pixels high and at most 29 wide: wide letters are narrower, like on real plates."""
    im = Image.new('RGB', (W * S, H * S), GROUND); f = ImageFont.truetype(FONT, 76 * S)
    l, t, r, b = f.getbbox(c); g = Image.new('L', (r - l, b - t), 0); ImageDraw.Draw(g).text((-l, -t), c, font=f, fill=255)
    h = 44 * S; w = min(29 * S, round((r - l) * 53 * S / (b - t)))            # as wide as if they were 53 high: the shader makes them higher again
    if c == '1': w = min(w, 17 * S)
    if c == 'I': w = min(w, 8 * S)
    g = g.resize((w, h), Image.LANCZOS)
    im.paste(Image.new('RGB', g.size, INK), ((W * S - w) // 2, (H * S - h) // 2), g)
    return im.resize((W, H), Image.LANCZOS)


def empty():
    im = Image.new('RGB', (256 * S, 60 * S), (12, 12, 13)); d = ImageDraw.Draw(im); k = lambda *v: [round(x * S) for x in v]
    d.rounded_rectangle(k(5.5, 5.5, 250.5, 54.5), 5 * S, fill=(240, 240, 236)); d.rounded_rectangle(k(7.6, 7.6, 248.4, 52.4), 3.6 * S, fill=INK)
    d.rounded_rectangle(k(8.7, 8.7, 247.3, 51.3), 2.8 * S, fill=GROUND); d.rectangle(k(49.6, 8, 50.9, 52), fill=INK)
    x0, x1 = 219, 241
    for y0, y1, c in ((12.5, 17.2, (0, 125, 190)), (17.2, 17.9, (205, 60, 60)), (17.9, 21.3, (250, 250, 250)), (21.3, 22, (205, 60, 60)), (22, 26.7, (25, 140, 65))):
        d.rectangle(k(x0, y0, x1, y1), fill=c)
    f = ImageFont.truetype(FONT, 21 * S); d.text((230 * S, 40.5 * S), 'UZ', font=f, fill=(25, 60, 140), anchor='mm')
    return im.resize((256, 60), Image.LANCZOS)


def strip():
    im = Image.new('RGB', (1024, 180), GROUND); im.paste(empty(), (0, 0))
    for k, c in enumerate(SIGNS):
        im.paste(figure(c), (W * ((k + 4) % 16), H * ((k + 4) // 16)))
    return im


def put(path, s=None):
    im = Image.open(path); assert im.width == im.height, path
    s = (s or strip()).convert(im.mode); n = im.width / 1024
    if n != 1: s = s.resize((im.width, round(180 * n)), Image.LANCZOS)
    im.paste(s, (0, 0)); im.save(path, optimize=True)


if __name__ == '__main__':
    if sys.argv[1] == '--look': strip().save(sys.argv[2])
    else:
        models = os.path.join(sys.argv[1], 'Cars', 'Models'); s = strip()
        ids = sys.argv[2:] or [os.path.basename(f)[:-5] for f in sorted(glob.glob(models + '/*.json'))]
        for i in ids: put(os.path.join(models, i + '_albedo.png'), s); print('PLATES', i)
