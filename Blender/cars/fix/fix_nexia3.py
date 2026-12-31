"""Nexia 3 after photos of the real car: two honeycomb grilles in bright frames, plate in the lower one, clear fog lamps, deep tail lamps, twin-spoke wheels"""
from sheet_ import *
from alloy import fit
from isl import pieces
from dtails import bowls,plain
from shapely.affinity import translate,scale
import shutil
ID='nexia3'
for e in('.fbx','_albedo.png','_mask.png','.json'): shutil.copy(f'/tmp/cars/head/{ID}{e}',f'/tmp/cars/fixed/{ID}{e}')
O,J=opencar(ID,'fixed');X=list(read(O['Body_LOD0']));sm=lambda t:np.clip(t,0,1)**2*(3-2*np.clip(t,0,1))
def push(L):
    P2,N2,uv2,c_,ao=[np.concatenate(q) for q in zip(*L.out)];C=colour(len(P2),c_,(1,0,1));C[...,0]=ao[:,None]
    for i in range(4): X[i]=np.concatenate([X[i],(B(P2),B(N2),uv2,C)[i]])
    print('  +',len(P2))
P=U(X[0]);c=P.mean(1);s=swatch(X[2]);cd=code(X[3]);x,y,z=np.abs(c[:,0]),c[:,1],c[:,2];l=pieces(P);n=np.bincount(l)[l]
fp=(cd==10)&(z>1);tail=(z<-1.80)&(x>.46)&(y>.78)&(y<1.09)&((s=='red')|(n<120)&np.isin(s,['paint','lens','reflector','chrome','gloss','lampdark','plastic']));OL={q:P[tail&(s=='red')&(c[:,0]*q>0)] for q in(-1,1)}
gr=(z>1.90)&(x<.375)&(y>.24)&(y<.80)&np.isin(s,['plastic','gloss','chrome','mesh','under','rubber'])&~fp|(z>1.55)&(z<1.75)&(x<.3)&(y>.28)&(y<.6)&(s=='plastic')&(n<15);fog=(cd==1)&(y<.45);A_=np.abs(P[...,0]).max(1);old=(z>1.90)&(A_<.372)&(P[...,1].min(1)>.232)&(P[...,1].max(1)<.798)&~fp;kill=tail|gr|fog|old;print('gone',tail.sum(),gr.sum(),fog.sum())
D=P[fp]-P[fp].reshape(-1,3).mean(0);D[...,2]=0;X[0][fp]=B(D+np.array([0,.425,2.108]));X=[a[~kill] for a in X]
# ---- skin between the head lamps
fy=PchipInterpolator([.20,.23,.26,.32,.38,.44,.50,.56,.62,.65,.68,.71,.74,.77,.80,.83],[2.044,2.076,2.095,2.099,2.097,2.093,2.088,2.081,2.069,2.060,2.049,2.037,2.022,2.009,1.991,1.956]);gx=PchipInterpolator([0,.07,.15,.22,.30,.38,.42],[0,-.005,-.011,-.019,-.030,-.044,-.056])
S=Sheet(lambda a,q:np.stack([a,q,fy(q)+gx(np.abs(a))],-1),mid=(0,.5));fold=lambda q:-.004+.012*sm((np.abs(q[...,0])-.35)/.03)+.010*sm((q[...,1]-.785)/.02)+.012*sm((.245-q[...,1])/.02)
r_=lambda p,r:Polygon(p).buffer(-r).buffer(r,quad_segs=4)
up=r_([(-.335,.782),(.335,.782),(.300,.652),(-.300,.652)],.022);lo=r_([(-.300,.560),(.300,.560),(.287,.360),(.150,.272),(-.150,.272),(-.287,.360)],.022)
def split(T,h):
    while True:
        d=np.linalg.norm(T-np.roll(T,-1,1),axis=2);i=d.argmax(1);b=d.max(1)>h
        if not b.any(): return T
        r=np.arange(len(T))[b];a,b_,c_=T[r,i[b]],T[r,(i[b]+1)%3],T[r,(i[b]+2)%3];m=(a+b_)/2;T=np.concatenate([T[~b],np.stack([a,m,c_],1),np.stack([m,b_,c_],1)])
