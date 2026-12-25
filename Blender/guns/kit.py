"""Small modelling kit for the guns, plain numpy. Every primitive makes the left half (x <= 0) of a part, twice (near and far),
together with its island in the texture. Unity space: x right, y up, z to the front, metres. Side outlines are lists of (z, y)."""
import numpy as np, numba as nb
from shapely import Polygon, constrained_delaunay_triangles
unit=lambda v:v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)
class Isle:
    """a rectangle of the texture, w x h metres; name decides how it is painted"""
    def __init__(s,name,w,h,dens): s.name,s.w,s.h,s.dens=name,max(w,.002),max(h,.002),dens
class Geo:
    def __init__(s): s.V=[];s.N=[];s.U=[];s.L=[];s.I=[];s.F=[];s.n=0
    def line(s,isle,a,b): s.L.append((isle,a,b))                # a sharp edge, island space
    def add(s,V,N,U,isle,F):
        V=np.asarray(V,float); F=np.asarray(F,int).reshape(-1,3)
        if len(F)==0: return
        N=unit(np.asarray(N,float)); a,b,c=V[F[:,0]],V[F[:,1]],V[F[:,2]]; k=(np.cross(b-a,c-a)*(N[F].mean(1))).sum(1)<0; F=F.copy(); F[k]=F[k][:,[0,2,1]]; ar=np.linalg.norm(np.cross(b-a,c-a),axis=1)>1e-10; F=F[ar]
        s.V.append(V);s.N.append(N);s.U.append(np.asarray(U,float));s.I+= [isle]*len(V);s.F.append(F+s.n);s.n+=len(V)
def area(p): return .5*(p[:,0]*np.roll(p[:,1],-1)-np.roll(p[:,0],-1)*p[:,1]).sum()
def arc(p,closed=True): d=np.linalg.norm(np.diff(np.vstack([p,p[:1]]) if closed else p,axis=0),axis=1); return np.r_[0,np.cumsum(d)]
def round_poly(p,r,n=2):
    """rounds the corners of an outline: r metres (one number or one per corner), n pieces per corner"""
    p=np.asarray(p,float); r=np.broadcast_to(np.asarray(r,float),len(p)); o=[]
    for i in range(len(p)):
        a,b,c=p[i-1],p[i],p[(i+1)%len(p)]; u,v=a-b,c-b; lu,lv=np.linalg.norm(u),np.linalg.norm(v); k=min(r[i],lu*.48,lv*.48)
        if k<=1e-6: o.append(b); continue
        s,e=b+u/lu*k,b+v/lv*k
        for t in np.linspace(0,1,n+1): o.append((1-t)**2*s+2*t*(1-t)*b+t*t*e)
    return np.array(o)
def thin(p,tol):
    """indices of the outline points that matter at this tolerance (for the far model)"""
    n=len(p); keep=[0]
    def go(a,b):
        if b-a<2: return
        q=p[np.arange(a,b+1)%n]; d=q[-1]-q[0]; L=np.linalg.norm(d); e=np.abs(np.cross(np.r_[d,0]/L if L>1e-9 else np.r_[1.,0,0],np.c_[q-q[0],np.zeros(len(q))])[:,2]) if L>1e-9 else np.linalg.norm(q-q[0],axis=1); k=int(e.argmax())
        if e[k]>tol: go(a,a+k); keep.append((a+k)%n); go(a+k,b)
    far=int(np.linalg.norm(p-p[0],axis=1).argmax()); go(0,far); keep.append(far); go(far,n); return np.array(sorted(set(keep)))
