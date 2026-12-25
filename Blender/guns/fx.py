"""Small pictures for flash, sparks, dust and bullet marks."""
import numpy as np, cv2
from paint import fbm, noise, step
def grid(n): a=(np.arange(n)+.5)/n*2-1; x,y=np.meshgrid(a,-a); return x,y,np.hypot(x,y),np.arctan2(y,x)
def nz(x,y,s,seed,o=4): return fbm(np.c_[x.ravel(),y.ravel(),np.full(x.size,seed*7.7)],(s,s,1),o).reshape(x.shape)
def glow(n=128):
    x,y,r,a=grid(n); edge=step(1,.82,np.maximum(np.abs(x),np.abs(y)))
    k=nz(x,y,2.2,1); rays=sum(np.clip(np.cos((a-p)*.5*0+a*0+(a-p)),0,1)**e*g for p,e,g in((.3,60,1.),(1.35,90,.8),(2.3,50,1.),(3.5,80,.85),(4.4,60,1.),(5.5,70,.9))); star=np.exp(-(r/.26)**2)*1.3+rays*np.exp(-r*2.1)*(.5+k); 
    t=(y+1)/2; w=.10+.52*np.sin(np.clip(t,0,1)**.62*np.pi)**.9*(1-t*.55); body=np.exp(-(x/np.maximum(w*(.62+.7*nz(x*1.,y*1.5,3.1,2)),.02))**2); flame=body*step(0,.07,t)*step(1,.45,t+.35*(nz(x,y,4,3)-.5))*1.25
    line=np.exp(-(x/.30)**2)*np.clip(t,0,1)**1.6*step(1,.93,t); dot=np.clip(1-r,0,1)**2.2
    top=np.hstack([star*edge,flame*edge]); bot=np.hstack([line,dot]); im=np.clip(np.vstack([top,bot]),0,1); hot=np.clip(im**.55,0,1); return np.dstack([im,im,im,np.full_like(im,1.)])*[1,1,1,1]
def mark(n=128):
    x,y,r,a=grid(n); w=nz(x,y,3.,4)-.5; w2=nz(x,y,9.,5)-.5; out=[]
    # 0 chipped stone: pale broken rim, dark hole
    R=r+w*.42+w2*.16; chip=step(.80,.62,R); hole=step(.26,.17,r+w2*.10); c=np.where(hole[...,None]>.5,.05,(.62+.30*step(.3,.75,R)+w2*.5)[...,None])*np.ones(3); up=np.clip(.5+.55*(x*-.5+y*.7),0,1); c=c*(.62+.55*up)[...,None]; out.append(np.dstack([np.clip(c,0,1),np.maximum(chip*(.55+.45*step(.9,.3,R)),hole)]))
    # 1 metal: dark hole, bright bare ring, dull halo of lost paint
    hole=step(.30,.22,r+w2*.04); ring=np.exp(-((r-.36)/.085)**2); lost=step(.72,.50,r+w*.35); c=(.30+.62*ring)[...,None]*np.ones(3)*(.55+.75*np.clip(.5+.6*(x*-.45+y*.75)*np.where(r<.40,-1,1),0,1))[...,None]; c=np.where(hole[...,None]>.5,.02,c); out.append(np.dstack([np.clip(c,0,1),np.maximum(hole,np.maximum(ring,lost*.75))]))
    # 2 hole in earth or wood
    R=r+w*.35; hole=step(.55,.12,R); out.append(np.dstack([np.full((n,n,3),1.)*(.35+.65*step(.1,.6,R))[...,None],hole*.95]))
    # 3 hole in glass with cracks
    cr=np.zeros_like(r)
    for q in range(9): p=q*2*np.pi/9+.37*np.sin(q*5.1); d=np.abs(np.sin(a-p+.18*np.sin(r*9+q)))*r; cr=np.maximum(cr,np.exp(-(d/.022)**2)*(np.cos(a-p)>0)*step(.95,.3+.3*((q*37)%7)/7,r))
    rg=np.exp(-((r-.42+w*.10)/.02)**2)*.6; hole=step(.13,.08,r); out.append(np.dstack([np.where(hole[...,None]>.5,.03,.95)*np.ones(3),np.clip(np.maximum(np.maximum(cr,rg)*.85,np.maximum(hole,np.exp(-(r/.16)**2)*.7)),0,1)]))
    return np.vstack([np.hstack([out[2],out[3]]),np.hstack([out[0],out[1]])])
def puff(n=128): x,y,r,a=grid(n); k=.6*nz(x,y,1.7,6,5)+.4*nz(x,y,5.,7,4); b=1-step(.18,.98,r+(.5-k)*.95); return np.dstack([np.full((n,n,3),1.)*(.80+.35*(k-.3))[...,None],np.clip(b*(.35+1.05*k)*step(1.,.80,r),0,1)])
def main(out):
    for name,im in(('glow',glow()),('mark',mark()),('puff',puff())): cv2.imwrite(out+f'fx_{name}.png',(np.clip(im,0,1)[:,:,[2,1,0,3]]*255+.5).astype(np.uint8))
