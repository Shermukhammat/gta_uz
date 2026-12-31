"""Tesla: head lamps with a light band below and facets behind clear glass, tail lamps with a red ring around clear light bars, after photos of the real car"""
from relamp import *
from dtails import poly
from shapely.affinity import translate
ID='tesla';O,J,X=start(ID,'/tmp/cars/out');J_,INNER=J,('dark','gloss','satin','plastic','reflector','under','lampdark','pic','chrome','silver')
def cavity(X,ctr,d,pick,w=.45,h=.28,jump=.025,plus=False,under=.0015):
    P=U(X[0]);c=P.mean(1);s=np.array(swatch(X[2]));k=code(X[3]);ctr=np.array(ctr);old=pick(c,s,k)
    keep=(s=='paint')&(np.abs(c-ctr).max(1)<.55)&~old;pg,_,dep,F,_=surf(P,keep,ctr,d,w=w,h=h,jump=jump,under=under)
    if plus:
        q=P[old]-ctr;g=shapely.unary_union([Polygon(t).buffer(.002) for t in np.stack([q@F[0],q@F[1]],-1)]+[pg]).buffer(.012).buffer(-.014).buffer(.006,quad_segs=4).buffer(-.006);g=g.union(pg).buffer(.004).buffer(-.002);g=max(g.geoms,key=lambda a:a.area) if hasattr(g,'geoms') else g;pg,_,dep,F,_=surf(P,keep,ctr,d,w=w,h=h,limit=list(Polygon(g.exterior).simplify(.0008).exterior.coords),under=under)
    q=P-ctr;ab=np.stack([q@F[0],q@F[1]],-1);z=q@F[2];near=(np.abs(ab)<[.35,.25]).all((1,2));inside=np.zeros(len(P),bool);i=np.nonzero(near)[0];inside[i]=shapely.contains_xy(pg.buffer(.004),ab[i].reshape(-1,2)).reshape(-1,3).all(1)
    dz=np.full(len(P),9.);dz[i]=z[i].mean(1)-dep(ab[i].mean(1));gone=old|(inside&(np.abs(dz)<.16)&((s!='paint')|(dz<.02)));al=np.median(X[3][keep][...,3])
    print('  hole',np.sign(ctr[0]),np.round(pg.bounds,3),'removed',gone.sum(),dict(zip(*np.unique(s[gone],return_counts=True))));return [a[~gone] for a in X],Lamp(ctr,F,dep,pg.bounds,1 if ctr[0]>0 else -1),pg,pg.buffer(.005),gone.sum(),al
# ---------- pictures. head: x 0 = outer end, 1 = inner tip
W,H=320,200;HX,TX,BX=(8,760),(340,760),(340,904)
pics=None
for sd in(-1,1):
    X,L,pg,pg2,n,al=cavity(X,(.66*sd,.72,1.86),(-.35*sd,-.55,-.75),lambda c,s,k:(c[:,0]*sd>0)&(c[:,2]>1.3)&((k==9)|((k==11)&(c[:,1]>.55))))
    bx=pg.bounds;ins=pg2.buffer(-.009);low=ins.difference(translate(ins,0,.024)).buffer(-.002).buffer(.002);low=max(low.geoms,key=lambda g:g.area) if hasattr(low,'geoms') else low
    top=ins.difference(translate(ins,0,-.050)).difference(low.buffer(.006)).buffer(-.004).buffer(.004);top=max(top.geoms,key=lambda g:g.area) if hasattr(top,'geoms') else top
    fl=lambda q:(lambda e:np.stack([1-e if L.F[0][0]*sd>0 else e,(bx[3]-q[...,1])/(bx[3]-bx[1])],-1).clip(0,1))((q[...,0]-bx[0])/(bx[2]-bx[0]))
    if pics is None:
        p=Pic(W,H);x,y=p.x,p.y;f=np.floor(x*15+y*3.5);t=.16+.50*((f*7%5)/5.)*(.4+.6*tri(15,x+y*.233))+.30*np.exp(-((y*3%1-.2)/.12)**2);p.put(np.ones_like(x),(206,216,228),np.clip(t,.06,.95),.4,np.clip(t*1.1,0,1))
        for cx,cy,r in((.30,.45,.105),(.47,.62,.095)):
            d=np.hypot((x-cx)*W/H,y-cy)/r;p.put((1.12-d)/.05,(26,28,32),np.ones_like(x),.3,.1);p.put((1-d)/.05,(170,186,206),np.clip(.35+.9*np.exp(-(((x-cx)*W/H+.03)**2+(y-cy+.035)**2)/(r*.45)**2),0,1.2),.3,np.exp(-d*d))
        for g,col,tt,gl in((top,(226,231,238),.80+.14*(1-y),.35),(low,(250,252,255),1.,1.)): 
            poly(p,fl(np.array(g.exterior.coords)),(22,24,28),.9,0,.3,.012);poly(p,fl(np.array(g.buffer(-.0022).exterior.coords)),col,tt,gl,.2)
        pics=1;paste('fixed',ID,HX,p.out())
    A=ringpts(pg2,72);near=lambda P,g:np.array([(lambda c:(c.x,c.y))(g.exterior.interpolate(g.exterior.project(Point(*q)))) for q in P]);Bi=near(A,ins);L.strip(A,.0,Bi,.001,'gloss',0);L.strip(Bi,.001,Bi,.012,'gloss',0,.8)
    for g,cd,z in((low,11,.006),(ins.difference(low),9,.012)):
        for g_ in(g.geoms if hasattr(g,'geoms') else [g]):
            if g_.area>2e-5: T=flat(g_,.04,.028);L.add(T,lambda q,z=z:np.full(q.shape[:-1],z),atlas(fl(T),HX,(W,H)),cd,.95)
    P,N,uv,cd,ao=[np.concatenate(q) for q in zip(*L.out)];C=colour(len(P),cd,(1,0,al));C[...,0]=ao[:,None];X=join_(X,P,N,uv,C);print('  head',sd,'new',len(P))
