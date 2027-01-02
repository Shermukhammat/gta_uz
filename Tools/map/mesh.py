"""Ground of the real map as triangles, in squares of 256 m: asphalt, kerbs, pavements, green, land, bridges, cuts, tunnels and paint.
Vertices are those of the game's ground material UZ/Ground (see UZGround.shader and GroundBuilder.cs)."""
import math,collections,numpy as np,shapely
from multiprocessing import Pool
from scipy.spatial import cKDTree
import mapbox_earcut as earcut
import net,lanes as ln
TILE=256; CELL=32.
ASPHALT,OLD,PAVING,CONCRETE,GRASS,DIRT,GRANITE,DECAL,GRAVEL,KERB,CLAY,FIELD=range(12)
SIZE=np.array([5,4,2.4,3,4,4,4.8,1,3,1,4,16.])
S_ROAD,S_CONCRETE,S_PAVING,S_DIRT,S_GRASS,S_WALL,S_NONE=0,1,2,3,4,8,255      # the first five are SurfaceType of the game
KH=.15                                                                    # height of a kerb
class Field:
    """height of the ground: terrain + the small lifts of roads that stay on it"""
    STEP=4.
    def __init__(s,G,E,Z,area,box=net.BOX,more=80):
        x0,y0,x1,y1=box; s.x0,s.y0=x0-more,y0-more; s.nx=int((x1-x0+2*more)/s.STEP)+2; s.ny=int((y1-y0+2*more)/s.STEP)+2
        X,Y=np.meshgrid(s.x0+np.arange(s.nx)*s.STEP,s.y0+np.arange(s.ny)*s.STEP); q=np.c_[X.ravel(),Y.ravel()]; h=G(q)
        P=[];V=[];off=[np.ones(len(e.q),bool) for e in E]; k={id(e):i for i,e in enumerate(E)}
        for st in area['strips']: off[k[id(st.e)]][st.a+1:st.b]=False
        for e,o in zip(E,off): P.append(e.q[o,:2]); V.append(e.q[o,2])
        P=np.vstack(P); V=np.clip(np.concatenate(V),-.62,.62); d,i=cKDTree(P).query(q,k=8,distance_upper_bound=46.,workers=-1); w=np.where(np.isfinite(d),1/(d*d+12)**2,0); V=np.r_[V,0]; W=w.sum(1)
        l=np.where(W>0,(w*V[np.minimum(i,len(V)-1)]).sum(1)/np.maximum(W,1e-30),0); t=np.clip((d[:,0]-16)/28,0,1); t[~np.isfinite(d[:,0])]=1; h+=l*(1-t*t*(3-2*t)); s.h=h.reshape(s.ny,s.nx)
    def __call__(s,p):
        p=np.atleast_2d(p); u=np.clip((p[:,0]-s.x0)/s.STEP,0,s.nx-1.001); v=np.clip((p[:,1]-s.y0)/s.STEP,0,s.ny-1.001); i=u.astype(int); j=v.astype(int); u=u-i; v=v-j; h=s.h
        return (h[j,i]*(1-u)+h[j,i+1]*u)*(1-v)+(h[j+1,i]*(1-u)+h[j+1,i+1]*u)*v
def noise(p,size,seed=0):
    """soft noise 0..1"""
    q=np.asarray(p)/size+seed*17.3; i=np.floor(q).astype(np.int64); f=q-i; f=f*f*(3-2*f)
    def r(a,b): n=(a*374761393+b*668265263+seed*1013)&0xffffffff; n=((n^(n>>13))*1274126177)&0xffffffff; return ((n^(n>>16))&0xffff)/65535.
    a,b=i[:,0],i[:,1]; return (r(a,b)*(1-f[:,0])+r(a+1,b)*f[:,0])*(1-f[:,1])+(r(a,b+1)*(1-f[:,0])+r(a+1,b+1)*f[:,0])*f[:,1]
