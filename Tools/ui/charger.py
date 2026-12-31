"""Picture of the charging posts and their totem: Game/Assets/World/Signs/charger.png (1024 x 1024). Layout: StationBuilder.cs, class Skin.
Left third = front of a post (0.56 x 1.75 m), middle = front of the totem (1.10 x 3.30 m), right = plain colours for sides, base and light."""
import os, sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__)); K = 2; S = 1024 * K
TURQ, DARK, WHITE, INK = (25, 211, 197), (13, 20, 24), (232, 238, 240), (7, 12, 15)
font = lambda name, px: ImageFont.truetype(os.path.join(HERE, '..', '..', 'Game', 'Assets', 'UI', 'Fonts', f'BarlowCondensed-{name}.ttf'), int(px * K))
im = Image.new('RGB', (S, S), WHITE); d = ImageDraw.Draw(im)
R = lambda x0, y0, x1, y1, c, r=0: d.rounded_rectangle((x0 * K, y0 * K, x1 * K - 1, y1 * K - 1), r * K, fill=c)
def bolt(cx, cy, h, c):
    p = [(.16, -.5), (-.30, .08), (-.02, .08), (-.16, .5), (.30, -.10), (.02, -.10)]
    d.polygon([((cx + x * h) * K, (cy + y * h) * K) for x, y in p], fill=c)
def text(cx, cy, s, px, c, name='SemiBold'):
    f = font(name, px); b = d.textbbox((0, 0), s, font=f); d.text((cx * K - (b[0] + b[2]) / 2, cy * K - (b[1] + b[3]) / 2), s, font=f, fill=c)

# ---- post, 0..320 x 0..1000 (picture y runs down)
R(0, 0, 320, 1000, WHITE)
R(20, 20, 300, 700, INK, 26)
R(20, 640, 300, 700, INK)
R(48, 60, 272, 270, (10, 44, 52), 14)                                            # the lit screen
R(74, 104, 226, 176, (30, 74, 82), 10); R(80, 110, 178, 170, TURQ, 6); R(226, 126, 236, 154, (30, 74, 82), 3)
bolt(150, 140, 62, WHITE)
text(160, 226, '120 kVt', 54, WHITE)
bolt(160, 420, 190, TURQ)
R(110, 560, 210, 680, (34, 42, 47), 40); d.ellipse((132 * K, 582 * K, 188 * K, 638 * K), fill=(5, 8, 10)); d.ellipse((146 * K, 596 * K, 174 * K, 624 * K), fill=(62, 72, 78))
R(20, 716, 300, 728, TURQ)
text(160, 800, 'ZARYAD', 78, DARK); text(160, 868, 'elektromobil uchun', 31, (92, 104, 110), 'Medium')
R(0, 936, 320, 1000, DARK)

# ---- totem, 336..669 x 0..1000
X = 336; R(X, 0, X + 333, 1000, DARK)
R(X, 0, X + 333, 430, TURQ); bolt(X + 166, 215, 330, WHITE)
text(X + 166, 520, 'ZARYAD', 116, WHITE)
R(X + 40, 592, X + 293, 597, TURQ)
text(X + 166, 668, '2 500', 118, WHITE); text(X + 166, 748, 'so‘m / kVt·s', 48, (150, 172, 178), 'Medium')
R(X + 40, 806, X + 293, 880, (24, 40, 46), 14); text(X + 166, 843, 'CCS2   GB/T', 48, TURQ)

# ---- plain colours, each 100 x 100 from x = 700
for i, c in enumerate((WHITE, DARK, TURQ, (62, 72, 78), (180, 190, 194))): R(700, i * 110, 1000, i * 110 + 100, c)
im = im.resize((1024, 1024), Image.LANCZOS)
out = os.path.join(HERE, '..', '..', 'Game', 'Assets', 'World', 'Signs', 'charger.png') if len(sys.argv) < 2 else sys.argv[1]
im.save(out, optimize=True); print(out, os.path.getsize(out))
