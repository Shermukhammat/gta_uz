"""The cockpits of the fighters: the glass roof becomes a part of its own that opens, with a frame round its edge, a dark floor under the seat and,
for the Su-57 (its roof was paint on the hull), real glass and the seat of its sister.
  python3 Blender/planes/roof.py <Assets> [ids] [--ways]
Takes the near level of Planes/Models/<id>.kmesh, writes it back without the roof, the roof into <id>_roof.kmesh and the numbers of the movement into
"roof" and "ladder" of <id>.json. The roof file holds the roof from its hinge, and for the F-35 the sections of its built-in ladder from its top as they stand and the
door in its side from its hinge; "slides" = metres that each goes up when they are pushed together. The others have no ladder: who flies them climbs up by himself.
"ledge" = the edge in the hull where his hands hold on first and where he stands then, "step" = a higher one for one foot, "hull" = its outline there, (x, y) from below.
Comes after gear.py and levels.py. A roof is cut once: for another go take the kmesh and json of before (git show 3b440be:...). --ways does only ladders, doors and
numbers again (the door is cut once too). All numbers in Unity space: x right, y up, z to the nose, metres, zero = middle of the plane."""
import sys,os,json,math,numpy as np
sys.path[:0]=[os.path.dirname(os.path.abspath(__file__)),os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','cars')]
import gear as G
V=G.V
# ---------- polygons: rows of (place, normal, picture)
def corners(l,t): return np.concatenate([l['p'][t],l['n'][t],l['u'][t]],-1)
def split(Q,d):
    """-> the part of a polygon where d >= 0 and the part where it is not"""
    a=[];b=[]
    for i in range(len(Q)):
        j=(i+1)%len(Q); (a if d[i]>=0 else b).append(Q[i])
        if (d[i]>=0)!=(d[j]>=0): m=Q[i]+(Q[j]-Q[i])*(d[i]/(d[i]-d[j])); a.append(m); b.append(m)
    return (np.array(a) if len(a)>2 else None),(np.array(b) if len(b)>2 else None)
def above(table,off=0.):
    """the line along the sill, y at each z, as a list of (z from, z to, a, b): y = a z + b"""
    z,y=np.array(table,float).T; z=z.copy(); y=y+off; k=np.diff(y)/np.diff(z); R=[(z[i],z[i+1],k[i],y[i]-k[i]*z[i]) for i in range(len(k))]
    R[0]=(-99,)+R[0][1:]; R[-1]=(R[-1][0],99)+R[-1][2:]; return R
def part(Q,halves,sill):
    """what of a polygon lies on the right side of all planes (n, d: n.p >= d) and above the sill -> (pieces inside, pieces outside)"""
    rest=[]; a=Q
    for n,d in halves:
        a,b=split(a,a[:,:3]@V(*n)-d)
        if b is not None: rest.append(b)
        if a is None: return [],rest
    if sill is None: return [a],rest
    good=[]
    for z0,z1,k,c in sill:
        a_,_=split(a,a[:,2]-z0)
        if a_ is None: continue
        a_,_=split(a_,z1-a_[:,2])
        if a_ is None: continue
        u,v=split(a_,a_[:,1]-k*a_[:,2]-c)
        if u is not None: good.append(u)
        if v is not None: rest.append(v)
    return good,rest
def level(groups):
    """{material: polygons} -> a level; corners that are the same are stored once"""
    P=[];S=[];n=0
    for m,L in groups.items():
        T=[]
        for Q in L:
            for i in range(1,len(Q)-1):
                q=Q[[0,i,i+1]]
                if np.linalg.norm(np.cross(q[1,:3]-q[0,:3],q[2,:3]-q[0,:3]))>1e-8: P.append(q); T.append((n,n+1,n+2)); n+=3
        if T: S.append((m,np.array(T)))
    P=np.concatenate(P); k=np.round(P/np.array([1e-4]*3+[.02]*3+[2e-4]*2)).astype(int); _,f,b=np.unique(k,axis=0,return_index=True,return_inverse=True); b=b.ravel(); q=P[f]
    nr=q[:,3:6]/np.maximum(np.linalg.norm(q[:,3:6],axis=1,keepdims=True),1e-9); S=[(m,b[t]) for m,t in S]; S=[(m,t[(t[:,0]!=t[:,1])&(t[:,1]!=t[:,2])&(t[:,0]!=t[:,2])]) for m,t in S]
    return dict(p=q[:,:3],n=nr,u=q[:,6:8],s=S)
def add(*L):
    """several levels in one, material by material"""
    k=0; S={}
    for l in L:
        for m,t in l['s']: S.setdefault(m,[]).append(t+k)
        k+=len(l['p'])
    return dict(p=np.concatenate([l['p'] for l in L]),n=np.concatenate([l['n'] for l in L]),u=np.concatenate([l['u'] for l in L]),c=np.tile(np.array([255,0,0,255],'u1'),(k,1)),s=[(m,np.concatenate(S[m])) for m in sorted(S,key=lambda m:m=='glass')])
def count(l): return sum(len(t) for _,t in l['s'])
# ---------- the frame: a flat bar along every open edge of the glass
def frame(l,u,dark,w=.05,th=.03,out=.006,over=.012,only=None):
    """l = glass (outer wall only). The bar lies on both sides of it, w wide from the edge inwards, u = its colour outside, dark = inside"""
    s=G.Shape(); P=l['p']; T=np.concatenate([t for _,t in l['s']]); W=np.unique(np.round(P/1.5e-3).astype(int),axis=0,return_inverse=True)[1].ravel(); I=W[T]; X=np.zeros((W.max()+1,3)); X[W]=P; N=np.zeros_like(X); np.add.at(N,W,l['n']); N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-9)
    seen={}
    for t in I:
        for i in range(3): a,b,c=t[i],t[(i+1)%3],t[(i+2)%3]; seen.setdefault((min(a,b),max(a,b)),[]).append((a,b,c))
    E=[v[0] for v in seen.values() if len(v)==1]; nxt={a:b for a,b,_ in E}; D=np.zeros_like(X); edges=[]
    for a,b,c in E:
        if np.linalg.norm(X[b]-X[a])<1e-5: continue
        e=(X[b]-X[a])/np.linalg.norm(X[b]-X[a]); n=N[a]+N[b]; d=np.cross(n,e); d/=np.linalg.norm(d); d=d if d@(X[c]-X[a])>0 else -d; D[a]+=d; D[b]+=d; edges.append((a,b))
    L=np.linalg.norm(D,axis=1,keepdims=True); D=D/np.maximum(L,1e-9)*np.minimum(2/np.maximum(L,1e-9),1.5)           # wider at the corners
    for a,b in edges:
        m=(X[a]+X[b])/2
        if only is not None and not only(m): continue
        q=[]
        for i in(a,b): x,n,d=X[i],N[i],D[i]; q.append([x-d*over+n*out,x+d*w+n*out,x+d*w-n*th,x-d*over-n*th])
        n=N[a]+N[b]; d=D[a]+D[b]
        for (i,j),m_,c in(((0,1),n,u),((1,2),d,dark),((2,3),-n,dark),((3,0),-d,u)): s.face([q[0][i],q[0][j],q[1][j],q[1][i]],c,m_)
    return s