class Gun:
    def __init__(s,id): s.id=id; s.parts={}; s.isles=[]; s.pivot={}; s.scale=1.
    def part(s,name,pivot=(0,0,0)): s.cur=name; s.parts.setdefault(name,([],[])); s.pivot.setdefault(name,np.array(pivot,float)); return s
    def isle(s,name,w,h,dens): i=Isle(name,w,h,dens*s.scale); s.isles.append(i); return i
    def put(s,make,sides):
        """make(geo, lod, tag) builds the left half. sides: m = mirrored, same picture on both; u = both sides, own pictures; l / r = one side only"""
        runs={'m':[('',(-1,1))],'u':[('_l',(-1,)),('_r',(1,))],'l':[('',(-1,))],'r':[('',(1,))]}[sides]
        for tag,at in runs:
            mk={}
            for lod in(0,1): g=Geo(); make(g,lod,tag,mk); s.parts[s.cur][lod].append((g,at))
        return s
    # -------------------------------------------------------------------------------------------- flat parts
    def plate(s,name,outline,w,c=.001,x0=0.,sides='m',dens=1.,holes=(),rim=True,rimdens=None,smooth=38,tol=.0018,face=True,far=True):
        """an outline (z, y) cut out of a plate from x0 to w metres to the side, with soft edges of c metres"""
        rings=[]
        for k,o in enumerate([outline]+list(holes)):
            o=np.asarray(o,float); cc=np.broadcast_to(np.asarray(c,float),len(o)) if k==0 or np.ndim(c)==0 else np.full(len(o),np.min(c)); flip=(area(o)<0)!=(k>0)
            rings.append((o[::-1],cc[::-1]) if flip else (o,cc))
        lo=rings[0][0].min(0); hi=rings[0][0].max(0); size=hi-lo
        def make(g,lod,tag,mk):
            if lod==1 and not far: return
            if 'f' not in mk:
                if face: mk['f']=s.isle(name+tag,size[0],size[1],dens)
                mk['r']=[s.isle(name+tag+'_rim',arc(o)[-1],w-x0,(rimdens or dens)) if rim else None for o,_ in rings]
            inner=[]
            for q,(o0,c0) in enumerate(rings):
                L0=arc(o0); idx=np.arange(len(o0)) if lod==0 else thin(o0,tol); o=o0[idx]; cc=(c0[idx] if lod==0 else np.zeros(len(idx))); L=np.r_[L0[idx],L0[-1]]; n=len(o); d=unit(np.roll(o,-1,0)-o); nr=np.c_[d[:,1],-d[:,0]]; pr=np.roll(nr,1,0); cosa=(nr*pr).sum(1); m=unit(nr+pr); mit=1/np.maximum((m*nr).sum(1),.35); ins=o-m*(cc*mit)[:,None]; inner.append(ins); soft=cosa>np.cos(np.radians(smooth if lod==0 else 50)); ns=unit(nr+pr)
                for i in range(n):
                    j=(i+1)%n; na=ns[i] if soft[i] else nr[i]; nb_=ns[j] if soft[j] else nr[i]; A,B=o[i],o[j]; ca,cb=cc[i],cc[j]; ua,ub=L[i],L[i+1]; N=[(0,na[1],na[0]),(0,nb_[1],nb_[0])]
                    if rim and w-x0>1e-5:
                        V=[(-x0,A[1],A[0]),(-x0,B[1],B[0]),(-(w-cb),B[1],B[0]),(-(w-ca),A[1],A[0])]; I=mk['r'][q]; g.add(V,[N[0],N[1],N[1],N[0]],[(ua/I.w,0),(ub/I.w,0),(ub/I.w,(w-x0-cb)/I.h),(ua/I.w,(w-x0-ca)/I.h)],I,[(0,1,2),(0,2,3)]); lod or g.line(I,(ua/I.w,(w-x0-ca)/I.h),(ub/I.w,(w-x0-cb)/I.h)); lod or soft[i] or g.line(I,(ua/I.w,0),(ua/I.w,1))
                    if max(ca,cb)>0 and face:
                        f=lambda p:((p[0]-lo[0])/size[0],(p[1]-lo[1])/size[1]); S=(-1,0,0); V=[(-(w-ca),A[1],A[0]),(-(w-cb),B[1],B[0]),(-w,ins[j][1],ins[j][0]),(-w,ins[i][1],ins[i][0])]
                        g.add(V,[N[0],N[1],S,S],[f(A),f(B),f(ins[j]),f(ins[i])],mk['f'],[(0,1,2),(0,2,3)]); lod or (g.line(mk['f'],f(A),f(B)),g.line(mk['f'],f(ins[i]),f(ins[j])))
            if face:
                pg=Polygon(inner[0],[h for h in inner[1:]]); pg=pg if pg.is_valid else pg.buffer(0); T=[np.array(t.exterior.coords)[:3] for t in constrained_delaunay_triangles(pg).geoms]
                if T: q=np.array(T).reshape(-1,2); g.add(np.c_[np.full(len(q),-w),q[:,1],q[:,0]],np.tile((-1.,0,0),(len(q),1)),(q-lo)/size,mk['f'],np.arange(len(q)).reshape(-1,3))
        return s.put(make,sides)
    def band(s,name,path,t,w,c=.0008,**k):
        """a flat bar of thickness t along a path (z, y), half as wide as 2 w: trigger guards, springs, straps"""
        p=np.asarray(path,float); d=unit(np.gradient(p,axis=0)); n=np.c_[-d[:,1],d[:,0]]*t/2; return s.plate(name,np.vstack([p+n,(p-n)[::-1]]),w,c,**k)
    # -------------------------------------------------------------------------------------------- round parts
    def _grid(s,name,P,U,Vv,w,h,sides,dens,keep1,cols1,wrap=False,crease=38,far=True):
        """P (rings, points, 3): a skin over rings; keep1 / cols1 = rings and points the far model keeps"""
        nr,nc=P.shape[:2]
        def make(g,lod,tag,mk):
            if lod==1 and not far: return
            if 'i' not in mk: mk['i']=s.isle(name+tag,w,h,dens)
            ri=np.arange(nr) if lod==0 else np.array(keep1); ci=np.arange(nc) if lod==0 else np.array(cols1); Q=P[ri][:,ci]; u=U[ri]; v=Vv[ci]; du=np.diff(Q,axis=0); dv=np.gradient(Q,axis=1) if len(ci)>2 else np.repeat(Q[:,1:]-Q[:,:1],2,1)
            segn=[]                                                   # normal per ring segment, then smoothed over soft rings
            for a in range(len(ri)-1): n=np.cross(dv[a]+dv[a+1],du[a]); segn.append(unit(n)); 
            segn=np.array(segn); mid=Q.mean((1)); out=Q[:-1]+Q[1:]-(mid[:-1]+mid[1:])[:,None]; 
            for a in range(len(segn)):
                if (segn[a]*out[a]).sum()<0: segn[a]*=-1
            soft=[False]+[bool((segn[a-1]*segn[a]).sum(1).mean()>np.cos(np.radians(crease if lod==0 else 55))) for a in range(1,len(segn))]+[False]
            for a in range(len(segn)):
                na=unit(segn[a-1]+segn[a]) if soft[a] else segn[a]; nb_=unit(segn[a]+segn[a+1]) if soft[a+1] else segn[a]; k=len(ci); V=np.vstack([Q[a],Q[a+1]]); F=[]
                for j in range(k-1): F+=[(j,j+1,k+j+1),(j,k+j+1,k+j)]
                for t,hard in((a,not soft[a] and a>0),(a+1,not soft[a+1] and a<len(segn)-1)):
                    if hard and lod==0: g.line(mk['i'],(u[t],v[0]),(u[t],v[-1]))
                if not wrap: na=na.copy(); nb_=nb_.copy(); na[[0,-1],0]*=0; nb_[[0,-1],0]*=0       # the mirrored half goes on without a line
                g.add(V,np.vstack([na,nb_]),np.vstack([np.c_[np.full(k,u[a]),v],np.c_[np.full(k,u[a+1]),v]]),mk['i'],F)
        return s.put(make,sides)
    def turn(s,name,prof,y,x=0.,seg=5,sides='m',dens=1.,far=None,half=True,axis='z',z=0.,farseg=None,**k):
        """turned part, prof = (place, radius) along z (or along x: axis='x', then z = its place)"""
        p=np.asarray(prof,float); th=np.linspace(0,np.pi if half else 2*np.pi,(seg if half else seg*2)+1); P=np.empty((len(p),len(th),3))
        for i,(a,r) in enumerate(p):
            if axis=='z': P[i]=np.c_[x-r*np.sin(th),y+r*np.cos(th),np.full(len(th),a)]
            else: P[i]=np.c_[np.full(len(th),-a),y+r*np.cos(th),z+r*np.sin(th)]
        L=arc(p,False); fs=farseg or (2 if half else 4); ci=np.unique(np.round(np.linspace(0,len(th)-1,fs+1)).astype(int)); keep=range(len(p)) if far is None or isinstance(far,bool) else far
        return s._grid(name,P,L/L[-1],1-th/th[-1],L[-1],th[-1]*p[:,1].max(),sides,dens,list(keep),ci,wrap=not half,far=far is not False,**k)
    def loft(s,name,secs,seg=6,sides='m',dens=1.,far=None,farcols=(0,2,4,6),dir=None,**k):
        """secs = rows (z, y, half depth, half width, squareness front, squareness back): rings around an axis; dir = direction of the depth (z, y), default up"""
        q=np.asarray(secs,float); th=np.linspace(0,np.pi,seg+1); P=np.empty((len(q),seg+1,3)); D=np.tile((0.,1.),(len(q),1)) if dir is None else np.broadcast_to(np.asarray(dir,float),(len(q),2))
        pw=lambda v,e:np.sign(v)*np.abs(v)**e
        for i,(z,y,b,a,ef,eb) in enumerate(q):
            e=np.where(th<=np.pi/2,2/ef,2/eb); dep=b*pw(np.cos(th),e); wid=a*np.abs(np.sin(th))**e; wid[[0,-1]]=0; P[i]=np.c_[-wid,y+D[i,1]*dep,z+D[i,0]*dep]
        L=arc(np.c_[q[:,0],q[:,1]],False); per=max(np.linalg.norm(np.diff(P[i],axis=0),axis=1).sum() for i in range(len(q))); i=int(np.argmax([np.linalg.norm(np.diff(P[i],axis=0),axis=1).sum() for i in range(len(q))])); Lv=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P[i],axis=0),axis=1))]
        return s._grid(name,P,L/L[-1],1-Lv/Lv[-1],L[-1],per,sides,dens,list(range(len(q)) if far is None else far),[c for c in farcols if c<=seg],**k)
    def cap(s,name,ring,n,sides='m',dens=1.,far=True,inset=.0):
        """closes an end: ring = points (k, 3) of the left half, n = its normal"""
        r=np.asarray(ring,float); n=unit(np.asarray(n,float)); up=unit(r[0]-r[-1]); sd=np.cross(n,up); p=np.c_[(r-r[-1])@sd,(r-r[-1])@up]; lo=p.min(0); size=p.max(0)-lo
        def make(g,lod,tag,mk):
            if lod==1 and not far: return
            if 'i' not in mk: mk['i']=s.isle(name+tag,size[0],size[1],dens)
            ix=range(len(r)) if lod==0 else range(0,len(r),2); q=r[list(ix)]; g.add(q,np.tile(n,(len(q),1)),(p[list(ix)]-lo)/size,mk['i'],[(0,j,j+1) for j in range(1,len(q)-1)])
        return s.put(make,sides)
