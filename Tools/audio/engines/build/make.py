# makes the engine sound of one kind of car: banks of single cycles for outside / inside, with / without load
import sys,json,os,pickle; sys.path.insert(0,'/tmp/eng/t')
from bank import *
def aw(f): f2=np.maximum(f,1e-3)**2; return 12194**2*f2*f2/((f2+20.6**2)*np.sqrt((f2+107.7**2)*(f2+737.9**2))*(f2+12194**2))*1.2589
_g=np.r_[0,np.geomspace(20,SR/2,90)]; AW=firwin2(2049,_g/_g[-1],np.r_[0,aw(_g[1:])])
def aweight(x): return fftconvolve(x,AW,'same')
def speed(n,ph): return np.gradient(ph)*SR/(2*np.pi)*120
def part(s,lo,hi): x,n,ph=s; r=speed(n,ph); m=(r>lo)&(r<hi); return x[n[m]]
def shape(x,gains):
    """tone control: [(Hz, dB), ...]"""
    f=np.geomspace(20,SR/2,80); g=np.interp(np.log(f),[np.log(a) for a,b in gains],[b for a,b in gains]); h=firwin2(4097,np.r_[0,f]/(SR/2),10**(np.r_[g[0],g]/20)); return fftconvolve(x,h,'same')
class Rec:
    """one recording: its cycles, all brought to the same loudness"""
    def __init__(s,x,n,ph,lo=0,hi=1e9,turn=0,cyl=4,take=None):
        s.x=lowpass(sosfiltfilt(HP,x),OUT/2*.94); s.n=n; s.ph=ph; s.cyl=cyl; xa=aweight(s.x); s.c=[]
        k=np.arange(np.ceil(ph[0]/(2*np.pi)),np.floor(ph[-1]/(2*np.pi)-M-.02))
        for q in k:
            p=2*np.pi*q; a,b=np.interp([p,p+2*np.pi],ph,n); r=120*SR/(b-a)
            if lo<=r<=hi: s.c.append((r,p,np.sqrt(np.mean(xa[int(a):int(b)]**2))+1e-9))
        s.r=np.array([c[0] for c in s.c]); s.p=np.array([c[1] for c in s.c]); s.e=np.array([c[2] for c in s.c]); s.lr=np.log(s.r); s.turn=turn
    def level(s,lr):
        w=np.exp(-.5*((s.lr-lr)/.05)**2)+1e-9; return np.exp((w*np.log(s.e)).sum()/w.sum())
    def grab(s,p,L):
        j=np.arange(int(np.ceil(L*(1+M)))+2); t=np.interp(p+s.turn*2*np.pi/s.cyl+2*np.pi*j/L,s.ph,s.n); i=np.clip(np.floor(t).astype(int),1,len(s.x)-3); w=t-i; p0,p1,p2,p3=s.x[i-1],s.x[i],s.x[i+1],s.x[i+2]
        return p1+.5*w*(p2-p0+w*(2*p0-5*p1+4*p2-p3+w*(3*(p1-p2)+p3-p0)))
    def turns(s,rb,N,rng,near=.06,far=.17,morph=1400.,keep=.7):
        """N cycles for the speed rb: what the turns have in common is moved to exactly this speed"""
        lb=np.log(rb); d=np.abs(s.lr-lb); w=near
        while (d<w).sum()<2*N and w<far: w*=1.12
        q=np.where(d<w)[0]
        if len(q)<6: q=np.argsort(d)[:10]; q=q[d[q]<d[q[0]]+.12]
        lv=np.array([s.level(s.lr[i]) for i in q]); z=np.log(s.e[q]/lv); m=np.abs(z-np.median(z))<.35
        if m.sum()>=4: q=q[m]; lv=lv[m]; z=z[m]
        L=int(round(OUT*120/rb)); Y=np.array([s.grab(s.p[i],L) for i in q])/(lv*np.exp(z*(1-keep)))[:,None]; u=s.lr[q]-lb; u0=np.clip(0,u.min(),u.max()); W=np.exp(-.5*((u-u0)/.05)**2)
        if len(q)>=6 and morph and u.max()-u.min()>.02:
            A=np.stack([np.ones(len(u)),u-u0],1); G=np.linalg.solve((A*W[:,None]).T@A+np.diag([1e-6,2e-3*W.sum()]),(A*W[:,None]).T); sl=(G@Y)[1]; k=np.fft.rfft(sl); fr=np.arange(len(k))*OUT/len(sl); k*=1/(1+(fr/morph)**6); Y=Y-np.clip(u-u0,-.2,.2)[:,None]*np.fft.irfft(k,len(sl))[None]
        o=np.argsort(d[q]+.03*rng.random(len(q)))[:N]; return Y[o],float(d.min())
