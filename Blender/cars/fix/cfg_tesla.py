import numpy as np,json
from donor import cut
from gaps import *
byobject=1;midy=0.;lathe=.71;RT=.338
weights,cabin=WEIGHTS,CABIN
def tyresel(V,mn): return mn=='tyre'
def place(V,N): return V,N
MD=[(.2,.236),(.32,.238),(.98,.253),(1.02,.262),(1.40,.44)]
def split(d):
    V,N,I,L,H,S,n,m=table(d,np.array(json.load(open('/tmp/cars/w/tesla_m.json'))));c=V.mean(1);x,y,z=c.T;ax=np.abs(x);X=np.full(len(V),'x',dtype='U14')
    A=lambda a:m==a
    X[A('carpaint')]='paint';X[A('carpaint')&(n==352)]='plastic'
    b=A('BlackWash');X[b]='plastic';X[b&(n==585)]='under';X[b&((ax<.17)&(S[:,2]<.17)&((y<-2.2)|(y>2.3))|(n==1526)|(ax<.22)&(np.abs(y)<.9))]='x'
    X[A('glass')&(z>.88)]='pane';X[A('glassDark')&(z>1.0)]='pane'
    s=A('Silver');X[s]='satin';X[s&(ax<.5)]='x'
    X[A('Mirror')&(n==808)]='glassm'
    X[A('innerLightMetals')]='dark';i=A('innerLights');X[i&(n==1552)]='low';X[i&(n==128)]='drl';X[i&(n==576)]='drl';X[i&(n==2416)]='rev'
    r=A('RedLight');X[r]='red3';X[r&(n==640)]='red5'
    X[A('OrangeLights')]='amberL'
    t=A('TireRubber');X[t&(n==9216)]='tyre';X[t&((n==464)|(n==544))]='rimdark';X[A('Tire_Rims')]='rim';X[A('Tire_Rims')&((n==308)|(n==88))]='x';X[A('Breaks')]='disc'
    # rear lamp: outer third of the clear part is the turn signal
    k=X!='x';V,N,X=V[k],N[k],X[k]
    V,N,X=cut(V,N,X,X=='rev',lambda V:np.abs(V[...,0]),.60);c=V.mean(1);X[(X=='rev')&(np.abs(c[:,0])>.60)]='amberL'
    SK=lambda c,X:np.isin(X,('paint',))&(np.abs(c[:,0])>.70)&(c[:,2]>.29)&(c[:,2]<1.0)&(np.abs(c[:,1])<1.)
    V,N,X=gap(V,N,X,SK,path('yz',MD))
    f=path('yz',MD);V,N,X=cut(V,N,X,np.isin(X,('pane','satin','plastic'))&(V[...,0].min(1)>.5)&(V[...,2].min(1)>.85),f,0.)
    c=V.mean(1);D=(c[:,0]>.55)&(c[:,1]>-.953)&(f(c)<0)&(c[:,2]>.285)&(c[:,2]<1.37)&np.isin(X,('paint','satin','pane','plastic','glassm'))
    big=(np.abs(V[...,1]).max(1)<1.0);D&=big;D&=~((X=='paint')&~door(V,c));X[D]=np.char.add('d:',X[D]);
    V=V*np.array([1.849/1.86,1,1.443/1.447])
    V=wheels(V,X,RT,(.79,.79),(-1.4375,1.4375),('tyre','rim','rimdark','disc'),.235)
    return pack(V,N,X)
def door(V,c):
    return (c[:,2]<1.05)&(c[:,1]>-.945)&(V[...,2].min(1)>.29)&(V[...,0].min(1)>.73)
eye=(.37,.02,1.18);hub=((.37,-.38,.90),24.)
halfwidth=.925
budget=dict(body=20500,door=2600,glass=1500,interior=900,steer=900,body1=7000,body2=2800,wheel=2600)
plates=[((0,-2.262,.41),(0,-1,.02)),((0,2.375,.75),(0,1,.02))]
badges=[((0,-2.165,.70),(0,-1,.55),.11),((0,2.372,.93),(0,1,.25),.11)]
cabinbox=(-.15,2.6);arch=.05
blocks=[((-.60,-2.05,.22),(.60,-1.0,.62)),((-.72,-1.05,.16),(.72,1.05,.27)),((-.60,1.0,.22),(.60,2.1,.62))]