# ------------------------------------------------------------------------------------------------ texture space
class Sky:
    def __init__(s,w,h): s.w,s.h=w,h; s.n=[(0,0,w)]
    def fit(s,w,h):
        best=None
        for i in range(len(s.n)):
            x=s.n[i][0]
            if x+w>s.w: continue
            y=0;j=i;rest=w
            while rest>0 and j<len(s.n): y=max(y,s.n[j][1]); rest-=s.n[j][2]; j+=1
            if y+h<=s.h and (best is None or (y+h,x)<best[:2]): best=(y+h,x,y)
        return best
    def add(s,x,y,w,h):
        new=[]
        for a,b,c in s.n:
            if a+c<=x or a>=x+w: new.append((a,b,c)); continue
            if a<x: new.append((a,b,x-a))
            if a+c>x+w: new.append((x+w,b,a+c-x-w))
        new.append((x,y+h,w)); new.sort(); m=[]
        for q in new:
            if m and m[-1][1]==q[1]: m[-1]=(m[-1][0],q[1],m[-1][2]+q[2])
            else: m.append(q)
        s.n=m
def pack(isles,size=1024,pad=3):
    """largest common scale (pixels per metre) at which all islands fit; long ones may be turned"""
    lo,hi=100.,6000.; best=None
    for _ in range(26):
        k=(lo*hi)**.5; sk=Sky(size,size); out=[]; ok=True; px=[(max(3,int(np.ceil(i.w*i.dens*k))),max(3,int(np.ceil(i.h*i.dens*k)))) for i in isles]
        for q in sorted(range(len(isles)),key=lambda q:-max(px[q])):
            w,h=px[q]; a=sk.fit(w+2*pad,h+2*pad); b=sk.fit(h+2*pad,w+2*pad); t=b is not None and (a is None or b[0]<a[0])
            if a is None and b is None: ok=False; break
            _,x,y=b if t else a; ww,hh=(h,w) if t else (w,h); sk.add(x,y,ww+2*pad,hh+2*pad); out.append((q,x+pad,y+pad,ww,hh,t))
        if ok: lo=k; best=(k,out)
        else: hi=k
    k,out=best
    for q,x,y,w,h,t in out: i=isles[q]; i.x,i.y,i.pw,i.ph,i.turned=x,y,w,h,t; i.ppm=k*i.dens
    return k
