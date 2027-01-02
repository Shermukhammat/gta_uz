# voices.py <folder of recordings> <Game/Assets/Audio/Voices> [<SpeechLines.cs>] [only=<part of an id>] : what people in the street shout, in real Uzbek voices.
# The recordings are single sentences that volunteers read aloud for Mozilla Common Voice 22 (Uzbek, CC0), 48 kHz wav files named after the number of the
# clip; voices_find.py beside this file says how to get them. Here they are cut, and a read sentence is made into a called one: higher, livelier, more of the
# upper voice, a little faster, with the houses around. One person keeps one voice: A, B and C are men, D and E women, X and Y
# are officers: the men A and C with a bigger body (SHAPE). The words are what people really say (wish of 2 January 2027): short, rough, nothing funny.
# The places of the words were measured with a letter recogniser (Apache 2.0, wav2vec2-base-960h), which also checks that the result can be understood.
import sys, os, re, numpy as np, soundfile as sf, pyworld as pw
from scipy.signal import butter, sosfiltfilt, resample_poly, stft, istft
R = 48000; args = [a for a in sys.argv[1:] if not a.startswith('only=')]; only = ''.join(a[5:] for a in sys.argv[1:] if a.startswith('only=')); src, out = args[:2]; table = args[2] if len(args) > 2 else None

