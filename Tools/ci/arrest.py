#!/usr/bin/env python3
"""The film of arrests and of drivers who are pulled out (Tools/ci/arrest.json): python3 Tools/ci/arrest.py"""
import json, os
K, S = [], []
def k(t, press='', **o): K.append(dict(t=round(t, 2), **({'press': press} if press else {}), **o))
def s(*t): S.extend([round(x, 2) for x in t])
k(.4, 'start'); k(.8, 'hour_15'); k(1, 'foot_255.3_-64.4_-90'); k(3, 'officer'); k(3.1, 'bind_him'); s(3.6)
# the grip, the fall, the handcuffs, to the car and in
k(3.7, 'until_held'); s(3.9); k(4.0, 'side_2.7_1.5_1.3_0_0.7_0.2'); s(4.5, 5.1, 5.6, 6.0, 6.4, 7.0, 8.0); k(8.05, 'until_cuffed'); k(8.2, 'unwatch'); s(8.6, 9.6, 10.6, 11.6, 13)
k(13.1, 'bind_other'); k(13.2, 'side_-4.2_1.7_-2.6_-0.7_0.8_-0.6'); k(13.3, 'until_inside'); s(13.6, 14.4); k(14.5, 'side_-2.1_1.2_-1.9_-0.3_0.8_-0.9'); s(14.8); k(14.9, 'unwatch'); s(16, 17.5, 18.3, 19, 20.5, 21.4, 22.4, 23.4, 25)
k(31.6, 'until_foot'); k(31.7, 'hour_15'); k(31.8, 'stars0')
# he pulls himself free, and takes the gun of the officer who lies there
k(32, 'foot_255.3_-64.4_-90'); k(33.5, 'officer'); k(33.6, 'until_held'); k(33.7, 'resist_6'); s(34.2, 35, 36, 37, 37.6, 38.4); k(39, 'stars0')
# he pulls somebody out who holds on; then the other way round
k(40, 'steal_Fights'); k(40.5, 'enterExit'); k(40.6, 'until_pulls'); k(40.7, 'resist_7'); s(41, 41.6); k(41.7, 'bind_other'); k(41.8, 'side_-3.9_1.6_1.6_-0.7_0.85_0.1'); s(42.2, 42.8, 43.4, 44, 44.6, 45.2, 46, 47); k(47.1, 'bind_car'); k(47.2, 'unwatch'); k(47.4, 'stars0')
k(48, 'foot_255.3_-64.4_-90'); k(49.5, 'steal_Fights'); k(50, 'enterExit'); k(50.1, 'until_pulls'); s(51, 52.5, 54, 55, 56, 57.5)
# out of his own car
k(58, 'stars0'); k(58.2, 'in_nexia2'); k(58.6, 'road'); k(60, 'officerdoor'); k(60.1, 'until_held'); s(60.6, 61.6); k(61.7, 'eyecar_-3.9_1.7_-2.2_-0.9_0.7_0.2'); s(62.2, 62.8, 63.4, 64, 64.8, 66)
json.dump(dict(scene='Assets/Scenes/City.unity', out='/out/arrest', width=1218, height=540, ui=True, wav=True, seconds=66.5, step=1 / 30, car='nexia2', keys=K, shots=S), open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'arrest.json'), 'w'), indent=1)
