"""Streets -> junctions, lanes and traffic lights, in the shape of the game's RoadNetwork."""
import math,collections,itertools,numpy as np,shapely
import net,height
def unit(v): n=np.hypot(*v); return v/n if n>1e-9 else v*0
def ang(a,b): return math.degrees(math.atan2(a[0]*b[1]-a[1]*b[0],a@b))      # + = to the left
def cum(p): return np.r_[0,np.cumsum(np.hypot(*np.diff(p,axis=0).T))]
def along(p,c,s): return np.array([np.interp(s,c,p[:,k]) for k in range(p.shape[1])]).T
def cut(p,a,b):
    """piece of a line from a to b metres, every bend kept"""
    c=cum(p[:,:2]); a=max(0,a); b=min(c[-1],b); m=(c>a+.3)&(c<b-.3); return np.vstack([along(p,c,a),p[m],along(p,c,b)])
def normals(p):
    d=np.diff(p[:,:2],axis=0); d/=np.maximum(np.hypot(*d.T),1e-9)[:,None]; t=np.vstack([d[:1],d[:-1]+d[1:],d[-1:]]); l=np.maximum(np.hypot(*t.T),.35)[:,None]; t/=l
    k=np.ones(len(p)); k[1:-1]=1/np.clip(l[1:-1,0]/2,.6,1); return np.c_[t[:,1],-t[:,0]]*k[:,None],t      # to the right, direction
def shift(p,w):
    n,_=normals(p); q=p.copy(); q[:,:2]+=n*np.asarray(w).reshape(-1,1); return q
class Leg:
    """end of a street at a junction. inn/out = lanes that drive to / from the junction"""
    def __init__(s,e,atb): s.e,s.atb=e,atb; s.inn,s.out=(e.fwd,e.back) if atb else (e.back,e.fwd); s.cut=0.
    def __hash__(s): return id(s)
    def line(s): return s.e.q[::-1] if s.atb else s.e.q            # seen from the junction outwards
    def dir(s,t=14.): p=s.line()[:,:2]; c=cum(p); t=min(t,c[-1]); return unit(along(p,c,t)-p[0])
class Junction: pass
REACH=46.
def clusters(E):
    N=net.at_node(E); big={n for n,v in N.items() if len(v)>=3}; up={n:n for n in N}
    def f(n):
        while up[n]!=n: up[n]=up[up[n]]; n=up[n]
        return n
    pos={}; 
    for e in E: pos[e.a]=e.p[0]; pos[e.b]=e.p[-1]
    box={n:[*p,*p] for n,p in pos.items()}
    for e in sorted(E,key=lambda e:e.L):
        if e.L>REACH or e.a not in big or e.b not in big or e.bridge or e.tunnel: continue
        if e.ring and e.L>14: continue
        a,b=f(e.a),f(e.b)
        if a==b: continue
        x=box[a];y=box[b]; z=[min(x[0],y[0]),min(x[1],y[1]),max(x[2],y[2]),max(x[3],y[3])]
        if math.hypot(z[2]-z[0],z[3]-z[1])>78: continue
        up[a]=b; box[b]=z
    return f,N,pos,big
def joined(E):
    f,N,pos,big=clusters(E); J=collections.defaultdict(list); js=[]; of={}
    for n in N: J[f(n)].append(n)
    for ns in J.values():
        j=Junction(); j.nodes=set(ns); j.p=np.mean([pos[n] for n in ns],axis=0); j.legs=[]; j.inner=[]; j.signal=False; j.phases=[]; j.id=len(js); js.append(j)
        for n in ns: of[n]=j
    for e in E:
        a,b=of[e.a],of[e.b]
        if a is b and e.L<=REACH+.1 and not (e.bridge or e.tunnel): a.inner.append(e); continue
        la,lb=Leg(e,False),Leg(e,True); la.j,lb.j=a,b; la.node,lb.node=e.a,e.b; la.other,lb.other=lb,la; a.legs.append(la); b.legs.append(lb); e.legs=(la,lb)
    return js
