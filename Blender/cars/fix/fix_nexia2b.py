"""Nexia 2: colour strip like all other cars, tail lamps and wheels after photos of the real car"""
from relamp import *
from PIL import Image
ID='nexia2';O,J,X=start(ID,'/tmp/cars/head')
# ---- the Nexia 2 has a colour strip of its own (cells of 24). The strip of the other cars goes to a free place in its picture; new parts use that one
SX,SY=8,940
g=np.zeros((1024,1024),bool)
for o_ in list(O):
    if o_.type=='MESH' and o_.name.startswith(('Body','Door','Wheel')):
        for q in read(o_)[2]*1024: g[int(1024-q[:,1].max()):int(1024-q[:,1].min())+1,int(q[:,0].min()):int(q[:,0].max())+1]=1
print('free place: used',g[SY:SY+32,SX:SX+672].sum(),g[796:914,0:480].sum())
for k in('albedo','mask'):
    f_=f'/tmp/cars/fixed/{ID}_{k}.png';a_=np.array(Image.open(f_));a_[SY:SY+32,SX:SX+672]=np.array(Image.open(f'/tmp/cars/tyr/Cars/Models/cobalt_{k}.png'))[992:,:672];Image.fromarray(a_).save(f_,optimize=True)
def away(uv): b=uv[...,1].max(1)<32.5/1024;uv=uv.copy();uv[b]+=np.array([SX/1024,(1024-SY-32)/1024]);return uv
MAP={0:'paint',1:'plastic',2:'plastic',3:'gloss',4:'rubber',5:'under',6:'tyre',7:'chrome',8:'chrome',9:'satin',10:'rim',11:'rimdark',13:'tyre',14:'glass',16:'trimlight',17:'trim',18:'trimlight',20:'trimlight',22:'red',23:'amber',24:'lens'}
for o_ in list(O):
    if o_.name.startswith('Wheel') and o_.name.endswith('LOD0'):
        q=[np.array(v) for v in read(o_)];m_=q[2].mean(1);b_=m_[:,1]<32.5/1024;i_=(m_[:,0]*1024//24).astype(int)
        for k,v in MAP.items(): q[2][b_&(i_==k)]=uvof(v)
        write(o_,tuple(q))
X=list(read(O['Body_LOD0']))
pics=dict(shell=plain(224,112,(172,10,16)),a=bowls(128,96,((.36,.50,.36),),(222,18,24)),am=bowls(96,48,((.5,.5,.42),),(236,146,40)),clear=bowls(96,48,((.5,.5,.42),),(228,230,232)))
tiles=dict(shell=((8,800),(224,112)),a=((240,800),(128,96)),am=((376,800),(96,48)),clear=((376,852),(96,48)))
for k,q in pics.items(): paste('fixed',ID,tiles[k][0],q.out())
for sd in(-1,1):
    t=lambda c,s,cd:(c[:,2]<-1.98)&(c[:,0]*sd>.39)&(c[:,1]>.70)&(c[:,1]<.92)&(cd!=10)&np.isin(s,['pic','gloss','lens','reflector','red','amber','lampdark'])
    h=hole(X,t,(.57*sd,.81,-2.15),(-.38*sd,-.05,.92));L=h[1];ins=h[2].buffer(-.010);w=[]
    def win(pts,**kw):
        g=ins.intersection(Polygon(L.ab(pts)));g=max(g.geoms,key=lambda a:a.area) if hasattr(g,'geoms') else g;w.append(dict(poly=L.uv(np.array(g.exterior.coords)[:-1]),r=.006,frame=.003,**kw))
    win([(-.1,-.1),(.50,-.1),(.56,1.1),(-.1,1.1)],rim='red',cells=[dict(pic='a',code=3,z=.022,curve=.012,wall='red')]);win([(.54,.10),(1.0,.10),(1.05,.48),(.56,.48)],rim='chrome',cells=[dict(pic='am',code=7,z=.022,curve=.010)]);win([(.57,.53),(1.05,.53),(1.1,.92),(.595,.92)],rim='chrome',cells=[dict(pic='clear',code=6,z=.022,curve=.010)])
    n0=len(h[0][0]);X=tail(X,h,pics,tiles,w,ID);X[2]=np.concatenate([X[2][:n0],away(X[2][n0:])])
# ---- badges: oval with the V of the game's own make
P=U(X[0]);c=P.mean(1);l=pieces(P);n=np.bincount(l)[l];w_=np.abs(P[...,0]).max(1)<.085;k=w_&((c[:,2]>2.03)&(c[:,1]>.55)&(c[:,1]<.645)&np.isin(n,[64,45,2])|(c[:,2]<-2.17)&(c[:,1]>.89)&(c[:,1]<1.0)&np.isin(n,[45,2]));print('  badges gone',k.sum());X=[a[~k] for a in X]
from shapely.affinity import translate,scale
for y0,zf,tl in((.597,lambda a,q:2.112-(q-.597)*.35,1),(.945,lambda a,q:-2.196+(q-.945)*.12,-1)):
    S=Sheet(lambda a,q:np.stack([a,q,zf(a,q)],-1),mid=(0,y0));ov=translate(scale(Point(0,0).buffer(1,quad_segs=8),.056,.034),0,y0);T=cdt(ov.difference(ov.buffer(-.007)),[0,2]);S.add(T,lambda q:np.full(q.shape[:-1],-.004),SW('chrome',len(T)),0);T=flat(ov.buffer(-.007),.03,.012);S.add(T,lambda q:np.full(q.shape[:-1],-.001),SW('gloss',len(T)),0);A=ringpts(ov,28);S.strip(A,.018,A,-.004,'chrome',0)
    T=cdt(translate(Polygon([(-.024,.014),(-.015,.014),(0,-.008),(.015,.014),(.024,.014),(.005,-.018),(-.005,-.018)]),0,y0),[0,2]);S.add(T,lambda q:np.full(q.shape[:-1],-.0045),SW('chrome',len(T)),0)
    a,b,uv,cd_,ao=[np.concatenate(q) for q in zip(*S.out)];CC=colour(len(a),cd_,(1,0,1));X=join_(X,a,b,away(uv),CC)
for q in('FL','FR','RL','RR'): fit(O,J,q,.2888,.185,.198,(.7133 if q[0]=='F' else .7056),n=8,twin=0,w0=.040,w1=.062,hub=.055,dish=.012,nuts=4)
for q in('FL','FR','RL','RR'): o_=O[f'Wheel_{q}_LOD0'];a_=list(read(o_));a_[2]=away(a_[2]);write(o_,tuple(a_))
finish(ID,O,J,X)