def tub(s,x,y0,y1,z0,z1,u):
    """a box seen from inside, open at the top"""
    a,b=V(-x,y0,z0),V(x,y1,z1)
    for q,n in(((a[0],a[1],a[2]),(b[0],a[1],a[2]),(b[0],a[1],b[2]),(a[0],a[1],b[2])),(0,1,0)),(((a[0],a[1],a[2]),(a[0],b[1],a[2]),(a[0],b[1],b[2]),(a[0],a[1],b[2])),(1,0,0)),(((b[0],a[1],a[2]),(b[0],b[1],a[2]),(b[0],b[1],b[2]),(b[0],a[1],b[2])),(-1,0,0)),(((a[0],a[1],a[2]),(b[0],a[1],a[2]),(b[0],b[1],a[2]),(a[0],b[1],a[2])),(0,0,1)),(((a[0],a[1],b[2]),(b[0],a[1],b[2]),(b[0],b[1],b[2]),(a[0],b[1],b[2])),(0,0,-1)): s.face(q,u,V(*n))
def outward(l,T,mid=.45):
    Q=l['p'][T]; g=np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0]); m=Q.mean(1); return (g[:,0]*m[:,0]+g[:,1]*(m[:,1]-mid))>0
def flat(l): return np.concatenate([t for _,t in l['s']]),np.concatenate([[m]*len(t) for m,t in l['s']])
# ---------- the planes
BELTS=[((-.2,.74,5.9),(.21,1.15,6.14))]                                                       # they cross the chin of who sits there
SU=dict(z=[5.98,6.1,6.2,6.3,6.4,6.5,6.6,6.7,6.8,6.9,7.0,7.2,7.4,7.6,7.8,7.9,8.0,8.1,8.2],x=[.50,.51,.52,.53,.545,.55,.555,.555,.55,.545,.53,.51,.48,.45,.42,.38,.32,.23,.08])
ROOFS=dict(
 # the glass behind the bow goes up, hinged at the spine
 j10=dict(take=lambda l,c,T,m:(m=='glass')&outward(l,T,.8),drop=lambda l,c,T,m:(m=='glass')&~outward(l,T,.8),halves=[((0,0,-1),-5.40)],sill=[(3.55,1.09),(3.7,1.07),(3.9,1.06),(4.1,1.05),(4.3,1.02),(4.5,.985),(4.7,.96),(4.9,.935),(5.1,.915),(5.3,.895),(5.42,.885)],
   frame=(.0156,.9766),dark=(.0781,.9766),tub=(.29,.28,.80,4.55,5.62),hinge=(0,1.06,3.60),angle=-42,seat=(0,.60,4.72),side=5.02,
   room=[((-.155,.60,4.77),(.155,.705,5.20))],low=(.17,.60,1.02,4.50,4.86,.15),ledge=(.63,-.09),step=(.605,.465),sillx=(.36,.92),floor=.28,stick=(0,1.02,5.0),lever=(-.25,.90,4.95)),
 # all of the glass with its grey frame
 f22=dict(take=lambda l,c,T,m:c==5,halves=[((0,0,-1),-7.74),((0,0,1),4.68)],sill=[(4.68,.75),(4.95,.745),(5.25,.745),(5.55,.72),(5.85,.68),(6.15,.64),(6.45,.60),(6.75,.58),(7.05,.57),(7.35,.56),(7.74,.56)],
   frame=None,dark=(.6016,.0781),tub=(.36,-.02,.60,5.70,7.36),hinge=(0,.95,4.72),angle=-44,seat=(0,.45,6.10),side=6.34,gone=BELTS,ledge=(.87,.155),sillx=(.51,.62),floor=-.02,stick=(0,.82,6.47),lever=(-.28,.68,6.38)),
 # one piece, goes up forwards; the model has its glass twice, and it goes on below the skin
 f35=dict(take=lambda l,c,T,m:np.isin(c,[24,26,25]),drop=lambda l,c,T,m:np.isin(c,[19,30,18]),halves=[((0,0,1),3.60)],sill=[(3.60,1.09),(3.8,1.06),(3.95,1.0),(4.1,.89),(4.2,.82),(4.3,.775),(4.5,.725),(4.7,.67),(4.9,.605),(5.1,.56),(5.3,.53),(5.5,.51),(5.8,.485),(6.0,.49),(6.2,.52),(6.4,.55),(6.6,.58),(6.68,.595)],
   stays=lambda p:False,edge=lambda m:not(5.2<m[2]<5.65 and m[1]>.60),frame=(.8275,.6949),dark=(.6641,.0156),tub=None,hinge=(0,.57,6.62),angle=46,seat=(0,.24,4.68),side=4.98,top=(.70,.235),hatch=dict(y=(-.33,.30),z=(4.75,5.21),back=.525,turn=112),fall=1.7,sillx=(.53,.58),floor=-.04,stick=(.30,.47,4.70),lever=(-.30,.47,4.72)),
 # its roof is paint on a shell: behind the bow it slides back, and the cockpit is that of the F-22
 su57=dict(take=lambda l,c,T,m:c==14,drop=lambda l,c,T,m:(m=='glass')&(c!=21)|np.isin(c,[15,16,17,18,23,24,25]),halves=[((0,0,1),5.98),((0,.5,-1),-6.53)],sill=[(5.98,.495),(6.2,.44),(6.5,.385),(6.8,.33),(7.05,.285),(7.4,.24),(7.8,.20),(8.1,.19),(8.25,.19)],glass=True,screen=[((0,-.5,1),6.53)],
   frame=(.625,.336),dark=(.6328,.0781),tub=None,hinge=(0,.48,6.0),angle=5,lift=.20,slide=-1.0,seat=(0,.12,6.50),side=6.42,ball=21,eye=(0,.80,6.62),ledge=(.853,-.27),sillx=(.545,.40),floor=-.30,stick=(0,.48,6.87),lever=(-.28,.34,6.78)))
