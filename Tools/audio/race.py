"""The sounds of the street races (StreetRace.cs), calculated: doira and dutar under a bright synth.
race_beep  one of the three lights before the start; race_go the last one; race_gate driven through a gate of light;
race_won   place 1 to 3: three chords upwards and a run on the dutar; race_lost the other places: a tired line downwards.
Output: out/sfx. Copy to Game/Assets/Audio/Sfx."""
import numpy as np, os, soundfile as sf
from scipy.signal import butter, sosfilt, fftconvolve
src=open('music.py').read(); exec(src[:src.index("A=[(0,'D4',2)")])
OUT='out/sfx'; os.makedirs(OUT,exist_ok=True); R=np.random.default_rng(77)
def flt(x,f,kind='low',o=2): return sosfilt(butter(o,f,kind,fs=SR,output='sos'),x)
def field(s): return np.zeros(int(s*SR))
def at(y,x,s,g=1.0): i=int(s*SR); m=min(len(x),len(y)-i); y[i:i+m]+=x[:m]*g
def tone(f,d,fall,bright=.45):                              # a clear electric tone that a phone can play
    n=int(d*SR); t=np.arange(n)/SR; y=sum(a*np.sin(2*np.pi*f*k*t+.2*k) for k,a in((1,1),(2,bright),(3,bright*.5),(4,bright*.22)))
    return y*np.minimum(1,t/.004)*np.exp(-np.maximum(t-d*.35,0)/fall)*np.minimum(1,(d-t)/.01)
def brass(notes,d,open_=2600,hold=.5):                      # saws through a filter that opens with the stroke
    n=int(d*SR); t=np.arange(n)/SR; y=np.zeros(n)
    for s in notes:
        for det in(-.004,.0,.0047): y+=2*((hz(s)*(1+det)*t+R.random())%1)-1
    e=np.minimum(1,t/.012)*np.where(t<hold,1,np.exp(-(t-hold)/.38))*np.minimum(1,(d-t)/.02); k=np.exp(-t/.22); a=flt(y,900); b=flt(y,open_); c=flt(y,5200)
    return (a*.55+b*(.35+.45*k)+c*.25*k)*e/len(notes)
def room(y,d=.9,g=.22,lo=4200):
    m=int(d*SR); h=flt(R.standard_normal(m)*np.exp(-np.arange(m)/SR*6.0/d),lo); w=fftconvolve(y,h)[:len(y)]; return y/np.abs(y).max()+g*w/np.abs(w).max()
def done(name,y,pk,end=.03):
    y=flt(y,60,'high'); n=len(y); k=int(end*SR); y[-k:]*=np.linspace(1,0,k); k=int(.0015*SR); y[:k]*=np.linspace(0,1,k); y=y/np.abs(y).max()*pk; sf.write(f'{OUT}/{name}.wav',y.astype(np.float32),SR,subtype='PCM_16')

y=field(.42); at(y,tone(587.33,.24,.05),0,.9); at(y,tone(1174.66,.20,.04,.3),0,.35); at(y,dbum(),0,.30); done('race_beep',room(y,.4,.12),.50)

y=field(1.35); at(y,tone(1174.66,.75,.16,.35),0,.8); at(y,tone(880,.75,.16,.3),0,.45); at(y,brass(('D4','A4','D5','F#5'),1.1,3200,.35),0,.95); at(y,kick(),0,.8); at(y,clap(),0,.35)
n=int(.5*SR); u=np.arange(n)/SR; at(y,flt(R.standard_normal(n),[1400,7000],'band')*np.exp(-u/.11),0,.25); done('race_go',room(y,.8,.2),.72,.2)

y=field(.62); at(y,tone(880,.16,.05,.3),0,.55); at(y,tone(1318.5,.34,.09,.3),.075,.8); at(y,pluck(hz('A4'),.4,.5),0,.5); at(y,pluck(hz('E5'),.5,.5),.075,.55); done('race_gate',room(y,.6,.25),.32,.1)

y=field(3.6); q=.17
for i,(c,d) in enumerate(((('A#3','D4','F4','A#4'),.30),(('C4','E4','G4','C5'),.30),(('D4','F#4','A4','D5'),2.3))): at(y,brass(c,d+.35,3000,d*.75),i*2*q,1.0); at(y,bass(hz(('A#1','C2','D2')[i])*2,min(1.2,d+.2)),i*2*q,.30)
for k,g in((0,1),(1,.45),(2,1),(3,.45),(4,1.1),(7,.5),(8,.7),(10,.5),(11,.5),(12,.9)): at(y,dbum(),k*q,.38*g); at(y,dtak(),k*q+(q/2 if k%2 else 0),.20*g)
for k,(s,g) in enumerate((('D5',.8),('E5',.7),('F#5',.8),('A5',.9),('D6',1.0))): at(y,pluck(hz(s),1.5 if s=='D6' else .5,.6),4*q+.06+k*.088,.70*g); at(y,tone(hz(s),.9 if s=='D6' else .16,.22 if s=='D6' else .05,.22),4*q+.06+k*.088,.26*g)
at(y,clap(),0,.2); at(y,clap(),4*q,.32); y=room(y,1.5,.28); done('race_won',np.tanh(y/np.abs(y).max()*1.5),.78,.5)

y=field(2.6)
for k,(s,w) in enumerate((('A4',0),('G4',.24),('F4',.48),('D4',.80))): at(y,pluck(hz(s),1.6 if k==3 else .6,.42),w,.9); at(y,pluck(hz(s)*1.0017,1.6 if k==3 else .6,.36),w+.018,.5)
at(y,brass(('A#3','D4','G4'),.9,1500,.5),0,.34); at(y,brass(('D3','A3','D4','F4'),1.6,1300,.7),.80,.42); at(y,dbum(),0,.45); at(y,dbum(.8),.80,.5); done('race_lost',room(y,1.3,.28,3000),.58,.5)