# voice, purpose, words as written on the screen, pieces (clip or clip, from, to in seconds; a number alone is a pause)
LINES = [
 # somebody is at his car
 ('A', 'owner', 'Nima qilyapsan?! Mashina meniki!', (30212639, 1.004, 1.525), 0.13, (29990464, 0.938, 1.388), (29894699, 0.35, 0.935)),
 ('A', 'owner', 'To‘xta, ahmoq!', (30183473, 2.961, 3.348), 0.05, (30187058, 0.367, 0.954)),
 ('A', 'owner', 'Hoy, mashinaga tegma!', (30238551, 0.105, 0.382), 0.05, (30012709, 0.366, 0.969), (29867599, 0.657, 1.095)),
 ('B', 'owner', 'Nima qilyapsan?! Meni mashinam! To‘xta, ahmoq!', (30156782, 0.639, 1.278), 0.13, (30185647, 0.959, 1.249), (30199656, 2.218, 2.747), 0.13, (30185134, 0.698, 0.948), 0.05, (30228167, 0.773, 1.179)),
 ('B', 'owner', 'Hoy, nima qilyapsan?!', (29664668, 0.974, 1.336), 0.05, (30156782, 0.639, 1.278)),
 ('B', 'owner', 'Mashinaga tegma!', (30149777, 1.002, 1.972), (30117761, 1.43, 1.743)),
 ('C', 'owner', 'Nima qilding?! To‘xta, ahmoq!', (30089799, 1.01, 1.814), 0.13, (30067383, 2.185, 2.603), 0.05, (29580405, 1.13, 1.604)),
 ('C', 'owner', 'Hoy, mashinaga tegma!', (29663692, 1.039, 1.469), 0.05, (29652839, 4.648, 5.2), (30253797, 1.113, 1.509)),
 ('C', 'owner', 'Bunga tegma!', 30253797),
 ('D', 'owner', 'Nima qilyapsan?! Meni mashinam!', (30279325, 2.172, 3.19), 0.13, (30145931, 0.546, 0.842), (29988918, 2.007, 2.455)),
 ('D', 'owner', 'Voy, mashinam!', (30192386, 0.722, 1.127), 0.05, (29988918, 2.007, 2.455)),
 ('D', 'owner', 'Mashinaga tegma!', (30180731, 1.995, 2.5), (30304786, 3.744, 4.014)),
 ('E', 'owner', 'Nima qilyapsan?! Meni mashinam!', (29408323, 1.125, 1.919), 0.13, (30203054, 0.452, 0.739), (30270035, 1.737, 2.238)),
 ('E', 'owner', 'Hoy, nima qilyapsan?!', (29186814, 1.363, 1.713), 0.05, (29408323, 1.125, 1.919)),
 ('E', 'owner', 'Mashinaga tegma!', (29396645, 0.544, 1.275), (30240925, 1.7, 2.027)),
 # he runs after it
 ('A', 'stop', 'To‘xta, ahmoq!', (30183473, 2.961, 3.348), 0.05, (30187058, 0.367, 0.954)),
 ('A', 'stop', 'Ushlanglar uni!', (29719513, 0.5, 1.346)),
 ('A', 'stop', 'Mashinani qaytar!', (30184617, 0.862, 1.34), (30223253, 1.269, 1.679)),
 ('B', 'stop', 'To‘xta, ahmoq!', (30185134, 0.698, 0.948), 0.05, (30228167, 0.773, 1.179)),
 ('B', 'stop', 'Mashinani qaytar!', (30227289, 0.97, 1.376), (29952184, 1.524, 1.912)),
 ('B', 'stop', 'To‘xta deyapman!', (30185134, 0.698, 0.948), (29855203, 1.949, 2.356)),
 ('C', 'stop', 'Hoy, to‘xta!', (29663692, 1.039, 1.469), 0.05, (30067383, 2.185, 2.603)),
 ('C', 'stop', 'To‘xta, ahmoq!', (30067383, 2.185, 2.603), 0.05, (29580405, 1.13, 1.604)),
 ('C', 'stop', 'Mashinani qaytar!', (30216441, 2.531, 3.142), (30246751, 0.818, 1.23)),
 ('D', 'stop', 'To‘xta deyapman!', (30221774, 0.726, 1.135), (30255293, 1.223, 1.647)),
 ('D', 'stop', 'Ushla uni!', (30189209, 0.466, 0.794), (30152232, 0.645, 0.883)),
 ('D', 'stop', 'Mashinani qaytar!', (30292540, 1.578, 1.888), (30189462, 1.018, 1.366)),
 ('E', 'stop', 'Hoy, to‘xta!', (29186814, 1.363, 1.713), 0.05, (30235414, 1.689, 2.16)),
 ('E', 'stop', 'Ushlanglar uni!', (30241874, 0.465, 1.365)),
 ('E', 'stop', 'Mashinani qaytar!', (30101719, 2.378, 3.066), (30300364, 0.601, 1.041)),
 # he pulls somebody out of the car
 ('A', 'out', 'Mashinadan tush!', (30272300, 1.175, 2.085)),
 ('A', 'out', 'Tush, ahmoq!', (29801382, 0.37, 0.737), 0.05, (30187058, 0.367, 0.954)),
 ('B', 'out', 'Tush mashinadan!', (30280444, 0.899, 1.12), (30203718, 1.52, 1.98)),
 ('B', 'out', 'Tush, ahmoq!', (30280444, 0.899, 1.12), 0.05, (30228167, 0.773, 1.179)),
 ('C', 'out', 'Mashinadan tush!', (30212881, 2.241, 3.036)),
 ('C', 'out', 'Tush, ahmoq!', (30035085, 0.866, 1.208), 0.05, (29580405, 1.13, 1.604)),
 ('D', 'out', 'Mashinadan tush!', (30189406, 0.742, 1.579)),
 ('E', 'out', 'Mashinadan tush!', (29996943, 1.434, 2.226)),
 # somebody pulls at him
 ('A', 'fight', 'Qo‘yib yubor!', (30294252, 0.916, 1.417)),
 ('A', 'fight', 'Tegma menga!', (29867599, 0.657, 1.095), (30228527, 0.19, 0.532)),
 ('A', 'fight', 'Qo‘lingni tort!', (30011939, 1.557, 1.942), (30184071, 0.817, 1.015)),
 ('B', 'fight', 'Qo‘yib yubor!', (30243280, 2.905, 3.389)),
 ('B', 'fight', 'Tegma menga!', (30117761, 1.43, 1.743), (29688741, 1.424, 1.935)),
 ('B', 'fight', 'Qo‘lingni tort!', (30251149, 1.258, 1.756), (30288037, 1.021, 1.26)),
 ('C', 'fight', 'Qo‘yib yubor!', (30190098, 1.579, 2.143)),
 ('C', 'fight', 'Tegma menga!', (30253797, 1.113, 1.509), (29677227, 1.188, 1.708)),
 ('C', 'fight', 'Qo‘yvor!', (29659913, 2.428, 2.871)),
 ('D', 'fight', 'Qo‘yib yubor!', (30182452, 0.525, 1.428)),
 ('D', 'fight', 'Tegma menga!', (30304786, 3.744, 4.014), (30278832, 0.752, 1.107)),
 ('E', 'fight', 'Qo‘yib yubor!', (30119452, 1.153, 1.768)),
 ('E', 'fight', 'Tegma menga!', (30240925, 1.7, 2.027), (30261204, 0.365, 0.857)),
 # somebody who saw it phones
 ('A', 'call', 'Allo! Politsiya! Tezroq keling!', (30247339, 0.512, 0.832), 0.13, (29500504, 1.991, 2.456), 0.13, (30251970, 0.221, 0.636), (30288915, 0.166, 0.513)),
 ('B', 'call', 'Allo! Politsiya! Tezroq keling!', (30209003, 1.009, 1.29), 0.13, (29819760, 0.684, 1.314), 0.13, (30240097, 1.291, 1.84), (30149774, 0.726, 1.02)),
 ('C', 'call', 'Allo! Politsiya! Tezroq keling!', (29741210, 0.982, 1.415), 0.13, (29576443, 1.03, 1.532), 0.13, (29720610, 1.959, 2.354), (30258065, 0.703, 1.108)),
 ('D', 'call', 'Allo! Politsiya! Tezroq keling!', (30248499, 0.759, 1.184), 0.13, (30168702, 0.917, 1.329), 0.13, (30249618, 0.444, 0.917), (30085467, 0.502, 0.929)),
 ('E', 'call', 'Allo! Politsiya! Tezroq keling!', (30079974, 0.387, 0.807), 0.13, (30230766, 0.522, 1.123), 0.13, (30239943, 1.707, 2.179), (29876713, 0.549, 1.032)),
 # frightened
 ('A', 'fear', 'Yordam beringlar!', (30285828, 1.591, 2.286)),
 ('A', 'fear', 'Qoch!', (30226410, 0.079, 0.377)),
 ('A', 'fear', 'Otma! Iltimos!', (30204795, 1.588, 1.873), 0.13, (30235054, 0.242, 0.735)),
 ('B', 'fear', 'Voy, xudo!', (30242486, 0.882, 1.393)),
 ('B', 'fear', 'Yo‘q! Tegma!', (30010078, 0.906, 1.179), 0.13, (30117761, 1.43, 1.743)),
 ('B', 'fear', 'Otma! Iltimos!', (30243915, 2.686, 2.966), 0.13, (30189233, 0.526, 0.9)),
 ('C', 'fear', 'Voy, xudo!', (30184548, 0.637, 1.438)),
 ('C', 'fear', 'Yo‘q! Tegma!', (30246634, 0.426, 0.697), 0.13, (30253797, 1.113, 1.509)),
 ('C', 'fear', 'Otma! Iltimos!', (30068066, 2.5, 2.862), 0.13, (30217729, 2.282, 2.723)),
 ('D', 'fear', 'Voy, onam-a!', 30038427),
 ('D', 'fear', 'Yordam beringlar!', (30076367, 2.021, 2.845)),
 ('D', 'fear', 'Otma! Iltimos!', (30001949, 0.804, 1.22), 0.13, (29852431, 0.818, 1.396)),
 ('E', 'fear', 'Voy, xudo!', (29689919, 0.549, 1.192)),
 ('E', 'fear', 'Yordam beringlar!', (30177324, 1.163, 2.276)),
 ('E', 'fear', 'Yo‘q! Tegma!', (29385297, 0.656, 0.918), 0.13, (30240925, 1.7, 2.027)),
 # bumped into, nearly run over
 ('A', 'angry', 'Ahmoq!', (30187058, 0.367, 0.954)),
 ('A', 'angry', 'Ko‘zing qayoqda?!', (30254327, 0.728, 1.116), (29990135, 0.335, 0.846)),
 ('A', 'angry', 'Yo‘qol bu yerdan!', (30148413, 0.38, 1.5)),
 ('B', 'angry', 'Jinni!', (30263956, 0.917, 1.268)),
 ('B', 'angry', 'Ko‘zing qayoqda?!', (30010119, 1.917, 2.209), (29666375, 1.409, 2.083)),
 ('B', 'angry', 'Nima qilyapsan?!', (30156782, 0.639, 1.278)),
 ('C', 'angry', 'Nima qilding?!', (30089799, 1.01, 1.814)),
 ('C', 'angry', 'Jinni!', (29937385, 0.862, 1.253)),
 ('C', 'angry', 'Ko‘zing qayoqda?!', (29757914, 1.097, 1.545), (30258246, 1.22, 1.88)),
 ('D', 'angry', 'Esing joyidami?!', (29852859, 1.606, 2.416)),
 ('D', 'angry', 'Nima qilyapsan?!', (30279325, 2.172, 3.19)),
 ('D', 'angry', 'Nima qilding?!', (30252434, 0.572, 0.834), (30203502, 1.527, 1.868)),
 ('E', 'angry', 'Esing joyidami?!', (30219282, 0.301, 1.243)),
 ('E', 'angry', 'Nima qilding?!', (30289945, 0.488, 1.277)),
 ('E', 'angry', 'Ehtiyot bo‘l!', (30223652, 0.28, 0.991)),
 # officers: he shall stop
 ('X', 'police', 'To‘xta!', (30183473, 2.961, 3.348)),
 ('X', 'police', 'To‘xta! Politsiya!', (30183473, 2.961, 3.348), 0.13, (29500504, 1.991, 2.456)),
 ('X', 'police', 'To‘xta dedim!', (30183473, 2.961, 3.348), (30285402, 0.949, 1.203)),
 ('Y', 'police', 'To‘xta!', (30067383, 2.185, 2.603)),
 ('Y', 'police', 'To‘xta! Politsiya!', (30067383, 2.185, 2.603), 0.13, (29576443, 1.03, 1.532)),
 ('Y', 'police', 'To‘xta dedim!', (30067383, 2.185, 2.603), (29676642, 2.645, 3.02)),
 # he shall get out of the car
 ('X', 'leave', 'Mashinadan tush!', (30272300, 1.175, 2.085)),
 ('Y', 'leave', 'Mashinadan tush!', (30212881, 2.241, 3.036)),
 # he shall throw away the gun
 ('X', 'drop', 'Qurolni tashla!', (30293638, 1.113, 1.47), (30238477, 1.228, 1.603)),
 ('Y', 'drop', 'Tashla qurolni!', (29677264, 2.425, 2.903), (30137276, 2.205, 2.719)),
 # he shall lie down
 ('X', 'floor', 'Yerga yot!', (30078949, 0.271, 0.592), (29716008, 1.124, 1.32)),
 ('X', 'floor', 'Yot! Tez!', (29716008, 1.124, 1.32), 0.13, (30255780, 1.155, 1.332)),
 ('Y', 'floor', 'Yerga yot!', (29741323, 0.957, 1.311), (30291976, 1.419, 1.654)),
 ('Y', 'floor', 'Yot! Tez!', (30291976, 1.419, 1.654), 0.13, (29977574, 0.961, 1.347)),
 # the handcuffs
 ('X', 'cuffs', 'Qimirlama!', (30199951, 1.468, 2.14)),
 ('X', 'cuffs', 'Qo‘lingni ber!', (30011939, 1.557, 1.942), (30299409, 1.453, 1.694)),
 ('Y', 'cuffs', 'Qimirlama!', (29937242, 3.679, 4.225)),
 ('Y', 'cuffs', 'Qo‘lingni ber!', (29707834, 2.373, 2.845), (30146433, 1.592, 1.785)),
 # up and to the car
 ('X', 'march', 'Tur! Yur!', (30015818, 0.756, 1.041), 0.13, (30153100, 2.014, 2.169)),
 ('X', 'march', 'Yur, mashinaga!', (30153100, 2.014, 2.169), 0.05, (30012709, 0.366, 0.969)),
 ('Y', 'march', 'Tur! Yur!', (30140240, 0.973, 1.269), 0.13, (30184781, 1.16, 1.494)),
 ('Y', 'march', 'Yur, mashinaga!', (30184781, 1.16, 1.494), 0.05, (29652839, 4.648, 5.2)),
 # the loudspeaker of their car
 ('X', 'speaker', 'Mashinani to‘xtat!', (30194042, 2.423, 3.097)),
 # the radio of the police, the Tesla
 ('A', 'radio', 'Avtomashinani olib qochgan shaxs qo‘lga olindi.', (30149223, .655, 2.96)),
 ('D', 'tesla', 'Diqqat! O‘g‘irlik aniqlandi.', (29863516, .88, 1.47), .2, (30284965, .847, 1.205), .03, (30248805, 1.787, 2.43)),
 ('D', 'tesla', 'Eshik ochilmaydi.', (30233054, .66, 1.48)),
 ('D', 'tesla', 'Manzil: politsiya.', (30078934, 1.36, 1.95), .22, (30168702, .9, 1.325)),
]
PITCH = dict(A=(80, 340), B=(70, 280), C=(90, 380), D=(140, 520), E=(140, 520), X=(80, 340), Y=(90, 380))             # Hz in which the voice is looked for
# A man who shouts stays a man: a raised voice goes up a little, not a third. times higher, how wide the mouth
HEIGHT = dict(A=154, B=123, C=160, D=250, E=215)                                # Hz, how high each one usually speaks
SHAPE = dict(A=(1., 1.), B=(1.06, 1.), C=(.94, .985), D=(1., 1.), E=(1.1, 1.02), X=(.86, .955), Y=(.78, .93))
#        higher  livelier  upper voice dB  faster
STYLE = dict(owner=(1.16, 1.35, 9, .93), stop=(1.22, 1.25, 11, .97), out=(1.14, 1.3, 9, .92), fight=(1.2, 1.3, 9, .92), call=(1.08, 1.25, 5, .95), fear=(1.2, 1.3, 7, .96), angry=(1.12, 1.35, 8, .93),
             police=(1.18, 1.2, 10, .96), leave=(1.14, 1.2, 10, .94), drop=(1.16, 1.2, 10, .94), floor=(1.16, 1.2, 10, .94), cuffs=(1.02, 1.2, 6, .94), march=(1.02, 1.2, 6, .94), speaker=(1.08, 1.15, 5, 1.),
             radio=(1., 1., 2, .96), tesla=(1., 0., 3, 1.))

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
    y = piece(parts[0]); k = int(.008 * R); spans = [[0, len(y), 0]]
    phrase = 0
    for p in parts[1:]:
        x = piece(p); w = np.linspace(0, 1, k)
        if isinstance(p, float): y = np.concatenate([fade(y, .002, .03), x]); phrase = spans[-1][2] + (p > .1); continue
        if y[-k:].any(): y[-k:] = y[-k:] * np.cos(w * np.pi / 2) + x[:k] * np.sin(w * np.pi / 2); y = np.concatenate([y, x[k:]])
        else: y = np.concatenate([y, fade(x, .004, .002)])
        spans.append([len(y) - len(x), len(y), max(phrase, spans[-1][2])])
    return fade(y, .006, .035), spans

