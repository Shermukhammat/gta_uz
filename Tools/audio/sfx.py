"""All other game sounds, made from noise, resonators and oscillators. Writes 44.1 kHz WAV files to out/sfx."""
import numpy as np, os, soundfile as sf
from scipy import signal
from scipy.ndimage import gaussian_filter1d
SR=44100; OUT='out/sfx'; os.makedirs(OUT,exist_ok=True)
R=np.random.default_rng(2026)
def T(s): return int(s*SR)
def noise(s): return R.standard_normal(T(s))
def bp(x,lo,hi,o=2): return signal.sosfilt(signal.butter(o,[lo,min(hi,SR*.49)],'band',fs=SR,output='sos'),x)
def lp(x,f,o=2): return signal.sosfilt(signal.butter(o,f,'low',fs=SR,output='sos'),x)
def hp(x,f,o=2): return signal.sosfilt(signal.butter(o,f,'high',fs=SR,output='sos'),x)
def pink(s):
    n=T(s); X=np.fft.rfft(R.standard_normal(n)); f=np.maximum(np.fft.rfftfreq(n,1/SR),20); y=np.fft.irfft(X/np.sqrt(f),n); return y/y.std()
def nrm(x,pk=0.9): return x/np.abs(x).max()*pk
def rms(x,r): return x/np.sqrt(np.mean(x**2))*r
def seamless(x,s=0.35):            # equal-power crossfade of the end into the start
    k=T(s); w=np.sin(np.linspace(0,np.pi/2,k)); y=x[:-k].copy(); y[:k]=x[:k]*w+x[-k:]*w[::-1]; return y
def env(n,a,d,p=1.0):              # attack seconds, decay time constant
    t=np.arange(n)/SR; e=np.exp(-t/d)**p; k=max(1,int(a*SR)); e[:k]*=np.linspace(0,1,k); return e
def modes(n,fs_,ds,gs):            # decaying partials
    t=np.arange(n)/SR; y=np.zeros(n)
    for f,d,g in zip(fs_,ds,gs): y+=g*np.exp(-t/d)*np.sin(2*np.pi*f*t+R.uniform(0,6.28))
    return y
def put(y,x,at,g=1.0):
    i=T(at); m=min(len(x),len(y)-i)
    if m>0: y[i:i+m]+=x[:m]*g
def save(name,x,pk=None,r=None):
    x=np.asarray(x,float); x=nrm(x,pk) if pk else (rms(x,r) if r else x); x=np.clip(x,-.98,.98); sf.write(f'{OUT}/{name}.wav',x.astype(np.float32),SR,subtype='PCM_16')
