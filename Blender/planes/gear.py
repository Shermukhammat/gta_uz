"""The landing gear of the planes: legs that fold in, doors cut out of the skin, dark wells behind them.
  python3 Blender/planes/gear.py <Assets> [ids]
Reads Planes/Models/<id>.kmesh (and for the two planes that came with wheels of their own those too), writes <id>_gear.kmesh and the
hinges into <id>.json. Level 0 of the file = all of it standing on the ground (one mesh for parked planes), the others = the parts that
move, in the order of "fold" in the json: {hinge, axis, down, up, from, to, lift}. Needs numpy and scipy only, can be run again.
All numbers in Unity space: x right, y up, z to the nose, metres, zero = middle of the plane."""
import sys,os,json,math,struct,numpy as np
V=lambda *a: np.array(a,float)
# ---------- files
def read(p):
    b=open(p,'rb').read(); assert b[:4]==b'KMSH',p; n=struct.unpack_from('<i',b,8)[0]; o=12; L=[]
    def take(t,k,w):
        nonlocal o; a=np.frombuffer(b,t,k*w,o).reshape(-1,w); o+=a.nbytes; return a
    for _ in range(n):
        c,s=struct.unpack_from('<ii',b,o); o+=8; l=dict(p=take('<f4',c,3).astype(float),n=take('i1',c,4)[:,:3]/127.,u=take('<f4',c,2).astype(float)); l['c']=take('u1',c,4); l['s']=[]
        for _ in range(s):
            k=struct.unpack_from('<i',b,o)[0]; o+=4; m=b[o:o+k].decode(); o+=k; k=struct.unpack_from('<i',b,o)[0]; o+=4; l['s'].append((m,take('<i4',k//3,3).astype(int)))
        L.append(l)
    return L
def write(p,L):
    with open(p,'wb') as f:
        f.write(b'KMSH'+struct.pack('<ii',1,len(L)))
        for l in L:
            n=len(l['p']); f.write(struct.pack('<ii',n,len(l['s']))+l['p'].astype('<f4').tobytes()); q=np.zeros((n,4),'i1'); q[:,:3]=np.clip(np.round(l['n']*127),-127,127); f.write(q.tobytes()+l['u'].astype('<f4').tobytes())
            f.write((l['c'] if 'c' in l else np.tile(np.array([255,0,0,255],'u1'),(n,1))).tobytes())
            for m,t in l['s']: f.write(struct.pack('<i',len(m))+m.encode()+struct.pack('<i',t.size)+t.astype('<i4').tobytes())
# ---------- shapes
class Shape:
    def __init__(s): s.p=[]; s.n=[]; s.u=[]; s.t=[]; s.k=0
    def add(s,p,n,u,t):
        p=np.asarray(p,float); s.p.append(p); s.n.append(np.asarray(n,float)); s.u.append(np.broadcast_to(np.asarray(u,float),(len(p),2))); s.t.append(np.asarray(t,int)+s.k); s.k+=len(p)
    def level(s):
        p=np.concatenate(s.p); n=np.concatenate(s.n); n=n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9); return dict(p=p,n=n,u=np.concatenate(s.u),s=[('body',np.concatenate(s.t))])
    # Unity: seen from outside the corners go clockwise, so cross(b-a,c-a) points to the viewer (left-handed space)
    def face(s,q,u,n=None):
        q=np.asarray(q,float); m=np.cross(q[1]-q[0],q[2]-q[0]); m/=np.linalg.norm(m)
        if n is not None and m@n<0: q=q[::-1]; m=-m
        s.add(q,np.tile(m,(len(q),1)),u,[(0,i,i+1) for i in range(1,len(q)-1)])
    def turned(s,c,ax,prof,u,n=18):
        """A lathe: prof = [(along, radius, sharp)], c = middle, ax = axis"""
        ax=V(*ax); ax/=np.linalg.norm(ax); e=np.cross(ax,[0,1,0] if abs(ax[1])<.9 else [1,0,0]); e/=np.linalg.norm(e); f=np.cross(ax,e); a=np.arange(n+1)*2*math.pi/n; ring=np.cos(a)[:,None]*e+np.sin(a)[:,None]*f
        for (x0,r0),(x1,r1),(m0,m1) in s._runs(prof):
            P=[];N=[]
            for x,r,(na,nr) in((x0,r0,m0),(x1,r1,m1)): P.append(c+ax*x+ring*r); N.append(ax*na+ring*nr)
            T=[]
            for i in range(n):
                q=(i,i+1,n+2+i,n+1+i); T+=[(q[0],q[1],q[2]),(q[0],q[2],q[3])]
            P=np.concatenate(P); N=np.concatenate(N); T=np.array(T); g=np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]]); ok=np.linalg.norm(g,axis=1)>1e-9; T=T[ok]; g=g[ok]
            bad=(g*N[T].mean(1)).sum(1)<0; T[bad]=T[bad][:,::-1]; s.add(P,N,u,T)
    @staticmethod
    def _runs(prof):
        P=[(a[0],a[1]) for a in prof]; sharp=[len(a)>2 and a[2] for a in prof]; D=[]
        for (x0,r0),(x1,r1) in zip(P,P[1:]): d=V(r1-r0,-(x1-x0)); D.append(-d/max(np.linalg.norm(d),1e-9))      # outward for a profile that runs along the axis
        for i,(a,b) in enumerate(zip(P,P[1:])):
            n0=D[i] if i==0 or sharp[i] else D[i]+D[i-1]; n1=D[i] if i==len(D)-1 or sharp[i+1] else D[i]+D[i+1]
            yield a,b,(n0/max(np.linalg.norm(n0),1e-9),n1/max(np.linalg.norm(n1),1e-9))
    def tube(s,a,b,r0,r1,u,n=10):
        a,b=V(*a),V(*b); L=np.linalg.norm(b-a); s.turned(a,b-a,[(0,0),(0,r0,1),(L,r1,1),(L,0)],u,n)
    def block(s,a,b,u):
        a,b=np.minimum(a,b),np.maximum(a,b)
        for k in range(3):
            i,j=[x for x in range(3) if x!=k]
            for v,sg in((a[k],-1),(b[k],1)):
                q=np.zeros((4,3)); q[:,k]=v; q[:,i]=(a[i],b[i],b[i],a[i]); q[:,j]=(a[j],a[j],b[j],b[j]); m=np.zeros(3); m[k]=sg; s.face(q,u,m)
    def beam(s,a,b,w,h,u):
        """A flat bar from a to b: w across, h high"""
        a,b=V(*a),V(*b); d=b-a; d/=np.linalg.norm(d); x=np.cross(d,[0,1,0] if abs(d[1])<.9 else [0,0,1]); x/=np.linalg.norm(x); y=np.cross(x,d); C=[a+x*i*w/2+y*j*h/2+ (b-a)*k for k in(0,1) for i,j in((-1,-1),(1,-1),(1,1),(-1,1))]; C=np.array(C); m=C.mean(0)
        for f in((0,1,2,3),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)): q=C[list(f)]; s.face(q,u,q.mean(0)-m)
    def wheel(s,c,r,w,U,low=False,hub=.56):
        h=w/2
        if low: s.turned(c,(1,0,0),[(-h*.9,hub*r,1),(-h,r*.82),(-h*.55,r),(h*.55,r),(h,r*.82),(h*.9,hub*r,1)],U['tyre'],10); [s.turned(c,(1,0,0),[(q*h*.9,hub*r,1),(q*h*.8,0)],U['metal'],8) for q in(-1,1)]; return
        s.turned(c,(1,0,0),[(-h*.72,hub*r,1),(-h*.98,r*.72),(-h*.88,r*.93),(-h*.42,r),(h*.42,r),(h*.88,r*.93),(h*.98,r*.72),(h*.72,hub*r,1)],U['tyre'],20)
        for q in(-1,1): s.turned(c,(1,0,0),[(q*h*.72,hub*r,1),(q*h*.80,hub*r*.90,1),(q*h*.40,hub*r*.66,1),(q*h*.66,hub*r*.30,1),(q*h*.72,0)],U['metal'],14)
