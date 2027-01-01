# voices.py <folder of recordings> <Game/Assets/Audio/Voices> [<SpeechLines.cs>] [only=<part of an id>] : what people in the street shout, in real Uzbek voices.
# The recordings are single sentences that volunteers read aloud for Mozilla Common Voice 22 (Uzbek, CC0), 48 kHz wav files named after the number of the
# clip; voices_find.py beside this file says how to get them. Here they are cut, and a read sentence is made into a called one: higher, livelier, more of the
# upper voice, a little faster, with the houses around. One person keeps one voice: A, B and C are men, D and E women, X are single voices (officers).
import sys, os, re, numpy as np, soundfile as sf, pyworld as pw
from scipy.signal import butter, sosfiltfilt, resample_poly, stft, istft
R = 48000; args = [a for a in sys.argv[1:] if not a.startswith('only=')]; only = ''.join(a[5:] for a in sys.argv[1:] if a.startswith('only=')); src, out = args[:2]; table = args[2] if len(args) > 2 else None

# voice, purpose, words as written on the screen, pieces (clip or clip, from, to in seconds; a number alone is a pause)
LINES = [
 # he is pulled out of his car, or sees somebody at it
 ('A', 'owner', 'Kallang joyidami?!', (30073165, .44, .845), (30202786, .69, 1.33)),
 ('A', 'owner', 'Sening umuman kallang ishlamaydi!', 30249809),
 ('A', 'owner', 'Esingiz joyidami?!', 30202786),
 ('B', 'owner', 'Nima qilyapsan?! Bu mening mashinam!', (30156782, .67, 1.31), .16, (30149631, 1.2, 1.284), (30199656, 1.872, 2.702)),
 ('B', 'owner', 'Sening umuman kallang ishlamaydi!', 30249181),
 ('C', 'owner', 'Nima qilding?!', 30089799),
 ('C', 'owner', 'Bunga tegma!', 30253797),
 ('D', 'owner', 'Voy-bo‘y, esing joyidami?!', 29852859),
 ('D', 'owner', 'Men nima dedim-ku, sen nima qilyapsan!', 30279325),
 ('E', 'owner', 'Sizning kallangiz ishlamaydi!', 30013911),
 ('E', 'owner', 'Men nima dedim-ku, sen nima qilyapsan!', 30026397),
 # he runs after it
 ('A', 'stop', 'To‘xta-a-ang!', 30151195),
 ('A', 'stop', 'Hoy, to‘xta!', (30237653, .45, 1.27)),
 ('A', 'stop', 'Ushlanglar uni! Orqasiga qaytaring!', 29719513),
 ('A', 'stop', 'Xuligan ketdi, xuligan!', 30238488),
 ('B', 'stop', 'Mashinani orqaga qaytaring!', 29611966),
 ('B', 'stop', 'O‘g‘risanlar!', (30250126, 3.39, 4.18)),
 ('C', 'stop', 'Ushlang banditni, ushlang!', 30160994),
 ('C', 'stop', 'Hoy, to‘xta!', (29663692, 1.05, 2.035)),
 ('C', 'stop', 'Mashinani orqaga qaytaring!', 29611508),
 ('D', 'stop', 'To‘xtang, odamlar!', (30230314, .7, 1.66)),
 ('D', 'stop', 'Odamlar!', 30247368),
 ('E', 'stop', 'Ushlanglar uni! Orqasiga qaytaring!', 30241874),
 ('E', 'stop', 'Hoy, to‘xta!', (30289104, 1.066, 1.86)),
 ('E', 'stop', 'Demak senlar ha, o‘g‘risanlar!', (30250214, .1, 2.08)),
 # he pulls the thief out
 ('A', 'out', 'Bu yoqqa yur-chi!', (30298258, .69, 1.62)),
 ('B', 'out', 'Bu yoqqa yur-chi!', 30149452),
 ('C', 'out', 'Tur, menga joy ber!', 30023273),
 ('D', 'out', 'Salli, uyalmaysanmi!', 30291657),
 ('E', 'out', 'Tur, menga joy ber!', 30277105),
 # somebody who saw it phones
 ('A', 'call', 'Militsiya chaqiring, militsiya!', 30170475),
 ('B', 'call', 'Zudlik bilan militsiyaga!', 30163623),
 ('C', 'call', 'Odamlar!', 29722934),
 ('D', 'call', 'Iltimos, yordam bering!', 30083695),
 ('E', 'call', 'Hoy, militsiya!', (30174556, .25, 1.32)),
 # frightened
 ('A', 'fear', 'Voy dod, bu nima ko‘rgilik!', 30079668),
 ('A', 'fear', 'Al-omon!', 30274928),
 ('A', 'fear', 'Xudo haqqi, bas qiling!', 29801241),
 ('B', 'fear', 'Voy, endi nima qilaman!', 30192417),
 ('B', 'fear', 'Xonumonimiz kuydi!', 30208016),
 ('C', 'fear', 'Al-omon!', (30014208, 1.19, 2.02)),
 ('C', 'fear', 'Bunday ishni qilmang!', (30171455, .93, 2.25)),
 ('C', 'fear', 'Voy xudo, sho‘rimiz quridi-ku!', 30184548),
 ('D', 'fear', 'Voy onam-a!', 30038427),
 ('D', 'fear', 'Voy onajon-a!', 30259198),
 ('D', 'fear', 'Qanday dahshat!', (30171779, .6, 1.43)),
 ('E', 'fear', 'Xudo haqqi, bas qiling!', 30203150),
 ('E', 'fear', 'Bas qiling!', 30246501),
 # bumped into, nearly run over, his car scratched
 ('A', 'angry', 'Ahmoq!', (30187058, .385, 1.1)),
 ('A', 'angry', 'Uyat emasmi!', (29810920, .55, 1.48)),
 ('A', 'angry', 'Ehtiyot bo‘l!', (29836560, .33, 1.22)),
 ('A', 'angry', 'Yo‘qol bu yerdan!', (30148413, .38, 1.5)),
 ('B', 'angry', 'Nima deding?!', 30180133),
 ('B', 'angry', 'Jin ursin!', 30208150),
 ('B', 'angry', 'Nari keting!', (30284394, .93, 1.48)),
 ('C', 'angry', 'Ey, jinni, jim tur!', (29938457, .93, 2.2)),
 ('C', 'angry', 'Sen o‘zing telbasan!', 30254048),
 ('C', 'angry', 'Ana xolos! Rosa qiziq-ku!', (30250332, .87, 2.6)),
 ('D', 'angry', 'Hey, ko‘zingizni oching!', 29979370),
 ('D', 'angry', 'Obbo, yana boshlandi-ku!', 30260524),
 ('D', 'angry', 'Bas qiling!', 29852725),
 ('E', 'angry', 'Uyat emasmi!', 30223464),
 ('E', 'angry', 'Jin ursin!', 30208204),
 ('E', 'angry', 'Mashina pachoq bo‘ldi!', (30176849, .37, 1.84)),
 # officers, the loudspeaker of their car, their radio, the Tesla
 ('X', 'police', 'To‘xta!', (29610706, .655, 1.15)),
 ('X', 'police', 'To‘xta, ey, sen! To‘xta deyman!', (29037677, 1.15, 4.15)),
 ('X', 'speaker', 'To‘xta, ey, sen! To‘xta deyman!', (29183537, .9, 2.88)),
 ('A', 'radio', 'Avtomashinani olib qochgan shaxs qo‘lga olindi.', (30149223, .655, 2.96)),
 ('D', 'tesla', 'Diqqat! O‘g‘irlik aniqlandi.', (29863516, .88, 1.47), .2, (30284965, .847, 1.205), .03, (30248805, 1.787, 2.43)),
 ('D', 'tesla', 'Eshik ochilmaydi.', (30233054, .66, 1.48)),
 ('D', 'tesla', 'Manzil: politsiya.', (30078934, 1.36, 1.95), .22, (30168702, .9, 1.325)),
]
PITCH = dict(A=(80, 340), B=(70, 280), C=(90, 380), D=(140, 520), E=(140, 520), X=(75, 420))             # Hz in which the voice is looked for
#        higher  livelier  upper voice dB  faster
STYLE = dict(owner=(1.26, 1.30, 8, .95), stop=(1.34, 1.25, 10, .97), out=(1.28, 1.30, 8, .93), call=(1.16, 1.25, 5, .97), fear=(1.24, 1.30, 7, .97), angry=(1.20, 1.35, 7, .93),
             police=(1.16, 1.20, 8, .97), speaker=(1.08, 1.15, 5, 1.), radio=(1., 1., 2, .96), tesla=(1., 0., 3, 1.))

