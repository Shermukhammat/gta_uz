"""Engine loops per car family, starter, city and park ambience, menu music. Writes WAV."""
import numpy as np, os, json, soundfile as sf
from post import loop, ENG, SR
from sweep import bank, drive
from sfx import noise, pink, bp, lp, hp, rms, nrm, seamless, env, modes, put, wander, T, R, save
os.makedirs('out/engine',exist_ok=True); os.makedirs('out/ambient',exist_ok=True); os.makedirs('out/music',exist_ok=True)
def wr(p,x,sr=SR): sf.write(p,np.clip(x,-.98,.98).astype(np.float32),sr,subtype='PCM_16')
# ---- engine loops
info={}
for nm in ENG:
    Rp,B=bank(nm); g=.98/max(1.0,max(np.abs(x).max() for x in B.values())/0.98)
    for (r,l),x in B.items(): wr(f'out/engine/{nm}_{"on" if l else "off"}_{int(round(r)):04d}.wav',x*min(1.0,g)*1.7 if np.abs(x).max()*1.7<.97 else x*(.97/np.abs(x).max()))
    info[nm]=[int(round(r)) for r in Rp]
    # starter: motor whine loaded by each compression, then the engine catches and settles
    s=1.75; n=T(s); t=np.arange(n)/SR; idle=Rp[0]; k=.42 if nm=='bus' else 1
    rpm=np.interp(t,[0,.62,.78,1.0,1.35,s],[idle*.6,idle*.6,1750*k,1500*k,idle*1.08,idle]); load=np.interp(t,[0,.62,.68,.95,1.2,s],[0,0,1,.45,0,0]); e=drive(nm,B,Rp,rpm,load,np.interp(t,[0,.6,.68,.9,s],[0,0,1.0,.85,.52]))
    ncy=ENG[nm]['ncyl']; f0=205*k/60*ncy/2; am=.62+.38*np.sin(2*np.pi*f0*t); wh=np.zeros(n)
    fm=np.cumsum((430+46*np.sin(2*np.pi*f0*t+.8))*(1 if k==1 else .7))/SR
    for h,a in ((1,.5),(2,.8),(3,.5),(4,.35),(6,.25),(9,.12)): wh+=a*np.sin(2*np.pi*h*fm)
    wh=wh/wh.std()*.07*am+rms(bp(noise(s),300,2600,1),.028)*am; wh*=np.interp(t,[0,.02,.66,.74,s],[0,1,1,0,0]); ck=np.zeros(n); put(ck,modes(T(.08),[900,1700,2900],[.008,.006,.004],[1,.7,.5])*.12,0)
    wr(f'out/engine/{nm}_start.wav',np.tanh((e+wh+ck)*1.4)*.8)
    s=.75; n=T(s); t=np.arange(n)/SR; rpm=np.interp(t,[0,.1,.5,s],[idle,idle*.95,idle*.32,idle*.12]); wr(f'out/engine/{nm}_stop.wav',drive(nm,B,Rp,rpm,np.zeros(n),np.interp(t,[0,.12,.42,.6,s],[.5,.42,.25,.05,0]))*1.4+0)
json.dump(info,open('out/engine/engines.json','w'))
# ---- birds
def chirp(f0,f1,s,trill=0,harm=.15):
    n=T(s); t=np.arange(n)/SR; f=np.interp(t,[0,s*.35,s],[f0,max(f0,f1)*1.06,f1])*(1+(.05*np.sin(2*np.pi*trill*t) if trill else 0)); p=2*np.pi*np.cumsum(f)/SR; return (np.sin(p)+harm*np.sin(2*p))*np.sin(np.pi*t/s)**.8
def sparrow():
    y=np.zeros(T(1.4)); at=0
    for _ in range(R.integers(2,6)): put(y,chirp(R.uniform(3600,4700),R.uniform(2700,3500),R.uniform(.05,.09),harm=.3),at,R.uniform(.5,1)); at+=R.uniform(.12,.24)
    return y
