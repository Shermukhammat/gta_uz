"""The Su-57 of the source has missing triangles along the back edge of its tail planes: one sees the sky through them. Closes them in all levels of su57.kmesh and su57_move.kmesh.
Comes after surfaces.py; closed edges stay as they are, so it can run again.    python3 Blender/planes/holes.py <Assets>"""
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gear as G
BACK = np.array([[2.466, -7.998], [4.704, -7.624]])                                  # the back edge of the right one, x and z


def close(l, at, side):
    """at: where the zero of this level lies on the plane. Between two places on the back edge the skin has notches: each is filled from its first corner."""
    p = (l['p'] + at) * [side, 1, 1]; d = BACK[1] - BACK[0]; d /= np.linalg.norm(d); q = p[:, [0, 2]] - BACK[0]; along = q @ d; off = np.abs(q @ [-d[1], d[0]])
    here = (along > -.7) & (along < 2.4) & (q @ [-d[1], d[0]] < 1.2) & (p[:, 1] < -.1) & (p[:, 1] > -.3); edge = off < .012; _, w = np.unique(np.round(l['p'] / 1e-3).astype(int), axis=0, return_inverse=True); w = w.ravel(); n = 0; s = []
    for m, t in l['s']:
        E, new = {}, []
        for c in t:
            for a, b in ((0, 1), (1, 2), (2, 0)): E[w[c[a]], w[c[b]]] = (c[a], c[b])
        go = {}
        for (a, b), (i, k) in E.items():
            if a != b and (b, a) not in E and here[i] and here[k]: go.setdefault(a, []).append((b, i, k))
        for a in go:
            for first in go[a]:
                if not edge[first[1]]: continue
                way, at_ = [first[1], first[2]], first[0]
                while not edge[way[-1]] and len(way) < 6 and len(go.get(at_, [])) == 1: at_, _, k = go[at_][0]; way.append(k)
                if len(way) > 2 and edge[way[-1]]: new += [(way[0], way[k + 1], way[k]) for k in range(1, len(way) - 1)]
        s.append((m, np.concatenate([t, np.array(new, t.dtype)]) if new else t)); n += len(new)
    l['s'] = s; return n


if __name__ == '__main__':
    M = os.path.abspath(sys.argv[1]) + '/Planes/Models/su57'; moves = json.load(open(M + '.json'))['moves']; zero = np.zeros(3)
    for e in ('', '_move'):
        L = G.read(M + e + '.kmesh'); n = []
        for k, l in enumerate(L):
            m = moves[k - 1] if e and k else None
            if m and m['kind'] != 3: n.append(0); continue
            at = np.array([m['at'][a] for a in 'xyz']) if m else zero; n.append(sum(close(l, at, side) for side in ((m['side'],) if m else (1, -1))))
        print('su57' + e, 'triangles added', n)
        if sum(n): G.write(M + e + '.kmesh', L)