def call(x, spans, asks, voice, up, wide, top, fast):
    """The same words, called instead of read."""
    x = x + 1e-5 * np.random.default_rng(1).standard_normal(len(x))             # complete silence has no spectrum
    lo, hi = PITCH[voice]; f, t = pw.harvest(x, R, f0_floor=lo, f0_ceil=hi, frame_period=5.); f = pw.stonemask(x, f, t, R); S = pw.cheaptrick(x, f, t, R); A = pw.d4c(x, f, t, R)
    on = f > 0; mid = np.median(np.log(f[on])); g = f.copy(); high, mouth = SHAPE[voice]; usual = .25 * mid + .75 * np.log(HEIGHT[dict(X='A', Y='C').get(voice, voice)]) if wide else mid
    # Words from different sentences become one: each around the same height, falling through a call and rising at the end of a question.
    own = np.zeros(len(f)); at = t * R
    for a, b, k in spans:
        i = (at >= a) & (at < b) & on
        if i.any(): own[(at >= a) & (at < b)] = np.median(np.log(f[i])) - mid
    for k in {s[2] for s in spans}:
        a, b = min(s[0] for s in spans if s[2] == k), max(s[1] for s in spans if s[2] == k); i = (at >= a) & (at < b); u = (at[i] - a) / (b - a)
        own[i] -= (.03 + .10 * np.clip(u * 3 - 2, 0, 1)) if asks[min(k, len(asks) - 1)] else .09 - .2 * u
    if len(spans) == 1 and wide: own *= .5
    g[on] = np.exp(usual + np.log(up * high) + wide * (np.log(f[on]) - own[on] * (1 / wide if wide else 0) - mid))
    if wide == 0: g[on] = 208 * np.exp(.12 * (np.log(f[on]) - mid))
    hz = np.linspace(0, R / 2, S.shape[1]); open_ = mouth * (1 + np.interp(hz, [0, 900, 2500, 6000], [.06, .05, .02, .01]) * min(1, max(0, (up - 1) / .2))); L = np.log(np.maximum(S, 1e-16))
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

