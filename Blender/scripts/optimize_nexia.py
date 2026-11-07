"""Turn the high-poly Sketchfab Nexia 2 (uzb_rx7, CC BY) into a mobile-ready car.

Run headless:
  blender -b --factory-startup --python Blender/scripts/optimize_nexia.py -- <in.fbx> <out.fbx> <preview_dir>

Output: one Body mesh + 4 wheel meshes (Wheel_FL/FR/RL/RR) with origins at
each wheel center, ~40-45k triangles total, 6 materials.
"""
import bpy, bmesh, sys, os, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT, PREVIEW = argv[0], argv[1], (argv[2] if len(argv) > 2 else None)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
scene = bpy.context.scene


def tri_count(o):
    o.data.calc_loop_triangles()
    return len(o.data.loop_triangles)


def total_tris():
    return sum(tri_count(o) for o in scene.objects if o.type == 'MESH')


def select_only(objs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]


print("BEFORE", total_tris())

# ---- 1. Delete hidden / tiny parts that cost triangles but are never seen ----
DROP = ("_caliper_brakedisk", "_support", "_brakedisk", "_tire_parts",
        "wiper_", "detail_antenna", "detail_lock", "interior_front_carchair_",
        "interior_rear_carchair_", "light_rear_reflector_part", "detail_spray_front",
        "body_parts_underbody", "light_side_cover")
for o in list(scene.objects):
    if o.type == 'MESH' and any(k in o.name for k in DROP):
        bpy.data.objects.remove(o, do_unlink=True)

# ---- 2. Apply transforms so all geometry is in real metres, Blender Z-up ----
meshes = [o for o in scene.objects if o.type == 'MESH']
select_only(meshes)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# ---- 3. Collapse materials to a small mobile set ----
MAT_MAP = {
    "carpaint": "CarPaint",
    "black": "Black", "interior": "Interior", "tire": "Tire",
    "chrome": "Chrome", "rim": "Hubcap", "mattemetal": "Chrome", "mirror": "Chrome",
    "clearglass": "Glass", "windowglass": "Glass",
    "redglass": "LampRed", "orangeglass": "LampOrange",
}
new_mats = {}
for n in set(MAT_MAP.values()):
    new_mats[n] = bpy.data.materials.new(n)
for o in scene.objects:
    if o.type != 'MESH':
        continue
    for slot in o.material_slots:
        if slot.material:
            key = slot.material.name.split(".")[0]
            slot.material = new_mats[MAT_MAP.get(key, "Black")]


def cleanup(o, ratio=None, target=None, angle=30):
    """merge doubles, clear custom normals, decimate, smooth by angle."""
    select_only([o])
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=0.0005)
    bpy.ops.object.mode_set(mode='OBJECT')
    if o.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))
    t = tri_count(o)
    if target and t > target:
        ratio = target / t
    if ratio and ratio < 1.0:
        # Keep the smooth high-poly surface as a reference for the normals.
        ref = o.copy()
        ref.data = o.data.copy()
        scene.collection.objects.link(ref)
        m = o.modifiers.new("dec", 'DECIMATE')
        m.ratio = ratio
        m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=m.name)
        bpy.ops.object.shade_smooth()
        # Transfer the original's normals onto the reduced mesh: removes the dented,
        # "crashed" look that decimation leaves on glossy paint, at zero runtime cost.
        nt = o.modifiers.new("normals", 'DATA_TRANSFER')
        nt.object = ref
        nt.use_loop_data = True
        nt.data_types_loops = {'CUSTOM_NORMAL'}
        nt.loop_mapping = 'POLYINTERP_NEAREST'
        bpy.ops.object.modifier_apply(modifier=nt.name)
        bpy.data.objects.remove(ref, do_unlink=True)
    print(f"PART {o.name} {t} -> {tri_count(o)}")