def merged(shapes):
    L=[x.level() for x in shapes]; k=0; T=[]
    for l in L: T.append(l['s'][0][1]+k); k+=len(l['p'])
    return dict(p=np.concatenate([l['p'] for l in L]),n=np.concatenate([l['n'] for l in L]),u=np.concatenate([l['u'] for l in L]),s=[('body',np.concatenate(T))])
def turn(l,h,axis,deg,lift=0.):
    """As Unity does it: Quaternion.AngleAxis is clockwise seen along the axis in its left-handed space = the usual formula with the same numbers"""
    a=math.radians(deg); k=V(*axis); k/=np.linalg.norm(k); K=np.array([[0,-k[2],k[1]],[k[2],0,-k[0]],[-k[1],k[0],0]]); R=np.eye(3)+math.sin(a)*K+(1-math.cos(a))*K@K
    q=dict(l); q['p']=(l['p']-h)@R.T+h+V(0,lift,0); q['n']=l['n']@R.T; return q
# ---------- skin
def clip(Q,k,v,s):
    """keeps what lies on the side s of the plane coordinate k = v; Q = (corners, 8): place, normal, picture"""
    out=[]
    for i in range(len(Q)):
        a,b=Q[i],Q[(i+1)%len(Q)]; da,db=(a[k]-v)*s,(b[k]-v)*s
        if da>=0: out.append(a)
        if (da>=0)!=(db>=0): out.append(a+(b-a)*(da/(da-db)))
    return out
def skin(body,x0,x1,z0,z1,bot,slope=-.45):
    """the lowest skin inside a rectangle seen from below -> list of polygons"""
    P,N,U=body['p'],body['n'],body['u']; T=np.concatenate([t for _,t in body['s']]); g=np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]]); g/=np.maximum(np.linalg.norm(g,axis=1,keepdims=True),1e-12); lo,hi=P[T].min(1),P[T].max(1)
    k=(g[:,1]<slope)&(hi[:,0]>x0)&(lo[:,0]<x1)&(hi[:,2]>z0)&(lo[:,2]<z1); R=[]
    for t in T[k]:
        Q=list(np.concatenate([P[t],N[t],U[t]],1))
        for a,v,s in((0,x0,1),(0,x1,-1),(2,z0,1),(2,z1,-1)):
            Q=clip(Q,a,v,s)
            if len(Q)<3: break
        if len(Q)<3: continue
        Q=np.array(Q); m=Q[:,:3].mean(0)
        if m[1]<bot(m[0],m[2])+.07: R.append(Q)
    return R
