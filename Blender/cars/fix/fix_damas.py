"""Damas after photos of the real car sold in Uzbekistan: grey panel between one-piece head lamps with rounded corners"""
from sheet_ import *
import shutil
ID='damas'
for e in('.fbx','_albedo.png','_mask.png','.json'): shutil.copy(f'/tmp/cars/head/{ID}{e}',f'/tmp/cars/fixed/{ID}{e}')
O,J=opencar(ID,'fixed');X=list(read(O['Body_LOD0']));sm=lambda t:np.clip(t,0,1)**2*(3-2*np.clip(t,0,1))
P=U(X[0]);c=P.mean(1);s=swatch(X[2]);cd=code(X[3]);x,y,z=np.abs(c[:,0]),c[:,1],c[:,2]
kill=(cd==1)|(z>1.60)&(y>.79)&(y<.985)&np.isin(s,['gloss','chrome','reflector','lens','lampdark'])|(z>1.60)&(y>.805)&(y<.965)&(x>.29)&(x<.685)&np.isin(s,['plastic'])
print('removed',kill.sum());X=[a[~kill] for a in X]
def push(L,cap=True):
    P2,N2,uv2,c_,ao=[np.concatenate(q) for q in zip(*L.out)];C=colour(len(P2),c_,(1,0,1));C[...,0]=ao[:,None]
    for i in range(4): X[i]=np.concatenate([X[i],(B(P2),B(N2),uv2,C)[i]])
    print('  +',len(P2))
fy=PchipInterpolator([.70,.735,.755,.77,.80,.83,.86,.89,.92,.95,.98,1.01,1.04],[1.768,1.769,1.770,1.770,1.770,1.769,1.766,1.764,1.759,1.753,1.745,1.733,1.713]);gx=PchipInterpolator([0,.12,.24,.30,.36,.42,.48,.54,.60,.66,.69,.705,.715,.72],[0,0,-.002,-.005,-.008,-.012,-.017,-.024,-.032,-.050,-.066,-.082,-.100,-.115])
pos=lambda a,q:np.stack([a,q,fy(q)+gx(np.abs(a))],-1)
S=Sheet(pos,mid=(0,.87))
# panel: low in the middle, up around the lamps
top=lambda a:.925+.066*sm((np.abs(a)-.21)/.12)-.030*sm((np.abs(a)-.62)/.085)
k=np.linspace(-.700,.700,31);pan=Polygon([(-.700,.752),(.700,.752),*[(a,float(top(a))) for a in k[::-1]]]).buffer(-.014).buffer(.014,quad_segs=3)
lamp=[Polygon([(q*.335,.822),(q*.664,.815),(q*.672,.950),(q*.345,.962)]).buffer(-.045).buffer(.045,quad_segs=5) for q in(-1,1)]
rows=[.75,.80,.87,.93,.995];rest=pan
for g in lamp: rest=rest.difference(g.buffer(.004))
T=cdt(rest,rows);T=np.concatenate([q for q in [T]]);
def split(T,h):                                         # small enough to follow the bend
    while True:
        d=np.linalg.norm(T-np.roll(T,-1,1),axis=2);i=d.argmax(1);b=(d.max(1)>h)
        if not b.any(): return T
        r=np.arange(len(T))[b];a,b_,c_=T[r,i[b]],T[r,(i[b]+1)%3],T[r,(i[b]+2)%3];m=(a+b_)/2;T=np.concatenate([T[~b],np.stack([a,m,c_],1),np.stack([m,b_,c_],1)])
T=split(T,.17);o_=np.abs(T[...,0]).max(1)>.52;T=np.concatenate([T[~o_],split(T[o_],.075)]);S.add(T,lambda q:np.full(q.shape[:-1],-.007),SW('satin',len(T)),0)
A=ringpts(pan,70);S.strip(A,.004,A,-.007,'satin',0)
for q in(-.42,-.17,.17,.42):                              # screws of the panel under the lamps
    r=Point(q,.785).buffer(.0065,quad_segs=3);T=cdt(r,[0,2]);S.add(T,lambda p:np.full(p.shape[:-1],-.0085),SW('lampdark',len(T)),0)
