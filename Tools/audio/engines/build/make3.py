# third version: every speed has one clear tone (what the turns around this speed have in common) and, on top, what makes
# every turn different, taken from turns in a row
import sys; sys.path.insert(0,'/tmp/eng/t')
import make2
from make2 import *
STEP3=1.062; B3=700*STEP3**np.arange(39)                     # 700 .. 6880 rpm
def setbins(b): make2.BINS=b; globals()['BINS']=b
setbins(B3)
def at(R,i,L):
    """turn number i, stretched to L samples and brought to the common loudness (kept for the next question)"""
    if getattr(R,'kept',(0,0))[0]!=L: R.kept=(L,{})
    c=R.kept[1]
    if i not in c: c[i]=R.grab(R.p[i],L)/R.e[i]
    return c[i]
def tone(R,lb,L,sig=.03,q=None):
    """the common part of the turns of one recording around the log speed lb, and how many turns it rests on"""
    d=R.lr-lb; u0=np.clip(0,d.min(),d.max()); w=np.exp(-.5*((d-u0)/sig)**2); k=np.where(w>.03)[0]
    if len(k)<4: k=np.argsort(np.abs(d-u0))[:6]; w=np.maximum(w,.05)
    if len(k)>22: k=k[np.argsort(-w[k]*(.4+.6*((k*7919)%97)/97))[:22]]
    w=w[k]; u=d[k]-u0; Y=np.array([at(R,i,L) for i in k]); n=w.sum()**2/(w**2).sum()
    if np.ptp(u)<.004 or len(k)<5: return (w[:,None]*Y).sum(0)/w.sum(),n
    A=np.stack([np.ones(len(u)),u],1); G=np.linalg.solve((A*w[:,None]).T@A+np.diag([1e-9,w.sum()*sig**2*.15]),(A*w[:,None]).T); return (G@Y)[0],n
class Mic:
    """one microphone: back = the recordings that give the tone (the first one that covers the speed), rest = those that only add variety"""
    def __init__(s,back,rest=(),sig=.03): s.back=list(back); s.rest=list(rest); s.sig=sig; s.cache={}
    def tonal(s,lb,L):
        D=[max(0,R.lr.min()-lb,lb-R.lr.max()) for R in s.back]; i=next((i for i,d in enumerate(D) if d<=.012),int(np.argmin(D))); a,n=tone(s.back[i],lb,L,s.sig if np.ptp(s.back[i].lr)>.12 else .06)
        # near the end of one recording the next one is already mixed in
        for k,R in enumerate(s.back):
            if k!=i and D[k]<.14 and D[i]<=.012 and np.ptp(s.back[i].lr)>.12:
                e=min(lb-s.back[i].lr.min(),s.back[i].lr.max()-lb)
                if e<.1 and D[k]<.1: b,_=tone(R,lb,L,.06); w=.5*(1-e/.1); a=a*(1-w)+b*w; break
        return a
    def rests(s,rb,n,rng):
        lb=np.log(rb); L=int(round(OUT*120/rb)); g=s.back+s.rest; D=np.array([np.abs(R.lr-lb).min() for R in g]); C=np.array([(np.abs(R.lr-lb)<.09).sum() for R in g]); ok=[i for i in range(len(g)) if D[i]<.06 and C[i]>=4] or [int(D.argmin())]
        ok=sorted(ok,key=lambda i:(-min(C[i],n),D[i]))[:2]; parts=[n] if len(ok)==1 else [n-n//2,n//2]; Y=[]; c=[]
        for i,m in zip(ok,parts):
            R=g[i]; k=len(R.lr); m0=min(m,k); steady=np.ptp(R.lr)<.12
            if steady: a=int(rng.integers(0,k-m0+1))
            else: a=int(np.argmin([abs((R.lr[j:j+m0]-lb).mean()) for j in range(k-m0+1)]))
            for j in range(a,a+m0):
                t,ne=tone(R,R.lr[j],L,.03 if not steady else .06); e=R.grab(R.p[j],L)/R.e[j]-t; Y.append(e/np.sqrt(max(.3,1-1/ne))); c.append(j>a)
        while len(Y)<n: Y.append(Y[len(Y)%max(1,len(c))]); c.append(False)
        return np.array(Y[:n]),np.array(c[:n])
def calm(T,L,over=2.2):
    """a whistle (belt, brake of the test bench) that stands far out of its surroundings above 1200 Hz is taken back"""
    q=np.fft.rfft(T[:L]); a=np.abs(q); fr=np.fft.rfftfreq(L,1/OUT); from scipy.ndimage import median_filter
    m=median_filter(a,61,mode='nearest')*over+1e-12; k=(fr>1200)&(a>m); g=np.ones(len(a)); g[k]=m[k]/a[k]; h=np.fft.irfft(q*g,L)-T[:L]; n=len(T); return T+np.r_[h,h,h][:n]
def quiet(Z,L,over=2.0):
    """no single turn has a whistle or a burst of noise of its own: everything above 700 Hz stays near what all turns have"""
    from scipy.ndimage import median_filter
    q=np.fft.rfft(Z[:,:L],axis=1); a=np.abs(q); fr=np.fft.rfftfreq(L,1/OUT); w=max(5,int(260/(OUT/L))|1); env=median_filter(np.median(a,axis=0),4*w+1,mode='nearest')+1e-12; loc=median_filter(a,(1,w),mode='nearest')
    g=np.ones_like(a); hi=fr>700; g[:,hi]=np.minimum(1,over*env[hi][None]/(a[:,hi]+1e-12))*np.minimum(1,1.5*env[hi][None]/(loc[:,hi]+1e-12)); h=np.fft.irfft(q*g,L,axis=1)-Z[:,:L]; n=Z.shape[1]; return Z+np.concatenate([h,h],1)[:,:n]
def bins3(mics,N,level,seed=1,few=None,loose=.8):
    """mics: [(weight, Mic)]"""
    rng=np.random.default_rng(seed); out=[]; rowsets=[]
    for rb in BINS:
        n=N if few is None else few(rb); L=int(round(OUT*120/rb)); T=0; Z=0; chain=None
        for w,m in mics:
            t=m.tonal(np.log(rb),L); y,c=m.rests(rb,n,rng); T=T+w*t; Z=Z+w*y; chain=c if chain is None else chain&c
        T=calm(T,L); Z=quiet(Z,L); Y=T[None]+loose*Z
        h=np.sqrt((weigh(Y,L)**2).mean(1)); m=np.exp(np.log(h).mean()); k=np.clip((h/m)**.5,10**(-1.2/20),10**(1.2/20)); Y=Y*(m*k/h)[:,None]; q=np.fft.rfft(Y[:,:L],axis=1); fr=np.fft.rfftfreq(L,1/OUT); e=np.sqrt((np.abs(q)**2*aw(fr)**2).sum(1).mean()*2)/L; out.append(Y/e*10**(level(rb)/20)); rowsets.append(chain)
    return out,rowsets