def sheet(s,polys,off,u=None,back=False,flip=False):
    for Q in polys:
        Q=Q[::-1] if flip else Q
        n=Q[:,3:6]/np.maximum(np.linalg.norm(Q[:,3:6],axis=1,keepdims=True),1e-9); n=np.where((n[:,1:2]<-.1),n,V(0,-1,0)); p=Q[:,:3]+n*off; t=np.array([(0,i,i+1) for i in range(1,len(Q)-1)])
        s.add(p,-n if back else n,Q[:,6:8] if u is None else np.tile(u,(len(Q),1)),t[:,::-1] if back else t)
def hull(body):
    P=body['p']; Q_=.04 if np.ptp(P[:,2])<25 else .08; W=P[np.concatenate([t for _,t in body['s']])]; lo=P.min(0)-.1; n=np.ceil((P.max(0)+.1-lo)/Q_).astype(int); bot=np.full((n[0],n[2]),np.inf); top=-bot; e=np.linalg.norm(W-np.roll(W,1,1),axis=2).max(1); k=np.clip(np.ceil(e/Q_*2).astype(int),1,900)
    for m in np.unique(k):
        t=W[k==m]; i,j=np.meshgrid(np.arange(m+1),np.arange(m+1)); q=(i+j)<=m; a=i[q]/m; b=j[q]/m; st=max(1,int(1e6//len(a)))
        for c in range(0,len(t),st):
            v=t[c:c+st]; p=(v[:,None,0]*(1-a-b)[None,:,None]+v[:,None,1]*a[None,:,None]+v[:,None,2]*b[None,:,None]).reshape(-1,3); x=((p[:,0]-lo[0])/Q_).astype(int); z=((p[:,2]-lo[2])/Q_).astype(int); np.minimum.at(bot,(x,z),p[:,1]); np.maximum.at(top,(x,z),p[:,1])
    def at(m,x,z):
        i=((np.asarray(x)-lo[0])/Q_).astype(int); j=((np.asarray(z)-lo[2])/Q_).astype(int); ok=(i>=0)&(j>=0)&(i<n[0])&(j<n[2]); r=np.where(ok,m[np.clip(i,0,n[0]-1),np.clip(j,0,n[2]-1)],np.nan); return r
    return lambda x,z: at(bot,x,z),lambda x,z: at(top,x,z)

# ---------- one leg: T = where it hangs, A = middle of its wheels
def leg(g,U,low=False,axis=None):
    s=Shape(); T,A,r,w,k,R=V(*g['T']),V(*g['A']),g['r'],g['w'],g['kind'],g['R']; n=6 if low else 12; side=-1. if A[0]>.1 else 1.
    B=A+(V(side*(w/2+R*1.15),0,0) if k=='one' else V(0,r+R*.9,0) if k=='fork' else 0); d=B-T; L=np.linalg.norm(d); e=d/L
    s.tube(T-e*R*.6,T+d*.60,R,R,U['metal'],n); s.tube(T+d*.58,B,R*.62,R*.62,U['metal'],n)
    if not low: s.tube(T+d*.555,T+d*.615,R*1.22,R*1.22,U['metal'],n); s.tube(T+d*.05,T+d*.12,R*1.15,R*1.15,U['metal'],n)
    b=V(0,0,-1.) if k!='bogie' else V(0,0,1.); at=T+d*.60; low_=T+d*(.97 if k!='bogie' else .93); knee=(at+low_)/2+b*(R*3.4)          # the scissors that keep the wheels straight
    if not low: s.beam(at+b*R*.9,knee,R*1.0,R*.42,U['metal']); s.beam(knee,low_+b*R*.5,R*.8,R*.36,U['metal'])
    if k=='one': s.tube(B+V(side*R,0,0),A-V(side*w*.2,0,0),R*.8,R*.55,U['metal'],n); s.wheel(A,r,w,U,low)
    if k=='twin':
        q=w/2+R*1.0; s.tube(A-V(q+w*.2,0,0),A+V(q+w*.2,0,0),R*.55,R*.55,U['metal'],n); [s.wheel(A+V(x*q,0,0),r,w,U,low) for x in(-1,1)]
    if k=='fork':
        q=w/2+R*.45; s.block(B-V(q+R*.3,R*.45,R*.7),B+V(q+R*.3,R*.45,R*.7),U['metal'])
        for x in(-1,1): s.beam(B+V(x*q,0,0),A+V(x*q,-R*.6,0),R*.5,R*1.1,U['metal'])
        s.wheel(A,r,w,U,low)
    if k=='bogie':
        h=g['base']/2; q=g['gap']/2; s.beam(A-V(0,0,h+R*.4),A+V(0,0,h+R*.4),R*1.3,R*1.5,U['metal'])
        for z in(-h,h): s.tube(A+V(-q-w*.3,0,z),A+V(q+w*.3,0,z),R*.5,R*.5,U['metal'],n); [s.wheel(A+V(x*q,0,z),r,w,U,low) for x in(-1,1)]
    if axis is not None:                                                # braces end on the line that it turns about, so they stay put there
        a=V(*axis); a/=np.linalg.norm(a); f=g.get('brace',L*.32)
        for x in((-1,1) if abs(A[0])<.1 or k=='bogie' else (g.get('side',1),)): s.tube(T+a*x*f,T+d*.52,R*.48,R*.48,U['metal'],max(5,n-4))
        if not low: s.tube(T-a*(R*1.5 if k=='one' else f*.9),T+a*f*.9,R*.72,R*.72,U['metal'],n)
    if k in('twin','fork') and g.get('lamp',1) and not low: c=T+d*.42+V(0,0,R*1.9); s.turned(c,(0,0,1),[(-R*.9,0),(-R*.9,R*.8,1),(R*.9,R*1.25,1),(R*.8,R*1.05,1),(R*.5,0)],U.get('lamp',U['door']),n); s.tube(c-V(0,0,R*.8),T+d*.42,R*.4,R*.4,U['metal'],6)
    return s
# ---------- where it goes: the turn about T that puts all of it between belly and back
def rot(axis,deg):
    a=math.radians(deg); k=V(*axis); k/=np.linalg.norm(k); K=np.array([[0,-k[2],k[1]],[k[2],0,-k[0]],[-k[1],k[0],0]]); return np.eye(3)+math.sin(a)*K+(1-math.cos(a))*K@K
def fold(pts,T,A,want,bot,top,half,m=.05):
    """-> axis, degrees, shift, how far the worst corner sticks out. Tries directions for the leg and for the axle."""
    T,A=V(*T),V(*A); d0=A-T; L=np.linalg.norm(d0); d0/=L; a0=V(1,0,0); mid=abs(A[0])<.1; c0=a0@d0; best=None; X=pts-T
    e0=a0-c0*d0; e0/=np.linalg.norm(e0); F0=np.stack([d0,e0,np.cross(d0,e0)],1)
    xs=[0.] if mid else np.arange(.1,half,.1); zs={'fwd':T[2]+L*np.arange(.72,1.05,.06),'back':T[2]-L*np.arange(.72,1.05,.06),'in':T[2]+L*np.arange(-.35,.36,.07)}[want]
    for x in xs:
        for z in zs:
            lo,hi=float(bot(x,z)),float(top(x,z))
            if not(hi-lo>.1): continue
            for y in np.linspace(lo,hi,9)[1:-1]:
                F=V(x,y,z); d1=F-T; l=np.linalg.norm(d1); miss=abs(l-L)
                if miss>L*.16 or l<.1: continue
                d1/=l; u=np.cross(d1,V(0,1,0)); u/=np.linalg.norm(u); v=np.cross(d1,u); s0=math.sqrt(1-c0*c0)
                for spin in([0.,math.pi] if mid else np.arange(0,2*math.pi,math.pi/8)):
                    e1=u*math.cos(spin)+v*math.sin(spin); R=np.stack([d1,e1,np.cross(d1,e1)],1)@F0.T; ang=math.degrees(math.acos(np.clip((np.trace(R)-1)/2,-1,1)))
                    if ang>125 or ang<50: continue
                    sh=F-(R@(A-T)+T); P=X@R.T+T+sh; b,t=bot(P[:,0],P[:,2]),top(P[:,0],P[:,2]); o=np.maximum(np.maximum(b+m-P[:,1],P[:,1]-t+m*.6),0); o=np.where(np.isnan(o)|np.isinf(o),.6,o)
                    if not mid: o=np.maximum(o,np.maximum(.03-P[:,0],0)*1.5)
                    cost=o.max()*3+o.mean()*12+np.linalg.norm(sh)*.25+max(0,ang-95)*.004
                    if best is None or cost<best[0]: best=(cost,R,sh,o.max(),ang)
    if best is None: return None
    _,R,sh,out,ang=best; ax=V(R[2,1]-R[1,2],R[0,2]-R[2,0],R[1,0]-R[0,1]); ax/=np.linalg.norm(ax); return ax,ang,sh,out
# ---------- doors: the plane's own skin, with a back and a rim
def panel(s,polys,rect,th,U,off=.02):
    x0,x1,z0,z1=rect; out=[]
    for Q in polys:
        n=Q[:,3:6]/np.maximum(np.linalg.norm(Q[:,3:6],axis=1,keepdims=True),1e-9); n=np.where(n[:,1:2]<-.1,n,V(0,-1,0)); a=Q[:,:3]+n*off; b=a-n*th; t=np.array([(0,i,i+1) for i in range(1,len(Q)-1)])
        g=np.cross(a[1]-a[0],a[2]-a[0]); t=t if g@n[0]>0 else t[:,::-1]; s.add(a,n,Q[:,6:8],t); s.add(b,-n,U['door'],t[:,::-1])
        for i in range(len(Q)):
            j=(i+1)%len(Q); p,q=Q[i],Q[j]
            for k,v,sg in((0,x0,-1),(0,x1,1),(2,z0,-1),(2,z1,1)):
                if abs(p[k]-v)<1e-6 and abs(q[k]-v)<1e-6 and np.linalg.norm(p[:3]-q[:3])>1e-4: m=np.zeros(3); m[k]=sg; s.face([a[i],a[j],b[j],b[i]],U['door'],m)
def mirror(l): q=dict(l); q['p']=l['p']*V(-1,1,1); q['n']=l['n']*V(-1,1,1); q['s']=[(m,t[:,::-1]) for m,t in l['s']]; return q
def join(L):
    k=0; T=[]
    for l in L: T.append(np.concatenate([t for _,t in l['s']])+k); k+=len(l['p'])
    return dict(p=np.concatenate([l['p'] for l in L]),n=np.concatenate([l['n'] for l in L]),u=np.concatenate([l['u'] for l in L]),s=[('body',np.concatenate(T))])

# ---------- two planes came with wheels of their own: out with them, and lids over the open bays
def loose(l,tol=2e-3):
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    P=l['p']; T=np.concatenate([t for _,t in l['s']]); w=np.unique(np.round(P/tol).astype(int),axis=0,return_inverse=True)[1].ravel(); I=w[T]; n=w.max()+1
    c=connected_components(coo_matrix((np.ones(len(I)*2),(np.r_[I[:,0],I[:,1]],np.r_[I[:,1],I[:,2]])),shape=(n,n)),directed=False)[1][I[:,0]]; n=c.max()+1; lo=np.full((n,3),1e9); hi=-lo
    np.minimum.at(lo,c,P[T].min(1)); np.maximum.at(hi,c,P[T].max(1)); return c,lo,hi
WHEELS=dict(
 uzairways=lambda lo,hi:((abs(lo[:,0]+hi[:,0])/2>2.3)&(abs(lo[:,0]+hi[:,0])/2<5.6)&(lo[:,2]>-2.2)&(hi[:,2]<2)&(lo[:,1]<-2.2))|((lo[:,0]>-1)&(hi[:,0]<1)&(lo[:,2]>21.5)&(hi[:,2]<25.5)&(lo[:,1]<-2.3)),
 f35=lambda lo,hi:(lo[:,0]>-.34)&(hi[:,0]<.34)&(lo[:,2]>3.9)&(hi[:,2]<6.2)&(hi[:,1]<-.48)&(lo[:,1]<-.74))
def without(l,bad):
    c,lo,hi=loose(l); k=~bad(lo,hi)[c]; o=0; S=[]
    for m,t in l['s']: S.append((m,t[k[o:o+len(t)]])); o+=len(t)
    used=np.unique(np.concatenate([t for _,t in S])); new=np.full(len(l['p']),-1); new[used]=np.arange(len(used)); return dict(p=l['p'][used],n=l['n'][used],u=l['u'][used],c=l['c'][used],s=[(m,new[t]) for m,t in S if len(t)]),int((~k).sum())
def lids(l,u):
    """the F-35's bays stand open in the model; u = a plain spot of its belly"""
    g=Shape(); Z=lambda a,b,n:np.linspace(a,b,n)
    def lid(X,rows):                                                     # rows: (z, y at each x)
        P=np.array([[(x,y-.006,z) for x,y in zip(X,Y)] for z,Y in rows]); dx=np.gradient(P[:,:,1],axis=1)/np.gradient(P[:,:,0],axis=1); dz=np.gradient(P[:,:,1],axis=0)/np.gradient(P[:,:,2],axis=0); N=np.stack([dx,-np.ones_like(dx),dz],2); a,b=P.shape[:2]; T=[]
        for r in range(a-1):
            for c in range(b-1): q=r*b+c; T+=[(q,q+1,q+b+1),(q,q+b+1,q+b)]
        T=np.array(T); P=P.reshape(-1,3); N=N.reshape(-1,3); N/=np.linalg.norm(N,axis=1,keepdims=True); f=np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]]); T=np.where((f[:,1]>0)[:,None],T[:,::-1],T); g.add(P,N,u,T)
    lid([-.235,-.12,0,.12,.235],[(z,[e,m,c,m,e]) for z in Z(4.55,6.12,9) for k in[(z-4.55)/1.57] for e,m,c in[(-.715+.155*k,-.75+.16*k,-.765+.16*k)]])
    for w in(-1,1): X=[1.7,1.8,1.9,2.0,2.1,2.2,2.32]; a=[-.225,-.105,-.112,-.104,-.082,-.058,-.045]; b=[-.25,-.112,-.103,-.108,-.088,-.05,-.005]; lid([x*w for x in X][::w],[(z,[p+(q-p)*k for p,q in zip(a,b)][::w]) for z in Z(-2.1,-1.0,6) for k in[(z+2.1)/1.1]])
    q=g.level(); k=len(l['p']); S=[(m,np.concatenate([t,q['s'][0][1]+k]) if m!='glass' and j==next(x for x,(y,_) in enumerate(l['s']) if y!='glass') else t) for j,(m,t) in enumerate(l['s'])]
    return dict(p=np.concatenate([l['p'],q['p']]),n=np.concatenate([l['n'],q['n']]),u=np.concatenate([l['u'],q['u']]),c=np.concatenate([l['c'],np.tile(np.array([255,0,0,255],'u1'),(len(q['p']),1))]),s=S)