# ---- 4. Wheels: join rim + tire + nuts per corner, origin at wheel centre ----
wheels = {}
WHEEL_INFO = {}
USE_CUSTOM_HUBCAP = False   # True = replace the model's wheel with a textured stock hubcap
for corner, short in (("front_left", "FL"), ("front_right", "FR"),
                      ("rear_left", "RL"), ("rear_right", "RR")):
    parts = [o for o in scene.objects if o.name.startswith(f"wheel_{corner}_")]
    # The source model has a sporty alloy rim; a stock Nexia 2 has a steel wheel with a
    # plastic hubcap, so drop the alloy and nuts and build a hubcap below.
    for p in ([p for p in parts if p.name.endswith("_rim") or p.name.endswith("_tire_nuts")] if USE_CUSTOM_HUBCAP else []):
        parts.remove(p)
        bpy.data.objects.remove(p, do_unlink=True)
    for p in parts:
        cleanup(p, target={"tire": 2600, "rim": 2600}.get(p.name.split("_")[-1], 300))

    # Wheel geometry from the tyre: centre, radius, half width, which side of the car.
    tire = next(p for p in parts if p.name.endswith("_tire"))
    tpts = [tire.matrix_world @ Vector(cc) for cc in tire.bound_box]
    tmin = Vector((min(p.x for p in tpts), min(p.y for p in tpts), min(p.z for p in tpts)))
    tmax = Vector((max(p.x for p in tpts), max(p.y for p in tpts), max(p.z for p in tpts)))
    wc = (tmin + tmax) / 2
    side = 1.0 if wc.x > 0 else -1.0
    WHEEL_INFO[short] = (wc.copy(), (tmax.z - tmin.z) / 2, side)

    # Plastic hubcap: shallow dome with a short skirt, slot pattern comes from Hubcap.png
    # (Blender/scripts/make_hubcap.py) through planar UVs.
    if not USE_CUSTOM_HUBCAP:
        select_only(parts)
        bpy.ops.object.join()
        w = bpy.context.view_layer.objects.active
        w.name = w.data.name = f"Wheel_{short}"
        bpy.ops.object.origin_set(type='ORIGIN_GEOMETRY', center='BOUNDS')
        wheels[short] = w
        continue
    R, rings, segs = 0.205, 8, 40
    base_x = wc.x + side * 0.045            # edge of the hubcap, just inside the tyre wall
    dome = 0.03                             # centre sticks out this much further
    verts, faces, uvs = [], [], []
    verts.append((base_x + side * dome, wc.y, wc.z)); uvs.append((0.5, 0.5))
    for i in range(1, rings + 1):
        rr = R * i / rings
        h = dome * (1 - (rr / R) ** 2)
        for s in range(segs):
            a = 2 * math.pi * s / segs
            verts.append((base_x + side * h, wc.y + rr * math.cos(a), wc.z + rr * math.sin(a)))
            # u along +y (wheel front/back), v along +z; mirror u on the right side so both look alike
            uvs.append((0.5 + 0.5 * (rr / R) * math.cos(a) * side, 0.5 + 0.5 * (rr / R) * math.sin(a)))
    skirt0 = len(verts)
    for s in range(segs):                   # skirt going back into the wheel
        a = 2 * math.pi * s / segs
        verts.append((base_x - side * 0.03, wc.y + R * 0.98 * math.cos(a), wc.z + R * 0.98 * math.sin(a)))
        uvs.append((0.5 + 0.5 * math.cos(a) * side, 0.5 + 0.5 * math.sin(a)))

    def ring(i, s):
        return 1 + (i - 1) * segs + (s % segs)

    def face(*idx):                         # winding so the normal points away from the car
        faces.append(idx if side > 0 else tuple(reversed(idx)))

    for s in range(segs):
        face(0, ring(1, s), ring(1, s + 1))
    for i in range(1, rings):
        for s in range(segs):
            face(ring(i, s), ring(i + 1, s), ring(i + 1, s + 1), ring(i, s + 1))
    for s in range(segs):
        face(ring(rings, s), skirt0 + s, skirt0 + (s + 1) % segs, ring(rings, s + 1))
    me = bpy.data.meshes.new(f"wheel_{corner}_hubcap")
    me.from_pydata(verts, [], faces)
    uvl = me.uv_layers.new(name="UVChannel_1")
    for poly in me.polygons:
        for li in poly.loop_indices:
            uvl.data[li].uv = uvs[me.loops[li].vertex_index]
    me.materials.append(new_mats["Hubcap"])
    for poly in me.polygons:
        poly.use_smooth = True
    hub = bpy.data.objects.new(me.name, me)
    scene.collection.objects.link(hub)
    parts.append(hub)
    select_only(parts)
    bpy.ops.object.join()
    w = bpy.context.view_layer.objects.active
    w.name = w.data.name = f"Wheel_{short}"
    bpy.ops.object.origin_set(type='ORIGIN_GEOMETRY', center='BOUNDS')
    wheels[short] = w

