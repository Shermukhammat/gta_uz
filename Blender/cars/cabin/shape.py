"""Small shapes for the insides of the cars. Everything is in Unity axes (x right, y up, z forward, metres); the outward normal
of a triangle is cross(b - a, c - a). A Bag collects triangles with normals and texture places."""
import numpy as np, math
from atlas import BOX
V3=lambda *a:np.array(a,float)
unit=lambda v:np.asarray(v,float)/max(1e-12,np.linalg.norm(v))
def cell(k): return ((k*24+12)/1024,12/1024)
def smooth(T,crease):
    fn=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]);u=fn/np.maximum(np.linalg.norm(fn,axis=1,keepdims=True),1e-14);a=np.empty(len(T)*3)
    for k in range(3):
        p=T[:,(k+1)%3]-T[:,k];q=T[:,(k+2)%3]-T[:,k];a[k::3]=np.arccos(np.clip((p*q).sum(1)/np.maximum(np.linalg.norm(p,axis=1)*np.linalg.norm(q,axis=1),1e-14),-1,1))
    _,inv=np.unique(np.round(T.reshape(-1,3)/3e-4).astype(np.int64),axis=0,return_inverse=True);inv=inv.ravel();o=np.argsort(inv,kind='stable');out=np.empty((len(T)*3,3));c=math.cos(math.radians(crease))
    for g in np.split(o,np.flatnonzero(np.diff(inv[o]))+1):
        U=u[g//3];N=(((U@U.T)>c)*a[g])@U;out[g]=N/np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-14)
    return out.reshape(-1,3,3)
class Bag:
    def __init__(s): s.v=[];s.n=[];s.uv=[]
    def add(s,T,c=None,uv=None,crease=42,face=None,away=None):
        """c = palette cell (or one per triangle), uv = (n,3,2). face / away = a point the surface looks at / away from (turns it when needed)"""
        T=np.asarray(T,float).reshape(-1,3,3)
        if uv is None:
            k=np.broadcast_to(np.asarray(c),(len(T),));uv=np.repeat(np.array([cell(int(q)) for q in k])[:,None],3,1)
        uv=np.asarray(uv,float).reshape(-1,3,2);fn=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]);ok=np.linalg.norm(fn,axis=1)>2e-9;T,uv,fn=T[ok],uv[ok],fn[ok]
        if len(T)==0:return s
        if face is not None or away is not None:
            m=T.mean(1);d=(np.asarray(face)-m) if face is not None else (m-np.asarray(away));w=(fn*d/np.maximum(np.linalg.norm(d,axis=1,keepdims=True),1e-9)).sum()
            if w<0:T=T[:,::-1];uv=uv[:,::-1]
        s.v.append(T);s.uv.append(uv);s.n.append(smooth(T,crease));return s
    def cat(s): return np.concatenate(s.v),np.concatenate(s.n),np.concatenate(s.uv)
    def tris(s): return sum(map(len,s.v))
    def join(s,o,mirror=False):
        """takes over another bag, mirrored to the other side of the car if wished"""
        for v,n,uv in zip(o.v,o.n,o.uv):
            if mirror: f=np.array([-1,1,1.]);v,n,uv=(v*f)[:,::-1],(n*f)[:,::-1],uv[:,::-1]
            s.v.append(v);s.n.append(n);s.uv.append(uv)
        return s
    def move(s,R=None,t=(0,0,0)):
        for i in range(len(s.v)):
            if R is not None: s.v[i]=s.v[i]@np.asarray(R).T;s.n[i]=s.n[i]@np.asarray(R).T
            s.v[i]=s.v[i]+np.asarray(t)
        return s
def quads(P):
    """P (nu,nv,3) -> triangles (nu-1)*(nv-1)*2, in the order u, v, 2"""
    P=np.asarray(P,float);a,b,c,d=P[:-1,:-1],P[1:,:-1],P[1:,1:],P[:-1,1:];return np.stack([np.stack([a,b,c],2),np.stack([a,c,d],2)],2).reshape(-1,3,3)
