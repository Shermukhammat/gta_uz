"""Shaped panels for dashboards: a sheet with any outline and holes that follows a curved surface, with round edges that go back to what is behind."""
import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
from shape import *
def smooth_line(P,n=4,r=.012,closed=True):
    """rounds the corners of an outline: every corner becomes n+1 points. A point (x, y, k) has its own radius k"""
    Q=[];m=len(P)
    for i in range(m):
        a,b,c=(np.array(P[(i+d)%m][:2],float) for d in(-1,0,1));k=P[i][2] if len(P[i])>2 else r;u,v=a-b,c-b;lu,lv=np.linalg.norm(u),np.linalg.norm(v);k=min(k,lu*.48,lv*.48);p,q=b+u/lu*k,b+v/lv*k
        for t in np.linspace(0,1,n+1): Q.append((1-t)**2*p+2*t*(1-t)*b+t*t*q)
    return np.array(Q)
def area(P): x,y=P.T;return .5*np.sum(x*np.roll(y,-1)-y*np.roll(x,-1))
def offset(P,d):
    """moves an outline outwards by d (d may be one number per point)"""
    e=np.roll(P,-1,0)-np.roll(P,1,0);n=np.c_[e[:,1],-e[:,0]];n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9);return P+n*np.sign(area(P))*np.reshape(d,(-1,1) if np.ndim(d) else (1,1))
def within(c,P):
    r=np.zeros(len(c),bool)
    for (x0,y0),(x1,y1) in zip(P,np.roll(P,-1,0)): r^=((y0>c[:,1])!=(y1>c[:,1]))&(c[:,0]<(x1-x0)*(c[:,1]-y0)/(y1-y0+1e-15)+x0)
    return r
def sheet(outline,holes,step=.03):
    """triangles (n,3,2) of the area"""
    L=[outline,*holes];V=np.concatenate(L);E=[];k=0
    for l in L: E+=[(k+i,k+(i+1)%len(l)) for i in range(len(l))];k+=len(l)
    lo,hi=outline.min(0),outline.max(0);g=np.stack(np.meshgrid(np.arange(lo[0]+step/2,hi[0],step),np.arange(lo[1]+step/2,hi[1],step)),-1).reshape(-1,2);ok=within(g,outline)
    for h in holes: ok&=~within(g,h)
    g=g[ok];d=np.sqrt(((g[:,None]-V[None])**2).sum(-1)).min(1);V=np.concatenate([V,g[d>step*.45]]);v,_,f,*_=delaunay_2d_cdt([Vector(p) for p in V],E,[],0,1e-6);v=np.array([tuple(p) for p in v]);T=v[np.array([q for q in f if len(q)==3])];c=T.mean(1);ok=within(c,outline)
    for h in holes: ok&=~within(c,h)
    return T[ok]
def lift(p,zf): p=np.asarray(p,float);return np.concatenate([p,np.asarray(zf(p[...,0],p[...,1]))[...,None]],-1)
def panel(B,outline,holes,zf,cell_,back=.03,edge=.004,rim=None,step=.03,look=(0,1.0,-2)):
    """zf(x, y) = z of the front. Around it a round edge (rim) and a side that goes back by `back` metres"""
    T=sheet(outline,holes,step);B.add(lift(T,zf),cell_,face=look,crease=40);o=outline;q=offset(o,edge*.7);q2=offset(o,edge);z=lambda p,d:lift(p,zf)+V3(0,0,d);P=np.stack([z(o,0),z(q,edge*.35),z(q2,edge),z(q2,back)],1);P=np.concatenate([P,P[:1]]);c=lift(o.mean(0)[None],zf)[0]+V3(0,0,.02);B.add(quads(P),spread([cell_ if rim is None else rim]*3,len(P)),away=c,crease=50)
def well(B,hole,zf,depth,cell_,rim=None,edge=.004,taper=0.):
    """walls of a hole: a round lip and the sides that go in (depth = metres or f(x, y) = z of the bottom)"""
    h=hole;q=offset(h,-edge*.7);q2=offset(h,-edge);q3=offset(h,-edge-taper);a=lift(h,zf);b=lift(q,zf)+V3(0,0,edge*.35);c=lift(q2,zf)+V3(0,0,edge);d=lift(q3,depth if callable(depth) else (lambda x,y:zf(x,y)+depth));P=np.stack([a,b,c,d],1);P=np.concatenate([P,P[:1]]);m=lift(h.mean(0)[None],zf)[0]+V3(0,0,-.05);r=cell_ if rim is None else rim;B.add(quads(P),spread([r,r,cell_],len(P)),face=m,crease=50)

def wooduv(T,box=(270,522,474,556),per=None):
    """places flat triangles (n,3,2) on the picture of wood"""
    lo,hi=T.reshape(-1,2).min(0),T.reshape(-1,2).max(0);w=max(per or .55,hi[0]-lo[0]);h=max(hi[1]-lo[1],.001);u=(T[...,0]-lo[0])/w;v=(T[...,1]-lo[1])/h;x0,y0,x1,y1=box;return np.stack([(x0+1.5+u*(x1-x0-3))/1024,1-(y1-1.5-v*(y1-y0-3))/1024],-1)
def woodpanel(B,outline,holes,zf,back=.006,edge=.002,rim=41,look=(0,1.0,-2)):
    T=sheet(outline,holes,.04);B.add(lift(T,zf),uv=wooduv(T),face=look,crease=40);o=outline;q=offset(o,edge);P=np.stack([lift(o,zf),lift(q,zf)+V3(0,0,edge),lift(q,zf)+V3(0,0,back)],1);P=np.concatenate([P,P[:1]]);B.add(quads(P),spread([rim]*2,len(P)),away=lift(o.mean(0)[None],zf)[0]+V3(0,0,.02),crease=50)