def bulk(s,l,z,y0,half,u):
    """a wall across the hull at z: from the shell down to y0, facing the nose"""
    Q=l['p'][flat(l)[0]]; d=Q[:,:,2]-z; R=[]
    for q,e in zip(Q,d):
        p=[q[i]+(q[(i+1)%3]-q[i])*e[i]/(e[i]-e[(i+1)%3]) for i in range(3) if (e[i]>0)!=(e[(i+1)%3]>0)]
        if len(p)==2: R+=p
    R=np.unique(np.round(np.array(R),3),axis=0); R=R[np.argsort(np.arctan2(R[:,0],R[:,1]-.3))]; R=R*V(.985,.985,1); c=V(0,.45,z)
    for a,b in zip(R,R[1:]):
        if np.linalg.norm(a-b)>1e-3: s.face([c,a,b],u,V(0,0,1))
    a,b=R[0],R[-1]; s.face([c,a,V(-half,y0,z),V(half,y0,z),b],u,V(0,0,1))
def deck(s,sill,u,inner=.34,floor=-.30,front=7.3,drop=.012):
    """the Su-57's sill: from the edge of the glass inwards, down to the floor, and a plate under the windscreen"""
    zs=np.array(SU['z']); xs=np.array(SU['x']); t=np.array(sill); y=lambda z:np.interp(z,t[:,0],t[:,1])-drop; Z=np.unique(np.r_[zs,front])
    for a,b in zip(Z,Z[1:]):
        xa,xb=np.interp(a,zs,xs),np.interp(b,zs,xs)
        if a>=front-1e-6: s.face([V(-xa,y(a),a),V(xa,y(a),a),V(xb,y(b),b),V(-xb,y(b),b)],u,V(0,1,0)); continue
        for w in(-1,1): s.face([V(w*xa,y(a),a),V(w*inner,y(a)-.01,a),V(w*inner,y(b)-.01,b),V(w*xb,y(b),b)],u,V(0,1,0)); s.face([V(w*inner,y(a)-.01,a),V(w*inner,floor,a),V(w*inner,floor,b),V(w*inner,y(b)-.01,b)],u,V(-w,0,0))
    s.face([V(-inner,floor,Z[0]),V(inner,floor,Z[0]),V(inner,floor,front),V(-inner,floor,front)],u,V(0,1,0)); s.face([V(-inner,floor,front),V(inner,floor,front),V(inner,y(front),front),V(-inner,y(front),front)],u,V(0,0,-1))
