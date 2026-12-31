"""Roof lining, pillars and window frames with clean edges. The cabin is seen from its middle on a flat map (the distance from the centre of the map
is the angle from straight up), the edges of the glass are read there, smoothed as lines, and the lining is cut along them."""
import numpy as np, math, cv2
from scipy import ndimage as nd
from scipy.spatial import cKDTree
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
from shape import *
RES=.4;FAR=118
def dirs(p):
    p=np.asarray(p,float);t=np.hypot(p[...,0],p[...,1]);a=np.radians(t);k=np.sin(a)/np.maximum(t,1e-9);return np.stack([p[...,0]*k,np.cos(a),p[...,1]*k],-1)
def resample(L,step):
    L=np.concatenate([L,L[:1]]);s=np.r_[0,np.cumsum(np.hypot(*np.diff(L,axis=0).T))];n=max(8,int(round(s[-1]/step)));t=np.arange(n)/n*s[-1];return np.stack([np.interp(t,s,L[:,k]) for k in(0,1)],1)
def corners(L,step,tol=.35):
    """few points where the line is straight, more where it bends"""
    q=cv2.approxPolyDP(L.astype('float32').reshape(-1,1,2),tol,True)[:,0].astype(float);out=[]
    for a,b in zip(q,np.roll(q,-1,0)): n=max(1,int(math.ceil(np.hypot(*(b-a))/step)));out+=[a+(b-a)*k/n for k in range(n)]
    return np.array(out)
def lines(m,least=8):
    """outlines of a mask in map degrees, smoothed by about a centimetre"""
    z=3;g=cv2.GaussianBlur(cv2.resize(m.astype('float32'),None,fx=z,fy=z,interpolation=cv2.INTER_LINEAR),(0,0),z*.9/RES);R=[]
    for c in cv2.findContours((g>.5).astype('uint8'),cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE)[0]:
        c=((c[:,0]+.5)/z-.5)*RES-FAR
        if abs(cv2.contourArea(c.astype('float32')))<least: continue
        c=nd.gaussian_filter1d(c,2.5*z,axis=0,mode='wrap');R.append(c)
    return R
