"""Tyres on grass, gravel and paving stones, and small things that break: bushes, fences, bins. Writes to out/sfx."""
import numpy as np, os, soundfile as sf
from scipy import signal
from scipy.ndimage import gaussian_filter1d
SR=44100; OUT='out/sfx'; os.makedirs(OUT,exist_ok=True)
R=np.random.default_rng(77)
def T(s): return int(s*SR)
def noise(s): return R.standard_normal(T(s))
def bp(x,lo,hi,o=2): return signal.sosfilt(signal.butter(o,[lo,min(hi,SR*.49)],'band',fs=SR,output='sos'),x)
def lp(x,f,o=2): return signal.sosfilt(signal.butter(o,f,'low',fs=SR,output='sos'),x)
def hp(x,f,o=2): return signal.sosfilt(signal.butter(o,f,'high',fs=SR,output='sos'),x)
def pink(s):
    n=T(s); X=np.fft.rfft(R.standard_normal(n)); f=np.maximum(np.fft.rfftfreq(n,1/SR),20); y=np.fft.irfft(X/np.sqrt(f),n); return y/y.std()
def nrm(x,pk=0.9): return x/np.abs(x).max()*pk
def rms(x,r): return x/np.sqrt(np.mean(x**2))*r
def seamless(x,s=0.35):            # equal-power crossfade of the end into the start
    k=T(s); w=np.sin(np.linspace(0,np.pi/2,k)); y=x[:-k].copy(); y[:k]=x[:k]*w+x[-k:]*w[::-1]; return y
def env(n,a,d,p=1.0):              # attack seconds, decay time constant
    t=np.arange(n)/SR; e=np.exp(-t/d)**p; k=max(1,int(a*SR)); e[:k]*=np.linspace(0,1,k); return e
def modes(n,fs_,ds,gs):            # decaying partials
    t=np.arange(n)/SR; y=np.zeros(n)
    for f,d,g in zip(fs_,ds,gs): y+=g*np.exp(-t/d)*np.sin(2*np.pi*f*t+R.uniform(0,6.28))
    return y
def put(y,x,at,g=1.0):
    i=T(at); m=min(len(x),len(y)-i)
    if m>0: y[i:i+m]+=x[:m]*g
def save(name,x,pk=None,r=None):
    x=np.asarray(x,float); x=nrm(x,pk) if pk else (rms(x,r) if r else x); x=np.clip(x,-.98,.98); sf.write(f'{OUT}/{name}.wav',x.astype(np.float32),SR,subtype='PCM_16')
def wander(n,hz,amt): z=gaussian_filter1d(R.standard_normal(n//64+8),SR/64/hz/2); z/=z.std(); return np.interp(np.arange(n)/64,np.arange(len(z)),z)*amt

def grains(s,rate,lo,hi,dlo,dhi,p=1.6):
    n=T(s); y=np.zeros(n+4000)
    for _ in range(int(rate*s)):
        d=R.uniform(dlo,dhi); m=int(d*SR*5); f=np.exp(R.uniform(np.log(lo),np.log(hi))); a=R.power(1/p)*0+R.pareto(2.2)
        t=np.arange(m)/SR; i=R.integers(0,n); y[i:i+m]+=min(a,6)*np.exp(-t/d)*np.sin(2*np.pi*f*t+R.uniform(0,6))
    return y[:n]

# ---- tyres on the ground (seamless loops)
# grass: soft brushing of the blades in uneven waves, a dull rumble of soil below, now and then a stalk
n=5.4; gr=rms(bp(noise(n),1100,6200,1),1)*np.clip(.62+.30*wander(T(n),13,1)+.16*wander(T(n),41,1),.12,1.7)
gr=gr+rms(lp(pink(n),190),.55)*np.clip(1+.35*wander(T(n),5,1),.3,1.8)+rms(grains(n,120,900,3600,.0008,.0035),.30)
save('roll_grass',seamless(lp(gr,7200)),r=.13)
# gravel: many hard little stones, pressed and thrown
gv=rms(grains(n,1500,700,6200,.0006,.0032),1)*np.clip(1+.28*wander(T(n),9,1),.3,1.9)+rms(bp(pink(n),110,700,1),.7)+rms(grains(n,55,350,1500,.003,.010),.45)
save('roll_gravel',seamless(gv),r=.14)
# paving stones: the asphalt hum with an even patter of joints
pv=rms(bp(pink(n),320,1100,1),1)+rms(lp(pink(n),170),.6); step=1/21
for k in range(int(n/step)):
    a=k*step+R.normal(0,.0016); m=T(.05)
    if a>0: put(pv,(bp(R.standard_normal(m),190,1300,1)*env(m,.0012,.0085))*3.2,a,R.uniform(.55,1.1))
save('roll_paving',seamless(pv),r=.14)
# sliding on grass: torn blades and wet soil, no squeal
sg=rms(bp(noise(4.4),700,4800,1),1)*np.clip(.75+.35*wander(T(4.4),24,1),.1,1.8)+rms(bp(noise(4.4),120,600,1),.9)+rms(grains(4.4,420,600,3200,.001,.005),.5)
save('skid_grass',seamless(sg),r=.14)

# ---- small things that break
for i in range(3):          # a bush: leaves brushed aside, twigs snap
    n=T(.75); y=bp(R.standard_normal(n),1300,7800,1)*env(n,.025,.17)*np.clip(.8+.5*wander(n,32,1),.1,2)
    for _ in range(R.integers(9,15)):
        m=T(.05); f=R.uniform(700,2900,3); put(y,(modes(m,f,R.uniform(.002,.007,3),[1,.7,.5])+bp(R.standard_normal(m),900,5000)*env(m,.0002,.0018)*1.5)*.7,abs(R.normal(.05,.11)),R.uniform(.25,1))
    put(y,bp(R.standard_normal(T(.2)),90,320,1)*env(T(.2),.004,.05)*2.2,0); save(f'bush_{i+1}',y,pk=.6)
for i in range(3):          # a metal fence: the blow, ringing bars, then it hits the ground
    n=T(1.5); y=np.zeros(n); f0=R.uniform(310,390)
    for at,g in ((0,1),(.05,.45),(R.uniform(.50,.62),.75),(R.uniform(.72,.80),.35)):
        q=14; fr=f0*np.array([1,1.52,2.13,2.76,3.4,4.2,5.4,6.6,8.1,9.7,11.2,12.9,14.6,16.1])*R.uniform(.985,1.015,q)
        put(y,modes(T(.7),fr,.16*(f0/fr)**.55*R.uniform(.6,1.2,q),(f0/fr)**.45*R.uniform(.4,1,q))*.24,at,g)
        put(y,bp(R.standard_normal(T(.12)),260,5200,1)*env(T(.12),.0005,.014),at,g)
    save(f'fence_{i+1}',y,pk=.75)
for i in range(2):          # a bin: hollow sheet metal that tumbles, rubbish falls out
    n=T(1.3); y=np.zeros(n); at=0.; g=1.
    for k in range(6):
        fr=np.array([168,263,402,611,890,1340,2100])*R.uniform(.95,1.06,7); put(y,modes(T(.35),fr,[.07,.06,.05,.035,.025,.018,.01],[1,.9,.8,.6,.45,.3,.2])*.32+bp(R.standard_normal(T(.35)),300,4200,1)*env(T(.35),.0005,.012)*.7,at,g)
        at+=R.uniform(.10,.24); g*=.70
    put(y,grains(.7,500,900,5000,.001,.004)*.05,.08); save(f'bin_{i+1}',y,pk=.75)
print(len(os.listdir(OUT)))
