"""What moves on the wings and the tail of a fighter: ailerons, flaps, tail planes, canards, rudders, nozzles that turn, and the outer wings and fins that can break off.
  python3 Blender/planes/surfaces.py <Assets> [ids]
Cuts them out of the near level of Planes/Models/<id>.kmesh right through the wing, closes the cuts, and writes <id>_move.kmesh: first everything together at rest (drawn
while the plane stands), then every part from its own hinge. The numbers go into "moves" of <id>.json: what it is ("kind": tip, aileron, flap, stab, canard, rudder, nozzle,
fin), on which "side" (1 right, -1 left, 0 middle), the hinge ("at") and its "axis" (to the right, or up), and the part that carries it ("under", -1 = the plane).
Comes after gear.py, levels.py, roof.py and lift.py. The skin is cut once: for another go take the kmesh and json of before. Unity space: x right, y up, z to the nose."""
import sys,os,json,math,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import gear as G
from roof import corners,part,level,add,count,flat
V=G.V
KINDS=['tip','aileron','flap','stab','canard','rudder','nozzle','fin']
GAP=.006
# plan: how the two other axes lie on paper, and which one is the thickness
WING=(0,2,1); FIN=(1,2,0)                                                                    # wing: x, z on paper, y thick. fin: y, z on paper, x thick
def half(axes,a,b,inside):
    """the plane through two places on paper, as (n, d) with n.p >= d on the side of `inside`"""
    a,b,c=map(lambda q:np.array(q,float),(a,b,inside)); e=(b-a)/np.linalg.norm(b-a); m=np.array([-e[1],e[0]]); m=m if m@(c-a)>0 else -m; n=np.zeros(3); n[axes[0]],n[axes[1]]=m; return tuple(n),float(m@a)
def shape(axes,poly,grow=0.):
    P=np.array(poly,float); m=P.mean(0); return [(n,d-grow) for n,d in (half(axes,a,b,m) for a,b in zip(P,np.roll(P,-1,0)))]
class Body:
    """the near level as a heap of polygons, each with its loose part"""
    def __init__(s,l):
        s.T,s.m=flat(l); c,s.lo,s.hi=G.loose(l); s.q=[corners(l,t) for t in s.T]; s.of=list(c); s.m=list(s.m)
    def near(s,which): return {n for n in range(len(s.lo)) if which(s.lo[n],s.hi[n])}
    def take(s,halves,parts=None):
        """cuts what lies inside all planes out of the body (of these loose parts only)"""
        q=[];m=[];o=[];good={}
        for Q,k,c in zip(s.q,s.m,s.of):
            if parts is not None and c not in parts: q.append(Q);m.append(k);o.append(c);continue
            a,b=part(Q,halves,None)
            for x in a: good.setdefault('glass' if k=='glass' else 'body',[]).append((x,c))
            for x in b: q.append(x);m.append(k);o.append(c)
        s.q,s.m,s.of=q,m,o; return good
    def level(s):
        g={}
        for Q,k in zip(s.q,s.m): g.setdefault('glass' if k=='glass' else 'body',[]).append(Q)
        return level(g)
def thick(H,axes,parts):
    """-> function: the two skins of a wing at a place on paper"""
    L=[(Q[[0,i,i+1]][:,:3]) for v in H.values() for Q,c in v if parts is None or c in parts for i in range(1,len(Q)-1)]; q=np.array(L); u,v,h=axes; a,b,c=q[:,0],q[:,1],q[:,2]; D=(b[:,u]-a[:,u])*(c[:,v]-a[:,v])-(c[:,u]-a[:,u])*(b[:,v]-a[:,v]); k=abs(D)>1e-8; a,b,c,D=a[k],b[k],c[k],D[k]
    def at(x,z):
        s=((x-a[:,u])*(c[:,v]-a[:,v])-(c[:,u]-a[:,u])*(z-a[:,v]))/D; t=((b[:,u]-a[:,u])*(z-a[:,v])-(x-a[:,u])*(b[:,v]-a[:,v]))/D; k=(s>=-1e-3)&(t>=-1e-3)&(s+t<=1.001); y=a[k,h]+s[k]*(b[k,h]-a[k,h])+t[k]*(c[k,h]-a[k,h]); return (y.min(),y.max()) if len(y) else None
    return at
