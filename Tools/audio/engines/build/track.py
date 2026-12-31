# follows the engine speed through a recording and gives the crank phase for every sample
import numpy as np, soundfile as sf
from scipy.signal import resample_poly, butter, sosfiltfilt, fftconvolve
from scipy.ndimage import gaussian_filter1d
SR=44100
def load(p):
    x,r=sf.read(p,dtype='f8'); x=x if x.ndim==1 else x.mean(1); assert r==SR,r; return x-x.mean()
def coarse(x,cyl,hint,span=.14,hop=.005,win=.11,J=5,half=.35,smooth=14.,fmax=1600.):
    """hint: [(time, rpm), ...]; returns times and rpm"""
    T=np.arange(hint[0][0],hint[-1][0],hop); H=np.interp(T,*zip(*hint)); M=241; Q=np.linspace(-1,1,M)*span
    N=int(win*SR); nf=1<<16; w=np.hanning(N); pad=np.pad(x,(N,N)); S=np.zeros((len(T),M))
    for i,t in enumerate(T):
        a=int(t*SR)+N-N//2; X=np.abs(np.fft.rfft(pad[a:a+N]*w,nf)); X=np.log(X+1e-3*X.max()+1e-12)
        X=X-np.convolve(X,np.ones(301)/301,'same')
        f=H[i]*(1+Q)/120; s=0; n=0
        for j in range(1,2*J*cyl//2+1):
            k=j                                   # harmonic of the whole cycle
            g=1. if k%cyl==0 else half if k%(cyl/2)==0 else half*.4
            if k>J*cyl: break
            b=f*k/SR*nf; ok=b<fmax/SR*nf
            i0=np.minimum(b.astype(int),len(X)-2); s=s+g*ok*(X[i0]*(1-(b-i0))+X[i0+1]*(b-i0)); n=n+g*ok
        S[i]=s/np.maximum(n,1e-9)
    # best way through (Viterbi)
    D=np.abs(np.arange(M)[:,None]-np.arange(M)[None]); K=9; C=S[0].copy(); B=np.zeros((len(T),M),int)
    for i in range(1,len(T)):
        best=np.full(M,-1e9); arg=np.zeros(M,int)
        for d in range(-K,K+1):
            c=np.full(M,-1e9); s0=max(0,-d); s1=min(M,M-d); c[s0:s1]=C[s0+d:s1+d]-.0025*smooth*d*d
            m=c>best; best[m]=c[m]; arg[m]=(np.arange(M)+d)[m]
        C=best+S[i]; B[i]=arg
    p=np.zeros(len(T),int); p[-1]=C.argmax()
    for i in range(len(T)-1,0,-1): p[i-1]=B[i][p[i]]
    r=gaussian_filter1d(H*(1+Q[p]),3); return T,r,S[np.arange(len(T)),p].mean()
def fine(x,T,r,h,bw=(12,7,5),band=None):
    """exact phase: the strongest order h (in harmonics of the cycle) is made to stand still"""
    a=int(T[0]*SR); b=int(T[-1]*SR); n=np.arange(a,b); f=np.interp(n/SR,T,r)/120; ph=2*np.pi*np.cumsum(f)/SR; y=x[a:b]
    info=[]
    for w in bw:
        z=y*np.exp(-1j*h*ph); s=SR/(2*np.pi*w)/1.0
        # Gaussian low pass, on a coarser grid for speed
        d=64; m=len(z)//d*d; zz=z[:m].reshape(-1,d).mean(1); g=gaussian_filter1d(zz.real,s/d)+1j*gaussian_filter1d(zz.imag,s/d)
        u=np.unwrap(np.angle(g)); tt=(np.arange(len(u))+.5)*d; c=np.interp(np.arange(len(y)),tt,u)/h; ph=ph+c; info.append((np.abs(g),u))
    ph=gaussian_filter1d(ph,1) if False else ph
    return n,ph,np.abs(g),info
def marks(n,ph,off=0.):
    """sample positions (fractional) at which a new cycle begins"""
    p=(ph-off)/(2*np.pi); k=np.arange(np.ceil(p[0]),np.floor(p[-1])+1); return np.interp(k,p,n.astype(float)),k
def order(x,n,ph,per=256,cyc=8,maxo=None):
    """picture over orders: cycles to the right, order (of the cycle) upward"""
    m,k=marks(n,ph); q=np.arange(int(k[0])*per,int(k[-1])*per)/per; t=np.interp(q,k,m); i=t.astype(int); w=t-i; y=x[i]*(1-w)+x[i+1]*w
    N=cyc*per; W=np.hanning(N); H=per*cyc//4; c=(len(y)-N)//H+1; S=np.array([np.abs(np.fft.rfft(y[j*H:j*H+N]*W)) for j in range(max(c,0))]).T
    return S,cyc
def wide(x,cyl,t0,t1,lo=650,hi=6800,hop=.02,win=.13,J=5,M=360,smooth=3.,fmax=900.,half=.45):
    """engine speed without a hint: logarithmic grid"""
    T=np.arange(t0,t1,hop); R=np.geomspace(lo,hi,M); f=R/120; N=int(win*SR); nf=1<<16; w=np.hanning(N); pad=np.pad(x,(N,N)); S=np.zeros((len(T),M)); E=np.zeros(len(T))
    dn=np.array([np.exp(-.5*((k*1.)/1)**2) for k in range(3)])
    for i,t in enumerate(T):
        a=int(t*SR)+N-N//2; X=np.abs(np.fft.rfft(pad[a:a+N]*w,nf)); E[i]=X[:3000].max(); X=np.log(X+2e-3*X.max()+1e-12); X=X-np.convolve(X,np.ones(401)/401,'same')
        s=0; n=0
        for k in range(1,J*cyl+1):
            g=1. if k%cyl==0 else half if k%(cyl/2)==0 else half*.5
            b=f*k/SR*nf; ok=b<fmax/SR*nf; i0=np.minimum(b.astype(int),len(X)-2); s=s+g*ok*(X[i0]*(1-(b-i0))+X[i0+1]*(b-i0)); n=n+g*ok
            # between the lines of the firing order there should be less
            if k%cyl==0:
                b=f*(k-cyl/2)/SR*nf; i0=np.minimum(b.astype(int),len(X)-2); s=s-.35*ok*X[i0]
        S[i]=s/n
    K=14; C=S[0].copy(); B=np.zeros((len(T),M),int)
    for i in range(1,len(T)):
        best=np.full(M,-1e9); arg=np.zeros(M,int)
        for d in range(-K,K+1):
            c=np.full(M,-1e9); s0=max(0,-d); s1=min(M,M-d); c[s0:s1]=C[s0+d:s1+d]-.002*smooth*d*d; m=c>best; best[m]=c[m]; arg[m]=(np.arange(M)+d)[m]
        C=best+S[i]; B[i]=arg
    p=np.zeros(len(T),int); p[-1]=C.argmax()
    for i in range(len(T)-1,0,-1): p[i-1]=B[i][p[i]]
    return T,R[p],S[np.arange(len(T)),p],E
