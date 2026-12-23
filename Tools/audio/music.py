"""Menu theme, original: dutar plucks and doira over a slow bass beat. 92 bpm, 16 bars, seamless loop."""
import numpy as np, os, soundfile as sf
from scipy.signal import lfilter, butter, sosfilt, fftconvolve
SR=44100; BPM=92; S16=60/BPM/4; BARS=16; N=int(round(BARS*16*S16*SR)); R=np.random.default_rng(5)
A4=440; NOTE={n:i for i,n in enumerate(['C','C#','D','D#','E','F','F#','G','G#','A','A#','B'])}
def hz(s): return A4*2**((NOTE[s[:-1]]+12*(int(s[-1])+1)-69)/12)
L=np.zeros(N); Rr=np.zeros(N); send=np.zeros(N)
def put(x,t,g,pan=0.0,rv=0.15):
    i=int(round(t*SR)); idx=(i+np.arange(len(x)))%N; a=np.sqrt((1-pan)/2); b=np.sqrt((1+pan)/2)
    np.add.at(L,idx,x*g*a*1.414); np.add.at(Rr,idx,x*g*b*1.414); np.add.at(send,idx,x*g*rv)
def pluck(f,dur,bright=.5,body=True):
    n=int(dur*SR); p=SR/f; k=int(p); ex=R.uniform(-1,1,k); ex=lfilter([bright],[1,-(1-bright)],ex); ex-=ex.mean()
    pick=int(k*.17); ex=ex-np.roll(ex,pick)*.8; buf=np.zeros(n); buf[:k]=ex; d=.4965 if f<200 else .4950 if f<400 else .4925; fr=p-k
    a=np.zeros(k+3); a[0]=1; a[k]=-d*(1-fr); a[k+1]=-(d*(1-fr)+d*fr); a[k+2]=-d*fr
    y=lfilter([1],a,buf)
    if body:
        for fc,q,g in ((290,4,.5),(560,5,.35),(1150,4,.25)): sos=butter(1,[fc*(1-.5/q),fc*(1+.5/q)],'band',fs=SR,output='sos'); y=y+g*sosfilt(sos,y)
    e=np.minimum(1,(n-np.arange(n))/(SR*.03)); return y/np.abs(y).max()*e
def dbum(v=1):
    n=int(.55*SR); t=np.arange(n)/SR; f=88+70*np.exp(-t/.02); y=np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-t/.16)+.35*np.sin(2*np.pi*np.cumsum(f*1.59)/SR)*np.exp(-t/.07); y+=.20*R.standard_normal(n)*np.exp(-t/.006); return y*v
def jing(n,d): x=R.standard_normal(n); x=sosfilt(butter(2,[5200,12500],'band',fs=SR,output='sos'),x); return x*np.exp(-np.arange(n)/SR/d)
def dtak(v=1):
    n=int(.22*SR); t=np.arange(n)/SR; y=.8*np.sin(2*np.pi*410*t)*np.exp(-t/.022)+.5*np.sin(2*np.pi*790*t)*np.exp(-t/.014)+.6*sosfilt(butter(2,[700,4500],'band',fs=SR,output='sos'),R.standard_normal(n))*np.exp(-t/.012)+1.1*jing(n,.05); return y*v
def kick(): n=int(.42*SR); t=np.arange(n)/SR; f=46+120*np.exp(-t/.028); return np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-t/.16)+.15*R.standard_normal(n)*np.exp(-t/.003)
def bass(f,dur): n=int(dur*SR); t=np.arange(n)/SR; y=np.sin(2*np.pi*f*t+.25*np.sin(2*np.pi*f*t)); y=np.tanh(1.7*y)*np.minimum(1,t/.006)*np.minimum(1,(dur-t)/.04)*np.exp(-t/1.1); return y
def hat(o=False): n=int((.18 if o else .05)*SR); return sosfilt(butter(2,7500,'high',fs=SR,output='sos'),R.standard_normal(n))*np.exp(-np.arange(n)/SR/(.05 if o else .012))
def clap():
    n=int(.25*SR); y=np.zeros(n)
    for d in (0,.011,.023): i=int(d*SR); y[i:]+=R.standard_normal(n-i)*np.exp(-np.arange(n-i)/SR/(.09 if d>.02 else .006))
    return sosfilt(butter(2,[900,5200],'band',fs=SR,output='sos'),y)