def spread(cells,nu): return np.tile(np.repeat(np.asarray(cells),2),nu-1)     # one cell per segment of v
def quv(P,box,fu=None,fv=None):
    """texture places for quads(P): the picture stretched over u (left to right) and v (top to bottom)"""
    nu,nv=P.shape[:2];x0,y0,x1,y1=box;fu=np.linspace(0,1,nu) if fu is None else np.asarray(fu,float);fv=np.linspace(0,1,nv) if fv is None else np.asarray(fv,float)
    G=np.stack(np.meshgrid((x0+1+(x1-x0-2)*fu)/1024,1-(y0+1+(y1-y0-2)*fv)/1024,indexing='ij'),-1);a,b,c,d=G[:-1,:-1],G[1:,:-1],G[1:,1:],G[:-1,1:];return np.stack([np.stack([a,b,c],2),np.stack([a,c,d],2)],2).reshape(-1,3,2)
def frame(n,up=(0,1,0)):
    """right, up, normal for a flat thing that is looked at from the side of n (right = right hand side of the person who looks)"""
    n=unit(n);r=unit(np.cross(np.asarray(up,float),-n));return r,np.cross(-n,r),n
def pic(B,c,n,w,h,box,up=(0,1,0)):
    r,u,n=frame(n,up);c=np.asarray(c,float);p=[c-r*w/2-u*h/2,c-r*w/2+u*h/2,c+r*w/2+u*h/2,c+r*w/2-u*h/2];x0,y0,x1,y1=BOX[box] if isinstance(box,str) else box;q=[(x0/1024,1-y1/1024),(x0/1024,1-y0/1024),(x1/1024,1-y0/1024),(x1/1024,1-y1/1024)]
    B.add([[p[0],p[1],p[2]],[p[0],p[2],p[3]]],uv=[[q[0],q[1],q[2]],[q[0],q[2],q[3]]],face=c+n)
def round_pic(B,c,n,rad,box,centre,pr,seg=28,up=(0,1,0)):
    """round cut-out of a picture: centre and pr are pixels inside the box"""
    r,u,n=frame(n,up);c=np.asarray(c,float);x0,y0=BOX[box][:2];a=np.linspace(0,2*np.pi,seg+1);P=c+rad*(np.cos(a)[:,None]*r+np.sin(a)[:,None]*u);Q=np.c_[(x0+centre[0]+pr*np.cos(a))/1024,1-(y0+centre[1]-pr*np.sin(a))/1024];q=((x0+centre[0])/1024,1-(y0+centre[1])/1024)
    B.add([[c,P[i],P[i+1]] for i in range(seg)],uv=[[q,Q[i],Q[i+1]] for i in range(seg)],face=c+n)
def lathe(B,c,n,prof,cells,seg=20,up=(0,1,0),crease=42,a0=0,a1=360):
    """prof = (radius, height along n) from outside to inside; cells = one per step of the profile"""
    r,u,n=frame(n,up);c=np.asarray(c,float);a=np.radians(np.linspace(a0,a1,seg+1));p=np.asarray(prof,float);P=c+(p[None,:,0,None]*(np.cos(a)[:,None,None]*r+np.sin(a)[:,None,None]*u))+p[None,:,1,None]*n;T=quads(P);k=spread(np.broadcast_to(cells,(len(p)-1,)),seg+1)
    nrm=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]).sum(0);m=T.mean(1)-c;rad=m-(m@n)[:,None]*n;fn=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]);dr=np.repeat(np.diff(p[:,0])[None],seg,0).ravel().repeat(2);dh=np.repeat(np.diff(p[:,1])[None],seg,0).ravel().repeat(2)
    # the outside of a turned profile is on the left of the walking direction (from outside, up and inwards)
    want=rad/np.maximum(np.linalg.norm(rad,axis=1,keepdims=True),1e-9)*dh[:,None]+n*(-dr)[:,None]
    if (fn*want).sum()<0:T=T[:,::-1]
    B.add(T,k,crease=crease)