def make(voice, purpose, parts, words=''):
    asks = [e[0] == '?' for e in re.findall(r'[?!.]+', words)] or [False]; x = call(*join(parts), asks, voice, *STYLE[purpose])
    if purpose == 'tesla':
        x = band(squeeze(x, 2.5), 170, 7500); n = int(.011 * R); y = np.concatenate([x, np.zeros(n)]); y[n:] += .32 * x; x = houses(y, .5) / 1.1
        x = np.concatenate([tone(784, .1, .22), tone(1175, .16, .22), np.zeros(int(.1 * R)), x]) if 'O' in str(parts) or len(parts) > 3 else x
    elif purpose == 'radio':
        x = band(squeeze(x, 5), 480, 2700, 6); x = np.tanh(x * 3.2) * .45; g = np.random.default_rng(4); n = int(.07 * R); hiss = band(g.standard_normal(len(x) + 2 * n), 600, 3200); y = hiss * .016; y[n:n + len(x)] += x; y[:n] += hiss[:n] * .13; y[-n:] += hiss[-n:] * .16; x = fade(band(y, 300, 3600), .004, .01)
    elif purpose == 'speaker':
        x = band(squeeze(x, 5), 380, 4200, 4); x = houses(np.tanh(x * 2.4) * .5, 1.8)
    else: x = houses(squeeze(x))
    want = dict(call=-19, tesla=-17, radio=-20, police=-14, leave=-14, drop=-14, floor=-14, speaker=-14, stop=-14).get(purpose, -15); x = x * 10 ** ((want - loud(x)) / 20); top = np.abs(x).max()
    if top > .9: x = np.tanh(x / top * 1.15) / np.tanh(1.15) * .9
    return fade(x, .003, .05)

