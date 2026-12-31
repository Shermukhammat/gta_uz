"""Door panels with real parts: a cloth field let into the plastic, an armrest with switches and a pull recess, opener, map pocket.
They are drawn flat (a = metres behind the front edge, b = metres under the window, both along the door) and bent onto the door."""
import numpy as np
from shape import *
from panel import smooth_line,offset,sheet,lift,panel,well,within
def rings(B,L,steps,cell_,away):
    """bands around an outline: steps = [(outwards, height)], cell_ one or one per band"""
    P=np.stack([np.c_[offset(L,o) if o else L,np.full(len(L),0.)+(-h(offset(L,o) if o else L) if callable(h) else -h)] for o,h in steps],1);P=np.concatenate([P,P[:1]]);B.add(quads(P),spread(np.broadcast_to(cell_,(len(steps)-1,)),len(P)),away=away,crease=50)
def doorcard(B,sh,C,side,z0,z1,front,doorw):
    s=C['card'];ys=C['sill'];W=doorw(sh,C,z0,z1);Lz=z1-z0;belt=lambda z:np.array([C['belt'](q) for q in np.ravel(z)]).reshape(np.shape(z));Z=np.linspace(z1,z0,12);bz=belt(Z);dep=float(np.min(bz))-ys-.045
    v=np.array([-.004,.004,.028,.075,.12,.20,.28,.36,.44,.60]);t=np.array([-.004,.030,.044,.050,.052,.054,.054,.053,.052,.050])
    from scipy.interpolate import RegularGridInterpolator as RG
    gap=min(.022,max(0,float(np.median([W(b-.02,z)-sh.half(b-.02,z,side) for b,z in zip(bz,Z)]))));G=np.array([[W(min(max(b-q,ys),b-.02),z)-gap*np.clip(1-q/.10,0,1)-(k-.018) for q,k in zip(v,t)] for z,b in zip(Z,bz)])
    for _ in range(2): G[1:-1]=(G[:-2]+2*G[1:-1]+G[2:])/4
    X=RG((np.arange(12)/11*Lz,v),G,bounds_error=False,fill_value=None);A=Bag();a1=Lz;e=.004
    scale=lambda L:[(q[0]*a1/s['len'],*q[1:]) if front else q for q in L]
    zero=lambda x,y:np.zeros(np.shape(x));look=(a1/2,-.2,-3)
    body=np.array([(x,.012) for x in np.linspace(0,a1,9)]+[(a1,y) for y in np.linspace(-.05,-dep,7)]+[(x,-dep) for x in np.linspace(a1,0,9)[1:]]+[(0,y) for y in np.linspace(-dep,-.05,7)[1:]])
    ins=smooth_line(scale(s['field'] if front else s['field2']),5,.03);A.add(lift(sheet(body,[ins],.06),zero),s['cell'],face=look,crease=40)
    A.add(quads(np.stack([np.c_[body[:9],np.zeros(9)],np.c_[body[:9,0],np.full(9,.017),np.full(9,.045)]],1)),41,face=(a1/2,.5,-1));A.add(quads(np.stack([np.c_[body[15:24],np.zeros(9)],np.c_[body[15:24,0],np.full(9,-dep-.045),np.full(9,.022)]],1)),s['cell'],face=(a1/2,-.4,-2))
    rings(A,ins,[(0,0),(-.003,.0035),(-.007,.0035),(-.010,-.004)],[s['cell'],s['cell'],41],(a1/2,-.2,3))       # raised seam around the cloth
    if s.get('simple'): simple(A,s,ins,scale,front,a1,dep,look)
    else: armrest(A,s,ins,scale,front,a1,look,side)
    if not s.get('simple'):
        # opener: oval bezel, dark hollow, lever
        ox,oy=(s['open'] if front else s['open2']);ox*=a1/s['len'] if front else 1;q=s.get('opensize',(.064,.041));K=smooth_line([(ox-q[0]*1.05,oy-q[1]),(ox-q[0]*.78,oy+q[1]),(ox+q[0]*1.05,oy+q[1]*.96),(ox+q[0]*.80,oy-q[1])],5,.022);rings(A,K,[(0,-.004),(-.003,.010),(-.009,.0125),(-.014,.010),(-.018,-.0035)],[s['cell'],s['cell'],s['cell'],41],(ox,oy,.3));A.add(lift(sheet(offset(K,-.018),[],.05),lambda x,y:np.full(np.shape(x),.0035)),6,face=look)
        Kl=smooth_line([(ox-q[0]*.60,oy-q[1]*.46),(ox-q[0]*.44,oy+q[1]*.46),(ox+q[0]*.36,oy+q[1]*.46),(ox+q[0]*.22,oy-q[1]*.46)],4,.009);rings(A,Kl,[(0,.0),(-.001,.006),(-.004,.008)],s.get('lever',29),(ox,oy,.3));A.add(lift(sheet(offset(Kl,-.004),[],.05),lambda x,y:-.008+.05*(x-ox)),s.get('lever',29),face=look)          # opener: big frame, dark hollow, lever plate
    if front and not s.get('simple'):                   # map pocket: dark opening, the wall in front of it
        P=smooth_line([(q[0],max(q[1],-dep+.01),*q[2:]) for q in scale(s['pocket'])],4,.03);n=len(P);A.add(lift(sheet(offset(P,.013),[],.08),lambda x,y:np.full(np.shape(x),-.0015)),6,face=look);rings(A,P,[(0,-.0),(-.001,.030),(-.005,.036),(-.012,.038)],s['cell'],(*P.mean(0),.4));A.add(lift(sheet(offset(P,-.012),[],.07),lambda x,y:np.full(np.shape(x),-.038)),s['cell'],face=look)
    if s.get('tweeter') and front: pass
    for T,uv in zip(A.v,A.uv):
        p=T.reshape(-1,3);z=z1-p[:,0];y=belt(z)+p[:,1];x=X(np.c_[np.clip(p[:,0],0,a1),np.clip(-p[:,1],.004,.60)])+p[:,2];q=np.stack([side*x,np.maximum(y,ys),z],1).reshape(-1,3,3)
        if side<0: q=q[:,::-1];uv=uv[:,::-1]
        B.add(q,uv=uv,crease=44)
    print('  card',side,'front' if front else 'rear',A.tris(),'depth',round(dep,3),'length',round(a1,3))