def tint(r,g=None,b=None,ao=1.):
    r=np.asarray(r,float); g=r if g is None else g; b=r if b is None else b; return np.clip(np.stack(np.broadcast_arrays(r*128,g*128,b*128,np.asarray(ao,float)*255),-1),0,255)
class Out:
    """growing list of triangles. Every part: p (n,3: x, y, height), nrm, col, info(layer, mode, wear, extra), uv, uv2, tri, surf"""
    def __init__(s): s.v=[];s.t=[];s.s=[];s.n=0
    def add(s,p,tri,nrm,col,layer,surf,mode=0,wear=0,extra=0,uv=None,uv2=None):
        n=len(p); p=np.asarray(p,float); 
        if not len(tri): return
        V=np.zeros((n,18)); V[:,:3]=p; V[:,3:6]=nrm; V[:,6:10]=col; V[:,10]=layer; V[:,11]=mode; V[:,12]=wear; V[:,13]=extra; V[:,14:16]=p[:,:2]/SIZE[layer] if uv is None else uv
        if uv2 is not None: V[:,16:18]=uv2
        s.v.append(V); s.t.append(np.asarray(tri).reshape(-1,3)+s.n); s.s.append(np.full(len(s.t[-1]),surf)); s.n+=n
    def done(s): return (np.vstack(s.v),np.vstack(s.t),np.concatenate(s.s)) if s.v else None
def up(tri,p):
    """triangles with their front towards the sky (Unity turns clockwise seen from above)"""
    a,b,c=(p[tri[:,k],:2] for k in range(3)); k=(b[:,0]-a[:,0])*(c[:,1]-a[:,1])-(b[:,1]-a[:,1])*(c[:,0]-a[:,0])>0; t=tri.copy(); t[k]=t[k][:,[0,2,1]]; return t
def quads(n,flip=False):
    """band between two rows: points 0..n-1 and n..2n-1"""
    a=np.arange(n-1); t=np.c_[a,a+1,a+n,a+1,a+n+1,a+n].reshape(-1,3); return t[:,[0,2,1]] if flip else t
def dense(ring,step):
    d=np.hypot(*np.diff(ring,axis=0).T); o=[]
    for a,b,l in zip(ring[:-1],ring[1:],d): k=max(1,math.ceil(l/step)); o.append(a+(b-a)*(np.arange(k)/k)[:,None])
    return np.vstack(o+[ring[-1:]])
def polys(g): return [q for q in shapely.get_parts(g) if q.geom_type=='Polygon' and q.area>.02] if g is not None and not g.is_empty else []
def grad(H,p,e=3.):
    x=(H(p+[e,0])-H(p-[e,0]))/(2*e); y=(H(p+[0,e])-H(p-[0,e]))/(2*e); n=np.c_[-x,-y,np.ones(len(x))]; return n/np.linalg.norm(n,axis=1)[:,None]
class Flat:
    """triangles of one cell, to put paint exactly on them"""
    def __init__(s,p,t): a=p[t[:,0]];b=p[t[:,1]];c=p[t[:,2]]; s.a=a; u=b-a; v=c-a; d=u[:,0]*v[:,1]-u[:,1]*v[:,0]; d=np.where(abs(d)<1e-9,1e-9,d); s.u,s.v,s.d=u,v,d
    def z(s,q):
        w=q[:,None]-s.a[None,:,:2]; x=(w[:,:,0]*s.v[:,1]-w[:,:,1]*s.v[:,0])/s.d; y=(s.u[:,0]*w[:,:,1]-s.u[:,1]*w[:,:,0])/s.d; bad=np.maximum(np.maximum(-x,-y),x+y-1); k=bad.argmin(1); r=np.arange(len(q)); return s.a[k,2]+x[r,k]*s.u[k,2]+y[r,k]*s.v[k,2],bad[r,k]
