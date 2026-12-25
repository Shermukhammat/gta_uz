"""Rider statue made of round shapes fused together (own model). python3 -I prep_statue.py out.npz"""
import sys, math
import numpy as np, bpy, bmesh
from mathutils import Vector
C = []                                                             # chains of (x, y up, z forward, radius)
def ch(*p): C.append(p)
ch((0, 3.05, -1.25, .82), (0, 3.0, -.5, .78), (0, 3.02, .3, .78), (0, 3.12, 1.05, .80)); ch((0, 3.45, 1.35, .58), (0, 4.05, 1.80, .46), (0, 4.62, 2.18, .36), (0, 4.98, 2.38, .31)); ch((0, 5.0, 2.42, .31), (0, 4.72, 2.86, .23), (0, 4.42, 3.24, .185), (0, 4.34, 3.36, .175))
for s in (-1, 1): ch((s * .15, 5.2, 2.30, .09), (s * .18, 5.48, 2.30, .03)); ch((s * .36, 2.95, -1.35, .52), (s * .44, 2.0, -1.10, .30), (s * .44, 1.25, -1.72, .175), (s * .44, .40, -1.52, .13), (s * .44, .12, -1.42, .20))
for i in range(9): t = i / 8; ch((0, 3.95 + 1.35 * t, 1.10 + 1.10 * t, .10 + .02 * (i % 2)), (0, 4.12 + 1.35 * t, .98 + 1.10 * t, .07))
ch((.38, 2.75, 1.15, .42), (.40, 1.60, 1.28, .20), (.40, .45, 1.22, .13), (.40, .12, 1.32, .19)); ch((-.38, 2.80, 1.20, .40), (-.42, 2.15, 2.02, .22), (-.42, 1.40, 1.78, .13), (-.42, 1.18, 1.62, .17)); ch((0, 3.55, -1.92, .18), (0, 3.25, -2.38, .22), (0, 2.2, -2.52, .19), (0, 1.35, -2.42, .07))
ch((0, 4.02, -.10, .52), (0, 4.6, -.10, .47), (0, 5.10, -.04, .47)); ch((-.44, 5.24, 0, .24), (.44, 5.24, 0, .24)); ch((0, 5.45, .02, .17), (0, 5.86, .07, .285)); ch((0, 5.74, .24, .15), (0, 5.52, .26, .09)); ch((0, 6.02, .04, .30), (0, 6.20, .03, .25), (0, 6.46, .02, .06))
ch((-.50, 5.22, .04, .20), (-.74, 5.12, .70, .155), (-.72, 5.30, 1.34, .115), (-.70, 5.32, 1.52, .12)); ch((.50, 5.20, .04, .20), (.74, 4.62, .30, .16), (.36, 4.36, .95, .12)); [ch((s * .40, 4.02, .12, .34), (s * .84, 3.20, .62, .25), (s * .90, 2.30, .34, .18), (s * .90, 2.08, .70, .13)) for s in (-1, 1)]
for x in (-.42, -.14, .14, .42): ch((x, 5.18, -.30, .20), (x * 1.25, 4.5, -.72, .20), (x * 1.5, 4.0, -1.35, .20), (x * 1.6, 3.72, -2.02, .14))
ch((.78, 3.95, .55, .06), (.98, 3.0, -.95, .05), (1.0, 2.86, -1.25, .03)); ch((0, 3.86, .1, .55), (0, 3.80, -.8, .52)); ch((-.30, 4.38, 2.9, .035), (.36, 4.36, .95, .035)); ch((.20, 4.38, 2.9, .035), (.36, 4.36, .95, .035))
bpy.ops.wm.read_factory_settings(use_empty=True); bm = bmesh.new(); B = lambda p: Vector((p[0], p[2], p[1]))
for c in C:
    for a, b in zip(c[:-1], c[1:]):
        L = (B(b) - B(a)).length; n = max(2, int(L / (min(a[3], b[3]) * .45)) + 1)
        for i in range(n + 1): t = i / n; p = B(a).lerp(B(b), t); r = a[3] + (b[3] - a[3]) * t; m = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=r); bmesh.ops.translate(bm, verts=m['verts'], vec=p)
me = bpy.data.meshes.new('s'); bm.to_mesh(me); o = bpy.data.objects.new('s', me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o
r = o.modifiers.new('r', 'REMESH'); r.mode = 'VOXEL'; r.voxel_size = .055; sm = o.modifiers.new('sm', 'SMOOTH'); sm.factor = .5; sm.iterations = 4
out = {}
for i, tris in enumerate((2600, 520)):
    d = o.modifiers.new(f'd{i}', 'DECIMATE'); dg = bpy.context.evaluated_depsgraph_get(); base = o.evaluated_get(dg).to_mesh(); n0 = len(base.polygons) * 2; d.ratio = 1.0
    o.modifiers.remove(d); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = tris / n0; dg = bpy.context.evaluated_depsgraph_get(); e = o.evaluated_get(dg).to_mesh(); e.calc_loop_triangles(); P = np.empty(len(e.vertices) * 3, 'f4'); e.vertices.foreach_get('co', P); P = P.reshape(-1, 3)[:, [0, 2, 1]]; N = np.array([v.normal[:] for v in e.vertices])[:, [0, 2, 1]]; F = np.array([t.vertices[:] for t in e.loop_triangles])[:, [0, 2, 1]]; out[f'p{i}'], out[f'n{i}'], out[f'f{i}'] = P, N, F; print(i, n0, len(F), P.min(0), P.max(0)); o.modifiers.remove(d)
np.savez_compressed(sys.argv[1], **out)