def basis(n): r,u,n=frame(n);return np.stack([r,u,-n],1)

def armrest(A,s,ins,scale,front,a1,look,side):
    q=offset(ins,-.010);arm=smooth_line(scale(s['arm'] if front else s['arm2']),5,.035);A.add(lift(sheet(q,[],.06),lambda x,y:np.full(np.shape(x),.004)-.007*np.exp(-((y+.2)/.10)**2)),s['cloth'],face=look,crease=40)
    c=arm.mean(0);hi,lo=arm[:,1].max(),arm[:,1].min();H=lambda p:s['rise'][0]+(s['rise'][1]-s['rise'][0])*np.clip((hi-p[...,1])/(hi-lo),0,1)*np.clip(np.minimum(p[...,0]-arm[:,0].min()+.03,arm[:,0].max()+.03-p[...,0])/.10,.35,1)
    rings(A,arm,[(0,-.002),(-.004,lambda p:H(p)*.62),(-.010,lambda p:H(p)*.90),(-.018,H)],s['armcell'],(*c,.3));top=offset(arm,-.018);zt=lambda x,y:-H(np.stack([x,y],-1));holes=[]
    x0,x1=arm[:,0].min(),arm[:,0].max();mid=lambda x:float((top[:,1].max()+top[:,1].min())/2) if 0 else float(np.mean([q[1] for q in top[np.argsort(abs(top[:,0]-x))[:4]]]))
    pull=lerp(x0,x1,.70 if front else .50);m=mid(pull);w_=min(.065,(x1-x0)*.24);ph=smooth_line([(pull-w_,m-.017),(pull-w_,m+.017),(pull+w_,m+.017),(pull+w_,m-.017)],4,.015);holes=[ph]
    A.add(lift(sheet(top,holes,.05),zt),s['armcell'],face=look,crease=40);well(A,ph,zt,.020,41,s['armcell'],.003);A.add(lift(sheet(offset(ph,-.003),[],.05),lambda x,y:zt(x,y)+.020),6,face=look)
    def lay(x,y,w,h,nm,up=.0012):
        p=V3(x,y,float(zt(np.array(x),np.array(y)))-up);d=.01;gy=(float(zt(np.array(x),np.array(y+d)))-float(zt(np.array(x),np.array(y-d))))/2/d;n=unit(V3(0,gy,-1));rbox(A,p+n*-.001,(w+.008,h+.008,.006),41,.0025,basis(n),0);pic(A,p+n*.0024,n,w,h,nm)
    if s.get('winder'):
        if front: q=V3(x0-.055 if x0>.16 else .11,-.315,-.004);n=V3(0,0,-1);lathe(A,q,n,[(.026,0),(.025,.010),(.018,.014),(0,.015)],[41,35,35],20);t=unit(V3(.35,1,0));tube(A,[q+n*.018,q+n*.026+t*.050,q+n*.026+t*.105],[.0085,.0075,.0075],35,8);lathe(A,q+n*.026+t*.105,n,[(.010,-.004),(.0125,.006),(.0135,.026),(.010,.030),(0,.031)],[35]*4,14)
    elif front and side<0: x=lerp(x0,x1,.30);lay(x,mid(x),.080,.034,'windows')
    elif True: x=lerp(x0,x1,.26 if front else .24);y=mid(x);p=V3(x,y,float(zt(np.array(x),np.array(y))));rbox(A,p,(.048,.028,.006),41,.0025,None,0);rbox(A,p+V3(0,0,-.004),(.020,.017,.006),27,.002,None,0)
    if s.get('wood') and front:
        from panel import wooduv
        K=smooth_line(scale(s['wood']),4,.02);rings(A,K,[(0,-.004),(-.001,.0055),(-.003,.0075)],41,(*K.mean(0),.3));T=sheet(offset(K,-.003),[],.05);T3=lift(T,lambda x,y:np.full(np.shape(x),-.0075));f=np.cross(T3[:,1]-T3[:,0],T3[:,2]-T3[:,0])[:,2]>0;T3[f]=T3[f][:,::-1];T[f]=T[f][:,::-1];A.add(T3,uv=wooduv(T),face=look)

