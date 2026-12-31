"""Curved sheets swept along the outline of a car: bumpers and noses with openings. Coordinates on the sheet: a = way along the outline (m, + right), h = height on the sheet (m)."""
from deep import *
from scipy.interpolate import PchipInterpolator
def clip(A,g,c,keep):
    """cuts attribute triangles A at the plane g.x=c (Unity axes); returns the part g.x>c where keep(P) says so, everything else whole"""
    P=U(A[0]);D=P@np.array(g,float)-c;o=[];V=np.concatenate([A[0].reshape(len(P),3,3),A[1],A[2],A[3]],2)
    side=(D>1e-6).any(1)&(D<-1e-6).any(1)&keep(P)
    for v,d in zip(V[side],D[side]):
        for s in(1,-1):
            q=[]
            for i in range(3):
                j=(i+1)%3;a,b=d[i]*s,d[j]*s
                if a>=0:q.append(v[i])
                if a*b<0:t=a/(a-b);q.append(v[i]*(1-t)+v[j]*t)
            for i in range(1,len(q)-1): o.append([q[0],q[i],q[i+1]])
    V=np.concatenate([V[~side],np.array(o).reshape(-1,3,V.shape[2])]);return V[...,:3],V[...,3:6],V[...,6:8],V[...,8:]
class Outline:
    """half outline (x>=0) from the middle to the side as (x,z); mirrored"""
    def __init__(s,pts,front=1):
        q=np.array(pts,float);q=np.r_[q[:0:-1]*[-1,1],q];l=np.r_[0,np.cumsum(np.hypot(*np.diff(q,axis=0).T))];l-=l[-1]/2;s.S=l[-1];s.fx,s.fz=PchipInterpolator(l,q[:,0]),PchipInterpolator(l,q[:,1]);s.front=front
        t=np.linspace(-s.S,s.S,801);n=s.n0(t);s.fn=[PchipInterpolator(t,nd.gaussian_filter1d(n[:,i],14,mode='nearest')) for i in(0,1)];g=np.linspace(0,s.S,2000);s.ax=lambda x:np.interp(np.abs(x),s.fx(g),g)*np.sign(x)
    def p(s,a): a=np.clip(a,-s.S,s.S);return np.stack([s.fx(a),s.fz(a)],-1)
    def n0(s,a): e=1e-3;d=s.p(np.clip(a+e,-s.S,s.S))-s.p(np.clip(a-e,-s.S,s.S));n=np.stack([d[...,1],-d[...,0]],-1);n/=np.linalg.norm(n,axis=-1,keepdims=True);return n*np.where((n[...,1:]*s.front)<-.2,-1,1) if False else n*(-1 if s.front>0 else 1)
    def n(s,a): a=np.clip(a,-s.S,s.S);v=np.stack([s.fn[0](a),s.fn[1](a)],-1);return v/np.linalg.norm(v,axis=-1,keepdims=True)
class Sheet(Lamp):
    """pos(a,h) -> points and outward normals; same tools as a lamp (windows, walls, balls). depth z goes into the car"""
    def __init__(s,pos,box=(0,0,1,1),sd=-1,mid=None):
        s.pos=pos;s.box=box;s.sd=sd;s.out=[];s.dep=lambda q:np.zeros(np.asarray(q).shape[:-1]);m=np.array(mid if mid is not None else [(box[0]+box[2])/2,(box[1]+box[3])/2])[None];n=s.nor(m)[0];r=(s.raw(m+[1e-3,0])-s.raw(m-[1e-3,0]))[0];r/=np.linalg.norm(r);s.F=(r,np.cross(n,r)*1.,-n)
    def raw(s,ab): return s.pos(ab[...,0],ab[...,1])
    def nor(s,ab):
        e=1e-3;a=s.raw(ab+[e,0])-s.raw(ab-[e,0]);b=s.raw(ab+[0,e])-s.raw(ab-[0,e]);n=np.cross(a,b);n/=np.maximum(np.linalg.norm(n,axis=-1,keepdims=True),1e-12);c=s.raw(ab);w=c-np.array([0,c[...,1].mean(),np.sign(c[...,2].mean())*.9]);return n*np.sign((n*w).sum(-1))[...,None]
    def p3(s,ab,z): return s.raw(ab)-s.nor(ab)*np.asarray(z)[...,None]
    def add(s,ab,zf,uv,code,ao=1.):
        z=zf(ab);P=s.p3(ab,z);N=s.nor(ab)
        s.put(P,N,uv,code,ao)
    def grid(s,A,H,sw,code=0,ao=1.,off=0.,holes=()):
        """regular net over a x h, crossed out where a hole is"""
        A,H=np.array(A),np.array(H);T=[]
        for i in range(len(A)-1):
            for j in range(len(H)-1): a,b,c,d=(A[i],H[j]),(A[i+1],H[j]),(A[i+1],H[j+1]),(A[i],H[j+1]);T+=[[a,b,c],[a,c,d]]
        T=np.array(T,float)
        if holes:
            k=np.zeros(len(T),bool);X=[]
            for g in holes: k|=shapely.intersects(shapely.polygons(T),g)
            G=shapely.unary_union([shapely.Polygon(t) for t in T[k]]).buffer(1e-6)
            for g in holes: G=G.difference(g)
            for g in(G.geoms if hasattr(G,'geoms') else [G]):
                if g.area>1e-6: X.append(cdt(g,H))
            T=np.concatenate([T[~k],*X])
        s.add(T,lambda q:np.full(q.shape[:-1],off),SW(sw,len(T)),code,ao)
def cdt(g,H):
    """triangles of a polygon with holes, cut at the rows H so the profile keeps its shape"""
    o=[]
    for a,b in zip(H,H[1:]):
        q=g.intersection(shapely.box(-9,a,9,b))
        for p in(q.geoms if hasattr(q,'geoms') else [q]):
            if p.geom_type!='Polygon' or p.area<1e-7: continue
            for t in shapely.constrained_delaunay_triangles(p).geoms: o.append(np.array(t.exterior.coords)[:3])
    return np.array(o)

def tidy(X):
    """without triangles that have no area; every normal has length 1 and looks to the front of its triangle"""
    P,N,T,C=[np.array(q,float) for q in X];g=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]);a=np.linalg.norm(g,axis=1);k=a>4e-8;P,N,T,C,g=P[k],N[k],T[k],C[k],g[k]/a[k][:,None];sg=np.sign(np.median((g*N.mean(1)).sum(1)));g*=sg
    L=np.linalg.norm(N,axis=2);N=N/np.maximum(L,1e-9)[...,None];b=(L<.3)|((N*g[:,None]).sum(2)<-.05);N[b]=np.repeat(g[:,None],3,1)[b];print('  tidy: dropped',(~k).sum(),'normals set',b.sum());return P,N,T,C
