"""The sound of the two end scenes (EndScene.cs), one clip each. Real time: 0 s the clock slows down, 1.05 s the big word comes, 5.7 s it is dark.
end_down   a swell, one deep doira stroke, a warm A minor chord that sinks with the sun, four notes of a dutar.
end_caught a swell with the two clicks of handcuffs, two doira strokes, a low D minor chord, a police siren far away.
Output: out/sfx. Copy to Game/Assets/Audio/Sfx."""
import numpy as np, os, soundfile as sf
from scipy.signal import butter, sosfilt, fftconvolve
src=open('music.py').read(); exec(src[:src.index('def dbum')])
OUT='out/sfx'; os.makedirs(OUT,exist_ok=True)
BEAT,END=1.05,6.0
n=int(END*SR); t=np.arange(n)/SR; R=np.random.default_rng(31)
def flt(x,f,kind='low',o=2): return sosfilt(butter(o,f,kind,fs=SR,output='sos'),x)
def at(y,x,s,g=1.0): i=int(s*SR); m=min(len(x),n-i); y[i:i+m]+=x[:m]*g
def saw(f,det=0.0): p=(f*(1+det)*t)%1.0; return 2*p-1
def pad(notes,sink=0.0):
    """Slow saws, three to a note, through a filter that opens on the beat and closes again. sink: semitones the pitch falls until the end."""
    y=np.zeros(n)
    for s,g in notes:
        f=hz(s)*2**(-sink*np.clip((t-3.0)/3.0,0,1)**2/12)
        for d in(-.0045,.0,.0052): p=np.cumsum(f*(1+d))/SR+R.random(); y+=g*(2*(p%1)-1)/3
    e=np.where(t<BEAT,(t/BEAT)**3*.55,1.0*np.exp(-np.maximum(t-BEAT,0)/2.6)); cut=np.where(t<BEAT,250+900*(t/BEAT)**2,420+2300*np.exp(-np.maximum(t-BEAT,0)/.9))
    # a filter that moves: mix of fixed ones
    fs_=[250,420,700,1150,1900,3100]; b=[flt(y,f) for f in fs_]; k=np.interp(np.log(cut),np.log(fs_),np.arange(6)); i=np.clip(k.astype(int),0,4); w=k-i; b=np.array(b)
    return (b[i,np.arange(n)]*(1-w)+b[i+1,np.arange(n)]*w)*e
def swell(lo,hi):
    x=R.standard_normal(n); y=np.zeros(n)
    k=t<BEAT; y[k]=flt(x,[lo,hi],'band')[k]*(t[k]/BEAT)**3.2; f=int(.012*SR); i=int(BEAT*SR); y[i-f:i]*=np.linspace(1,.2,f)
    return y
def drum(f0=62,drop=95,d=.42,slap=.5):
    m=int(1.6*SR); u=np.arange(m)/SR; f=f0+drop*np.exp(-u/.022); y=np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-u/d)+.30*np.sin(2*np.pi*np.cumsum(f*1.59)/SR)*np.exp(-u/.12)+.16*np.sin(2*np.pi*np.cumsum(f*2.14)/SR)*np.exp(-u/.07)
    c=flt(R.standard_normal(m),[500,4200],'band')*np.exp(-u/.018)*slap; return np.tanh((y+c)*1.25)
def rings(d=.25):                                                       # the iron rings inside the frame of a doira
    m=int(d*2*SR); u=np.arange(m)/SR; y=sum(np.sin(2*np.pi*f*u+R.random()*6)*np.exp(-u/(d*k)) for f,k in((3850,.5),(5230,.4),(6710,.35),(7930,.3))); return y*(.55+.45*np.abs(np.sin(2*np.pi*23*u)))/4
def click(f):
    m=int(.09*SR); u=np.arange(m)/SR; return sum(np.sin(2*np.pi*f*k*u)*np.exp(-u/(.012/k**.5)) for k in(1,1.62,2.41,3.3))/3+flt(R.standard_normal(m),2500,'high')*np.exp(-u/.003)*.6
def room(y,d=2.2,g=.30,lo=2600):
    m=int(d*SR); h=flt(R.standard_normal(m)*np.exp(-np.arange(m)/SR*5.0/d),lo); w=fftconvolve(y,h)[:n]; return y/np.abs(y).max()+g*w/np.abs(w).max()
def done(name,y,pk):
    y=flt(y,28,'high'); y*=np.interp(t,[0,END-1.1,END-.02,END],[1,1,0,0]); y=y/np.abs(y).max()*pk; sf.write(f'{OUT}/{name}.wav',y.astype(np.float32),SR,subtype='PCM_16')

# down
y=np.zeros(n); d=np.zeros(n)
at(d,drum(),BEAT,1.0); at(d,rings(),BEAT,.10); at(d,drum(58,60,.36,.12),BEAT+2.05,.34); at(d,drum(56,50,.34,.08),BEAT+3.35,.20)
p=pad((('A1',.9),('A2',.8),('E3',.7),('C4',.62),('G4',.34),('B4',.26)),sink=1.0)
m=np.zeros(n)
for s,when,g in(('E4',.62,.9),('D4',1.14,.75),('C4',1.50,.85),('A3',2.38,1.0)): at(m,pluck(hz(s),2.2,.42),BEAT+when,g); at(m,pluck(hz(s)*1.0016,2.2,.36),BEAT+when+.021,g*.6)
done('end_down',room(.9*d+1.15*p/np.abs(p).max()+.34*m+.5*swell(350,2600)/3.2),.74)

# caught
R=np.random.default_rng(47)
d=np.zeros(n); at(d,drum(70,110,.30,.8),BEAT,1.0); at(d,rings(.2),BEAT,.16); at(d,drum(96,130,.12,.9),BEAT+.21,.55); at(d,rings(.12),BEAT+.21,.12)
for k in range(6): at(d,drum(54,30,.16,.05),BEAT+.77*(k+1),.34*.86**k)      # heartbeat at the pace of the lamps
c=np.zeros(n); at(c,click(2100),.60,.5); at(c,click(1750),.74,.62)
p=pad((('D2',1.0),('D3',.7),('F3',.6),('A3',.5),('C#4',.22)))
f=np.where(((t-BEAT)*1.3)%1<.5,622.,466.); f=np.convolve(f,np.ones(900)/900,'same'); w=np.sin(2*np.pi*np.cumsum(f)/SR); w=w+.35*np.sin(4*np.pi*np.cumsum(f)/SR)+.15*np.sin(6*np.pi*np.cumsum(f)/SR)
w=flt(w,1100)*np.where(t<BEAT,0,np.minimum(1,(t-BEAT)/.5))*np.exp(-np.maximum(t-BEAT-1,0)/1.9)
done('end_caught',room(.9*d+.8*c+1.0*p/np.abs(p).max()+.16*w+.45*swell(500,3800)/3.2,1.7,.26),.74)