def simple(A,s,ins,scale,front,a1,dep,look):
    """door of a small old car: striped cloth on top, round opener cup in a plate, slim pull bar, two grooves below"""
    import shapely
    from shapely.geometry import Polygon,box as sbox
    q=offset(ins,-.010);g=Polygon(q).buffer(0);y0,y1=q[:,1].min(),q[:,1].max();h=.105;x0_,y0_,x1_,y1_=BOX[s['stripes']];t0=y1
    while t0>y0+.0005:
        for pc in getattr(g.intersection(sbox(-1,t0-h,3,t0)),'geoms',None) or [g.intersection(sbox(-1,t0-h,3,t0))]:
            if pc.area<2e-5: continue
            T=sheet(np.array(pc.exterior.coords)[:-1],[],.06);u=np.clip(T[...,0]/max(a1,1e-6),0,1);v=np.clip((t0-T[...,1])/h,0,1);A.add(lift(T,lambda x,y:np.full(np.shape(x),.004)),uv=np.stack([(x0_+1+u*(x1_-x0_-2))/1024,1-(y0_+.5+v*(y1_-y0_-1))/1024],-1),face=look,crease=40)
        t0-=h
    for y in s['grooves']: rbox(A,(a1/2,y,-.0005),(a1-.05,.0045,.003),41,.001,None,0)
    bar=s['bar'] if front else s['bar2'];xa,xb,y=[bar[0]*(a1/s['len'] if front else 1),bar[1]*(a1/s['len'] if front else 1),bar[2]];tube(A,[V3(xa,y,.004),V3(xa+.012,y,-.020),V3(xa+.045,y,-.034),V3((xa+xb)/2,y,-.037),V3(xb-.045,y,-.034),V3(xb-.012,y,-.020),V3(xb,y,.004)],[.017,.015,.0125,.0125,.0125,.015,.017],s['cell'],10)
    w=s['wind'] if front else s['wind2'];Q=V3(w[0]*(a1/s['len'] if front else 1),w[1],-.004);n=V3(0,0,-1);lathe(A,Q,n,[(.024,0),(.023,.010),(.016,.014),(0,.015)],[41,27,27],20);t=unit(V3(.18,-1,0));tube(A,[Q+n*.016,Q+n*.024+t*.045,Q+n*.024+t*.092],[.0095,.0080,.0080],27,8);lathe(A,Q+n*.024+t*.092,n,[(.010,-.004),(.0125,.006),(.0135,.024),(.010,.028),(0,.029)],[27]*4,14)
    ox,oy=(s['open'] if front else s['open2']);ox*=a1/s['len'] if front else 1                 # opener: plate, round cup, lever
    rbox(A,(ox,oy,-.002),(.122,.080,.014),s['cell'],.010,None,2);cx=ox-.018;lathe(A,V3(cx,oy,-.0095),n,[(.0345,-.001),(.0330,.0022),(.0310,.0004),(.0275,-.0062),(0,-.0072)],[41,s['cell'],6,6],26);rbox(A,(ox+.014,oy-.008,-.0135),(.070,.022,.008),27,.0035,None,1)
