#!/usr/bin/env python3
"""The people of the game without Unity: skeleton, clips and skin out of the text files of the project.
   from pose import Body;  b = Body('bolta');  b.clip('GetIn', 0.5);  b.at('head');  X, F, parts = b.skin()
Everything is in the space of the person (Unity axes, metres, feet at 0)."""
import re, functools, os, subprocess, numpy as np
A = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Game/Assets/')
SZ = {0: 4, 1: 2, 2: 1, 3: 1, 4: 2, 5: 2, 6: 1, 7: 1, 8: 2, 9: 2, 10: 4, 11: 4}
TY = {0: '<f4', 1: '<f2', 2: 'u1', 3: 'i1', 4: '<u2', 5: '<i2', 6: 'u1', 7: 'i1', 8: '<u2', 9: '<i2', 10: '<u4', 11: '<i4'}


def nums(s): return [float(x) for x in re.findall(r'[xyzw]: ([-+0-9.eE]+)', s)]


def quat(q):
    x, y, z, w = np.asarray(q, float) / np.linalg.norm(q)
    return np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)], [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)], [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])


def between(a, b):
    """The shortest turn from one direction to the other."""
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b); w = np.cross(a, b); return quat([*w, 1 + a @ b]) if a @ b > -.9999 else -np.eye(3)


def trs(p, q, s):
    m = np.eye(4); m[:3, :3] = quat(q) * np.asarray(s); m[:3, 3] = p; return m


