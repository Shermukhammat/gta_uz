"""What the police have built into the back of their car: a moulded plastic bench with its floor tray, plastic shells behind the front seats
and steel bars on the rear windows.   python3 police.py <Assets> <id>       writes Assets/People/Police/<id>_{back,door}.bytes (KMSH; door = the bars that swing
with the left rear door) in the space of the car; they take the cabin material of the car. Any time after reardoor.py; changes no car file."""
import bpy,sys,os,json,numpy as np
H=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,H); sys.path.insert(1,H+'/../planes')
from mathutils import Vector
from PIL import Image
from doors import U,read
from parts import tree,Kit,cell
import gear
# lines of the bench (height, place along the car) from the floor in front up to behind the head rests; measured on the seat that stays under it
CAR=dict(malibu2=dict(bench=[(.335,-.625),(.44,-.632),(.512,-.640),(.545,-.668),(.552,-.72),(.545,-.82),(.535,-.90),(.537,-.945),(.565,-.975),(.64,-1.000),(.735,-1.030),(.88,-1.150),(1.02,-1.222),(1.13,-1.238),(1.190,-1.250),(1.212,-1.285),(1.212,-1.44),(1.10,-1.47)],
 wide=[.60]*13+[.56,.53,.52,.50,.50],floor=(.345,-.63,-.30,.66),shell=[(.35,-.315),(.60,-.335),(.72,-.365),(.86,-.415),(1.00,-.468),(1.05,-.465)],seats=(-.63,-.17),glass=(-.16,1.02,1.40)))
def grid(K,G,col,ao,inside):
    """a smooth sheet through rows of points; ao per point; the side that looks at 'inside'"""
    G=np.array(G,float); a=np.gradient(G,axis=0); b=np.gradient(G,axis=1); n=np.cross(a,b); n/=np.maximum(np.linalg.norm(n,axis=2,keepdims=True),1e-9); n*=np.sign((n*(np.array(inside)-G)).sum()) or 1
    for r in range(G.shape[0]-1):
        for c in range(G.shape[1]-1):
            i=[(r,c),(r,c+1),(r+1,c+1),(r+1,c)]; q=[G[k] for k in i]; m=np.mean(q,0); K.quad(q,col,[ao[k] for k in i],face=m+np.mean([n[k] for k in i],0),n=[n[k] for k in i])
