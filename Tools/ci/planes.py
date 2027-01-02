#!/usr/bin/env python3
"""Writes the three films with planes: planes.json (all six of them fly: wheels, seat, landing button), climb.json (the hero gets into the four fighters and out again)
and hover.json (the F-35 straight up at the base and straight down onto a crossing in the town)."""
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

# ---------------------------------------------------------------- the F-35 stands on its jets
k(.4, 'start'); k(.7, 'hour_15'); jet(.8, 'f35'); s(2.4)
k(3.0, 'press_VERTIKAL'); k(3.05, 'side_-8.5_2.2_-1_0_-0.1_-0.6'); s(4.3, 5.8)          # doors open, the nozzle turns down
k(6.0, 'side_-9_-1.1_-9.5_0_-0.6_-1.5', throttle=1); s(6.7, 7.5, 8.3); k(8.4, 'unwatch', throttle=1); s(10.2)
k(10.5, moveY=1); s(12.5); k(12.6, moveX=1); s(14.0); k(14.1); s(15.6); k(15.7, 'press_VERTIKAL'); k(15.8, 'side_-12_3_4_0_0_0'); s(17.6); k(17.7, 'unwatch'); s(20.0)          # ahead, a turn, still in the air, back on its wings
k(21.0, 'fly_239_46_133_0_70'); s(21.8); k(24.0, 'press_QO‘NISH'); s(25.5, 27.5)          # over the town: too slow for its wings, so it stands by itself; then the button that lands it
k(27.6, 'eyecity_269_1.9_181_239_5_153'); s(28.4, 29.4, 30.4, 31.6); k(31.7, 'unwatch'); s(33.0, 34.5)
k(35.0, 'enterExit'); s(37.0, 39.5)
save('hover', 41)

# ---------------------------------------------------------------- the fuel truck in his hangar, hard turns, the seat that flies out, a landing on the belly
k(.4, 'start'); k(.7, 'hour_15'); k(.9, 'rich'); k(1.2, 'carhall_0_-22_0'); k(3.2, 'door'); k(4.8, 'buyhangar'); k(6.0, 'leavehangar'); k(6.2, 'leavehangar'); k(6.6, 'hall_-11.5_3_60'); k(6.8, 'jetfuel_0.4'); s(7.9)
k(8.0, 'door'); k(8.1, 'eyehall_-26_4_38_-14_1_16'); s(9.6, 12, 15, 18, 20.5); k(21, 'eyehall_-14_2.1_8.5_-9.2_1.1_2.3'); s(23.5, 26); k(27, 'unwatch'); s(29); k(36, 'eyehall_-30_4_36_-16_1_18'); s(37, 39, 41.5, 45); k(45.8, 'unwatch')
t = 46; jet(t, 'f22'); k(t + 1.6, 'fly_1420_500_-300_0_750', run=True); k(t + 1.7, 'side_-16_6_-20_0_0_0', moveX=1, run=True); k(t + 2.8, moveX=.2, moveY=1, run=True); s(t + 3.6, t + 4.6); k(t + 5.0, 'unwatch', moveY=1, moveX=.2, run=True); s(t + 6)
k(t + 7, 'fly_1420_500_-300_0_1150', run=True); k(t + 7.1, 'side_-20_3_6_0_0_-2', run=True); s(t + 9, t + 11); k(t + 11.2, 'unwatch', run=True); s(t + 12.4)
t = 60; k(t, 'fly_1420_300_-900_0_600'); k(t + .3, 'side_-14_3_10_0_1_2'); k(t + .9, 'eject'); s(t + 1.0, t + 1.25, t + 1.5); k(t + 1.6, 'unwatch'); s(t + 2.2, t + 3.2, t + 5); k(t + 5.1, moveX=1); s(t + 8); k(t + 8.2); s(t + 12)
t = 76; jet(t, 'su57'); k(t + 1.6, 'press_TRYUK'); k(t + 1.7, 'fly_1420_16_-500_0_330'); k(t + 1.8, 'press_G‘ILDIRAK'); k(t + 1.9, 'side_-15_2_12_0_0_0', brake=1); s(t + 2.6, t + 4, t + 5.5, t + 7.5); k(t + 7.6, 'unwatch', brake=1); s(t + 9.5)
# inside: screens, glass, the stick and the lever with his hands on them
for n, i in enumerate(('f35', 'su57', 'f22', 'j10')):
    t = 87 + 9 * n; jet(t, i); k(t + 1.6, 'fly_1420_320_-300_0_520', run=True)
    if n == 0: k(t + 1.7, 'camera', run=True); k(t + 1.8, 'camera', run=True)          # the seat; the view stays for the next ones
    s(t + 2.6); k(t + 2.7, moveX=1, run=True); s(t + 3.6); k(t + 3.7, moveX=-1, moveY=1, run=True); s(t + 5.2); k(t + 5.3, throttle=0, brake=1); s(t + 7)
k(123.2, 'hour_22'); s(124.5)
# the gun: straight ahead, seen from behind, from the seat's side and where it hits
k(125, 'hour_15'); jet(125.2, 'f22'); s(126.6, 126.75); k(126.8, 'camera'); k(126.9, 'fly_1420_230_-900_0_480'); k(127.0, moveY=-.6); k(128.0, moveY=-.15, fire=True); s(128.5, 129.0); k(129.1, 'side_5_1.6_9_0.8_0.4_3', fire=True); s(129.5); k(129.7, 'unwatch', moveY=1); s(131.5)
save('jets', 132)
