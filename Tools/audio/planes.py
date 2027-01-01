# planes.py <folder with the recordings> <Game/Assets/Audio> : the engines of the planes as loops that repeat without a click, and two single sounds.
# Recordings from freesound.org (fetching: Tools/audio/engines/find). CC0: 322178 "F16 fighter jet start up" by ikbenraar; 276290, 276291, 276296 "F16 takeoff" by
# Sandermotions; 610077 "Starting F16" by krzyslangos; 534856 "Jet Engine" by m_cel; 413312 "Afterburner" by TiesWijnen; 561304 (A330) and 562206 (777) by Drummered64;
# 479492 "Jet Fighter Canopy Closing" by craigsmith. CC BY 4.0: 582249 "crj 900 airplane jet engine start" by alex36917; 556149 "Boeing 737-800 Takeoff (inside)" by
# Walking.With.Microphones.
import os, sys, numpy as np, soundfile as sf
from scipy.signal import fftconvolve, resample_poly
R, OUT = 48000, 32000; src, out = sys.argv[1:3]; os.makedirs(f'{out}/Planes', exist_ok=True); rng = np.random.default_rng(7)

def part(i, a, b):
    x, r = sf.read(f'{src}/{i}.flac', start=int(a * R), stop=int(b * R), always_2d=True); assert r == R; return x.mean(1)
rms = lambda x: np.sqrt((x ** 2).mean()) + 1e-12
def tone(x, points):
    """Louder and quieter by frequency. points: (Hz, dB), in between on a straight line over the logarithm."""
    f = np.maximum(np.fft.rfftfreq(len(x), 1 / R), 5.); p = np.array(points, float)
    return np.fft.irfft(np.fft.rfft(x) * 10 ** (np.interp(np.log(f), np.log(p[:, 0]), p[:, 1]) / 20), len(x))
def steady(x, window=.35):
    """The slow coming and going of the loudness is taken out, the crackling stays."""
    n = int(window * R); k = np.hanning(n); k /= k.sum(); e = np.sqrt(np.maximum(fftconvolve(np.pad(x ** 2, n, 'reflect'), k, 'same')[n:-n], 0)); return x / (e + .05 * rms(x))
def loop(x, seconds, over=1.2):
    """A piece that runs into its own beginning. Its length is a multiple of 64 samples (the packed form in the game wants that)."""
    n = int(seconds * OUT) // 64 * 64 * 3 // 2; o = int(over * R); assert len(x) >= n + o, (len(x) / R, seconds + over)
    w = np.linspace(0, np.pi / 2, o); y = x[:n].copy(); y[:o] = x[:o] * np.sin(w) + x[n:n + o] * np.cos(w); return y