def door(K,D,B,g,c):
    """the inner side of the left rear door (a flat plastic shell with a frame round the glass) and what one sees round the opening"""
    k=(B[3][:,0,3]*255//16).astype(int)==11; P=U(B[0])[k]; t=tree(P); lo,hi=P.reshape(-1,3).min(0),P.reshape(-1,3).max(0); at=lambda t,y,z: (lambda h: None if h is None else h[0])(t.ray_cast(Vector((-1.3,y,z)),Vector((1,0,0)),.72)[0])
    Y=np.arange(lo[1]+.004,hi[1],.01); Z=np.linspace(lo[2]+.022,hi[2]-.022,22); col=[]
    for z in Z:
        q=[(y,x) for y in Y if (x:=at(t,y,z)) is not None or (x:=at(g,y,z)) is not None]; gl=[y for y in Y if y>1. and at(g,y,z) is not None and -1.10<z<-.33]; q=[(y,float(np.median([v[1] for v in q if abs(v[0]-y)<.075]))) for y,x in q]; col.append((z,q[0][0]+.022,q[-1][0]-.012,(gl[0]-.0,gl[-1]-.004) if len(gl)>8 else None,np.array(q)))
    belt=1.045
    def X(e,y):                                                           # how far in: the shell is thick at the bottom and thin beside the glass
        q=e[4]; return np.interp(y,q[:,0],q[:,1])+np.interp(y,[.28,.40,.62,.90,1.00,1.05,1.40],[.070,.110,.122,.085,.055,.040,.034])
    low=[[ (X(e,y),y,e[0]) for y in np.linspace(e[1],min(belt,e[2]),9)] for e in col]; ao=np.array([[.42+.4*j/8-.18*(abs(i-10.5)>9.5) for j in range(9)] for i in range(len(col))]); grid(D,low,'plastic',ao,(.6,.7,-.7))
    for a,b in zip(col,col[1:]):                                          # the frame: above the belt, without the glass
        f=lambda e,y: (X(e,y),y,e[0])
        for (p0,p1),(q0,q1) in ([((a[3][1],a[2]),(b[3][1],b[2]))] if a[3] and b[3] else [((belt,a[2]),(belt,b[2]))]):
            if min(p1-p0,q1-q0)>.004: K_=[f(a,p0),f(b,q0),f(b,q1),f(a,p1)]; D.quad(K_,'dark',.45,face=(.6,1.1,-.7))
    E=[(X(e,e[1]),e[1],e[0]) for e in col]; T=[(X(e,e[2]),e[2],e[0]) for e in col]; side=lambda e: [(X(e,y),y,e[0]) for y in np.linspace(e[1],e[2],12)]; loop=E+side(col[-1])[1:-1]+T[::-1]+side(col[0])[::-1][1:-1]; m=np.array([-.8,.8,-.75])
    for p,q in zip(loop,loop[1:]+loop[:1]):                               # its edge, back to the sheet outside, with a rubber lip
        o=lambda p: np.array([p[0]-np.interp(p[1],[.28,.40,.62,.90,1.00,1.05,1.40],[.055,.090,.102,.068,.038,.025,.02]),p[1],p[2]])+np.array([0,1,1])*((np.array(p)-m)/np.linalg.norm(np.array(p)-m))*.012; c_=(np.array(p)+np.array(q))/2; D.quad([p,q,o(q),o(p)],'dark',(.35,.35,.2,.2),face=c_+(c_-m)*np.array([0,1,1]))
    # round the opening: from the edge of the bench to the sheet, the step at the bottom
    L=np.array(c['bench'][7:15]); w=c['wide'][0]; rows=[]
    for y in np.linspace(.335,1.025,12):
        back=min([e[0] for e in col if e[1]-.03<=y<=e[2]+.03] or [-1.1]); e=min(col,key=lambda e: abs(e[0]-back)); zb=np.interp(y,L[:,0],L[:,1]) if y>.535 else -.985; x0=-np.interp(y,[1.0,1.13,1.21],[w,.56,.52]); x1=X(e,y)-np.interp(y,[.28,.62,1.0],[.02,.07,.05]); z=back-.045; rows.append([(x0,y,zb-.02),(x0*.6+x1*.4,y,min(zb,z)*.5+.5*zb-.02),(x0*.25+x1*.75,y,z*.7+zb*.3-.01),(x1,y,z)])
    grid(K,rows,'dark',np.array([[.5,.42,.36,.3]]*12)*np.linspace(.6,1.2,12)[:,None],(-.5,.8,0))
    y,z0,z1,w=c['floor']; zz=np.linspace(-1.02,z1,7); grid(K,[[(-w+.02,y+.004,z) for z in zz],[(-w-.05,y+.008,z) for z in zz],[(-.79,.315,z) for z in zz]],'dark',np.array([[.45]*7,[.6]*7,[.5]*7]),(-.7,3,-.7))
def main(A,i):
    c=CAR[i]; M=A+'/Cars/Models/'; al,ma=(np.array(Image.open(M+'cabin_'+t+'.png').convert(m)) for t,m in(('albedo','RGB'),('mask','RGBA')))
    f=lambda *a,**k: cell(al,ma,*a,**k); cells=dict(plastic=f((.25,.255,.26),smooth=.42),dark=f((.08,.08,.085),smooth=.28),steel=f((.66,.66,.68),metal=.45,smooth=.62)); new=lambda: Kit(cells)
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=M+i+'.fbx'); B=read(bpy.data.objects['Body_LOD0']); g=tree(U(read(bpy.data.objects['Glass'])[0])); ray=lambda p,d: g.ray_cast(Vector(p),Vector(d),2)[0]
    K=new(); D=new()
    # bench: two places with a ridge between them and raised sides
    L=c['bench']; u=np.linspace(-1,1,25); G=[]; S=[]
    for k,((y,z),w) in enumerate(zip(L,c['wide'])):
        a,b=L[max(k-1,0)],L[min(k+1,len(L)-1)]; t=np.array([b[0]-a[0],b[1]-a[1]]); t/=np.linalg.norm(t); n=np.array([-t[1],t[0]])      # out of the plastic, towards the man
        deep=np.interp(k,[0,2,4,6,7.5,9,11,13,20],[0,.010,.030,.022,.006,.008,.030,.012,0]); x=abs(u)*w; cup=np.exp(-(abs(x-.305)/.20)**4); h=.016-deep*cup+.014*np.exp(-((x-w)/.05)**2)*(3<k<13)
        G.append([(s*w,y+n[0]*q,z+n[1]*q) for s,q in zip(u,h)]); S.append(.86-.30*cup*(3<k<9)-.42*(k<3)*(3-k)/3-.16*(6<k<9))
    grid(K,G,'plastic',np.clip(np.array(S),.2,1),(0,1.1,-.5))
    for s in(0,-1):                                                       # its ends, down to the floor and back
        R=[p[s] for p in G[:14]]; x=R[0][0]
        for p,q in zip(R,R[1:]): K.quad([p,q,*[(x*.985,.33,v[2]) if v[2]>-1.0 else (x*.985,v[1]-.04,v[2]-.10) for v in(q,p)]],'plastic',(.7,.7,.3,.3),face=(x*4,.6,p[2]))
    y,z0,z1,w=c['floor']; X=np.linspace(-w,w,9); Z=np.linspace(z0,z1,4); grid(K,[[(x,y+.008*(abs(x)>w-.01),z) for x in X] for z in Z],'dark',np.array([[.28+.3*(abs(x)/w)**2 for x in X] for z in Z]),(0,2,z0))
    for k in range(9): zz=z0+(k+.5)*(z1-z0)/9; K.box((-w+.05,y,zz-.006),(w-.05,y+.006,zz+.006),'dark',(.35,.5),skip='lr')             # ribs of the tray
    # shells behind the front seats
    for s in(1,-1):
        a,b=c['seats']; x=np.linspace(a,b,7)*s; L=c['shell']; grid(K,[[(q,yy,zz+.045*(abs(2*j/6-1)**4)+(.0 if r<5 else .05)) for j,q in enumerate(x)] for r,(yy,zz) in enumerate(L)],'plastic',np.array([[.30+.5*r/5]*7 for r in range(6)]),(s*.4,.7,-1.1))
    K.quad([(-.175,.345,-.345),(.175,.345,-.345),(.165,.775,-.350),(-.165,.775,-.350)],'dark',(.25,.25,.6,.6),face=(0,.6,-2)); K.quad([(-.165,.775,-.350),(.165,.775,-.350),(.165,.785,-.25),(-.165,.785,-.25)],'dark',.7,face=(0,3,-.3))
    # bars: where the glass is, a hand further in
    def bars(K,s):
        zg,y0,y1=c['glass']; rows=[]
        for z in np.arange(zg-.25,-1.05,-.088):
            H=[(y,h[0]) for y in np.arange(y0,y1,.01) if (h:=ray((s*.2,y,z),(s,0,0))) is not None]
            if len(H)<12: continue
            (a,xa),(b,xb)=H[0],H[-1]; a+=.004; b-=.006; f=lambda y: np.array([np.interp(y,[q[0] for q in H],[q[1] for q in H])-s*.032,y,z]); K.tube([f(a),f((a+b)/2),f(b)],.0075,'steel',6,.8); rows.append((a,b,f))
        for t in(.0,.36,.72,1.):
            P=[r[2](r[0]+(r[1]-r[0])*t)-np.array([s*.006,0,0]) for r in rows]; P=[P[0]+(P[0]-P[1])*.5]+P+[P[-1]+(P[-1]-P[-2])*.45]; K.tube(P,.0095 if t in(0,1) else .006,'steel',6,.75)
        return len(rows)
    n=bars(D,-1),bars(K,1)
    door(K,D,B,g,c)
    P=[]
    for x in np.linspace(-.48,.48,11):
        H=[h for y in np.arange(1.13,1.36,.012) if (h:=ray((x,y,-1.0),(0,0,-1))) is not None]
        if len(H)>5: q=[np.array(h)+np.array([0,-.030,.030]) for h in(H[0],H[len(H)//2],H[-1])]; K.tube(q,.0075,'steel',6,.8); P.append(q)
    for k in(0,1,2): K.tube([q[k]-np.array([0,.005,-.004]) for q in P],.0085,'steel',6,.75)
    os.makedirs(A+'/People/Police',exist_ok=True)
    for n_,k in(('back',K),('door',D)):
        p,n,t,cc=(np.array(v) for v in(k.P,k.N,k.T,k.C)); ok=np.linalg.norm(np.cross(p[:,1]-p[:,0],p[:,2]-p[:,0]),axis=1)>1e-8; p,n,t,cc=p[ok],n[ok],t[ok],cc[ok]
        cc=cc.copy(); cc[...,1]=cc[...,0]*.22; cc[...,3]=8/255. if n_=='back' else (11*16+8)/255.                                           # the door's number: dents and the open door take them along
        V=np.round(np.concatenate([p.reshape(-1,3),n.reshape(-1,3),t.reshape(-1,2),cc.reshape(-1,4)],1),4); q,j=np.unique(V,axis=0,return_inverse=True); j=j.reshape(-1,3)
        gear.write(f'{A}/People/Police/{i}_{n_}.bytes',[dict(p=q[:,:3],n=q[:,3:6],u=q[:,6:8],c=np.round(q[:,8:12]*255).astype('u1'),s=[('cabin',j)])]); print('POLICE',i,n_,len(j),len(q),flush=True)
if __name__=='__main__': main(sys.argv[1],sys.argv[2])