def liner(I,D,sh,C,above,flat,calm,cover):
    zf,zr=C['doorz'][0]+.45,C.get('linerback',C['back']-.42);yb=C['belt'](0)-.05;yt=C['rooftop'];O=V3(0,lerp(yb,yt,.42),lerp(zr,zf,.52));o=Vector(O);nb=len(sh.body)
    n=int(2*FAR/RES)+1;ax=np.arange(n)*RES-FAR;X,Y=np.meshgrid(ax,ax);dr=dirs(np.stack([X,Y],-1));rb=np.full((n,n),99.);rg=rb.copy();door=np.zeros((n,n),bool)
    for i,j in zip(*np.nonzero(np.hypot(X,Y)<FAR)):
        d=Vector(dr[i,j]);b=sh.tb.ray_cast(o,d,5);g=sh.tg.ray_cast(o,d,5)
        if b[0] is not None: rb[i,j]=b[3];door[i,j]=b[2]>=nb
        if g[0] is not None: rg[i,j]=g[3]
    k=lambda a:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(int(a/RES)|1,)*2);G=(rg<rb-C.get('behind',.035));G&=G[:,::-1];G=cv2.morphologyEx(G.astype('uint8'),cv2.MORPH_CLOSE,k(1.6));G=cv2.morphologyEx(G,cv2.MORPH_OPEN,k(3.2))
    low=(O+dr*np.minimum(np.minimum(rb,rg),9)[...,None]);belt=np.array([C['belt'](z) for z in low[...,2].ravel()]).reshape(n,n)
    wins=[w for w in lines(G) if not C.get('noquarter') or not(abs(w[:,0].mean())>40 and w[:,1].mean()<-60)];side=[abs(np.degrees(np.arctan2(*w.mean(0))))>32 and abs(np.degrees(np.arctan2(*w.mean(0))))<140 for w in wins];wins=[resample(cv2.convexHull(w.astype('float32'))[:,0].astype(float),.6) if C.get('hullwin') and s_ else w for w,s_ in zip(wins,side)];print('  windows',[(round(float(w[:,0].mean())),round(float(w[:,1].mean())),bool(s)) for w,s in zip(wins,side)])
    r=np.minimum(rb,rg);r[r>9]=np.nan;bad=np.isnan(r);q=nd.distance_transform_edt(bad,return_indices=True)[1];r=r[q[0],q[1]];m=nd.minimum_filter(nd.median_filter(r,3),int(C.get('thin',1.6)/RES)|1);S=np.minimum(nd.gaussian_filter(m,1.6/RES),nd.minimum_filter(r,int(1.2/RES)|1))-.008;S=nd.gaussian_filter(S,.8/RES)
    gl=np.where(rg<9,rg,np.nan);q=nd.distance_transform_edt(np.isnan(gl)|(G==0),return_indices=True)[1];gl=gl[q[0],q[1]]
    at=lambda F,p:nd.map_coordinates(F,[(p[...,1]+FAR)/RES,(p[...,0]+FAR)/RES],order=1,mode='nearest')
    V=[];E=[];poly=lambda L:cv2.contourArea(L.astype('float32'));st=C.get('linestep',5.)
    def ring(L):
        a=sum(map(len,V));V.append(L);E.extend((a+i,a+(i+1)%len(L)) for i in range(len(L)))
    wl=[corners(w,st) for w in wins];fr=[]
    grow=lambda s,a:cv2.dilate(s.astype('uint8'),k(2*a))
    for w in wl: ring(w)
    M=np.zeros((n,n),'uint8')
    for w,s in zip(wins,side):
        if s: cv2.fillPoly(M,[np.round((w+FAR)/RES).astype('int32')],1)
    if M.any(): fr=[corners(L,st) for L in lines(grow(M,C.get('framew',1.7)))]
    for f in fr: ring(f)
    if len(sh.door):                                    # the gap of the driver's door is a clean line too
        for L in lines(cv2.morphologyEx(door.astype('uint8'),cv2.MORPH_OPEN,k(3)),40): ring(corners(L,st))
    a=np.radians(np.arange(0,360,5));ring((FAR-1.)*np.stack([np.sin(a),np.cos(a)],1))
    v=np.concatenate(V);g=np.stack(np.meshgrid(np.arange(-FAR,FAR,st),np.arange(-FAR,FAR,st*.87)),-1);g[::2,:,0]+=st/2;g=g.reshape(-1,2);g=g[np.hypot(*g.T)<FAR-3];d=np.sqrt(((g[:,None]-v[None])**2).sum(-1)).min(1);v,_,f,*_=delaunay_2d_cdt([Vector(p) for p in np.concatenate([v,g[d>st*.42]])],E,[],0,1e-5);v=np.array([tuple(p) for p in v]);f=np.array([q for q in f if len(q)==3])
    c=v[f].mean(1);inn=lambda Ls:np.any([cv2.pointPolygonTest(L.astype('float32').reshape(-1,1,2),tuple(map(float,p)),False)>0 for L in Ls]) if 0 else None
    def inside(Ls):
        k_=np.zeros(len(c),bool)
        for L in Ls: P=L.astype('float32').reshape(-1,1,2);k_|=np.array([cv2.pointPolygonTest(P,(float(p[0]),float(p[1])),False)>0 for p in c])
        return k_
    if __import__('os').environ.get('LDUMP'): np.savez('/tmp/ld.npz',v=v,f=f,G=G,door=door,wl=np.array(wl,object),fr=np.array(fr,object),rb=rb,rg=rg)
    keep=~inside(wl);strip=inside(fr);f,c,strip=f[keep],c[keep],strip[keep];dv=dirs(v);Q=O+dv*at(S,v)[:,None];H=O+dv*at(np.where(np.isfinite(r),r,1),v)[:,None]
    dz=C['dash']['z'];hit=H[f];y0=C['_dash'].gy[0]+np.where(np.abs(hit[...,0])>.60,-.03,.035);b_=np.array([[C['belt'](z) for z in t] for t in hit[...,2]]);gone=(((hit[...,2]>dz-.05)&(hit[...,1]<y0))|((np.abs(hit[...,0])>.5)&(hit[...,1]<b_-.012))|(np.abs(hit[...,0])>C.get('wmax',.80))|(hit[...,1]<yb)).all(1)
    f,c,strip=f[~gone],c[~gone],strip[~gone];dd=at(door.astype(float),c)>.5;dw=C['doorz'];edge_=lambda p:p[1]-C['belt'](p[2])-.003 if abs(p[0])>.5 and dw[2]<p[2]<C.get('cardfront',dw[0])-.01 else 1.
    Q=cover(Q,f.tolist(),sh,O,(zr,zf),C);r_=np.linalg.norm(Q-O,axis=1);nei=[set() for _ in v]       # nothing of the body looks through
    for q in f:
        for a in range(3): nei[q[a]].update((q[a-1],q[a-2]))
    for _ in range(C.get('calm',4)): r_=np.minimum(r_,np.array([.35*r_[a]+.65*np.mean([r_[b] for b in nei[a]])+.0012 if nei[a] else r_[a] for a in range(len(v))]))
    if C.get('evenroof'):                               # the roof lining hangs as one even sheet at the height of its lower parts: no steps where the body has a glass roof
        q=O+dv*r_[:,None];u_=np.array([bool(n) for n in nei])&(dv[:,1]>.30)&(np.abs(q[:,0])<.62)&(q[:,1]>C['rooftop']-C['evenroof'])
        from scipy.optimize import linprog
        B_=lambda x,z:np.stack([np.ones_like(x),z,z*z,x*x],1);rm_=nd.minimum_filter(r,int(3.5/RES)|1);lim=np.array([float(at(rm_,v[i:i+1])[0])-.012 for i in np.flatnonzero(u_)]);X_=O+dv[u_]*lim[:,None]
        z0_,z1_=C.get('roofz',(-.80,.36));j_=(np.abs(X_[:,0])<.52)&(X_[:,2]>z0_)&(X_[:,2]<z1_);X_=X_[j_];A_=B_(X_[:,0],X_[:,2])          # the highest gentle arch under all beams of the body
        k_=linprog(-A_.mean(0),A_ub=A_,b_ub=X_[:,1],bounds=[(None,None),(None,None),(-.25,-.02),(-.25,-.03)]).x
        print('  roof arch',k_.round(3).tolist(),'height at',[(z,round(float(B_(np.array([0.]),np.array([z]))[0]@k_),3)) for z in(.3,0.,-.3,-.6,-.9)],'under the skin mm',np.round(np.percentile(X_[:,1]-A_@k_,[0,50,100])*1000).tolist())
        for i in np.flatnonzero(np.array([bool(n) for n in nei])&(dv[:,1]>.30)):
            f_=lambda t:(O+dv[i]*t)[1]-float((B_(np.array([O[0]+dv[i,0]*t]),np.array([O[2]+dv[i,2]*t]))@k_)[0]);p_=O+dv[i]*r_[i]
            if abs(p_[0])>.72 or p_[1]<C['rooftop']-C['evenroof']-.03: continue
            top=r_[i]
            if f_(top)<=0:                                    # a dent: up to the sheet, as far as nothing of the body is in the way
                if abs(p_[0])>.62: continue
                top=max(top,float(at(rm_,v[i:i+1])[0])-.012)
                if f_(top)<=0: r_[i]=top;continue
            a0,b0=.2,top
            for _ in range(24): m_=(a0+b0)/2;a0,b0=(m_,b0) if f_(m_)<0 else (a0,m_)
            h_=np.clip((.70-abs(p_[0]))/.22,0,1);h_=h_*h_*(3-2*h_);r_[i]=h_*a0+(1-h_)*top      # at the doors the edge stays at the skin
    Q=O+dv*r_[:,None]
    fc=C.get('framecell',27)
    def put(B,on,t,low):
        if not len(t): return
        u=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0]);bad=(u*(O-t.mean(1))).sum(1)<0;t[bad]=t[bad][:,::-1];t=flat(t,C.get('lflat',4.) if not on else 2.)
        if C.get('cowlclean') and len(t): t=t[~((t[...,2].min(1)>dz-.05)&(np.abs(t[...,0]).max(1)<C.get('cowlx',.56))&(t[...,1].min(1)<C['dash']['top']+C.get('cowly',.12)))]
        if not len(t): return
        B.add(t,fc if on else low if low is not None else [C.get('footcell',27) if q[2]>dz-.05 and abs(q[0])<.50 and q[1]<C['dash']['top']+.055 else C['liner'](q,None) for q in t.mean(1)],crease=60)
        if not on and low is None: calm(B,C)
    for w,B in((0,I),(1,D)):
        s=(dd if len(sh.door) else dd&False)==bool(w)
        for on in(0,1):
            t=Q[f[s&(strip==bool(on))]]
            if not len(t): continue
            t=np.array(above(t,edge_)).reshape(-1,3,3)
            for part in(1,-1) if not on else(0,):
             foot=lambda p:part*(p[1]-C['belt'](p[2])-C.get('foot',.045)) if abs(p[0])>.5 else part
             put(B,on,t if not part else np.array(above(t,foot)).reshape(-1,3,3),C.get('footcell',27) if part<0 else None)
    if len(sh.door) and dd.any() and (~dd).any():       # behind the gap of the door: a dark strip, so that no light comes through
        near=np.isin(f,np.intersect1d(f[dd],f[~dd])).any(1);t=(O+dv*(r_+.004)[:,None])[f[near]];t=np.array(above(t,edge_)).reshape(-1,3,3)
        if len(t): B=I;B.add(t,41,face=O,crease=60)
    kd=cKDTree(v)
    if len(sh.door) and C.get('doorhead'):         # over the open door: from the edge of the lining up to the skin, so that no light shows between them
        for L in lines(cv2.morphologyEx(door.astype('uint8'),cv2.MORPH_OPEN,k(3)),40):
            w=corners(L,st);w2=np.roll(w,-1,0);mid=w.mean(0);i1=kd.query(w)[1];i2=np.roll(i1,-1);a_,b__=Q[i1],Q[i2]
            out=lambda q:O+dirs(q)*(np.where(np.isfinite(at(r,q)),at(r,q),1)-.012)[:,None]
            g=lambda q:q+(q-mid)/np.linalg.norm(q-mid,axis=1)[:,None]*1.2
            e_=dirs(g(w));dd_=np.where(np.isfinite(at(r,g(w))),at(r,g(w)),9.)-.012;dd_=np.minimum(dd_,nd.median_filter(dd_,7,mode='wrap')+.03);dd_=np.maximum(dd_,nd.median_filter(dd_,7,mode='wrap')-.03);g1=O+e_*dd_[:,None];g2=np.roll(g1,-1,0)
            hi=lambda P:P[:,1]>C['belt'](0)+.12
            ok=hi(a_)&hi(b__)&(np.linalg.norm(g1-a_,axis=1)<.32)&(np.linalg.norm(g2-b__,axis=1)<.32)&(np.linalg.norm(w-w2,axis=1)<9)
            t=np.concatenate([np.stack([a_,b__,g2],1)[ok],np.stack([a_,g2,g1],1)[ok]])
            if len(t): c0=O+dirs(mid)*.9;B=I;B.add(t,C.get('rimcell',41),face=c0,crease=60);print('  door head',len(t))
    for w in wl:                                        # the reveal: from the lining out to the glass
        w2=np.roll(w,-1,0);iw=kd.query(w)[1];d1,d2=dirs(w),dirs(w2);a_,b__=Q[iw],Q[np.roll(iw,-1)];g1,g2=O+d1*np.minimum(at(gl,w),at(S,w)+.09)[:,None],O+d2*np.minimum(at(gl,w2),at(S,w2)+.09)[:,None];T=np.concatenate([np.stack([a_,b__,g2],1),np.stack([a_,g2,g1],1)]);m_=(a_+b__)/2;o_=np.tile(at(door.astype(float),np.tile((w+w2)/2*1.015,(1,1)))>.5,2)&bool(len(sh.door));yy=np.tile((np.abs(m_[:,0])>.5)&(m_[:,1]<np.array([C['belt'](z) for z in m_[:,2]])-.004),2)
        for k_,B in((False,I),(True,D)):
            t=T[(o_==k_)&~yy]
            if len(t): B.add(t,C.get('rimcell',41),face=O+dirs(w.mean(0))*float(np.mean(at(S,w))),crease=60)
    print('  trim',I.tris(),D.tris())

