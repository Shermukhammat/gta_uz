#!/usr/bin/env python3
"""The hero at a fighter, without Unity: glass roof, ladder with its door, his body and the game's own camera (Tools/sim, ClimbFilm.cs) drawn with the real shaders.
   python3 jet.py <out.jpg> [jet=j10] [who=bolta] [way=table|in|out|lift|eject|fuel|fly] [every=0.25] [from=0] [to=99] [size=560x420] [columns=5] [eye=x,y,z:x,y,z:fov]
   [start=left|right|tail|nose|far] [view=Near|Far|Seat] [hurry=seconds]
way=table: only the poses of JetClimb. fuel: the fuel truck of the hangar and its man (who=m_worker). lift: the F-35 straight up and down, with the ring on the ground. start: where he comes from. hurry: then somebody presses TEZROQ. eye: looks from there, in the plane's own axes, and not through the game's camera. Several eyes with a comma between two
of them: eye=a/b."""
import sys, os, json, subprocess, shutil, tempfile, numpy as np
H = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [H, H + '/../../Blender/planes']
import gear as G
from pose import Body, mesh, A
from PIL import Image, ImageDraw
out = os.path.abspath(sys.argv[1]); opt = dict(x.split('=', 1) for x in sys.argv[2:]); jet, who, way = opt.get('jet', 'j10'), opt.get('who', 'bolta'), opt.get('way', 'table'); tmp = tempfile.mkdtemp(prefix='jet'); size = [int(x) for x in opt.get('size', '560x420').split('x')]
r = subprocess.run([H + '/../sim/sim.sh', 'climb', tmp, f'jet={jet}', f'who={who}', f'way={way}', f'every={opt.get("every", .25)}', *(f'{b}={opt[a]}' for a, b in (('start', 'from'), ('view', 'view'), ('hurry', 'hurry')) if a in opt)], capture_output=True, text=True); print(r.stdout + r.stderr, end='')
if r.returncode: sys.exit(1)
F = [f for f in json.load(open(tmp + '/film.json'))['frames'] if float(opt.get('from', 0)) - .001 <= f['t'] <= float(opt.get('to', 99)) + .001]
D = np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('t', '<f4', 2), ('c', 'u1', 4)]); info = dict(plateStep=dict(x=.1, y=.1), plateCols=1, plateRows=1); m4 = lambda x: np.r_[np.array(x, float).reshape(3, 4), [[0, 0, 0, 1]]]


def corners(l, glass):
    i = np.concatenate([t.ravel() for m, t in l['s'] if (m == 'glass') == glass] or [np.zeros(0, int)]).astype(int); q = np.zeros(len(i), D); q['p'], q['n'], q['t'], q['c'] = l['p'][i], l['n'][i], l['u'][i], (255, 0, 0, 255); return q


def store(name, parts, albedo, mask):
    L, blob, n = [], [], 0
    for k, q in parts: L.append(dict(name=k, first=n, count=len(q))); n += len(q); blob.append(q.tobytes())
    open(f'{tmp}/{name}.bin', 'wb').write(b''.join(blob)); json.dump(dict(meshes=L, info=info), open(f'{tmp}/{name}.json', 'w')); albedo.save(f'{tmp}/{name}_albedo.png'); mask.save(f'{tmp}/{name}_mask.png')


