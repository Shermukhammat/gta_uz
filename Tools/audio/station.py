# station.py <folder with the recordings> <Game/Assets/Audio/Sfx> : pump, charging plug and workshop, cut out of free recordings.
# Recordings (freesound.org/s/<number>, all CC0): 466886 filling up (kentspublicdomain), 347542 plugging in an electric car
# (evsecrets), 397932 impact wrench (jacekksiazek), 591524 ratchet (Rudmer_Rotteveel). See Tools/audio/engines/find for fetching them.
import sys, numpy as np, soundfile as sf
from scipy.signal import butter, sosfiltfilt
R = 48000; src, out = sys.argv[1:3]

def cut(i, a, b, fade_in=.004, fade_out=.05, low=90):
    x, r = sf.read(f'{src}/{i}.flac'); assert r == R; x = x if x.ndim == 1 else x.mean(1)
    x = sosfiltfilt(butter(4, low, 'high', fs=R, output='sos'), x)[int(a * R):int(b * R)].copy()
    n = int(fade_in * R); x[:n] *= np.linspace(0, 1, n) ** 2; n = int(fade_out * R); x[-n:] *= np.linspace(1, 0, n) ** 2
    return x

def calm(x, floor, ratio=2.2):
    """Turns the background between the noises down: below the floor (dB) the sound sinks faster."""
    n = 480; m = len(x) // n + 1; e = np.array([np.sqrt((x[k * n:(k + 1) * n] ** 2).mean()) if k * n < len(x) else 0 for k in range(m)]) + 1e-7
    d = np.minimum(0, 20 * np.log10(e) - floor) * (ratio - 1); d = np.maximum(d, -40)
    for k in range(1, m): d[k] = max(d[k], d[k - 1] - 2.5)
    for k in range(m - 2, -1, -1): d[k] = max(d[k], d[k + 1] - 8)
    return x * 10 ** (np.interp(np.arange(len(x)), np.arange(m) * n + n / 2, d) / 20)

def put(name, x, peak=None, rms=None):
    x = x * (peak / np.abs(x).max() if peak else rms / np.sqrt((x ** 2).mean())); x = np.tanh(x * .9) / .9 if np.abs(x).max() > .95 else x
    sf.write(f'{out}/{name}.wav', x, R, subtype='PCM_16'); print(name, f'{len(x)/R:.2f} s  peak {np.abs(x).max():.2f}  rms {20*np.log10(np.sqrt((x**2).mean())):.1f} dB')

def mix(*parts):
    n = max(int(t * R) + len(x) for t, x in parts); y = np.zeros(n)
    for t, x in parts: y[int(t * R):int(t * R) + len(x)] += x
    return y

# The running pump, a loop: the end flows into the beginning.
a, b, over = 8.2, 16.4, .7
x = cut(466886, a, b, 0, .0001); n = int(over * R); w = np.sin(np.linspace(0, np.pi / 2, n)); y = x[:-n].copy(); y[:n] = y[:n] * w + x[-n:] * w[::-1]
put('pump', y, rms=.06)
put('pump_click', calm(cut(466886, 6.02, 6.62, .01, .12), -38), .5)                       # he pulls the lever
put('pump_end', calm(cut(466886, 17.78, 20.05, .01, .15), -40), .5)                       # it shuts off, the nozzle goes back
put('plug', calm(cut(347542, 12.72, 14.55, .01, .3, 120), -46), .6)                       # the plug goes in and locks
put('unplug', calm(cut(347542, 7.12, 7.75, .01, .3, 120), -46), .6)
ratchet = calm(cut(591524, .72, 1.12), -40)
put('wrench', mix((0, calm(cut(397932, 3.28, 4.3, .01, .25, 140), -30)), (1.0, calm(cut(397932, 5.6, 6.75, .01, .3, 140), -30)), (2.12, ratchet * .8), (2.5, calm(cut(591524, 1.52, 1.9), -40) * .8)), .6)
