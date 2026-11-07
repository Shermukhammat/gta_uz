"""Paint a stock Nexia-style plastic hubcap texture (front view), 512 x 512.

  blender -b --factory-startup --python Blender/scripts/make_hubcap.py -- <out.png>

Silver plastic: 8 angled teardrop slots near the edge, each with a raised lip and the black
steel wheel visible behind; large flat centre disc with a groove ring; outer lip.
Drawn per pixel with anti-aliased signed distances.
"""
import bpy, sys, math

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
N = 512
SLOTS = 8


def smooth(e0, e1, x):
    t = min(1.0, max(0.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def uneven_capsule(px, py, r1, r2, h):
    """Teardrop along +y: circle r1 at (0,0), circle r2 at (0,h)."""
    px = abs(px)
    b = (r1 - r2) / h
    a = math.sqrt(1 - b * b)
    k = -b * px + a * py
    if k < 0:
        return math.hypot(px, py) - r1
    if k > a * h:
        return math.hypot(px, py - h) - r2
    return a * px + b * py - r1


# slot shape (normalised radius units, 1 = hubcap edge)
RC, H, R1, R2, TILT = 0.735, 0.29, 0.085, 0.040, math.radians(28)
slot_frames = []
for k in range(SLOTS):
    th = 2 * math.pi * k / SLOTS + math.radians(90)
    # start (big end) slightly behind the slot centre along the tangent, axis tilted inward
    tang = (-math.sin(th), math.cos(th))
    axis = (tang[0] * math.cos(TILT) - (-math.cos(th)) * math.sin(TILT) * -1,
            tang[1] * math.cos(TILT) - (-math.sin(th)) * math.sin(TILT) * -1)
    ln = math.hypot(*axis)
    axis = (axis[0] / ln, axis[1] / ln)
    cx, cy = math.cos(th) * RC, math.sin(th) * RC
    sx, sy = cx - axis[0] * H * 0.5, cy - axis[1] * H * 0.5
    slot_frames.append((sx, sy, axis))

px_out = [0.0] * (N * N * 4)
aa = 1.6 / N
for y in range(N):
    for x in range(N):
        u, v = (x + 0.5) / N * 2 - 1, (y + 0.5) / N * 2 - 1
        r = math.hypot(u, v)
        # soft studio light from the top-left across the dish
        light = 0.5 + 0.25 * (-u + v)
        c = 0.78 - 0.07 * r + 0.08 * (light - 0.5)

        # nearest slot distance
        d = 9.0
        for sx, sy, (ax, ay) in slot_frames:
            qx, qy = u - sx, v - sy
            ly = qx * ax + qy * ay          # along the slot axis
            lx = qx * -ay + qy * ax         # across
            d = min(d, uneven_capsule(lx, ly, R1, R2, H))

        inside = 1 - smooth(-aa, aa, d)
        lip = 1 - smooth(0.018, 0.034, d)             # raised lip around each slot
        lip_edge = 1 - smooth(0.0, aa * 2.5, abs(d - 0.034))
        c += 0.07 * lip * (1 - inside) * (light * 1.4 - 0.2)
        c *= 1 - 0.25 * lip_edge
        # inside the slot: black steel wheel with a little depth shading
        hole = 0.06 + 0.05 * smooth(-0.05, 0.0, d)
        c = c * (1 - inside) + hole * inside

        # big flat centre disc and its groove
        if r < 0.40:
            c += 0.025
        groove = 1 - smooth(0.0, aa * 2.5, abs(r - 0.40) - 0.004)
        c *= 1 - 0.30 * groove

        # outer lip
        if r > 0.95:
            c = 0.70 + 0.10 * light
        edge = 1 - smooth(0.0, aa * 2.5, abs(r - 0.95) - 0.003)
        c *= 1 - 0.30 * edge
        if r > 0.997:
            c = 0.05

        i = (y * N + x) * 4
        px_out[i] = px_out[i + 1] = min(1.0, c)
        px_out[i + 2] = min(1.0, c * 1.02)
        px_out[i + 3] = 1.0

img = bpy.data.images.new("Hubcap", N, N, alpha=False)
img.pixels = px_out
img.filepath_raw = OUT
img.file_format = 'PNG'
img.save()
print("HUBCAP", OUT)
