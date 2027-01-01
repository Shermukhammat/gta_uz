"""Levels 2 and 3 of a car (from 34 m and from 85 m): the near model is painted once from the side, from above, from the front and from behind
into free places of the car's own picture, and these pictures lie on a simple smooth closed shape. Lamps, grille, windows, gaps and number plate stay
sharp that way, however few triangles there are. levels.py uses this; everything is in Unity's axes (y up, z to the front, driver at x < 0).
  View     what one sees of a set of triangles from far away in one direction: colours, how near, lamps, parts
  field    a grid that knows how far each point is outside of the car, out of five views; nets makes its surface
  dress    gives each triangle of the simple shape the picture that sees it best"""
import math,numpy as np
from scipy import ndimage as nd
from scipy.sparse import coo_matrix,diags
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree
import meshopt as mo
FINE=3                                                                               # samples of a pixel of the picture in each direction
VIEWS=dict(side=((-1,0,0),(0,0,1),(0,1,0)),other=((1,0,0),(0,0,1),(0,1,0)),top=((0,1,0),(0,0,1),(1,0,0)),front=((0,0,1),(1,0,0),(0,1,0)),rear=((0,0,-1),(1,0,0),(0,1,0)))     # towards the one who looks, right, up
VIEWS={k:tuple(np.array(a,float) for a in v) for k,v in VIEWS.items()}; NAMES=list(VIEWS); PAINTED=('side','top','front','rear')                                                       # the right side wears the picture of the left one, mirrored
NARROW=dict(side=(.18,9),other=(.18,9),top=(.18,9),front=(.25,.3),rear=(.20,.3))    # openings narrower than this are filled, seen from there, by at most so much (metres): grilles, recesses, gaps beside a pillar, never the wheel houses
EDGE=4                                                                               # pixels around each picture that repeat its rim
DARK=np.array([(2*32+16)/1024,16/1024])                                              # the plain black of the pictures
BRIGHT=14                                                                            # the highest level of light a corner can have, see lamps.py
NUMBER=[0,1,10,1,2,3,11,12]                                                          # 01 A 123 BC: from this far nobody can read that all cars have the same
WEIGHTS=np.array([(a+1/3,b+1/3,5-a-b+1/3) for a in range(6) for b in range(6-a)]); WEIGHTS/=WEIGHTS.sum(1,keepdims=True)       # 21 places on a triangle
CLOSE=np.array([(a+1/3,b+1/3,10-a-b+1/3) for a in range(11) for b in range(11-a)]); CLOSE/=CLOSE.sum(1,keepdims=True)      # 66 places, for lamps
def drawn(P): return -np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0])                           # as in levels.py
def unit(a): return a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-12)
def codes(C): return np.floor(C[:,0,2]*255/16+1e-3).astype(int),np.floor(C[:,0,3]*255/16+1e-3).astype(int)          # lamp, part
def raster(q,z,W,H,step=3000000):
    """q (n,3,2) corners in pixels, z (n,3) how near they are -> for every pixel the triangle on top (-1 none), its weights and how near it is"""
    lo=np.maximum(np.ceil(q.min(1)-.5),0).astype(int); hi=np.minimum(np.floor(q.max(1)-.5),[W-1,H-1]).astype(int); s=np.maximum(hi-lo+1,0); n=s[:,0]*s[:,1]; I=np.flatnonzero(n>0); tri=np.full(W*H,-1); best=np.full(W*H,-1e9); wei=np.zeros((W*H,3)); a=0
    while a<len(I):
        b=a+max(1,int(np.searchsorted(np.cumsum(n[I[a:]]),step))); J=I[a:b]; m=n[J]; k=np.repeat(J,m); o=np.arange(len(k))-np.repeat(np.cumsum(m)-m,m); x=lo[k,0]+o%s[k,0]; y=lo[k,1]+o//s[k,0]; a=b
        A,B,C=q[k,0],q[k,1],q[k,2]; d=(B[:,0]-A[:,0])*(C[:,1]-A[:,1])-(C[:,0]-A[:,0])*(B[:,1]-A[:,1]); px,py=x+.5-A[:,0],y+.5-A[:,1]; ok=abs(d)>1e-9; d=np.where(ok,d,1); v=(px*(C[:,1]-A[:,1])-(C[:,0]-A[:,0])*py)/d; w=((B[:,0]-A[:,0])*py-px*(B[:,1]-A[:,1]))/d; ok&=(v>=-1e-6)&(w>=-1e-6)&(v+w<=1+1e-6)
        k,x,y,v,w=k[ok],x[ok],y[ok],v[ok],w[ok]; h=z[k,0]*(1-v-w)+z[k,1]*v+z[k,2]*w; p=y*W+x; r=np.lexsort((h,p)); p,h,k,v,w=p[r],h[r],k[r],v[r],w[r]; last=np.r_[p[1:]!=p[:-1],True] if len(p) else np.zeros(0,bool); p,h,k,v,w=p[last],h[last],k[last],v[last],w[last]; up=h>best[p]; p=p[up]; best[p]=h[up]; tri[p]=k[up]; wei[p]=np.stack([1-v-w,v,w],1)[up]
    return tri.reshape(H,W),wei.reshape(H,W,3),best.reshape(H,W)