def visors(B,C,x=.33,w=.38,d=.145):
    """sun visors folded up: they lie against the finished roof lining, right behind the windscreen"""
    from mathutils.bvhtree import BVHTree
    T=B.cat()[0];t=BVHTree.FromPolygons([tuple(p) for p in T.reshape(-1,3)],[(3*i,3*i+1,3*i+2) for i in range(len(T))]);y0=C['eye'][1]-.02;up=lambda a,z:t.ray_cast(Vector((a,y0,z)),Vector((0,1,0)),.6)[3]
    for s in(-1,1):
        c=s*C.get('visx',x);f0=[z for z in np.arange(C['eye'][2]+.7,C['eye'][2],-.01) if all(up(c+q*w/2,z) is not None for q in(-.95,0,.95))][0]-.012;best=None
        for back in np.arange(0,C.get('visback',.16),.01):                # the first place where the lining is nearly flat
            fr=f0-back;P=np.array([(c+q*w/2,fr-k*d) for q in np.linspace(-1,1,5) for k in np.linspace(0,1,5)]);H=np.array([up(a,z) or np.nan for a,z in P]);ok=np.isfinite(H)
            if ok.sum()<20: continue
            A=np.c_[P,np.ones(len(P))];kk=np.linalg.lstsq(A[ok],H[ok],rcond=None)[0];kk[2]+=np.min((H-A@kk)[ok]);g=float(np.max((H-A@kk)[ok]))+back*.10+C.get('visflat',0.)*abs(kk[1])
            if best is None or g<best[0]: best=(g,kk,fr)
        g,k,front=best;k[2]+=y0
        n=unit(V3(k[0],-1,k[1]));z_=unit(V3(0,k[1],1));x_=unit(np.cross(-n,z_));R=np.stack([x_,-n,z_],1);m=V3(c,k[0]*c+k[1]*(front-d/2)+k[2],front-d/2)
        rbox(B,m+n*.0075,(w,.015,d),C.get('visorcell',30),.007,R,2);e=m+n*.012+z_*(d/2-.012)-x_*s*(w/2-.03)
        print('  visor',s,m.round(3),'slope',round(float(k[1]),2),'gap',round(g,3))