def kept(l,k):
    """the level with only the triangles k (one flag for each, in the order of the materials)"""
    o=0; S=[]
    for m,t in l['s']: S.append((m,t[k[o:o+len(t)]])); o+=len(t)
    used=np.unique(np.concatenate([t for _,t in S])); new=np.full(len(l['p']),-1); new[used]=np.arange(len(used)); return dict(p=l['p'][used],n=l['n'][used],u=l['u'][used],c=l['c'][used],s=[(m,new[t]) for m,t in S if len(t)])
def once(l):
    """without the triangles that are there twice (the same corners, turned the same way)"""
    Q=np.round(l['p'][np.concatenate([t for _,t in l['s']])]/1e-3).astype(int).tolist(); seen=set(); k=np.zeros(len(Q),bool)
    for i,v in enumerate(Q):
        a=[tuple(x) for x in v]; m=min(range(3),key=lambda j:a[j]); a=(a[m],a[(m+1)%3],a[(m+2)%3])
        if a not in seen: seen.add(a); k[i]=True
    return kept(l,k)
def shut(l):
    """The 767's nose bay: a dark field painted on the belly with two doors hanging beside it. Off with the doors, and the belly gets the colours
    of the skin next to it: our own doors are cut out of that."""
    P,U=l['p'],l['u']; T=np.concatenate([t for _,t in l['s']]); Q=P[T]; c=Q.mean(1); g=np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0]); g/=np.maximum(np.linalg.norm(g,axis=1,keepdims=True),1e-12); x=abs(c[:,0])
    line=np.interp(c[:,2],[22.91,23.09,23.85,24.8],[-2.43,-2.385,-2.19,-1.91]); door=(x>.45)&(x<.6)&(c[:,2]>22.88)&(c[:,2]<24)&((abs(g[:,0])>.9)|(abs(g[:,2])>.9)|(c[:,1]<line-.14))
    skin_=(abs(c[:,1]+2)<.9)&(g[:,1]<-.7)&~door; side=skin_&(x>.56)&(x<.95); bay=skin_&(Q[:,:,2].min(1)>22.85)&(Q[:,:,2].max(1)<25.75)&(abs(Q[:,:,0]).max(1)<.556)
    look=lambda a,b:np.median(U[T[side&(c[:,2]>a)&(c[:,2]<b)]].reshape(-1,2),axis=0); n=len(P); new=[]; tri=[]
    for lo,hi,u in((0,23.80,look(23,23.6)),(23.80,23.90,look(23.78,23.86)),(23.90,99,look(24.1,25.3))):          # green, the line, white
        for t in T[bay]:
            R=list(np.concatenate([P[t],l['n'][t]],1)); R=clip(R,2,lo,1); R=clip(R,2,hi,-1) if len(R)>2 else R
            if len(R)>2: k=n+sum(len(x) for x in new); new.append(np.concatenate([np.array(R),np.tile(u,(len(R),1))],1)); tri+=[(k,k+i,k+i+1) for i in range(1,len(R)-1)]
    X=np.concatenate(new); q=kept(l,~door&~bay); m,t=q['s'][0]; t=np.concatenate([t,np.array(tri)-n+len(q['p'])])
    return dict(p=np.concatenate([q['p'],X[:,:3]]),n=np.concatenate([q['n'],X[:,3:6]]),u=np.concatenate([q['u'],X[:,6:]]),c=np.concatenate([q['c'],np.tile(l['c'][T[bay][0,0]],(len(X),1))]),s=[(m,t)]+q['s'][1:]),int(door.sum()),int(bay.sum())