def bilinear(A,uv):
    H,W=A.shape[:2]; x=uv[:,0]*W-.5; y=(1-uv[:,1])*H-.5; x0=np.floor(x).astype(int); y0=np.floor(y).astype(int); a,b=(x-x0)[:,None],(y-y0)[:,None]; g=lambda i,j: A[np.clip(j,0,H-1),np.clip(i,0,W-1)].astype(float); return (g(x0,y0)*(1-a)+g(x0+1,y0)*a)*(1-b)+(g(x0,y0+1)*(1-a)+g(x0+1,y0+1)*a)*b
def ramp(z,pixel,steep=1.2,most=.08):
    """small steps (a window that lies deeper than its frame) become slopes: a coarse grid would make ragged teeth of them"""
    o=z.copy(); ok=z>-8; a=np.where(ok,z,-9.)
    for _ in range(int(most/steep/pixel)+1):
        b=np.pad(a,1,constant_values=-9.); s,d=steep*pixel,steep*pixel*1.414; a=np.maximum.reduce([a,b[:-2,1:-1]-s,b[2:,1:-1]-s,b[1:-1,:-2]-s,b[1:-1,2:]-s,b[:-2,:-2]-d,b[:-2,2:]-d,b[2:,:-2]-d,b[2:,2:]-d])
    return np.where(ok,np.minimum(a,o+most),o)
def plate(A,uv):
    """the number on the plate, as UZCarPlate.hlsl writes it"""
    x,y=uv[:,0]*1024,(1-uv[:,1])*1024; small=x<49.6; s=(x-57.3)/22.6; s=np.where(s>1,np.maximum(1,s-.4425),s); s=np.where(s>4,np.maximum(4,s-.4425),s); slot=np.where(small,(x-13.4)/16.4,s); first=np.where(small,0,2); count=np.where(small,2,6); down=(y-30)*np.where(small,1.333,1.17)
    ok=(slot>=0)&(slot<count)&(abs(down)<25); c=np.array(NUMBER)[np.clip(first+np.floor(slot).astype(int),0,7)]; row=np.floor((c+4)/16); return bilinear(A,np.stack([np.where(ok,(c+4-16*row)*64+15+(slot%1)*34,x)/1024,1-np.where(ok,29.5+59*row+down,y)/1024],1))
