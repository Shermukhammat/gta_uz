import sys; sys.path.insert(0,'/tmp/eng/t')
import numpy as np, soundfile as sf, matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
from scipy.signal import spectrogram
from lvl import aw
def lev(x,r,win=.1):
    n=int(win*r); m=len(x)//n; X=np.fft.rfft(x[:m*n].reshape(m,n)*np.hanning(n),axis=1); F=np.fft.rfftfreq(n,1/r); p=np.abs(X)**2*2*(8/3)/n**2; a=aw(F); h=1/np.sqrt(1+(420/np.maximum(F,1))**6)
    return (np.arange(m)+.5)*win,10*np.log10((p*a*a).sum(1)+1e-12),10*np.log10((p*a*a*h*h).sum(1)+1e-12)
out=sys.argv[1]; J=sys.argv[2:]; fig,ax=plt.subplots(3*len(J),1,figsize=(30,17*len(J)),gridspec_kw=dict(height_ratios=[3,1,1]*len(J)))
for i,p in enumerate(J):
    x,r=sf.read(p+'.wav'); x=x if x.ndim==1 else x.mean(1); F,T,S=spectrogram(x,r,nperseg=4096,noverlap=3072); L=10*np.log10(S+1e-13); m=F<=5000; ax[3*i].imshow(L[m],origin='lower',aspect='auto',extent=[0,T[-1],0,F[m][-1]],cmap='magma',vmin=-95,vmax=-35); ax[3*i].set_title(p)
    try:
        c=np.genfromtxt(p+'.csv',delimiter=',',names=True); b=ax[3*i+1]; b.plot(c['t'],c['rpm']/1000,label='1000 rpm'); b.plot(c['t'],c['load'],label='load'); b.plot(c['t'],c['kmh']/30,label='km/h /30'); b.plot(c['t'],c['gear'],label='gear',alpha=.5); b.set_xlim(0,T[-1]); b.legend(loc='upper left'); b.grid(alpha=.4)
    except OSError: pass
    t,a,q=lev(x,r); b=ax[3*i+2]; b.plot(t,a,label='dBA'); b.plot(t,q,label='dBA on phone'); b.set_xlim(0,T[-1]); b.set_ylim(-60,-5); b.grid(alpha=.4); b.legend(loc='upper left')
plt.tight_layout(); plt.savefig(out,dpi=42)
