# zoomw.py <out> <wav>:<t0>:<t1>:<fmax>[:win ms] ...
import sys, numpy as np, soundfile as sf, matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
from scipy.signal import spectrogram
J=sys.argv[2:]; fig,ax=plt.subplots(len(J),1,figsize=(30,9*len(J))); ax=np.atleast_1d(ax)
for a,j in zip(ax,J):
    q=j.split(':'); x,r=sf.read(q[0]); x=x if x.ndim==1 else x.mean(1); t0,t1,fm=map(float,q[1:4]); w=int(float(q[4] if len(q)>4 else 90)*r/1000); x=x[int(t0*r):int(t1*r)]
    F,T,S=spectrogram(x,r,nperseg=w,noverlap=w*7//8,nfft=max(w,8192)); L=10*np.log10(S+1e-14); m=F<=fm; L=L[m]; a.imshow(L,origin='lower',aspect='auto',extent=[t0,t0+T[-1],0,fm],cmap='magma',vmin=np.percentile(L,20),vmax=np.percentile(L,99.8)); a.set_title(j)
plt.tight_layout(); plt.savefig(sys.argv[1],dpi=42)
