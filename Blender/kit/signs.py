"""Printed things: traffic signs, shop signs in Uzbek with invented names, posters. Drawn with Pillow, fonts under the Open Font License.
python3 -I signs.py texture_folder -> texture_folder/sg_<name>/Color.jpg"""
import sys, os, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
F = '/usr/share/fonts/truetype/google-fonts/'
FONTS = dict(pop=F + 'Poppins-Bold.ttf', popm=F + 'Poppins-Medium.ttf', popi=F + 'Poppins-BoldItalic.ttf', anton=F + 'ofl/anton/Anton-Regular.ttf', mont=F + 'ofl/montserrat/Montserrat[wght].ttf', rob=F + 'ofl/roboto/Roboto[wdth,wght].ttf', lora=F + 'Lora-Variable.ttf')
FONTS['lora'] = next((p for p in (F + 'Lora-Variable.ttf', F + 'Lora[wght].ttf', F + 'ofl/lora/Lora[wght].ttf') if os.path.exists(p)), FONTS['pop'])


def font(n, px, w=None):
    f = ImageFont.truetype(FONTS[n], int(px))
    if w:
        try: f.set_variation_by_axes([100, w] if n == 'rob' else [w])
        except Exception: pass
    return f


def fit(d, text, n, box, w=None, maxpx=999, fill='white', align='c', stroke=0, sfill=None):
    """Text as large as the box allows."""
    x0, y0, x1, y1 = box; lo, hi = 6, maxpx
    while hi - lo > 1:
        m = (lo + hi) // 2; f = font(n, m, w); b = d.textbbox((0, 0), text, font=f, stroke_width=stroke)
        if b[2] - b[0] <= x1 - x0 and b[3] - b[1] <= y1 - y0: lo = m
        else: hi = m
    f = font(n, lo, w); b = d.textbbox((0, 0), text, font=f, stroke_width=stroke); tw, th = b[2] - b[0], b[3] - b[1]; x = x0 - b[0] + ((x1 - x0 - tw) / 2 if align == 'c' else 0 if align == 'l' else x1 - x0 - tw); d.text((x, y0 - b[1] + (y1 - y0 - th) / 2), text, font=f, fill=fill, stroke_width=stroke, stroke_fill=sfill); return lo


def crosswalk(S=512):
    im = Image.new('RGB', (S, S), (250, 250, 250)); d = ImageDraw.Draw(im); m = S * .03; d.rounded_rectangle((m, m, S - m, S - m), S * .06, fill=(20, 82, 170)); c = S / 2; d.polygon([(c, S * .10), (S * .92, S * .88), (S * .08, S * .88)], fill=(250, 250, 250))
    for i in range(5): x = S * (.20 + i * .135); d.polygon([(x, S * .85), (x + S * .075, S * .85), (x + S * .075 + (c - x) * .10, S * .77), (x + (c - x) * .10, S * .77)], fill=(16, 16, 18))
    k = (16, 16, 18); hx, hy = c + S * .02, S * .33; d.ellipse((hx - S * .042, hy - S * .042, hx + S * .042, hy + S * .042), fill=k); w = int(S * .052); L = lambda p, ww=w: (d.line([(a * S, b * S) for a, b in p], fill=k, width=ww, joint='curve'), [d.ellipse((a * S - ww / 2, b * S - ww / 2, a * S + ww / 2, b * S + ww / 2), fill=k) for a, b in p])
    L([(.51, .42), (.49, .57)], int(S * .075)); L([(.49, .57), (.55, .66), (.58, .76)]); L([(.48, .57), (.45, .67), (.38, .75)]); L([(.51, .42), (.58, .50), (.63, .53)], int(S * .036)); L([(.50, .42), (.43, .49), (.40, .56)], int(S * .036)); return im


def disc(kind, S=512):
    im = Image.new('RGB', (S, S), (150, 152, 155)); d = ImageDraw.Draw(im); e = lambda r, c: d.ellipse((S / 2 - r * S, S / 2 - r * S, S / 2 + r * S, S / 2 + r * S), fill=c)
    if kind == 'speed': e(.5, (244, 244, 244)); e(.485, (196, 22, 30)); e(.375, (248, 248, 248)); fit(d, '60', 'mont', (S * .21, S * .33, S * .79, S * .67), 700, fill=(14, 14, 16))
    else: e(.5, (244, 244, 244)); e(.485, (196, 22, 30)); d.rounded_rectangle((S * .14, S * .41, S * .86, S * .59), S * .01, fill=(250, 250, 250))
    return im


