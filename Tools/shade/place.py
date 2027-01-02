"""Puts own models (KMSH .bytes) into a city pack, to see them at their place with city.js before Unity has built anything.
    python3 place.py <pack> <new pack> <model.bytes>@x,y,z,yaw ...  [sheet=<name>:<picture.png or kit sheet>[,_Bright=2.2 ...]]  [hide=x,z,radius[,model] ...]  [until=25,80]
sheet: the picture of a submesh that does not use a Kit_ sheet. hide: takes things of the city away (RoadGap). until: metres of the detail levels."""
import json, os, struct, sys
import numpy as np
from PIL import Image


def levels(path):
    """Detail levels of a KMSH file: points, normals, uv, colours, [(sheet, indices)]."""
    b = open(path, 'rb').read(); assert b[:4] == b'KMSH', path; o = 12; L = []
    for _ in range(struct.unpack('<i', b[8:12])[0]):
        n, s = struct.unpack('<ii', b[o:o + 8]); o += 8; g = lambda t, k, at: np.frombuffer(b, t, n * k, at).reshape(n, k); P, N, U, C = g('<f4', 3, o), g('i1', 4, o + 12 * n), g('<f4', 2, o + 16 * n), g('u1', 4, o + 24 * n); o += 28 * n; S = []
        for _ in range(s): k = struct.unpack('<i', b[o:o + 4])[0]; name = b[o + 4:o + 4 + k].decode(); o += 4 + k; k = struct.unpack('<i', b[o:o + 4])[0]; S.append((name, np.frombuffer(b, '<u4', k, o + 4))); o += 4 + 4 * k
        L.append((P, N, U, C, S))
    return L


def main(src, out, *args):
    os.makedirs(out, exist_ok=True); J = json.load(open(src + '/pack.json')); blob = bytearray(open(src + '/pack.bin', 'rb').read())
    for f in os.listdir(src):
        if f not in ('pack.json', 'pack.bin') and not os.path.exists(f'{out}/{f}'): os.symlink(os.path.abspath(f'{src}/{f}'), f'{out}/{f}')
    def put(b):
        while len(blob) % 4: blob.append(0)
        at = len(blob); blob.extend(b); return at
    until = [25.0, 80.0]
    for a in args:
        if a.startswith('until='): until = [float(q) for q in a[6:].split(',')]
    for a in args:
        k, _, v = a.partition('=')
        if k == 'sheet':
            n, p = v.split(':'); p, *own = p.split(','); J.setdefault('sheets', []); J['sheets'] += [n] if n not in J['sheets'] else []; J.setdefault('values', {})['Kit_' + n] = {q.split('=')[0]: float(q.split('=')[1]) for q in own}
            for s, im in (('A', None), ('N', Image.new('RGBA', (4, 4), (128, 128, 0, 255)))):
                q = f'{out}/Kit_{n}_{s}.png'; os.path.lexists(q) and os.remove(q)
                if p.endswith('.png'): (im or Image.open(p).convert('RGBA')).save(q)
                else: os.symlink(os.path.abspath(f'{src}/Kit_{p}_{s}.png'), q)
        elif k == 'hide':
            q = v.split(','); x, z, r = map(float, q[:3]); gone = 0
            for c in J['copies']:
                if (c[1] - x) ** 2 + (c[3] - z) ** 2 < r * r and (len(q) < 4 or J['models'][c[0]]['name'] == q[3]): print('hidden', J['models'][c[0]]['name'], c[1:4]); c[2] -= 500; gone += 1
            print('hide', v, gone)
        elif '@' in a:
            path, at = a.split('@'); x, y, z, yaw = map(float, at.split(',')); name = os.path.basename(path)[:-6]; m = next((i for i, q in enumerate(J['models']) if q['name'] == name), None)
            if m is None:
                L = []; lo = hi = None
                for l, (P, N, U, C, S) in enumerate(levels(path)):
                    q = np.zeros(len(P), dtype=[('p', '<f4', 3), ('n', 'i1', 4), ('u', '<f4', 2), ('c', 'u1', 4), ('w', 'u1', 4)]); q['p'], q['n'], q['u'], q['c'] = P, N, U, C; sub = []; k0 = 0
                    for _, t in S: sub.append([k0 * 4, len(t)]); k0 += len(t)
                    J['meshes'][f'{name}_LOD{l}'] = dict(v=put(q.tobytes()), count=len(P), stride=32, at=dict(position=[3, 'f', 0], normal=[4, 'n', 12], uv=[2, 'f', 16], color=[4, 'u', 24], uv1=[4, 'u', 28]), i=put(np.concatenate([t for _, t in S]).astype('<u4').tobytes()), wide=4, sub=sub)
                    L.append(dict(until=until[l] if l < len(until) else 1e6, parts=[[f'{name}_LOD{l}', i, 'Kit_' + s] for i, (s, _) in enumerate(S)]))
                    if l == 0: lo, hi = P.min(0), P.max(0)
                L[-1]['until'] = 1e6; m = len(J['models']); J['models'].append(dict(name=name, centre=((lo + hi) / 2).tolist(), radius=float(np.linalg.norm(hi - lo) / 2), end=0, shadow=1, leaves=0, levels=L))
            c = min((q for q in J['chunks'] if q['min'][0] <= x < q['max'][0] and q['min'][1] <= z < q['max'][1]), key=lambda q: 0); new = J['copies'][c['first']:c['first'] + c['count']] + [[m, x, y, z, yaw, 1.0]]; c['first'] = len(J['copies']); c['count'] = len(new); J['copies'] += new; print('placed', name, at)
    open(out + '/pack.bin', 'wb').write(bytes(blob)); json.dump(J, open(out + '/pack.json', 'w'))


if __name__ == '__main__': main(*sys.argv[1:])
