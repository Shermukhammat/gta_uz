#!/usr/bin/env python3
"""Writes the two films of the crimes: trap.json (a Tesla that brings its thief to the police) and crime.json (owners, witnesses, locked cars, patrols
that read plates, the thieves' garage).  python3 Tools/ci/crime.py   Keys: Scripts/Dev/PlayCapture.cs"""
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))


class Film:
    def __init__(self, name): self.name, self.t, self.keys, self.shots = name, 0.0, [], []
    def do(self, press='', wait=0.1, **held):                    # one key, then some time
        k = dict(t=round(self.t, 3)); k.update(press=press) if press else None; k.update(held); self.keys.append(k); self.t += wait; return self
    def see(self, *after):                                       # pictures so many seconds from now; the time goes on to the last one
        self.shots += [round(self.t + a, 3) for a in after]; self.t += max(after) + 0.1; return self
    def until(self, what): return self.do('until_' + what, 0.07)       # the inputs of the key before are kept by until's own key: see hold
    def hold(self, what, **held): return self.do('until_' + what, 0.07, **held)
    def save(self, **more):
        job = dict(scene='Assets/Scenes/City.unity', out='/out/' + self.name, width=1218, height=540, ui=True, wav=True, seconds=round(self.t + 0.4, 2), step=1 / 30, car='nexia2', keys=self.keys, shots=sorted(self.shots)); job.update(more)
        json.dump(job, open(f'{HERE}/{self.name}.json', 'w'), indent=None); print(self.name, f'{job["seconds"]} s', len(self.shots), 'pictures')


SEAT = 'side_-3.9_1.55_1.5_-0.6_0.85_0.1'                       # from outside onto the driver's door
GLASS = 'side_-2.3_1.25_0.9_-0.3_0.95_0.0'                      # close to his window
STATION = 'eyecity_180_1.7_347.5_194.5_0.2_356.5'                # the kerb at the police station

# ------------------------------------------------------------------------ the Tesla
f = Film('trap'); f.t = 0.4
f.do('start', 0.4).do('hour_15', 0.2).do(to=[640, 347.6, -90]).do('taken_tesla', 0.2).do('near', 0.6)
f.do('go45', throttle=1).see(0.9).hold('drives', throttle=1).do().see(0.5, 1.6)                                  # it takes over
f.do(SEAT).do(tap=True).see(0.25, 0.5).do('unwatch')                                                             # his foot against the door, from outside
f.do('driver', 0.6).do(tap=True).see(0.2, 0.4).do('near', 1.2).see(0.1)                                          # and from his own eyes; a dozen quick kicks would open it
f.do('press_TEZROQ', 1.2).see(0.3).until('police').do('bind_police').do('side_4.6_1.9_6.2_0.3_0.9_0').see(0.3).do('side_-5.2_2.2_-5.5_0_0.9_0.5').see(0.3)     # the two who wait
f.do('bind_car').do('unwatch', 0.3).see(0.2).until('there').do(STATION).see(0.3).do('unwatch').see(0.4, 1.1).do('enterExit').until('foot').do(moveY=1, run=True).see(0.8, 1.8).do('stars0', 1.5)
f.do('foot_149.8_359.2_180', 0.3).do('taken_tesla', 0.4).do('near', 0.4).do('go45', throttle=1).hold('drives', throttle=1).do(wait=1.2)
f.do('near', tap=True).hold('down', tap=True).do(wait=0).see(0.05, 0.2, 0.4, 0.65, 1.0, 1.6, 2.6).until('foot').see(0.6)                                            # he rolls out, it drives on
f.do('stars0', 0.3).save()

# ------------------------------------------------------------------------ owners, witnesses, locked cars, plates, thieves
f = Film('crime'); f.t = 0.4
f.do('start', 0.4).do('hour_15', 0.2).do('foot_255.3_-64.4_-90', 2.5)
f.do('steal_Chases', 0.5).see(0.1).do('enterExit').see(0.9, 1.5, 2.1, 2.7, 3.3).until('driving').do('bind_other').do('side_2.4_1.8_7.5_-0.8_0.9_-5', throttle=0.45).see(0.9, 1.6, 2.4)      # he runs after his car
f.do('bind_car').do('unwatch', 0.1, throttle=0.3).see(0.8).do().until('phones').see(0.3).do('eyecaller', 0.3).see(0.1, 1.2).do('unwatch').until('stars').see(0.4).do('stars0', 1.0)
f.do('steal_Fights', 0.5).do('enterExit').until('driving').do('bind_other').do(SEAT).see(0.5, 0.9, 1.3, 1.7, 2.3, 3.0).do('bind_car').do('unwatch', 0.3).see(0.3).do('stars0', 0.5)       # the owner pulls him out
f.do('locked_nexia2', 1.2).see(0.1).do('enterExit').see(0.5, 0.75, 1.0, 1.5)                                     # a blow at the window, the siren
for car in ('nexia2', 'malibu2'):
    if car == 'malibu2': f.do('locked_malibu2', 1.2).see(0.1).do('enterExit').see(1.2)                            # the horn
    f.until('driving').do('bind_other').do(SEAT, 0.5).see(0.2).do(GLASS).see(0.3).do('bind_car').do('unwatch', 0.2).see(0.2).until('engine').see(0.5).do('stars0', 0.3)                     # the wires
f.do('road', 0.3).do('near', 0.3).do('hot', 0.6).see(0.2).do('patrol').until('police').do('bind_police', 0.5).do('side_-3.4_1.7_4.6_-0.2_1.0_0').see(0.2).do('side_0.5_2.6_-6.5_0_1.3_0').see(0.3)     # a patrol, calm
f.do('bind_car').do('unwatch').do('meetpolice', 0.4).until('read').see(0.1).until('stars').see(0.5, 2.0).do('stars0', 0.3)
f.do('rich').do('bay_Thieves', 1.0).see(0.1).do('door', 1.4).see(0.1).do('press_YANGI RAQAM').see(1.2, 3.1).do('side_1.2_1.3_-5.6_0_0.7_0').see(0.3).do('unwatch', 0.3)                       # a new number and colour
f.do('taken_cobalt', 0.6).do('door', 1.4).see(0.1).do('press_SOTISH').see(3.1)
WEST, EAST = 'eyecity_-664.5_1.6_119.5_-651_0.6_130', 'eyecity_590.5_1.2_-152.5_582.5_0.2_-168'
f.do('hour_13', 0.5).do(WEST, 0.4).see(0.2).do(EAST, 0.4).see(0.2).do('hour_19.3', 0.6).see(0.2).do('hour_21.5', 0.6).see(0.2).do(WEST, 0.4).see(0.2).save()