def yield_(S=512):
    im = Image.new('RGB', (S, S), (196, 22, 30)); d = ImageDraw.Draw(im); d.polygon([(S * .17, S * .10 + 0), (S * .83, S * .10), (S * .5, S * .70)], fill=(250, 250, 250)); return im           # corners are cut by the triangle of the mesh


def sky(w, h, top, bot):
    a = np.linspace(0, 1, h)[:, None, None]; return Image.fromarray((np.broadcast_to(np.array(top) * (1 - a) + np.array(bot) * a, (h, w, 3))).astype('u1'))


def poster(kind, w=1240, h=600):
    if kind == 'belt':
        im = sky(w, h, (24, 74, 132), (12, 40, 84)); d = ImageDraw.Draw(im); d.polygon([(w * .62, 0), (w, 0), (w, h), (w * .48, h)], fill=(236, 178, 40)); d.line([(w * .66, -20), (w * .96, h * 1.03)], fill=(34, 36, 40), width=int(h * .17)); d.line([(w * .66, -20), (w * .96, h * 1.03)], fill=(70, 72, 78), width=int(h * .12)); d.rounded_rectangle((w * .765, h * .36, w * .865, h * .66), 14, fill=(200, 202, 206)); d.rounded_rectangle((w * .785, h * .44, w * .845, h * .56), 8, fill=(200, 30, 34))
        fit(d, 'KAMARNI', 'pop', (w * .04, h * .10, w * .50, h * .34)); fit(d, 'TAQING!', 'pop', (w * .04, h * .36, w * .50, h * .60), fill=(250, 200, 60)); fit(d, "Sizni uyda kutishyapti", 'popm', (w * .04, h * .72, w * .46, h * .84))
    elif kind == 'juice':
        im = sky(w, h, (250, 214, 120), (242, 150, 50)); d = ImageDraw.Draw(im); r = random.Random(3)
        for i in range(26): x, y, s = r.uniform(w * .52, w), r.uniform(0, h), r.uniform(h * .05, h * .15); d.ellipse((x - s, y - s, x + s, y + s), fill=(236, r.randint(110, 150), 34)); d.ellipse((x - s * .3, y - s * .9, x + s * .5, y - s * .5), fill=(90, 140, 50))
        d.rounded_rectangle((w * .70, h * .16, w * .84, h * 1.05), 26, fill=(250, 246, 236)); d.rectangle((w * .70, h * .42, w * .84, h * .78), fill=(214, 74, 34)); d.rounded_rectangle((w * .735, h * .06, w * .805, h * .18), 10, fill=(60, 120, 60)); fit(d, 'Shirin', 'popi', (w * .71, h * .46, w * .83, h * .58)); fit(d, "BOG'", 'pop', (w * .72, h * .60, w * .82, h * .72), fill=(255, 220, 120))
        fit(d, "Shirin Bog'", 'popi', (w * .04, h * .14, w * .60, h * .46), fill=(140, 40, 16)); fit(d, "tabiiy meva sharbati", 'popm', (w * .05, h * .54, w * .52, h * .68), fill=(110, 40, 20))
    elif kind == 'city':
        im = sky(w, h, (90, 160, 210), (226, 226, 206)); d = ImageDraw.Draw(im); g = (30, 104, 120)
        d.polygon([(0, h), (0, h * .62), (w * .15, h * .52), (w * .32, h * .60), (w * .5, h * .50), (w * .72, h * .60), (w, h * .48), (w, h)], fill=(120, 164, 150)); d.pieslice((w * .56, h * .34, w * .86, h * 1.10), 180, 360, fill=(36, 140, 164)); d.rectangle((w * .56, h * .72, w * .86, h), fill=(232, 220, 190))
        for i in range(9): x = w * (.578 + i * .0325); d.pieslice((x, h * .77, x + w * .024, h * .89), 180, 360, fill=g); d.rectangle((x, h * .83, x + w * .024, h), fill=g)
        for i in range(13): a = math.pi * (i + .5) / 13; d.line([(w * .71 - math.cos(a) * w * .148, h * .72 - math.sin(a) * h * .37), (w * .71 - math.cos(a) * w * .02, h * .36)], fill=(24, 112, 140), width=4)
        fit(d, 'TOSHKENT', 'pop', (w * .04, h * .10, w * .52, h * .36), fill=(255, 255, 255), stroke=3, sfill=(24, 84, 110)); fit(d, "quyoshli shahrim mening", 'popm', (w * .05, h * .40, w * .50, h * .52), fill=(20, 74, 96))
    else:
        im = sky(w, h, (150, 28, 36), (96, 14, 24)); d = ImageDraw.Draw(im); fit(d, 'TEZLIKNI', 'anton', (w * .04, h * .10, w * .56, h * .42)); fit(d, 'OSHIRMANG', 'anton', (w * .04, h * .48, w * .56, h * .80), fill=(250, 206, 70)); s = disc('speed', 460); k = Image.new('L', s.size, 0); ImageDraw.Draw(k).ellipse((3, 3, 457, 457), fill=255); im.paste(s, (int(w * .60), int(h * .12)), k)
    return im