def to_atlas(i,u,size=1024):
    """island space 0..1 -> texture pixels, y down"""
    a,b=(u[:,1],u[:,0]) if i.turned else (u[:,0],1-u[:,1]); return np.c_[i.x+a*i.pw,i.y+b*i.ph]
def gather(g,lod,part=None):
    """one mesh of a gun: V, N, pixel places, island index, triangles; both sides"""
    V=[];N=[];X=[];I=[];F=[];o=0; idx={id(i):k for k,i in enumerate(g.isles)}
    for pn,lods in g.parts.items():
        if part is not None and pn!=part: continue
        for geo,sides in lods[lod]:
            if geo.n==0 or not geo.F: continue
            v=np.vstack(geo.V); n=np.vstack(geo.N); u=np.vstack(geo.U); f=np.vstack(geo.F); x=np.empty((len(v),2)); isl=np.array([idx[id(i)] for i in geo.I])
            for k in np.unique(isl): m=isl==k; x[m]=to_atlas(g.isles[k],u[m])
            for sd in sides:
                S=np.array([-sd,1,1.]); V.append(v*S); N.append(n*S); X.append(x); I.append(isl); F.append((f if sd<0 else f[:,[0,2,1]])+o); o+=len(v)
    return tuple(np.concatenate(q) for q in(V,N,X,I,F))
