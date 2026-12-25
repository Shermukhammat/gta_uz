"""Fills the 'green' atlas, builds the trees and photographs their far cards: python3 -I make_trees.py kit_folder texture_folder"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from kmesh import write
import trees as T
KIT, TEX = sys.argv[1:3]; far = '--nofar' not in sys.argv
T.fill_atlas(TEX); os.makedirs(KIT + '/Textures', exist_ok=True); T.A.save(KIT + '/Textures')
M = {n: [T.tree(n, 0), T.tree(n, 1)] for n in T.TREES}
if far:
    from farbake import shoot
    import cv2
    for n in T.TREES:
        w, h, k = T.FAR[n]; a, b = T.R[n + '_a'], T.R[n + '_b']; m = M[n][0]
        r = shoot(m, KIT, dict(a=dict(dir='f', u=(-w / 2, w / 2), v=(0, h), px=(a.pw, a.ph)), b=dict(dir='r', u=(-w / 2, w / 2), v=(0, h), px=(b.pw, b.ph))), None, spp=48, alpha=True)
        for v in 'ab': c, al = r[v]; T.A.put(f'{n}_{v}', np.dstack([c[..., :3], al])); T.clear_pad(f'{n}_{v}')
    T.A.save(KIT + '/Textures')
for n in T.TREES:
    L = [m.orient_cards().welded() for m in M[n]] + [T.billboard(n)]; lo, hi = L[0].bounds(); print(n, 'size', np.round(hi - lo, 2), 'low', np.round(lo, 2), 'tris', [m.tri_count() for m in L]); write(f'{KIT}/Models/{n}.bytes', L)
L = [T.hedge(i).welded() for i in range(3)]; print('hedge', [m.tri_count() for m in L]); write(f'{KIT}/Models/hedge_2m.bytes', L)
