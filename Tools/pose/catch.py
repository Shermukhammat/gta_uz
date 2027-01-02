#!/usr/bin/env python3
"""Arrests and drivers who are torn out of their cars, without Unity: real people, the real Malibu 2 and its back (Tools/sim/street/CatchFilm.cs), drawn with the real shaders.
   python3 catch.py <out.jpg> meshes=<folder of Tools/shade/mesh.py with malibu2 and cage> [way=arrest|free|seat|pull|drags] [every=.25] [from=0] [to=99] [size=560x420] [columns=5] [film=<folder with film.json>]
                    [eye=x,y,z:x,y,z:fov] [of=hero|car]
eye: seen from there, in the axes of the hero's place (hero: world axes around him, car: the car's own)."""
import sys, os, json, subprocess, shutil, tempfile, numpy as np
H = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, H)
from pose import Body, mesh, A
from PIL import Image, ImageDraw
out = os.path.abspath(sys.argv[1]); opt = dict(x.split('=', 1) for x in sys.argv[2:]); M = opt['meshes']; way = opt.get('way', 'arrest'); tmp = tempfile.mkdtemp(prefix='catch'); size = [int(x) for x in opt.get('size', '560x420').split('x')]
old = opt.get('film')      # a folder with a film that is there already: another look at the same one
if old: shutil.copy(old + '/film.json', tmp)
r = subprocess.run(['true'] if old else [H + '/../sim/sim.sh', 'street', 'CatchFilm', '-v'], env=dict(os.environ, CATCH=tmp, WAY=way, EVERY=opt.get('every', '.25'), WHO=opt.get('who', 'bolta'), COP=opt.get('cop', 'm_office')), capture_output=True, text=True)
print('\n'.join(l for l in (r.stdout or '').splitlines() if 'film ' in l or 'toast' in l or 'FAILED' in l))
if not os.path.exists(tmp + '/film.json'): print((r.stdout or '')[-1500:]); sys.exit(1)
F = [f for f in json.load(open(tmp + '/film.json'))['frames'] if float(opt.get('from', 0)) - .001 <= f['t'] <= float(opt.get('to', 99)) + .001]
step = float(opt.get('every', '.25')); last = -9; G = []
for f in F:
    if f['t'] - last > step - .02: G.append(f); last = f['t']
F = G[:40]                  # more would not fit into the memory
for n in os.listdir(M):
    if n.startswith(('malibu2', 'cage', 'cabin')): os.symlink(os.path.abspath(M + '/' + n), tmp + '/' + n)
D = np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('t', '<f4', 2), ('c', 'u1', 4)]); info = json.load(open(tmp + '/malibu2.json'))['info']; full = lambda x: np.r_[np.array(x).reshape(3, 4), [[0, 0, 0, 1]]]


def store(name, parts, albedo, mask):
    L, blob, n = [], [], 0
    for k, q in parts: L.append(dict(name=k, first=n, count=len(q))); n += len(q); blob.append(q.tobytes())
    open(f'{tmp}/{name}.bin', 'wb').write(b''.join(blob)); json.dump(dict(meshes=L, info=info), open(f'{tmp}/{name}.json', 'w')); albedo.save(f'{tmp}/{name}_albedo.png'); mask.save(f'{tmp}/{name}_mask.png')


q = np.zeros(6, D); q['p'] = np.array([(-90, 0, -90), (-90, 0, 90), (90, 0, 90), (-90, 0, -90), (90, 0, 90), (90, 0, -90)]); q['n'] = (0, 1, 0); q['t'] = .5; q['c'] = (255, 255, 0, 255)
store('ground', [('G', q)], Image.new('RGB', (4, 4), (126, 124, 120)), Image.new('RGBA', (4, 4), (0, 0, 0, 20)))
a = np.linspace(0, 2 * np.pi, 15); ring = []; R = lambda r, z: np.stack([np.cos(a) * r, np.sin(a) * r, 0 * a + z], 1)
for p0, p1 in ((R(.036, -.009), R(.0405, -.009)), (R(.0405, -.009), R(.0405, .009)), (R(.0405, .009), R(.036, .009)), (R(.036, .009), R(.036, -.009))): ring += [x for k in range(14) for x in (p0[k], p1[k], p1[k + 1], p0[k], p1[k + 1], p0[k + 1])]
bar = [x for k in range(14) for x in (R(.006, -.5)[k], R(.006, .5)[k], R(.006, .5)[k + 1], R(.006, -.5)[k], R(.006, .5)[k + 1], R(.006, -.5)[k + 1])]; parts = []
for n, c in (('ring', ring), ('bar', bar)): q = np.zeros(len(c), D); q['p'] = c; q['n'] = np.array(c) * [1, 1, 0]; q['n'] /= np.linalg.norm(q['n'], axis=1, keepdims=True); q['t'] = .5; q['c'] = (255, 255, 0, 255); parts.append((n, q))
store('cuff', parts, Image.new('RGB', (4, 4), (190, 195, 202)), Image.new('RGBA', (4, 4), (0, 0, 0, 120)))
for w in sorted({p['who'] for f in F for p in f['people']}):
    b = Body(w); m = mesh(b.file); W = m['W'] / m['W'].sum(1, keepdims=True); P = np.c_[m['V'], np.ones(len(m['V']))]; J = m['J'].astype(int); skins = []; i = m['F'][m['sub'][0][0]:m['sub'][-1][0] + m['sub'][-1][1]].ravel()
    for k, f in enumerate(F):
        for e, p in enumerate(f['people']):
            if p['who'] != w: continue
            S = np.array([full(x) @ m['B'][j] for j, x in enumerate(p['bones'])]); X = np.einsum('vk,vkij,vj->vi', W, S[J], P)[:, :3]; N = np.einsum('vk,vkij,vj->vi', W, S[J][:, :, :3, :3], m['N'][:, :3]); N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-9
            q = np.zeros(len(i), D); q['p'], q['n'], q['t'], q['c'] = X[i], N[i], m['T'][i], (255, 0, 0, 255); skins.append((f'P{k}_{e}', q))
    coat = np.array(Image.open(f'{A}People/Textures/{w}.png').convert('RGBA')); coat[coat[..., 3] < 128, :3] = (28, 24, 22); store('skin_' + w, skins, Image.fromarray(coat[..., :3]), Image.new('RGBA', (4, 4), (0, 0, 0, 40)))
