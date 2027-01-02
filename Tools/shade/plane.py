#!/usr/bin/env python3
"""A fighter from outside with the game's own paint shader, all its parts in place, wheels in.
   python3 plane.py <out.jpg> <jet>[,<jet>...] [size=900x500] [columns=2] [views=front,top,low,back,side,near] [paint=<folder with <id>_albedo.png and <id>_mask.png>] [sun=x,y,z]"""
import sys, os, json, subprocess, shutil, tempfile, numpy as np
H = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, H + '/../../Blender/planes')
import gear as G
from PIL import Image, ImageDraw
D = np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('t', '<f4', 2), ('c', 'u1', 4)]); M = H + '/../../Game/Assets/Planes/Models/'
VIEW = dict(front='-13,4.5,17:0,0,1.5:34', top='-3,24,-2:0,0,0.5:42', low='-12,-9,10:0,0,1:40', back='11,5,-17:0,0,-1:34', side='-22,1.5,1:0,.3,.8:40', near='-5.5,2.6,11:-.3,.4,5.2:38', tail='-7,3.2,-12:0,.5,-5:38')


def corners(l, glass, at=(0, 0, 0)):
    i = np.concatenate([t.ravel() for m, t in l['s'] if (m == 'glass') == glass] or [np.zeros(0, int)]).astype(int); q = np.zeros(len(i), D); q['p'], q['n'], q['t'], q['c'] = l['p'][i] + np.array(at), l['n'][i], l['u'][i], l['c'][i]; return q


def main(a):
    opt = dict(x.split('=', 1) for x in a[2:]); size = [int(x) for x in opt.get('size', '900x500').split('x')]; tmp = tempfile.mkdtemp(prefix='plane'); jobs = []; xyz = lambda o: (o['x'], o['y'], o['z'])
    for t in ('albedo', 'mask'): Image.new('RGBA' if t == 'mask' else 'RGB', (4, 4)).save(f'{tmp}/cabin_{t}.png')
    for i in a[1].split(','):
        J = json.load(open(f'{M}{i}.json')); parts = [(G.read(f'{M}{i}.kmesh')[0], (0, 0, 0))]; move, roof = G.read(f'{M}{i}_move.kmesh'), G.read(f'{M}{i}_roof.kmesh')
        parts += [(move[0], (0, 0, 0))] if os.path.exists(f'{M}{i}_move.kmesh') else []; parts.append((roof[0], xyz(J['roof']['hinge'])))
        L, blob, n = [], [], 0
        for name, glass in (('Body_LOD0', False), ('Glass', True)):
            q = np.concatenate([corners(l, glass, at) for l, at in parts]); L.append(dict(name=name, first=n, count=len(q))); n += len(q); blob.append(q.tobytes())
        open(f'{tmp}/{i}.bin', 'wb').write(b''.join(blob)); json.dump(dict(meshes=L, info=dict(plateStep=dict(x=.1, y=.1), plateCols=1, plateRows=1)), open(f'{tmp}/{i}.json', 'w'))
        for t in ('albedo', 'mask'): f = f'{opt.get("paint", M)}/{i}_{t}.png'; shutil.copy(f if os.path.exists(f) else f'{M}{i}_{t}.png', f'{tmp}/{i}_{t}.png')
        for v in opt.get('views', 'front,top,low,back').split(','):
            e, t, f = VIEW.get(v, v).split(':'); jobs.append(dict(name=f'{len(jobs):02d}', car=i, eye=[float(x) for x in e.split(',')], at=[float(x) for x in t.split(',')], fov=float(f), size=size, near=.2, sun=[float(x) for x in opt.get('sun', '-.6,.8,.45').split(',')], values=dict(_Dirt=0), glass=dict(_Cull=0), what=i + ' ' + v.split(':')[0]))
    json.dump(jobs, open(tmp + '/jobs.json', 'w')); r = subprocess.run(['node', H + '/bench.js', tmp + '/jobs.json', tmp, tmp], capture_output=True, text=True); print('\n'.join(x for x in (r.stdout + r.stderr).splitlines() if '404' not in x))
    w = int(opt.get('columns', 2)); S = Image.new('RGB', (w * size[0], -(-len(jobs) // w) * size[1])); d = ImageDraw.Draw(S)
    for n, j in enumerate(jobs): x, y = n % w * size[0], n // w * size[1]; S.paste(Image.open(f'{tmp}/{j["name"]}.png').convert('RGB'), (x, y)); d.text((x + 6, y + 4), j['what'], fill=(190, 0, 0), font_size=17)
    S.save(a[0], quality=90); print(len(jobs), 'pictures', S.size); shutil.rmtree(tmp)


if __name__ == '__main__': main(sys.argv[1:])