sh=Pic(320,136);x,y=sh.x,sh.y;sh.put(np.ones_like(x),(26,12,14),.9+.2*(1-y),.1,0.);sh.m[...,1]*=0
m=lambda q:[(1-u,v) for u,v in q]
ring=[(.0,.92),(.10,.45),(.24,.20),(.45,.07),(.70,.0),(.82,.0),(.90,.16),(.925,.42),(.90,.70),(.82,.90),(.72,1.),(.40,1.),(.42,.83),(.70,.83),(.785,.72),(.83,.50),(.825,.30),(.77,.17),(.50,.22),(.30,.34),(.16,.56),(.08,.92)]
poly(sh,m(ring),(206,14,22),.86+.10*np.sin(x*200)*np.sin(y*90)+.12*(1-y),.95,.15);poly(sh,m([(.40,1.),(.415,.86),(.49,.02),(.505,.02),(.43,.86),(.42,1.)]),(10,8,9),1.,0)
poly(sh,m([(.93,.10),(1,.0),(1,.40),(.945,.50)]),(190,16,20),.9+.2*tri(12,x+y),.15,.2)
b=Pic(128,64);x,y=b.x,b.y;b.put(np.ones_like(x),(40,40,44),.7+.3*tri(18,x),.4,.05)
for y0 in(.30,.74): q=b.sd((.03,y0-.13,.97,y0+.13),.06);b.put(q/.02,(236,240,246),np.clip(.72+.30*tri(22,x)*(.5+.5*y)+.25*np.exp(-((y-y0)/.05)**2),0,1.1),.4,1.)
pics=dict(shell=sh,bars=b);tiles=dict(shell=(TX,(320,136)),bars=(BX,(128,64)))
for k,q in pics.items(): paste('fixed',ID,tiles[k][0],q.out())
for sd in(-1,1):
    h=cavity(X,(.60*sd,.91,-2.19),(-.45*sd,-.12,.88),lambda c,s,k:(c[:,0]*sd>0)&(c[:,2]<-1.3)&np.isin(k,[3,6,7,8])&(c[:,1]>.8),plus=True,under=-.001)
    w=[dict(poly=m([(.515,.27),(.765,.23),(.81,.36),(.80,.60),(.765,.76),(.465,.79)]),r=.006,rim='gloss',frame=.003,cells=[dict(pic='bars',code=7,z=.022,curve=.008,wall='gloss')]),
       dict(poly=m([(.19,.62),(.30,.42),(.475,.30),(.425,.80),(.17,.86)]),r=.006,rim='gloss',frame=.003,cells=[dict(pic='bars',code=6,z=.022,curve=.008,wall='gloss')])]
    X=tail(h[0],h,pics,tiles,w,ID)
finish(ID,O,J,X)