def dove():        # musicha, the laughing dove of every Tashkent yard: five or six soft notes, the middle ones higher
    y=np.zeros(T(2.0)); at=0; b=R.uniform(.94,1.06)
    for f,d,g,gap in ((520,.13,.6,.20),(545,.12,.7,.18),(690,.13,1.0,.17),(665,.12,1.0,.17),(560,.17,.8,.24),(520,.15,.5,.2)):
        n=T(d); t=np.arange(n)/SR; p=2*np.pi*np.cumsum(f*b*(1+.012*np.sin(2*np.pi*27*t)))/SR; put(y,(np.sin(p)+.07*np.sin(2*p))*np.sin(np.pi*t/d)**1.2,at,g); at+=gap
    return y
def mynah():
    y=np.zeros(T(1.6)); at=0
    for _ in range(R.integers(3,6)):
        if R.random()<.5: put(y,chirp(R.uniform(1700,2600),R.uniform(1500,3000),R.uniform(.10,.2),harm=.35),at,R.uniform(.5,1))
        else: put(y,bp(noise(.08),1500,3800)*env(T(.08),.004,.03)*.8+chirp(1300,1900,.08,60,.5)*.5,at)
        at+=R.uniform(.16,.30)
    return y
def reverb(x,s=.9,g=.28): ir=noise(s)*np.exp(-np.arange(T(s))/SR/(s/5)); ir=bp(ir,300,4500,1); from_=np.convolve(x,ir/np.sqrt(np.sum(ir**2)),'full')[:len(x)] if len(x)<T(3) else __import__('scipy.signal',fromlist=['x']).fftconvolve(x,ir/np.sqrt(np.sum(ir**2)))[:len(x)]; return x+g*from_
def stereo_scene(sec,traffic,birds,water,seed):
    global R
    n=T(sec); L=np.zeros(n); Rr=np.zeros(n)
    base=rms(lp(hp(pink(sec),55,1),420,1),1); mid=rms(bp(pink(sec),400,1400,1),.32); slow=1+.22*np.clip(wander(n,.12,1),-2,2)
    L+=traffic*(base+mid)*slow; Rr+=traffic*(rms(lp(hp(pink(sec),55,1),420,1),1)*.6+base*.4+rms(bp(pink(sec),400,1400,1),.32))*slow
    for _ in range(int(sec/5*(traffic>.03))):                    # cars passing far away
        d=R.uniform(3.5,6); m=T(d); t=np.linspace(-1,1,m); e=np.exp(-(t*2.3)**2); x=rms(bp(noise(d),250,1100,1),1)[:m]*e*traffic*1.5; at=R.uniform(0,sec-d); p=R.uniform(-.8,.8)*np.sign(R.uniform(-1,1))*t
        put(L,x*np.sqrt(np.clip((1-p)/2,0,1)),at); put(Rr,x*np.sqrt(np.clip((1+p)/2,0,1)),at)
    bl=np.zeros(n); br=np.zeros(n)
    for f,rate,g in ((sparrow,.9,.05),(dove,.16,.055),(mynah,.12,.05)):
        for _ in range(max(1,int(sec*rate*birds))):
            p=R.uniform(.1,.9); a=g*birds**.3*R.uniform(.25,1)**1.4; at=R.uniform(0,sec-2.1); c=f(); put(bl,c*np.sqrt(1-p),at,a); put(br,c*np.sqrt(p),at,a)
    L+=reverb(bl); Rr+=reverb(br)
    if water: w=rms(bp(noise(sec),500,6000,1),1)*(1+.1*wander(n,5,1)); w2=rms(bp(noise(sec),500,6000,1),1); L+=water*w; Rr+=water*(w*.5+w2*.8)
    k=T(1.5); f=np.sin(np.linspace(0,np.pi/2,k)); out=[]
    for x in (L,Rr): y=x[:-k].copy(); y[:k]=x[:k]*f+x[-k:]*f[::-1]; out.append(y)
    return np.stack(out,1)
c=stereo_scene(25.5,.055,1.0,0,1); wr('out/ambient/city.wav',c/np.abs(c).max()*.55); c=stereo_scene(23.5,.020,2.2,0,2); wr('out/ambient/park.wav',c/np.abs(c).max()*.6)
f=stereo_scene(9.5,.004,.0001,.05,3); wr('out/ambient/fountain.wav',f.mean(1)/np.abs(f).max()*.5)
print({k:os.path.getsize('out/engine/'+k)//1024 for k in sorted(os.listdir('out/engine'))[:6]}, sum(os.path.getsize('out/engine/'+k) for k in os.listdir('out/engine'))//1024,'KB engines')
