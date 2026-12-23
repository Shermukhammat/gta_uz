import numpy as np
from scipy import signal
from engines import render, FS, ENG
SR=44100
def peq(x,f,g,q,fs):            # peaking eq, circular (loop safe) in the frequency domain
    n=len(x); w=np.fft.rfftfreq(n,1/fs); A=10**(g/40); w0=2*np.pi*f/fs; al=np.sin(w0)/(2*q); c=np.cos(w0)
    b=np.array([1+al*A,-2*c,1-al*A]); a=np.array([1+al/A,-2*c,1-al/A]); z=np.exp(-1j*2*np.pi*w/fs)
    return np.fft.irfft(np.fft.rfft(x)*(b[0]+b[1]*z+b[2]*z*z)/(a[0]+a[1]*z+a[2]*z*z),n)
def band(x,lo,hi,fs,order=2):   # circular band limits
    n=len(x); f=np.fft.rfftfreq(n,1/fs)+1e-9; h=1/np.sqrt(1+(lo/f)**(2*order))/np.sqrt(1+(f/hi)**(2*order)); return np.fft.irfft(np.fft.rfft(x)*h,n)
def aweight(f):
    f2=f*f; return 1.2589*(12194**2*f2*f2)/((f2+20.6**2)*np.sqrt((f2+107.7**2)*(f2+737.9**2))*(f2+12194**2)+1e-30)
def loud(x,fs):                 # loudness for a phone speaker: A-weighted, little below 200 Hz
    X=np.abs(np.fft.rfft(x))/len(x)*np.sqrt(2); f=np.fft.rfftfreq(len(x),1/fs); w=aweight(f)*1/np.sqrt(1+(180/np.maximum(f,1))**4)
    return np.sqrt(np.sum((X*w)**2)+1e-20)
def nrm(x): return x/(np.sqrt(np.mean(x**2))+1e-12)
def reson(x,n): return signal.resample(x,n)      # FFT resample keeps the loop periodic
MIX={  # exhaust, intake, mech weights at (load 0, load 1) after rms normalisation
 'i4_small':((1.0,.22,.38),(1.0,.55,.22)), 'i4_light':((1.0,.22,.34),(1.0,.62,.20)), 'i3_tiny':((1.0,.25,.45),(1.0,.60,.30)),
 'i4_big':((1.0,.20,.24),(1.0,.55,.14)), 'i4_turbo':((1.0,.16,.24),(1.0,.42,.14)),
 'i3_turbo':((1.0,.18,.30),(1.0,.50,.18)), 'i4_lada':((1.0,.30,.60),(1.0,.70,.40)), 'bus':((.8,.20,1.0),(1.0,.45,.85)) }
TURB={'i4_small':1.0,'i4_light':1.0,'i3_tiny':1.15,'i3_turbo':0.9,'i4_lada':1.35,'bus':1.3,'i4_big':0.85,'i4_turbo':1.05}
EQ={ 'i4_small':[(140,3,1.0),(420,2.5,1.2),(2600,-2,1)], 'i4_light':[(190,2,1.0),(620,3,1.2)], 'i3_tiny':[(170,3,1.1),(750,3.5,1.1),(3000,1.5,1)],
 'i4_big':[(105,4,1.0),(300,2.5,1.2),(3000,-2.5,1)], 'i4_turbo':[(95,5,1.0),(270,3,1.1),(520,2,1.2),(3200,-2,1)],
 'i3_turbo':[(110,4,1.0),(330,2.5,1.2),(3000,-3,1)], 'i4_lada':[(150,3,1.0),(900,3,1.2),(3500,2,1)], 'bus':[(85,5,1.0),(260,3,1.0),(1500,2,1)] }
def loop(name,rpm,load,seconds=2.2,sr=SR):
    e,i,m=render(name,rpm,load,seconds); n=int(round(len(e)*sr/FS))
    w0,w1=MIX[name]; k=load**0.7; w=[a*(1-k)+b*k for a,b in zip(w0,w1)]
    e,i,m=[reson(x.astype(np.float64),n) for x in (e,i,m)]
    m=nrm(m); m=np.tanh(m*0.5)*2                                     # tame click peaks
    # turbulence: noise that breathes with the exhaust pulses (periodic, so the loop stays seamless)
    rng=np.random.default_rng(int(rpm)+int(load*7)+len(name)); env=np.abs(nrm(e)); env=band(env,0.01,900,sr,1); env=np.clip(env,0,4)
    t1=band(rng.standard_normal(n),350,1500+rpm*0.35+load*1200,sr,1); t2=band(rng.standard_normal(n),120,500,sr,1)
    turb=nrm(nrm(t1)*(0.25+env)+0.8*nrm(t2)*(0.4+0.6*env)); tw=(0.15-0.03*load+0.06*min(1,rpm/6000))*TURB[name]
    hi=2200+rpm*0.55+load*2500                                       # brighter with revs and load
    x=w[0]*nrm(band(e,38,hi,sr))+w[1]*nrm(band(i,60,3200,sr))+w[2]*nrm(band(m,120,7000,sr))+tw*turb*2.0
    x=nrm(x); d=0.55+0.75*load+rpm/9000                              # exhaust gets harder with load
    x=np.tanh(x*d+0.12*load*x*np.abs(x))/np.tanh(d)
    for f,g,q in EQ[name]: x=peq(x,f,g,q,sr)
    x=band(x,48,11000,sr); x-=x.mean()
    return x*(0.055/loud(x,sr))