def wall(s,at,axes,a,b,u,look,n=14):
    """closes a cut between two places on paper; look = the way the wall faces on paper"""
    a,b=np.array(a,float),np.array(b,float); R=[]
    for k in np.linspace(0,1,n*4+1):
        p=a+(b-a)*k; h=at(*(p+np.array(look)*-.004)) or at(*(p+np.array(look)*-.02))
        if h: R.append((p,h))
    if len(R)>n: R=[R[i] for i in np.unique(np.linspace(0,len(R)-1,n+1).astype(int))]
    w=np.zeros(3); w[axes[0]],w[axes[1]]=look
    def P(p,h): q=np.zeros(3); q[axes[0]],q[axes[1]],q[axes[2]]=p[0],p[1],h; return q
    for (p,h),(q,g) in zip(R,R[1:]):
        f=np.array([P(p,h[0]),P(q,g[0]),P(q,g[1]),P(p,h[1])]); s.face(f,u,w)
def out(axes,a,b,mid):
    e=np.array(b,float)-a; m=np.array([-e[1],e[0]])/np.linalg.norm(e); return m if m@(np.array(a)-mid)>0 else -m
class Kit:
    def __init__(s,l,plain,dark): s.b=Body(l); s.parts=[]; s.fixed=G.Shape(); s.plain=plain; s.dark=dark
    def cut(s,kind,side,axes,poly,at,axis,parts=None,under=-1,source=None,more=(),stub=None,walls=None,grip=()):
        """one part. poly = its outline on paper (convex; more = further ones), walls = the edges of it that cut through the skin (numbers), source = the part that it is cut out of"""
        b=s.b if source is None else s.parts[source]['b']; q=G.Shape(); H={}
        for p in (poly,)+tuple(more):
            h=b.take(shape(axes,p)+list(grip),parts)
            for m,x in h.items(): H.setdefault(m,[]).extend(x)
        if not H: raise SystemExit(f'{kind} {side}: nothing there')
        P=[np.array(x,float) for x in poly]; mid=np.mean(P,0); t=thick(H,axes,parts)
        for k in range(len(P)) if walls is None else walls:
            a,c=P[k],P[(k+1)%len(P)]; n=out(axes,a,c,mid); wall(q,t,axes,a-n*GAP,c-n*GAP,s.plain,n)
            hole=s.fixed if source is None else s.parts[source]['s']; wall(hole,t,axes,a,c,stub or s.plain,-n)
        z=Body.__new__(Body); z.q=[x for v in H.values() for x,_ in v]; z.of=[c for v in H.values() for _,c in v]; z.m=[m for m,v in H.items() for _ in v]; z.lo,z.hi=s.b.lo,s.b.hi
        s.parts.append(dict(kind=kind,side=side,at=V(*at),axis=V(*axis)/np.linalg.norm(axis),under=under,b=z,s=q)); return len(s.parts)-1
    def done(s):
        L=[]
        for p in s.parts: l=p['b'].level(); L.append(add(l,p['s'].level()) if p['s'].k else l)
        body=s.b.level(); body=add(body,s.fixed.level()) if s.fixed.k else body; J=[]
        rest=add(*L); R=[rest]
        for p,l in zip(s.parts,L):
            R.append(dict(l,p=l['p']-p['at'])); u=p['under']; at=p['at']-(s.parts[u]['at'] if u>=0 else 0); J.append(dict(kind=KINDS.index(p['kind']),side=p['side'],at=G.xyz(at),axis=G.xyz(p['axis']),under=u))
        return body,R,J
def both(f):
    for w in(1,-1): f(w)
def m(w,P): return [(w*x,z) for x,z in P] 
def lean(k,parts):
    """a fin: where its middle plane is, x = a y + b z + c"""
    P=np.concatenate([Q[:,:3] for Q,c in zip(k.b.q,k.b.of) if c in parts]); A=np.c_[P[:,1],P[:,2],np.ones(len(P))]; r=np.linalg.lstsq(A,P[:,0],rcond=None)[0]; return lambda y,z:V(r@[y,z,1],y,z)
# ---------- the four
def wing(k,parts,h0,h1,t0,t1,inner,cut,outer,y,tip,grip=()):
    """the line of the hinges from h0 to h1 and the back edge from t0 to t1, (x, z) each; flap from x=inner to cut, aileron from there to outer, the outer wing breaks at cut; tip = far outline"""
    H=lambda x:(x,h0[1]+(h1[1]-h0[1])*(x-h0[0])/(h1[0]-h0[0])); B=lambda x:(x,min(t0[1],t1[1])-.3)
    def side(w):
        p=lambda *P:m(w,P); q=(lambda x:parts(w)) if callable(parts) else (lambda x:parts); q=q(0)
        Y=lambda x:y[0]+(y[1]-y[0])*(x-h0[0])/(h1[0]-h0[0]); a=lambda x:V(w*H(x)[0],Y(x),H(x)[1]); ax=lambda u,v:(a(v)-a(u))*w
        n=k.cut('tip',w,WING,p((cut,tip[0]),(tip[2],tip[0]),(tip[2],tip[1]),(cut,tip[1])),a(cut),(0,0,1),q,walls=[3],stub=k.dark,grip=grip)
        k.cut('aileron',w,WING,p(H(cut),H(outer),B(outer),B(cut)),a((cut+outer)/2),ax(cut,outer),q,under=n,source=n,walls=[0,1,3],grip=grip)
        k.cut('flap',w,WING,p(H(inner),H(cut),B(cut),B(inner)),a((cut+inner)/2),ax(inner,cut),q,walls=[0,1,3],grip=grip)
    both(side)