def sister(A,to,shift=V(0,-.34,.40),back=5.99):
    """the F-22's seat, dashboard and switches in the Su-57's own plain colours"""
    from PIL import Image
    l=without(G.read(A+'f22.kmesh')[0],BELTS); c,lo,hi=G.loose(l); T,m=flat(l); k=((lo>V(-.42,-.02,4.7))&(hi<V(.42,1.36,7.6))).all(1)[c]&(c!=5)&(m!='glass'); q=G.kept(l,k); pic=lambda i:np.asarray(Image.open(A+i+'_albedo.png').convert('RGB')).astype(int)
    a,b=pic('f22'),pic(to); cells=[(.6328,.0781),(.6172,.0469),(.6484,.0469),(.6016,.0781),(.6328,.0469),(.6641,.0781),(.703,.336)]; look=lambda p,u:p[np.clip(((1-u[:,1])*p.shape[0]).astype(int),0,p.shape[0]-1),np.clip((u[:,0]*p.shape[1]).astype(int),0,p.shape[1]-1)]
    have=look(b,np.array(cells)); want=look(a,q['u']); near=np.abs(want[:,None]-have[None]).sum(2).argmin(1); near=np.where((abs(want-V(70,72,74)).sum(1)<12),6,near); q['u']=np.array(cells)[near]; q['p']=q['p']+shift
    T=flat(q)[0]; P=[]
    for Q in corners(q,T):
        g,_=split(Q,Q[:,2]-back)
        if g is not None: P.append(g)
    return level({'body':P})
