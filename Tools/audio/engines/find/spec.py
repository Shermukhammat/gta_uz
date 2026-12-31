# spec.py <out.jpg> <id>[:fmax] ... : pictures of the sound (time to the right, height = frequency)
import sys,numpy as np,wave
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
from scipy.signal import spectrogram,resample_poly
out=sys.argv[1]; ids=sys.argv[2:]
n=len(ids); c=2 if n>3 else 1; r=(n+c-1)//c
f,ax=plt.subplots(r,c,figsize=(11*c,3.1*r),squeeze=False)
for i,k in enumerate(ids):
    k,_,fm=k.partition(':'); fm=float(fm or 1000)
    p=k if '/' in k else (f'/tmp/eng/w16/{k}.wav' if __import__('os').path.exists(f'/tmp/eng/w16/{k}.wav') else f'/tmp/eng/clips/{k}.wav')
    w=wave.open(p); sr=w.getframerate(); x=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(float)
    if w.getnchannels()==2: x=x.reshape(-1,2).mean(1)
    x/=32768; peak=abs(x).max(); rms=np.sqrt((x*x).mean())
    d=max(1,int(sr/2/fm/1.15)); y=resample_poly(x,1,d) if d>1 else x; s2=sr/d
    N=int(s2*.12); F,T,S=spectrogram(y,s2,nperseg=N,noverlap=int(N*.9),nfft=max(2048,N))
    L=10*np.log10(S+1e-14); a=ax[i//c][i%c]; a.imshow(L[F<=fm],origin='lower',aspect='auto',extent=[0,T[-1],0,fm],cmap='magma',vmin=np.percentile(L,30),vmax=np.percentile(L,99.8))
    a.set_title(f'{k.split("/")[-1]} peak {peak:.2f} rms {rms:.3f}',fontsize=9)
plt.tight_layout(); plt.savefig(out,dpi=60)