# ---- 5. Body: per-object budget, then join everything else ----
BUDGET = {
    "body": 17000, "body_parts": 18000, "window_edge": 2500,
    "light_front_reflector": 1200, "side_backward_mirror_body": 5000, "side_backward_mirror": 600,
    "detail_door_handle_side": 1200, "light_rear_cover_red": 1200,
    "light_front_cover": 1000, "light_front_down_reflector": 900,
    "light_front_down": 900, "light_front": 900, "detail_mudguard_front": 700,
}
rest = [o for o in scene.objects if o.type == 'MESH' and not o.name.startswith("Wheel_")]


def world_bounds(name):
    o = scene.objects.get(name)
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    return Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))), \
           Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))


# Remember where the tail lamps and the front grille are (plates go between / below them).
TAIL_MIN, TAIL_MAX = world_bounds("light_rear_lamp_red")
GRILL_MIN, GRILL_MAX = world_bounds("detail_grid_front_edge")
for o in rest:
    budget = BUDGET.get(o.name)
    if budget is None:
        budget = max(100, min(400, int(tri_count(o) * 0.08)))
    cleanup(o, target=budget)
select_only(rest)
bpy.ops.object.join()
body = bpy.context.view_layer.objects.active
body.name = body.data.name = "Body"

# Put the car on the ground: lowest point of the tyres at z = 0, centred on x/y.
min_z = min((w.matrix_world @ Vector(c)).z for w in wheels.values() for c in w.bound_box)
for o in [body, *wheels.values()]:
    o.location.z -= min_z
for v in (TAIL_MIN, TAIL_MAX, GRILL_MIN, GRILL_MAX):
    v.z -= min_z
bpy.context.view_layer.update()

# ---- 5b. Wheel-arch liners: black plastic half-tube over each wheel plus an inner wall,
# so you never see through the wheel opening into the empty body. ----
liners = []
for short, (wc, r, side) in WHEEL_INFO.items():
    c = Vector((wc.x, wc.y, wc.z - min_z))
    R = r + 0.055                      # a little clearance over the tyre
    x_in, x_out = c.x - side * 0.17, c.x + side * 0.075   # stay inside the fender lip
    segs = 24
    verts, faces = [], []
    for i in range(segs + 1):
        a = math.radians(-12 + (180 + 24) * i / segs)     # slightly past horizontal at both ends
        y, z = c.y + math.cos(a) * R, c.z + math.sin(a) * R
        verts += [(x_in, y, z), (x_out, y, z)]
    for i in range(segs):
        k = 2 * i
        faces.append((k, k + 2, k + 3, k + 1) if side > 0 else (k, k + 1, k + 3, k + 2))
    hub = len(verts)
    verts.append((x_in, c.y, c.z - 0.06))
    for i in range(segs):
        faces.append((hub, 2 * (i + 1), 2 * i) if side > 0 else (hub, 2 * i, 2 * (i + 1)))
    me = bpy.data.meshes.new(f"Liner_{short}")
    me.from_pydata(verts, [], faces)
    me.materials.append(new_mats["Tire"])
    ob = bpy.data.objects.new(f"Liner_{short}", me)
    scene.collection.objects.link(ob)
    sol = ob.modifiers.new("thick", 'SOLIDIFY')       # thickness = visible from both sides
    sol.thickness = 0.008
    select_only([ob])
    bpy.ops.object.modifier_apply(modifier=sol.name)
    liners.append(ob)
select_only([body, *liners])
bpy.context.view_layer.objects.active = body
bpy.ops.object.join()

# ---- 6. Number plates (520 x 112 mm), textured with Blender/plate/Plate.png in Unity ----
from mathutils.bvhtree import BVHTree

PLATE_W, PLATE_H = 0.524, 0.116    # plate incl. thin edge (matches Plate.png)
plate_mat = bpy.data.materials.new("Plate")
new_mats["Plate"] = plate_mat
dg = bpy.context.evaluated_depsgraph_get()
bvh = BVHTree.FromObject(body, dg)
inv = body.matrix_world.inverted()


def surface(z, from_y, dir_y):
    """Ray from in front of / behind the car at height z along y; returns hit (world) and normal."""
    o = inv @ Vector((0.0, from_y, z))
    d = (inv.to_3x3() @ Vector((0.0, dir_y, 0.0))).normalized()
    loc, nrm, _, _ = bvh.ray_cast(o, d, 20.0)
    if loc is None:
        return None, None
    n = (body.matrix_world.to_3x3() @ nrm).normalized()
    return body.matrix_world @ loc, n