def shop(text, bg, fg, n='pop', sub=None, icon=None, w=1024, h=176, grad=True, edge=None, wt=None):
    """Shop sign, about 6 x 1 m."""
    im = sky(w, h, tuple(min(255, int(c * 1.10)) for c in bg), tuple(int(c * .86) for c in bg)) if grad else Image.new('RGB', (w, h), bg); d = ImageDraw.Draw(im); x0 = h * .25
    if icon: draw_icon(d, icon, (h * .16, h * .14, h * .88, h * .86), fg); x0 = h * 1.05
    if sub: fit(d, text, n, (x0, h * .12, w - h * .25, h * .64), wt, fill=fg); fit(d, sub, 'popm', (x0, h * .70, w - h * .25, h * .88), fill=fg)
    else: fit(d, text, n, (x0, h * .18, w - h * .25, h * .82), wt, fill=fg)
    if edge: d.rectangle((0, 0, w - 1, h - 1), outline=edge, width=7)
    return im


def draw_icon(d, k, b, c):
    x0, y0, x1, y1 = b; w, h = x1 - x0, y1 - y0; X = lambda f: x0 + w * f; Y = lambda f: y0 + h * f
    if k == 'cross': d.rectangle((X(.36), Y(.08), X(.64), Y(.92)), fill=c); d.rectangle((X(.08), Y(.36), X(.92), Y(.64)), fill=c)
    elif k == 'bread':
        d.ellipse((X(.04), Y(.04), X(.96), Y(.96)), fill=(224, 164, 84)); d.ellipse((X(.22), Y(.22), X(.78), Y(.78)), fill=(240, 200, 130))
        for i in range(10): a = i * .628; d.ellipse((X(.5 + .15 * math.cos(a)) - 3, Y(.5 + .15 * math.sin(a)) - 3, X(.5 + .15 * math.cos(a)) + 3, Y(.5 + .15 * math.sin(a)) + 3), fill=(170, 110, 50))
    elif k == 'cup': d.pieslice((X(.10), Y(-.20), X(.82), Y(.86)), 0, 180, fill=c); d.arc((X(.66), Y(.34), X(1.0), Y(.66)), -90, 90, fill=c, width=8); d.rectangle((X(.16), Y(.90), X(.78), Y(.96)), fill=c)
    elif k == 'basket': d.polygon([(X(.08), Y(.40)), (X(.92), Y(.40)), (X(.80), Y(.92)), (X(.20), Y(.92))], fill=c); d.arc((X(.24), Y(.04), X(.76), Y(.74)), 180, 360, fill=c, width=9)
    elif k == 'gear':
        for i in range(8): a = i * math.pi / 4; d.line([(X(.5), Y(.5)), (X(.5 + .46 * math.cos(a)), Y(.5 + .46 * math.sin(a)))], fill=c, width=int(w * .17))
        d.ellipse((X(.18), Y(.18), X(.82), Y(.82)), fill=c); d.ellipse((X(.36), Y(.36), X(.64), Y(.64)), fill=(40, 40, 44))
    elif k == 'scissors': d.line([(X(.2), Y(.1)), (X(.72), Y(.72))], fill=c, width=10); d.line([(X(.8), Y(.1)), (X(.28), Y(.72))], fill=c, width=10); d.ellipse((X(.06), Y(.62), X(.40), Y(.96)), outline=c, width=9); d.ellipse((X(.60), Y(.62), X(.94), Y(.96)), outline=c, width=9)
    elif k == 'flower':
        for i in range(6): a = i * math.pi / 3; d.ellipse((X(.5 + .26 * math.cos(a)) - w * .17, Y(.5 + .26 * math.sin(a)) - w * .17, X(.5 + .26 * math.cos(a)) + w * .17, Y(.5 + .26 * math.sin(a)) + w * .17), fill=c)
        d.ellipse((X(.34), Y(.34), X(.66), Y(.66)), fill=(250, 210, 80))
    elif k == 'phone': d.rounded_rectangle((X(.26), Y(.04), X(.74), Y(.96)), 10, fill=c); d.rectangle((X(.31), Y(.14), X(.69), Y(.80)), fill=(60, 90, 130))
    elif k == 'antler':
        for q in (-1, 1):
            P = lambda x, y: (X(.5 + q * x), Y(y)); lw = max(4, int(w * .075))
            for pts in ([(.03, .96), (.07, .78), (.20, .64), (.36, .50), (.44, .30), (.40, .06)], [(.07, .78), (.10, .60), (.06, .44)], [(.22, .62), (.24, .42), (.17, .24)], [(.40, .42), (.50, .34)], [(.43, .24), (.30, .10)]):
                d.line([P(*p_) for p_ in pts], fill=c, width=lw, joint='curve'); [d.ellipse((P(*p_)[0] - lw / 2, P(*p_)[1] - lw / 2, P(*p_)[0] + lw / 2, P(*p_)[1] + lw / 2), fill=c) for p_ in pts]
    elif k == 'star': d.polygon([(X(.5 + math.sin(i * math.pi / 5) * (.50 if i % 2 == 0 else .20)), Y(.53 - math.cos(i * math.pi / 5) * (.50 if i % 2 == 0 else .20))) for i in range(10)], fill=c)
    elif k == 'car':
        lw = max(5, int(w * .075)); d.line([(X(.00), Y(.66)), (X(.05), Y(.50)), (X(.26), Y(.44)), (X(.40), Y(.24)), (X(.70), Y(.24)), (X(.84), Y(.44)), (X(1.0), Y(.50)), (X(1.0), Y(.66))], fill=c, width=lw, joint='curve')
        [d.ellipse((X(q) - w * .11, Y(.68) - w * .11, X(q) + w * .11, Y(.68) + w * .11), outline=c, width=lw) for q in (.24, .78)]; d.line([(X(.38), Y(.68)), (X(.64), Y(.68))], fill=c, width=lw)
    elif k == 'pot': d.pieslice((X(.06), Y(.05), X(.94), Y(1.0)), 0, 180, fill=c); d.rectangle((X(.02), Y(.44), X(.98), Y(.54)), fill=c); [d.arc((X(.2 + i * .22), Y(.02), X(.34 + i * .22), Y(.40)), 90, 270, fill=c, width=6) for i in range(3)]


