"""Ground height of the real Tashkent and the heights of its roads: bridges rise over what they cross, underpasses dive."""
import math,numpy as np,shapely,scipy.sparse as sp
from scipy.sparse.linalg import spsolve
from scipy.ndimage import map_coordinates
import net
STEP=8.; OVER=6.6; UNDER=6.0; LAM=52.
class Ground:
    """metres above Amir Temur square"""
    def __init__(s,f=None):
        d=np.load(f or net.D+'/ground.npz'); s.h,s.la,s.lo=d['h'].astype(float),float(d['lat0']),float(d['lon0']); s.zero=0; s.zero=float(s(np.zeros((1,2)))[0])
    def __call__(s,p):
        p=np.atleast_2d(p); r=(s.la-(net.LAT+p[:,1]/net.KY))*3600; c=(net.LON+p[:,0]/net.KX-s.lo)*3600
        return map_coordinates(s.h,[r,c],order=3,mode='nearest')-s.zero
def rows(e,step=STEP):
    """points along a street: every bend, and never further apart than step"""
    p=e.p; d=np.hypot(*np.diff(p,axis=0).T); o=[p[:1]]
    for i,L in enumerate(d):
        n=max(1,math.ceil(L/step)); t=np.arange(1,n+1)[:,None]/n; o.append(p[i]+(p[i+1]-p[i])*t)
    q=np.vstack(o); k=np.r_[True,np.hypot(*np.diff(q,axis=0).T)>.05]; k[-1]=True; return q[k]
