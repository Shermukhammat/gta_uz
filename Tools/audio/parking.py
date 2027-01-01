# parking.py <folder with the recordings> <Game/Assets/Audio/Sfx> : the parking brake. lever_up / lever_down = the hand lever of an older car,
# epb_on / epb_off = the small motor behind the key with the P.
# Recordings (freesound.org/s/<number>, all CC0): 576987 "Peugeot 206 - Hand Brake" by shoryzow, 467436 "handbrake dacia" by ruidostudios,
# 558846 "car window rolling up" by DigPro120. See Tools/audio/engines/find for fetching them.
import sys, numpy as np, soundfile as sf
from scipy.signal import butter, sosfiltfilt
R = 48000; src, out = sys.argv[1:3]
def read(n): x, r = sf.read(f'{src}/{n}.flac', always_2d=True); assert r == R; return x.mean(1)
def cut(x, a, b, rise=.003, fall=.03): y = x[int(a * R):int(b * R)].copy(); n, m = int(rise * R), int(fall * R); y[:n] *= np.linspace(0, 1, n); y[-m:] *= np.linspace(1, 0, m) ** 2; return y
def high(x, hz): return sosfiltfilt(butter(2, hz, 'high', fs=R, output='sos'), x)
def bend(x, speed): at = np.cumsum(speed); at = at[at < len(x) - 1]; return np.interp(at, np.arange(len(x)), x)          # speed: one number for every sample that comes out
def put(z, y, at, k=1.): i = int(at * R); z[i:i + len(y)] += y[:len(z) - i] * k; return z
unit = lambda x: x / np.abs(x).max()

peugeot, dacia, window = high(read(576987), 90), high(read(467436), 60), high(read(558846), 180)
up = unit(cut(peugeot, .070, .36, .004, .09))                                           # six teeth of the ratchet
down = np.zeros(int(.46 * R)); put(down, unit(cut(peugeot, .925, 1.08, .004, .05)), 0., .85); put(down, unit(cut(dacia, 4.27, 4.53, .004, .08)), .13, .55)      # the button, then the lever lands on its stop

def motor(seconds, speed, loud):                                                         # a stretch of the window motor, faster, with its own tone
    n = int(seconds * R); t = np.linspace(0, 1, n); s = speed(t); x = np.concatenate([window[int(2.25 * R):int(3.95 * R)]] * 2); y = unit(bend(x, s))[:n]
    turn = 2 * np.pi * np.cumsum(365 * s) / R; gear = sum(k * np.sin(m * turn + .7 * np.sin(turn / 7 + m)) for m, k in ((1, 1.), (2, .62), (3, .40), (5, .22))) * (1 + .30 * np.sin(turn / 7))      # the gears of the brake sing, the recording alone is glass in rubber
    return (.62 * y + .15 * gear) * loud(t)
step = lambda t, a, b: np.clip((t - a) / (b - a), 0, 1)
on = motor(.78, lambda t: 1.75 * (.80 + .20 * step(t, 0, .12)) * (1 - .26 * step(t, .62, 1)), lambda t: step(t, 0, .06) * (.75 + .25 * step(t, .6, .95)) * (1 - step(t, .955, 1)))      # the pads grip: it slows down and stops
off = motor(.46, lambda t: 1.62 * (.72 + .28 * step(t, 0, .35)), lambda t: step(t, 0, .05) * (1 - .25 * step(t, .1, .5)) * (1 - step(t, .88, 1)))
tick = unit(cut(peugeot, .945, .985, .001, .03)); key_on = np.zeros(int(.86 * R)); put(key_on, on, .03, .8); put(key_on, tick, 0., .30); put(key_on, tick, .79, .35)
key_off = np.zeros(int(.52 * R)); put(key_off, off, .03, .8); put(key_off, tick, 0., .30)
for name, z, pk in (('lever_up', up, .60), ('lever_down', down, .62), ('epb_on', key_on, .42), ('epb_off', key_off, .42)):
    z = unit(z) * pk; sf.write(f'{out}/{name}.wav', z, R, subtype='PCM_16'); print(name, f'{len(z)/R:.2f} s  peak {np.abs(z).max():.2f}  rms {20*np.log10(np.sqrt((z**2).mean())):.1f} dB')
