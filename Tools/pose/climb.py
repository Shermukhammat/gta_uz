#!/usr/bin/env python3
"""What the game shows while the hero gets into a car and out of it: his body (incar.py), the game's own camera (Tools/sim) and the real car (Tools/shade), without Unity.
   python3 climb.py <out.jpg> <folder of meshes> <bolta|aziza> <car> [view=Near|Far|Driver|Bonnet] [eyes] [from=90] [every=0.2] [only=In,Out] [columns=5]
eyes = on foot he looks through his own eyes, from = where the camera looks when he comes, 0 = along the car."""
import sys, os, json, subprocess, numpy as np
H = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, H)
from incar import Scene
from PIL import Image, ImageDraw
out, M, who, car = sys.argv[1:5]; opt = dict(x.split('=', 1) for x in sys.argv[5:] if '=' in x); eyes = 'eyes' in sys.argv[5:]
s = Scene(M, car, who); D = .02; T = dict(Walk=.4, Reach=.2, Open=.55, In=.95, Settle=.36, Sit=1.4, Push=.3, Out=.9, Away=.55, Gone=.8); way, when = [], []
for ph, long in T.items():
    for k in range(round(long / D)):
        t = (k + .5) * D; now, tt = ('Reach', 0.) if ph == 'Walk' else ('Away', .5499) if ph == 'Gone' else (ph, t); p = s.pose(now, tt)
        way.append(f"{ph} {p['at'][0]:.4f} {p['at'][1]:.4f} {p['at'][2]:.4f} {p['yaw']:.3f} {p['eyes'][0]:.4f} {p['eyes'][1]:.4f} {p['eyes'][2]:.4f}"); when.append((ph, t, now, tt))
tmp = f'/tmp/climb_{os.getpid()}'; os.makedirs(tmp, exist_ok=True); open(tmp + '/way.txt', 'w').write('\n'.join(way)); J = s.J; v = lambda d: [d[c] for c in 'xyz']; lo, hi = v(J['boundsMin']), v(J['boundsMax'])
nums = ','.join(f'{x:.4f}' for x in v(J['driverSeat']) + v(J['driverEye']) + [hi[0] - lo[0], hi[1], hi[2] - lo[2], (lo[2] + hi[2]) / 2])
r = subprocess.run(['./sim.sh', 'measure', 'climb', tmp + '/way.txt', tmp + '/cam.txt', car, opt.get('view', 'Near'), 'eyes' if eyes else 'behind', opt.get('from', '90'), nums], cwd=H + '/../sim', capture_output=True, text=True); assert os.path.exists(tmp + '/cam.txt'), (r.stdout + r.stderr)[-1500:]
C = np.loadtxt(tmp + '/cam.txt'); only = opt['only'].split(',') if 'only' in opt else None; jobs, names, step = [], [], float(opt.get('every', .2)); nxt = 0.; clock = 0.
for k, (ph, t, now, tt) in enumerate(when):
    clock += D
    if clock < nxt or only and ph not in only: continue
    nxt = clock + step; n = f'{k:04d}'; p = s.pose(now, tt, n); c = C[k]; head = c[7] > .5; names.append((n, f'{ph} {t:.2f}' + (' eyes' if head else '') + ('' if c[8] > .5 else '  CAR NOT DRAWN')))
    jobs.append(dict(name=n, car=car, size=[780, 346], fov=float(c[6]), near=.06 if head else .25, eye=c[:3].tolist(), at=(c[:3] + c[3:6]).tolist(), values=dict(_Cull=0, _Back=0) if head else {},
                     move={m: p['door'] for m in ('Door_LOD0', 'DoorCard', 'DoorGlass')}, also=[dict(car='climb_' + car, show=['Body_' + n] + ([] if head else ['Head_' + n]))], hide=[] if c[8] > .5 else s.names))
s.save(M, 'climb_' + car); json.dump(jobs, open(tmp + '/jobs.json', 'w')); r = subprocess.run(['node', 'bench.js', tmp + '/jobs.json', M, tmp], cwd=H + '/../shade', capture_output=True, text=True)
if r.returncode: print((r.stdout + r.stderr)[-1500:])
w = int(opt.get('columns', 5)); S = Image.new('RGB', (w * 780, -(-len(jobs) // w) * 346)); d = ImageDraw.Draw(S)
for k, (n, say) in enumerate(names): S.paste(Image.open(f'{tmp}/{n}.png').convert('RGB'), (k % w * 780, k // w * 346)); d.text((k % w * 780 + 10, k // w * 346 + 6), say, fill=(200, 0, 0), font_size=30)
S.resize((S.width * 2 // 5, S.height * 2 // 5) if S.width > 3200 else S.size).save(out, quality=88); print(len(jobs), 'pictures')