ov=shapely.affinity.translate(shapely.affinity.scale(Point(0,0).buffer(1,quad_segs=8),.050,.027),0,.868);ri=ov.difference(ov.buffer(-.006));T=cdt(ri,[0,2]);S.add(T,lambda q:np.full(q.shape[:-1],-.012),SW('chrome',len(T)),0);T=flat(ov.buffer(-.006),.03,.012);S.add(T,lambda q:np.full(q.shape[:-1],-.010),SW('gloss',len(T)),0);A=ringpts(ov,28);S.strip(A,-.006,A,-.012,'chrome',0)
vb=Polygon([(-.020,.880),(-.012,.880),(0,.861),(.012,.880),(.020,.880),(.004,.853),(-.004,.853)]);T=cdt(vb,[0,2]);S.add(T,lambda q:np.full(q.shape[:-1],-.0125),SW('chrome',len(T)),0);push(S)
# mesh in the open slot of the bumper
m=Pic(256,24);X_,Y_=m.x,m.y;g_=np.maximum(np.abs(((X_*42+Y_*3)%1)-.5),np.abs(((X_*42-Y_*3)%1)-.5))*2;m.put(np.ones_like(X_),(20,20,22),np.ones_like(X_),.0,.3);m.put((g_-.80)/.10,(150,152,156),np.ones_like(X_),.5,.6);paste('fixed',ID,(480,840),m.out())
M=Sheet(lambda a,q:np.stack([a,q,1.831+gx(np.abs(a))],-1),mid=(0,.42));T=[]
for a,b in zip(np.linspace(-.69,.69,13),np.linspace(-.69,.69,13)[1:]): T+=[[(a,.383),(b,.383),(b,.462)],[(a,.383),(b,.462),(a,.462)]]
T=np.array(T);M.add(T,lambda q:np.zeros(q.shape[:-1]),atlas(np.stack([(T[...,0]+.69)/1.38,(.462-T[...,1])/.079],-1),(480,840),(256,24)),0,.8);push(M)
# lamp picture: big reflector with ribs, bulb cap in the middle, small light at the outer end
p=Pic(256,128);X_,Y_=p.x,p.y;tri=lambda n,q:np.abs(((q*n)%1)-.5)*2;cx=.56;d=np.hypot((X_-cx)*2.2,(Y_-.52)*1.1);an=np.arctan2(Y_-.52,(X_-cx)*2)
t=.55+.30*np.exp(-(d/.45)**2)+.07*np.sin(an*14)*(d>.22)*(d<.95)+.10*(np.abs(X_-cx)<.30)*tri(9,X_)*(d>.25)-.16*sm((d-.75)/.3)+.10*tri(5,Y_);t=np.where(X_<.17,.62+.22*tri(26,X_)+.10*tri(9,Y_),t);t=np.where(np.abs(X_-.175)<.007,.28,t);p.put(np.ones_like(X_),(232,236,241),np.clip(t*1.08+.05,.25,1.1),.15,.35+.65*np.exp(-(d/.5)**2))
p.put((.215-d)/.03,(120,124,130),np.ones_like(X_)*.9,.3,.8);p.put((.17-d)/.05,(214,218,224),.75+.5*np.clip(.5-Y_,-.2,.3),.4,.95);p.put((.06-np.hypot((X_-cx+.02)*2.2,(Y_-.46)*1.1))/.03,(255,255,252),np.ones_like(X_),.1,1.)
XY=((480,700),(256,128));paste('fixed',ID,XY[0],p.out())
for sd,g in zip((-1,1),lamp):
    x0,y0,x1,y1=g.bounds;H=Sheet(pos,(x0,y0,x1,y1),sd,mid=((x0+x1)/2,(y0+y1)/2));sh=g.buffer(.0005)
    A=ringpts(g.buffer(.004),44);B1=ringpts(g,44);B1=np.array([(lambda c:(c.x,c.y))(g.exterior.interpolate(g.exterior.project(Point(*q)))) for q in A]);H.strip(A,-.007,B1,-.010,'gloss',0);H.strip(B1,-.010,B1,.030,'reflector',9,.75)
    T=split(flat(g,.05,.03),.06);uv=np.stack([(T[...,0]-x0)/(x1-x0) if sd<0 else (x1-T[...,0])/(x1-x0),(y1-T[...,1])/(y1-y0)],-1);z_=lambda q:.012+.022*np.exp(-(((np.abs(q[...,0])-.50)/.10)**2+((q[...,1]-.885)/.05)**2));H.add(T,z_,atlas(uv,*XY),9,.95);push(H)
P=U(X[0]);g_=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]);g_/=np.maximum(np.linalg.norm(g_,axis=1,keepdims=True),1e-12);g_*=np.sign((g_*U(X[1]).mean(1)).sum(1,keepdims=True));c=P.mean(1);k=(swatch(X[2])=='paint')&(c[:,2]<-1.35)&(c[:,1]>.42)&(c[:,1]<.70)&(g_[:,2]<-.75);X[1][k]=B(np.repeat(g_[k][:,None],3,1));print('rear panel flat',k.sum())
X=list(tidy(X));write(O['Body_LOD0'],tuple(X));J['tris']['Body_LOD0']=len(X[0]);json.dump(J,open(f'/tmp/cars/fixed/{ID}.json','w'));fbx.save(f'/tmp/cars/fixed/{ID}.fbx');print(ID,'body',len(X[0]))