P = opt.get('model', A + 'Planes/Models') + '/'; old = lambda e: (P if os.path.exists(P + jet + e) else A + 'Planes/Models/') + jet + e; body, legs, roof = G.read(P + jet + '.kmesh')[0], G.read(old('_gear.kmesh'))[0], G.read(old('_roof.kmesh')); pic = [Image.open(old(e)) for e in ('_albedo.png', '_mask.png')]; door = json.load(open(P + jet + '.json')).get('ladder', {}).get('rungs', 0) > 0; more = [f'Step{k}' for k in range(len(roof) - 1 - door)] + ['Door'] * door; stand = json.load(open(P + jet + '.json'))['stand']
store('plane', [('Body_LOD0', np.concatenate([corners(body, False), corners(legs, False)])), ('Glass', corners(body, True)), ('DoorGlass', corners(roof[0], True)), ('Lid', corners(roof[0], False))] + [(n, corners(l, False)) for n, l in zip(more, roof[1:])], *pic)
q = np.zeros(6, D); q['p'] = np.array([(-60, 0, -60), (-60, 0, 60), (60, 0, 60), (-60, 0, -60), (60, 0, 60), (60, 0, -60)]) - [0, stand, 0]; q['n'] = (0, 1, 0); q['t'] = .5; q['c'] = (255, 0, 0, 255); store('ground', [('G', q)], Image.new('RGB', (4, 4), (126, 124, 118)), Image.new('RGBA', (4, 4), (0, 0, 0, 20)))
lift = G.read(old('_lift.kmesh')) if os.path.exists(old('_lift.kmesh')) else []; store('lift', [(f'Leaf{k}', corners(l, False)) for k, l in enumerate(lift)], *pic)
a = np.arange(49) * np.pi / 24; c = np.stack([np.cos(a) * 8.45, 0 * a, np.sin(a) * 8.45], 1); hi = c + [0, .7, 0]; q = np.zeros(48 * 12, D); q['p'] = np.concatenate([np.stack([c[:-1], hi[:-1], c[1:], c[1:], hi[:-1], hi[1:]], 1).reshape(-1, 3), np.stack([c[:-1], c[1:], hi[:-1], c[1:], hi[1:], hi[:-1]], 1).reshape(-1, 3)])
q['n'] = (0, 1, 0); q['t'] = .5; q['c'] = (255, 0, 0, 255); [store(n, [('R', q)], Image.new('RGB', (4, 4), rgb), Image.new('RGBA', (4, 4), (0, 0, 0, 20))) for n, rgb in (('Place', (60, 230, 110)), ('NoPlace', (235, 50, 30)))]
for t in ('albedo', 'mask'): Image.new('RGBA' if t == 'mask' else 'RGB', (4, 4)).save(f'{tmp}/cabin_{t}.png')
for n in ('Parachute', 'Seat'):                                                # what flies out (JetEject), with its own colours
    if os.path.exists(f'{tmp}/{n}.json'):
        c = json.load(open(f'{tmp}/{n}.json')); i = np.array(c['t']); q = np.zeros(len(i), D); q['p'] = np.array(c['p'])[i]; q['n'] = np.array(c['n'])[i]; col = np.array(c['c'])[i]; kinds = np.unique(col, axis=0); K = np.array([np.where((kinds == x).all(1))[0][0] for x in col])
        q['t'] = np.stack([(K + .5) / len(kinds), 0 * K + .5], 1); q['c'] = (255, 0, 0, 255); im = Image.fromarray(kinds.astype(np.uint8)[None]).resize((len(kinds) * 8, 8), 0); store(n + 'Mesh', [('R', q)], im, Image.new('RGBA', (4, 4), (0, 0, 0, 30)))