os.makedirs(out, exist_ok=True); count = {}; rows = []; total = 0
for voice, purpose, words, *parts in LINES:
    k = (voice, purpose); count[k] = count.get(k, 0) + 1; name = f'say_{voice.lower()}_{purpose}_{count[k]}'; rows.append([name, voice, purpose, words, 0])
    if only not in name:
        if os.path.exists(f'{out}/{name}.wav'): rows[-1][4] = sf.info(f'{out}/{name}.wav').duration
        continue
    y = resample_poly(make(voice, purpose, parts, words), 1, 2); total += len(y) / 24000; rows[-1][4] = len(y) / 24000; sf.write(f'{out}/{name}.wav', y, 24000, subtype='PCM_16'); print(f'{name:18s} {len(y)/24000:4.2f} s  peak {np.abs(y).max():.2f}  {loud(resample_poly(y, 2, 1)):5.1f} dB(A)  {words}')
print(f'{total:.1f} s in all')
if table:
    say = ',\n'.join(f'        new Line("{n}", Voice.{v}, Say.{p[0].upper() + p[1:]}, {t:.2f}f, "{w}")' for n, v, p, w, t in rows)
    open(table, 'w', newline='\n').write('// Written by Tools/audio/voices.py: what can be said, by whom and when. Do not change it here.\npublic static partial class Speech\n{\n    public static readonly Line[] Lines =\n    {\n' + say + '\n    };\n}\n')
