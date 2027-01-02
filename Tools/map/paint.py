"""White paint on the streets: lane lines, stop lines, zebras, arrows."""
import math,numpy as np
import lanes as ln, mesh
ARROW={k:((.5+x/1024,.5+(x+102)/1024),(640/1024,1.)) for k,x in dict(S=0,L=102,R=204,SL=306,SR=408).items()}
def make(E,js,L,w):
    o=[]; tops={}
    for s in w.strips: tops.setdefault(id(s.e),[]).append(s)
    def put(e,c,a,b,off,half,v0=0.,vlen=7.,rev=False):
        """line along a street from a to b metres, off metres right of the axis; cut where the road leaves the ground"""
        cutp=[a,b]; S=tops.get(id(e),[])
        for s in S:
            for k in(s.a,s.b):
                if a+.05<c[k]<b-.05: cutp.append(c[k])
        cutp=sorted(cutp)
        for x,y in zip(cutp,cutp[1:]):
            if y-x<.15: continue
            st=next((s for s in S if c[s.a]<=(x+y)/2<=c[s.b]),None); p=ln.cut(e.q,x,y); d=ln.cum(p[:,:2]); z=None
            if st is not None: z=np.interp(x+d,c[st.a:st.b+1],st.top)
            elif y-x>6: n=max(2,math.ceil((y-x)/4)+1); t=np.union1d(np.linspace(0,d[-1],n),d); t=t[np.r_[True,np.diff(t)>.2]]; p=ln.along(p,d,t)
            o.append(mesh.band(ln.shift(p,off)[:,:2],half,z,vlen,v0))
    def quad(e,c,s,off,u0,u1,v0,v1,w_,len_,out,strength=235):
        """picture of w_ x len_ metres lying across the axis at s; out = +1 when its top points along the street"""
        st=next((q for q in tops.get(id(e),[]) if c[q.a]<=s<=c[q.b]),None); a,b=s-len_/2,s+len_/2
        if a<0 or b>c[-1]: return
        p=ln.along(e.q,c,np.array([a,b])); m=mesh.Line(); n,_=ln.normals(p); f=out; l,r=off-w_/2,off+w_/2
        m.l=p[:,:2]+n*l; m.r=p[:,:2]+n*r; m.z=np.interp([a,b],c[st.a:st.b+1],st.top) if st is not None else None; m.high=st is not None; m.at=m.l[0]
        A,B=(u0,u1) if f>0 else (u1,u0); y0,y1=(v0,v1) if f>0 else (v1,v0); m.uv=np.array([[A,y0],[A,y1],[B,y0],[B,y1]]); o.append(m)
    # where the lanes of every street begin and end
    span={}
    for l in L:
        if l['junction']>=0: continue
        span.setdefault(id(l['edge']),[]).append(l)
    for e in E:
        if not getattr(e,'legs',None): continue
        c=ln.cum(e.q[:,:2]); la,lb=e.legs; busy=lambda g:len(g.j.legs)+len(g.j.inner)>=3
        S=span.get(id(e),[]); 
        if not S: continue
        def far(g): return getattr(g,'zeb',0.)
        a,b=la.cut+far(la),e.L-lb.cut-far(lb)
        if b-a<5: continue
        fast=e.cls>=5; on,off=(4.,8.) if fast else (3.,6.)
        def solid(g): return 0. if not busy(g) or not g.inn else min(28. if g.j.signal else 12.,(b-a)*.3)
        for fwd,n,g in((True,e.fwd,lb),(False,e.back,la)):
            if n<2: continue
            O=ln.offsets(e,fwd); so=solid(g)
            for k in range(1,n):
                m=(O[k-1]+O[k])/2; m=m if fwd else -m; x0,x1=(a,b-so) if fwd else (a+so,b)
                if so>1: put(e,c,*((b-so,b) if fwd else (a,a+so)),m,.065)
                N=max(1,round((x1-x0)/(on+off))); st=(x1-x0)/N
                for i in range(N): put(e,c,x0+i*st+off/2,x0+i*st+off/2+on,m,.065,v0=(i*.37)%1)
        if e.back and e.fwd:
            mid=(e.back-e.fwd)*e.lw/2
            if e.fwd+e.back>2: put(e,c,a,b,mid-.12,.055); put(e,c,a,b,mid+.12,.055)
            else:
                N=max(1,round((b-a)/9))
                for i in range(N): put(e,c,a+i*(b-a)/N+3,a+i*(b-a)/N+6,mid,.06)
        if fast or (e.cls==4 and not e.back):
            for sg in(-1,1): put(e,c,a,b,sg*(e.half-.38),.065)
        for g,at,sg in((la,a,-1),(lb,b,1)):                 # sg: along the street the cars come by
            if not g.inn or not busy(g): continue
            n=g.inn; O=ln.offsets(e,sg>0); lo,hi=O[0]-e.lw/2+.15,O[-1]+e.lw/2-.15
            if g.j.signal or far(g): quad(e,c,at-sg*.35,(lo+hi)/2*sg,mesh.U0,mesh.U1,0,(hi-lo)/7,hi-lo,.4,sg) if False else cross(e,c,at-sg*.35,lo*sg,hi*sg,.2,tops,o)
            if g.j.signal and b-a>40:
                for x,k in enumerate(g.arrive):
                    t={L[q]['turn'] for q in L[k]['next'] if L[q]['junction']>=0}-{3}
                    if not t: continue
                    name='S' if t=={0} else 'L' if t=={1} else 'R' if t=={2} else 'SL' if t=={0,1} else 'SR' if t=={0,2} else None
                    if not name or (name=='S' and n<2): continue
                    (u0,u1),(v0,v1)=ARROW[name]
                    for d in(9,34):
                        if d+4<b-a: quad(e,c,at-sg*d,O[x]*sg,u0,u1,v0,v1,1.35,5.,sg)
            if far(g):
                pass
        for g,at,sg in((la,la.cut,1),(lb,e.L-lb.cut,-1)):   # zebra between the junction and the stop line
            if not far(g): continue
            s=at+sg*(far(g)-1.)/2; x=-e.half+.45
            while x<e.half-.3: put(e,c,s-1.9,s+1.9,x,.23,v0=(x*.31)%1); x+=.92
    return o
def cross(e,c,s,w0,w1,half,tops,o):
    """line across the street"""
    st=next((q for q in tops.get(id(e),[]) if c[q.a]<=s<=c[q.b]),None); w0,w1=min(w0,w1),max(w0,w1); n=max(2,math.ceil((w1-w0)/3.2)+1); a=ln.along(e.q,c,np.array([s-.01,s+.01])); N,_=ln.normals(a); p=a.mean(0)[:2]+N[0]*np.linspace(w0,w1,n)[:,None]
    o.append(mesh.band(p,half,np.full(n,np.interp(s,c[st.a:st.b+1],st.top)) if st is not None else None))
