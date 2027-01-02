#!/usr/bin/env python3
"""Writes the two films with planes: planes.json (all six of them fly: wheels, seat, landing button) and climb.json (the hero gets into the four fighters and out again)."""
import json, os
H = os.path.dirname(os.path.abspath(__file__)); K, S = [], []
def k(t, press='', **o): K.append(dict(t=round(t, 2), **({'press': press} if press else {}), **o))
def s(*t): S.extend([round(x, 2) for x in t])
def jet(t, id, wait=.6): k(t, 'jet_' + id); k(t + wait, 'enterExit'); k(t + wait + .25, 'press_TEZROQ')          # in at once


def save(name, seconds):
    J = dict(scene='Assets/Scenes/City.unity', out='/out/' + name, width=1218, height=540, ui=True, wav=True, seconds=seconds, step=1 / 30, car='nexia2')
    o = json.dumps(J, ensure_ascii=False)[:-1] + ',\n "keys": [\n  ' + ',\n  '.join(json.dumps(x, ensure_ascii=False) for x in K) + '],\n "shots": ' + json.dumps(S) + '}\n'
    json.loads(o); open(f'{H}/{name}.json', 'w').write(o); print(name, len(S), 'pictures', seconds, 's'); K.clear(); S.clear()


# ---------------------------------------------------------------- they fly
# F-35 at the base: up, wheels in, the seat, down by the button
k(.4, 'start'); jet(.8, 'f35'); s(1.3, 2.7); k(2.9, 'runway'); k(3.0, run=True); s(6.6)
k(8.4, run=True, moveY=.6); k(9.0, 'side_-9_-1.2_6_0_-0.6_0.5', run=True, moveY=.5); s(9.9, 10.9, 13.4)
k(13.5, 'unwatch', run=True); k(13.6, 'camera', run=True); k(13.7, 'camera', run=True); s(14.6); k(14.7, 'camera')
k(14.8, 'fly_1420_200_-2200_0_400'); k(14.8, 'press_QO‘NISH'); s(17, 26.5); k(37.0, 'side_-14_0.6_9_0_0.2_0'); s(39.3); k(40.0, 'unwatch'); s(41.5); k(45.2, 'enterExit'); s(46.4)
# Boeing 767: towed out, up, wheels in, the cabin, down by the button
t = 47; k(t, 'jet_uzairways'); s(t + .5); k(t + .6, 'enterExit'); s(t + 1.5); s(t + 4.2); k(t + 4.4, throttle=1); k(t + 12, 'side_-46_3_30_0_0_4', throttle=1); s(t + 16)
k(t + 22.4, moveY=.5); s(t + 24.4); k(t + 24.6, 'side_-20_-9_20_0_-2_0', moveY=.4); s(t + 27, t + 30, t + 34); k(t + 34.1, 'unwatch'); k(t + 34.2, 'camera'); k(t + 34.3, 'camera'); s(t + 35.5); k(t + 35.6, 'camera')
t = 83; k(t, 'fly_-2150_230_-1320_90_330'); k(t, 'press_QO‘NISH'); s(t + 3, t + 18); k(t + 22, 'side_-40_2_34_0_-1_4'); s(t + 24.6); k(t + 25.4, 'unwatch'); s(t + 28)
# Boeing 787 and the other three fighters: only how the wheels go in
t = 119; k(t, 'jet_b787'); k(t + .6, 'enterExit'); k(t + 4.2, 'fly_-1200_90_-1320_90_300', throttle=1); k(t + 4.5, 'side_-24_-9_24_0_-2_0', moveY=.4); s(t + 6.5, t + 9, t + 13); k(t + 13.1, 'unwatch')
for n, i in enumerate(('su57', 'f22', 'j10')):
    t = 132.4 + 6.8 * n; jet(t, i, .3); k(t + 1.6, 'fly_1420_120_-300_0_420', moveY=.4, run=True); k(t + 1.7, 'side_-9_-2_7_0_-0.6_0.5', moveY=.4, run=True); s(t + 2.8, t + 3.8, t + 6.5); k(t + 6.6, 'unwatch')
save('planes', 153)

# ---------------------------------------------------------------- he climbs in and out
k(.4, 'start'); k(.7, 'hour_15'); k(.8, 'jet_f22'); s(1.3); k(1.4, 'enterExit'); s(2.0, 3.0, 4.2, 5.2, 6.0, 6.8, 7.6, 8.3, 9.0, 11.2)
k(12.0, 'enterExit'); s(12.9, 14.0, 15.0, 16.2, 17.4, 19.2)
for n, (i, who) in enumerate((('su57', 'bolta'), ('j10', 'aziza'), ('f35', 'aziza'))):
    t = 20 + 10 * n; k(t, who); k(t + .1, 'jet_' + i); k(t + .6, 'enterExit'); s(t + 1.5, t + 2.4, t + 3.2, t + 3.9, t + 4.6, t + 5.6, t + 6.4, t + 7.8)
k(50.0, 'enterExit'); s(51.6, 53.2, 55.0, 57.0); k(57.1, moveY=-1, run=True); s(59.2, 60.6)          # he walks away: the ladder goes in, the roof shuts
save('climb', 61)