def band(x, lo=None, hi=None, n=4):
    if lo: x = sosfiltfilt(butter(n, lo, 'high', fs=R, output='sos'), x)
    if hi: x = sosfiltfilt(butter(n, hi, 'low', fs=R, output='sos'), x)
    return x
def db(x): return 20 * np.log10(np.abs(x) + 1e-9)
def level(x, n=240): e = np.sqrt(np.convolve(x ** 2, np.ones(n) / n, 'same')); return e
def fade(x, a, b):
    x = x.copy(); n = min(int(a * R), len(x)); x[:n] *= np.sin(np.linspace(0, np.pi / 2, n)) ** 2; n = min(int(b * R), len(x)); x[-n:] *= np.cos(np.linspace(0, np.pi / 2, n)) ** 2; return x

def quiet(x):
    """Takes the room and the hiss of the microphone away: what is as loud as in the pauses."""
    f, t, S = stft(x, R, nperseg=1024, noverlap=768); P = np.abs(S) ** 2; e = P.sum(0); calm = P[:, e <= np.percentile(e, 12)]; noise = calm.mean(1, keepdims=True) * 3.5 + 1e-14
    g = np.maximum(1 - noise / (P + 1e-14), .012) ** .5; k = np.ones(5) / 5; g = np.apply_along_axis(lambda v: np.convolve(v, k, 'same'), 1, g); _, y = istft(S * g, R, nperseg=1024, noverlap=768); return y[:len(x)]

