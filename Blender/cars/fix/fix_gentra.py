"""Gentra after photos of the real car: clear head lamps, grille with bars, plain rear bumper, seven-spoke wheels"""
from sheet_ import *
from alloy import fit
from isl import pieces
from mathutils.bvhtree import BVHTree
from mathutils import Vector
import shutil
ID=sys.argv[1] if len(sys.argv)>1 else 'gentra';LA=ID=='lacetti'                 # the Lacetti has the same body in reality, with a nose of its own
for e in('.fbx','_albedo.png','_mask.png','.json'): shutil.copy(f'/tmp/cars/ref/gentra0/gentra{e}',f'/tmp/cars/fixed/{ID}{e}')
O,J=opencar(ID,'fixed');J['id']=ID;X=list(read(O['Body_LOD0']));sm=lambda t:np.clip(t,0,1)**2*(3-2*np.clip(t,0,1))
def push(L):
    P2,N2,uv2,c_,ao=[np.concatenate(q) for q in zip(*L.out)];C=colour(len(P2),c_,(1,0,1));C[...,0]=ao[:,None]
    for i in range(4): X[i]=np.concatenate([X[i],(B(P2),B(N2),uv2,C)[i]])
    print('  +',len(P2))
P=U(X[0]);c=P.mean(1);s=swatch(X[2]);cd=code(X[3]);x,y,z=np.abs(c[:,0]),c[:,1],c[:,2];l=pieces(P);n=np.bincount(l)[l];T0=BVHTree.FromPolygons(P.reshape(-1,3).tolist(),np.arange(P.size//3).reshape(-1,3).tolist())
lampk=(z>1.70)&(y>.56)&(y<.775)&(x>.36)&(np.isin(s,['reflector','lampdark','amber','lens']))
gril=(z>1.88)&(x<.40)&(y>.565)&(y<.715)&(np.isin(s,['plastic','gloss','chrome','pic','reflector']))&(cd!=10)
dif=(z<-2.0)&(y<.42)&(x<.60)&(s=='plastic')
bars=(z>2.0)&(y<.36)&(x<.46)&(s=='paint')&(n<20);lip=(z>2.0)&(y<.27)&(s=='plastic')&(n==80)
slot=(z>1.95)&(x<.455)&(y>.255)&(y<.345)&(n<30)&(cd!=10);X[2][lip]=uvof('paint');OL={q:P[lampk&(c[:,0]*q>0)&np.isin(s,['reflector','lampdark','amber','lens'])] for q in(-1,1)};kill=lampk|gril|dif|slot;print('gone',lampk.sum(),gril.sum(),dif.sum(),'bars',bars.sum(),lip.sum());X=[a[~kill] for a in X]
# ---- rear bumper: closed below, with the fine groove all round
def side(yy,zz): h=T0.ray_cast(Vector((1.2,yy,zz)),Vector((-1,0,0)));return h[0].x if h[0] is not None else None
pts=[(0,-2.397),(.15,-2.392),(.30,-2.381),(.45,-2.365),(.53,-2.351),(.60,-2.330),(.655,-2.300)]
for zz in(-2.20,-2.10,-2.0,-1.90,-1.80,-1.72): pts.append((max(side(.36,zz) or 0,pts[-1][0]+.004),zz))
print('outline',np.round(pts,3).tolist());R=Outline(pts,front=-1)
prof=PchipInterpolator([.200,.212,.235,.27,.31,.334,.340,.346,.38,.405,.425],[-.045,-.022,-.004,.004,.006,.006,.001,.006,.0055,.004,-.006])
def meas(a,yy):
    p,m=R.p(np.array(a)),R.n(np.array(a));h=T0.ray_cast(Vector((p[0]+m[0]*.15,yy,p[1]+m[1]*.15)),Vector((-m[0],0,-m[1])));return .15-h[3] if h[0] is not None and h[3]<.25 else np.nan
ag=np.linspace(-R.S,R.S,81);om=np.array([meas(a,.432) for a in ag]);g_=~np.isnan(om);om=nd.gaussian_filter1d(np.interp(ag,ag[g_],om[g_]),1.2);print('  old skin',np.round([om.min(),om.max()],4));ot=PchipInterpolator(ag,om+.0008)
def rp(a,q):
    p,m=R.p(a),R.n(a);w=sm((q-.36)/.070);o=prof(np.minimum(q,.38))*(1-w)+ot(np.clip(a,-R.S,R.S))*w;return np.stack([p[...,0]+m[...,0]*o,q,p[...,1]+m[...,1]*o],-1)
E=Sheet(rp,mid=(0,.3));E.grid(np.linspace(-R.S,R.S,41),[.200,.212,.235,.27,.31,.334,.340,.346,.37,.39,.41,.432],'paint');push(E)

# ---- grille
gz=lambda a,q:np.stack([a,q,2.124-(q-.60)*.74-.17*a*a],-1);G=Sheet(gz,mid=(0,.64));op=Polygon([(-.392,.700),(.392,.700),(.350,.584),(-.350,.584)]).buffer(-.018).buffer(.018,quad_segs=4);inn=op.buffer(-.012)
def band(L,a,b,za,zb,n,k): A=ringpts(a,n);Bi=np.array([(lambda c:(c.x,c.y))(b.exterior.interpolate(b.exterior.project(Point(*p)))) for p in A]);L.strip(A,za,Bi,zb,k,0)
band(G,op,op.buffer(-.004),.004,-.008,64,'chrome');band(G,op.buffer(-.004),inn,-.008,-.004,64,'chrome');band(G,inn,inn,-.004,.045,64,'plastic');T=cdt(inn,[.58,.62,.66,.70]);G.add(T,lambda q:np.full(q.shape[:-1],.044),SW('under',len(T)),0,.6)
if LA:                                                   # wide bright bar across the middle and a thick upper edge
    for v0,v1 in((.632,.650),(.682,.699)):
        hw=float(np.interp(v0,[.584,.700],[.350,.392]))-.006;k=np.linspace(-hw,hw,15)
        for (a,za),(b,zb) in(((v1,.020),(v1-.003,-.007)),((v1-.003,-.007),(v0+.003,-.007)),((v0+.003,-.007),(v0,.020))):
            T=[];Z=[]
            for p_,q in zip(k,k[1:]): T+=[[(p_,a),(q,a),(q,b)],[(p_,a),(q,b),(p_,b)]];Z+=[[za,za,zb],[za,zb,zb]]
            T,Z=np.array(T),np.array(Z);G.add(T,lambda q:Z,SW('chrome',len(T)),0)
for v in((.598,.609,.620,.660,.671) if LA else(.608,.626,.644,.662,.680)):
    hw=float(np.interp(v,[.584,.700],[.350,.392]))-.014;k=np.linspace(-hw,hw,15)
    for (a,za),(b,zb) in(((v+.0045,.030),(v+.0045,.006)),((v+.0045,.006),(v,.001)),((v,.001),(v-.0045,.006)),((v-.0045,.006),(v-.0045,.030))):
        T=[];Z=[]
        for p,q in zip(k,k[1:]): T+=[[(p,a),(q,a),(q,b)],[(p,a),(q,b),(p,b)]];Z+=[[za,za,zb],[za,zb,zb]]
        T,Z=np.array(T),np.array(Z)+1e-6
        if abs(a-b)<1e-9: 
            P2=G.p3(T,Z);N2=np.broadcast_to(np.array([0,1. if a>v else -1.,0.]),P2.shape);G.put(P2,N2.copy(),SW('gloss',len(T)),0,.8)
        else: G.add(T,lambda q:Z,SW('gloss',len(T)),0)
ov=shapely.affinity.translate(shapely.affinity.scale(Point(0,0).buffer(1,quad_segs=8),.058,.036),0,.641 if LA else .662);T=cdt(ov.difference(ov.buffer(-.007)),[0,2]);G.add(T,lambda q:np.full(q.shape[:-1],-.014),SW('chrome',len(T)),0);T=flat(ov.buffer(-.007),.03,.012);G.add(T,lambda q:np.full(q.shape[:-1],-.011),SW('gloss',len(T)),0);A=ringpts(ov,28);G.strip(A,.02,A,-.014,'chrome',0)
vb=shapely.affinity.translate(Polygon([(-.024,.014),(-.015,.014),(0,-.008),(.015,.014),(.024,.014),(.005,-.018),(-.005,-.018)]),0,.641 if LA else .662);T=cdt(vb,[0,2]);G.add(T,lambda q:np.full(q.shape[:-1],-.0145),SW('chrome',len(T)),0);push(G)
# ---- opening below: black, three bars, the middle one bright
z0=PchipInterpolator([0,.15,.30,.38,.45,.50],[2.196,2.188,2.172,2.161,2.139,2.118]);K=Sheet(lambda a,q:np.stack([a,q,z0(np.abs(a))],-1),mid=(0,.3));a_=np.linspace(-.47,.47,15);K.grid(a_,[.235,.36],'under',0,.6,.055)
for v,k_ in((.275,'plastic'),(.298,'chrome'),(.320,'plastic')):
    for (a,za),(b,zb) in(((v+.005,.040),(v+.004,.014)),((v+.004,.014),(v,.009)),((v,.009),(v-.004,.014)),((v-.004,.014),(v-.005,.040))):
        T=[];Z=[]
        for p,q in zip(a_,a_[1:]): T+=[[(p,a),(q,a),(q,b)],[(p,a),(q,b),(p,b)]];Z+=[[za,za,zb],[za,zb,zb]]
        T,Z=np.array(T),np.array(Z);K.add(T,lambda q:Z,SW(k_,len(T)),0,.9)
push(K)
# ---- head lamps: two round reflectors on a chrome ground, small turn light at the outer end
p=Pic(256,128);X_,Y_=p.x,p.y;tri=lambda n,q:np.abs(((q*n)%1)-.5)*2;t=.52+.12*tri(16,X_+.25*Y_)-.10*tri(6,Y_);col=(228,232,237);p.put(np.ones_like(X_),col,np.clip(t,.3,1.),.2,.35)
for cx,cy,r in((.60,.50,.36),(.30,.42,.30)):
    d=np.hypot((X_-cx)*2,(Y_-cy))/r;an=np.arctan2(Y_-cy,(X_-cx)*2);p.put((1.06-d)/.03,(90,94,100),np.ones_like(X_)*.8,.3,.5);p.put((1-d)/.04,(236,240,244),np.clip(.60+.34*np.exp(-(d/.5)**2)+.03*np.sin(an*16)*(d>.35)+.20*(.5-Y_),.3,1.15),.15,.5+.5*np.exp(-(d/.5)**2));p.put((.34-d)/.05,(214,220,228),.72+.6*np.clip(.5-Y_,-.2,.3),.5,.95);p.put((.12-d)/.05,(255,255,252),np.ones_like(X_),.1,1.)
if LA: d=np.hypot((X_-.86)*2,Y_-.66)/.17;p.put((1-d)/.06,(244,150,50),np.clip(.75+.4*np.exp(-(d/.5)**2),0,1.1),.2,.5)
XY=((480,700),(256,128));paste('fixed',ID,XY[0],p.out())
for sd in(-1,1):
    ctr=(.585*sd,.665,1.97);d_=(-.50*sd,-.38,-.78);P=U(X[0]);c=P.mean(1);k=(swatch(X[2])=='paint')&(np.abs(c-ctr).max(1)<.42);F=skin(P,k,ctr,d_,.42,.22,.0035)[3];q_=OL[sd]-np.array(ctr);pt=np.stack([q_@F[0],q_@F[1]],-1);h_=shapely.unary_union([Polygon(t).buffer(.0015) for t in pt]).buffer(.006).buffer(-.0065);h_=max(h_.geoms,key=lambda g:g.area) if hasattr(h_,'geoms') else h_;h_=Polygon(h_.exterior).simplify(.001)
    pg,pg2,dep,F,_=surf(P,k,ctr,d_,limit=[tuple(v) for v in h_.exterior.coords],close=4,under=.004,w=.42,h=.22,st=.0035);print('  lamp outline',sd,np.round(pg.bounds,3),round(pg.area,4))
    v_=(OL[sd].reshape(-1,3)-ctr)
    L=Lamp(ctr,F,dep,pg.bounds,sd);bx=pg.bounds;ins=pg2.buffer(-.006);A=ringpts(pg2,70);Bi=np.array([(lambda c:(c.x,c.y))(ins.exterior.interpolate(ins.exterior.project(Point(*q)))) for q in A]);L.strip(A,.0,Bi,.002,'gloss',0);L.strip(Bi,.002,Bi,.014,'reflector',9,.8)
    T=flat(ins,.045,.03);uv=np.stack([(T[...,0]-bx[0])/(bx[2]-bx[0]),(bx[3]-T[...,1])/(bx[3]-bx[1])],-1);r_=L.F[0];uo=(r_[0]*sd>0);uv[...,0]=1-uv[...,0] if uo else uv[...,0];L.add(T,lambda q:np.full(q.shape[:-1],.013),atlas(uv.clip(0,1),*XY),9,.95);push(L)
X=list(tidy(X));write(O['Body_LOD0'],tuple(X));J['tris']['Body_LOD0']=len(X[0])
for q in('FL','FR','RL','RR'): print('  wheel',q,fit(O,J,q,.305,.195,.208,.7546+.012,**(dict(n=5,twin=0,w0=.085,w1=.062,hub=.066,dish=.012) if LA else dict(n=7,twin=0,w0=.070,w1=.060,hub=.062,dish=.014))))
J['tyreWidth']=.195
json.dump(J,open(f'/tmp/cars/fixed/{ID}.json','w'));fbx.save(f'/tmp/cars/fixed/{ID}.fbx');print(ID,'body',len(X[0]))
