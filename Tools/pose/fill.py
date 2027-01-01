#!/usr/bin/env python3
"""Filling a car as the player sees it, without Unity: the real plan, people and camera (Tools/sim, FillFilm.cs) drawn with the real shaders in the real city.
   python3 fill.py <out.jpg> meshes=<folder of mesh.py> pack=<folder of city.py> [who=bolta] [car=nexia2] [fuel=petrol|propane|methane|plug] [station=Turkiston] [bay=0] [side=1]
                   [every=0.5] [from=0] [to=99] [hour=15] [size=780x346] [columns=4] [eye=x,y,z:x,y,z:fov] [keep=<folder>]
eye = looks from there instead, seen from the car (its own axes)."""
import sys, os, json, subprocess, shutil, tempfile, warnings, numpy as np
H = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, H); warnings.filterwarnings('ignore')
from pose import Body, mesh, A
from PIL import Image, ImageDraw
out = os.path.abspath(sys.argv[1]); opt = dict(x.split('=', 1) for x in sys.argv[2:]); M, pack = opt['meshes'], opt['pack']; tag = f'fill{os.getpid()}'; tmp = opt.get('keep') or tempfile.mkdtemp(prefix='fill'); os.makedirs(tmp, exist_ok=True); tmp = os.path.abspath(tmp)
sim = H + '/../sim/sim.sh'; every = float(opt.get('every', .5)); size = [int(x) for x in opt.get('size', '780x346').split('x')]; hour = opt.get('hour', '15')
r = subprocess.run([sim, 'fill', tmp, *[f'{k}={opt[k]}' for k in ('who', 'car', 'fuel', 'station', 'bay', 'side') if k in opt], f'every={every}'], capture_output=True, text=True); print(r.stdout + r.stderr, end='')
if r.returncode: sys.exit(1)
look = json.loads(subprocess.run([sim, 'look', hour], capture_output=True, text=True, check=True).stdout)[hour]; film = json.load(open(tmp + '/film.json')); car = film['car']
B = np.fromfile(tmp + '/film.bin', np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('c', 'u1', 4)])); D = np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('t', '<f4', 2), ('c', 'u1', 4)]); F = [f for f in film['frames'] if float(opt.get('from', 0)) <= f['t'] <= float(opt.get('to', 99))]
info = json.load(open(f'{M}/{car}.json'))['info']; made = []


def store(name, parts, albedo, mask):
    L, blob, n = [], [], 0
    for k, q in parts: L.append(dict(name=k, first=n, count=len(q))); n += len(q); blob.append(q.tobytes())
    open(f'{M}/{name}.bin', 'wb').write(b''.join(blob)); json.dump(dict(meshes=L, info=info), open(f'{M}/{name}.json', 'w')); albedo.save(f'{M}/{name}_albedo.png'); mask.save(f'{M}/{name}_mask.png'); made.append(name)