def without(l,boxes):
    """the level without the loose pieces that lie completely in one of these boxes"""
    c,lo,hi=G.loose(l); bad=np.zeros(len(lo),bool)
    for a,b in boxes: bad|=((lo>V(*a))&(hi<V(*b))).all(1)
    return G.kept(l,~bad[c])
def lower(l,c,box):
    """the seat is made for a smaller man: its cushion goes down"""
    half,y0,y1,z0,z1,by=box; T=flat(l)[0]; P=l['p']; ok=np.zeros(len(P),bool); ok[np.unique(T[~np.isin(c,[15])])]=True
    k=ok&(abs(P[:,0])<half)&(P[:,2]>z0)&(P[:,2]<z1)&(P[:,1]>y0)&(P[:,1]<y1); q=dict(l); q['p']=P.copy(); q['p'][k,1]-=by*np.clip((y1-P[k,1])/(y1-.80),0,1); return q
RUNG,SLOPE,RAIL=.30,.22,.17                                   # m between two rungs, m outwards for each metre down, m from the middle to a rail
def outline(l,z,y0,y1,step=.05):
    """the hull at z as he sees it who stands on its left: [(x, y)] from below, x = 0 where there is nothing"""
    Q=l['p'][flat(l)[0]]; d=Q[:,:,2]-z; S=[]
    for q,e in zip(Q,d):
        p=[q[i]+(q[(i+1)%3]-q[i])*e[i]/(e[i]-e[(i+1)%3]) for i in range(3) if (e[i]>0)!=(e[(i+1)%3]>0)]
        if len(p)==2: S.append(p)
    S=np.array(S); a,b=S[:,0],S[:,1]; out=[]
    for y in np.arange(y0,y1+1e-6,step):
        c=(a[:,1]-y)*(b[:,1]-y)<0; x=a[c,0]+(b[c,0]-a[c,0])*(y-a[c,1])/(b[c,1]-a[c,1]); out.append((round(float(min(x.min(),0)) if len(x) else 0.,3),round(float(y),3)))
    return out
def ladder(d,stand,metal,dark):
    """sections that slide into each other, short enough for the room behind the door in the hull; zero = the top of the ladder -> (levels, slides, rungs)"""
    x,y=d['top']; high=y+stand; L=high*math.hypot(1,SLOPE); c,s_=1/math.hypot(1,SLOPE),SLOPE/math.hypot(1,SLOPE); R=np.array([[c,s_,0],[-s_,c,0],[0,0,1]])        # the ladder's own down and outwards to the plane's
    N=5; over=.07; cut=[L*k/N for k in range(N+1)]; n=int((high-.05)/RUNG); rungs=[(high-RUNG*k)*L/high for k in range(1,n+1)]; out=[]; slides=[]
    for i in range(N):
        w,t=.027-.003*i,.017-.002*i; s=G.Shape(); a=cut[i]-(over if i else 0); b=cut[i+1]; slides.append(a)
        for k in(-1,1):
            s.block(V(-t,-b,k*RAIL-w*.6),V(t,-a,k*RAIL+w*.6),metal)
            if i==N-1: s.block(V(-.05,-b,k*RAIL-.03),V(.05,-b+.035,k*RAIL+.03),dark)
        for r in rungs:
            if cut[i]<r<=cut[i+1]: s.tube((0,-r,-RAIL),(0,-r,RAIL),.014,.014,metal,8)
        if i==0:
            for k in(-1,1): s.block(V(-.02,-.05,k*RAIL-.03),V(.06,.015,k*RAIL+.03),dark)                             # the shoes that hold it in the hull
        l=s.level(); l['p']=l['p']@R.T; l['n']=l['n']@R.T; l['c']=np.tile(np.array([255,0,0,255],'u1'),(len(l['p']),1)); out.append(l)
    return out,slides,n