def cells(g,x0,y0,size=CELL):
    for i in range(int(TILE/size)):
        col=shapely.clip_by_rect(g,x0+i*size,y0,x0+(i+1)*size,y0+TILE)
        if col.is_empty: continue
        for j in range(int(TILE/size)):
            c=shapely.clip_by_rect(col,x0+i*size,y0+j*size,x0+(i+1)*size,y0+(j+1)*size)
            if c.is_empty: continue
            yield i,j,[q for q in shapely.get_parts(c) if q.geom_type=='Polygon' and q.area>.01]
def fill(q):
    """points and triangles of a polygon; long edges get points so that the ground can bend"""
    R=[np.array(q.exterior.coords)[:,:2]]+[np.array(r.coords)[:,:2] for r in q.interiors]; R=[dense(r,CELL/2)[:-1] for r in R]; R=[r for r in R if len(r)>=3]; p=np.vstack(R); t=earcut.triangulate_float64(p,np.cumsum([len(r) for r in R]).astype(np.uint32)).reshape(-1,3).astype(int); return p,t
def surface(o,g,x0,y0,H,lift,layer,surf,colour,keep=None):
    for i,j,qs in cells(g,x0,y0):
        for q in qs:
            p,t=fill(q)
            if not len(t): continue
            P=np.c_[p,H(p)+lift]; t=up(t,p); o.add(P,t,grad(H,p),colour(p),layer,surf)
            if keep is not None: keep.setdefault((i,j),[]).append((P,t))
def edges(g,x0,y0,step=8.):
    """outline of an area inside this square as rows of points, the area on the left hand"""
    o=[]; box=shapely.box(x0,y0,x0+TILE,y0+TILE)
    for q in polys(g):
        q=shapely.orient_polygons(q)
        for r in [q.exterior,*q.interiors]:
            x=r.intersection(box); x=shapely.line_merge(x) if x.geom_type=='MultiLineString' else x
            for l in shapely.get_parts(x):
                if l.geom_type=='LineString' and l.length>.05: o.append(dense(np.array(l.coords)[:,:2],step))
    return o
def sweep(o,p,z,prof,cols,layer,surf,normals=None,uvlen=None,closed=False,flip=False,mode=0,span=None):
    """profile along a line. prof = [(sideways to the right, height)…]; z = height at every point; the faces look to the left / up"""
    n,_=ln.normals(p); c=ln.cum(p); S=SIZE[layer]; h=np.r_[0,np.cumsum([math.hypot(b[0]-a[0],b[1]-a[1]) for a,b in zip(prof,prof[1:])])]
    for k in range(len(prof)-1):
        (a,ha),(b,hb)=prof[k],prof[k+1]; ha=np.broadcast_to(ha,len(p)); hb=np.broadcast_to(hb,len(p)); P=np.vstack([np.c_[p+n*a,z+ha],np.c_[p+n*b,z+hb]]); dx=b-a; dz=float(np.mean(hb-ha)); L=math.hypot(dx,dz) or 1
        N=np.c_[n*(-dz/L),np.full(len(p),dx/L)]; N=-N if flip else N; u=np.r_[c,c]/S; v=np.r_[np.full(len(p),h[k]),np.full(len(p),h[k+1])]/S; u=u-np.floor(u.min())
        o.add(P,quads(len(p),not flip),np.vstack([N,N]),cols[k] if isinstance(cols,list) else cols,layer,surf,mode=mode,uv=np.c_[v,u] if layer in(KERB,) else np.c_[u,v])
