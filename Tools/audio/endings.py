"""Two short pieces of music: the hero goes down, the police catch him."""
import numpy as np, sys
sys.argv=['x']
exec(open('combat.py').read().split('def clack')[0].split('for i in (1,2,3):')[0])
def tone(f,s,d,bright=.5):
    t=np.arange(T(s))/SR; y=sum(np.sin(2*np.pi*f*k*t*(1+.0004*k*k))*(bright**(k-1))/k*np.exp(-t*(1.1+.5*k)/d) for k in range(1,9)); return y*np.minimum(1,t/.006)
def mix(s,*ev):
    y=np.zeros(T(s))
    for at,x in ev: a=T(at); n=min(len(x),len(y)-a); y[a:a+n]+=x[:n]
    return y
def room(y,d=.9,g=.35):
    n=T(d); ir=np.random.default_rng(5).standard_normal(n)*np.exp(-np.arange(n)/SR*5.2/d); ir=lp(ir,3200); w=np.fft.irfft(np.fft.rfft(y,len(y)+n)*np.fft.rfft(ir,len(y)+n))[:len(y)]; w/=np.abs(w).max()+1e-9
    y=y/(np.abs(y).max()+1e-9)+g*w; f=T(.25); y[-f:]*=np.linspace(1,0,f); return y
save('down',room(mix(3.0,(0,tone(110,3,1.4)),(0,tone(164.8,3,1.2)*.8),(.05,tone(261.6,2.8,1.0)*.6),(.55,tone(103.8,2.4,1.5)),(.55,tone(155.6,2.4,1.2)*.8),(.60,tone(246.9,2.2,1.0)*.6),(1.15,tone(87.3,1.8,1.8)*1.1),(1.15,tone(130.8,1.8,1.4)*.8),(1.2,tone(207.7,1.7,1.2)*.6))),pk=.6)
save('caught',room(mix(2.6,(0,tone(98,1.2,.7,.75)),(0,tone(146.8,1.2,.7,.7)*.8),(.32,tone(98,1.2,.6,.75)),(.32,tone(146.8,1.2,.6,.7)*.8),(.64,tone(73.4,1.9,1.4,.75)*1.2),(.64,tone(110,1.9,1.4,.7)*.9),(.64,tone(155.6,1.9,1.2,.6)*.7)),.7,.28),pk=.62)