def edges(g,size=1024):
    """picture of all sharp edges of a gun"""
    import cv2
    im=np.zeros((size,size),np.uint8)
    for lods in g.parts.values():
        for geo,_ in lods[0]:
            for i,a,b in geo.L: p=to_atlas(i,np.array([a,b],float)); cv2.line(im,tuple(int(v) for v in np.round((p[0]-.5)*16)),tuple(int(v) for v in np.round((p[1]-.5)*16)),255,1,cv2.LINE_AA,4)
    return im
def tangents(V,N,UV,F):
    """tangent along +u and the side of the bitangent for normal maps with green up"""
    a,b,c=V[F[:,0]],V[F[:,1]],V[F[:,2]]; p,q,r=UV[F[:,0]],UV[F[:,1]],UV[F[:,2]]; e1,e2=b-a,c-a; d1,d2=q-p,r-p; det=d1[:,0]*d2[:,1]-d2[:,0]*d1[:,1]; det=np.where(np.abs(det)<1e-14,1e-14,det); t=(e1*d2[:,1:2]-e2*d1[:,1:2])/det[:,None]; bt=(e2*d1[:,:1]-e1*d2[:,:1])/det[:,None]; ar=np.linalg.norm(np.cross(e1,e2),axis=1,keepdims=True); T=np.zeros_like(V); B=np.zeros_like(V)
    for k in range(3): np.add.at(T,F[:,k],unit(t)*ar); np.add.at(B,F[:,k],unit(bt)*ar)
    T=T-N*(T*N).sum(1,keepdims=True); bad=np.linalg.norm(T,axis=1)<1e-12; T[bad]=np.cross(N[bad],[.3,.5,.8]); T=unit(T); return np.c_[T,np.where((np.cross(N,T)*B).sum(1)<0,-1.,1.)]
def weld(V,N,T,UV,F):
    k=np.round(np.c_[V*2e4,N*60,T*30,UV*8192]).astype(np.int64); _,first,inv=np.unique(k,axis=0,return_index=True,return_inverse=True); inv=inv.ravel(); f=inv[F]; ok=(f[:,0]!=f[:,1])&(f[:,1]!=f[:,2])&(f[:,0]!=f[:,2]); return V[first],N[first],T[first],UV[first],f[ok]