# ---- what every square needs, set once before the work is shared out -------------------------------------
W=None
class World: pass
def nearest(l,tree): return tree
def one(key):
    """one square -> arrays"""
    w=W; ix,iy=key; x0,y0=w.x0+ix*TILE,w.y0+iy*TILE; box=shapely.box(x0,y0,x0+TILE,y0+TILE); H=w.H; o=Out(); flat={}
    g={n:shapely.clip_by_rect(w.area[n],x0,y0,x0+TILE,y0+TILE) if n not in w.part else w.part[n].get(key) for n in('asphalt','median','walk','land','park')}
    g={n:x for n,x in g.items() if x is not None and not x.is_empty}
    def road(p): v=.93+.14*noise(p,37,1)*noise(p,9,2)**.5; return tint(v,v*.995,v*.985)
    def pave(p): v=.94+.12*noise(p,25,3); return tint(v,v*.99,v*.96)
    def grass(p): a,b=noise(p,60,4),noise(p,14,5); return tint(.86+.3*a*b,.9+.16*b,.8+.2*a)
    def soil(p): a,b=noise(p,90,6),noise(p,22,7); return tint(.94+.16*a,.93+.13*a,.9+.12*b)
    if 'asphalt' in g: surface(o,g['asphalt'],x0,y0,H,0.,ASPHALT,S_ROAD,road,flat)
    if 'walk' in g: surface(o,g['walk'],x0,y0,H,KH,PAVING,S_PAVING,pave)
    if 'median' in g: surface(o,g['median'],x0,y0,H,KH-.01,GRASS,S_GRASS,grass)
    if 'land' in g: surface(o,g['land'],x0,y0,H,KH-.05,DIRT,S_DIRT,soil)
    if 'park' in g: surface(o,g['park'],x0,y0,H,KH-.04,GRASS,S_GRASS,grass)
    near=w.raised.query(box); cutout=shapely.union_all([w.strips[k].poly for k in near if w.strips[k].t in('wall','trench')]).buffer(.45) if len(near) else None
    if 'asphalt' in g:                                      # kerbs, not where the road goes on as a ramp
        kt,kf=tint(1.04),tint(.8,.79,.77,.8)
        for p in edges(w.area['asphalt'] if 'asphalt' not in w.part else w.part['asphalt'][key],x0,y0):
            rows=[p]
            if cutout is not None and not cutout.is_empty:
                l=shapely.LineString(p).difference(cutout); rows=[np.array(q.coords) for q in shapely.get_parts(l) if q.geom_type=='LineString' and q.length>.3]
            for q in rows:
                # the edge of the square is no kerb
                m=(q[1:]+q[:-1])/2; on=(np.minimum(abs(m[:,0]-x0),abs(m[:,0]-x0-TILE))>1e-6)&(np.minimum(abs(m[:,1]-y0),abs(m[:,1]-y0-TILE))>1e-6)
                for a,b in runs(on):
                    r=q[a:b+2]
                    if len(r)>1: sweep(o,r,H(r),[(-0.,-.06),(.05,KH+.012),(.24,KH+.012),(.24,KH-.03)],[kf,kt,kf],KERB,S_CONCRETE,flip=False)
    if 'walk' in g:                                         # the outer edge of the pavement
        for p in edges(w.part['walk'][key] if 'walk' in w.part else g['walk'],x0,y0):
            m=(p[1:]+p[:-1])/2; on=(np.minimum(abs(m[:,0]-x0),abs(m[:,0]-x0-TILE))>1e-6)&(np.minimum(abs(m[:,1]-y0),abs(m[:,1]-y0-TILE))>1e-6)&(shapely.distance(shapely.points(m),w.part['solid'].get(key,shapely.Point(9e9,0)))>.1)
            for a,b in runs(on): r=p[a:b+2]; sweep(o,r,H(r),[(-.14,KH+.008),(0.,KH+.008),(0.,KH-.12)],tint(.94,.92,.88),KERB,S_NONE,flip=True)
    for k in w.of.get(key,()): strip(o,w.strips[k],w,x0,y0)
    for k in w.paint.get(key,()): paint(o,w.lines[k],flat,x0,y0,w)
    return key,o.done()
def runs(on):
    o=[];i=0;n=len(on)
    while i<n:
        if on[i]:
            j=i
            while j+1<n and on[j+1]: j+=1
            o.append((i,j)); i=j+1
        else: i+=1
    return o
