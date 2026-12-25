"""Paints the common texture of the guns: worn steel, walnut, rubber, from solid noise and a height picture. Colours are linear."""
import numpy as np, numba as nb, cv2
from scipy import ndimage
lin=lambda *c:np.power(np.array(c,float)/255.,2.2)
@nb.njit(cache=True,fastmath=True)
def _h(i,j,k): n=(i*374761393+j*668265263+k*1274126177)&0xffffffff; n=((n^(n>>13))*1274126177)&0xffffffff; return ((n^(n>>16))&0xffffff)/16777215.
@nb.njit(cache=True,fastmath=True,parallel=True)
def noise(P):
    """smooth noise 0..1 at points (n, 3)"""
    o=np.empty(len(P))
    for q in nb.prange(len(P)):
        x,y,z=P[q,0]+500.,P[q,1]+500.,P[q,2]+500.; i,j,k=int(np.floor(x)),int(np.floor(y)),int(np.floor(z)); u,v,w=x-i,y-j,z-k; u=u*u*u*(u*(u*6-15)+10); v=v*v*v*(v*(v*6-15)+10); w=w*w*w*(w*(w*6-15)+10); s=0.
        for a in range(2):
            for b in range(2):
                for c in range(2): s+=_h(i+a,j+b,k+c)*(u if a else 1-u)*(v if b else 1-v)*(w if c else 1-w)
        o[q]=s
    return o
def fbm(P,scale,oct=4,gain=.5,seed=0.):
    s=np.asarray(scale,float)*np.ones(3); o=0;a=1;t=0
    for k in range(oct): o=o+a*noise(P*s*2.03**k+seed+k*17.3); t+=a; a*=gain
    return o/t