def tube(B,path,rad,c,seg=8,closed=False,caps=True,flat=(1,1),crease=60,up=(0,1,0.01)):
    p=np.asarray(path,float);n=len(p);rad=np.broadcast_to(np.asarray(rad,float),(n,));t=np.roll(p,-1,0)-np.roll(p,1,0) if closed else np.gradient(p,axis=0);t/=np.linalg.norm(t,axis=1,keepdims=True);a=np.linspace(0,2*np.pi,seg+1);P=np.empty((n+closed,seg+1,3));x=None
    for i in range(n):
        x=np.cross(t[i],up) if x is None else x-(x@t[i])*t[i]
        x=unit(x);y=np.cross(t[i],x);P[i]=p[i]+rad[i]*(np.cos(a)[:,None]*x*flat[0]+np.sin(a)[:,None]*y*flat[1])
    if closed:P[n]=P[0]
    T=quads(P);m=np.repeat((p+np.roll(p,-1,0))[:n if closed else n-1]/2,seg*2,0);fn=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0])
    if (fn*(T.mean(1)-m)).sum()<0:T=T[:,::-1]
    B.add(T,c,crease=crease)
    if caps and not closed:
        for i,s in((0,-1),(n-1,1)):
            if rad[i]>1e-4: B.add([[p[i],P[i,k],P[i,k+1]] for k in range(seg)],c,face=p[i]+t[i]*s)
def rbox(B,c,size,cell_,r=.006,rot=None,seg=1,skip=()):
    """box with round edges. rot = 3 x 3, columns are its right, up and forward. skip = sides left out: 'x-','x+','y-' ..."""
    h=np.asarray(size,float)/2;r=min(r,h.min()*.98);c=np.asarray(c,float);G=[]
    if seg==0:                                 # small part: a plain box
        for ax in range(3):
            for sg in(-1,1):
                if 'xyz'[ax]+'-+'[sg>0] in skip: continue
                e=np.eye(3);a,u,v=e[ax]*sg*h[ax],e[(ax+1)%3]*h[(ax+1)%3],e[(ax+2)%3]*h[(ax+2)%3]*sg;G+=[[a-u-v,a+u-v,a+u+v],[a-u-v,a+u+v,a-u+v]]
        T=np.array(G);T=T if rot is None else T@np.asarray(rot,float).T;B.add(T+c,cell_,crease=20);return
    for ax in range(3):
        for sg in(-1,1):
            if 'xyz'[ax]+'-+'[sg>0] in skip: continue
            i,j=(ax+1)%3,(ax+2)%3;s=[np.sin(k*np.pi/4/seg) for k in range(seg+1)]
            def line(q): e=[-1]+[None]*0;return np.r_[[-(q-r)-r*v for v in [np.tan(k*np.pi/4/seg) for k in range(seg,0,-1)]],[-(q-r),q-r],[(q-r)+r*v for v in [np.tan(k*np.pi/4/seg) for k in range(1,seg+1)]]]
            U,W=np.meshgrid(line(h[i]),line(h[j]),indexing='ij');P=np.zeros(U.shape+(3,));P[...,i]=U;P[...,j]=W;P[...,ax]=sg*h[ax];core=np.clip(P,-(h-r),h-r);d=P-core;d/=np.maximum(np.linalg.norm(d,axis=-1,keepdims=True),1e-12);P=core+d*r;T=quads(P)
            if (np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0])[:,ax]).sum()*sg<0:T=T[:,::-1]
            G.append(T)
    T=np.concatenate(G);T=T if rot is None else T@np.asarray(rot,float).T;B.add(T+c,cell_,crease=58)
def tilt(deg):
    """columns right, up, forward after leaning the top forward by deg (as the wheel and the instruments do)"""
    a=math.radians(deg);return np.array([[1,0,0],[0,math.cos(a),-math.sin(a)],[0,math.sin(a),math.cos(a)]])
def yaw(deg):
    a=math.radians(deg);return np.array([[math.cos(a),0,math.sin(a)],[0,1,0],[-math.sin(a),0,math.cos(a)]])
def lerp(a,b,t): return a+(b-a)*t
def ease(t): t=np.clip(t,0,1);return t*t*(3-2*t)