# ---- bridges, ramps, cuts and tunnels ----------------------------------------------------------------
def rim(s,H):
    """left and right edge of a strip with heights; at its ends it meets the ground"""
    l=ln.shift(s.p,-s.half)[:,:2]; r=ln.shift(s.p,s.half)[:,:2]; z=s.top; zl,zr=z.copy(),z.copy()
    for k,end in((0,s.ends[0]),(-1,s.ends[1])):
        if end and abs(s.z[k])<.64: zl[k]=H(l[k:k+1] if k==0 else l[-1:])[0]; zr[k]=H(r[:1] if k==0 else r[-1:])[0]
    return l,r,zl,zr
def strip(o,s,w,x0,y0):
    H=w.H; l,r,zl,zr=s.rim; n=len(l); c=ln.cum(s.p[:,:2]); e=s.e; N=e.fwd+e.back; high=2 if s.k>0 else 0
    nrm=np.tile([0,0,1.],(2*n,1)); P=np.vstack([np.c_[l,zl],np.c_[r,zr]]); v=.97+.06*noise(P[:,:2],20,8)
    o.add(P,quads(n),nrm,tint(v,v,v*.99,.55 if s.t=='roof' else 1.),ASPHALT,S_ROAD,mode=high,wear=150,uv2=np.c_[np.r_[np.zeros(n),np.full(n,N)],np.zeros(2*n)])
    wall=tint(.98,.96,.93); dark=tint(.7,.69,.67,.75); cap=tint(1.08,1.07,1.04)
    for side,q,z,free in((-1,l,zl,s.free[0]),(1,r,zr,s.free[1])):
        for a,b in runs(free):
            p=q[a:b+2]; h=z[a:b+2]; g=H(p)-.3; flip=side<0
            if s.t in('wall','deck'):
                X=lambda x:side*x; low=(g-h) if s.t=='wall' else np.full(len(p),-1.25)
                # parapet: inner face, top, outer face down to the earth or to the edge of the deck
                sweep(o,p,h,[(0,0.),(X(.06),.82)],wall,CONCRETE,S_WALL,flip=flip,mode=high); sweep(o,p,h,[(X(.06),.82),(X(.30),.82)],cap,CONCRETE,S_WALL,flip=flip,mode=high)
                sweep(o,p,h,[(X(.30),.82),(X(.34),low)],wall,CONCRETE,S_WALL,flip=flip,mode=high)
            elif s.t=='trench':
                X=lambda x:side*x; top=np.maximum(g+.3+KH-h,.05)
                sweep(o,p,h,[(0,0.),(X(.10),top+.75)],wall,CONCRETE,S_WALL,flip=flip); sweep(o,p,h,[(X(.10),top+.75),(X(.36),top+.75)],cap,CONCRETE,S_WALL,flip=flip); sweep(o,p,h,[(X(.36),top+.75),(X(.36),top-.3)],wall,CONCRETE,S_WALL,flip=flip)
            else: sweep(o,p,h,[(0,0.),(side*.05,4.9)],tint(.9,.88,.84,.6),CONCRETE,S_WALL,flip=flip)
    if s.t=='deck':
        P=np.vstack([np.c_[ln.shift(s.p,-s.half-.34)[:,:2],s.top-1.25],np.c_[ln.shift(s.p,s.half+.34)[:,:2],s.top-1.25]]); o.add(P,quads(n,True),-nrm,dark,CONCRETE,S_WALL,mode=2)
        for p,d,top in s.columns: column(o,p,d,H(p[None])[0]-.4,top-1.25,s)
    if s.t=='roof':
        P=np.vstack([np.c_[l,zl+4.9],np.c_[r,zr+4.9]]); o.add(P,quads(n,True),-nrm,tint(.8,.79,.77,.5),CONCRETE,S_WALL)
        for k,end in((0,s.mouth[0]),(-1,s.mouth[1])):                # the wall over the mouth
            if not end: continue
            a,b=(l[k],r[k]); za=zl[k]+4.9; g=H(np.vstack([a,b])).max()+KH+.9; d=s.p[1,:2]-s.p[0,:2] if k==0 else s.p[-2,:2]-s.p[-1,:2]; d=-d/np.hypot(*d); a,b=(a,b) if k==0 else (b,a); u=(b-a)/np.hypot(*(b-a)); a=a-u*.5; b=b+u*.5; f=d*.06
            P=np.array([[*a+f,za],[*b+f,za],[*a+f,g],[*b+f,g],[*a-d*.3,g],[*b-d*.3,g],[*a-d*.3,g-1.2],[*b-d*.3,g-1.2]]); L=np.hypot(*(b-a))/3
            box(o,P,d,L,wall)