def piece(p):
    if isinstance(p, float): return np.zeros(int(p * R))
    i, a, b = p if isinstance(p, tuple) else (p, None, None)
    x, r = sf.read(f'{src}/common_voice_uz_{i}.wav'); assert r == R, r; x = quiet(band(x - x.mean(), 70))
    if a is None:                                                               # the whole sentence, without what is before and after it
        e = db(level(x)); on = np.where(e > np.percentile(e, 97) - 30)[0]; runs = np.split(on, np.where(np.diff(on) > .3 * R)[0] + 1); runs = [g for g in runs if len(g) > .06 * R] or [on]
        a, b = runs[0][0] / R - .035, runs[-1][-1] / R + .07
    x = x[max(0, int(a * R)):int(b * R)]; return x / np.percentile(level(x), 95)

def join(parts):
    """One after the other; two that touch flow into each other within 8 ms."""
    y = piece(parts[0]); k = int(.008 * R)
    for p in parts[1:]:
        x = piece(p); w = np.linspace(0, 1, k)
        if isinstance(p, float): y = np.concatenate([fade(y, .002, .03), x]); continue
        if y[-k:].any(): y[-k:] = y[-k:] * np.cos(w * np.pi / 2) + x[:k] * np.sin(w * np.pi / 2); y = np.concatenate([y, x[k:]])
        else: y = np.concatenate([y, fade(x, .004, .002)])
    return fade(y, .006, .035)

def call(x, voice, up, wide, top, fast):
    """The same words, called instead of read."""
    x = x + 1e-5 * np.random.default_rng(1).standard_normal(len(x))             # complete silence has no spectrum
    lo, hi = PITCH[voice]; f, t = pw.harvest(x, R, f0_floor=lo, f0_ceil=hi, frame_period=5.); f = pw.stonemask(x, f, t, R); S = pw.cheaptrick(x, f, t, R); A = pw.d4c(x, f, t, R)
    on = f > 0; mid = np.median(np.log(f[on])); g = f.copy(); g[on] = np.exp(mid + np.log(up) + wide * (np.log(f[on]) - mid))
    if wide == 0: g[on] = 208 * np.exp(.12 * (np.log(f[on]) - mid))
    hz = np.linspace(0, R / 2, S.shape[1]); open_ = 1 + np.interp(hz, [0, 900, 2500, 6000], [.10, .09, .03, .02]) * min(1, max(0, (up - 1) / .25)) ; L = np.log(np.maximum(S, 1e-16))
    L = np.stack([np.interp(hz / open_, hz, v) for v in L])                      # a wider open mouth: the lower formants go up
    more = np.interp(hz, [0, 200, 500, 1800, 4500, 8000, 24000], [-3, -2, 0, top, top, top * .7, 0]) * np.log(10) / 10; L += np.where(on[:, None], more, more * .25)
    # Vowels keep their length, pauses and hard sounds get shorter.
    step = np.where(on, 1 / fast - (1 / fast - 1) * .6, 1 / fast + .06) if fast < 1 else np.ones(len(f)); at = np.concatenate([[0], np.cumsum(step)])[:-1]; at = at / at[-1] * (len(f) - 1); n = max(8, int(len(f) * fast)); k = np.interp(np.linspace(0, len(f) - 1, n), at, np.arange(len(f)))
    i = np.clip(np.round(k).astype(int), 0, len(f) - 1); y = pw.synthesize(g[i].copy(), np.exp(L[i]).copy(order='C'), A[i].copy(order='C'), R, 5.); return y