A=[(0,'D4',2),(2,'F4',2),(4,'G4',2),(6,'A4',3),(9,'A4',1),(10,'G4',1),(11,'F4',1),(12,'G4',2),(14,'F4',1),(15,'E4',1),(16,'D4',2),(18,'E4',2),(20,'F4',1),(21,'E4',1),(22,'D4',2),(24,'C4',2),(26,'D4',5)]
B=[(0,'A4',2),(2,'C5',2),(4,'D5',3),(7,'C5',1),(8,'A4',2),(10,'C5',1),(11,'A4',1),(12,'G4',2),(14,'A4',2),(16,'F4',2),(18,'G4',1),(19,'F4',1),(20,'E4',2),(22,'F4',1),(23,'E4',1),(24,'D4',7)]
Cc=[(0,'D5',1),(1,'D5',1),(2,'C5',1),(3,'A4',1),(4,'C5',2),(6,'A4',2),(8,'G4',1),(9,'A4',1),(10,'G4',1),(11,'F4',1),(12,'G4',4),(16,'A4',1),(17,'G4',1),(18,'F4',1),(19,'E4',1),(20,'F4',2),(22,'E4',2),(24,'D4',7)]
plan=[A,A,A,B,A,B,Cc,A]; roots=['D2','D2','D2','F2','D2','A#1','G1','D2']; roots2=['D2','C2','D2','C2','D2','C2','A1','D2']
for s,phr in enumerate(plan):
    t0=s*32*S16; full=s not in (0,6)
    for st,nt,ln in phr:
        sw=.012 if st%2 else 0; t=t0+st*S16+sw+R.normal(0,.003); f=hz(nt); put(pluck(f,min(1.3,ln*S16+.45),.55),t,.24*(1 if st%4==0 else .82),-.18,.28)
        if ln>=3:                                           # dutar strum fills on long notes
            for k in range(1,ln): put(pluck(f,.4,.42),t0+(st+k)*S16+R.normal(0,.003),.11,-.12,.2)
    for st in range(0,32,2):                                 # drone string
        put(pluck(hz('D3') if st<16 or s!=6 else hz('A2'),.5,.35),t0+st*S16+R.normal(0,.003),.085*(1.25 if st%8==0 else .8),.22,.2)
    for bar in range(2):
        b=t0+bar*16*S16; r=(roots,roots2)[bar][s]
        for st,k,v in ((0,'b',1),(3,'t',.5),(4,'t',.8),(6,'b',.75),(8,'t',.45),(10,'b',.9),(12,'t',.95),(14,'t',.4),(15,'t',.35)): put((dbum if k=='b' else dtak)(v),b+st*S16+(.01 if st%2 else 0)+R.normal(0,.002),.20,.10,.18)
        if s in (3,5,7) and bar==1:
            for q in range(8): put(dtak(.25+.09*q),b+(12+q*.5)*S16,.18,.10,.2)
        if full:
            for st in (0,7,10): put(kick(),b+st*S16,.50,0,.02)
            for st in (4,12): put(clap(),b+st*S16,.12,-.05,.25)
            for st in range(16): put(hat(st in (6,14)),b+st*S16+(.012 if st%2 else 0),.045*(1.2 if st%4==2 else .8),.3,.05)
            f=hz(r); f=f*2 if f<44 else f
            for st,ln in ((0,5),(7,2.6),(10,5)): put(bass(f,ln*S16),b+st*S16,.30,0,0)
        elif s==6:
            put(bass(hz(r)*(2 if hz(r)<44 else 1),14*S16),b,.24,0,0)
ir=R.standard_normal((int(1.5*SR),2))*np.exp(-np.arange(int(1.5*SR))/SR/.32)[:,None]; ir=sosfilt(butter(1,[350,5000],'band',fs=SR,output='sos'),ir,axis=0); ir/=np.sqrt((ir**2).sum(0))
S=np.fft.rfft(send)
wet=[np.fft.irfft(S*np.fft.rfft(np.pad(ir[:,c],(0,N-len(ir)))),N) for c in (0,1)]
out=np.stack([L+wet[0],Rr+wet[1]],1); out=np.tanh(out*1.25); out*=.82/np.abs(out).max()
os.makedirs('out/music',exist_ok=True); sf.write('out/music/menu_theme.wav',out.astype(np.float32),SR,subtype='PCM_16'); print('music',N/SR,'s rms',np.sqrt((out**2).mean()))