class View:
    """the triangles X (P,N,T,C) as one sees them in one direction, scale pixels for a metre. A, M: colour and mask picture of the car, only for the ones that get painted"""
    def __init__(s,name,X,box,scale,A=None,M=None):
        P,N,T,C=X; s.d,s.r,s.u=VIEWS[name]; s.scale=scale; f=FINE; lo,hi=box; c=np.array([[a,b,e] for a in(lo[0],hi[0]) for b in(lo[1],hi[1]) for e in(lo[2],hi[2])]); s.x0,s.y1=(c@s.r).min(),(c@s.u).max(); s.W,s.H=(int(math.ceil(a*scale)) for a in((c@s.r).max()-s.x0,s.y1-(c@s.u).min()))
        k=np.flatnonzero(drawn(P)@s.d>1e-9); tri,w,z=raster(np.stack([(P[k]@s.r-s.x0)*scale*f,(s.y1-P[k]@s.u)*scale*f],2),P[k]@s.d,s.W*f,s.H*f); on=tri>=0; j=np.where(on,k[tri],0); cell=lambda a: a.reshape((s.H,f,s.W,f)+a.shape[2:]); cnt=cell(on.astype(float)).sum((1,3)); s.valid=cnt>0; mean=lambda a: np.where(s.valid[...,None],cell(a*on[...,None]).sum((1,3))/np.maximum(cnt,1)[...,None],0.); mix=lambda a: (w[...,None]*a[j]).sum(2)
        near=np.where(on,z,-9.).astype(np.float32); s.depth=cell(near).max((1,3)); e=int(.4*scale*f); close=lambda size: nd.grey_closing(np.pad(near,e,constant_values=-9.),size=(int(size*scale*f)|1,)*2)[e:-e,e:-e]; z=close(.07); hole=nd.binary_fill_holes(z>-8)&(z<=-8); s.closed=np.where(z>-8,np.minimum(close(NARROW[name][0]),z+NARROW[name][1]),np.where(hole,close(.36),-9.) if hole.any() else -9.); s.closed=ramp(s.closed,1/(scale*f)); s.skin=cell(s.closed).max((1,3))          # gaps between the panels and narrow openings are filled, and holes right through the skin (a pillar that belongs to the salon); nothing grows beyond the outline
        middle=(slice(f//2,None,f),)*2; lamp,part=codes(C); lamp=np.where(on,lamp[j],0); lamp[lamp==10]=0; s.lamp,s.part=lamp[middle],np.where(on,part[j],0)[middle]; rim=tuple(nd.distance_transform_edt(~s.valid,return_indices=True,return_distances=False)); s.normal=mean(mix(N))
        co=mix(C); soft=lambda a: nd.gaussian_filter(np.where(s.valid,a,0),.09*scale)/np.maximum(nd.gaussian_filter(s.valid.astype(float),.09*scale),1e-3); ao=mean(co[...,:2]); shade=soft(ao[...,0]); s.shade,s.dust=shade[rim],soft(ao[...,1])[rim]
        if A is None: return
        uv=(w[...,None]*T[j]).sum(2).reshape(-1,2); o=on.reshape(-1); a=np.zeros((o.size,3)); m=np.zeros((o.size,4)); a[o]=bilinear(A,uv[o]); m[o]=bilinear(M,uv[o]); q=T[j].mean(2); number=(on&(q[...,1]>1-60/1024)&(q[...,0]<.25)).reshape(-1)
        if number.any(): a[number]=plate(A,uv[number])
        gap=np.clip(co[...,0]/np.maximum(np.repeat(np.repeat(shade,f,0),f,1),.05),0,1.1)[...,None]; a=a.reshape(on.shape+(3,))*gap; m=m.reshape(on.shape+(4,)); m[...,3:]*=np.clip(gap*1.15,.25,1); m[...,2]=np.where(lamp>0,m[...,2]*np.clip(co[...,2]*255-lamp*16-1,0,BRIGHT-1)/(BRIGHT-1),0.)               # dark gaps go into the picture, light only comes from lamps; how bright each place of a lamp is (lamps.py) too, so the far triangles can all have the same level
        s.albedo,s.mask=np.clip(mean(a),0,255)[rim],np.clip(mean(m),0,255)[rim]
    def at(s,p): return (p@s.r-s.x0)*s.scale,(s.y1-p@s.u)*s.scale
    def pixel(s,p): x,y=s.at(p); return np.clip(y.astype(int),0,s.H-1),np.clip(x.astype(int),0,s.W-1)
    def off(s,y,x,d): return np.minimum(abs(s.depth[y,x]-d),abs(s.skin[y,x]-d))
def spots(used,sizes):
    """a free place in the picture for each size (w,h) -> x,y,turned"""
    u=used.copy(); r=[]
    for w,h in sizes:
        c=np.pad(np.cumsum(np.cumsum(u,0),1),((1,0),(1,0)))
        for a,b,t in((w,h,False),(h,w,True)):
            k=np.argwhere(c[b:,a:]-c[:-b,a:]-c[b:,:-a]+c[:-b,:-a]==0) if b<=len(u) and a<=len(u) else ()
            if len(k): y,x=k[0]; r.append((int(x),int(y),t)); u[y:y+b,x:x+a]=True; break
        else: return None
    return r
class Painted:
    """the pictures of a car, as large as they fit into what is free (used = pixels that are taken)"""
    def __init__(s,X,used,A,M):
        q=X[0].reshape(-1,3); s.box=(q.min(0),q.max(0)); L=s.box[1]-s.box[0]
        for s.scale in range(110,40,-5):
            at=spots(used,[(int(math.ceil(a*s.scale))+2*EDGE,int(math.ceil(b*s.scale))+2*EDGE) for a,b in((L[2],L[1]),(L[2],L[0]),(L[0],L[1]),(L[0],L[1]))])
            if at: break
        else: raise SystemExit('no room in the picture for the views')
        s.place=dict(zip(PAINTED,at)); s.v={n:View(n,X,s.box,s.scale,*((A,M) if n in PAINTED else ())) for n in NAMES}; s.albedo,s.mask=A.copy(),M.copy()
        for n,(x,y,t) in s.place.items():
            for img,big in((s.v[n].albedo,s.albedo),(s.v[n].mask,s.mask)): p=np.pad(img,((EDGE,EDGE),(EDGE,EDGE),(0,0)),mode='edge'); p=p.transpose(1,0,2) if t else p; big[y:y+p.shape[0],x:x+p.shape[1]]=np.clip(np.round(p),0,255)
        P,N=[],[]                                                                    # places and normals of everything that is seen well
        for v in s.v.values(): y,x=np.nonzero(v.valid); m=unit(v.normal[y,x]); ok=m@v.d>.45; P.append((v.r*(v.x0+(x[:,None]+.5)/v.scale)+v.u*(v.y1-(y[:,None]+.5)/v.scale)+v.d*v.depth[y,x][:,None])[ok]); N.append(m[ok])
        s.tree,s.normal=cKDTree(np.concatenate(P)),np.concatenate(N)
    def uv(s,name,p):
        if name=='other': name='side'; p=p*np.array([-1,1,1])
        v=s.v[name]; x,y=v.at(p); x0,y0,t=s.place[name]; x,y=np.clip(x,.5,v.W-.5)+EDGE,np.clip(y,.5,v.H-.5)+EDGE; x,y=(y,x) if t else (x,y); return np.stack([(x0+x)/1024,1-(y0+y)/1024],-1)
def field(views,box,h=.025,band=.05):
    """how far outside of the car every point of a grid is. It is outside when one of the five sees it in front of the car; the nearest skin counts, on both sides of it: that is the direction that sees it best"""
    lo,hi=box[0]-2.5*h,box[1]+2.5*h; n=np.ceil((hi-lo)/h).astype(int)+1; G=np.stack(np.meshgrid(*[lo[a]+h*np.arange(n[a]) for a in range(3)],indexing='ij'),-1); f=np.full(G.shape[:3],-1.); k=FINE
    for v in views:
        z=np.pad(v.closed,k*4,constant_values=-9.); x,y=v.at(G); x,y=x*k+k*4-.5,y*k+k*4-.5; x0,y0=np.floor(x).astype(int),np.floor(y).astype(int); ok=(x0>=0)&(y0>=0)&(x0<z.shape[1]-1)&(y0<z.shape[0]-1); H=np.full(f.shape,-9.); x0,y0,a,b=x0[ok],y0[ok],(x-x0)[ok],(y-y0)[ok]
        c=np.stack([z[y0,x0],z[y0,x0+1],z[y0+1,x0],z[y0+1,x0+1]]); H[ok]=np.where(c.max(0)-c.min(0)<.06,(c[0]*(1-a)+c[1]*a)*(1-b)+(c[2]*(1-a)+c[3]*a)*b,z[np.round(y[ok]).astype(int),np.round(x[ok]).astype(int)]); e=np.clip(G@v.d-H,-1.,band); f=np.where((e>0)&(f>0),np.minimum(e,f),np.maximum(e,f))
    k=np.ones((3,3,3)); k[1,1,1]=0
    for _ in range(3):                                                               # a point outside with nearly only inside around it is no hole but a slip of the grid, and the other way round
        full=nd.convolve((f<0).astype(float),k,mode='nearest'); f=np.where((f>=0)&(full>=14),-.3*h,np.where((f<0)&(full<=9),.3*h,f))
    return f,lo,h
def nets(f,lo,h):
    """the surface f = 0 as one closed skin (surface nets): a point in every cell it runs through, a square around every edge that changes its sign. Only its big pieces"""
    S=f<0; n=np.array(f.shape); acc=np.zeros(tuple(n-1)+(3,)); cnt=np.zeros(tuple(n-1)); cut=[]
    for a in range(3):
        A,B=[slice(None)]*3,[slice(None)]*3; A[a]=slice(0,-1); B[a]=slice(1,None); A,B=tuple(A),tuple(B); c=S[A]!=S[B]; I=np.argwhere(c); x=I.astype(float); x[:,a]+=f[A][c]/(f[A][c]-f[B][c]); cut.append((a,I,S[A][c])); b,e=[q for q in range(3) if q!=a]
        for u in(0,1):
            for v in(0,1): J=I.copy(); J[:,b]-=u; J[:,e]-=v; ok=((J>=0)&(J<n-1)).all(1); np.add.at(acc,tuple(J[ok].T),x[ok]); np.add.at(cnt,tuple(J[ok].T),1)
    use=cnt>0; idx=np.full(cnt.shape,-1); idx[use]=np.arange(use.sum()); V=lo+h*acc[use]/cnt[use][:,None]; Q=[]
    for a,I,inside in cut:
        b,e=(a+1)%3,(a+2)%3; ok=(I[:,b]>0)&(I[:,e]>0)&(I[:,b]<n[b]-1)&(I[:,e]<n[e]-1); I,inside=I[ok],inside[ok]; c=[]
        for u,v in((1,1),(0,1),(0,0),(1,0)): J=I.copy(); J[:,b]-=u; J[:,e]-=v; c.append(idx[tuple(J.T)])
        q=np.stack(c,1); q[inside]=q[inside][:,::-1]; Q.append(q)
    Q=np.concatenate(Q); F=np.concatenate([Q[:,[0,1,2]],Q[:,[0,2,3]]]); m,l=connected_components(coo_matrix((np.ones(len(F)*2),(np.r_[F[:,0],F[:,1]],np.r_[F[:,1],F[:,2]])),shape=(len(V),)*2),directed=False); c=np.bincount(l[F[:,0]],minlength=m); return V,F[(c>=.03*len(F))[l[F[:,0]]]]
def smooth(V,F,n=4,a=.5,b=-.52):
    E=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); E=np.concatenate([E,E[:,::-1]]); M=coo_matrix((np.ones(len(E)),(E[:,0],E[:,1])),shape=(len(V),)*2).tocsr(); M.data[:]=1; M=diags(1/np.maximum(np.asarray(M.sum(1)).ravel(),1))@M
    for _ in range(n):
        for w in(a,b): V=V+w*(M@V-V)
    return V
class Near(cKDTree):
    """places all over the near model, each with its triangle"""
    def __init__(s,X,every=.03):
        P=X[0]; F=drawn(P); n=np.clip(np.ceil(np.linalg.norm(F,axis=1)/2/every**2).astype(int),1,60); k=np.repeat(np.arange(len(P)),n); q=np.random.default_rng(1).random((len(k),2)); o=q.sum(1)>1; q[o]=1-q[o]; super().__init__(P[k,0]+q[:,:1]*(P[k,1]-P[k,0])+q[:,1:]*(P[k,2]-P[k,0])); s.tri,s.looks,s.X=k,unit(F)[k],X; c=np.floor(X[2].mean(1)*128).astype(int); s.cell=c[:,0]*1000+c[:,1]
    def colour(s,S,n):
        """what most of the near model around the places S has, that looks about in the direction n -> triangle or None"""
        d,j=s.query(S,6,distance_upper_bound=.15); ok=np.isfinite(d); d,j=d[ok],j[ok]
        if not len(j): return None
        g=s.tri[j]; _,i=np.unique(s.cell[g],return_inverse=True); return g[i.reshape(-1)==np.bincount(i.reshape(-1),(.25+np.clip(s.looks[j]@n,0,1))/(d+.01)).argmax()][0]
def bends(V,F,p,w=.05):
    """normals of the near model at the points of a net, times w: the simplifier keeps more points where the surface bends"""
    n=np.zeros_like(V); f=drawn(V[F]); [np.add.at(n,F[:,j],f) for j in range(3)]; n=unit(n); d,j=p.tree.query(V,10); q=p.normal[j]; g=np.exp(-(d/.02)**2)*np.clip((q*n[:,None]).sum(2)-.3,0,1); m=(q*g[...,None]).sum(1); o=g.sum(1)<=1e-3; m[o]=n[o]; return unit(m),[w]*3
def lamps(X,best,plain,p,size):
    """gives every triangle the job of the lamp in its picture. One that shows lamps with different jobs is halved until each piece shows nearly only one, or is this small (metres): turn light, brake light and headlight stay apart from far away too"""
    keep=[]; new=[]; n=0
    for k in range(len(X[0])):
        v=p.v[NAMES[best[k]]]; todo=[tuple(q[k] for q in X)] if not plain[k] else []
        if todo: y,x=v.pixel(CLOSE@X[0][k])
        if not todo or (v.lamp[y,x]>0).sum()<2: keep.append(k); continue
        while todo:
            t=todo.pop(); y,x=v.pixel(CLOSE@t[0]); c=np.bincount(v.lamp[y,x],minlength=16); c[0]=0; a=c.argmax(); l=np.linalg.norm(t[0]-np.roll(t[0],-1,0),axis=1)
            if c.sum()-c[a]<=5 or l.max()<size: C=t[3].copy(); C[:,2]=(a*16+BRIGHT if c.sum()>1 else 8)/255; new.append(t[:3]+(C,)); n+=c.sum()>1; continue
            j=l.argmax(); r=[j,(j+1)%3,(j+2)%3]; m=[(q[r[0]]+q[r[1]])/2 for q in t]; m[1]=unit(m[1]); todo+=[tuple(np.stack([q[r[0]],h,q[r[2]]]) for q,h in zip(t,m)),tuple(np.stack([h,q[r[1]],q[r[2]]]) for q,h in zip(t,m))]
    return tuple(np.concatenate([q[keep]]+([np.stack([t[h] for t in new])] if new else [])) for h,q in enumerate(X)),n
def dress(V,I,p,near,soft,wheels=()):
    """the shape V,I with the pictures p on it -> P,N,T,C and what happened. soft = metres over which the normals of the near model are taken together, wheels = middle and radius of each"""
    R=V[I]; n=unit(drawn(R)); low,high=p.box[0][1],p.box[1][1]; ok=~((n[:,1]<-.93)&(R[...,1].max(1)<low+.30)); I,R,n=I[ok],R[ok],n[ok]; m=len(R); S=np.einsum('sk,tkj->tsj',WEIGHTS,R); score=np.stack([n@p.v[a].d for a in NAMES],1); hit,own=np.zeros((2,m,len(NAMES))); part=np.zeros((m,len(NAMES),len(WEIGHTS)),int)
    for k,a in enumerate(NAMES):                                                     # hit: the near model is there too (or a hole in it that got filled, its picture repeats the rim). own: this direction sees this triangle of the simple shape, and nothing that lies far from it is in the picture there
        v=p.v[a]; y,x=v.pixel(S); d=S@v.d; f=np.flatnonzero(score[:,k]>1e-6); top=raster(np.stack([(R[f]@v.r-v.x0)*v.scale,(v.y1-R[f]@v.u)*v.scale],2),R[f]@v.d,v.W,v.H)[2]; off=v.off(y,x,d); hit[:,k]=((off<.05)&(v.skin[y,x]>-8)).mean(1); own[:,k]=((top[y,x]-d<.02+.012/np.maximum(score[:,k,None],.2))&(off<.2)).mean(1); part[:,k]=v.part[y,x]
    value=score*np.where((np.array(NAMES)=='top')&(R[...,1].mean(1)<low+.55*(high-low))[:,None],.75,1.); flat=score<=.25; good=np.where(score<=.02,-9,np.where(hit>=.6,np.where(flat,value-.3,value),np.where(flat,-9,np.where(own>=.6,value-1.2,np.where(hit>=.25,value-1.3,-9))))); house=np.any([(np.hypot(*(R.mean(1)-c_)[:,1:].T)<r_*1.3)&(np.linalg.norm((R-c_)[...,1:],axis=2).max(1)<r_*1.6) for c_,r_ in wheels],0) if len(wheels) else np.zeros(m,bool); good[house&(abs(n[:,0])<.6)]=-9; best=good.argmax(1); none=good.max(1)<-2;                                  # the walls around the wheels are dark
    T=np.zeros((m,3,2)); C=np.zeros((m,3,4)); i=np.arange(m)
    for k,a in enumerate(NAMES):
        j=np.flatnonzero((best==k)&~none); v=p.v[a]; y,x=v.pixel(R[j]); T[j]=p.uv(a,R[j]); C[j,:,0]=v.shade[y,x]; C[j,:,1]=v.dust[y,x]
    q=part[i,best]; q=np.where(q==0,15,q); C[...,2]=8/255; C[...,3]=(np.stack([(q==a).sum(1) for a in range(16)],1).argmax(1)*16+8)[:,None]/255
    for k in np.flatnonzero(none):                                                   # nobody sees it (wheel houses, below the bumpers): one colour of what is next to it
        b=None if house[k] else near.colour(S[k,::4],n[k])
        if b is None: T[k]=DARK; C[k]=(.3,.2,8/255,248/255)
        else: x=near.X; T[k]=x[2][b].mean(0); C[k,:,0]=min(.5,x[3][b,:,0].mean()); C[k,:,1]=x[3][b,:,1].mean(); C[k,:,2]=8/255; C[k,:,3]=x[3][b,0,3]
    at=[[] for _ in V]; area=np.linalg.norm(drawn(R),axis=1); N=np.zeros((m,3,3)); idx=p.tree.query_ball_point(R.reshape(-1,3),soft*2.2)
    for k,t in enumerate(I):
        for a in t: at[a].append(k)
    for k in range(m):                                                               # normals: those of the near model around the corner, on this side of an edge
        for j in range(3):
            a=np.array(at[I[k,j]]); a=a[n[a]@n[k]>.64]; g=unit((n[a]*area[a][:,None]).sum(0)); e=np.array(idx[3*k+j],int); N[k,j]=g
            if len(e):
                w=np.exp(-((p.tree.data[e]-R[k,j])**2).sum(1)/(2*soft*soft))*(p.normal[e]@g>.6)
                if w.sum()>.5: N[k,j]=unit((p.normal[e]*w[:,None]).sum(0))
    X,on=lamps((R,N,T,C),best,none,p,2.5*soft); return X,'pictures '+'/'.join(str(int(((best==k)&~none).sum())) for k in range(len(NAMES)))+' plain %d lamps %d'%(none.sum(),on)
def make(X,used,A,M,want,wheels=()):
    """X = what is seen of the near model from outside, without its mirrors. want = {level: (triangles, soft)} -> {level: (skin, dark body inside, text)}, new pictures, their scale"""
    p=Painted(X,used,A,M); near=Near(X); f,lo,h=field(p.v.values(),p.box); V,F=nets(f,lo,h); V=smooth(V,F); D,G=nets(f+.10,lo,h); r={}; w=bends(V,F,p)
    for l,(n,soft) in want.items():
        I,e=mo.simplify(V,F,n,*w,error=.2); skin,text=dress(V,I,p,near,soft,wheels); E,_=mo.simplify(D,G,110,error=.2); c=D[E]; k=len(E)                      # the dark body shows where a part of the car is gone or a window broken
        r[l]=(skin,(c,np.repeat(unit(drawn(c))[:,None],3,1),np.tile(DARK,(k,3,1)),np.tile(np.array([.12,.1,8/255,1.]),(k,3,1))),'%d off %.0f mm, %s'%(len(skin[0]),e*1000,text))
    return r,p.albedo.astype(np.uint8),p.mask.astype(np.uint8),p.scale