def step(a,b,x): x=np.clip((x-a)/(b-a),0,1); return x*x*(3-2*x)
mix=lambda a,b,t:a+(b-a)*np.asarray(t)[...,None]         # colours a, b and one number per texel
class Skin:
    """All texels of the texture that belong to a gun, with their place on it. Functions of the guns change c, s, m, h and the masks."""
    def __init__(s,P,N,E,name,ppm):
        s.P,s.N,s.E,s.name=P,N,E,name; n=len(P); s.x,s.y,s.z=P.T; s.c=np.zeros((n,3)); s.s=np.zeros(n); s.m=np.zeros(n); s.h=np.zeros(n); s.soft=np.zeros(n); s.dirt=np.zeros(n); s.edge=np.zeros(n); s.wood=np.zeros(n,bool); s.keep=np.zeros(n); s.ppm=ppm
        s.names=np.unique(name)
    def on(s,*start): return np.isin(s.name,[n for n in s.names if any(n.startswith(q) for q in start)])
    # ---- materials
    def steel(s,k,tone=(56,58,63),smooth=.62,seed=0.,brown=.35):
        P=s.P[k]; f=fbm(P,(160,160,60),4,seed=seed); g=fbm(P,(900,900,140),2,seed=seed+3); c=lin(*tone)[None]*(.78+.44*f)[:,None]; r=step(.60,.80,fbm(P,70,4,seed=seed+9))*brown; c=c*(1-r[:,None])+lin(74,56,44)*r[:,None]*.8
        s.c[k]=c; s.m[k]=1-.55*r; s.s[k]=np.clip(smooth-.10*(g-.5)-.16*(1-f)-.28*r,.1,.9); s.keep[k]=0
    def walnut(s,k,dark=(52,34,24),light=(120,82,54),smooth=.50,seed=0.,axis=(0,.08,1),ring=62.):
        P=s.P[k]; w=fbm(P,(26,26,5),4,seed=seed)-.5; a=P[:,1]+np.abs(P[:,0])*.55+P[:,2]*axis[1]+w*.045; r=.5+.5*np.sin(2*np.pi*a*ring*(.8+.5*fbm(P,(9,9,2),2,seed=seed+2))); big=fbm(P,(16,16,2.6),3,seed=seed+4); fine=fbm(P,(520,520,12),3,seed=seed+7); pore=step(.62,.80,noise(P*np.array([1500,1500,36.])+seed))*step(.40,.62,fbm(P,(120,120,10),2,seed=seed+1))
        t=np.clip(.16+.30*r**1.5+.85*(big-.36)+.42*(fine-.5),0,1); c=mix(lin(*dark)[None],lin(*light)[None],t); c=c*(1-.5*pore)[:,None]; s.c[k]=c; s.m[k]=0; s.s[k]=smooth-.20*pore-.10*(fine-.5); s.h[k]-=pore*.00005; s.wood|=k
    def rubber(s,k,tone=(30,30,31),smooth=.27,seed=0.,grain=.00005): P=s.P[k]; f=fbm(P,(420,420,420),3,seed=seed); s.c[k]=lin(*tone)[None]*(.85+.3*fbm(P,60,3,seed=seed+2))[:,None]; s.m[k]=0; s.s[k]=smooth+.07*(f-.5); s.h[k]+=(noise(P*2600.+seed)-.5)*grain; s.keep[k]=1
    # ---- drawing on it (height in metres, minus = into the material)
    def cut(s,k,d,depth,width=.0006,dark=.55):
        """a line or a rim: d = distance to it in metres"""
        q=np.exp(-(d/width)**2)*k; s.h-=q*depth; s.dirt=np.maximum(s.dirt,q*dark)
    def pocket(s,k,sd,depth,soft=.0004,dark=.0):
        """an area pressed in: sd = signed distance, inside negative"""
        q=(1-step(-soft,soft,sd))*k; s.h-=q*depth; s.dirt=np.maximum(s.dirt,q*dark); return q
    def screw(s,k,a,b,z,y,r=.0032,turn=.6,tone=None):
        d=np.hypot(a-z,b-y); q=(d<r)*k; s.cut(k*(d<r*1.6),np.abs(d-r),.0004,.00035,.8); t=np.abs((a-z)*np.sin(turn)-(b-y)*np.cos(turn)); s.h-=q*np.exp(-(t/.00035)**2)*.0005*(d<r*.86); s.dirt=np.maximum(s.dirt,q*np.exp(-(t/.0004)**2)*.9); s.steel_at(q>0,tone or (92,92,96)); return q
    def steel_at(s,k,tone,smooth=.6):
        if k.any(): s.c[k]=lin(*tone); s.m[k]=1; s.s[k]=smooth; s.wood&=~k; s.keep[k]=0
def sd_box(a,b,ca,cb,wa,wb,r=0.): qa=np.abs(a-ca)-wa+r; qb=np.abs(b-cb)-wb+r; return np.hypot(np.maximum(qa,0),np.maximum(qb,0))+np.minimum(np.maximum(qa,qb),0)-r
def sd_line(a,b,p,q):
    p,q=np.array(p,float),np.array(q,float); d=q-p; t=np.clip(((a-p[0])*d[0]+(b-p[1])*d[1])/(d@d+1e-12),0,1); return np.hypot(a-p[0]-t*d[0],b-p[1]-t*d[1])
def star(a,b,r,n=8,inner=.62):
    """distance to the outline of a star, the pattern of old wooden doors"""
    ph=np.arctan2(b,a); R=np.hypot(a,b); w=np.pi/n; q=np.abs((ph+w)%(2*w)-w); x,y=R*np.cos(q),R*np.sin(q); p1=np.array([r,0]); p2=np.array([r*inner*np.cos(w),r*inner*np.sin(w)]); return sd_line(x,y,p1,p2)