# the tools, hoses and flaps: every colour gets a cell of a small picture
B['c'][B['c'][:, 3] == 1] = (221, 223, 221, 1); cells, at = np.unique(B['c'][:, :3], axis=0, return_inverse=True) if len(B) else (np.zeros((0, 3), 'u1'), np.zeros(0, int)); im = np.zeros((16, 16, 3), 'u1'); im[np.arange(len(cells)) // 16, np.arange(len(cells)) % 16] = cells
q = np.zeros(len(B), D); q['p'], q['n'] = B['p'], B['n']; at = at.ravel(); q['t'] = np.c_[(at % 16 + .5) / 16, 1 - (at // 16 + .5) / 16]; q['c'] = (255, 0, 0, 255)
pic = Image.fromarray(im).resize((256, 256), 0).transpose(0); pic = Image.fromarray(im).resize((256, 256), 0)
store(tag + '_things', [(f'T{k}', q[f['first']:f['first'] + f['count']]) for k, f in enumerate(F)], pic, Image.new('RGBA', (4, 4), (0, 0, 0, 110)))
# the people
who = sorted({p['who'] for f in F for p in f['people']}); skins = {w: [] for w in who}
for w in who:
    b = Body(w); m = mesh(b.file); W = m['W'] / m['W'].sum(1, keepdims=True); P = np.c_[m['V'], np.ones(len(m['V']))]; J = m['J'].astype(int)
    for k, f in enumerate(F):
        for p in f['people']:
            if p['who'] != w: continue
            S = np.array([np.r_[np.array(x).reshape(3, 4), [[0, 0, 0, 1]]] @ m['B'][j] for j, x in enumerate(p['bones'])]); X = np.einsum('vk,vkij,vj->vi', W, S[J], P)[:, :3]; N = np.einsum('vk,vkij,vj->vi', W, S[J][:, :, :3, :3], m['N'][:, :3]); N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-9
            i = m['F'][m['sub'][0][0]:m['sub'][-1][0] + m['sub'][-1][1]].ravel(); q = np.zeros(len(i), D); q['p'], q['n'], q['t'], q['c'] = X[i], N[i], m['T'][i], (255, 0, 0, 255); skins[w].append((f'P{k}', q))
    store(f'{tag}_{w}', skins[w], Image.open(f'{A}People/Textures/{w}.png').convert('RGB'), Image.new('RGBA', (4, 4), (0, 0, 0, 40)))
jobs = []; hood = next((e for e in info.get('parts', []) if e['part'] == 3), None); one = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0]; v = lambda d: np.array([d['x'], d['y'], d['z']])
for k, f in enumerate(F):
    m = np.array(f['car']).reshape(3, 4); c = dict(id=car, matrix=f['car'], values=dict(_Gone=1 << 14), paint=[.72, .735, .72])
    if f['hood'] > 0 and hood:
        a = np.radians(-52 * f['hood']); x = v(hood['axis']); K = np.array([[0, -x[2], x[1]], [x[2], 0, -x[0]], [-x[1], x[0], 0]]); R = np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K; h = v(hood['hinge']); t = h - R @ h
        c['values'].update(_Gone=8, _Cull=0, _Back=1); c['cull'] = 0; c['pieces'] = [dict(part=3, matrix=np.c_[m[:, :3] @ R, m[:, :3] @ t + m[:, 3]].ravel().tolist())]
    eye, to, fov = f['eye'], f['at'], f['fov']
    if 'eye' in opt: e, l, fov = opt['eye'].split(':'); eye, to = ((m[:, :3] @ np.array([float(x) for x in y.split(',')]) + m[:, 3]).tolist() for y in (e, l)); fov = float(fov)
    jobs.append(dict(name=f'{k:03d}', eye=eye, at=to, fov=fov, size=size, look=look, cars=[c, dict(id=tag + '_things', matrix=one, show=[f'T{k}'], values=dict(_Dirt=0))] + [dict(id=f'{tag}_{p["who"]}', matrix=one, show=[f'P{k}'], values=dict(_Dirt=0, _Fill=1.3)) for p in f['people']]))
ps = []
for i in range(3):
    if jobs[i::3]: json.dump(jobs[i::3], open(f'{tmp}/j{i}.json', 'w')); ps.append(subprocess.Popen(['node', H + '/../shade/city.js', pack, f'{tmp}/j{i}.json', tmp, M], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True))
say = ''.join(p.communicate()[0] for p in ps).replace('page: Failed to load resource: the server responded with a status of 404 (Not Found)\n', ''); print('\n'.join(l for l in say.splitlines() if 'draws' not in l or 'no number' in l))
w = int(opt.get('columns', 4)); S = Image.new('RGB', (w * size[0], -(-len(F) // w) * size[1])); d = ImageDraw.Draw(S)
for k, f in enumerate(F): x, y = k % w * size[0], k // w * size[1]; S.paste(Image.open(f'{tmp}/{k:03d}.png').convert('RGB'), (x, y)); d.text((x + 8, y + 4), f"{f['t']:.1f} {f['say']}", fill=(210, 0, 0), font_size=22)
S.save(out, quality=88); print(len(F), 'pictures', S.size)
for n in made: [os.remove(f'{M}/{n}{e}') for e in ('.bin', '.json', '_albedo.png', '_mask.png')]
if 'keep' not in opt: shutil.rmtree(tmp)