def rudder(k,parts,w,foot,top,back,kind='rudder',fin=True):
    """foot, top = the ends of the hinge (y, z); back = z behind everything. fin: the whole fin breaks off and carries it"""
    F=lean(k,parts); n=-1
    if fin: n=k.cut('fin',w,FIN,[(foot[0],9),(9,9),(9,-12),(foot[0],-12)],F(foot[0],foot[1]+.9),(0,0,1),parts,walls=[3],stub=k.dark)
    e=(top[1]-foot[1])/(top[0]-foot[0]); a,b=(foot[0]+.10,foot[1]+.10*e),(top[0],top[1])
    k.cut(kind,w,FIN,[a,b,(b[0],back),(a[0],back)],F(*np.mean([a,b],0)),F(*b)-F(*a),parts,under=n,source=n if fin else None,walls=[0,3]+([1] if top[0]<k.b.hi[list(parts)[0]][1]-.06 else []))
def j10(k):
    main=k.b.near(lambda lo,hi:hi[0]>4.5 or lo[0]<-4.5); out_=main|k.b.near(lambda lo,hi:lo[0]>2.5 or hi[0]<-2.5)|k.b.near(lambda lo,hi:abs(lo[0]+hi[0])>2.5 and hi[0]-lo[0]>1.5 and lo[2]>-4.4 and hi[2]<-3)
    wing(k,out_,(.95,-3.5),(4.45,-3.5),(.95,-4.25),(4.45,-4.05),1.0,2.47,4.42,(-.32,-.38),(1.,-6.,5.2),grip=[((0,-1,0),-.05)])
    def canard(w): c=k.b.near(lambda lo,hi:lo[0]*w>.3 and hi[0]*w>.3 and .3<lo[1]<.6 and hi[2]>4 and lo[2]<1.9); k.cut('canard',w,WING,m(w,[(.3,5),(3,5),(3,1),(.3,1)]),(w*.62,.58,2.75),(1,0,0),c,walls=[])
    both(canard)
    c=set(k.b.near(lambda lo,hi:lo[0]>-.3 and hi[0]<.3 and hi[1]>1.3 and hi[2]<-2)); tall={c_ for c_,q in zip(k.b.of,k.b.q) if q[:,1].max()>2.5}; rudder(k,c|tall,0,(1.28,-5.72),(3.30,-6.62),-7.6)
def su57(k):
    w_=k.b.near(lambda lo,hi:hi[0]>6.5 or lo[0]<-6.5); far=w_|k.b.near(lambda lo,hi:(lo[0]>5.02 or hi[0]<-5.02))
    wing(k,far,(3.7,-4.5),(6.5,-3.98),(3.7,-5.3),(6.5,-4.8),3.74,5.02,6.42,(-.225,-.23),(1.,-6.,7.4))
    def tail(w):
        c=k.b.near(lambda lo,hi:min(lo[0]*w,hi[0]*w)>1.9 and max(lo[0]*w,hi[0]*w)>4.5 and lo[2]<-7 and hi[2]>-5); k.cut('stab',w,WING,m(w,[(1.5,-3.5),(5.5,-3.5),(5.5,-9),(1.5,-9)]),(w*2.3,-.2,-6.35),(1,0,0),c,walls=[])
        f=k.b.near(lambda lo,hi:min(lo[0]*w,hi[0]*w)>2.4 and hi[1]>2); F=lean(k,f); n=k.cut('fin',w,FIN,[(-1,9),(9,9),(9,-12),(-1,-12)],F(.15,-5.2),F(2.1,-5.75)-F(.15,-5.2),f,walls=[])
        e=k.b.near(lambda lo,hi:min(lo[0]*w,hi[0]*w)>.5 and max(lo[0]*w,hi[0]*w)<2.2 and lo[2]<-7 and hi[2]>2); at=V(w*1.35,-.155,-6.28)
        n=k.cut('nozzle',w,WING,m(w,[(.5,at[2]),(2.3,at[2]),(2.3,-9),(.5,-9)]),at,(1,0,0),e,walls=[]); k.parts[n]['s'].turned(at,(0,0,1),[(math.sin(t)*.545,math.cos(t)*.545) for t in np.linspace(-.5,1.1,7)],k.dark,22)
    both(tail)
