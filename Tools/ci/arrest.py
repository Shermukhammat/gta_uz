#!/usr/bin/env python3
"""The film of arrests and of drivers who are pulled out (Tools/ci/arrest.json): python3 Tools/ci/arrest.py"""
import json, os
K, S = [], []
def k(t, press='', **o): K.append(dict(t=round(t, 2), **({'press': press} if press else {}), **o))
def s(*t): S.extend([round(x, 2) for x in t])
k(.4, 'start'); k(.8, 'hour_15'); k(1, 'foot_255.3_-64.4_-90'); k(3, 'officer'); k(3.1, 'bind_him'); s(3.6)
# the grip, the fall, the handcuffs, to the car and in
k(3.7, 'until_held'); s(3.9); k(4.0, 'side_-2.9_1.5_0.6_0_0.8_0.2'); s(4.5, 5.1, 5.6, 6.0, 6.4, 7.0, 8.0); k(8.05, 'until_cuffed'); k(8.2, 'unwatch'); s(8.6, 9.6, 10.6, 11.6, 13)
k(13.1, 'bind_other'); k(13.2, 'side_-4.2_1.7_-2.6_-0.7_0.8_-0.6'); k(13.3, 'until_inside'); s(13.6, 14.4); k(14.5, 'side_-2.1_1.2_-1.9_-0.3_0.8_-0.9'); s(14.8); k(14.9, 'unwatch'); s(16, 17.5, 19, 20.5, 22)
k(22.6, 'hour_15'); k(22.8, 'stars0')
# he pulls himself free, and takes the gun of the officer who lies there
k(23, 'foot_255.3_-64.4_-90'); k(24.5, 'officer'); k(24.6, 'until_held'); k(24.7, 'resist_6'); s(25.2, 26, 27, 28, 28.6, 29.4); k(30, 'stars0')
# he pulls somebody out who holds on; then the other way round
k(31, 'steal_Fights'); k(31.5, 'enterExit'); k(31.6, 'until_pulls'); k(31.7, 'resist_7'); s(32, 32.6); k(32.7, 'bind_other'); k(32.8, 'side_-3.9_1.6_1.6_-0.7_0.85_0.1'); s(33.2, 33.8, 34.4, 35.0, 35.6, 36.2, 37, 38); k(38.1, 'bind_car'); k(38.2, 'unwatch'); k(38.4, 'stars0')
k(39, 'foot_255.3_-64.4_-90'); k(40.5, 'steal_Fights'); k(41, 'enterExit'); k(41.1, 'until_pulls'); s(42, 43.5, 45, 46, 47, 48.5)
# out of his own car
k(49, 'stars0'); k(49.2, 'in_nexia2'); k(49.6, 'road'); k(51, 'officerdoor'); k(51.1, 'until_held'); s(51.6, 52.6); k(52.7, 'eyecar_-3.9_1.7_-2.2_-0.9_0.7_0.2'); s(53.2, 53.8, 54.4, 55, 55.8, 57)
json.dump(dict(scene='Assets/Scenes/City.unity', out='/out/arrest', width=1218, height=540, ui=True, wav=True, seconds=57.5, step=1 / 30, car='nexia2', keys=K, shots=S), open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'arrest.json'), 'w'), indent=1)
