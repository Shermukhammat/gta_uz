# hangar.py <folder with the recording> <Game/Assets/Audio/Sfx> : the motor doors of the player's hangar.
# Recording: freesound.org/s/117409 "loading dock door" by klangfabrik, CC0 (Tools/audio/engines/find fetches it). The door there runs for 21 s, ours
# opens in 4.5 s: the start and the end of one opening, laid over each other in the middle.
import sys, numpy as np, soundfile as sf
from scipy.signal import butter, sosfiltfilt
src, out = sys.argv[1:3]
x, R = sf.read(f'{src}/117409.flac'); x = x if x.ndim == 1 else x.mean(1)
x = sosfiltfilt(butter(4, 70, 'high', fs=R, output='sos'), x)
e = np.array([np.sqrt((x[k:k + R // 50] ** 2).mean()) for k in range(26 * R, 51 * R, R // 50)]); on = np.flatnonzero(e > .03)       # the second run: opening
a, b = 26 + on[0] / 50, 26 + on[-1] / 50 + .02
print(f'runs from {a:.2f} to {b:.2f} s')
over = .8; first = x[int((a - .03) * R):int((a + 2.75) * R)].copy(); last = x[int((b - 2.75) * R):int((b + .25) * R)].copy(); n = int(over * R)
w = np.sin(np.linspace(0, np.pi / 2, n)); first[-n:] *= w[::-1]; last[:n] *= w
y = np.zeros(len(first) + len(last) - n); y[:len(first)] += first; y[-len(last):] += last
m = int(.012 * R); y[:m] *= np.linspace(0, 1, m); m = int(.2 * R); y[-m:] *= np.linspace(1, 0, m) ** 2
y *= .11 / np.sqrt((y ** 2).mean()); y = np.where(np.abs(y) > .6, np.sign(y) * (.6 + .35 * np.tanh((np.abs(y) - .6) / .35)), y)
sf.write(f'{out}/hangar_door.wav', y, R, subtype='PCM_16'); print(f'{len(y) / R:.2f} s, peak {np.abs(y).max():.2f}, rms {20 * np.log10(np.sqrt((y ** 2).mean())):.1f} dB')