@functools.lru_cache(None)
def mesh(path):
    t = open(path).read(); n = int(re.search(r'm_VertexCount: (\d+)', t).group(1)); b = bytes.fromhex(re.search(r'_typelessdata: ([0-9a-f]+)', t).group(1))
    ch = [tuple(map(int, m)) for m in re.findall(r'- stream: (\d+)\n\s+offset: (\d+)\n\s+format: (\d+)\n\s+dimension: (\d+)', t)]
    stride = {}; base = {}; at = 0
    for s, o, f, d in ch:
        if d & 15: stride[s] = max(stride.get(s, 0), o + SZ[f] * (d & 15))
    for s in sorted(stride): stride[s] = (stride[s] + 3) // 4 * 4; base[s] = at; at = (at + stride[s] * n + 15) // 16 * 16

    def get(i):
        s, o, f, d = ch[i]; d &= 15
        if not d: return None
        a = np.frombuffer(b, np.uint8)[base[s]:base[s] + stride[s] * n].reshape(n, stride[s])[:, o:o + SZ[f] * d].copy().view(TY[f]).reshape(n, d)
        return a / {2: 255., 3: 127., 4: 65535., 5: 32767.}[f] if f in (2, 3, 4, 5) else a
    ib = bytes.fromhex(re.search(r'm_IndexBuffer: ([0-9a-f]+)', t).group(1)); fm = int(re.search(r'm_IndexFormat: (\d)', t).group(1))
    F = np.frombuffer(ib, '<u2' if fm == 0 else '<u4').reshape(-1, 3).astype(int)
    sub = [(int(a) // (2 if fm == 0 else 4) // 3, int(c) // 3) for a, c in re.findall(r'firstByte: (\d+)\n\s+indexCount: (\d+)', t)]
    bp = re.findall(r'- e00: (.*)\n' + ''.join(rf'\s+e{i}{j}: (.*)\n' for i in range(4) for j in range(4) if (i, j) != (0, 0)), t)
    return dict(V=get(0), N=get(1), C=get(3), T=get(4), F=F, W=get(12), J=get(13), B=np.array(bp, float).reshape(-1, 4, 4), sub=sub)


@functools.lru_cache(None)
def clip(name):
    rot, pos, into, keys, on, time = {}, {}, None, [], False, 0.
    for l in open(A + f'People/Animations/{name}.anim'):
        if l.startswith('  m_RotationCurves:'): into = rot; on = True
        elif l.startswith('  m_PositionCurves:'): into = pos; on = True
        elif l.startswith('  m_'): on = l.startswith('  m_Pos') or l.startswith('  m_Rot')
        if not on: continue
        s = l.strip()
        if s.startswith('time: '): time = float(s[6:])
        elif s.startswith('value: '): keys.append((time, nums(s)))
        elif s.startswith('path: '): into[s[6:]] = (np.array([k[0] for k in keys]), np.array([k[1] for k in keys])); keys = []
    return rot, pos, max(k[0][-1] for k in rot.values())


class Body:
    def __init__(self, who):
        t = open(A + f'People/Prefabs/{who}.prefab').read(); self.who = who; docs = re.split(r'(?m)^--- ', t)[1:]
        one = lambda d, p: re.search(p, d).group(1)
        name = {one(d, r'&(-?\d+)'): one(d, r'm_Name: (.*)') for d in docs if d.startswith('!u!1 ')}
        self.tr = {}
        for d in docs:
            if d.startswith('!u!4 '):
                self.tr[one(d, r'&(-?\d+)')] = dict(name=name[one(d, r'm_GameObject: \{fileID: (-?\d+)')], up=one(d, r'm_Father: \{fileID: (-?\d+)'), p=nums(one(d, r'm_LocalPosition: (.*)')), q=nums(one(d, r'm_LocalRotation: (.*)')), s=nums(one(d, r'm_LocalScale: (.*)')))
        self.rest = {k: (v['p'], v['q']) for k, v in self.tr.items()}
        person = next(d for d in docs if '::Person\n' in d or ('headHidden:' in d and 'seatHip:' in d))
        num = lambda n: float(one(person, rf'\n  {n}: ([-+0-9.eE]+)')); self.scale = num('scale'); self.seatHip = num('seatHip'); self.height = num('height')
        ref = lambda n: one(person, n + r': \{fileID: (-?\d+)'); self.head = ref('head'); self.eye = np.array(nums(one(person, r'\n  eye: (\{.*)')))
        self.armL, self.armR = ([x for x in re.findall(r'fileID: (-?\d+)', one(person, n + r':\s*\n((?:  - .*\n)+)'))] for n in ('armL', 'armR'))
        for d in docs:
            if not d.startswith('!u!137'): continue
            g = one(d, r'm_Mesh: .*guid: (\w+)'); f = subprocess.run(['grep', '-rl', g, A + 'People/Meshes', '--include=*.meta'], capture_output=True, text=True).stdout.strip()
            if '_lod0' in f: self.file = f[:-5]; self.bones = re.findall(r'- \{fileID: (-?\d+)\}', one(d, r'm_Bones:\n((?:  - .*\n)+)')); break
        self.path = {}
        for k in self.tr:
            p, n = [], k
            while n in self.tr: p.append(self.tr[n]['name']); n = self.tr[n]['up']
            self.path['/'.join(reversed(p))] = k
        self.root = next(k for k, v in self.tr.items() if v['up'] not in self.tr); self.animated = None
        for c in self.tr:                                   # the clip's paths start below the object with the animator
            if self.tr[c]['up'] == self.root or c == self.root:
                pre = [p for p, k in self.path.items() if k == c][0] + '/'
                if any(pre + q in self.path for q in list(clip('Idle')[0])[:3]): self.animated = pre

    def clip(self, name, t, wrap=False):
        for k, (p, q) in self.rest.items(): self.tr[k]['p'], self.tr[k]['q'] = p, q
        rot, pos, end = clip(name); t = t % end if wrap else min(t, end)
        for path, (T, K) in rot.items():
            k = self.path.get(self.animated + path)
            if k: i = min(max(np.searchsorted(T, t) - 1, 0), len(T) - 2); u = np.clip((t - T[i]) / (T[i+1] - T[i]), 0, 1); b = K[i+1] * (1 if K[i] @ K[i+1] >= 0 else -1); self.tr[k]['q'] = K[i] * (1-u) + b * u
        for path, (T, K) in pos.items():
            k = self.path.get(self.animated + path)
            if k: self.tr[k]['p'] = [np.interp(t, T, K[:, j]) for j in range(3)]
        return end

    def matrix(self, k):
        m = np.eye(4)
        while k in self.tr: v = self.tr[k]; m = trs(v['p'], v['q'], v['s']) @ m if k != self.root else m; k = v['up']
        return m

    def turn(self, k, R):
        """Turns a bone and everything on it about its joint, R in the space of the person."""
        up = self.matrix(self.tr[k]['up'])[:3, :3]; up = up / np.linalg.norm(up[:, 0]); q = up.T @ R @ up @ quat(self.tr[k]['q']); w = np.sqrt(max(0., 1 + np.trace(q))) / 2
        if w > 1e-3: self.tr[k]['q'] = [(q[2, 1] - q[1, 2]) / (4*w), (q[0, 2] - q[2, 0]) / (4*w), (q[1, 0] - q[0, 1]) / (4*w), w]; return
        i = int(np.argmax(np.diag(q))); j, l = (i+1) % 3, (i+2) % 3; s = 2 * np.sqrt(1 + q[i, i] - q[j, j] - q[l, l]); v = [0.]*4; v[i] = s / 4; v[j] = (q[j, i] + q[i, j]) / s; v[l] = (q[l, i] + q[i, l]) / s; v[3] = (q[l, j] - q[j, l]) / s; self.tr[k]['q'] = v

    def reach(self, side, target, weight=1.):
        """The hand on a point, like HandReach.Solve. side -1 = left."""
        a = self.armL if side < 0 else self.armR; s, e, h = (self.matrix(k)[:3, 3] for k in a); L = np.linalg.norm; n = lambda v: v / L(v)
        upper, lower = L(e - s), L(h - e); target = np.asarray(target, float); target = target - n(target - s) * .075 * self.scale; target = h + (target - h) * weight; to = target - s
        d = np.clip(L(to), abs(upper - lower) + .01, (upper + lower) * .998); f = n(to); pole = e - (s + h) / 2 + [side * .04, -.12, 0]; pole = n(pole - f * (pole @ f)); c = np.clip((upper**2 + d*d - lower**2) / (2 * upper * d), -1, 1)
        elbow = s + f * upper * c + pole * upper * np.sqrt(1 - c*c); self.turn(a[0], between(e - s, elbow - s)); self.turn(a[1], between(self.matrix(a[2])[:3, 3] - self.matrix(a[1])[:3, 3], s + f * d - self.matrix(a[1])[:3, 3]))

    def eyes(self): m = self.matrix(self.head); return m[:3, 3] + m[:3, :3] @ np.array([0, .075, .085]) * (self.scale / np.linalg.norm(m[:3, 0]))

    def skin(self):
        """Points, triangles, and the triangle range of each part (body, head)."""
        k = mesh(self.file); S = np.array([self.matrix(b) @ k['B'][j] for j, b in enumerate(self.bones)]); w = k['W'] / k['W'].sum(1, keepdims=True)
        P = np.c_[k['V'], np.ones(len(k['V']))]; J = k['J'].astype(int)
        return np.einsum('vk,vkij,vj->vi', w, S[J], P)[:, :3], np.einsum('vk,vkij,vj->vi', w, S[J][:, :, :3, :3], k['N'][:, :3]), k
