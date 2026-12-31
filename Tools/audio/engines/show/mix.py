# mix.py: the sample for the user: what the phone will play, old engine sound against the new ones
import numpy as np, soundfile as sf, sys
A='/home/user/gta_uz/Game/Assets/Audio/'; SR=48000
def wav(p):
    x,r=sf.read(p); x=x if x.ndim==1 else x.mean(1)
    return x if r==SR else np.interp(np.arange(int(len(x)*SR/r))*r/SR,np.arange(len(x)),x)
def csv(p): return np.genfromtxt(p+'.csv',delimiter=',',names=True)
def up(v,n): return np.interp(np.arange(n)/SR,np.arange(len(v))*.02,v)
def loop(x,pitch):
    p=np.cumsum(pitch)%len(x); i=p.astype(int); f=p-i; return x[i]*(1-f)+x[(i+1)%len(x)]*f
def glide(v,rate):
    """like Mathf.MoveTowards in every step of 1/50 s"""
    o=np.zeros(len(v)); y=0
    for i,t in enumerate(v): y+=np.clip(t-y,-rate*.02,rate*.02); o[i]=y
    return o
def lag(v,k,y0=None):
    o=np.zeros(len(v)); y=v[0] if y0 is None else y0; a=1-np.exp(-k*.02)
    for i,t in enumerate(v): y+=(t-y)*a; o[i]=y
    return o
def road(c,n,inside):
    v=c['kmh']; fast=np.clip(v/110,0,1); r=glide(np.clip(v/130,0,1)**.8*.5,3); w=glide(np.clip((v-35)/115,0,1)**1.5*(.40 if inside else .65),2)
    return loop(wav(A+'Sfx/roll_asphalt.wav'),up(.65+.6*fast,n))*up(r,n)+loop(wav(A+'Sfx/wind.wav'),up(.8+.45*fast,n))*up(w,n)
def old_engine(c,n,name,loud,pitch):
    """CarAudio of 0.3.7"""
    R=[850,1400,2100,3000,4100,5300,6500]; on=c['on']; k=np.argmax(on>0); fade=glide(on,.8); fade=np.where(on>0,fade,0); rpm=lag(np.maximum(c['rpm'],R[0]*.7),22); load=lag(c['load'],14,0); r=rpm*pitch
    gain=fade*.85*loud*(.42+.33*load+.30*np.clip(rpm/R[-1],0,1)); y=np.zeros(n)
    for i,q in enumerate(R):
        lo=R[i-1] if i else 0; hi=R[i+1] if i+1<len(R) else 1e9; w=np.where(r<=q,(r-lo)/(q-lo) if i else 1.,(hi-r)/(hi-q) if i+1<len(R) else 1.); w=np.sqrt(np.clip(w,0,1))*gain; p=up(np.clip(r/q,.4,2.2),n)
        y+=loop(wav(A+f'Engine/{name}_on_{q:04d}.wav'),p)*up(w*np.sqrt(load),n)+loop(wav(A+f'Engine/{name}_off_{q:04d}.wav'),p)*up(w*np.sqrt(1-load),n)
    for t,f in((k*.02,'start'),((np.where(on>0)[0][-1]+1)*.02,'stop')):
        s=wav(A+f'Engine/{name}_{f}.wav')*.85*loud; a=int(t*SR); m=min(len(s),n-a); y[a:a+m]+=s[:m]
    return y
def made(p,inside=False,old=None):
    c=csv(p); x,r=sf.read(p+'.wav'); n=len(x)
    if old: x=old_engine(c,n,*old)
    x=x+road(c,n,inside)
    if inside:                                                          # AudioDirector's cabin filter
        from scipy.signal import butter,sosfilt
        x=sosfilt(butter(2,3800,fs=SR,output='sos'),x)
    return c,np.clip(x,-1,1)
