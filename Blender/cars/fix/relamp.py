"""relamp: takes the old lamp out of its hole and gives back the outline of the hole and a frame to draw a new one in"""
from sheet_ import *
from alloy import fit
from isl import pieces
from dtails import bowls,plain
import shutil
tri=lambda n,q:np.abs(((q*n)%1)-.5)*2
def start(ID,src):
    for e in('.fbx','_albedo.png','_mask.png','.json'): shutil.copy(f'{src}/{ID}{e}',f'/tmp/cars/fixed/{ID}{e}')
    O,J=opencar(ID,'fixed');return O,J,list(read(O['Body_LOD0']))
def finish(ID,O,J,X):
    X=list(tidy(X));write(O['Body_LOD0'],tuple(X));J['tris']['Body_LOD0']=len(X[0]);json.dump(J,open(f'/tmp/cars/fixed/{ID}.json','w'));fbx.save(f'/tmp/cars/fixed/{ID}.fbx');print(ID,'body',len(X[0]))
def hole(X,test,ctr,d,w=.36,h=.26,reach=.5,under=.002,close=.010):
    """test(centres,swatch,code) -> old lamp triangles. Returns body without them and Lamp + outlines"""
    P=U(X[0]);c=P.mean(1);old=test(c,np.array(swatch(X[2])),code(X[3]));k=(np.array(swatch(X[2]))=='paint')&(np.abs(c-ctr).max(1)<reach)&~old;F=skin(P,k,ctr,d,w,h,.0035)[3];q=P[old]-np.array(ctr);pt=np.stack([q@F[0],q@F[1]],-1);g=shapely.unary_union([Polygon(t).buffer(.002) for t in pt]).buffer(close).buffer(-close-.001);g=max(g.geoms,key=lambda a:a.area) if hasattr(g,'geoms') else g;g=Polygon(g.exterior).simplify(.001)
    pg,pg2,dep,F,_=surf(P,k,ctr,d,limit=[tuple(v) for v in g.exterior.coords],under=under,w=w,h=h,st=.0035);X=[a[~old] for a in X];al=np.median(X[3][...,3]);return X,Lamp(ctr,F,dep,pg.bounds,1 if ctr[0]>0 else -1),pg,pg2,old.sum(),al
def join_(X,a,b,uv,CC): return [np.concatenate([p,q]) for p,q in zip(X,(B(a),B(b),uv,CC))]
def tail(X,h,pics,tiles,spec,ID):
    X,L,pg,pg2,n,al=h;a,b,uv,CC=deep(L,pg2,dict(windows=spec,tiles=tiles),*tiles['shell'],True);CC[...,3]=al;print('  tail',L.sd,'old',n,'new',len(a),np.round(L.uv(np.array(pg.simplify(.012).exterior.coords)),2).tolist());return join_(X,a,b,uv,CC)
def head(X,h,xy,wh,code_=9):
    X,L,pg,pg2,n,al=h;bx=pg.bounds;ins=pg2.buffer(-.006);A=ringpts(pg2,70);Bi=np.array([(lambda c:(c.x,c.y))(ins.exterior.interpolate(ins.exterior.project(Point(*q)))) for q in A]);L.strip(A,.0,Bi,.002,'gloss',0);L.strip(Bi,.002,Bi,.014,'reflector',code_,.8);T=flat(ins,.045,.03);L.add(T,lambda q:np.full(q.shape[:-1],.013),atlas((lambda e:np.stack([1-e if L.F[0][0]*L.sd>0 else e,(bx[3]-T[...,1])/(bx[3]-bx[1])],-1))((T[...,0]-bx[0])/(bx[2]-bx[0])).clip(0,1),xy,wh),code_,.95);P,N,uv,cd,ao=[np.concatenate(q) for q in zip(*L.out)];C=colour(len(P),cd,(1,0,al));C[...,0]=ao[:,None];print('  head',L.sd,'old',n,'new',len(P),np.round(pg.bounds,2));return join_(X,P,N,uv,C)
def headpic(circles,orange=None,w=256,h=128):
    p=Pic(w,h);X_,Y_=p.x,p.y;t=.52+.12*tri(16,X_+.25*Y_)-.10*tri(6,Y_);p.put(np.ones_like(X_),(228,232,237),np.clip(t,.3,1.),.2,.35)
    for cx,cy,r in circles:
        d=np.hypot((X_-cx)*w/h,(Y_-cy))/r;an=np.arctan2(Y_-cy,(X_-cx)*2);p.put((1.06-d)/.03,(90,94,100),np.ones_like(X_)*.8,.3,.5);p.put((1-d)/.04,(236,240,244),np.clip(.60+.34*np.exp(-(d/.5)**2)+.03*np.sin(an*16)*(d>.35)+.20*(.5-Y_),.3,1.15),.15,.5+.5*np.exp(-(d/.5)**2));p.put((.34-d)/.05,(214,220,228),.72+.6*np.clip(.5-Y_,-.2,.3),.5,.95);p.put((.12-d)/.05,(255,255,252),np.ones_like(X_),.1,1.)
    if orange: cx,cy,r=orange;d=np.hypot((X_-cx)*w/h,Y_-cy)/r;p.put((1-d)/.06,(244,150,50),np.clip(.75+.4*np.exp(-(d/.5)**2),0,1.1),.2,.5)
    return p.out()
def circle(L,u,v,r,n=20): c=L.ab((u,v));a=np.arange(n)*2*np.pi/n;return L.uv(np.array(c)+r*np.stack([np.cos(a),np.sin(a)],1))
