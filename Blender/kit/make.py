"""Builds all mesh files, the far atlas and kit_table.json.
python3 -I make.py kit_folder texture_folder [--nofar]      (--nofar: meshes and table only, the far pictures stay)
Whole chain, needs Python with bpy, numpy, Pillow, OpenCV: Tools/get_textures.ps1 -> prep_tex, prep_mosaic, prep_domes, signs, leaf_cards
-> bake_sheet.py homes|civic|modern|props work tex kit 48 -> make_trees.py kit tex -> make.py kit tex -> Unity menu UZ Drive/Kit/Build all.
Checks: check_faces.py kit (faces seen from behind), check_colliders.py kit (walls solid, ways through open)."""
import sys, os, json, time, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image
from kmesh import *
from atlas import Atlas
import table as T_
KIT, TEX = sys.argv[1:3]; ONLY = sys.argv[sys.argv.index('--only') + 1].split(',') if '--only' in sys.argv else None; NOFAR = '--nofar' in sys.argv
os.makedirs(KIT + '/Models', exist_ok=True); SUF = ['', '_b', '_c', '_d']

# ---- everything that is modelled: name -> (function(lod, variant), number of variants, main paint of a variant) ----
import registry
PIECES = registry.pieces()


def view_axes(v): return dict(f=((-1, 0), (0, 1)), b=((1, 0), (0, -1)), r=((0, 1), (1, 0)), l=((0, -1), (-1, 0)))[v]


def extents(lo, hi):
    e = {}
    for v in 'fbrl':
        (rx, rz), _ = view_axes(v); c = [rx * x + rz * z for x in (lo[0], hi[0]) for z in (lo[2], hi[2])]; e[v] = ((min(c), max(c)), (0.0, hi[1]))
    e['t'] = ((lo[0], hi[0]), (lo[2], hi[2])); return e


def project(shape, regs, ext, tint):
    """Simple shape with pictures projected from the five sides."""
    m = Mesh(); m.mat = 'far'; P, N = np.array(shape.p), np.array(shape.n); uv = np.zeros((len(P), 2))
    for i in range(len(P)):
        n = N[i]; v = 't' if n[1] > .6 else max('fbrl', key=lambda q: n[0] * view_axes(q)[1][0] + n[2] * view_axes(q)[1][1]); (u0, u1), (w0, w1) = ext[v]
        if v == 't': u, w = P[i][0], P[i][2]
        else: r = view_axes(v)[0]; u, w = r[0] * P[i][0] + r[1] * P[i][2], P[i][1]
        q = regs[v].uv(min(1, max(0, (u - u0) / (u1 - u0))), min(1, max(0, (w - w0) / (w1 - w0))), 1, 1); uv[i] = q[0], q[1]
    m.p = [tuple(q) for q in P]; m.n = list(shape.n); m.t = [tuple(q) for q in uv]; m.c = [(*tint, c[3]) for c in shape.c]; m.f = {'far': [i for t in shape.f.values() for i in t]}; return m