def box(o,P,d,L,col):
    for i,nn in((0,(*d,0)),(2,(0,0,1)),(4,(*-d,0))): q=P[i:i+4]; t=np.array([[0,2,1],[1,2,3]]); a=np.cross(q[2]-q[0],q[1]-q[0]); t=t if a@np.array(nn)>0 else t[:,[0,2,1]]; o.add(q,face(q,t,nn),np.tile(nn,(4,1)),col,CONCRETE,S_WALL,mode=0,uv=np.array([[0,0],[L,0],[0,1],[L,1.]]))
def face(q,t,nn):
    """clockwise seen from outside (x, y, height is a right-handed set; Unity's x, height, y is not)"""
    a=np.cross(q[t[0,1]]-q[t[0,0]],q[t[0,2]]-q[t[0,0]]); return t if a@np.array(nn)<0 else t[:,[0,2,1]]
def column(o,p,d,z0,z1,s):
    """round post with a broad head"""
    if z1-z0<2.5: return
    k=10; a=np.arange(k+1)/k*2*np.pi; c=np.c_[np.cos(a),np.sin(a)]; R=.62; P=np.vstack([np.c_[p+c*R,np.full(k+1,z0)],np.c_[p+c*R,np.full(k+1,z1-.75)]]); N=np.c_[np.vstack([c,c]),np.zeros(2*k+2)]
    t=quads(k+1); t=face(P,t[:1],N[0]) if False else t; f=np.cross(P[t[0,1]]-P[t[0,0]],P[t[0,2]]-P[t[0,0]]); t=t if f@N[0]<0 else t[:,[0,2,1]]
    o.add(P,t,N,tint(.95,.94,.91),CONCRETE,S_WALL,uv=np.c_[np.r_[a,a]*R/3,np.r_[np.zeros(k+1),np.full(k+1,(z1-z0)/3)]])
    u=np.array([-d[1],d[0]]); w=min(float(np.mean(s.half)),2.6); A,B=p-u*w,p+u*w; e=d*.7; z=z1-.75
    top=[A-e,B-e,B+e,A+e]
    for i in range(4): a_,b_=top[i],top[(i+1)%4]; m=(a_+b_)/2-p; m/=np.hypot(*m); q=np.array([[*a_,z],[*b_,z],[*a_,z1+.05],[*b_,z1+.05]]); t=np.array([[0,2,1],[1,2,3]]); o.add(q,face(q,t,(*m,0)),np.tile((*m,0),(4,1)),tint(.93,.92,.89),CONCRETE,S_WALL,uv=np.array([[0,0],[1,0],[0,.25],[1,.25]]))
    q=np.array([[*x,z] for x in(top[0],top[1],top[3],top[2])]); t=np.array([[0,2,1],[1,2,3]]); o.add(q,face(q,t,(0,0,-1)),np.tile((0,0,-1.),(4,1)),tint(.7,.69,.67,.7),CONCRETE,S_WALL,uv=np.array([[0,0],[1,0],[0,.5],[1,.5]]))
