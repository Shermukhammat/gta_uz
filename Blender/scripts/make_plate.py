"""Render a realistic Uzbek car plate texture.

  blender -b --factory-startup --python Blender/scripts/make_plate.py -- <out.png> [region] [number]

Default "01" | "A 777 AA" (01 = Tashkent city). 520 x 112 mm plate inside a black plastic frame,
narrow DIN-style font (Windows Bahnschrift, falls back to Arial Narrow / Blender font),
raised characters and border with cavity shading, two screws, faint wear. 1024 x 256 px.
"""
import bpy, sys, os, random

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
REGION = argv[1] if len(argv) > 1 else "01"
NUMBER = argv[2] if len(argv) > 2 else "A 777 AA"

PW, PH = 0.52, 0.112                     # plate
FW, FH = 0.524, 0.116                    # thin dark edge around the plate (texture covers it)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

font = None
for f in (r"C:\Windows\Fonts\bahnschrift.ttf", r"C:\Windows\Fonts\ARIALN.TTF", r"C:\Windows\Fonts\arialbd.ttf"):
    if os.path.exists(f):
        font = bpy.data.fonts.load(f)
        print("FONT", f)
        break


def mat(name, rgb, rough=0.6):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1.0)
    m.roughness = rough
    return m


plate_white = mat("PlateWhite", (1.0, 1.0, 1.0), 0.5)
ink = mat("Ink", (0.0, 0.0, 0.0), 0.4)
frame_black = mat("Frame", (0.035, 0.035, 0.04), 0.7)
blue, green, red = mat("Blue", (0.0, 0.40, 0.72)), mat("Green", (0.05, 0.55, 0.22)), mat("Red", (0.75, 0.05, 0.1))
white = mat("White", (0.95, 0.95, 0.95))
steel = mat("Steel", (0.55, 0.56, 0.58), 0.3)


def box(name, cx, cy, w, h, depth, m, z=0.0, bevel=0.0, rounded=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(cx, cy, z + depth / 2))
    o = bpy.context.active_object
    o.name = name
    o.scale = (w, h, depth)
    bpy.ops.object.transform_apply(scale=True)
    if rounded > 0:
        md = o.modifiers.new("round", 'BEVEL')
        md.affect = 'EDGES'
        md.width = rounded
        md.segments = 6
        md.limit_method = 'ANGLE'
    if bevel > 0:
        md = o.modifiers.new("bev", 'BEVEL')
        md.width = bevel
        md.segments = 2
    o.data.materials.append(m)
    return o


def text(body, x, y, size, m, z, condense=0.86, extrude=0.0009, bold=0.0, spacing=1.08, word=1.0):
    bpy.ops.object.text_add(location=(x, y, z))
    o = bpy.context.active_object
    o.data.body = body
    if font:
        o.data.font = font
    o.data.size = size
    o.data.align_x = 'CENTER'
    o.data.align_y = 'CENTER'
    o.data.space_character = spacing
    o.data.space_word = word
    o.data.offset = bold
    o.data.extrude = extrude
    o.data.bevel_depth = 0.00035
    o.data.bevel_resolution = 2
    o.scale.x = condense
    o.data.materials.append(m)
    return o


# Frame (black plastic holder) and the plate itself with rounded corners.
box("Frame", 0, 0, FW, FH, 0.004, frame_black, z=-0.004, rounded=0.006)
box("Plate", 0, 0, PW, PH, 0.0012, plate_white, z=0.0, bevel=0.0006)
# Raised black border line just inside the plate edge.
t, inset = 0.0028, 0.0045
for name, cx, cy, w, h in (("BT", 0, PH / 2 - inset, PW - 2 * inset, t), ("BB", 0, -PH / 2 + inset, PW - 2 * inset, t),
                           ("BL", -PW / 2 + inset, 0, t, PH - 2 * inset), ("BR", PW / 2 - inset, 0, t, PH - 2 * inset)):
    box(name, cx, cy, w, h, 0.0008, ink, z=0.0012, bevel=0.0003)

# Region code block and separator.
reg_w = 0.088
box("Sep", -PW / 2 + inset + reg_w, 0, t, PH - 2 * inset, 0.0008, ink, z=0.0012, bevel=0.0003)
text(REGION, -PW / 2 + inset + reg_w / 2, -0.004, 0.084, ink, z=0.0012, condense=0.8, bold=0.0012)

# Main number.
text(NUMBER, -0.008, -0.006, 0.112, ink, z=0.0012, condense=0.8, bold=0.0016, spacing=1.0, word=0.55)

# Flag (blue / white / green with thin red lines) + "UZ".
fx, fy, fw, fh = PW / 2 - 0.036, 0.022, 0.040, 0.028
s = fh / 3
box("FlagEdge", fx, fy, fw + 0.0016, fh + 0.0016, 0.0002, ink, z=0.0011)
box("FlagB", fx, fy + s, fw, s, 0.0003, blue, z=0.0012)
box("FlagW", fx, fy, fw, s, 0.0003, white, z=0.0012)
box("FlagG", fx, fy - s, fw, s, 0.0003, green, z=0.0012)
box("FlagR1", fx, fy + s / 2, fw, 0.0011, 0.00035, red, z=0.0012)
box("FlagR2", fx, fy - s / 2, fw, 0.0011, 0.00035, red, z=0.0012)
text("UZ", fx, -0.026, 0.030, blue, z=0.0012, condense=1.0, extrude=0.0005)

# Two screws in the top border area.
for sx in (-0.13, 0.13):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.0045, location=(sx, PH / 2 - 0.012, 0.0012))
    sc = bpy.context.active_object
    sc.scale.z = 0.35
    sc.data.materials.append(steel)

# Camera + render: workbench with studio light and cavity for an embossed, printed look.
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.data.type = 'ORTHO'
cam.data.ortho_scale = FW
cam.location = (0, 0, 1)
scene.camera = cam
scene.render.engine = 'BLENDER_WORKBENCH'
sh = scene.display.shading
sh.light = 'STUDIO'
sh.color_type = 'MATERIAL'
sh.show_cavity = True
sh.cavity_type = 'BOTH'
sh.cavity_ridge_factor = 1.2
sh.cavity_valley_factor = 1.4
sh.curvature_ridge_factor = 1.0
sh.curvature_valley_factor = 1.2
sh.show_specular_highlight = True
scene.display.render_aa = '16'
scene.display_settings.display_device = 'sRGB'
scene.view_settings.view_transform = 'Standard'
scene.render.resolution_x = 1024
scene.render.resolution_y = int(1024 * FH / FW)
scene.render.filepath = OUT
scene.render.image_settings.file_format = 'PNG'
bpy.ops.render.render(write_still=True)

# Light wear: faint dirt toward the bottom, tiny speckles. Done on the saved image.
img = bpy.data.images.load(OUT)
w, h = img.size
px = list(img.pixels)
rnd = random.Random(3)
LO, HI = 0.16, 0.74   # studio lighting renders white as grey and black as dark grey; stretch back
for y in range(h):
    grime = max(0.0, 1.0 - y / (h * 0.45)) * 0.05
    for x in range(w):
        i = (y * w + x) * 4
        k = 1.0 - grime - (rnd.random() * 0.02)
        for c in range(3):
            v = (px[i + c] - LO) / (HI - LO)
            px[i + c] = min(1.0, max(0.0, v)) * k * (0.985 if c == 2 else 1.0)
img.pixels = px
img.filepath_raw = OUT
img.file_format = 'PNG'
img.save()
print("PLATE", OUT, w, h)
