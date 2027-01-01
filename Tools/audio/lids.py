# lids.py <folder with the recordings> <Game/Assets/Audio/Sfx> : the bonnet and the boot, opened and shut by hand.
# Recordings (freesound.org/s/<number>, all CC0): 410133 "Car hood opening" and 410134 "Car hood closing" by soundman9826,
# 576995 "Peugeot 206 - Trunk Opening" and 576996 "Peugeot 206 - Trunk Closing" by shoryzow. See Tools/audio/engines/find for fetching them.
# Open: starts with the lock, the lid needs about a second. Shut: the moment it falls into the lock.
import sys, numpy as np, soundfile as sf
from scipy.signal import butter, sosfiltfilt
R = 48000; src, out = sys.argv[1:3]
def read(n): x, r = sf.read(f'{src}/{n}.flac', always_2d=True); assert r == R; return x.mean(1)
def cut(x, a, b, rise=.003, fall=.05): y = x[int(a * R):int(b * R)].copy(); n, m = int(rise * R), int(fall * R); y[:n] *= np.linspace(0, 1, n); y[-m:] *= np.linspace(1, 0, m) ** 2; return y
def high(x, hz): return sosfiltfilt(butter(2, hz, 'high', fs=R, output='sos'), x)
def band(x, a, b): return sosfiltfilt(butter(2, (a, b), 'band', fs=R, output='sos'), x)
def put(z, y, at, k=1.): i = int(at * R); z[i:i + len(y)] += y[:len(z) - i] * k; return z
def soft(x, k): return np.tanh(x * k) / np.tanh(k)                                       # takes the single sharp peak down, the rest comes up
unit = lambda x: x / np.abs(x).max()
hood, slam, boot, lid = high(read(410133), 70), high(read(410134), 55), high(read(576995), 70), high(read(576996), 50)
t = np.arange(int(.35 * R)) / R; thump = np.sin(2 * np.pi * (74 * t - 40 * t * t)) * np.exp(-t / .055) * np.clip(t / .004, 0, 1)      # the weight of the metal, phones play only its upper end

hood_open = np.zeros(int(1.45 * R)); put(hood_open, unit(cut(hood, 1.045, 1.62, .002, .2)), 0., .9); put(hood_open, unit(cut(hood, 7.33, 7.50, .002, .06)), .30, .42); put(hood_open, unit(cut(hood, 7.68, 8.2, .002, .2)), .88, .36)      # the lock, the safety catch under the finger, the rod in its hole
hood_shut = np.zeros(int(.85 * R)); put(hood_shut, soft(unit(cut(slam, 3.535, 4.3, .002, .3)), 2.2), 0., .9); put(hood_shut, thump, .012, .35)
hiss = band(cut(boot, 1.70, 2.95, .35, .55), 1400, 11000); boot_open = np.zeros(int(1.4 * R)); put(boot_open, soft(unit(cut(boot, .055, .42, .004, .15)), 1.6), 0., .9); put(boot_open, unit(hiss), .10, .16)      # the lock, then the gas struts push it up
boot_shut = np.zeros(int(.62 * R)); put(boot_shut, soft(unit(cut(lid, .085, .56, .003, .2)), 1.5), 0., .9); put(boot_shut, thump, .02, .45)
for name, z, pk in (('hood_open', hood_open, .50), ('hood_close', hood_shut, .62), ('boot_open', boot_open, .34), ('boot_close', boot_shut, .54)):
    z = unit(z) * pk; sf.write(f'{out}/{name}.wav', z, R, subtype='PCM_16'); print(name, f'{len(z)/R:.2f} s  peak {np.abs(z).max():.2f}  rms {20*np.log10(np.sqrt((z**2).mean())):.1f} dB')