v = lambda d: np.array([d['x'], d['y'], d['z']]); part = {p['part']: p for p in info['parts']}; one = np.eye(4)


def swing(angle, k):
    h, x = v(part[k]['hinge']), v(part[k]['axis']); t = np.radians(angle); K = np.array([[0, -x[2], x[1]], [x[2], 0, -x[0]], [-x[1], x[0], 0]]); m = np.eye(4); m[:3, :3] = np.eye(3) + np.sin(t) * K + (1 - np.cos(t)) * K @ K; m[:3, 3] = h - m[:3, :3] @ h; return m


e, l, fov = opt.get('eye', '-2.6,1.7,-3.4:0,.8,.5:44').split(':'); jobs = []; yaw = np.radians(F[0]['yaw']); first = np.array(F[0]['hero'])
for k, f in enumerate(F):
    car = full(f['car']) if 'car' in f else None; base = car if opt.get('of') == 'car' and car is not None else one.copy()
    if base is not car: base[:3, 3] = f['hero']
    see = lambda s: (base @ np.r_[[float(x) for x in s.split(',')], 1])[:3].tolist(); flat = lambda m: np.asarray(m).ravel()[:16].tolist()
    also = [dict(car='ground', show=['G'], matrix=flat(one), values=dict(_Fill=1))] + [dict(car='skin_' + p['who'], show=[f'P{k}_{n}'], matrix=flat(one), values=dict(_Fill=1.3, _Dirt=0)) for n, p in enumerate(f['people'])]
    also += [dict(car='cuff', show=['ring' if c['ring'] else 'bar'], matrix=flat(full(c['m'])), cull=0, values=dict(_Fill=1)) for c in f['cuffs']]
    j = dict(name=f'{k:03d}', car='malibu2', eye=see(e), at=see(l), fov=float(fov), size=size, near=.05, values=dict(_Dirt=0, _Fill=1.4), also=also)
    if car is not None:
        gone, pieces = 0, []
        for n, angle in ((11, f['back']), (5, f['front'] * 62)):
            if angle > .5: gone |= 1 << n; pieces.append(dict(part=n, matrix=flat(swing(angle, n)), values=dict(_Dirt=0), lining=True))
        j['values']['_Gone'] = gone; j['pieces'] = pieces; back = one if 'car' not in f else swing(f['back'], 11)
        if way in ('arrest', 'free'): also += [dict(car='cage', show=[n], matrix=flat(car @ m), values=dict(_Fill=2.6, _Dirt=0), cull=0) for n, m in (('back', one), ('door', back))]; j['values']['_Fill'] = 2.6
        # bench.js has the car itself at the origin: everything else is moved there instead
        I = np.linalg.inv(car); j['eye'], j['at'] = ((I @ np.r_[j[x], 1])[:3].tolist() for x in ('eye', 'at'))
        for o in also: o['matrix'] = flat(I @ np.array(o['matrix']).reshape(4, 4))
    else: j['car'] = 'ground'
    jobs.append(j)
ps = []
for i in range(2):
    if jobs[i::2]: json.dump(jobs[i::2], open(f'{tmp}/j{i}.json', 'w')); ps.append(subprocess.Popen(['node', H + '/../shade/bench.js', f'{tmp}/j{i}.json', tmp, tmp], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True))
print('\n'.join(l for l in ''.join(p.communicate()[0] for p in ps).splitlines() if '404' not in l)[-1500:])
w = int(opt.get('columns', 5)); S = Image.new('RGB', (w * size[0], -(-len(jobs) // w) * size[1])); d = ImageDraw.Draw(S)
for n, j in enumerate(jobs): f = F[n]; x, y = n % w * size[0], n // w * size[1]; S.paste(Image.open(f'{tmp}/{j["name"]}.png').convert('RGB'), (x, y)); d.text((x + 6, y + 4), f"{f['t']:.2f} {f['say']}" + (f" {f['bar']:.2f}" if f['bar'] >= 0 else ''), fill=(200, 0, 0), font_size=20)
S.save(out, quality=86); print(len(jobs), 'pictures', S.size); shutil.rmtree(tmp)