def f22(k):
    main=k.b.near(lambda lo,hi:hi[0]>6.5 or lo[0]<-6.5)
    def tail(w):
        k.cut('stab',w,WING,m(w,[(2.02,-5.345),(5,-5.345),(5,-9),(2.02,-9)]),(w*2.02,.2,-6.75),(1,0,0),main,walls=[3])
        f=k.b.near(lambda lo,hi:min(lo[0]*w,hi[0]*w)>1 and hi[1]>2.9); rudder(k,f,w,(.42,-5.75),(3.0,-4.80),-7.6)
        e=k.b.near(lambda lo,hi:min(lo[0]*w,hi[0]*w)>.05 and max(lo[0]*w,hi[0]*w)<1.35 and lo[2]<-6.2 and hi[2]<-5); at=V(w*.70,.10,-5.35)
        n=k.cut('nozzle',w,WING,m(w,[(0,-4.5),(1.4,-4.5),(1.4,-7),(0,-7)]),at,(1,0,0),e,walls=[]); k.parts[n]['s'].turned(at,(1,0,0),[(-.46,.0),(-.46,.24),(.46,.24),(.46,0)],k.dark,14)
    both(tail)
    wing(k,main,(2.9,-4.52),(6.0,-3.47),(2.85,-5.3),(6.05,-4.2),2.88,4.62,5.95,(.25,.09),(1.5,-5.33,7.3))
def f35(k):
    main=k.b.near(lambda lo,hi:hi[0]>5.3 or lo[0]<-5.3)
    wing(k,main,(1.9,-3.2),(5.4,-2.33),(1.9,-3.95),(5.43,-3.05),2.05,3.72,5.25,(.29,.275),(1.,-4.3,5.9))
    def tail(w):
        k.cut('stab',w,WING,m(w,[(1.62,-4.63),(1.95,-4.38),(4.2,-4.38),(4.2,-5.45),(1.62,-5.45)]),(w*1.62,.31,-5.55),(1,0,0),main,walls=[4],more=[m(w,[(1.02,-5.45),(4.2,-5.45),(4.2,-7.6),(1.02,-7.6)])])
        f=k.b.near(lambda lo,hi:min(lo[0]*w,hi[0]*w)>1.2 and hi[1]>2.3); rudder(k,f,w,(.46,-4.80),(2.42,-5.95),-7.)
    both(tail)
ALL=dict(j10=(j10,None),su57=(su57,None),f22=(f22,None),f35=(f35,None))
def spot(A,i,l,want):
    """a plain place of its picture: the colour of the middle of the right wing, or the darkest"""
    from PIL import Image; im=np.asarray(Image.open(A+i+'_albedo.png').convert('RGB')).astype(float); h,w=im.shape[:2]; T=np.concatenate([t for _,t in l['s']]); u=l['u'][T].mean(1); c=im[np.clip(((1-u[:,1])*h).astype(int),0,h-1),np.clip((u[:,0]*w).astype(int),0,w-1)]; p=l['p'][T].mean(1)
    k=np.nonzero((abs(p[:,0])>want[0])&(p[:,2]<0))[0] if want else np.arange(len(T)); g=c.mean(1)
    if want: j=k[np.argmin(abs(c[k]-np.median(c[k],0)).sum(1))]
    else: j=k[np.argmin(abs(g[k]-34))]
    return tuple(u[j])
def make(A,i,say=print):
    l=G.read(A+i+'.kmesh')[0]; k=Kit(l,spot(A,i,l,(2.,)),spot(A,i,l,None)); ALL[i][0](k); body,R,J=k.done(); say(i,'near level',count(l),'->',count(body),'+ parts',[count(x) for x in R[1:]],'rest',count(R[0])); return body,R,J
if __name__=='__main__':
    A=sys.argv[1]+'/Planes/Models/'
    for i in sys.argv[2:] or list(ALL):
        D=json.load(open(A+i+'.json'))
        if 'moves' in D: print(i,'is done already, see the top of this file'); continue
        L=G.read(A+i+'.kmesh'); L[0],R,D['moves']=make(A,i)
        for s in R: s['c']=np.tile(np.array([255,0,0,255],'u1'),(len(s['p']),1))
        G.write(A+i+'.kmesh',L); G.write(A+i+'_move.kmesh',R); json.dump(D,open(A+i+'.json','w'),indent=1,ensure_ascii=False)
