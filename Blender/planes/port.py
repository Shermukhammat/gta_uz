"""Where the fuel hose goes into a fighter: on its left side, low enough for somebody who stands on the ground. Writes "port" and "portOut" into <id>.json.
  python3 port.py <Assets> [ids]         needs numpy; runs again without harm"""
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import gear as G
P = sys.argv[1] + '/Planes/Models/'; WHERE = dict(j10=(1.64, 3.1), f35=(1.36, 3.5), su57=(1.70, 4.6), f22=(1.38, 3.9))          # m over the ground, m ahead of the middle
for id in sys.argv[2:] or WHERE:
    j = json.load(open(P + id + '.json')); l = G.read(P + id + '.kmesh')[0]; t = l['p'][np.concatenate([x.ravel() for m, x in l['s'] if m != 'glass']).reshape(-1, 3)]; y, z = WHERE[id]; y -= j['stand']
    a, b, c = (t[:, k, 1:] for k in range(3)); q = np.array([y, z]); d = lambda u, v, w: (v[:, 0] - u[:, 0]) * (w[1] - u[:, 1]) - (v[:, 1] - u[:, 1]) * (w[0] - u[:, 0]); A, B, C = d(b, c, q), d(c, a, q), d(a, b, q); s = A + B + C; hit = ((A >= 0) & (B >= 0) & (C >= 0) | (A <= 0) & (B <= 0) & (C <= 0)) & (abs(s) > 1e-9)
    x = (A * t[:, 0, 0] + B * t[:, 1, 0] + C * t[:, 2, 0])[hit] / s[hit]; k = np.argmin(x); f = t[hit][k]; n = np.cross(f[1] - f[0], f[2] - f[0]); n /= np.linalg.norm(n); n = n if n[0] < 0 else -n
    low = [round(float(t[(abs(t.mean(1)[:, 2] - z) < .6) & (t.mean(1)[:, 0] < x[k] - .2)][..., 1].min() + j['stand']), 2) if ((abs(t.mean(1)[:, 2] - z) < .6) & (t.mean(1)[:, 0] < x[k] - .2)).any() else None]
    j['port'] = dict(x=round(float(x[k]), 3), y=round(float(y), 3), z=z); j['portOut'] = dict(x=-1.0, y=0.0, z=round(float(np.clip(n[2], -.35, .35)), 3)); json.dump(j, open(P + id + '.json', 'w'), indent=1, ensure_ascii=False); print(id, j['port'], 'normal', n.round(2), 'above it', low)
