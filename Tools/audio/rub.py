"""Rubbing, hitting and sliding sounds without a note in them. The older ones had steady tones (scrape 1180 and 1730 Hz,
hit_metal ringing like a bell, skid 760 Hz) and sounded like bad music. Everything here is noise and hundreds of tiny,
strongly damped knocks at random pitches, so no tone stays. Writes 44.1 kHz WAV files to the folder given as argument."""
import sys, os, numpy as np, soundfile as sf
from scipy import signal
from scipy.ndimage import gaussian_filter1d
SR = 44100; OUT = sys.argv[1] if len(sys.argv) > 1 else 'out/sfx'; os.makedirs(OUT, exist_ok=True)
R = np.random.default_rng(77)
def T(s): return int(s * SR)
def band(x, lo, hi, o=1): return signal.sosfilt(signal.butter(o, [lo, hi], 'band', fs=SR, output='sos'), x)
def noise(s): return R.standard_normal(T(s))
def unit(x): return x / np.sqrt(np.mean(x ** 2))
def seamless(x, s=0.4):
    k = T(s); w = np.sin(np.linspace(0, np.pi / 2, k)); y = x[:-k].copy(); y[:k] = x[:k] * w + x[-k:] * w[::-1]; return y
def wander(n, hz):
    z = gaussian_filter1d(R.standard_normal(n // 64 + 8), SR / 64 / hz / 2); return np.interp(np.arange(n) / 64, np.arange(len(z)), z / z.std())
def knocks(s, rate, lo, hi, short, long, tilt=.5):
    """Many damped knocks. Low ones are louder and last longer, like sheet metal that is held tight."""
    n = T(s); y = np.zeros(n + T(.2))
    for _ in range(int(rate * s)):
        f = np.exp(R.uniform(np.log(lo), np.log(hi))); d = R.uniform(short, long) * (lo / f) ** .3; m = int(d * SR * 5); t = np.arange(m) / SR; i = R.integers(0, n)
        y[i:i + m] += min(R.pareto(2.5) + .2, 5) * (lo / f) ** tilt * np.exp(-t / d) * np.sin(2 * np.pi * f * t + R.uniform(0, 6.28))
    return y[:n]
def save(name, x, rms=None, peak=None):
    x = x / np.abs(x).max() * peak if peak else unit(x) * rms
    sf.write(f'{OUT}/{name}.wav', np.tanh(x * 1.1).astype(np.float32) / 1.1, SR, subtype='PCM_16')

def rub(s):
    """Car side along a wall: coarse, uneven, dull metal over stone."""
    n = T(s); grit = unit(knocks(s, 1500, 260, 4200, .0015, .009)); hiss = unit(band(noise(s), 700, 3000)); low = unit(band(noise(s), 70, 260))
    uneven = np.clip(.75 + .35 * wander(n, 14) + .25 * wander(n, 3), .12, 2)
    return signal.sosfilt(signal.butter(1, 5200, 'low', fs=SR, output='sos'), (grit + .42 * hiss) * uneven + .55 * low * np.clip(.8 + .3 * wander(n, 5), .2, 2))
save('scrape', seamless(rub(4.4)), rms=.13)
for i in range(3):
    x = rub(.6); n = len(x); t = np.arange(n) / SR
    save(f'rub_{i + 1}', x * np.minimum(1, t / .03) * np.exp(-np.maximum(0, t - .12) / .13), peak=.6)

def clank(s, lo, hi, d):
    """A lamp post or a bumper that is hit: many partials close together, gone at once."""
    n = T(s); t = np.arange(n) / SR; y = np.zeros(n)
    for f in np.exp(R.uniform(np.log(lo), np.log(hi), 160)): y += R.uniform(.3, 1) * (lo / f) ** .55 * np.exp(-t / (d * R.uniform(.5, 1.2) * (lo / f) ** .45)) * np.sin(2 * np.pi * f * t + R.uniform(0, 6.28))
    thud = np.sin(2 * np.pi * np.cumsum(62 + 80 * np.exp(-t / .015)) / SR) * np.exp(-t / .05)
    click = band(noise(s), 500, 4500) * np.exp(-t / .008)
    return y / np.abs(y).max() * .9 + thud * 1.1 + click * .9
for i in range(3): save(f'hit_metal_{i + 1}', clank(.4, 210 + 40 * i, 3600, .011), peak=.75)

def tyres(s, mid, wide, rough):
    """Rubber that slides: a hoarse band of noise that wanders, never a whistle."""
    n = T(s); y = np.zeros(n); x = noise(s); hop = 512; w = np.hanning(hop * 2); c = mid * np.exp(.10 * wander(n + 4096, 3))
    f = np.fft.rfftfreq(hop * 2, 1 / SR); f[0] = 1
    for i in range(0, n - hop * 2, hop):
        g = np.exp(-(np.log(f / c[i]) / wide) ** 2) + .32 * np.exp(-(np.log(f / (c[i] * 2.1)) / wide) ** 2) + .10 / (1 + (f / 1800) ** 2)
        y[i:i + hop * 2] += np.fft.irfft(np.fft.rfft(x[i:i + hop * 2] * w) * g)
    return unit(y) * np.clip(1 + .22 * wander(n, 24), .3, 2) + rough * unit(knocks(s, 900, 200, 1600, .002, .006))
save('skid_asphalt', seamless(tyres(4.4, 620, .34, .22)[:T(4.38)]), rms=.13)
save('skid_paving', seamless(tyres(4.4, 520, .42, .5)[:T(4.38)]), rms=.13)

def thump(f0, f1, d, grit):
    n = T(.34); t = np.arange(n) / SR
    return np.sin(2 * np.pi * np.cumsum(f1 + (f0 - f1) * np.exp(-t / .018)) / SR) * np.exp(-t / d) * np.minimum(1, t / .002) + grit * band(noise(.34), 150, 1400) * np.exp(-t / .02)
save('bump_1', thump(120, 56, .055, .55), peak=.75); save('bump_2', thump(105, 52, .065, .45), peak=.75)
# fist and shoe against a body, the air before it
for i in range(3): save(f'punch_{i + 1}', thump(170 - 15 * i, 74, .035, 1.5 + .2 * i), peak=.7)
for i in range(2):
    n = T(.28); t = np.arange(n) / SR; save(f'swing_{i + 1}', band(noise(.28), 350 + 120 * i, 1500 + 300 * i) * np.exp(-((t - .12) / .05) ** 2), peak=.28)
