"""Light alloy wheels, drawn: alloy(...) -> list of (swatch, V, N); x = outwards, wheel plane y z. fit(O,J,q,...) puts one with a round tyre on a finished car."""
from wheel import *
def nrm(V): n=np.cross(V[:,1]-V[:,0],V[:,2]-V[:,0]);n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12);return n
def alloy(R,n=5,twin=6.,spread_=13.,w0=.030,w1=.026,hub=.062,face_=.0,dish=.018,h=.0975,thick=.030,turn=0.,top='rim',side='rimdark',nuts=5):
    """R = inner radius of the rim, face_ = how far the spokes stand inside the tyre side at the rim, dish = how much deeper the hub lies"""
    out=[];xo=h-.012-face_;rs=np.linspace(hub*.7,R*.985,6);X=lambda r:xo-dish*(1-((r-hub)/(R-hub)).clip(0,1))**1.6
    def add(k,T,look): 
        T=np.array(T);m=nrm(T);f=(m*look(T.mean(1))).sum(1)<0;T[f]=T[f][:,::-1];m[f]*=-1;out.append((k,T,np.repeat(m[:,None],3,1)))
    for i in range(n):
        for s in((-1,1) if twin else(0,)):
            c=np.radians(i*360/n+turn+s*(twin+(spread_-twin)*((rs-rs[0])/(rs[-1]-rs[0]))**.8)) if twin else np.full(6,np.radians(i*360/n+turn));P=[]
            for j,r in enumerate(rs):
                w=(w0+(w1-w0)*j/5)/2;e=np.array([0,np.cos(c[j]),np.sin(c[j])]);t=np.array([0,-np.sin(c[j]),np.cos(c[j])]);x=X(np.array(r));P.append([e*r+t*a+[x+b,0,0] for a,b in((-w*1.1,-thick),(-w,-.005),(-w*.72,0),(w*.72,0),(w,-.005),(w*1.1,-thick))])
            P=np.array(P)
            for a in range(5):
                T=[]
                for j in range(5): p,q,r_,s_=P[j,a],P[j+1,a],P[j+1,a+1],P[j,a+1];T+=[[p,q,r_],[p,r_,s_]]
                mid=P[:,2:4].mean((0,1))+[-.02,0,0];add(side if a in(0,4) else top,T,lambda m,P=P:np.concatenate([np.array([[1,0,0]])*(.05 if a in(0,4) else 1)+0*m[:1] for _ in m])+(np.cross([1,0,0],[0,np.cos(c[2]),np.sin(c[2])])*(-1 if a<2 else 1)*(0 if a==2 else .6))[None])
    def ring(k,pf,seg,look):
        V,W=lathe(pf,seg);a=(W*look(V)).sum(-1);W[a<0]*=-1;out.append((k,V,W))
    ax=np.array([1,0,0]);rad=lambda V:np.stack([0*V[...,0],V[...,1],V[...,2]],-1)
    ring(top,[(X(np.array(hub))+.001,hub*.99),(X(np.array(hub))+.004,hub*.80),(X(np.array(hub))+.002,hub*.50)],20,lambda V:ax+0*V);ring('satin',[(X(np.array(hub))+.002,hub*.50),(X(np.array(hub))+.008,hub*.42),(X(np.array(hub))+.009,.0005)],16,lambda V:ax+0*V)
    ring(side,[(X(np.array(hub))-.03,hub),(X(np.array(hub))+.001,hub*.99)],20,rad)
    ring(top,[(-h*.2,R*.93),(xo-.02,R*.955),(xo-.004,R*.985),(xo+.002,R*1.0),(h-.006,R*1.02),(h-.005,R*1.045)],40,lambda V:ax*1.-rad(V)*2)
    for i in range(nuts):
        a=np.radians(i*360/nuts+turn+180/nuts);c=np.array([X(np.array(hub*.74))+.0045,np.cos(a)*hub*.68,np.sin(a)*hub*.68]);p=[c+[0,.0065*np.cos(t),.0065*np.sin(t)] for t in np.arange(6)*np.pi/3];add('rimdark',[[c+[.003,0,0],p[k],p[(k+1)%6]] for k in range(6)],lambda m:np.array([[1.,0,0]]))
    return out
def fit(O,J,q,R,width,rim,x,**kw):
    n=tyre(O,J,q,R,width,rim,x,drop=('tyre','rim','rimdark','satin','chrome','plastic','gloss'));o=O[f'Wheel_{q}_LOD0'];A=read(o);sd=-1 if q[1]=='L' else 1;c=np.array([J['wheels'][('FL','FR','RL','RR').index(q)][k] for k in 'xyz']);L=[A];col=np.median(A[3].reshape(-1,4),0)
    for k,V,W in alloy(rim,h=width/2,**kw):
        V=V*[sd,1,1];W=W*[sd,1,1];V,W=face(V.copy(),W.copy());cc=np.tile(col,(len(V),3,1));cc[...,0]=1.;L.append((B(V+c),B(W),np.tile(uvof(k),(len(V),3,1)),cc))
    A=join(*L);write(o,A);J['tris'][f'Wheel_{q}_LOD0']=len(A[0]);o1=O.get(f'Wheel_{q}_LOD1')
    if o1:                                              # the far wheel gets the same colour
        a=list(read(o1));s=swatch(a[2]);a[2][np.isin(s,['rimdark','gloss','plastic'])]=uvof(kw.get('top','rim'));write(o1,tuple(a))
    return len(A[0])
