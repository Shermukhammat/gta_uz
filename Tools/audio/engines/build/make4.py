# fourth version: recordings with several pieces (accelerations), three cylinders out of four, tone control
import sys; sys.path.insert(0,'/tmp/eng/t')
import make3
from make3 import *
class Rec4(Rec):
    """spans: [(t0,t1)] seconds that are used. take: firing intervals per turn (3 = a three cylinder engine made of a four cylinder one)"""
    def __init__(s,x,n,ph,spans=None,cyl=4,take=None,lo=0,hi=1e9,turn=0,up=None):
        n=np.asarray(n,float); ph=np.asarray(ph,float); take=take or cyl; s.f=take/cyl; s.x=lowpass(sosfiltfilt(HP,x),OUT/2*.94); s.n=n; s.ph=ph; s.cyl=cyl; s.take=take; xa=aweight(s.x); s.c=[]; s.turn=turn; step=2*np.pi*s.f; run=0; last=None
        k=np.arange(np.ceil(ph[0]/step)+1,np.floor(ph[-1]/step)-M-1.1)
        # a turn begins at a firing; for three cylinders the turns lie one after another without a gap
        for q in k:
            p=step*q; a,b=np.interp([p,p+step],ph,n); r=120*SR/(b-a); t=(a+b)/2/SR; ok=lo<=r<=hi and (spans is None or any(u<=t<=v for u,v in spans))
            if not ok: last=None; continue
            if last is None: run+=1
            last=q; s.c.append((r,p,np.sqrt(np.mean(xa[int(a):int(b)]**2))+1e-9,run))
        s.r=np.array([c[0] for c in s.c]); s.p=np.array([c[1] for c in s.c]); s.e=np.array([c[2] for c in s.c]); s.run=np.array([c[3] for c in s.c]); s.lr=np.log(s.r)
    def grab(s,p,L):
        j=np.arange(int(np.ceil(L*(1+M)))+2); t=np.interp(p+s.turn*2*np.pi/s.cyl+2*np.pi*s.f*j/L,s.ph,s.n); i=np.clip(np.floor(t).astype(int),1,len(s.x)-3); w=t-i; p0,p1,p2,p3=s.x[i-1],s.x[i],s.x[i+1],s.x[i+2]
        return p1+.5*w*(p2-p0+w*(2*p0-5*p1+4*p2-p3+w*(3*(p1-p2)+p3-p0)))
def steady(R): return np.ptp(R.lr)<.12
def low(y,L,cyl):
    q=np.fft.rfft(y[:L])[1:3*cyl+1]; q=q.copy(); q[cyl-1::cyl]=0; return q
class Mic4(Mic):
    def __init__(s,back,rest=(),sig=.03,align=True):
        Mic.__init__(s,back,rest,sig)
        if align:
            A=s.back[0]
            for R in s.back[1:]+s.rest:
                if R.take!=R.cyl: continue
                lb=np.clip(np.median(R.lr),A.lr.min(),A.lr.max()); L=1024; a=low(tone(A,lb,L)[0],L,R.cyl); best=[]
                for t in range(R.cyl): R.turn=t; R.kept=(0,{}); b=low(tone(R,np.clip(lb,R.lr.min(),R.lr.max()),L)[0],L,R.cyl); best.append(np.real((a*np.conj(b)).sum())/np.sqrt((np.abs(a)**2).sum()*(np.abs(b)**2).sum()))
                R.turn=int(np.argmax(best)); R.kept=(0,{})
    def rests(s,rb,n,rng):
        lb=np.log(rb); L=int(round(OUT*120/rb)); g=s.back+s.rest; cand=[]
        for i,R in enumerate(g):
            for u in np.unique(R.run):
                k=np.where(R.run==u)[0]
                if len(k)<4: continue
                m=min(len(k),n-n//2 if len(k)<n else n); d=np.abs(R.lr[k]-lb) if len(k)<m+1 else None; w=np.array([abs((R.lr[k[j:j+m]]-lb).mean())+.1*np.abs(R.lr[k[j:j+m]]-lb).max() for j in range(len(k)-m+1)]); 
                if steady(R): j=int(rng.integers(0,len(w)))
                else: j=int(w.argmin())
                cand.append((w[j]+.02*rng.random()-.004*m,i,k[j:j+m]))
        cand.sort(key=lambda c:c[0]); Y=[]; c=[]
        for w,i,k in cand:
            if len(Y)>=n: break
            R=g[i]; m=n-len(Y); m=m if len(Y) or len(cand)==1 else max(4,n-n//2)
            for a,j in enumerate(k[:m]):
                t,ne=tone(R,R.lr[j],L,.03 if not steady(R) else .06); e=(at(R,j,L)-t)/np.sqrt(max(.3,1-1/ne)); Y.append(e); c.append(a>0)
        while len(Y)<n: Y.append(Y[len(Y)%max(1,len(c))]); c.append(False)
        return np.array(Y[:n]),np.array(c[:n])
def colour(s,ref,lo,hi,st=.8,rlo=None,rhi=None,spans=None):
    """recording s with the tone colour of the samples ref (compared in the part lo..hi rpm of the spans)"""
    x,n,ph=s; r=speed(n,ph); m=(r>lo)&(r<hi)
    if spans is not None: t=n/SR; m&=np.any([(t>a)&(t<b) for a,b in spans],axis=0)
    return (match(x,x[n[m]],ref,most=30,strength=st),n,ph)
def piece(s,lo,hi,spans=None):
    x,n,ph=s; r=speed(n,ph); m=(r>lo)&(r<hi)
    if spans is not None: t=n/SR; m&=np.any([(t>a)&(t<b) for a,b in spans],axis=0)
    return x[n[m]]
