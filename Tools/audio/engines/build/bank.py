# a bank of single engine cycles, cut out of recordings, and a player for it (same rules as the game's EngineVoice)
import sys; sys.path.insert(0,'/tmp/eng/t')
from track import *
from scipy.signal import firwin2, welch
OUT=32000; M=.15
STEP=1.085; BINS=700*STEP**np.arange(29)            # 700 .. 6880 rpm
HP=butter(2,22/(SR/2),'high',output='sos')
def lowpass(x,f): return sosfiltfilt(butter(6,f/(SR/2),output='sos'),x) if f<SR/2 else x
def src(p,cyl,hint,span=.2,h=None,**k):
    x=load(p) if isinstance(p,str) else p; T,r,s=coarse(x,cyl,hint,span=span,**k); n,ph,g,i=fine(x,T,r,h or cyl); return x,n,ph,r,s
def third(x,f=np.geomspace(40,15000,53)):
    N=min(8192,len(x)); F,P=welch(x,SR,nperseg=N,noverlap=N*3//4,nfft=16384); o=[]
    for a in f: m=(F>a/1.16)&(F<a*1.16); o.append(10*np.log10(P[m].mean()+1e-15) if m.any() else np.nan)
    return f,np.array(o)
def match(x,part,ref,most=12.,strength=1.,keep=False):
    """x with the tone colour of ref: part = the piece of x that is compared; ref = samples"""
    f,a=third(part); f,b=third(ref); d=np.clip(gaussian_filter1d((b-a)*strength,1.5),-most,most) if keep else np.clip(gaussian_filter1d((b-a)*strength,1.5)-0,-60,60)
    if not keep: d=d-np.median(d); d=np.clip(d,-most,most)
    g=10**(d/20); h=firwin2(2049,np.r_[0,f,SR/2],np.r_[g[0],g,g[-1]],fs=SR); return fftconvolve(x,h,'same')
class Side:
    """one microphone, with or without load"""
    def __init__(s): s.c=[]
    def add(s,x,n,ph,lo=0,hi=1e9,gain=1.,turn=0,pre=True):
        """turn: how many quarter (third) cycles this recording is turned, so that the same cylinder comes first"""
        x=sosfiltfilt(HP,x); x=lowpass(x,OUT/2*.94)*gain; p0=turn*2*np.pi
        k=np.arange(np.ceil((ph[0]-p0)/(2*np.pi)),np.floor((ph[-1]-p0)/(2*np.pi)-M)); 
        for q in k:
            a,b=np.interp([2*np.pi*q+p0,2*np.pi*(q+1)+p0],ph,n); r=120*SR/(b-a)
            if lo<=r<=hi: s.c.append((r,x,n,ph,2*np.pi*q+p0,a,b))
        return s
    def grab(s,c,L):
        r,x,n,ph,p,a,b=c; j=np.arange(int(np.ceil(L*(1+M)))+2); t=np.interp(p+2*np.pi*j/L,ph,n); i=np.clip(np.floor(t).astype(int),1,len(x)-3); w=t-i; p0,p1,p2,p3=x[i-1],x[i],x[i+1],x[i+2]
        return p1+.5*w*(p2-p0+w*(2*p0-5*p1+4*p2-p3+w*(3*(p1-p2)+p3-p0)))
    def fill(s,N=14,near=.06,far=.17,seed=1,morph=1400.,level=None):
        rng=np.random.default_rng(seed); s.bin=[]; s.info=[]
        R=np.array([c[0] for c in s.c]); E=np.array([np.sqrt(np.mean(c[1][int(c[5]):int(c[6])]**2)) for c in s.c]); lr=np.log(R)
        def lev(r):
            w=np.exp(-.5*((lr-np.log(r))/.06)**2)+1e-12; return np.exp((w*np.log(E+1e-9)).sum()/w.sum())
        for rb in BINS:
            d=np.abs(lr-np.log(rb)); w=near
            while (d<w).sum()<2*N and w<far: w*=1.12
            q=np.where(d<w)[0]
            if len(q)<6: q=np.argsort(d)[:10]; q=q[d[q]<d[q[0]]+.12]
            z=np.log(E[q]/np.array([lev(R[i]) for i in q])); q=q[np.abs(z-np.median(z))<.4] if len(q)>6 else q
            L=int(round(OUT*120/rb)); Y=np.array([s.grab(s.c[i],L) for i in q]); e=np.sqrt((Y[:,:L]**2).mean(1)); g=np.array([lev(R[i]) for i in q]); Y=Y/g[:,None]
            # the part that every turn has in common is moved to this speed, the difference between the turns stays
            u=lr[q]-np.log(rb); u0=np.clip(0,u.min()-.05,u.max()+.05); W=np.exp(-.5*((u-u0)/max(.045,np.abs(u-u0).min()+.03))**2)
            if len(q)>=5 and morph:
                A=np.stack([np.ones(len(u)),u-u0],1); G=np.linalg.solve((A*W[:,None]).T@A+np.diag([1e-6,2e-3*W.sum()]),(A*W[:,None]).T); co=G@Y; sl=co[1]
                k=np.fft.rfft(sl); fr=np.arange(len(k))*OUT/len(sl); k*=1/(1+(fr/morph)**6); sl=np.fft.irfft(k,len(sl)); Y=Y-np.clip(u-u0,-.2,.2)[:,None]*sl[None]
            o=np.argsort(d[q]+.03*rng.random(len(q)))[:N]; T=lev(np.clip(rb,R.min(),R.max())) if level is None else level(rb); Y=Y[o]; Y=Y/np.sqrt((Y[:,:L]**2).mean())*T
            coh=np.abs(np.fft.rfft(Y[:,:L],axis=1)); m=np.abs(np.fft.rfft(Y[:,:L],axis=1).mean(0))**2; c=m[1:25].sum()/((coh**2).mean(0)[1:25].sum())
            s.bin.append(Y); s.info.append((len(q),float(np.exp(np.median(lr[q[o]]))),float(T),float(c)))
        return s
def show(s): print(' '.join(f'{int(b)}:{i[0]}@{int(i[1])}/{i[2]:.3f}/{i[3]:.2f}' for b,i in zip(BINS,s.info)))
def play(side,rpm,sr=44100,seed=2):
    """plays a bank along a course of the engine speed (one value per output sample)"""
    rng=np.random.default_rng(seed); n=len(rpm); f=rpm/120/sr; ph=np.cumsum(f); out=np.zeros(n)
    k0=int(np.floor(ph[0])); k1=int(np.floor(ph[-1])); st=np.searchsorted(ph,np.arange(k0+1,k1+1)); st=np.r_[0,st,n]
    u=np.clip(np.log(rpm/BINS[0])/np.log(STEP),0,len(BINS)-1.001); last={}
    for a,b in zip(st[:-1],st[1:]):
        if b<=a: continue
        p=ph[a:b]-np.floor(ph[a:b]); uu=u[a:b]; new={}
        for j in range(int(uu.min()),int(uu.max())+2):
            B=side.bin[j]; w=np.clip(1-np.abs(uu-j),0,1)
            if w.max()<=0: continue
            L=int(round(OUT*120/BINS[j])); h=last.get(j,[]); c=[i for i in range(len(B)) if i not in h[-min(4,len(B)-1):]] if len(B)>1 else [0]; i=int(rng.choice(c)); new[j]=h[-5:]+[i]
            def rd(y,s): k=s.astype(int); g=s-k; return y[k]*(1-g)+y[k+1]*g
            y=rd(B[i],p*L)
            if h: m=p<M; v=p[m]/M; v=v*v*(3-2*v); y[m]=y[m]*v+rd(B[h[-1]],(1+p[m])*L)*(1-v)
            out[a:b]+=w*y
        last=new
    return out