def main():
    t0 = time.time(); todo = {n: q for n, q in PIECES.items() if not ONLY or n in ONLY}; built = {}
    for n, q in todo.items():
        built[n] = [[q['f'](lod, v).welded() for lod in (0, 1)] for v in range(q.get('nv', 1))]
    # far atlas: one set of pictures for each piece, shared by its paint variants
    FA = Atlas('far', 4096, 4, 2048); ext = {}; farp = {n: q for n, q in todo.items() if q.get('shape')}
    def ppm(n):
        if 'ppm' in farp[n]: return farp[n]['ppm'] * FARK
        h = T_.BY_NAME[n]['size'][1]; w = max(T_.BY_NAME[n]['size'][0], T_.BY_NAME[n]['size'][2]); return (5.0 if h > 120 else 5.2 if h > 60 else 5.4 if h > 40 else 6.0 if w > 70 else 7.0 if w > 34 else 9.0 if w > 16 else 14.0) * FARK
    for FARK in (1.4, 1.35, 1.3, 1.25, 1.2, 1.15, 1.1, 1.05, 1.0, .95, .9, .85, .8, .75, .7):
        FA.want = []; FA.reg = {}
        for n, q in farp.items():
            lo, hi = built[n][0][0].bounds(); ext[n] = extents(lo, hi); k = ppm(n)
            for v in 'fbrlt':
                if q.get('same', {}).get(v): continue
                (a, b), (c, d) = ext[n][v]; kk = k * (.5 if v == 't' else 1); FA.add(f'{n}_{v}', b - a, d - c, px=(max(8, int(round((b - a) * kk))), max(8, int(round((d - c) * kk)))))
        try: FA.pack(); break
        except RuntimeError: continue
    print('far atlas scale', FARK, 'used', round(FA.used, 2))
    regs = {n: {v: FA.reg[f"{n}_{q.get('same', {}).get(v, v)}"] for v in 'fbrlt'} for n, q in farp.items()}; items = []
    if farp and not NOFAR:
        from farbake import shoot
        for n, q in farp.items():
            sh = q['shape'](0); slo, shi = (np.array(sh.core[0]), np.array(sh.core[1])) if hasattr(sh, 'core') else sh.bounds(); views = {}
            for v in 'fbrlt':
                if f'{n}_{v}' not in FA.reg: continue
                r = FA.reg[f'{n}_{v}']; plane = dict(f=shi[2], b=-slo[2], r=shi[0], l=-slo[0], t=shi[1])[v]; views[v] = dict(dir=v, u=ext[n][v][0], v=ext[n][v][1], px=(r.pw, r.ph), plane=plane)
            res = shoot(q['farf']().welded() if q.get('farf') else built[n][0][0], KIT, views, q['main'](0) if q.get('main') else (9, 9, 9), spp=24)
            for v, (c, d) in res.items():
                if v == 't': d = d.copy(); d[..., 0] = d[..., 1] = d[..., 3] = 128            # seen from above: plain colour, no relief (yards lie deep below the roof plane, slopes have their own normals)
                FA.put(f'{n}_{v}', c, d)
        FA.save(KIT + '/Textures')
    for n, q in todo.items():
        p = T_.BY_NAME[n]
        for v in range(q.get('nv', 1)):
            L = built[n][v]
            if q.get('lod2'): L = L + [q['lod2'](v).welded()]
            elif n in farp: L = L + [project(q['shape'](v), regs[n], ext[n], q['main'](v) if q.get('main') else (1, 1, 1)).welded()]; L = [L[0], L[2], L[2]] if q.get('lod1') == 'far' else L
            elif len(L) == 2 and q.get('f3'): L = L + [q['f'](2, v).welded()]
            lo, hi = L[0].bounds(); sz = hi - lo; name = n + SUF[v]; write(f'{KIT}/Models/{name}.bytes', L)
            it = dict(p); it['name'] = name; it['weight'] = p['weight'] / q.get('nv', 1); it['colliders'] = [c if isinstance(c, dict) else dict(kind='box', c=[round(float(a), 3) for a in c[:3]], s=[round(float(a), 3) for a in c[3:]]) for c in q['col'](v)]; items.append(it)
            bad = [a for a, s, w in zip('whd', sz, p['size']) if s > w * 1.04 + .25 or s < w * .90 - .3]
            print(f'{name:18s} size {np.round(sz, 1)} table {p["size"]} tris {[m.tri_count() for m in L]} verts {len(L[0].p)}', 'CHECK ' + ''.join(bad) if bad else '')
    if not ONLY:
        for n, q in registry.OWN.items(): it = dict(T_.BY_NAME[n]); it['colliders'] = q; items.append(it)
        order = {p['name']: i for i, p in enumerate(T_.PIECES)}; base = lambda s: s if s in order else s[:-2]; items.sort(key=lambda i: (order[base(i['name'])], i['name'])); json.dump(dict(items=items), open(KIT + '/kit_table.json', 'w'), indent=1); print(len(items), 'items')
    print('make', round(time.time() - t0), 's')
main()