SHOPS = dict(                                                              # invented names only
    oziq=shop("OZIQ-OVQAT", (28, 126, 62), (255, 255, 255), icon='basket', sub="Nurli Bozorcha  ·  8:00 - 23:00"), dori=shop("DORIXONA", (16, 140, 92), (255, 255, 255), icon='cross', sub="Shifo Maskani 24/7"), non=shop("ISSIQ NON", (150, 82, 32), (255, 236, 196), 'popi', icon='bread'), osh=shop("OSH MARKAZI", (152, 28, 30), (255, 222, 120), icon='pot', sub="Usta Karim oshi, somsa, kabob"),
    choy=shop("CHOYXONA", (24, 92, 116), (255, 232, 170), 'lora', icon='cup', wt=700), avto=shop("AVTO EHTIYOT QISMLAR", (32, 36, 44), (255, 196, 30), 'anton', icon='gear'), sart=shop("SARTAROSHXONA", (54, 40, 90), (255, 255, 255), 'mont', icon='scissors', wt=700), gul=shop("GULLAR", (196, 60, 110), (255, 255, 255), 'popi', icon='flower'), tel=shop("TELEFON TA'MIRI", (30, 96, 190), (255, 255, 255), icon='phone'),
    ovchi=shop("OVCHI", (34, 60, 42), (244, 228, 188), 'lora', icon='antler', wt=700, sub="ov va baliqchilik mollari"), avtos=shop("AVTOSALON", (26, 30, 38), (255, 255, 255), 'mont', icon='car', wt=800, grad=False),
    patrul=shop("PATRUL", (24, 78, 156), (255, 255, 255), 'mont', icon='star', wt=800, grad=False), shifo=shop("SHIFOXONA", (242, 248, 246), (18, 132, 82), 'mont', icon='cross', wt=700, grad=False, sub="Salomatlik Maskani"),
    super=shop("OLTIN SAVAT", (206, 44, 36), (255, 255, 255), 'pop', sub="supermarket", w=1400, h=230, icon='basket'), kiosk=shop("Muzqaymoq  ·  Suv  ·  Gazeta", (30, 120, 170), (255, 255, 255), 'popm', w=768, h=100), mall=shop("SAMARALI PLAZA", (30, 34, 42), (240, 214, 150), 'mont', wt=700, w=1400, h=200, grad=False), fuel=shop("YO'L BAXTI", (18, 112, 74), (255, 255, 255), 'popi', sub="AI-80   AI-92   AI-95   metan", w=1200, h=200),
    kiyim=shop("KIYIMLAR", (236, 230, 220), (40, 36, 40), 'mont', wt=700, grad=False), qurilish=shop("QURILISH MOLLARI", (240, 190, 40), (36, 34, 30), 'anton'), somsa=shop("SOMSA · KABOB", (190, 80, 20), (255, 240, 200), 'anton'), med=shop("KLINIKA", (240, 244, 246), (20, 120, 160), 'mont', icon='cross', wt=700, grad=False), school=shop("MAKTAB № 128", (30, 80, 140), (255, 255, 255), 'mont', wt=600), hosp=shop("SHIFOXONA", (240, 244, 246), (180, 30, 36), 'mont', icon='cross', wt=700, grad=False),
    hotel=shop("O'ZBEKISTON", (24, 60, 110), (255, 230, 170), 'mont', wt=700, grad=False), station=shop("TOSHKENT", (24, 90, 130), (255, 255, 255), 'mont', wt=700, grad=False), circus=shop("SIRK", (24, 90, 150), (255, 220, 90), 'pop'), metro=shop("METRO", (24, 70, 150), (255, 255, 255), 'mont', wt=800, grad=False), stop=shop("Do'stlik bekati", (24, 100, 60), (255, 255, 255), 'popm', w=900, h=100))