def painted(name, parts):
    c = np.concatenate([p[2] for p in parts]) // 6; kinds, at = np.unique(c, axis=0, return_inverse=True); at = at.ravel(); n = int(np.ceil(np.sqrt(len(kinds)))); im = np.zeros((n, n, 3), 'u1'); im.reshape(-1, 3)[:len(kinds)] = kinds * 6 + 3; out, a = [], 0
    for k, (part, p, _) in enumerate(parts): i = at[a:a + len(p)]; a += len(p); q = np.zeros(len(p), D); q['p'] = p[:, :3]; q['n'] = p[:, 3:]; q['t'] = np.stack([(i % n + .5) / n, 1 - (i // n + .5) / n], 1); q['c'] = (255, 0, 0, 255); out.append((part, q))
    store(name, out, Image.fromarray(im).resize((n * 8, n * 8), 0), Image.new('RGBA', (4, 4), (0, 0, 0, 60)))

def block(f, level=0, plain=False): l = G.read(f)[level]; i = np.concatenate([np.array(t).ravel() for _, t in l['s']]).astype(int); c = (l['c'][i, :3] / 255.) ** 2 * (l['c'][i, 3:4] / 255.); c = np.repeat(c.reshape(-1, 3, 3).mean(1), 3, 0) if plain else c; return np.c_[l['p'][i], l['n'][i]], (np.clip(c, 0, 1) ** (1 / 2.2) * 255).astype(int)


room = json.load(open(P + jet + '.json')).get('cockpit'); at3 = lambda o: [o['x'], o['y'], o['z']]
if room: painted('room', [(n, *block(P + jet + '_cockpit.kmesh', k, True)) for k, n in enumerate(('Room', 'Chair', 'Stick', 'Lever'))]); rooms = [('Room', [0, 0, 0]), ('Chair', at3(json.load(open(P + jet + '.json'))['roof']['seat'])), ('Stick', at3(room['stick'])), ('Lever', at3(room['lever']))]
if room and F and 'inkFirst' in F[0]:                                          # what the screens show, without the thin tint of the glass
    E = np.array(at3(room['eye'])); I = np.fromfile(tmp + '/inks.bin', np.dtype([('p', '<f4', 6), ('c', 'u1', 4)])); parts = []
    for k, f in enumerate(F):
        q = I[f['inkFirst']:f['inkFirst'] + f['inkCount']].reshape(-1, 3); q = q[(q['c'][:, 0, 3] > 60) & (np.abs(q['p'][:, 0] - q['p'][:, 1]).sum(1) > 0)].reshape(-1); f['ink'] = len(q) > 0
        if len(q): parts.append((f'S{k}', np.c_[q['p'][:, :3] + (E - q['p'][:, :3]) * (np.arange(len(q)) // 6 * 2.5e-6)[:, None], q['p'][:, 3:]], q['c'][:, :3].astype(int)))
    if parts: painted('inks', parts)
if 'truck' in (F[0] if F else {}):                                             # the fuel truck, its wheels, the nozzle and the hose
    hall = A + 'Planes/Hangar/'; painted('truck', [('T', *block(hall + 'fuel_truck.bytes')), ('W', *block(hall + 'fuel_wheel.bytes'))])
    B = np.fromfile(tmp + '/things.bin', np.dtype([('p', '<f4', 6), ('c', 'u1', 4)])); painted('things', [(f'T{k}', B['p'][f['first']:f['first'] + f['count']], B['c'][f['first']:f['first'] + f['count'], :3].astype(int)) for k, f in enumerate(F)])
b = Body(who); m = mesh(b.file); W = m['W'] / m['W'].sum(1, keepdims=True); V = np.c_[m['V'], np.ones(len(m['V']))]; J = m['J'].astype(int); tri = m['F'][m['sub'][0][0]:m['sub'][-1][0] + m['sub'][-1][1]].ravel(); skins = []
for k, f in enumerate(F):
    f['home'] = np.linalg.inv(m4(f['plane']))
    if not f['bones']: continue
    S = np.array([f['home'] @ m4(x) @ m['B'][j] for j, x in enumerate(f['bones'])]); X = np.einsum('vk,vkij,vj->vi', W, S[J], V)[:, :3]; N = np.einsum('vk,vkij,vj->vi', W, S[J][:, :, :3, :3], m['N'][:, :3]); N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-9
    q = np.zeros(len(tri), D); q['p'], q['n'], q['t'], q['c'] = X[tri], N[tri], m['T'][tri], (255, 0, 0, 255); skins.append((f'P{k}', q))
coat = np.array(Image.open(f'{A}People/Textures/{who}.png').convert('RGBA')); coat[coat[..., 3] < 128, :3] = (28, 24, 22)      # between the strands of hair
store('hero', skins, Image.fromarray(coat[..., :3]), Image.new('RGBA', (4, 4), (0, 0, 0, 40)))
eyes = [e.split(':') for e in opt['eye'].split('/')] if 'eye' in opt else [None] if 'eye' in (F[0] if F else {}) else [['-4.8,1.6,8.6', '-.6,-.35,5.2', '42']]; jobs = []
for k, f in enumerate(F):
    for e, look in enumerate(eyes):
        if look: eye, at, fov = [float(x) for x in look[0].split(',')], [float(x) for x in look[1].split(',')], float(look[2])
        else: eye, at, fov = (f['home'] @ np.r_[f['eye'], 1])[:3].tolist(), (f['home'] @ np.r_[f['at'], 1])[:3].tolist(), f['fov']
        M = lambda x: (f['home'] @ m4(x)).ravel().tolist()
        jobs.append(dict(name=f'{k:03d}_{e}', car='plane', eye=eye, at=at, fov=fov, size=size, near=.05, sun=[-.79, .9, .35], values=dict(_Dirt=0), glass=dict(_Cull=0), hide=['Lid', *more], move=dict(DoorGlass=M(f['lid'])),
            also=[dict(car='ground', show=['G'], matrix=M([1, 0, 0, 0, 0, 1, 0, stand, 0, 0, 1, 0]), values=dict(_Fill=1)), dict(car='plane', show=['Lid'], matrix=M(f['lid']), cull=0, values=dict(_Fill=1))] + [dict(car='plane', show=[f'Step{i}'], matrix=M(x), values=dict(_Fill=1)) for i, x in enumerate(f['steps'])] + ([dict(car='plane', show=['Door'], matrix=M(f['door']), values=dict(_Fill=1))] if door else [])
            + [dict(car='lift', show=[f'Leaf{i}'], matrix=M(x), values=dict(_Fill=1)) for i, x in enumerate(f.get('lift', []))] + [dict(car=n, show=['R'], matrix=M([1, 0, 0, f[n][0], 0, 1, 0, f[n][1], 0, 0, 1, f[n][2]]), cull=0, values=dict(_Fill=1)) for n in ('Place', 'NoPlace') if n in f] + [dict(car=n + 'Mesh', show=['R'], matrix=M(f[n]), cull=2, values=dict(_Fill=1)) for n in ('Parachute', 'Seat') if n in f] + ([dict(car='hero', show=[f'P{k}'])] if f['bones'] else [])
            + ([dict(car='room', show=[n], matrix=M(f[n.lower()]) if n.lower() in f else [1, 0, 0, x[0], 0, 1, 0, x[1], 0, 0, 1, x[2], 0, 0, 0, 1], values=dict(_Fill=1)) for n, x in rooms] if room else [])
            + ([dict(car='inks', show=[f'S{k}'], matrix=[1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1], cull=0, values=dict(_Fill=1))] if f.get('ink') else [])
            + ([dict(car='truck', show=['T'], matrix=M(f['truck']), values=dict(_Fill=1))] + [dict(car='truck', show=['W'], matrix=M(x), values=dict(_Fill=1)) for x in f['wheels']] + [dict(car='things', show=[f'T{k}'], matrix=M([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0]), cull=0, values=dict(_Fill=1))] if 'truck' in f else [])))
ps = []
for i in range(3):
    if jobs[i::3]: json.dump(jobs[i::3], open(f'{tmp}/j{i}.json', 'w')); ps.append(subprocess.Popen(['node', H + '/../shade/bench.js', f'{tmp}/j{i}.json', tmp, tmp], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True))
print('\n'.join(l for l in ''.join(p.communicate()[0] for p in ps).splitlines() if '404' not in l))
w = int(opt.get('columns', 5)); S = Image.new('RGB', (w * size[0], -(-len(jobs) // w) * size[1])); d = ImageDraw.Draw(S)
for n, j in enumerate(jobs): f = F[n // len(eyes)]; x, y = n % w * size[0], n // w * size[1]; S.paste(Image.open(f'{tmp}/{j["name"]}.png').convert('RGB'), (x, y)); d.text((x + 6, y + 4), f"{f['t']:.2f} {f['say']}", fill=(190, 0, 0), font_size=17)
S.save(out, quality=88); print(len(jobs), 'pictures', S.size); shutil.rmtree(tmp)
