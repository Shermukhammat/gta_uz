"""Same mixing as EngineAudio.cs: pull from idle to redline in three gears, lift off, idle. Writes demo wav + spectrogram."""
import numpy as np, sys, soundfile as sf
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
from post import *
def rpms(nm): return [r*0.42 for r in (850,1500,2300,3300,4400,5600)] if nm=='bus' else [850,1400,2100,3000,4100,5300,6500]
def bank(nm): return rpms(nm),{(r,l):loop(nm,r,l) for r in rpms(nm) for l in (0,1)}
def drive(nm,B,R,rpm,load,gain):
    n=len(rpm); out=np.zeros(n); 
    for l in (0,1):
        lw=np.sqrt(load if l else 1-load)
        for j,r in enumerate(R):
            x=B[(r,l)]; L=len(x); inc=rpm/r; ph=np.cumsum(inc)%L; i=ph.astype(int); f=ph-i; s=x[i]*(1-f)+x[(i+1)%L]*f
            lo=R[j-1] if j else 0; hi=R[j+1] if j+1<len(R) else 1e9
            w=np.where(rpm<r,(rpm-lo)/(r-lo) if j else 1.0,(hi-rpm)/(hi-r) if j+1<len(R) else 1.0); w=np.sqrt(np.clip(w,0,1))
            out+=s*w*lw
    return out*gain
def scenario(nm):
    k=0.42 if nm=='bus' else 1.0; dt=1/SR; T=17; n=int(T*SR); t=np.arange(n)*dt
    pts=[(0,850,0),(2,850,0),(2.15,1300,1),(4.6,6000,1),(4.75,6000,.1),(5.05,3500,.1),(5.15,3500,1),(8.0,5900,1),(8.15,5900,.1),(8.45,3900,.1),(8.55,3900,1),(11.2,5400,1),(11.4,5400,0),(14.5,1900,0),(15.2,900,0),(17,850,0)]
    a=np.array(pts); rpm=np.interp(t,a[:,0],a[:,1])*k; load=np.interp(t,a[:,0],a[:,2])
    g=0.45+0.35*load+0.35*np.clip(rpm/(6000*k),0,1); return rpm,load,g
if __name__=='__main__':
    names=sys.argv[1:] or ['i4_small']; fig,ax=plt.subplots(len(names),1,figsize=(15,3.6*len(names)),squeeze=False)
    for i,nm in enumerate(names):
        R,B=bank(nm); y=drive(nm,B,R,*scenario(nm)); y=np.tanh(y*1.1)*0.85; sf.write(f'demo_{nm}.wav',y.astype(np.float32),SR)
        ax[i,0].specgram(y,NFFT=4096,noverlap=3072,Fs=SR,cmap='magma',vmin=-130,vmax=-40); ax[i,0].set_ylim(0,3500); ax[i,0].set_title(nm)
    plt.tight_layout(); plt.savefig('sweep.png',dpi=55)