# ---- paint -----------------------------------------------------------------------------------------
U0,U1=.0075,.1175
class Line: __slots__=('l','r','v','z','high','uv','at')
def paint(o,m,flat,x0,y0,w):
    """band of paint: left and right points with the place on the sheet"""
    n=len(m.l); q=np.vstack([m.l,m.r])
    if m.z is None:
        z=np.empty(len(q)); i=np.clip(((q[:,0]-x0)//CELL).astype(int),0,7); j=np.clip(((q[:,1]-y0)//CELL).astype(int),0,7)
        for a,b in set(zip(i.tolist(),j.tolist())):
            k=(i==a)&(j==b); f=flat.get((a,b)); z[k]=w.H(q[k])
            if f is not None:
                best=np.full(k.sum(),9e9); zz=z[k]
                for P,t in f: y,bad=w_flat(P,t).z(q[k]); g=bad<best; zz[g]=y[g]; best=np.minimum(best,bad)
                z[k]=np.where(best<.2,zz,z[k])
    else: z=np.r_[m.z,m.z]
    o.add(np.c_[q,z+.018],quads(n),np.tile([0,0,1.],(2*n,1)),np.tile([126,126,125,128.],(2*n,1)),DECAL,S_NONE,mode=3 if m.high else 1,wear=235,extra=ASPHALT,uv=np.zeros((2*n,2))+[.5,0],uv2=m.uv)
_f={}
def w_flat(P,t):
    k=id(P)
    if k not in _f: _f[k]=Flat(P,t)
    return _f[k]
def band(p,half,z=None,vlen=7.,v0=0.):
    """line of paint of the given half width along p; z = heights (roads off the ground)"""
    m=Line(); n,_=ln.normals(p); m.l=p[:,:2]-n*half; m.r=p[:,:2]+n*half; c=ln.cum(p[:,:2])/vlen+v0; c=c-math.floor(c[0]); m.z=z; m.high=z is not None; m.uv=np.vstack([np.c_[np.full(len(p),U0),c],np.c_[np.full(len(p),U1),c]]); m.at=p[len(p)//2,:2]; return m
# ---- getting ready --------------------------------------------------------------------------------------
def by_tile(w,g):
    """a big area cut into the squares"""
    G=polys(g); T=shapely.STRtree(G); o={}; B=[shapely.box(w.x0+i*TILE,w.y0+j*TILE,w.x0+(i+1)*TILE,w.y0+(j+1)*TILE) for i in range(w.nx) for j in range(w.ny)]; a,b=T.query(B,predicate='intersects'); d=collections.defaultdict(list)
    for x,y in zip(a,b): d[x].append(y)
    for x,ys in d.items():
        c=B[x].bounds; q=shapely.union_all([shapely.make_valid(shapely.clip_by_rect(G[y],*c)) for y in ys]); q=[p for p in shapely.get_parts(q) if p.geom_type=='Polygon' and p.area>.02]
        if q: o[divmod(x,w.ny)]=shapely.MultiPolygon(q)
    return o
def prepare(E,Z,G,js,L,area,park=None,water=None,log=print):
    global W
    w=W=World(); w.H=H=Field(G,E,Z,area); w.area=area; w.strips=S=area['strips']; x0,y0,x1,y1=net.BOX; m=150; w.x0=math.floor((x0-m)/TILE)*TILE; w.y0=math.floor((y0-m)/TILE)*TILE; w.nx=math.ceil((x1+m-w.x0)/TILE); w.ny=math.ceil((y1+m-w.y0)/TILE)
    hi=area['high']; solid=shapely.union_all([area['asphalt'],area['median'],hi]); over=shapely.union_all([solid,area['walk']]); w.part={n:by_tile(w,area[n]) for n in('asphalt','median','walk')}; w.part['solid']=by_tile(w,solid); ov=by_tile(w,over.buffer(-.002)); pk=by_tile(w,park) if park is not None else {}; wa=by_tile(w,water) if water is not None else {}
    w.part['land']={};w.part['park']={};w.part['water']={}
    for i in range(w.nx):
        for j in range(w.ny):
            k=(i,j); g=shapely.box(w.x0+i*TILE,w.y0+j*TILE,w.x0+(i+1)*TILE,w.y0+(j+1)*TILE)
            if k in ov: g=g.difference(ov[k])
            if k in wa: w.part['water'][k]=g.intersection(wa[k]); g=g.difference(wa[k])
            if k in pk: w.part['park'][k]=g.intersection(pk[k]); g=g.difference(pk[k])
            w.part['land'][k]=g
    w.raised=shapely.STRtree([s.poly for s in S]); w.of=collections.defaultdict(list); gr=area['asphalt']; shapely.prepare(gr); R=[]
    key=lambda p:(int((p[0]-w.x0)//TILE),int((p[1]-w.y0)//TILE)); w.key=key
    for k,s in enumerate(S): s.top=G(s.p[:,:2])+s.z+.004*(k%3); s.rim=rim(s,H); w.of[key(s.p[len(s.p)//2])].append(k); s.free=[None,None]; s.columns=[]; s.caps=[]
    for side in(0,1):
        P=[];K=[];zz=[]
        for k,s in enumerate(S):
            e=s.rim[side]; n,_=ln.normals(s.p); q=(e[1:]+e[:-1])/2+(n[1:]+n[:-1])/2*(.5 if side else -.5); P.append(q); K.append(np.full(len(q),k)); z=s.rim[2+side]; zz.append((z[1:]+z[:-1])/2)
        P=np.vstack(P);K=np.concatenate(K);zz=np.concatenate(zz); pt=shapely.points(P); free=~(shapely.contains(gr,pt)&(abs(H(P)-zz)<.8)); a,b=w.raised.query(pt,predicate='intersects')
        for x,y in zip(a,b):
            if y==K[x]: continue
            s=S[y]; i=np.argmin(np.hypot(*(s.p[:,:2]-P[x]).T))
            if abs(s.top[i]-zz[x])<1.6: free[x]=False
        for k,s in enumerate(S): s.free[side]=free[K==k]
    # posts under the decks, not on a street below; the walls that close earth ramps and mouths of tunnels
    ends=collections.defaultdict(list)
    for s in S: ends[id(s.e)].append(s)
    for s in S:
        nb=[q for q in ends[id(s.e)] if q is not s]; a=any(q.b==s.a and q.t!=s.t for q in nb),any(q.a==s.b and q.t!=s.t for q in nb); s.mouth=(a[0] or s.a==0,a[1] or s.b==len(s.e.q)-1) if s.t=='roof' else a
        if s.t!='deck': continue
        c=ln.cum(s.p[:,:2]); n=max(1,round(c[-1]/24)); 
        for t in (np.arange(n)+.5)/n*c[-1]:
            for d in (0,3,-3,6,-6,9,-9):
                u=t+d
                if not 1<u<c[-1]-1: continue
                p=ln.along(s.p[:,:2],c,u); q=ln.along(s.p[:,:2],c,min(u+.5,c[-1])); 
                if gr.distance(shapely.Point(p))<1.4 or any(S[y] is not s and S[y].top[np.argmin(np.hypot(*(S[y].p[:,:2]-p).T))]<np.interp(u,c,s.top)-2 for y in w.raised.query(shapely.Point(p).buffer(1.5),predicate='intersects')): continue
                v=q-p; s.columns.append((p,v/np.hypot(*v),float(np.interp(u,c,s.top)))); break
    w.lines=[]; w.paint=collections.defaultdict(list)
    import paint as pa
    w.lines=pa.make(E,js,L,w)
    for k,m in enumerate(w.lines): w.paint[key(m.at)].append(k)
    w.keys=sorted(set(w.part['land'])|set(w.of)); log('squares',w.nx,w.ny,'lines of paint',len(w.lines),'posts',sum(len(s.columns) for s in S)); return w
def build(w,keys=None,workers=4):
    keys=keys or w.keys
    with Pool(workers) as p: return dict(p.imap_unordered(one,keys,chunksize=8))
