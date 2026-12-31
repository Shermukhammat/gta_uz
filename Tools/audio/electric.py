"""The sound of an electric car for Assets/Audio/Engine, set "ev": loops at four motor speeds, pulling (on) and braking with the motor (off).
   python3 electric.py <folder>        writes ev_on_<rpm>.wav, ev_off_<rpm>.wav, ev_start.wav, ev_stop.wav  (and a demo with --demo)
What one hears in a real one: the hum of the magnets (a multiple of the motor's turns), the whine of the one pair of gears (31 teeth on the motor)
and of the final drive, a little of the inverter, and otherwise the road. Every part is a whole multiple of the motor's turns, so a loop has no seam."""
import numpy as np, sys, os, soundfile as sf
from post import SR, band, loud, nrm
RPM=(1200,3000,6500,12000)
def loop(rpm,on,seconds=2.2):
    f0=rpm/60; turns=round(seconds*f0); n=int(round(turns/f0*SR)); t=np.arange(n)*turns/n; rng=np.random.default_rng(rpm+on)      # t in turns of the motor
    w=lambda k,a,ph=0: a*np.sin(2*np.pi*(k*t+ph)); slow=1+.10*np.sin(2*np.pi*t*round(turns/4)/turns)+.06*np.sin(2*np.pi*t*round(turns/2.6)/turns+1)
    high=np.clip((rpm-1200)/9000,0,1)                                # what is a hum in town becomes a thin whine at speed
    x =w(3,.55*(1-high)+.10)+w(6,.40*(1-.6*high))+w(9,.22)+w(12,.16+.1*high)
    x+=(w(18,.20+.14*high,.2)+w(36,.05,.4))*slow
    mesh=.34 if on else .20; x+=(w(31,mesh*(1-.55*high),.1)+w(62,.05*(1-high),.3))*(1+.12*np.sin(2*np.pi*t))             # the gears hum louder under load
    x+=w(9,.10 if on else .20,.6)*slow                                # the final drive: louder when the wheels drive the motor
    if on and rpm<4000: x+=w(24,.10,.7)+w(30,.06,.15)                 # the inverter growls a little when it pulls away
    f=min(6500,1400+rpm*.45); hum=nrm(band(rng.standard_normal(n),180,900,SR,1))*.16+nrm(band(rng.standard_normal(n),900,f,SR,1))*(.05+.05*high)
    x=nrm(x)*(.8 if on else .7)+hum*(1.0 if on else 1.25)
    x=band(x,70,9000,SR,2); return x*(.055/loud(x,SR))
def click(t,at,f,d,a): s=np.clip(t-at,0,None); return a*(t>=at)*np.exp(-s/d)*(np.sin(2*np.pi*f*s)+.6*np.sin(2*np.pi*f*2.37*s+1))
def start():
    t=np.arange(int(1.1*SR))/SR; rng=np.random.default_rng(3); x=click(t,.02,310,.012,.8)+click(t,.13,240,.016,.55)+click(t,.02,1450,.004,.25)
    k=np.clip((t-.18)/.35,0,1)*np.clip((1.05-t)/.45,0,1); ph=np.cumsum(170+120*np.clip((t-.18)/.6,0,1))/SR; x+=k*(.16*np.sin(2*np.pi*ph)+.10*np.sin(4*np.pi*ph)+.05*np.sin(6*np.pi*ph))+k*.02*band(rng.standard_normal(len(t)),300,1500,SR,1); return x
def stop():
    t=np.arange(int(.5*SR))/SR; return click(t,.02,230,.018,.7)+click(t,.02,1250,.004,.2)+click(t,.09,330,.010,.3)
def level(x,db): return x*10**(db/20)/np.sqrt(np.mean(x**2))
if __name__=='__main__':
    out=sys.argv[1]
    if '--demo' in sys.argv:                                          # like CarAudio.cs: 0 to 130 km/h, foot off, down to a stop
        T=17; t=np.arange(T*SR)/SR; v=np.interp(t,[0,.5,3,7,9,16,17],[0,0,50,100,128,0,0]); rpm=v/3.6/.33*9*9.549; load=np.interp(t,[0,.5,.7,8.9,9.1,17],[0,0,1,1,0,0]); y=np.zeros(len(t)); R=RPM
        for on in(0,1):
            lw=np.sqrt(load if on else 1-load)
            for j,r in enumerate(R):
                x=loop(r,on); L=len(x); ph=np.cumsum(np.clip(rpm/r,.4,2.2))%L; i=ph.astype(int); f=ph-i; s=x[i]*(1-f)+x[(i+1)%L]*f; lo=R[j-1] if j else 0; hi=R[j+1] if j+1<len(R) else 1e9
                w=np.where(rpm<r,(rpm-lo)/(r-lo) if j else 1.,(hi-rpm)/(hi-r) if j+1<len(R) else 1.); y+=s*np.sqrt(np.clip(w,0,1))*lw
        y*=(.42+.33*load+.30*np.clip(rpm/R[-1],0,1))*np.clip(rpm/900,0,1); sf.write(os.path.join(out,'demo_ev.wav'),(y/abs(y).max()*.8).astype(np.float32),SR); sys.exit()
    for r in RPM:
        for on in(0,1): x=loop(r,on); sf.write(os.path.join(out,f"ev_{'on' if on else 'off'}_{r:04d}.wav"),x.astype(np.float32),SR,subtype='PCM_16'); print(r,'on' if on else 'off',len(x),'peak',round(abs(x).max(),2),'seam',round(abs(x[0]-x[-1]),3),'step',round(abs(np.diff(x)).max(),3))
    sf.write(os.path.join(out,'ev_start.wav'),level(start(),-27).astype(np.float32),SR,subtype='PCM_16'); sf.write(os.path.join(out,'ev_stop.wav'),level(stop(),-28).astype(np.float32),SR,subtype='PCM_16')