def route(w=300, h=520):
    im = Image.new('RGB', (w, h), (244, 244, 240)); d = ImageDraw.Draw(im); d.rectangle((0, 0, w, 90), fill=(24, 100, 60)); fit(d, 'A', 'pop', (20, 12, 90, 78)); fit(d, "Bekat", 'popm', (104, 18, w - 14, 74)); y = 110
    for n, t in ((7, "Chorsu"), (19, "Yunusobod"), (28, "Chilonzor"), (51, "Vokzal"), (67, "Sirk"), (85, "Beshyog'och")): d.rounded_rectangle((18, y, 88, y + 48), 8, fill=(24, 100, 60)); fit(d, str(n), 'pop', (24, y + 8, 82, y + 40)); fit(d, t, 'popm', (102, y + 8, w - 16, y + 38), fill=(40, 40, 44), align='l', maxpx=30); y += 66
    return im


def ad(kind, w=400, h=600):
    im = sky(w, h, (40, 110, 150), (20, 60, 100)) if kind == 0 else sky(w, h, (250, 230, 200), (230, 170, 110)); d = ImageDraw.Draw(im)
    if kind == 0: d.pieslice((w * .1, h * .40, w * .9, h * 1.1), 180, 360, fill=(230, 180, 70)); fit(d, "BAHOR", 'pop', (w * .08, h * .06, w * .92, h * .20)); fit(d, "SAYLI", 'pop', (w * .08, h * .21, w * .92, h * .35), fill=(255, 214, 110)); fit(d, "xalq bayrami  ·  21-mart", 'popm', (w * .10, h * .88, w * .90, h * .94))
    else: d.ellipse((w * .14, h * .34, w * .86, h * .82), fill=(200, 120, 50)); d.ellipse((w * .22, h * .40, w * .78, h * .76), fill=(244, 214, 150)); fit(d, "Issiq non", 'popi', (w * .08, h * .06, w * .92, h * .22), fill=(130, 50, 20)); fit(d, "har kuni soat 7 dan", 'popm', (w * .10, h * .87, w * .90, h * .93), fill=(110, 50, 20))
    return im