def fit(r,P,strength=.9,lo=.85,hi=1.18,most=14):
    """the tone colour of recording r (part P=(lo,hi) rpm) goes to that of ref"""
    pass
class Bank:
    """layers[name][side] = list over the speeds of arrays (cycles, samples)"""
    def __init__(s,cyl): s.cyl=cyl; s.L={}
def bins(recs,N,level,seed=1,few=None):
    """recs: [(weight, [Rec, Rec, ...])]: the groups are laid on top of each other, inside a group the nearest recording is taken"""
    rng=np.random.default_rng(seed); out=[]; info=[]
    ref=None
    for b,rb in enumerate(BINS):
        n=N if few is None else few(rb); L=int(round(OUT*120/rb)); mix=0; note=[]
        for w,g in recs:
            D=[float(np.abs(r.lr-np.log(rb)).min()) for r in g]; C=[int((np.abs(r.lr-np.log(rb))<.07).sum()) for r in g]
            best=max(range(len(g)),key=lambda i:min(C[i],n)-60*max(0,D[i]-.02)); near=[i for i in range(len(g)) if i!=best and D[i]<.035 and C[i]>=4]
            Y,d=g[best].turns(rb,n,rng)
            if near:
                Z,_=g[near[0]].turns(rb,max(2,n//3),rng); Y=np.concatenate([Y[:n-len(Z)],Z])
            Y=Y[rng.permutation(len(Y))]
            if len(Y)<n: Y=Y[np.arange(n)%len(Y)]
            note.append((len(Y),round(d,2)))
            if isinstance(mix,int): mix=w*Y
            else:
                # turned so that both microphones pull together
                a=np.fft.rfft(mix[:,:L].mean(0)); c=np.fft.rfft(Y[:,:L].mean(0)); mix=mix+w*Y
        # loudness as designed
        q=np.fft.rfft(mix[:,:L],axis=1); fr=np.fft.rfftfreq(L,1/OUT); e=np.sqrt((np.abs(q)**2*aw(fr)**2).sum(1).mean()*2)/L; out.append(mix/e*10**(level(rb)/20)); info.append((int(rb),note))
    return out,info
def coherence(Y,L,k=24):
    q=np.fft.rfft(Y[:,:L],axis=1)[:,1:k+1]; return (np.abs(q.mean(0))**2).sum()/((np.abs(q)**2).mean(0).sum())
def save(name,layers,cyl,out='/tmp/eng/t/banks/'):
    """one sound file with all cycles + a table: layer, side, speed, samples per cycle, number, start, gain"""
    os.makedirs(out,exist_ok=True); G=48; pos=0; W=[]; T=[]
    for ln,(sides,rate) in layers.items():
        for sn,B in sides.items():
            for rb,Y in zip(BINS,B):
                L=int(round(rate*120/rb)); S=int(np.ceil(L*(1+M)))+2
                if rate!=OUT:
                    from scipy.signal import resample
                    Z=[]
                    for y in Y:
                        L0=int(round(OUT*120/rb)); t=np.arange(S)*L0/L; h=firwin2(129,[0,.42*rate/OUT*2,.5*rate/OUT*2,1],[1,1,0,0]) ; yy=fftconvolve(np.r_[y[:1]*np.ones(200),y,y[-1:]*np.ones(200)],h,'same')[200:-200]; Z.append(np.interp(t,np.arange(len(yy)),yy))
                    Y=np.array(Z)
                p=np.abs(Y).max()/.89; q=Y/p; T.append(dict(layer=ln,side=sn,rpm=float(rb),length=L,span=S+2*G,count=len(Y),start=pos+G,gain=float(p),rate=rate))
                for y in q:
                    y=y[:S]; a=y[0]*np.linspace(0,1,G)**2; b=y[-1]*np.linspace(1,0,G)**2; W.append(np.r_[a,y,b]); pos+=S+2*G
    w=np.concatenate(W).astype('f4'); sf.write(out+name+'.wav',w,OUT,subtype='PCM_16'); json.dump(dict(name=name,cylinders=cyl,margin=M,guard=G,parts=T),open(out+name+'.json','w')); print(name,len(w)/1e6,'M samples',round(len(w)*2/1e6,1),'MB'); return w,T
