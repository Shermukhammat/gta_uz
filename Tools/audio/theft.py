# theft.py <folder with the recordings> <Game/Assets/Audio/Sfx> : alarms, locks and sparks of cars, cut out of free recordings.
# Recordings (freesound.org/s/<number>, all CC0): 570218 car alarm with the horn (ja20208), 568134 alarm siren (Zerono1), 581226 doors locking by remote
# control (realgtro), 533447 beep of a car that opens (THsalo), 572431 electrical bursts (TRP). See Tools/audio/engines/find for fetching them.
import sys, numpy as np, soundfile as sf
from scipy.signal import butter, sosfiltfilt, resample_poly
R = 48000; src, out = sys.argv[1:3]

def load(i, low=90):
    x, r = sf.read(f'{src}/{i}.flac'); x = x if x.ndim == 1 else x.mean(1)
    if r != R: x = resample_poly(x, R, r)
    return sosfiltfilt(butter(4, low, 'high', fs=R, output='sos'), x)
def part(x, a, b, fade_in=.003, fade_out=.05):
    x = x[int(a * R):int(b * R)].copy(); n = int(fade_in * R); x[:n] *= np.linspace(0, 1, n) ** 2; n = int(fade_out * R); x[-n:] *= np.linspace(1, 0, n) ** 2
    return x
def put(name, x, peak):
    x = x * (peak / np.abs(x).max()); sf.write(f'{out}/{name}.wav', x, R, subtype='PCM_16'); print(name, f'{len(x)/R:.3f} s  peak {np.abs(x).max():.2f}  rms {20*np.log10(np.sqrt((x**2).mean())):.1f} dB')
def mix(*parts):
    n = max(int(t * R) + len(x) for t, x in parts); y = np.zeros(n)
    for t, x in parts: y[int(t * R):int(t * R) + len(x)] += x
    return y
def loud(x, n=240): return np.sqrt(np.convolve(x ** 2, np.ones(n) / n, 'same')) + 1e-6
def onset(x, a, b, db=-26):
    """The first moment after a at which the sound comes up."""
    e = loud(x[int(a * R):int(b * R)]); k = np.argmax(e > e.max() * 10 ** (db / 20)); return a + k / R

# The horn goes on and off: a loop of two beeps.
h = load(570218, 200); t0, t2 = onset(h, 4.0, 4.5) - .004, onset(h, 5.95, 6.45) - .004; print('horn beeps every', round((t2 - t0) / 2, 4), 's')
put('alarm_horn', part(h, t0, t2, .002, .01), .80)

# The siren: twelve of its howls, the end flows into the beginning.
s = load(568134, 260); e = loud(s[int(5 * R):int(25 * R)], 480)[::48]; e -= e.mean(); ac = np.correlate(e, e, 'full')[len(e) - 1:]; lag = 200 + np.argmax(ac[200:420]); k = 12
far = int(lag * k); far = far - 30 + np.argmax(ac[far - 30:far + 30]); n = int(.03 * R); a = int(6.0 * R); m = far * 48; print('siren howls every', lag / 1000, 's, loop', m / R)
y = s[a:a + m].copy(); w = np.linspace(0, 1, n); y[-n:] = y[-n:] * (1 - w) + s[a - n:a] * w
put('alarm_siren', y, .72)

# Locks: the motors in the doors, and a beep for cars with an alarm (one = locked, two = open).
d = load(581226, 110); b = load(533447, 500)
beep = part(b, .118, .30, .002, .09); beep2 = part(b, .768, .95, .002, .09)
beep, beep2 = (sosfiltfilt(butter(4, (900, 6000), 'band', fs=R, output='sos'), z) for z in (beep, beep2)); beep /= np.abs(beep).max(); beep2 /= np.abs(beep2).max()
lock = part(d, .28, .62, .004, .1); unlock = part(d, 3.56, 4.15, .004, .14); lock /= np.abs(lock).max(); unlock /= np.abs(unlock).max()
put('car_lock', lock, .5); put('car_unlock', unlock, .5)
put('car_beep', mix((0, beep * .8), (.02, lock * .5)), .5); put('car_beeps', mix((0, beep * .8), (.02, unlock * .5), (.24, beep2 * .8)), .5)

# Two wires that touch each other.
z = load(572431, 900)
for i, (p, q) in enumerate(((.55, .80), (2.19, 2.5), (6.42, 6.78), (9.66, 9.98), (17.98, 18.32))):
    c = part(z, p, q, .002, .05); c = np.tanh(c / np.abs(c).max() * 2.2); put(f'spark_{i + 1}', c, .6)