# ---------- the planes
def cells(t,m,d,**k): return dict(tyre=t,metal=m,door=d,**k)
PLANES=dict(
 j10=dict(stand=2.15,U=cells((.0117,.9141),(.0273,.9141),(.0430,.9141)),legs=[dict(T=(.95,-.32,-1.3),A=(1.25,0,-1.3),r=.40,w=.30,R=.075,kind='one',way=('fwd',)),dict(T=(0,-.42,3.9),A=(0,0,3.9),r=.29,w=.17,R=.058,kind='twin',way=('back',))]),
 su57=dict(stand=2.35,U=cells((.6631,.0508),(.6787,.0508),(.6943,.0508)),legs=[dict(T=(1.62,-.70,-.9),A=(1.95,0,-.9),r=.46,w=.34,R=.09,kind='one',way=('fwd',)),dict(T=(0,-.58,5.2),A=(0,0,5.2),r=.33,w=.20,R=.07,kind='twin',way=('back',))]),
 f22=dict(stand=2.0,U=cells((.6162,.0195),(.6318,.0195),(.6475,.0195)),legs=[dict(T=(1.22,-.50,-1.0),A=(1.6,0,-1.0),r=.46,w=.30,R=.085,kind='one',way=('fwd',)),dict(T=(0,-.48,4.9),A=(0,0,4.9),r=.30,w=.20,R=.065,kind='fork',way=('fwd',))]),
 b787=dict(stand=5.0,heavy=True,U=cells((.8281,.2188),(.8594,.2188),(.8906,.2188)),legs=[dict(T=(4.25,-.95,-3.05),A=(4.9,0,-3.05),r=.68,w=.50,R=.20,kind='bogie',base=1.7,gap=1.35,way=('in',)),dict(T=(0,-1.75,20.),A=(0,0,20.),r=.52,w=.36,R=.13,kind='twin',way=('fwd',))]),
 f35=dict(stand=1.94,U=cells((.7078,.0503),(.677,.0151),(.0071,.644)),legs=[dict(T=(2.0,.02,-1.55),A=(2.2,0,-1.55),r=.40,w=.26,R=.075,kind='one',way=('in',),shut=True),dict(T=(0,-.40,5.2),A=(0,0,5.2),r=.28,w=.17,R=.058,kind='twin',way=('fwd',))]),
 uzairways=dict(stand=4.6,heavy=True,U=cells((.6699,.9277),(.916,.9277),(.3184,.7871)),legs=[dict(T=(3.72,-1.42,-.1),A=(4.1,0,-.1),r=.60,w=.42,R=.17,kind='bogie',base=1.45,gap=1.05,way=('in',)),dict(T=(0,-1.65,23.4),A=(0,0,23.4),r=.48,w=.32,R=.11,kind='twin',way=('fwd',))]),
)
def plan(i,d,body,bot,top,say=print):
    """every leg with the way it folds"""
    out=[]
    for g in d['legs']:
        g=dict(g); g['A']=(g['A'][0],-d['stand']+g['r'],g['A'][2]); mid=abs(g['A'][0])<.1; l=leg(g,d['U'],True).level(); T=np.concatenate([t for _,t in l['s']]); pts=l['p'][np.unique(T)]; best=None
        for want in g.get('way',('fwd','back') if mid else ('fwd','back','in')):
            f=fold(pts,g['T'],g['A'],want,bot,top,2.6 if d.get('heavy') else 1.9)
            if f is None: continue
            say(f"{i} {'nose' if mid else 'main'} {want}: axis {f[0].round(2).tolist()} {f[1]:.0f} deg, shift {f[2].round(2).tolist()}, sticks out {f[3]*100:.0f} cm")
            c=f[3]*3+np.linalg.norm(f[2])*.3+max(0,f[1]-95)*.004
            if best is None or c<best[0]: best=(c,want,f)
        g['way'],(g['axis'],g['deg'],g['shift'],g['out'])=best[1],best[2]; out.append(g)
    return out