def solve(E,G,log=print):
    first={}; n=0; idx=[]; P=[]; own=[]
    for k,e in enumerate(E):
        q=rows(e); e.p=q; ii=[]
        for j,x in enumerate(q):
            key=e.a if j==0 else e.b if j==len(q)-1 else None
            if key is not None and key in first: ii.append(first[key]); continue
            if key is not None: first[key]=n
            ii.append(n); P.append(x); own.append(k); n+=1
        idx.append(np.array(ii))
    P=np.array(P); g=G(P); lines=[shapely.LineString(e.p) for e in E]; tree=shapely.STRtree(lines)
    R=[];C=[];V=[];B=[]; m=0
    def row(cols,vals,b):
        nonlocal m
        R.extend([m]*len(cols)); C.extend(cols); V.extend(vals); B.append(b); m+=1
    # z = height above the ground g. The road itself must be smooth: curvature of g+z
    for e,ii in zip(E,idx):
        d=np.maximum(np.hypot(*np.diff(e.p,axis=0).T),.5)
        for j in range(1,len(ii)-1):
            a,b=d[j-1],d[j]; w=LAM*LAM*math.sqrt((a+b)/2/STEP); c=[2/(a*(a+b)),-2/(a*b),2/(b*(a+b))]; I=ii[j-1:j+2]
            row(I,[w*x for x in c],-.3*w*float(np.dot(c,g[I])))
    N={}
    for e,ii in zip(E,idx): N.setdefault(e.a,[]).append((ii[0],ii[1],e,e.p[1]-e.p[0])); N.setdefault(e.b,[]).append((ii[-1],ii[-2],e,e.p[-2]-e.p[-1]))
    for v in N.values():                                    # straight on over a node: no kink
        for x in range(len(v)):
            for y in range(x):
                a,b=v[x],v[y]; la,lb=np.hypot(*a[3]),np.hypot(*b[3])
                if la<.3 or lb<.3 or np.dot(a[3],b[3])/(la*lb)>-.85: continue
                w=LAM*LAM; c=[2/(la*(la+lb)),-2/(la*lb),2/(lb*(la+lb))]; row([a[1],a[0],b[1]],[w*q for q in c],0.)
    for i in range(n): row([i],[1.],0.)
    # neighbours side by side stand at one height; what crosses above or below makes the demand
    want=[]; cross=set(); i,j=tree.query(lines,predicate='intersects')
    for a,b in zip(i,j):
        if a>=b or E[a].level==E[b].level: continue
        x=lines[a].intersection(lines[b])
        for q in shapely.get_parts(x):
            q=np.array(q.centroid.coords[0]); ends=[E[a].p[0],E[a].p[-1],E[b].p[0],E[b].p[-1]]
            hi,lo=(a,b) if E[a].level>E[b].level else (b,a)
            if min(np.hypot(*(q-z)) for z in ends)<1.: continue
            cross.add((a,b)); ih=idx[hi][np.argmin(np.hypot(*(E[hi].p-q).T))]; il=idx[lo][np.argmin(np.hypot(*(E[lo].p-q).T))]
            want.append((ih,il,hi,lo))
    own=np.array(own); st=shapely.STRtree(shapely.points(P)); half=np.array([e.half for e in E]); lev=np.array([e.level for e in E])
    a,b=st.query(shapely.points(P),predicate='dwithin',distance=22.); k=(a<b)&(own[a]!=own[b]); a,b=a[k],b[k]; gap=np.hypot(*(P[a]-P[b]).T)-half[own[a]]-half[own[b]]; cnt=0
    for x,y,f in zip(a,b,gap):
        u,v=sorted((own[x],own[y]))
        if (u,v) in cross or f>7 or (lev[u]!=lev[v] and f>1) or E[u].tunnel!=E[v].tunnel: continue
        w=12. if f<.5 else 2.5 if lev[u]==lev[v] else 0
        if w: row([x,y],[w,-w],0.); cnt+=1
    A0=sp.csr_matrix((V,(R,C)),shape=(m,n)); B0=np.array(B); z=np.zeros(n); tun={k for k,e in enumerate(E) if e.tunnel}
    log(n,'points',len(want),'crossings',cnt,'pairs')
    on=np.ones(len(want),bool)
    for it in range(4):
        r=[];c=[];v=[];bb=[];q=0
        for t,(h,l,hi,lo) in enumerate(want):
            if not on[t]: continue
            need=UNDER+.6 if lo in tun else OVER; r+=[q,q]; c+=[h,l]; v+=[400.,-400.]; bb.append(400.*(need+g[l]-g[h])); q+=1
            if lo in tun: r+=[q]; c+=[h]; v+=[60.]; bb.append(0.); q+=1     # the street above an underpass stays on the ground
            elif hi not in tun: r+=[q]; c+=[l]; v+=[60.]; bb.append(0.); q+=1  # the street under a bridge stays on the ground
        A=sp.vstack([A0,sp.csr_matrix((v,(r,c)),shape=(q,n))]).tocsr(); b_=np.r_[B0,bb]; z=spsolve((A.T@A).tocsc(),A.T@b_)
        on=np.array([(z[h]+g[h]-z[l]-g[l])<(UNDER+.6 if lo in tun else OVER)+.05 or on[t] for t,(h,l,hi,lo) in enumerate(want)])
        break
    Z=[z[ii] for ii in idx]
    return Z,[g[ii] for ii in idx],want
if __name__=='__main__':
    import sys,time; t=time.time()
    E=net.join(net.strong(net.load())); G=Ground(); Z,g,want=solve(E,G); sl=[]; 
    for e,z,h in zip(E,Z,g):
        d=np.hypot(*np.diff(e.p,axis=0).T); s=np.abs(np.diff(z+h))/np.maximum(d,1); sl+=list(s[d>2])
    print('time',round(time.time()-t),'slope',np.percentile(sl,[50,90,99,99.9,100]).round(3)); print('lift',min(z.min() for z in Z).round(1),max(z.max() for z in Z).round(1),'high km',round(sum(e.L*np.mean(z>.35) for e,z in zip(E,Z))/1000,1),'low km',round(sum(e.L*np.mean(z<-.35) for e,z in zip(E,Z))/1000,1))
