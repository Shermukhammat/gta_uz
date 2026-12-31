"""Nexia 1 after photos of the real car (1996 on), built on the body of the Nexia 2: new nose, head lamps, grille, bumpers, boot lid and tail lamps"""
from sheet_ import *
from isl import pieces
import dtails,shutil
ID='nexia1'
for e in('.fbx','_albedo.png','_mask.png','.json'): shutil.copy(f'/tmp/cars/head/nexia2{e}',f'/tmp/cars/fixed/{ID}{e}')
O,J=opencar(ID,'fixed');J['id']=ID;
# ---- the Nexia 2 has a colour strip of its own (cells of 24): change to the one all other cars use (cells of 32)
from PIL import Image
for k in('albedo','mask'):
    f_=f'/tmp/cars/fixed/{ID}_{k}.png';a_=np.array(Image.open(f_));a_[992:]=0;b_=np.array(Image.open(f'/tmp/cars/tyr/Cars/Models/cobalt_{k}.png'))[992:,:672];a_[992:,:672]=b_;Image.fromarray(a_).save(f_,optimize=True)
MAP={0:'paint',1:'plastic',2:'plastic',3:'gloss',4:'rubber',5:'under',6:'under',7:'chrome',8:'chrome',9:'satin',10:'rim',11:'rimdark',13:'tyre',14:'glass',16:'trimlight',17:'trim',18:'trimlight',20:'trimlight',22:'red',23:'amber',24:'lens'}
for o_ in list(O):
    if o_.name.startswith(('Body','Door_','Wheel')):
        q=[np.array(v) for v in read(o_)];m_=q[2].mean(1);b_=m_[:,1]<32.5/1024;i_=(m_[:,0]*1024//24).astype(int)
        for k,v in MAP.items():
            g_=b_&(i_==k)
            if o_.name.startswith('Wheel') and k==6: v='tyre'
            q[2][g_]=uvof(v)
        assert set(i_[b_])<=set(MAP),(o_.name,set(i_[b_])-set(MAP));write(o_,tuple(q))
X=list(read(O['Body_LOD0']));smooth=lambda t:np.clip(t,0,1)**2*(3-2*np.clip(t,0,1))
# ---- take away what the older car does not have
P=U(X[0]);l=pieces(P);hood=l[np.argmin(np.abs(P.mean(1)-(0,.80,1.5)).sum(1)+9*(swatch(X[2])!='paint'))]
X=list(clip(X,(0,1,0),.556,lambda p:(p[...,2]>1.6).all(1)));X=list(clip(X,(0,0,-1),-1.66,lambda p:(p[...,1]<.557).all(1)&(p[...,2]>1.4).all(1)));X=list(clip(X,(0,0,1),-1.72,lambda p:(p[...,1]<.80).all(1)&(p[...,2]<-1.3).all(1)))
X=list(clip(X,(0,1,0),.655,lambda p:(p[...,2]<-1.65).all(1)))
P=U(X[0]);c=P.mean(1);s=swatch(X[2]);cd=code(X[3]);l=pieces(P);x,y,z=np.abs(c[:,0]),c[:,1],c[:,2];top=np.isin(l,np.unique(l[(s=='paint')&(np.abs(c-(0,.80,1.5)).sum(1)<.25)]));body=np.isin(s,['paint'])
plate=cd==10;nose=(z>1.68)&(y>.55)&(y<.705)&np.isin(s,['gloss','plastic','pic','chrome','satin','lens','lampdark'])|(z>1.66)&(y<.556)|(z>1.78)&(y<.672)&~((z<1.80)&(x>.70)&(y>.556)&body)
kill=nose&~plate&(~top)&~np.isin(s,['tyre','under'])
backs=np.array([(l==k).sum() for k in range(l.max()+1)]);bump=(z<-1.72)&(y<.655)&(body|np.isin(s,['plastic']))&~plate;lid=(z<-2.12)&(x<.42)&(y>.68)&(y<.955)&np.isin(s,['satin','plastic','chrome'])|(z<-2.15)&(x<.40)&(y>.86)&(y<.915)&body&(backs[l]<260)|(z<-2.1)&(y>.92)&(x<.60)&np.isin(s,['satin','chrome'])
kill|=(bump|lid|((z<-2.0)&(y>.655)&(y<.67)&body&(z<-2.24)))&~plate;print('removed',kill.sum(),'hood tris kept',top.sum());X=[a[~kill] for a in X]
aP=np.median(X[3][swatch(X[2])=='paint'].reshape(-1,4),0)
def near(c,r=.25,sw=('paint',)): P=U(X[0]).mean(1);k=np.isin(swatch(X[2]),sw)&(np.abs(P-c).max(1)<r);return float(np.median(X[3][k][...,3])) if k.any() else aP[3]
al_f=None
def push(L,alpha):
    P2,N2,uv2,c_,ao=[np.concatenate(q) for q in zip(*L.out)];C=colour(len(P2),c_,(1,0,alpha));C[...,0]=ao[:,None]
    for i in range(4): X[i]=np.concatenate([X[i],(B(P2),B(N2),uv2,C)[i]])
    print('  +',len(P2));return len(P2)
# alpha of a part = the value the old car had there
A0=read(O['Body_LOD0']);Pq=U(A0[0]).mean(1);sq=swatch(A0[2])
def alpha(c,r=.12): k=(np.abs(Pq-c).max(1)<r)&(sq=='paint');v,n=np.unique(np.round(A0[3][k][...,3]*255),return_counts=True);return v[n.argmax()]/255
aF,aR,aL=alpha((0,.45,2.18)),alpha((0,.55,-2.3)),alpha((0,.93,-2.19),.05);print('parts',aF*255,aR*255,aL*255)
# ---- front bumper
C=Outline([(0,2.187),(.1,2.1845),(.2,2.177),(.3,2.166),(.4,2.150),(.5,2.119),(.58,2.080),(.64,2.034),(.69,1.982),(.73,1.924),(.76,1.862),(.780,1.80),(.7935,1.73),(.802,1.659)])
def swept(C,front,side,shelf,blend=.24):
    """front/side = [(height, offset outwards)] from the top down, same length; shelf(a) = how far the top goes inwards"""
    f,g=np.array(front,float),np.array(side,float);h=-np.r_[0,np.cumsum(np.hypot(*np.diff(f,axis=0).T))]
    F=[PchipInterpolator(h[::-1],f[::-1,i]) for i in(0,1)];G=[PchipInterpolator(h[::-1],g[::-1,i]) for i in(0,1)]
    def pos(a,q):
        w=smooth((np.abs(a)-(C.S-blend))/blend);y=F[0](q)*(1-w)+G[0](q)*w;o=F[1](q)*(1-w)+G[1](q)*w;i=np.clip((q-h[1])/(h[0]-h[1]),0,1);o=o-i*shelf(a);p=C.p(a)+C.n(a)*o[...,None];return np.stack([p[...,0],y,p[...,1]],-1)
    return pos,h,lambda y:float(np.interp(-y,-f[:,0],h))
ff=[(.561,-.034),(.557,-.026),(.547,-.010),(.532,0),(.512,.004),(.495,.004),(.45,.003),(.40,.001),(.36,-.003),(.325,-.009),(.29,-.014),(.25,-.018),(.222,-.026),(.205,-.040),(.197,-.060)]
yy=[.561,.557,.547,.532,.512,.495,.45,.40,.36,.325,.29,.25,.222,.205,.197];fs=[(v,np.interp(v,[.19,.21,.25,.30,.35,.40,.45,.50,.54,.56],[-.066,-.054,-.033,-.027,-.017,-.008,0,.006,-.010,-.021])) for v in yy]
shelfF=lambda a:.058*(1-smooth((np.abs(a)-C.ax(.60))/.20))
pos,h,hy=swept(C,ff,fs,shelfF);L=Sheet(pos,(-.5,hy(.33),.5,hy(.25)),mid=(0,hy(.45)))
def hole(x0,x1,y0,y1,r): return shapely.box(C.ax(x0),hy(y0),C.ax(x1),hy(y1)).buffer(-r).buffer(r,quad_segs=4)
slot=hole(-.315,.315,.262,.318,.018);fog=[hole(.395,.565,.262,.318,.016),hole(-.565,-.395,.262,.318,.016)]
aa=np.unique(np.r_[np.linspace(-C.S,C.S,37),0]);L.grid(aa,np.sort(h),'paint',holes=[slot,*fog])
def pit(L,g,d,wall,back,n,ao=.6,grow=.003,code=0,r2=None):
    A=ringpts(g,n);q=g.buffer(-grow);Bi=ringpts(q,n);Bi=np.array([(lambda c:(c.x,c.y))(q.exterior.interpolate(q.exterior.project(Point(*p)))) for p in A]);L.strip(A,0,A,.004,'paint' if wall=='under' else wall,code);L.strip(A,.004,Bi,d,wall,code,ao);T=flat(q,.05,.03);L.add(T,lambda p:np.full(p.shape[:-1],d),SW(back,len(T)),code,ao)
pit(L,slot,.050,'under','under',46,.5)
for t in(-.16,0,.16): L.grid([t-.005,t+.005],[hy(.262),hy(.318)],'plastic',0,.8,.016)
for g in fog:
    pit(L,g,.018,'reflector','lens',24,.55);b=g.bounds
# chrome strip all round
hs=[hy(.519),hy(.516),hy(.505),hy(.502)]
for (a,o0),(b,o1) in zip(zip(hs,(0,.0045,.0045,0)),list(zip(hs,(0,.0045,.0045,0)))[1:]):
    T=[];Z=[]
    for i in range(36): u0,u1=np.linspace(-C.S,C.S,37)[i:i+2];T+=[[(u0,a),(u1,a),(u1,b)],[(u0,a),(u1,b),(u0,b)]];Z+=[[o0,o0,o1],[o0,o1,o1]]
    T,Z=np.array(T),np.array(Z);L.add(T,lambda q:-Z,SW('chrome',len(T)),0)
push(L,aF)
# ---- nose between hood and bumper: head lamps, grille
up=np.array([(0,.676,2.031),(.19,.669,2.023),(.327,.660,2.006),(.40,.658,1.988),(.511,.661,1.940),(.62,.677,1.886),(.662,.679,1.832),(.698,.677,1.783),(.722,.670,1.735),(.736,.660,1.665)]);ua=np.r_[C.ax(up[:8,0]),C.ax(.722)+.060,C.S*1.0];U_=[PchipInterpolator(ua,up[:,i]) for i in range(3)]
Hn=.110
def nose(a,q):
    m=np.abs(a);t=q/Hn;u=np.stack([U_[i](np.clip(m,0,C.S)) for i in range(3)],-1);u[...,0]*=np.where(a<0,-1,1);e=C.p(a)-C.n(a)*(ff[0][1]*-1+shelfF(a)-.004+.012*(m>9))[...,None];b=np.stack([e[...,0],np.full(m.shape,.557),e[...,1]],-1);w=t[...,None];p=b*(1-w)+u*w;bul=.010*np.sin(np.pi*np.clip(t,0,1));n=C.n(a);p[...,0]+=n[...,0]*bul;p[...,2]+=n[...,1]*bul;return p
G=Sheet(nose,(-.3,0,.3,Hn),mid=(0,.05));xi=C.ax(.300);gr=Polygon([(-C.ax(.262),.094),(C.ax(.262),.094),(C.ax(.225),.020),(-C.ax(.225),.020)]).buffer(-.010).buffer(.010,quad_segs=4)
G.grid(np.linspace(-xi,xi,19),np.linspace(0,Hn,6),'paint',holes=[gr]);pit(G,gr,.040,'gloss','under',50,.6)
for v in(.034,.048,.062,.076):
    for (a,za),(b,zb) in zip([(v+.003,.012),(v,.008),(v-.003,.012)],[(v,.008),(v-.003,.012),(v-.004,.034)]):
        lim=lambda q:C.ax(.225)+(C.ax(.262)-C.ax(.225))*(q-.02)/.074-.004;k=np.linspace(-1,1,17);T=[];Z=[]
        for i in range(16): p,q_=k[i],k[i+1];T+=[[(p*lim(a),a),(q_*lim(a),a),(q_*lim(b),b)],[(p*lim(a),a),(q_*lim(b),b),(p*lim(b),b)]];Z+=[[za,za,zb],[za,zb,zb]]
        T,Z=np.array(T),np.array(Z);G.add(T,lambda q:Z,SW('plastic',len(T)),0,.9)
for t in(-.085,.085): G.grid([t-.006,t+.006],[.021,.055,.093],'plastic',0,1.,.006)
a_=C.ax(.742)+.050
for q in(-1,1): G.grid(np.sort(np.linspace(a_,C.S,6)*q),np.linspace(0,Hn,6),'paint',0,1.,.004)
push(G,aF)
# badge: the car's own round one from the Nexia 2 stays away; a small chrome oval
W=Sheet(nose,(-.05,.03,.05,.08),mid=(0,.057));ov=Point(0,0).buffer(1,quad_segs=8);ov=shapely.affinity.translate(shapely.affinity.scale(ov,.044,.026),0,.057);ring=ov.difference(ov.buffer(-.006));T=cdt(ring,[0,.2]);W.add(T,lambda q:np.full(q.shape[:-1],-.002),SW('chrome',len(T)),0);T=flat(ov.buffer(-.006),.03,.012);W.add(T,lambda q:np.zeros(q.shape[:-1]),SW('gloss',len(T)),0);A=ringpts(ov,28);W.strip(A,.010,A,-.002,'chrome',0)
y_=ov.bounds;vb=Polygon([(-.018,.068),(-.011,.068),(0,.051),(.011,.068),(.018,.068),(.003,.044),(-.003,.044)]);T=cdt(vb,[0,.2]);W.add(T,lambda q:np.full(q.shape[:-1],-.003),SW('chrome',len(T)),0);push(W,aF)
# lamps
p=Pic(256,128);X_,Y_=p.x,p.y;tri=lambda n,q:np.abs(((q*n)%1)-.5)*2;d=np.hypot((X_-.46)*2,(Y_-.52)*1.15);t=.50+.34*np.exp(-(d/.42)**2)+.20*tri(22,X_)-.12*tri(7,Y_)*(np.abs(X_-.46)>.2);t=np.where(np.abs(X_-.80)<.006,.25,t);t=t-.30*np.exp(-((Y_-.02)/.05)**2);p.put(np.ones_like(X_),(236,239,243),np.clip(t*1.12+.06,.3,1.1),.12,.35+.65*np.exp(-(d/.5)**2));dd=np.hypot((X_-.46)*2,Y_-.54);p.put((.20-dd)/.05,(200,204,209),.80+.25*(dd/.2),.3,.9);p.put((.085-dd)/.02,(255,255,250),np.ones_like(X_),.1,1.)
q=Pic(96,128);X_,Y_=q.x,q.y;q.put(np.ones_like(X_),(232,206,176),.62+.22*tri(12,X_)+.12*tri(16,Y_),.3,.7);q.put((.17-np.hypot((X_-.5)*.75,Y_-.5))/.05,(236,150,60),np.ones_like(X_),.2,1.)
tiles=dict(head=((480,812),(256,128)),turn=((744,812),(96,128)))
for k,v in(('head',p),('turn',q)): paste('fixed',ID,tiles[k][0],v.out())
for sd in(-1,1):
    a0,a1=C.ax(.300),C.ax(.742)+.055;bx=(-a1,.0,-a0,Hn) if sd<0 else (a0,.0,a1,Hn);H=Sheet(nose,bx,sd)      # u from the outer end
    sh=Polygon(H.ab([(.0,.0),(1,.0),(1,1),(0,1)]));w=[dict(poly=[(.350,.03),(.994,.03),(.990,.965),(.315,.965)],r=.006,rim='gloss',frame=.003,cells=[dict(pic='head',code=9,z=.012,curve=.010,wall='reflector')]),dict(poly=[(.010,.03),(.342,.03),(.307,.965),(.010,.965)],r=.006,rim='gloss',frame=.003,cells=[dict(pic='turn',code=7,z=.008,curve=.008,wall='reflector')])]
    P2,N2,uv2,CC=deep(H,sh,dict(windows=w,tiles=tiles),*tiles['head'],True);e=(CC[:,0,2]*255//16)==3;k=e&(np.abs(uv2-uvof('red')).max((1,2))>1e-6);CC[k,:,2]=8/255;uv2[k]=uvof('gloss');CC[...,3]=aF
    for i in range(4): X[i]=np.concatenate([X[i],(B(P2),B(N2),uv2,CC)[i]])
    print('  lamp',sd,len(P2))
# ---- rear bumper
R=Outline([(0,-2.325),(.1,-2.324),(.2,-2.320),(.3,-2.313),(.4,-2.304),(.5,-2.292),(.6,-2.272),(.66,-2.250),(.705,-2.222),(.74,-2.176),(.766,-2.10),(.784,-2.01),(.796,-1.90),(.803,-1.80),(.8065,-1.719)],front=-1)
rf=[(.662,-.050),(.657,-.030),(.648,-.012),(.632,-.002),(.612,.002),(.595,.002),(.55,.001),(.50,0),(.45,-.003),(.41,-.007),(.375,-.012),(.345,-.018),(.325,-.030),(.315,-.055)]
rs=[(v,np.interp(v,[.30,.35,.40,.45,.50,.55,.60,.64,.66],[-.090,-.067,-.048,-.031,-.015,-.003,.002,-.001,-.012])) for v,_ in rf]
shelfR=lambda a:.045*(1-smooth((np.abs(a)-R.ax(.70))/.20));posr,hr,hyr=swept(R,rf,rs,shelfR);E=Sheet(posr,mid=(0,hyr(.5)))
pl=shapely.box(-.285,hyr(.427),.285,hyr(.567)).buffer(-.012).buffer(.012,quad_segs=4);E.grid(np.linspace(-R.S,R.S,37),np.sort(hr),'paint',holes=[pl]);pit(E,pl,.022,'paint','paint',40,.85)
hs=[hyr(.605),hyr(.602),hyr(.590),hyr(.587)]
for (a,o0),(b,o1) in zip(zip(hs,(0,.0045,.0045,0)),list(zip(hs,(0,.0045,.0045,0)))[1:]):
    T=[];Z=[]
    for i in range(36): u0,u1=np.linspace(-R.S,R.S,37)[i:i+2];T+=[[(u0,a),(u1,a),(u1,b)],[(u0,a),(u1,b),(u0,b)]];Z+=[[o0,o0,o1],[o0,o1,o1]]
    T,Z=np.array(T),np.array(Z);E.add(T,lambda q:-Z,SW('chrome',len(T)),0)
push(E,aR)
# plate from the lid into the bumper
P=U(X[0]);cd=code(X[3]);g=(cd==10)&(P.mean(1)[:,2]<0);Q=P[g];m=(Q.min((0,1))+Q.max((0,1)))/2;t=np.array([0,.497,-2.312]);rot=Q-m;s_=np.sign(rot[...,1]);Q=np.stack([rot[...,0],rot[...,1],np.zeros(rot.shape[:-1])],-1)+t;X[0][g]=B(Q);print('  plate',g.sum(),m)
for i in range(4): X[i]=X[i].copy()
# ---- lid: smooth panel over the hollow for the plate
cx=np.unique(np.r_[np.linspace(-.35,.35,9),np.linspace(.35,.44,6),-np.linspace(.35,.44,6)]);prof=[(.957,-2.172),(.945,-2.181),(.92,-2.192),(.87,-2.203),(.82,-2.212),(.77,-2.2195),(.72,-2.232),(.685,-2.238),(.672,-2.225)];ed=PchipInterpolator([-.96,-.95,-.90,-.85,-.80,-.75,-.72,-.70,-.67],[-2.158,-2.161,-2.171,-2.181,-2.187,-2.188,-2.232,-2.247,-2.24]);py=PchipInterpolator([-a for a,_ in prof],[b for _,b in prof])
Wq=lambda q:np.interp(q,[.67,.70,.905,.93],[.388,.390,.452,.47])/.44
def lidpos(a,q): return np.stack([a*Wq(q),q,(py(-q)+.012*(np.abs(a)/.42)**2)*(1-smooth((np.abs(a)-.35)/.08))+(ed(-q)+.004)*smooth((np.abs(a)-.35)/.08)],-1)
Lk=Sheet(lidpos,mid=(0,.8));Lk.grid(cx,[v for v,_ in prof][::-1],'paint');push(Lk,aL)
Lb=Sheet(lidpos,mid=(0,.8))
hb=shapely.LineString([(-.20,.842),(-.10,.852),(0,.855),(.10,.852),(.20,.842)]).buffer(.0065,quad_segs=3);T=cdt(hb,[0,2]);Lb.add(T,lambda q:np.full(q.shape[:-1],-.007),SW('chrome',len(T)),0);A=ringpts(hb,40);Lb.strip(A,.004,A,-.007,'chrome',0)
ov2=shapely.affinity.translate(shapely.affinity.scale(Point(0,0).buffer(1,quad_segs=8),.040,.024),0,.905);T=cdt(ov2.difference(ov2.buffer(-.006)),[0,2]);Lb.add(T,lambda q:np.full(q.shape[:-1],-.004),SW('chrome',len(T)),0);A=ringpts(ov2,24);Lb.strip(A,.003,A,-.004,'chrome',0);T=cdt(shapely.affinity.translate(vb,0,.848),[0,2]);Lb.add(T,lambda q:np.full(q.shape[:-1],-.004),SW('chrome',len(T)),0);push(Lb,aL)
# ---- tail lamps in the hole of the old ones
pics,spec=dtails.nexia1();spec['tiles']=dict(shell=((8,800),(224,112)),am=((240,800),(96,48)),clear=((344,800),(128,48)),a=((240,856),(192,64)))
for k,q in pics.items(): paste('fixed',ID,spec['tiles'][k][0],q.out())
for sd in(-1,1):
    ctr=(.57*sd,.81,-2.17);d_=(-.3*-sd*-1,0,1-.3*.4);P=U(X[0]);c=P.mean(1);s=swatch(X[2]);cd=code(X[3]);old=((s=='pic')&(cd!=10)|np.isin(s,['gloss','lampdark']))&(c[:,2]<-1.95)&(c[:,0]*sd>.36)&(c[:,1]>.69)&(c[:,1]<.93)
    k=~old&(s=='paint')&(np.abs(c-ctr).max(1)<.55);pg,pg2,dep,F,_=surf(P,k,ctr,d_,close=4,under=.002,w=.40,h=.22,st=.0035);print('  tail outline',sd,np.round(pg.bounds,3),'old',old.sum())
    L=Lamp(ctr,F,dep,pg.bounds,sd);n,N,uv,CC=deep(L,pg2,spec,*spec['tiles']['shell'],True);CC[...,3]=aL
    for i in range(4): X[i]=np.concatenate([X[i][~old],(B(n),B(N),uv,CC)[i]])
X=list(tidy(X));write(O['Body_LOD0'],tuple(X));J['tris']['Body_LOD0']=len(X[0]);J['boundsMin']['z']=-2.33;json.dump(J,open(f'/tmp/cars/fixed/{ID}.json','w'));fbx.save(f'/tmp/cars/fixed/{ID}.fbx');print(ID,'body',len(X[0]))
