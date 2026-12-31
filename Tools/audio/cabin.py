"""Sounds of a crash as the driver hears it: the bang and the hiss of an airbag, and the ringing in the ears afterwards.
Writes 44.1 kHz WAV files to out/sfx.   python3 cabin.py"""
import numpy as np, os, soundfile as sf
from scipy import signal
SR=44100; OUT='out/sfx'; os.makedirs(OUT,exist_ok=True); R=np.random.default_rng(77)
T=lambda s:int(s*SR)
def bp(x,lo,hi,o=2): return signal.sosfilt(signal.butter(o,[lo,min(hi,SR*.49)],'band',fs=SR,output='sos'),x)
def lp(x,f,o=2): return signal.sosfilt(signal.butter(o,f,'low',fs=SR,output='sos'),x)
def env(n,a,d): t=np.arange(n)/SR; e=np.exp(-t/d); k=max(1,T(a)); e[:k]*=np.linspace(0,1,k); return e
def put(y,x,at,g=1.): i=T(at); m=min(len(x),len(y)-i); y[i:i+m]+=x[:m]*g
def save(name,x,pk): x=np.asarray(x)/np.abs(x).max()*pk; sf.write(f'{OUT}/{name}.wav',x.astype(np.float32),SR,subtype='PCM_16'); print(name,round(len(x)/SR,2),'s rms',round(float(np.sqrt((x**2).mean())),3))

# little below 150 Hz: a phone does not play it.
# the squib fires, the cover tears, the cloth snaps tight, then the gas hisses out through the vents
n=T(.95); y=np.zeros(n); t=np.arange(T(.3))/SR
put(y,np.sin(2*np.pi*np.cumsum(52+88*np.exp(-t/.018))/SR)*np.exp(-t/.050),0,.62)
put(y,lp(R.standard_normal(T(.2)),2600)*env(T(.2),.0006,.022),0,2.6)
put(y,bp(R.standard_normal(T(.12)),900,5200)*env(T(.12),.0004,.012),.022,2.4)
put(y,bp(R.standard_normal(T(.2)),180,900)*env(T(.2),.002,.045),.030,2.2)
h=bp(R.standard_normal(T(.85)),1700,7600)*env(T(.85),.05,.26); h*=1+.25*np.interp(np.arange(len(h)),np.arange(0,len(h),900),R.uniform(-1,1,len(h)//900+1)[:len(np.arange(0,len(h),900))]); put(y,h,.06,.17)
for k in range(5): put(y,bp(R.standard_normal(T(.08)),260,1500)*env(T(.08),.006,.018),.20+.11*k+R.uniform(-.02,.02),.22*.75**k)      # the cloth flaps while it sinks in
y=np.tanh(y*1.4); y[-T(.05):]*=np.linspace(1,0,T(.05)); save('airbag',y,.92)

# ringing ears: two close high tones that come up after the bang and fade
n=T(3.0); t=np.arange(n)/SR; e=np.clip(t/.10,0,1)*np.exp(-t/.95)
z=(np.sin(2*np.pi*3520*t)+.6*np.sin(2*np.pi*3548*t+1)+.25*np.sin(2*np.pi*5270*t))*e+lp(R.standard_normal(n),420)*np.clip(t/.05,0,1)*np.exp(-t/.5)*1.6
z[-T(.3):]*=np.linspace(1,0,T(.3)); save('ears',z,.5)