T=split(cdt(shapely.box(-.38,.225,.38,.805).difference(up).difference(lo),[.225,.26,.32,.44,.60,.71,.805]),.10);S.add(T,fold,SW('paint',len(T)),0)
h=Pic(256,128);k=26.;u=h.x*k;v=h.y*k*.5*1.1547;d=np.full(u.shape,9.)
for ox,oy in((0,0),(.5,.866)):
    du=(u-ox+.5)%1-.5;dv=(v-oy+.866)%1.732-.866;q=np.maximum(np.abs(du),np.abs(du)*.5+np.abs(dv)*.866);d=np.minimum(d,q)
h.put(np.ones_like(u),(10,10,12),np.ones_like(u),0,.2);h.put((d-.40)/.05,(62,64,68),np.ones_like(u),.2,.5);paste('fixed',ID,(8,640),h.out())
near=lambda A,g:np.array([(lambda c:(c.x,c.y))(g.exterior.interpolate(g.exterior.project(Point(*p)))) for p in A])
for g,m in((up,60),(lo,70)):
    A=ringpts(g,m);i1=g.buffer(-.005);i2=g.buffer(-.010);b1,b2=near(A,i1),near(A,i2);S.strip(A,.002,b1,-.012,'chrome',0);S.strip(b1,-.012,b2,-.008,'chrome',0);S.strip(b2,-.008,b2,.022,'plastic',0,.8);T=split(cdt(i2,[.25,.35,.45,.56,.66,.72,.80]),.13);uv=np.stack([(T[...,0]+.34)/.68,(g.bounds[3]-T[...,1])/.34],-1);S.add(T,lambda q:np.full(q.shape[:-1],.020),atlas(uv.clip(0,1),(8,640),(256,128)),0,.85)
ov=translate(scale(Point(0,0).buffer(1,quad_segs=8),.064,.040),0,.718);T=cdt(ov.difference(ov.buffer(-.007)),[0,2]);S.add(T,lambda q:np.full(q.shape[:-1],-.008),SW('chrome',len(T)),0);T=flat(ov.buffer(-.007),.03,.012);S.add(T,lambda q:np.full(q.shape[:-1],-.005),SW('gloss',len(T)),0);A=ringpts(ov,28);S.strip(A,.02,A,-.008,'chrome',0)
T=cdt(translate(Polygon([(-.027,.016),(-.017,.016),(0,-.009),(.017,.016),(.027,.016),(.006,-.021),(-.006,-.021)]),0,.718),[0,2]);S.add(T,lambda q:np.full(q.shape[:-1],-.0085),SW('chrome',len(T)),0);push(S)
# ---- fog lamps
fz=PchipInterpolator([.34,.38,.45,.53,.60,.67,.72],[2.045,2.030,2.004,1.975,1.934,1.874,1.80]);p=Pic(128,64);X_,Y_=p.x,p.y;tri=lambda n,q:np.abs(((q*n)%1)-.5)*2;p.put(np.ones_like(X_),(230,234,238),.62+.16*tri(14,X_)+.10*tri(5,Y_),.2,.5);d=np.hypot((X_-.34)*2,Y_-.5)/.42;p.put((1-d)/.05,(240,243,246),.66+.4*np.exp(-(d/.5)**2),.15,1.);p.put((.03-np.abs(X_-.68))/.01,(80,84,90),np.ones_like(X_),.2,.3);paste('fixed',ID,(280,640),p.out())
for sd in(-1,1):
    F_=Sheet(lambda a,q:np.stack([a,q,fz(np.abs(a))+.016],-1),(.43,.31,.67,.395),sd,mid=(.55*sd,.35));g=r_([(.435*sd,.322),(.668*sd,.316),(.660*sd,.392),(.535*sd,.396),(.500*sd,.374),(.435*sd,.366)],.008);A=ringpts(g,40);F_.strip(A,.030,A,-.002,'gloss',0);b=near(A,g.buffer(-.004));F_.strip(A,-.002,b,.0,'satin',0);T=split(cdt(g.buffer(-.004),[.3,.35,.4]),.06);uv=np.stack([(.668-T[...,0]*sd)/.233,(.396-T[...,1])/.080],-1);F_.add(T,lambda q:np.full(q.shape[:-1],.001),atlas(uv.clip(0,1),(280,640),(128,64)),1,.95);push(F_)
