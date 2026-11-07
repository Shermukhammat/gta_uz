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
    "black": "Black", "interior": "Black", "tire": "Tire",
    "chrome": "Chrome", "rim": "Chrome", "mattemetal": "Chrome", "mirror": "Chrome",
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
    t = tri_count(o)
    if target and t > target:
        ratio = target / t
    if ratio and ratio < 1.0:
        m = o.modifiers.new("dec", 'DECIMATE')
        m.ratio = ratio
        m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))
    print(f"PART {o.name} {t} -> {tri_count(o)}")


# ---- 4. Wheels: join rim + tire + nuts per corner, origin at wheel centre ----
wheels = {}
for corner, short in (("front_left", "FL"), ("front_right", "FR"),
                      ("rear_left", "RL"), ("rear_right", "RR")):
    parts = [o for o in scene.objects if o.name.startswith(f"wheel_{corner}_")]
    for p in parts:
        cleanup(p, target={"tire": 2600, "rim": 1500}.get(p.name.split("_")[-1], 300))
    select_only(parts)
    bpy.ops.object.join()
    w = bpy.context.view_layer.objects.active
    w.name = w.data.name = f"Wheel_{short}"
    bpy.ops.object.origin_set(type='ORIGIN_GEOMETRY', center='BOUNDS')
    wheels[short] = w

# ---- 5. Body: per-object budget, then join everything else ----
BUDGET = {
    "body": 13000, "body_parts": 14000, "window_edge": 2500,
    "light_front_reflector": 1200, "side_backward_mirror_body": 1200,
    "detail_door_handle_side": 1200, "light_rear_cover_red": 1200,
    "light_front_cover": 1000, "light_front_down_reflector": 900,
    "light_front_down": 900, "light_front": 900, "detail_mudguard_front": 700,
}
rest = [o for o in scene.objects if o.type == 'MESH' and not o.name.startswith("Wheel_")]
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

# Material colours (Unity re-creates them as URP Lit; these help the preview)
cols = {"CarPaint": (0.75, 0.75, 0.78), "Black": (0.02, 0.02, 0.02), "Tire": (0.03, 0.03, 0.03),
        "Chrome": (0.8, 0.8, 0.8), "Glass": (0.05, 0.07, 0.08), "LampRed": (0.6, 0.02, 0.02),
        "LampOrange": (0.9, 0.4, 0.02)}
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