def cuts(js):
    """how far from the node the area of the junction reaches on every leg"""
    for j in js:
        j.plain=len(j.legs)==2 and not j.inner and sorted([(l.inn,l.out) for l in j.legs])==sorted([(l.out,l.inn) for l in j.legs])[::1] and j.legs[0].e.lw==j.legs[1].e.lw and j.legs[0].inn==j.legs[1].out and abs(ang(j.legs[0].dir(6),-j.legs[1].dir(6)))<9
        for l in j.legs:
            p=l.line()[:,:2]; c=cum(p); l.cut=0. if j.plain else 7.
            if j.plain: continue
            ts=np.arange(0,min(60,c[-1]),1.); q=along(p,c,ts); d=l.dir()
            others=[(m.e,abs(ang(d,m.dir()))) for m in j.legs if m is not l]+[(e,min(abs(ang(d,unit(e.p[-1]-e.p[0]))),abs(ang(d,unit(e.p[0]-e.p[-1]))))) for e in j.inner]
            if len(j.legs)==1: l.cut=min(14.,c[-1]*.3); continue
            if len(j.legs)==2 and not j.inner: l.cut=18.; continue
            for e,a in others:
                dist=shapely.distance(shapely.points(q),shapely.LineString(e.p)); r=l.e.half+e.half
                if a<35: need=r*.62; top=32
                else: need=r+(3.5 if min(l.e.cls,e.cls)<4 or e.link or l.e.link else 6); top=44
                # from the junction outwards, to the first place that is clear of the other street
                near=np.where(dist<need)[0]; 
                if len(near): 
                    k=near[0]
                    while k+1<len(dist) and dist[k+1]<need: k+=1
                    l.cut=max(l.cut,min(ts[k]+1,top))
    for j in js:
        for l in j.legs:
            if l.atb: continue
            a,b=l,l.other; L=l.e.L; room=max(4.,min(14.,.35*L)) if not (a.cut==0 and b.cut==0) else 0
            if a.cut+b.cut+room>L: k=max(0,(L-room))/(a.cut+b.cut); a.cut*=k; b.cut*=k
def offsets(e,forward):
    """places of the lanes right of the axis, seen in driving direction, leftmost lane first"""
    n=e.fwd if forward else e.back
    if not e.back: return [(k+.5-n/2)*e.lw for k in range(n)]
    mid=(e.back-e.fwd)*e.lw/2; return [(k+.5)*e.lw+(mid if forward else -mid) for k in range(n)]
def resample(p,step=7.5,turn=14.):
    """points not further apart than step, closer where the line bends"""
    c=cum(p[:,:2]); d=np.diff(p[:,:2],axis=0); h=np.unwrap(np.arctan2(d[:,1],d[:,0])) if len(d) else np.zeros(1); o=[0]; last=h[0]
    for i in range(1,len(c)):
        end=i==len(c)-1; bend=0 if end else abs(h[i]-last)
        if not end and c[i]-o[-1]<.8 and bend<math.radians(turn): continue
        if not end and bend<math.radians(2.5) and c[i]-o[-1]<step*.6: continue
        n=max(1,math.ceil((c[i]-o[-1])/step)); a=o[-1]; o+=[a+(c[i]-a)*k/n for k in range(1,n+1)]
        if not end: last=h[i]
    o=np.array(o)
    if len(o)>2 and o[-1]-o[-2]<.3: o=np.delete(o,-2)
    return along(p,c,o)
def street_lanes(js,lanes,cross):
    for j in js:
        for l in j.legs:
            if not l.atb: l.arrive=l.depart=[]; l.other.arrive=l.other.depart=[]
    for j in js:
        for l in j.legs:                                      # l = the end these cars drive to
            if not l.inn: continue
            e=l.e; st=l.other.cut+cross(l.other); en=e.L-l.cut-cross(l); l.zeb=cross(l) if cross(l)>2 else 0.; l.other.zeb=cross(l.other) if cross(l.other)>2 else 0.; p=e.q if l.atb else e.q[::-1]
            c=cum(p[:,:2]); en=min(en,c[-1]); st=min(st,en-1.2); base=cut(p,st,en); ids=[]
            for w in offsets(e,l.atb):
                q=resample(shift(base,w)); ids.append(len(lanes)); lanes.append(dict(id=len(lanes),p=q,width=e.lw,speed=min(e.speed or 60,80 if not e.link else 50),next=[],left=-1,right=-1,junction=-1,group=-1,turn=0,street=e.name,edge=e))
            for a,b in zip(ids,ids[1:]): lanes[a]['right']=b; lanes[b]['left']=a
            l.arrive=ids; l.other.depart=ids
def ways_through(j,l):
    """legs one may leave by when coming in by l"""
    seen={l.node}; todo=[l.node]
    while todo:
        n=todo.pop()
        for e in j.inner:
            for a,b,ok in((e.a,e.b,e.fwd),(e.b,e.a,e.back)):
                if a==n and ok and b not in seen: seen.add(b); todo.append(b)
    return [m for m in j.legs if m is not l and m.out and m.node in seen]