def wander(n,hz,amt): z=gaussian_filter1d(R.standard_normal(n//64+8),SR/64/hz/2); z/=z.std(); return np.interp(np.arange(n)/64,np.arange(len(z)),z)*amt

# ---- tyres and road
def squeal(f0,s=4.4):
    n=T(s); t=np.arange(n)/SR; y=np.zeros(n); jit=wander(n,6,0.018)+wander(n,22,0.006)
    for m,g in ((1.0,1),(1.021,.8),(0.977,.7),(1.507,.28),(2.0,.42),(2.04,.25),(3.0,.18)):
        ph=2*np.pi*np.cumsum(f0*m*(1+jit+wander(n,9,0.007)))/SR; s1=np.sin(ph+0.9*np.sin(ph)); y+=g*s1*(0.65+0.35*np.clip(wander(n,11,1),-1.6,1.6)/1.6)
    y=y/y.std()+0.85*bp(R.standard_normal(n),500,3600)/0.27*0.55
    y*=0.8+0.2*np.clip(wander(n,17,1),-2,2)/2
    return seamless(peak(y))
def peak(x): return x
save('skid_asphalt',squeal(760),r=.16); save('skid_paving',squeal(640)*0.6+seamless(bp(noise(4.4),300,2200))*1.6,r=.15)
def grains(s,rate,lo,hi,dlo,dhi,p=1.6):
    n=T(s); y=np.zeros(n+4000)
    for _ in range(int(rate*s)):
        d=R.uniform(dlo,dhi); m=int(d*SR*5); f=np.exp(R.uniform(np.log(lo),np.log(hi))); a=R.power(1/p)*0+R.pareto(2.2)
        t=np.arange(m)/SR; i=R.integers(0,n); y[i:i+m]+=min(a,6)*np.exp(-t/d)*np.sin(2*np.pi*f*t+R.uniform(0,6))
    return y[:n]
save('skid_loose',seamless(rms(grains(4.4,2600,500,5200,.0006,.003),1)+rms(bp(noise(4.4),180,1500),.9)),r=.15)
rd=pink(5.4); rd=rms(bp(rd,500,1300,1),1)+rms(lp(pink(5.4),180),.55)+rms(hp(noise(5.4),2500,1),.10); save('roll_asphalt',seamless(rd*(1+.12*wander(len(rd),3,1))),r=.14)
rg=rms(grains(5.4,900,350,3800,.001,.006),1)+rms(bp(pink(5.4),120,900,1),.8); save('roll_loose',seamless(rg),r=.14)
w=pink(7.4); w=rms(bp(w,140,700,1),1)+rms(bp(noise(7.4),900,2600,1),.16); w*=1+.22*np.clip(wander(len(w),.9,1),-2,2); save('wind',seamless(w,.6),r=.14)
sc=rms(bp(noise(3.4),900,5200,1),.8); 
for f in (1180,1730,2460,3350,4100): sc+=rms(bp(noise(3.4),f*.985,f*1.015),.42)
sc*=np.clip(.55+.5*wander(len(sc),26,1),.05,2); save('scrape',seamless(sc),r=.15)

# ---- impacts
def crash(s,heavy,seed):
    n=T(s); y=np.zeros(n); th=T(.5); t=np.arange(th)/SR
    f=np.linspace(1,0,th)**2; body=np.sin(2*np.pi*np.cumsum(48+62*f*(1.3 if heavy else 1))/SR)*np.exp(-t/(.11 if heavy else .055)); put(y,body,0,1.25 if heavy else .8)
    hits=R.integers(9,15) if heavy else R.integers(3,6)
    for k in range(hits):
        at=0 if k==0 else abs(R.normal(0,.075 if heavy else .035)); g=1.0 if k==0 else R.uniform(.25,.7); m=T(.45); q=26
        fr=np.exp(R.uniform(np.log(190),np.log(4600 if heavy else 3600),q)); put(y,modes(m,fr,R.uniform(.012,.085 if heavy else .045,q)*(700/fr)**.35,R.uniform(.2,1,q)*(500/fr)**.35)*.16,at,g)
        put(y,bp(R.standard_normal(T(.16)),220,5200,1)*env(T(.16),.0006,.022)*.8,at,g)
    if heavy:
        put(y,bp(R.standard_normal(T(.5)),120,1500,1)*env(T(.5),.004,.10)*.7,.02)
        for _ in range(34): at=.05+R.exponential(.22); fr=R.uniform(2600,9000,4); put(y,modes(T(.12),fr,R.uniform(.004,.022,4),R.uniform(.3,1,4))*.07,at,R.uniform(.2,1))
    return np.tanh(y*1.5)*env(n,.0004,s*.42,1)
for i in range(3): save(f'crash_heavy_{i+1}',crash(1.7,True,i),pk=.95); save(f'crash_light_{i+1}',crash(.7,False,i),pk=.8)
g=np.zeros(T(1.3))
for _ in range(90): at=R.exponential(.20); fr=R.uniform(2300,10500,5); put(g,modes(T(.16),fr,R.uniform(.004,.03,5),R.uniform(.3,1,5))*.2,at,R.uniform(.15,1))
put(g,hp(R.standard_normal(T(.2)),2500)*env(T(.2),.0005,.03),0,.7); save('glass',g,pk=.7)
def thump(f0,f1,d,click,s=.35):
    n=T(s); t=np.arange(n)/SR; f=f1+(f0-f1)*np.exp(-t/.018); return np.sin(2*np.pi*np.cumsum(f)/SR)*env(n,.002,d)+click*bp(R.standard_normal(n),350,2400,1)*env(n,.0008,.012)
save('kerb_1',thump(150,72,.055,.55),pk=.85); save('kerb_2',thump(165,80,.045,.7),pk=.85); save('bump_1',thump(120,58,.06,.18)+.15*modes(T(.35),[410,730,1210],[.02,.015,.01],[1,.6,.4]),pk=.8); save('bump_2',thump(105,52,.07,.14),pk=.8)
save('land',thump(110,46,.11,.45,.5)+.2*modes(T(.5),[330,520,910,1480],[.05,.04,.03,.02],[1,.8,.6,.4]),pk=.9)

# ---- horns (seamless, the game fades them in and out)
def horn(fs_,res,s=1.0,buzz=.9):
    n=T(s); t=np.arange(n)/SR; y=np.zeros(n)
    for f in fs_:
        f=round(f*s)/s; ph=2*np.pi*f*t; saw=sum(np.sin(k*ph+.3*k)/k**buzz for k in range(1,int(9000/f)))
        y+=saw
    Y=np.fft.rfft(y); fr=np.fft.rfftfreq(n,1/SR); H=.18+sum(g/(1+((fr-c)/b)**2) for c,b,g in res); return np.fft.irfft(Y*H,n)
save('horn_car',horn((415,520),((520,260,.8),(2350,420,1.0),(3300,500,.7))),r=.2); save('horn_small',horn((455,),((900,300,.6),(2700,380,1.1),(3700,420,.7))),r=.2)
save('horn_bus',horn((311,370),((420,220,1.0),(1250,420,.8),(2200,500,.4)),buzz=1.05),r=.22)

# ---- doors, starter, steps, interface
def door(close):
    n=T(.55); y=np.zeros(n)
    if close:
        put(y,thump(170,88,.05,.5,.4),.035,1.0); put(y,modes(T(.4),[212,337,518,790,1240],[.05,.04,.03,.02,.012],[1,.8,.55,.35,.25])*.28,.035); put(y,bp(R.standard_normal(T(.05)),1500,6000)*env(T(.05),.0004,.004),.028,.9); put(y,bp(R.standard_normal(T(.05)),1200,5000)*env(T(.05),.0004,.003),.052,.5)
    else:
        put(y,bp(R.standard_normal(T(.05)),1400,6500)*env(T(.05),.0004,.0035),.0,1.0); put(y,bp(R.standard_normal(T(.05)),900,4200)*env(T(.05),.0004,.005),.055,.8); put(y,thump(200,120,.03,.2,.2),.06,.35)
        c=T(.32); t=np.arange(c)/SR; put(y,np.sin(2*np.pi*np.cumsum(620+90*np.sin(2*np.pi*3*t))/SR)*np.sin(np.pi*t/.32)**2*.035,.12)
    return y
save('door_open',door(False),pk=.6); save('door_close',door(True),pk=.85)
for i in range(4):
    n=T(.22); h=thump(R.uniform(150,190),95,.018,0,.22)*.5+bp(R.standard_normal(n),900,4200,1)*env(n,.0008,.009)*1.0; put(h,bp(R.standard_normal(T(.12)),1500,6000,1)*env(T(.12),.02,.03),.045,R.uniform(.08,.18)); save(f'step_hard_{i+1}',h,pk=.55)
    n=T(.26); h=thump(130,75,.03,0,.26)*.6+rms(grains(.26,1500,400,3200,.0008,.003),.5)*env(n,.008,.05); save(f'step_soft_{i+1}',h,pk=.5)
    n=T(.30); h=bp(R.standard_normal(n),1800,9000,1)*env(n,.02,.045)*(1+.6*np.sign(np.sin(np.arange(n)/SR*2*np.pi*R.uniform(50,75))))+thump(110,70,.03,0,.3)*.5; save(f'step_grass_{i+1}',h,pk=.42)
n=T(.32); save('jump',bp(R.standard_normal(n),400,2500,1)*env(n,.03,.05),pk=.3)
def blip(f0,f1,s,g): n=T(s); t=np.arange(n)/SR; return np.sin(2*np.pi*np.cumsum(np.linspace(f0,f1,n))/SR)*np.sin(np.pi*np.minimum(1,t/s))**.7*np.exp(-t/(s*.5))*g
save('ui_tap',np.concatenate([blip(1150,1500,.05,.5),np.zeros(T(.02))]),pk=.35); save('ui_back',np.concatenate([blip(900,620,.07,.5),np.zeros(T(.02))]),pk=.35)
u=np.zeros(T(.5)); put(u,blip(784,784,.14,1),0); put(u,blip(1175,1175,.3,1),.09); save('ui_ok',u,pk=.35)
k=np.zeros(T(.09)); put(k,bp(R.standard_normal(T(.03)),1800,6000)*env(T(.03),.0003,.0022),0,1); put(k,bp(R.standard_normal(T(.03)),900,3500)*env(T(.03),.0003,.003),.012,.5); save('blinker_on',k,pk=.3); save('blinker_off',lp(k,2600),pk=.22)
print('sfx', len(os.listdir(OUT)))