def add_plate(name, z, from_y, dir_y):
    # average a few rays over the plate area for a stable position/normal
    hits = []
    for dz in (-0.04, 0.0, 0.04):
        p, n = surface(z + dz, from_y, dir_y)
        if p is not None:
            hits.append((p, n))
    if not hits:
        print("PLATE_MISS", name)
        return None
    outer = max(hits, key=lambda h: h[0].y * -dir_y)[0]        # most outward point
    n = sum((h[1] for h in hits), Vector()).normalized()
    n = Vector((0.0, n.y, n.z)).normalized()                    # keep it straight across the car
    up = Vector((0, 0, 1))
    up = (up - n * up.dot(n)).normalized()
    right = up.cross(n)                                         # viewer's right when facing the plate
    c = Vector((0.0, outer.y, z)) + n * 0.012
    hw, hh = right * (PLATE_W / 2), up * (PLATE_H / 2)
    verts = [c - hw - hh, c + hw - hh, c + hw + hh, c - hw + hh]
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new(name="UVChannel_1")   # same name as the body UVs, so Unity reads it
    for li, (u, v) in enumerate(((0, 0), (1, 0), (1, 1), (0, 1))):
        uv.data[li].uv = (u, v)
    me.materials.append(plate_mat)
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    print(f"PLATE_AT {name} centre={tuple(round(x, 3) for x in c)} normal={tuple(round(x, 2) for x in n)}")
    return ob


# Car front is -Y. Rear plate sits on the trunk lid between the tail lamps,
# front plate on the bumper just below the grille.
rear_z = (TAIL_MIN.z + TAIL_MAX.z) / 2 - 0.035



def flat_band_centre(z0, z1, from_y, dir_y):
    """Centre height of the flattest vertical strip of bumper that fits a plate."""
    good = []
    z = z0
    while z <= z1:
        ok = True
        for dz in (-PLATE_H / 2, 0.0, PLATE_H / 2):
            p, n = surface(z + dz, from_y, dir_y)
            if p is None or abs(n.y) < 0.97:
                ok = False
                break
        if ok:
            good.append(z)
        z += 0.01
    return sorted(good)[len(good) // 2] if good else None


front_z = flat_band_centre(0.2, 0.6, -6.0, 1.0) or 0.37
ADD_PLATES = False   # plates switched off for now (Blender/scripts/make_plate.py makes the texture)
plates = [p for p in (add_plate("Plate_R", rear_z, 6.0, -1.0), add_plate("Plate_F", front_z, -6.0, 1.0)) if p] if ADD_PLATES else []
if plates:
    select_only([body, *plates])
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()

# Material colours (Unity re-creates them as URP Lit; these help the preview)
cols = {"CarPaint": (0.86, 0.87, 0.86), "Black": (0.02, 0.02, 0.02), "Tire": (0.03, 0.03, 0.03),
        "Chrome": (0.8, 0.8, 0.8), "Glass": (0.05, 0.07, 0.08), "LampRed": (0.6, 0.02, 0.02),
        "LampOrange": (0.9, 0.4, 0.02), "Hubcap": (0.62, 0.63, 0.66), "Interior": (0.16, 0.16, 0.17),
        "Plate": (0.95, 0.95, 0.95)}
for n, c in cols.items():
    new_mats[n].diffuse_color = (*c, 1.0)

# ---- report ----
for o in scene.objects:
    if o.type == 'MESH':
        print(f"FINAL {o.name} tris={tri_count(o)} loc={tuple(round(v, 3) for v in o.location)} "
              f"dims={tuple(round(v, 3) for v in o.dimensions)} mats={[s.material.name for s in o.material_slots]}")
print("AFTER", total_tris())

bpy.ops.wm.save_as_mainfile(filepath=os.path.splitext(OUT)[0] + ".blend")
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
                         bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False)

# ---- previews (workbench) ----
if PREVIEW:
    os.makedirs(PREVIEW, exist_ok=True)
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.color_type = 'MATERIAL'
    scene.display.shading.light = 'STUDIO'
    scene.render.resolution_x, scene.render.resolution_y = 900, 600
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    centre = Vector((0, 0, 0.7))
    for name, pos in (("front34", (3.6, 4.6, 1.8)), ("rear34", (-3.6, -4.6, 1.8)),
                      ("side", (6.0, 0.0, 1.0))):
        cam.location = Vector(pos)
        cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(PREVIEW, f"{name}.png")
        bpy.ops.render.render(write_still=True)