def weave(parts, seconds, grain=.75, over=.3):
    """Short recordings become a long one: pieces from random places flow into each other, never the same order twice."""
    g, o = int(grain * R), int(over * R); w = np.ones(g); w[:o] = np.sin(np.linspace(0, np.pi / 2, o)); w[-o:] = w[:o][::-1]; n = int(seconds * R)
    y = np.zeros(n + g); last = None; k = 0
    while k < n:
        while True:
            p = rng.integers(len(parts)); s = rng.integers(0, len(parts[p]) - g)
            if last is None or last[0] != p or abs(last[1] - s) > g // 2: break
        last = (p, s); y[k:k + g] += parts[p][s:s + g] * w; k += g - o
    return y[g // 2:n]
def save(name, x, level, where='Planes', wrap=True):
    """level: dB. Loops are turned into the smaller rate as a circle, so that the seam stays clean."""
    x = x - x.mean(); x = x / rms(x) * 10 ** (level / 20); hard = .9; x = np.where(np.abs(x) > .6, np.sign(x) * (.6 + (hard - .6) * np.tanh((np.abs(x) - .6) / (hard - .6))), x)
    p = R // 4; z = np.concatenate([x[-p:], x, x[:p]]) if wrap else x; z = resample_poly(z, 2, 3); q = p * 2 // 3; z = z[q:len(z) - q] if wrap else z
    if wrap: assert len(z) % 64 == 0, len(z)
    sf.write(f'{out}/{where}/{name}.wav', z, OUT, subtype='PCM_16'); print(f'{name:10s} {len(z)/OUT:5.2f} s  rms {20*np.log10(rms(z)):.1f} dB  peak {np.abs(z).max():.2f}')

# A fighter that stands with its engine running: the whistle of the turbine and the hiss of the air
save('jet_idle', loop(steady(tone(part(322178, 20, 33), [(40, -20), (120, -6), (250, 0), (9000, 0), (14000, -4)]), 1.), 9.), -17)
# Its thrust: the deep thunder of an engine on a test stand, with the tearing air of starting F-16s on top
stand = tone(part(534856, .6, 9.6), [(30, -16), (90, -9), (200, -4), (500, 4), (1200, 9), (3000, 12), (9000, 12)])
air = [steady(part(i, a, b)) for i, a, b in ((276290, 6.6, 9.6), (276291, 8.3, 11.9), (276296, 14.6, 17.4), (610077, 11.2, 15.2))]
air = [tone(x, [(40, -24), (150, -8), (400, 0), (2000, 2), (5000, 6), (12000, 6)]) for x in air]; air = [x / rms(x) for x in air]
low = weave([steady(stand)], 13., 2.2, .6); roar = weave(air, 13., 1.1, .45)
n = min(len(low), len(roar)); save('jet_roar', loop(low[:n] / rms(low) * .75 + roar[:n] * .7, 9.5), -16)
# Afterburner: more thunder, harder tearing
deep = tone(part(534856, .6, 9.6), [(30, -8), (90, -2), (200, 0), (600, 5), (1500, 10), (4000, 14), (9000, 14)]); fire = tone(part(413312, .5, 5.1), [(40, -6), (100, -2), (400, 3), (1500, 8), (6000, 12)])
low = weave([steady(deep), steady(fire)], 12., 1.6, .5); tear = weave(air[1:3], 12., .8, .3); n = min(len(low), len(tear)); tear = tone(tear[:n], [(100, -6), (400, 0), (3000, 5), (9000, 8)])
save('jet_burn', loop(low[:n] / rms(low) + np.sign(tear) * (np.abs(tear) / rms(tear)) ** 1.15 * .62, 8.3), -14)
x = tone(part(413312, .05, 2.9), [(40, 0), (100, 3), (600, 4), (3000, 8)]); w = np.ones(len(x)); w[:600] = np.linspace(0, 1, 600); w[-int(2.2 * R):] = np.linspace(1, 0, int(2.2 * R)) ** 1.6; save('burner', x * w, -17, 'Sfx', False)
# An airliner: the fan's hum close by, the roar of its engines at the start, and what one hears inside
save('liner_fan', loop(steady(tone(part(582249, 65, 78), [(40, -14), (150, -3), (400, 0), (3000, -2), (12000, -6)]), 1.), 9.), -18)
a, b = steady(part(561304, 5.5, 17), 1.), steady(part(562206, 11, 22.5), 1.); n = min(len(a), len(b)); a, b = a[:n] / rms(a), b[:n] / rms(b)
save('liner_roar', loop(tone(a + .55 * b, [(30, -10), (90, -4), (200, 0), (700, 2), (3000, 5), (8000, 8)]), 9.6), -16)
save('liner_in', loop(steady(tone(part(556149, 15, 28), [(30, -14), (90, -10), (200, -4), (400, 9), (1000, 20), (3000, 24), (9000, 24)]), 1.), 9.), -18)
# The glass roof of a fighter closes: the motor, then the lock
a, b = part(479492, 14.6, 16.66), part(479492, 30.86, 31.4); o = int(.05 * R); w = np.linspace(0, 1, o); a[:int(.12 * R)] *= np.linspace(0, 1, int(.12 * R)); x = np.concatenate([a[:-o], a[-o:] * (1 - w) + b[:o] * w, b[o:] * np.linspace(1, .2, len(b) - o)])
save('canopy', tone(x, [(60, -12), (200, 0), (9000, 2)]), -21, 'Sfx', False)
