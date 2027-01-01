#!/usr/bin/env python3
"""A hero who gets into a car, drives it and gets out, as meshes for ../shade/bench.js, and where his eyes are.
   from incar import Scene;  s = Scene('/tmp/meshes', 'nexia2', 'bolta');  p = s.pose('In', 0.4);  ...;  s.save('/tmp/meshes', 'hero')
The numbers are the ones of Scripts/Life/CarEntry.cs, HandReach.cs and DoorMover.cs."""
import sys, os, json, shutil, warnings, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); warnings.filterwarnings('ignore')
from pose import Body, A
vec = lambda d: np.array([d['x'], d['y'], d['z']])


def ease(a, b, x): x = min(1, max(0, (x - a) / (b - a))); return x * x * (3 - 2 * x)
def about(deg): a = np.radians(deg); return np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])


class Scene:
    OutX, InTime, OutTime, OpenTime, ReachTime, PushTime, AwayTime, ShutTime = .78, .95, .90, .55, .2, .3, .55, .36

    def __init__(self, meshes, car, who='bolta'):
        self.car, self.who = car, who; self.b = Body(who); J = json.load(open(f'{meshes}/{car}.json')); self.J = I = J['info']
        q = np.fromfile(f'{meshes}/{car}.bin', np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('t', '<f4', 2), ('c', 'u1', 4)]))['p']; M = {m['name']: q[m['first']:m['first'] + m['count']] for m in J['meshes']}
        self.names = list(M); self.door = np.concatenate([M[n] for n in ('Door_LOD0', 'DoorCard', 'DoorGlass') if n in M]); self.pivot = vec(I['doorPivot']); w = M['SteeringWheel']; h, t = vec(I['wheelHub']), np.radians(I['wheelTilt'])
        self.R = np.array([[1, 0, 0], [0, np.cos(t), -np.sin(t)], [0, np.sin(t), np.cos(t)]]); self.hub = h; self.radius = abs((w - h) @ self.R).max(0)[:2].max() - .012; self.seat = vec(I['driverSeat']); self.camera = vec(I['driverEye'])
        self.side = M['Body_LOD0'][:, 0].min(); self.edge = self.door[:, 2].min(); self.size = self.b.scale; self.seatY = self.seat[1] - self.b.seatHip * self.size
        lo, hi = self.door[:, 1].min(), self.door[:, 1].max(); belt = lo + (hi - lo) * .56; hinge = self.pivot[2]
        self.handle, self.pull, self.rim = (np.array(x) for x in ([self.side - .02, belt, self.edge + .15], [self.side + .14, belt - .16, self.edge + (hinge - self.edge) * .42], [self.side - .02, belt + .1, self.edge + .05]))
        self.parts = {}; self.angle = I.get('doorAngle', 62)

    def swing(self, k):
        """The matrix of the open door for the bench, and as a function."""
        R = about(self.angle * k); t = self.pivot - R @ self.pivot; return np.c_[R, t], lambda p: R @ p + t

    def pose(self, phase, t, save=None):
        """One moment: { eyes, yaw, door, at }. Phases: Reach Open In Settle Sit Push Out Away."""
        b = self.b; seat = np.array([self.seat[0], self.seatY, self.seat[2]]); way = np.array([self.seat[0] - self.OutX * self.size, 0, self.seat[2]]); behind = np.array([self.side - .44, 0, self.edge - .22]); k = 0; hold = []; at, yaw = seat, 0.
        if phase == 'Reach': b.clip('Idle', 0); at, yaw = behind, np.degrees(np.arctan2(*(self.handle - behind)[[0, 2]])); hold = [(-1, 'handle', min(1, t / .18))]
        if phase == 'Open': k = t / self.OpenTime; e = ease(.32, 1, k); y0 = np.degrees(np.arctan2(*(self.handle - behind)[[0, 2]])); b.clip('Walk', t, True); at, yaw = behind + (way - behind) * e, y0 + (55 - y0) * e; hold = [(-1, 'handle', 1 if k < .58 else max(0, 1 - (k - .58) * .55 / .2))]; k = 1 - (1 - k)**2 * (1 - .35 * (1 - k))
        if phase == 'In': u = t / self.InTime; m = ease(.10, .70, u); b.clip('GetIn', t); at, yaw = way + (seat - way) * m, 55 * (1 - ease(.10, .62, u)); d = max(0, t - .86 * self.InTime) / self.ShutTime; k = 1 - (d * d * (3 - 2 * d) * .55 + d * d * .45); hold = [(-1, 'pull', ease(.76, .9, u))]
        if phase == 'Settle': d = min(1, .37 + t / self.ShutTime); b.clip('Sit', t); k = 1 - (d * d * (3 - 2 * d) * .55 + d * d * .45); hold = [(-1, 'pull', 1)]
        if phase == 'Sit': b.clip('Sit', t, True); hold = [(-1, 'wheel', 1), (1, 'wheel', 1)]
        if phase == 'Push': b.clip('Sit', 0); d = min(1, max(0, t - .1) / .42); k = 1 - (1 - d)**2 * (1 - .35 * (1 - d)); hold = [(-1, 'pull', min(1, t / .12))]
        if phase == 'Out': u = t / self.OutTime; m = ease(.24, .90, u); b.clip('GetOut', t); at, yaw = seat + (way - seat) * m, -60 * ease(.08, .72, u); d = min(1, (t + .2) / .42); k = 1 - (1 - d)**2 * (1 - .35 * (1 - d)); hold = [(-1, 'pull', max(0, 1 - max(0, u - .16) * .9 / .2))]
        if phase == 'Away': u = t / self.AwayTime; e = ease(0, .8, u); b.clip('Walk', t, True); at, yaw = way + (behind - way) * e, -60 + 74 * e; k = 1 - ease(.36, 1, u); hold = [(-1, 'rim', ease(.15, .45, u))]
        R = about(yaw); M, go = self.swing(k); back = lambda p: R.T @ (p - at)
        for side, what, w in hold:
            if what == 'wheel': a = np.radians(172 if side < 0 else 8); p = self.hub + self.R @ (np.array([np.cos(a), np.sin(a), 0]) * self.radius)
            else: p = go(getattr(self, what))
            if w > 0: b.reach(side, back(p), ease(0, 1, w))
        if save:
            X, N, m = b.skin(); X, N = X @ R.T + at, N @ R.T
            for n, (first, count) in zip(('Body', 'Head'), m['sub']): f = m['F'][first:first + count].ravel(); self.parts[f'{n}_{save}'] = (X[f], N[f], m['T'][f])
        return dict(eyes=R @ b.eyes() + at, yaw=yaw, door=[*M.ravel(), 0, 0, 0, 1], at=at, open=k)

    def save(self, out, name):
        from PIL import Image
        D = np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('t', '<f4', 2), ('c', 'u1', 4)]); L, blob, n = [], [], 0
        for k, (X, N, T) in self.parts.items(): q = np.zeros(len(X), D); q['p'], q['n'], q['t'], q['c'] = X, N, T, (255, 0, 0, 255); L.append(dict(name=k, first=n, count=len(q))); n += len(q); blob.append(q.tobytes())
        open(f'{out}/{name}.bin', 'wb').write(b''.join(blob)); json.dump(dict(meshes=L, info=self.J), open(f'{out}/{name}.json', 'w'))
        im = Image.open(f'{A}People/Textures/{self.who}.png').convert('RGB'); im.save(f'{out}/{name}_albedo.png'); Image.new('RGBA', (4, 4), (0, 0, 0, 40)).save(f'{out}/{name}_mask.png')