def hatch(l,h,dark):
    """a door in the left side of the hull and the room behind it -> (level with the hole and the room, door from its hinge, hinge)"""
    (y0,y1),(z0,z1),back=h['y'],h['z'],h['back']; T,m=flat(l); q=l['p'][T]; near=(q[:,:,0].max(1)<-.45)&(q[:,:,0].min(1)<-.55)&(q[:,:,1].max(1)>y0)&(q[:,:,1].min(1)<y1)&(q[:,:,2].max(1)>z0)&(q[:,:,2].min(1)<z1)&(m!='glass')
    H=[((0,1,0),y0),((0,-1,0),-y1),((0,0,1),z0),((0,0,-1),-z1)]; door=[]; rest=[]
    for t in T[near]:
        a,b=part(corners(l,t),H,None); door+=a; rest+=b
    ys=np.linspace(y0,y1,9); P=np.concatenate([x[:,:3] for x in door]); edge=lambda y,z:float(P[(abs(P[:,1]-y)<.05)&(abs(P[:,2]-z)<.12),0].min())                      # the skin at the rim of the hole
    X={z:[edge(y,z) for y in ys] for z in(z0,z1)}; s=G.Shape(); w=V(-back,0,0)
    s.face([V(-back,y0,z0),V(-back,y1,z0),V(-back,y1,z1),V(-back,y0,z1)],dark,V(-1,0,0))
    for z,n in((z0,V(0,0,1)),(z1,V(0,0,-1))):
        for i in range(len(ys)-1): s.face([V(-back,ys[i],z),V(-back,ys[i+1],z),V(X[z][i+1],ys[i+1],z),V(X[z][i],ys[i],z)],dark,n)
    for k,y,n in((0,y0,V(0,1,0)),(-1,y1,V(0,-1,0))): s.face([V(-back,y,z0),V(-back,y,z1),V(X[z1][k],y,z1),V(X[z0][k],y,z0)],dark,n)
    outer=level({'body':door}); inner=dict(outer,p=outer['p']+V(.022,0,0),n=-outer['n'],u=np.tile(V(*dark),(len(outer['p']),1)),s=[(k,t[:,::-1]) for k,t in outer['s']]); rim=G.Shape(); t=V(.022,0,0)
    for z,n in((z0,V(0,0,-1)),(z1,V(0,0,1))):
        for i in range(len(ys)-1): a,b=V(X[z][i],ys[i],z),V(X[z][i+1],ys[i+1],z); rim.face([a,b,b+t,a+t],dark,n)
    for k,y,n in((0,y0,V(0,-1,0)),(-1,y1,V(0,1,0))): a,b=V(X[z0][k],y,z0),V(X[z1][k],y,z1); rim.face([a,b,b+t,a+t],dark,n)
    hinge=V(edge((y0+y1)/2,z1)+.011,(y0+y1)/2,z1); leaf=add(outer,inner,rim.level()); leaf['p']=leaf['p']-hinge; K=np.ones(len(T),bool); K[np.where(near)[0]]=False
    return add(G.kept(l,K),*([level({'body':rest})] if rest else []),s.level()),leaf,hinge
def make(A,i,say=print):
    d=ROOFS[i]; L=G.read(A+i+'.kmesh'); l=L[0]; before=count(l); c,_,_=G.loose(l)
    if 'low' in d: l=lower(l,c,d['low'])
    if 'gone' in d: l=without(l,d['gone']); c,_,_=G.loose(l)
    T,m=flat(l); take=d['take'](l,c,T,m); drop=d['drop'](l,c,T,m) if 'drop' in d else np.zeros(len(T),bool)
    for a,b in d.get('room',[]): q=l['p'][T]; drop|=((q>V(*a))&(q<V(*b))).all((1,2))&(m!='glass')&~take
    sill=above(d['sill']); stays=d.get('stays',lambda p:True); move={}; rest={}; screen=[]
    for t,mat in zip(T[take],m[take]):
        good,bad=part(corners(l,t),d['halves'],sill); move.setdefault('glass' if d.get('glass') else mat,[]).extend(good)
        for q in bad:
            if 'screen' in d: g,b=part(q,d['screen'],sill); screen+=g; rest.setdefault(mat,[]).extend(b)
            elif stays(q[:,:3].mean(0)) and not(i=='j10' and q[:,2].mean()<5.40): rest.setdefault(mat,[]).append(q)
    roof=level(move); parts=[G.kept(l,~(take|drop))]
    if any(rest.values()): parts.append(level({k:v for k,v in rest.items() if v}))
    fixed=G.Shape()
    if screen: s=level({'glass':screen}); parts+=[s,frame(s,d['frame'],d['dark'],w=.045).level()]
    if d['tub']: tub(fixed,*d['tub'],d['dark'])
    if i=='su57': deck(fixed,d['sill'],d['dark']); bulk(fixed,level({'x':[q for v in rest.values() for q in v]}),5.975,-.30,.34,d['dark']); parts.append(sister(d.get('from',A),i))
    if fixed.p: parts.append(fixed.level())
    if 'ball' in d:
        import levels,meshopt; b=G.kept(l,c==d['ball']); parts[0]=G.kept(l,~(take|drop|(c==d['ball']))); parts.append(levels.thin(b,dict(body=420,glass=140),.02,.5,True))
    body=add(*parts); roof=add(*([roof]+([frame(roof,d['frame'],d['dark'],only=d.get('edge')).level()] if d['frame'] else []))); say(f"{i}: near level {before} -> {count(body)} triangles, roof {count(roof)}"); return L,body,roof