@nb.njit(cache=True,fastmath=True)
def _uvras(X,A,F,val,out,ids,size):
    for f in range(F.shape[0]):
        a,b,c=F[f,0],F[f,1],F[f,2]; x0,y0,x1,y1,x2,y2=X[a,0],X[a,1],X[b,0],X[b,1],X[c,0],X[c,1]; ar=(x1-x0)*(y2-y0)-(x2-x0)*(y1-y0)
        if abs(ar)<1e-9: continue
        for y in range(max(0,int(np.floor(min(y0,y1,y2)-1))),min(size-1,int(np.ceil(max(y0,y1,y2)+1)))+1):
            for x in range(max(0,int(np.floor(min(x0,x1,x2)-1))),min(size-1,int(np.ceil(max(x0,x1,x2)+1)))+1):
                px,py=x+.5,y+.5; w1=((px-x0)*(y2-y0)-(x2-x0)*(py-y0))/ar; w2=((x1-x0)*(py-y0)-(px-x0)*(y1-y0))/ar; w0=1-w1-w2; m=min(w0,w1,w2)
                if m<-1e-4: continue
                for q in range(A.shape[1]): out[y,x,q]=A[a,q]*w0+A[b,q]*w1+A[c,q]*w2
                ids[y,x]=val[a]
def uv_raster(X,A,F,I,size=1024):
    out=np.zeros((size,size,A.shape[1])); ids=np.full((size,size),-1,np.int64); _uvras(X.astype(float),A.astype(float),F.astype(np.int64),I.astype(np.int64),out,ids,size); return out,ids
@nb.njit(cache=True,fastmath=True,parallel=True)
def _ao(P,N,D,A,B,C,far):
    out=np.ones(len(P))
    for i in nb.prange(len(P)):
        got=0.;tot=0.
        for d in range(len(D)):
            c=D[d,0]*N[i,0]+D[d,1]*N[i,1]+D[d,2]*N[i,2]
            if c<=.03: continue
            tot+=c; ox,oy,oz=P[i,0]+N[i,0]*4e-4,P[i,1]+N[i,1]*4e-4,P[i,2]+N[i,2]*4e-4; dx,dy,dz=D[d,0],D[d,1],D[d,2]; best=far
            for t in range(len(A)):
                px=dy*C[t,2]-dz*C[t,1]; py=dz*C[t,0]-dx*C[t,2]; pz=dx*C[t,1]-dy*C[t,0]; det=B[t,0]*px+B[t,1]*py+B[t,2]*pz
                if det>-1e-14 and det<1e-14: continue
                iv=1/det; sx=ox-A[t,0]; sy=oy-A[t,1]; sz=oz-A[t,2]; u=(sx*px+sy*py+sz*pz)*iv
                if u<0 or u>1: continue
                qx=sy*B[t,2]-sz*B[t,1]; qy=sz*B[t,0]-sx*B[t,2]; qz=sx*B[t,1]-sy*B[t,0]; v=(dx*qx+dy*qy+dz*qz)*iv
                if v<0 or u+v>1: continue
                k=(C[t,0]*qx+C[t,1]*qy+C[t,2]*qz)*iv
                if k>1e-5 and k<best: best=k
            got+=c*(best/far)**.6 if best<far else c
        out[i]=got/max(tot,1e-6)
    return out
def ambient(P,N,V,F,rays=48,far=.045,cell=.016):
    """how much open sky every point sees (1 = all); only triangles close by are asked"""
    i=np.arange(rays)+.5; ph=np.arccos(1-2*i/rays); th=np.pi*(1+5**.5)*i; D=np.c_[np.cos(th)*np.sin(ph),np.cos(ph),np.sin(th)*np.sin(ph)]; a,b,c=V[F[:,0]],V[F[:,1]],V[F[:,2]]; lo=np.minimum(np.minimum(a,b),c); hi=np.maximum(np.maximum(a,b),c); out=np.ones(len(P)); q=np.floor(P/cell).astype(int); _,inv=np.unique(q,axis=0,return_inverse=True); inv=inv.ravel(); order=np.argsort(inv,kind='stable'); cuts=np.r_[0,np.flatnonzero(np.diff(inv[order]))+1,len(order)]
    for k in range(len(cuts)-1):
        g=order[cuts[k]:cuts[k+1]]; p=P[g]; l,h=p.min(0)-far,p.max(0)+far; m=((lo<h)&(hi>l)).all(1); out[g]=_ao(np.ascontiguousarray(p),np.ascontiguousarray(N[g]),D,a[m],(b-a)[m],(c-a)[m],far)
    return out
