"""Asphalt, medians, pavements and land as outlines; roads high above or below the ground as own strips."""
import math,collections,numpy as np,shapely
from shapely import LineString,Polygon,Point
import lanes as ln
HIGH=.6
def widths(e):
    """half width at every point: where the number of lanes changes, the kerb moves over slowly"""
    h=np.full(len(e.q),e.half); c=ln.cum(e.q[:,:2])
    for l in getattr(e,'legs',None) or ():
        if len(l.j.legs)!=2 or l.j.inner or l.j.plain: continue
        m=(l.j.legs[1] if l is l.j.legs[0] else l.j.legs[0]).e.half; t=(c[-1]-c if l.atb else c)/max(l.cut,1); h=np.where(t<1,h+((m+h)/2-h)*(1-np.clip(t,0,1)),h)
    return h
def ribbon(p,half,extra=0.):
    l=ln.shift(p,-half-extra); r=ln.shift(p,half+extra); half=float(np.max(half)); g=Polygon(np.vstack([l[:,:2],r[::-1,:2]])); return g if g.is_valid else LineString(p[:,:2]).buffer(half+extra,cap_style='flat',quad_segs=3)
class Strip:
    """stretch of road off the ground: p with heights, lift above the ground, half width, bridge / tunnel / wall"""
def split(e,lift):
    """(start, end, kind) in points: kind 0 on the ground, 1 above, -1 below"""
    n=len(lift); k=np.where(lift>HIGH,1,np.where(lift<-HIGH,-1,0))
    if e.bridge and lift.max()>HIGH: k[:]=1
    if e.tunnel: k[:]=-1
    o=[];i=0
    while i<n-1:
        s=k[i] if k[i] else k[i+1]; j=i+1
        while j<n-1 and (k[j+1]==s or k[j]==s) and not(s==0 and k[j]): j+=1
        o.append((i,j,int(s))); i=j
    return o
CLEAR=4.7
def parts(e,z,a,b,k):
    """wall = stands on earth between walls, deck = free above the ground, trench = open below the ground, roof = under the ground"""
    free=(z>=CLEAR) if k>0 else (z<=-CLEAR-.2)&bool(e.tunnel); o=[];i=a
    while i<b:
        t=bool(free[i] and free[i+1]); j=i+1
        while j<b and bool(free[j] and free[j+1])==t: j+=1
        o.append((i,j,('deck' if t else 'wall') if k>0 else ('roof' if t else 'trench'))); i=j
    return o
def make(E,js,Z,log=print):
    ground=[];strips=[];lev=[]
    for e,z in zip(E,Z):
        w=widths(e)
        for a,b,k in split(e,z):
            p=e.q[a:b+1]; 
            if k==0: ground.append(ribbon(p,w[a:b+1]))
            else:
                for c,d,t in parts(e,z,a,b,k):
                    s=Strip(); s.e=e; s.p=e.q[c:d+1]; s.z=z[c:d+1]; s.k=k; s.t=t; s.half=w[c:d+1]; s.a=c; s.b=d; s.ends=(c==a,d==b); s.poly=ribbon(s.p,s.half); strips.append(s)
    A=shapely.union_all(shapely.set_precision(ground,.01)) if ground else Polygon()
    hi=shapely.union_all([s.poly for s in strips if s.t in('wall','trench')])
    # round kerbs in the corners of junctions; narrow strips between carriageways stay open
    fill=[]; T=shapely.STRtree(ground)
    for j in js:
        if j.plain: continue
        r=max([l.cut for l in j.legs]+[8.])+3; 
        if len(j.nodes)>1: r+=max(np.hypot(*(np.array(e.p[0])-j.p)) for e in j.inner) if j.inner else 0
        c=Point(j.p).buffer(min(r,60)); loc=shapely.union_all([ground[k] for k in T.query(c)]).intersection(c)
        R=7. if max((l.e.cls for l in j.legs),default=3)>=4 else 5.
        cl=loc.buffer(R,quad_segs=4).buffer(-R,quad_segs=4).intersection(c.buffer(-.5)); ext=cl.difference(loc)
        fill+=[g for g in shapely.get_parts(ext) if g.area>.05 and g.geom_type=='Polygon']
    A=shapely.union_all([A]+[f.buffer(.02) for f in fill]); A=A.buffer(-.15,quad_segs=2).buffer(.3,quad_segs=2).buffer(-.15,quad_segs=2).simplify(.04)
    if not hi.is_empty: A=A.difference(hi.buffer(.25,join_style='mitre'))
    A=shapely.union_all([g for g in shapely.get_parts(A) if g.area>4])
    # everything closed in between carriageways and narrower than 13 m is a green strip
    gap=A.union(hi).buffer(6.5,quad_segs=3).buffer(-6.5,quad_segs=3).difference(A.union(hi)); M=[g for g in shapely.get_parts(gap) if g.area>3 and g.geom_type=='Polygon' and g.buffer(-.35).area>.5]
    med=shapely.union_all(M) if M else Polygon(); solid=shapely.union_all([A,med,hi])
    walk=A.buffer(.01).union(med).buffer(4.6,quad_segs=4).buffer(3,quad_segs=3).buffer(-3,quad_segs=3).difference(solid.buffer(.005))
    walk=shapely.union_all([g for g in shapely.get_parts(walk) if g.area>6])
    log('asphalt',round(A.area/1e6,2),'km2 medians',len(M),round(med.area/1e4,1),'ha pavement',round(walk.area/1e4,1),'ha strips',len(strips))
    return dict(asphalt=A,median=med,walk=walk,strips=strips,high=hi,fill=fill)