# ---- tail lamps
pics=dict(shell=plain(224,112,(172,10,16)),top=bowls(128,64,((.70,.62,.30),),(224,20,26)),low=bowls(192,64,((.22,.5,.36),(.52,.5,.36),(.82,.5,.36)),(228,24,26)),am=bowls(96,32,((.5,.5,.5),),(232,140,40)),clear=clearcell(128,48) if 'clearcell' in globals() else plain(128,48,(220,222,226)))
tiles=dict(shell=((8,780),(224,112)),top=((240,780),(128,64)),low=((240,850),(192,64)),am=((376,780),(96,32)),clear=((440,850),(128,48)))
for k,q in pics.items(): paste('fixed',ID,tiles[k][0],q.out())
for sd in(-1,1):
    ctr=(.64*sd,.92,-2.02);d_=(-.45*sd,-.15,.87);P=U(X[0]);c=P.mean(1);k=(swatch(X[2])=='paint')&(np.abs(c-ctr).max(1)<.55);F=skin(P,k,ctr,d_,.36,.24,.0035)[3];q_=OL[sd]-np.array(ctr);pt=np.stack([q_@F[0],q_@F[1]],-1);h_=shapely.unary_union([Polygon(t).buffer(.002) for t in pt]).buffer(.008).buffer(-.009);h_=max(h_.geoms,key=lambda g:g.area) if hasattr(h_,'geoms') else h_;h_=Polygon(h_.exterior).simplify(.001)
    pg,pg2,dep,F,_=surf(P,k,ctr,d_,limit=[tuple(v) for v in h_.exterior.coords],under=.002,w=.36,h=.24,st=.0035);L=Lamp(ctr,F,dep,pg.bounds,sd);uvp=np.round(L.uv(np.array(h_.simplify(.012).exterior.coords)),2).tolist();print('  tail',sd,np.round(pg.bounds,3),uvp)
    ins=pg.buffer(-.011);w=[]
    def win(u0,v0,u1,v1,**kw):
        g=ins.intersection(Polygon(L.ab([(u0,v0),(u1,v0),(u1,v1),(u0,v1)])));g=max(g.geoms,key=lambda a:a.area) if hasattr(g,'geoms') else g;w.append(dict(poly=L.uv(np.array(g.exterior.coords)[:-1]),**kw))
    win(-.1,-.1,1.1,.40,r=.008,rim='red',frame=.003,cells=[dict(pic='top',code=3,z=.020,curve=.010,wall='red')]);win(-.1,.43,.60,.60,r=.005,rim='reflector',frame=.003,cells=[dict(pic='am',code=7,z=.018,curve=.008)]);win(.62,.43,1.1,.60,r=.005,rim='reflector',frame=.003,cells=[dict(pic='clear',code=6,z=.018,curve=.008)]);win(-.1,.63,1.1,1.1,r=.008,rim='red',frame=.003,cells=[dict(pic='low',code=3,z=.020,curve=.010,wall='red')])
    a,b,uv,CC=deep(L,pg2,dict(windows=w,tiles=tiles),*tiles['shell'],True);print('  tail tris',len(a))
    for i in range(4): X[i]=np.concatenate([X[i],(B(a),B(b),uv,CC)[i]])
X=list(tidy(X));write(O['Body_LOD0'],tuple(X));J['tris']['Body_LOD0']=len(X[0])
for q in('FL','FR','RL','RR'): print('  wheel',q,fit(O,J,q,.3159,.195,.212,.742,n=5,twin=7.,spread_=13.,w0=.030,w1=.036,hub=.062,dish=.018))
J['tyreWidth']=.195;json.dump(J,open(f'/tmp/cars/fixed/{ID}.json','w'));fbx.save(f'/tmp/cars/fixed/{ID}.fbx');print(ID,'body',len(X[0]))