def leaflet(kind, w=390, h=450):
    """Small prints stuck on shop windows."""
    if kind == 'aksiya': im = Image.new('RGB', (w, h), (250, 206, 40)); d = ImageDraw.Draw(im); d.rectangle((0, h * .36, w, h * .80), fill=(206, 32, 30)); fit(d, 'AKSIYA', 'anton', (w * .08, h * .06, w * .92, h * .31), fill=(200, 24, 24)); fit(d, '-20%', 'pop', (w * .06, h * .42, w * .94, h * .74)); fit(d, 'faqat shu hafta', 'popm', (w * .08, h * .86, w * .92, h * .95), fill=(60, 30, 20)); return im
    if kind == 'ochiq': im = Image.new('RGB', (420, 240), (24, 110, 60)); d = ImageDraw.Draw(im); d.rectangle((10, 10, 410, 230), outline=(240, 246, 240), width=5); fit(d, 'OCHIQ', 'pop', (40, 34, 380, 140)); fit(d, '8:00 - 23:00', 'popm', (70, 160, 350, 208)); return im
    if kind == 'yopiq': im = Image.new('RGB', (420, 240), (168, 32, 30)); d = ImageDraw.Draw(im); d.rectangle((10, 10, 410, 230), outline=(250, 240, 236), width=5); fit(d, 'YOPIQ', 'pop', (40, 34, 380, 150)); fit(d, 'dam olish kuni', 'popm', (70, 164, 350, 212)); return im
    if kind == 'chiq': im = Image.new('RGB', (420, 120), (236, 238, 232)); d = ImageDraw.Draw(im); d.rectangle((6, 6, 414, 114), outline=(30, 110, 60), width=5); fit(d, 'CHIQINDI', 'pop', (28, 28, 392, 94), fill=(24, 96, 52)); return im
    if kind == 'menyu':
        im = Image.new('RGB', (360, 540), (36, 40, 40)); d = ImageDraw.Draw(im); d.rectangle((10, 10, 350, 530), outline=(200, 160, 90), width=6); fit(d, 'MENYU', 'lora', (50, 34, 310, 100), 700, fill=(240, 206, 130)); y = 130
        for t, q in (('Osh', '35 000'), ("Lag'mon", '30 000'), ('Manti', '28 000'), ('Shashlik', '18 000'), ('Somsa', '9 000'), ('Choy', '4 000')): fit(d, t, 'popm', (34, y, 190, y + 40), align='l', maxpx=34); fit(d, q, 'popm', (200, y, 326, y + 40), align='r', maxpx=34, fill=(240, 206, 130)); y += 64
        return im
    im = Image.new('RGB', (1200, 170), (120, 26, 28)); d = ImageDraw.Draw(im); fit(d, "OSH  ·  KABOB  ·  LAG'MON  ·  MANTI", 'pop', (40, 44, 1160, 126), fill=(250, 226, 170)); d.rectangle((0, 8, 1200, 16), fill=(220, 180, 90)); d.rectangle((0, 154, 1200, 162), fill=(220, 180, 90)); return im


if __name__ == '__main__':
    out = sys.argv[1]; allp = {}
    allp.update(cross=crosswalk(), speed=disc('speed'), noentry=disc('no'), yield_=yield_(), bb1=poster('belt'), bb2=poster('juice'), bb3=poster('city'), bb4=poster('speed'), route=route(), ad0=ad(0), ad1=ad(1)); allp.update({'s_' + k: v for k, v in SHOPS.items()}); allp.update({'p_' + k: leaflet(k) for k in ('aksiya', 'ochiq', 'menyu', 'film', 'chiq', 'yopiq')})
    for n, im in allp.items(): os.makedirs(f'{out}/sg_{n}', exist_ok=True); im.convert('RGB').save(f'{out}/sg_{n}/Color.jpg', quality=93)
    W = 1500; s = Image.new('RGB', (W, 1500), 'white'); x = y = rh = 0
    for n, im in allp.items():
        k = min(360 / im.width, 220 / im.height); q = im.resize((int(im.width * k), int(im.height * k)))
        if x + q.width > W: x = 0; y += rh + 6; rh = 0
        s.paste(q, (x, y)); x += q.width + 6; rh = max(rh, q.height)
    s.crop((0, 0, W, y + rh)).save(f'{out}/_panels/signs.jpg', quality=88)