def squeeze(x, ratio=3., over=-20, attack=.004, release=.09):
    """Evens out loud and quiet, as a raised voice does."""
    x = x / np.percentile(level(x), 97) * .5; n = 48; e = db(np.array([np.abs(x[k:k + n]).max() for k in range(0, len(x), n)])); g = np.minimum(0, (over - e) * (1 - 1 / ratio)); s = np.zeros_like(g); v = 0; a, r = np.exp(-n / R / attack), np.exp(-n / R / release)
    for k, w in enumerate(g): v = w + (v - w) * (a if w < v else r); s[k] = v
    return x * 10 ** (np.interp(np.arange(len(x)), np.arange(len(g)) * n + n / 2, s) / 20)

def houses(x, much=1.):
    y = np.concatenate([x, np.zeros(int(.17 * R))]); soft = band(y, 250, 2600, 2)
    for t, g in ((.037, .13), (.071, .11), (.118, .07)): n = int(t * R); y[n:] += much * g * soft[:-n]
    return y

def aweight():
    f = np.fft.rfftfreq(R, 1 / R); a = 12194 ** 2 * f ** 4 / ((f ** 2 + 20.6 ** 2) * np.sqrt((f ** 2 + 107.7 ** 2) * (f ** 2 + 737.9 ** 2)) * (f ** 2 + 12194 ** 2)); return a * 10 ** .1
AW = aweight()
def loud(x):
    """Loudest 50 ms in dB(A)."""
    X = np.fft.rfft(x, max(R, len(x))); n = max(R, len(x)); y = np.fft.irfft(X * np.interp(np.fft.rfftfreq(n, 1 / R), np.arange(len(AW)), AW), n)[:len(x)]; return db(level(y, 2400).max())

def tone(f, t, g): n = int(t * R); return g * np.sin(2 * np.pi * f * np.arange(n) / R) * np.sin(np.linspace(0, np.pi, n)) ** .6

def make(voice, purpose, parts):
    x = call(join(parts), voice, *STYLE[purpose])
    if purpose == 'tesla':
        x = band(squeeze(x, 2.5), 170, 7500); n = int(.011 * R); y = np.concatenate([x, np.zeros(n)]); y[n:] += .32 * x; x = houses(y, .5) / 1.1
        x = np.concatenate([tone(784, .1, .22), tone(1175, .16, .22), np.zeros(int(.1 * R)), x]) if 'O' in str(parts) or len(parts) > 3 else x
    elif purpose == 'radio':
        x = band(squeeze(x, 5), 480, 2700, 6); x = np.tanh(x * 3.2) * .45; g = np.random.default_rng(4); n = int(.07 * R); hiss = band(g.standard_normal(len(x) + 2 * n), 600, 3200); y = hiss * .016; y[n:n + len(x)] += x; y[:n] += hiss[:n] * .13; y[-n:] += hiss[-n:] * .16; x = fade(band(y, 300, 3600), .004, .01)
    elif purpose == 'speaker':
        x = band(squeeze(x, 5), 380, 4200, 4); x = houses(np.tanh(x * 2.4) * .5, 1.8)
    else: x = houses(squeeze(x))
    want = dict(call=-19, tesla=-17, radio=-20, police=-14, speaker=-14, stop=-14).get(purpose, -15); x = x * 10 ** ((want - loud(x)) / 20); top = np.abs(x).max()
    if top > .9: x = np.tanh(x / top * 1.15) / np.tanh(1.15) * .9
    return fade(x, .003, .05)

os.makedirs(out, exist_ok=True); count = {}; rows = []; total = 0
for voice, purpose, words, *parts in LINES:
    k = (voice, purpose); count[k] = count.get(k, 0) + 1; name = f'say_{voice.lower()}_{purpose}_{count[k]}'; rows.append([name, voice, purpose, words, 0])
    if only not in name:
        if os.path.exists(f'{out}/{name}.wav'): rows[-1][4] = sf.info(f'{out}/{name}.wav').duration
        continue
    y = resample_poly(make(voice, purpose, parts), 1, 2); total += len(y) / 24000; rows[-1][4] = len(y) / 24000; sf.write(f'{out}/{name}.wav', y, 24000, subtype='PCM_16'); print(f'{name:18s} {len(y)/24000:4.2f} s  peak {np.abs(y).max():.2f}  {loud(resample_poly(y, 2, 1)):5.1f} dB(A)  {words}')
print(f'{total:.1f} s in all')
if table:
    say = ',\n'.join(f'        new Line("{n}", Voice.{v}, Say.{p[0].upper() + p[1:]}, {t:.2f}f, "{w}")' for n, v, p, w, t in rows)
    open(table, 'w', newline='\n').write('// Written by Tools/audio/voices.py: what can be said, by whom and when. Do not change it here.\npublic static partial class Speech\n{\n    public static readonly Line[] Lines =\n    {\n' + say + '\n    };\n}\n')