def ways(A,i,J,body,roof):
    """how one gets in: the F-35 has a door and a ladder, the others an edge to hold on -> (body, levels of the roof file); writes J['ladder']"""
    d=ROOFS[i]; stand=G.PLANES[i]['stand']; z=d['side']; old=J.get('ladder',{}); new=dict(edge=G.xyz(V(-d['sillx'][0],d['sillx'][1],z)),floor=d['floor'],stick=G.xyz(V(*d['stick'])),lever=G.xyz(V(*d['lever']))); parts=[roof]
    if 'top' in d:
        x,y=d['top']; steps,slides,n=ladder(d,stand,G.PLANES[i]['U']['metal'],d['dark']); parts+=steps; new.update(top=G.xyz(V(-x,y,z)),foot=G.xyz(V(-x-SLOPE*(y+stand),-stand,z)),slides=G.num(slides),rung=RUNG,rungs=n,fall=d['fall'],turn=d['hatch']['turn'])
        if old.get('turn'): new['hinge']=old['hinge']; parts.append(G.read(A+i+'_roof.kmesh')[-1])
        else: body,leaf,h=hatch(body,d['hatch'],d['dark']); new['hinge']=G.xyz(h); parts.append(leaf)
    else:
        x,y=d['ledge']; new.update(ledge=G.xyz(V(-x,y,z)),foot=G.xyz(V(-x,-stand,z)),hull=[dict(x=a,y=b) for a,b in outline(body,z,-1.,d['sillx'][1]-.02)])
        if 'step' in d: new['step']=G.xyz(V(-d['step'][0],d['step'][1],z))
    J['ladder']=new; print('  ',i,{k:v for k,v in new.items() if k!='hull'},[count(x) for x in parts[1:]]); return body,parts
if __name__=='__main__':
    A=sys.argv[1]+'/Planes/Models/'; only='--ways' in sys.argv
    for i in [x for x in sys.argv[2:] if x!='--ways'] or ['su57','j10','f22','f35']:                  # the Su-57 first: it takes its seat from the F-22 as that came
        J=json.load(open(A+i+'.json')); L=G.read(A+i+'.kmesh')
        if only: roof=G.read(A+i+'_roof.kmesh')[0]
        elif 'roof' in J: print(i,'is done already, see the top of this file'); continue
        else:
            d=ROOFS[i]; L,body,roof=make(A,i); L[0]=body; h=V(*d['hinge']); roof=dict(roof,p=roof['p']-h)
            J['roof']=dict(hinge=G.xyz(h),angle=d['angle'],lift=d.get('lift',0.),slide=d.get('slide',0.),seat=G.xyz(V(*d['seat'])),side=d['side'],sill=round(float(np.interp(d['side'],*np.array(d['sill']).T)),3))
            if 'eye' in d: J['eye']=G.xyz(V(*d['eye']))
        was=L[0]; L[0],parts=ways(A,i,J,L[0],roof)
        if L[0] is not was or not only: G.write(A+i+'.kmesh',L)
        G.write(A+i+'_roof.kmesh',parts); json.dump(J,open(A+i+'.json','w'),indent=1,ensure_ascii=False)