def moved(l,h,axis,deg,shift=(0,0,0),back=False):
    """a part about its hinge, or (back) from its folded place to where it stands"""
    R=rot(axis,deg); q=dict(l)
    if back: q['p']=(l['p']-h-V(*shift))@R+h; q['n']=l['n']@R
    else: q['p']=(l['p']-h)@R.T+h+V(*shift); q['n']=l['n']@R.T
    return q
def build(i,d,body,bot,say=print):
    """-> standing (near), standing (far), parts that move [(level, {hinge, axis, down, mid, up, shift, t})]"""
    U,big=d['U'],d.get('heavy',False); parts=[]; near=[]; far=[]; m,th=(.12,.06) if big else (.05,.03); hole=Shape(); O=V(0,0,0)
    def part(l,h,axis,down,mid,up,t,shift=(0,0,0)):
        parts.append((l,dict(hinge=h,axis=axis,down=down,mid=mid,up=up,shift=shift,t=t))); w=moved(l,V(*h),axis,down); near.append(w); far.append(w)
    for g in d['plan']:
        T,A=V(*g['T']),V(*g['A']); mid=abs(A[0])<.1; ax,deg,sh=g['axis'],g['deg'],g['shift']; raw=leg(g,U,True).level(); F=moved(raw,T,ax,deg,sh)['p']; D=rot(ax,deg)@(A-T); k=2 if abs(D[2])>abs(D[0]) else 0; c=T[k]+D[k]*.40; sg=np.sign(D[k])
        def rect(P): r=[P[:,0].min()-m,P[:,0].max()+m,P[:,2].min()-m,P[:,2].max()+m]; r[0]=r[0] if mid else max(.02,r[0]); return r
        on=(F[:,k]-c)*sg; N,W=rect(F[on<=0]),rect(F[on>0]); e=(2*(k//2)+(1 if sg<0 else 0)); N[e^1]=W[e]=c                    # the two meet at c
        sn,sw=skin(body,*N,bot),skin(body,*W,bot); [sheet(hole,q,.01,U['tyre']) for q in(sn,sw)]; [sheet(hole,[q*V(-1,1,1,-1,1,1,1,1) for q in z],.01,U['tyre'],flip=True) for z in(sn,sw) if not mid]
        full,low=leg(g,U,False,ax).level(),leg(g,U,True,ax).level(); dr=Shape(); panel(dr,sn,N,th,U); dl=moved(dr.level(),T,ax,deg,sh,True) if sn else None; full=join([full,dl]) if sn else full; low=join([low,dl]) if sn else low
        t=(.13,.84,1,1) if big else (.06,.72,1,1); al=V(*ax)*V(1,-1,-1)
        for left in((False,) if mid else(False,True)):
            f=mirror if left else (lambda l:l); h=T*V(-1 if left else 1,1,1); a=al if left else ax; near.append(f(full)); far.append(f(low)); q=tuple(x+(.04 if left and j<2 else 0) for j,x in enumerate(t)); parts.append((f(full),dict(hinge=h,axis=a,down=0,mid=deg,up=deg,shift=V(*sh)*V(-1 if left else 1,1,1),t=q)))
        # doors of the wheel: two halves along the plane, or one at the far end across it
        R=[((W[0],(W[0]+W[1])/2,W[2],W[3]),0,-1),(((W[0]+W[1])/2,W[1],W[2],W[3]),1,1)] if k==2 else [(tuple(W),0 if sg<0 else 1,-1 if sg<0 else 1)]
        for r,e,way in R:
            s_=skin(body,*r,bot)
            if not s_: say('no skin',i,r); continue
            x=r[e]; E=np.concatenate(s_); E=E[np.abs(E[:,0]-x)<1e-6]; y=float(np.median(E[:,1])) if len(E) else float(bot(x,(r[2]+r[3])/2)); dd=Shape(); panel(dd,s_,r,th,U); o=way*(84 if k==2 else 78); rest=0 if (big and k==0) or g.get('shut') else o
            for left in((False,) if mid else(False,True)):
                l=dd.level(); l=mirror(l) if left else l; w=-1 if left else 1; part(l,V(x*w,y,(r[2]+r[3])/2),V(0,0,1),rest*w,o*w,0,(0,.12,.86,1) if rest==0 else (0,0,.72,1))
    hl=hole.level(); near.append(hl); far.append(hl); parts.append((hl,dict(hinge=O,axis=V(0,1,0),down=0,mid=0,up=0,shift=(0,0,0),t=(0,0,1,1))))
    return join(near),join(far),parts
def at(parts,k):
    """all of it at k = 0 (down) ... 1 (up), as the game moves it"""
    ease=lambda a,b: 0. if k<=a else 1. if k>=b else (lambda x:x*x*(3-2*x))((k-a)/(b-a)); L=[]
    for l,f in parts:
        t=f['t']; x=ease(t[0],t[1]) if t[1]>t[0] else 1.; y=ease(t[2],t[3]) if t[3]>t[2] else 0.; a=f['down']+(f['mid']-f['down'])*x; a+=(f['up']-a)*y; L.append(moved(l,V(*f['hinge']),f['axis'],a,V(*f['shift'])*x))
    return join(L)
def num(v): return [round(float(x),4) for x in v]
def xyz(v): return dict(zip('xyz',num(v)))
if __name__=='__main__':
    A=sys.argv[1]+'/Planes/Models/'
    for i in sys.argv[2:] or list(PLANES):
        d=dict(PLANES[i]); body=read(A+i+'.kmesh'); J=json.load(open(A+i+'.json'))
        if i in WHEELS and not J.get('clean'):
            new=[without(l,WHEELS[i]) for l in body]; print(i,'own wheels out:',[n for _,n in new]); body=[lids(l,(.8275,.6949)) if i=='f35' else l for l,_ in new]; write(A+i+'.kmesh',body); J['clean']=True
        if i=='uzairways': n=len(body[0]['s'][0][1]); a=once(body[0]); b,x,y=shut(a); print(f"{i}: {n} triangles, {n-len(a['s'][0][1])} of them twice, {x} of the nose doors off, {y} of the belly painted"); body[0]=b; write(A+i+'.kmesh',body)
        bot,top=hull(body[0]); d['plan']=plan(i,d,body[0],bot,top); near,far,parts=build(i,d,body[0],bot); n=lambda l:sum(len(t) for _,t in l['s'])
        write(A+i+'_gear.kmesh',[near,far]+[dict(l,p=l['p']-V(*f['hinge'])) for l,f in parts])
        J['fold']=[dict(hinge=xyz(f['hinge']),axis=xyz(f['axis']),shift=xyz(f['shift']),down=round(f['down'],2),mid=round(f['mid'],2),up=round(f['up'],2),t0=round(f['t'][0],3),t1=round(f['t'][1],3),t2=round(f['t'][2],3),t3=round(f['t'][3],3)) for _,f in parts]; J['foldTime']=7.5 if d.get('heavy') else 3.6; J['stand']=d['stand']
        json.dump(J,open(A+i+'.json','w'),indent=1,ensure_ascii=False); print(f"{i}: standing {n(near)} triangles, far {n(far)}, {len(parts)} parts with {sum(n(l) for l,_ in parts)}")