def bow(a,da,b,db):
    """line from a to b that leaves and arrives in the given directions"""
    t=abs(ang(da,db)); D=b-a; L=np.hypot(*D); o=[a]
    det=da[0]*-db[1]+da[1]*db[0]
    if 12<t<160 and abs(det)>1e-6:
        x=(D[0]*-db[1]+D[1]*db[0])/det; y=(da[0]*D[1]-da[1]*D[0])/det
        if x>.5 and y<-.5:
            r=min(x,-y); s0=a+da*(x-r); s1=b+db*(y+r); n=max(4,math.ceil(t/12)); k=s0+da*r; u=np.linspace(0,1,n+1)[:,None]
            w=math.cos(math.radians(t/2)); q=((1-u)**2*s0+2*u*(1-u)*w*k+u*u*s1)/((1-u)**2+2*u*(1-u)*w+u*u)       # a true arc
            return np.vstack([a[None],q,b[None]])
    h=L*(.36 if t<100 else .7); u=np.linspace(0,1,max(4,math.ceil(L/3.5),math.ceil(t/9))+1)[:,None]; return (1-u)**3*a+3*u*(1-u)**2*(a+da*h)+3*u*u*(1-u)*(b-db*h)+u**3*b
def connect(j,lanes):
    made=[]; head={l:-l.dir(max(8,l.cut)) for l in j.legs}
    if j.plain:
        for l in j.legs:
            m=j.legs[1] if l is j.legs[0] else j.legs[0]
            for a,b in zip(l.arrive,m.depart): lanes[a]['next'].append(b); m_=(lanes[a]['p'][-1]+lanes[b]['p'][0])/2; lanes[a]['p'][-1]=m_; lanes[b]['p'][0]=m_
        return made
    for l in j.legs:
        if not l.inn: continue
        out=ways_through(j,l); h=head[l]; A=l.arrive; n=len(A); T=[]
        for m in out:
            d=ang(h,m.dir(max(8,m.cut))); T.append((d,m))
        back=[t for t in T if abs(t[0])>152]; go=[t for t in T if abs(t[0])<=152]
        if not go: go=back; back=[]
        if not go and l.out: go=[(179.,l)]
        go.sort(key=lambda t:-t[0]); S=[t for t in go if abs(t[0])<=42]; Lf=[t for t in go if t[0]>42]; R=[t for t in go if t[0]<-42]
        def add(k,m,o,d): made.append((l,m,A[k],m.depart[o],3 if abs(d)>152 else 0 if abs(d)<=42 else 1 if d>0 else 2))
        if S:
            want=sum(len(m.depart) for _,m in S); pos=0
            for x,(d,m) in enumerate(S):
                mo=len(m.depart)
                if len(S)==1:
                    i0,i1=0,n-1
                    while i1-i0+1>mo:
                        if R: i1-=1
                        elif Lf: i0+=1
                        else: i1-=1
                    ns=i1-i0+1; rt=np.array([h[1],-h[0]]); best=min(range(mo-ns+1),key=lambda o:sum(abs((lanes[m.depart[o+i]]['p'][0][:2]-lanes[A[i0+i]]['p'][-1][:2])@rt) for i in range(ns)))
                    for i in range(ns): add(i0+i,m,best+i,d)
                    for o in range(best): add(i0,m,o,d)
                    for o in range(best+ns,mo): add(i1,m,o,d)
                    for i in list(range(i0))+list(range(i1+1,n)):
                        if not(i<i0 and Lf) and not(i>i1 and R): add(i,m,0 if i<i0 else mo-1,d)
                elif x==len(S)-1: [add(n-1-i,m,mo-1-i,d) for i in range(min(mo,n))]
                elif x==0: [add(i,m,i,d) for i in range(min(mo,n))]
                else: add(min(n-1,n//2),m,0,d)
            used={a for a,*_ in [(q[2],) for q in made if q[0] is l]}
            for _,(d,m) in enumerate(Lf[:3]): add(0,m,0,d)
            for d,m in R[-3:]: add(n-1,m,len(m.depart)-1,d)
            for i in range(n):
                if A[i] not in {q[2] for q in made if q[0] is l}:
                    d,m=(Lf or S)[0] if i<n/2 else (R or S)[-1]; add(i,m,min(i,len(m.depart)-1) if i<n/2 else max(0,len(m.depart)-(n-i)),d)
        else:
            nl=0 if not Lf else n if not R else max(1,n-max(1,n//2))
            for x in range(n):
                if x<nl or (Lf and n==1):
                    for d,m in Lf: add(x,m,min(x,len(m.depart)-1),d)
                if x>=nl or (R and n==1):
                    for d,m in R: add(x,m,max(0,len(m.depart)-(n-x)),d)
    for m in j.legs:
        if m.out and not any(q[1] is m for q in made):
            c=[(abs(ang(head[l],m.dir(max(8,m.cut)))),x,l) for x,l in enumerate(j.legs) if l.inn and l is not m] or [(179.,0,l) for l in j.legs if l is m and l.inn]
            if c: a,_,l=min(c); s=ang(head[l],m.dir(max(8,m.cut))); made.append((l,m,l.arrive[0 if s>0 else -1],m.depart[0 if s>0 else -1],3 if a>152 else 0 if a<=42 else 1 if s>0 else 2))
    seen=set(); con=[]
    for l,m,a,b,t in made:
        if (a,b) in seen: continue
        seen.add((a,b)); P,Qq=lanes[a]['p'],lanes[b]['p']; da=unit(P[-1,:2]-P[-2,:2]); db=unit(Qq[1,:2]-Qq[0,:2]); q=bow(P[-1,:2],da,Qq[0,:2],db); c=cum(q); z=np.interp(c,[0,c[-1]],[P[-1,2],Qq[0,2]])
        q=resample(np.c_[q,z],4.5); k=len(lanes); lanes.append(dict(id=k,p=q,width=min(lanes[a]['width'],lanes[b]['width']),speed=min(lanes[a]['speed'],lanes[b]['speed']) if t==0 else 28 if t==1 else 22 if t==2 else 14,next=[b],left=-1,right=-1,junction=j.id,group=-1,turn=t,street=lanes[b]['street'],legs=(l,m))); lanes[a]['next'].append(k); con.append(k)
    return con
def close(a,b,gap): return shapely.distance(shapely.LineString(a[:,:2]),shapely.LineString(b[:,:2]))<gap
def signals(j,con,lanes):
    """lights where two streets cross. Paths that meet are never green together"""
    C=[lanes[k] for k in con]; A=sorted({id(c['legs'][0]):c['legs'][0] for c in C}.values(),key=lambda l:-l.e.cls)
    if len(A)<2: return
    major=[l for l in A if l.e.cls>=3 and not l.e.link and not l.e.ring]
    def crossing(x,y): a,b=x['p'],y['p']; return x['legs'][0] is not y['legs'][0] and abs(ang(a[-1,:2]-a[0,:2],b[-1,:2]-b[0,:2]))>35 and shapely.crosses(shapely.LineString(a[:,:2]),shapely.LineString(b[:,:2]))
    if len(major)<2 or not any(crossing(x,y) for x in C for y in C if x['turn']==0 and y['turn'] in(0,1) and x['legs'][0] in major and y['legs'][0] in major): return
    groups={}
    for c in C: groups.setdefault((id(c['legs'][0]),0 if c['turn']==0 else 1 if c['turn'] in(1,3) else 2),[]).append(c)
    G=list(groups.values())
    for k,gr in enumerate(G):
        for c in gr: c['group']=k
    n=len(G); clash=np.zeros((n,n),bool)
    for x in range(n):
        for y in range(x):
            if G[x][0]['legs'][0] is G[y][0]['legs'][0]: continue
            if any(close(p['p'],q['p'],2.3) for p in G[x] for q in G[y]): clash[x,y]=clash[y,x]=True
    w=np.array([sum(3 if c['turn']==0 else 1 for c in gr)*gr[0]['legs'][0].e.cls for gr in G]); left=set(range(n)); ph=[]
    while left:
        s=[max(left,key=lambda k:w[k])]
        while True:
            can=[k for k in range(n) if k not in s and not clash[k,s].any()]
            if not can: break
            same={id(G[k][0]['legs'][0]) for k in s}; s.append(max(can,key=lambda k:(k in left)*1000+w[k]+40*(id(G[k][0]['legs'][0]) in same)))
        ph.append((sorted(s),18. if max(G[k][0]['legs'][0].e.cls for k in s if k in left)>=4 and any(G[k][0]['turn']==0 for k in s if k in left) else 12. if any(G[k][0]['turn']==0 for k in s if k in left) else 9.)); left-=set(s)
    if len(ph)<2:
        for c in C: c['group']=-1
        return
    j.signal=True; j.phases=ph
def build(E,Z,G,zebra=5.4,log=print):
    for e,z in zip(E,Z): e.q=np.c_[e.p,z]; e.legs=()
    js=joined(E); cuts(js); lanes=[]
    busy=lambda j:len(j.legs)+len(j.inner)>=3
    def cross(l): return 0. if l.j.plain else zebra if busy(l.j) and not l.e.link and l.e.cls<5 and l.e.L>40 and not l.e.ring and max((abs(ang(l.dir(),m.dir()))%180 if m is not l else 0) for m in l.j.legs)>40 and l.e.L-l.cut-l.other.cut>24 else .8
    street_lanes(js,lanes,cross)
    for j in js: j.con=connect(j,lanes); signals(j,j.con,lanes)
    n=np.cumsum([0]+[len(l['p']) for l in lanes]); z=G(np.vstack([l['p'][:,:2] for l in lanes]))
    for l,a,b in zip(lanes,n,n[1:]): l['lift']=l['p'][:,2].copy(); l['p'][:,2]+=z[a:b]
    log(len(js),'junctions',sum(j.signal for j in js),'with lights',collections.Counter(len(j.phases) for j in js if j.signal),len(lanes),'lanes')
    return js,lanes
