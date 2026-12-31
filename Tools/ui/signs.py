"""Signs of the player's own hangar: Game/Assets/Planes/Signs/sign_hangar.png (1024 x 128, over the doors, 13 x 1.63 m) and sign_sale.png
(1024 x 256, until somebody has bought it, 7 x 1.75 m). Used in Editor/Planes/HangarBuilder.cs."""
import os, sys
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__)); K = 4
FONTS = os.path.join(HERE, '..', '..', 'Game', 'Assets', 'UI', 'Fonts')
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '..', '..', 'Game', 'Assets', 'Planes', 'Signs')
GRAPHITE, WHITE, ORANGE, INK = (44, 47, 56), (246, 244, 238), (255, 125, 46), (32, 20, 44)

# A fighter from above, nose up, length 1: half of it, the other half is the mirror picture.
HALF = [(0, -.50), (.022, -.44), (.038, -.33), (.045, -.18), (.075, -.13), (.33, .13), (.335, .19), (.12, .20), (.105, .24), (.215, .36), (.215, .405), (.075, .39), (.062, .45), (0, .45)]


def jet(d, cx, cy, size, colour, turn=0):
    import math
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    p = HALF + [(-x, y) for x, y in reversed(HALF)]
    d.polygon([((cx + (x * c - y * s) * size) * K, (cy + (x * s + y * c) * size) * K) for x, y in p], fill=colour)


def text(d, x, cy, s, high, colour, spread=0):
    """Capital letters of this height, from x, centred on cy. Returns where they end."""
    f = ImageFont.truetype(os.path.join(FONTS, 'BarlowCondensed-SemiBold.ttf'), int(high / .7 * K))
    x *= K
    for ch in s:
        b = d.textbbox((0, 0), 'H', font=f); d.text((x, cy * K - (b[1] + b[3]) / 2), ch, font=f, fill=colour); x += d.textlength(ch, font=f) + spread * K
    return x / K - spread


def wide(s, high, spread=0):
    d = ImageDraw.Draw(Image.new('RGB', (8, 8))); return text(d, 0, 0, s, high, 0, spread)


def save(im, name, w, h):
    im = im.resize((w, h), Image.LANCZOS); p = os.path.join(OUT, name); im.save(p, optimize=True); print(name, os.path.getsize(p))


W, H = 1024, 128
im = Image.new('RGB', (W * K, H * K), GRAPHITE); d = ImageDraw.Draw(im)
d.rectangle((0, (H - 12) * K, W * K, H * K), fill=ORANGE)
word, high, gap = 'SHAXSIY ANGAR', 72, 9
full = wide(word, high, gap); x0 = (W - full - 116) / 2
jet(d, x0 + 44, (H - 12) / 2, 96, ORANGE, 90)
text(d, x0 + 116, (H - 12) / 2, word, high, WHITE, gap)
save(im, 'sign_hangar.png', W, H)

W, H = 1024, 256
im = Image.new('RGB', (W * K, H * K), ORANGE); d = ImageDraw.Draw(im)
d.rectangle((14 * K, 14 * K, (W - 14) * K, (H - 14) * K), outline=INK, width=6 * K)
word, high, gap = 'SOTILADI', 150, 16
text(d, (W - wide(word, high, gap)) / 2, H / 2, word, high, INK, gap)
save(im, 'sign_sale.png', W, H)