def finish(size,yx,sk,ao,isles,ids):
    """wear, dirt, normals: returns colour + smoothness and normal + metal + occlusion as pictures"""
    Y,X=yx; full=lambda v,f=0.:_put(v,Y,X,size,f)
    ppm=full(sk.ppm,1000.); cover=np.zeros((size,size),bool); cover[Y,X]=True; near=ndimage.distance_transform_edt(~cover,return_distances=False,return_indices=True)
    grow=lambda v:v[near[0],near[1]]
    edge=full(sk.E); d=ndimage.distance_transform_edt(edge<.35)/ppm; P=sk.P; at=lambda im:im[Y,X]
    n1=fbm(P,(210,210,90),4,seed=31); n2=fbm(P,(1100,1100,1100),2,seed=5); n3=fbm(P,45,3,seed=77)
    H=grow(full(sk.h)); smoothH=cv2.GaussianBlur(H,(0,0),2.2); bump=at(H-smoothH)*at(ppm); hollow=np.clip(-bump*1.6,0,1); ridge=np.clip(bump*2.2,0,1)
    # ---- edges rubbed bare
    rub=n1*.55+n2*.15+n3*.30; wear=np.exp(-(at(d)/.00065)**1.5)*step(.36,.56,rub)+.55*np.exp(-at(d)/.0016)*step(.56,.70,rub); wear=np.maximum(wear,np.maximum(ridge*step(.45,.7,n1),sk.edge*step(.35,.65,n1*.6+n2*.4))); wear*=1-.75*sk.keep
    metal=sk.m>.4; k=metal; w=np.clip(wear*.85,0,1); bare=lin(142,142,147)*(.75+.5*n2)[:,None]
    sk.c[k]=mix(sk.c[k],bare[k],w[k]*.8); sk.s[k]=sk.s[k]*(1-w[k])+w[k]*(.60+.12*n2[k]); sk.m[k]=np.maximum(sk.m[k],w[k])
    k=sk.wood; pale=lin(176,128,84); sk.c[k]=mix(sk.c[k],pale[None]*(.8+.4*n2[k])[:,None],np.clip(wear[k]*.55,0,1)); sk.s[k]-=.14*wear[k]
    k=~metal&~sk.wood; sk.c[k]=sk.c[k]*(1+.8*wear[k])[:,None]; sk.s[k]+=.10*wear[k]
    # ---- long fine scratches on steel
    a=noise(P*np.array([260,260,8000.])+3.)*0+noise(np.c_[P[:,0]*300+P[:,1]*2200,P[:,2]*46+P[:,1]*30,P[:,0]*40])*1.; sc=step(.86,.97,a)*step(.45,.7,n3)*metal; sk.c+=(lin(120,120,124)-sk.c)*(sc*.30)[:,None]; sk.s-=sc*.06
    # ---- dirt in corners and lines
    q=np.clip(np.maximum(np.maximum(hollow,sk.dirt),(1-ao)*1.25-.35),0,1)*(.65+.5*n1); q=np.clip(q,0,1); grime=lin(33,28,23); sk.c=mix(sk.c,grime[None],q*.72); sk.s=np.clip(sk.s*(1-.55*q),.04,.92); sk.m=sk.m*(1-.7*q)
    sk.c*= (0.93+.14*n3)[:,None]
    # ---- pictures
    dx=(np.roll(H,-1,1)-np.roll(H,1,1))*.5*ppm; dy=(np.roll(H,1,0)-np.roll(H,-1,0))*.5*ppm; dx[~cover]=0; dy[~cover]=0; nz=1/np.sqrt(1+dx*dx+dy*dy); col=np.dstack([grow(full(sk.c[:,i])) for i in range(3)]); sm=grow(full(sk.s)); me=grow(full(sk.m)); oc=grow(full(np.clip(.25+.75*ao,0,1)*(1-.35*np.clip(np.maximum(sk.dirt,hollow),0,1))))
    alb=np.dstack([np.clip(np.power(np.clip(col,0,1),1/2.2),0,1),np.clip(sm,0,1)]); shp=np.dstack([-dx*nz*.5+.5,-dy*nz*.5+.5,np.clip(me,0,1),np.clip(oc,0,1)]); return (alb*255+.5).astype(np.uint8),(np.clip(shp,0,1)*255+.5).astype(np.uint8)
def _put(v,Y,X,size,f): im=np.full((size,size),float(f)); im[Y,X]=v; return im
