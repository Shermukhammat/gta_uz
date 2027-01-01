# gear.py <folder with the recording> <Game/Assets/Audio/Sfx> : the wheels of a plane fold in or come out, for a fighter (legs) and an airliner (legs_big).
# Recording (freesound.org/s/425273, CC0): "Landing Gear" by 77Pacer. 0 to 2.5 s the motor, 2.6 to 3.5 s the legs lock. See Tools/audio/engines/find for fetching it.
import sys, numpy as np, soundfile as sf
from scipy.signal import butter, sosfiltfilt, resample_poly
R = 48000; src, out = sys.argv[1:3]
x, r = sf.read(f'{src}/425273.flac'); assert r == R; x = x if x.ndim == 1 else x.mean(1)

def join(a, b, over):
    """b follows a, they flow into each other for `over` seconds. b starts where its waves fit to those of a, so the tone of the motor does not dip."""
    n = int(over * R); tail = a[-n:]; best = max(range(0, int(.02 * R), 4), key=lambda s: np.dot(tail, b[s:s + n])); b = b[best:]; w = np.linspace(0, np.pi / 2, n)
    return np.concatenate([a[:-n], tail * np.cos(w) ** 2 + b[:n] * np.sin(w) ** 2, b[n:]])

def legs(seconds, deep, thud):
    """deep: below 1 = lower and slower. thud: s, when the legs hit their stops."""
    y = sosfiltfilt(butter(4, 110 * deep, 'high', fs=R, output='sos'), x); y = resample_poly(y, 100, int(round(100 * deep)))
    at = lambda s: int(s / deep * R)
    motor, end = y[at(.12):at(2.42)], y[at(2.35):at(3.95)]; z = motor.copy(); need = int((seconds - .9 / deep) * R)
    while len(z) < need: z = join(z, motor[:], .22)
    z = join(z[:need], end, .12)
    n = int(.16 * R); z[:n] *= np.linspace(0, 1, n) ** 1.5; n = int(.35 * R); z[-n:] *= np.linspace(1, 0, n) ** 2
    t = np.arange(int(.5 * R)) / R; hit = np.sin(2 * np.pi * (62 * deep * t + 9 * (1 - np.exp(-t * 30)) / 30)) * np.exp(-t * 13) * np.minimum(1, t / .004)
    for s, k in ((.05, .5), (thud, 1.)): i = int(s * R); z[i:i + len(hit)] += hit[:len(z) - i] * k * np.abs(z).max() * .75
    return z

for name, z in (('legs', legs(3.6, 1., 3.3)), ('legs_big', legs(7.5, .7, 7.0))):
    z = np.tanh(z / np.abs(z).max() * 1.3) * .75; sf.write(f'{out}/{name}.wav', z, R, subtype='PCM_16'); print(name, f'{len(z)/R:.2f} s  peak {np.abs(z).max():.2f}  rms {20*np.log10(np.sqrt((z**2).mean())):.1f} dB')
