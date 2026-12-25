"""The cast: builds every person at full detail as a list of parts (metres, MakeHuman axes)."""
import numpy as np, cv2, sys, functools
sys.path.insert(0,'/home/claude/work/life/src')
import mh, rast, cloth
from body import *
from rig import *
NONE,TOP,BOTTOM,HAIR=0,1,2,3                       # which tint of the material colours a part
C=lambda h:tuple(int(h[i:i+2],16) for i in(0,2,4))
SK={'male':{'young':'skin_young_{}_male.jpg','mid':'skin_middleage_{}_male.jpg','old':'skin_old_{}_male.jpg'},'female':{'young':'skin_young_{}_female.jpg','mid':'skin_middleage_{}_female.jpg','old':'skin_old_{}_female.jpg'}}
BUVS=B.a['uvs'].reshape(-1,2).astype(float); BF,BFU=base_faces(); VUV=np.zeros(len(B.pos),int); VUV[BF.ravel()]=BFU.ravel()
def part(name,V,F,UV,FU,tex,W,mask=NONE,alpha=0.,two=False,size=1.): return dict(name=name,V=V,F=F,UV=UV,FU=FU,tex=tex,W=W,mask=mask,alpha=alpha,two=two,size=size)
def sample(tex,UV,FU):
    c=UV[FU].mean(1); h,w=tex.shape[:2]; return tex[np.clip(((1-c[:,1]%1)*h).astype(int),0,h-1),np.clip((c[:,0]%1*w).astype(int),0,w-1)].astype(int),c
def skin(sex,age,mix,tone=(1,1,1),bare=False,stubble=0.,seed=0):
    n=SK[sex][age]; 
    def g(r): f=n.format(r); f=f.replace('.jpg','_bare.jpg') if bare else f; return tex(f,2048)[:,:,:3].astype(np.float32)
    s=g('caucasian')*(1-mix)+g('asian')*mix; m=np.array([198,150,120],np.float32); s=(s-m)*.96+m; return np.clip(s*np.array(tone,np.float32),0,255)
def paint_brows(s,p,brow,col=(28,20,16),k=.92):
    """Draws the eyebrow card into the skin texture instead of adding geometry."""
    x=Proxy(f'proxies/eyebrows_{brow}.pack'); t=tex(x.mat['diffuse']); h,w=s.shape[:2]; uv=BUVS[VUV[x.refs]]; q=(uv*x.w[:,:,None]).sum(1); acc=np.zeros((h,w),np.float32)
    P=np.c_[q[:,0]*w,(1-q[:,1])*h]; th,tw=t.shape[:2]
    for f,fu in zip(x.F,x.FU):
        d=P[f].astype(np.float32); a=(np.c_[x.uv[fu,0]*tw,(1-x.uv[fu,1])*th]).astype(np.float32); lo=np.floor(d.min(0)).astype(int)-1; hi=np.ceil(d.max(0)).astype(int)+2; sz=hi-lo
        if (sz<=0).any() or (sz>400).any(): continue
        M=cv2.getAffineTransform(a,(d-lo).astype(np.float32)); al=cv2.warpAffine(t[:,:,3],M,(int(sz[0]),int(sz[1])),flags=cv2.INTER_AREA); ma=np.zeros((sz[1],sz[0]),np.uint8); cv2.fillConvexPoly(ma,np.round(d-lo).astype(np.int32),255); al=np.where(ma>0,al,0)/255.; r=acc[lo[1]:hi[1],lo[0]:hi[0]]; np.maximum(r,al[:r.shape[0],:r.shape[1]],out=r)
    acc=cv2.GaussianBlur(acc,(0,0),1.0)[:,:,None]*k; return s*(1-acc)+np.array(col,np.float32)*acc
def region_uv(mask_v,size=2048,blur=14):
    """Soft picture of a set of body vertices in the skin texture."""
    im=np.zeros((size,size),np.uint8); f=mask_v[BF].all(1); P=np.c_[BUVS[:,0]*size,(1-BUVS[:,1])*size]
    for t in BFU[f]: cv2.fillConvexPoly(im,np.round(P[t]).astype(np.int32),255)
    return cv2.GaussianBlur(im.astype(np.float32)/255,(0,0),blur)
def lip_line(S,F,U,keep,rim,col):
    """The skin picture has light inner lips. Paints the line where the lips meet dark, along the edge of the opening."""
    on=np.isin(F,rim); H,W=S.shape[:2]; M=np.zeros((H,W),np.uint8); P=lambda i:(int(BUVS[i,0]*W),int((1-BUVS[i,1])*H))
    for f in np.where(keep&(on.sum(1)>=2))[0]:
        e=U[f][on[f]]
        for i in range(len(e)): cv2.line(M,P(e[i]),P(e[(i+1)%len(e)]),255,8,cv2.LINE_AA)
    m=np.clip(cv2.GaussianBlur(M,(0,0),2.5).astype(np.float32)[:,:,None]/255*1.5,0,1); S[:,:,:3]=(S[:,:,:3]*(1-m)+np.array(col,np.float32)*m).astype(np.uint8); return S
def close_mouth(p,F,U,rim):
    """Without the inside of the mouth there is a slit between the lips. Joins the edge of the upper lip with that of the lower one."""
    p=p.copy(); P=p[rim]; o=np.argsort(P[:,0]); rim,P=rim[o],P[o]; mid=np.array([P[np.abs(P[:,0]-x)<.07][:,1].mean() for x in P[:,0]]); up=P[:,1]>=mid; a,b=rim[up],rim[~up]
    if len(a)<3 or len(b)<3: return p,F,U
    # every point of one edge moves to the middle line at its own place, then close neighbours become one point
    line=lambda x:np.stack([np.interp(x,p[q][:,0],p[q][:,i]) for q in(a,b) for i in(1,2)],1); L=line(P[:,0]); new=np.c_[P[:,0],(L[:,0]+L[:,2])/2,(L[:,1]+L[:,3])/2]; p[rim]=new; m=np.arange(len(p))
    for i in b: j=a[np.argmin(np.abs(p[a][:,0]-p[i,0]))]; m[i]=j
    F=m[F]; ok=(F[:,0]!=F[:,1])&(F[:,1]!=F[:,2])&(F[:,0]!=F[:,2]); return p,F[ok],U[ok]
class Person:
    def __init__(s,id,male,age,skinage,muscle=.5,weight=.5,height=.5,race=(.5,.5,0),mix=.5,tone=(1,1,1),face={},stubble=0,brow='eyebrow001',hair=None,bare=False,haircol=(26,21,19),seed=0):
        s.id=id; s.male=male; T=macro(1 if male else 0,age,muscle,weight,height,.62,race); 
        for k,v in face.items(): T[k]=T.get(k,0)+v
        p=relax_hands(shape(T)); s.p=p; s.parts=[]; s.kill=[]; s.skinargs=(('male' if male else 'female'),skinage,mix,tone,bare or hair is None); s.stubble=stubble; s.brow=brow; s.hair=hair; s.haircol=haircol; s.J=joints(p); s.seed=seed; s.haircut=None
        s.region=B.a['regions']; s.headv=(W23[:,ID['Head']]>.5)&(s.region!=255)
    def proxy(s,file,tex_,mask=NONE,alpha=0.,two=False,name=None,edit=None,keep=None,zones=None,size=1.):
        x=Proxy(file); V=x.fit(s.p); W=x.weights(W23); s.kill.append(x.kill); F,FU=x.F,x.FU
        if edit: V=edit(V)
        k=np.ones(len(F),bool) if keep is None else keep(V,F,x.uv,FU)
        z=np.zeros(len(F),int) if zones is None else zones(V,F,x.uv,FU)
        T=tex_ if isinstance(tex_,(list,tuple)) else [tex_]; M=mask if isinstance(mask,(list,tuple)) else [mask]*len(T)
        for i in range(len(T)):
            m=k&(z==i)
            if m.any() and T[i] is not None: s.parts.append(part((name or x.id)+(f'_{i}' if len(T)>1 else ''),V,F[m],x.uv,FU[m],T[i],W,M[i],alpha,two,size))
        return x
    def add(s,name,geo,tex_,mask=NONE,two=False,size=1.):
        V,F,U,FU,W=geo; s.parts.append(part(name,V*10,F,U,FU,tex_,W,mask,0.,two,size))
    def m(s): return s.p*.1
    def finish(s):
        S=skin(*s.skinargs,seed=s.seed); S=paint_brows(S,s.p,s.brow,s.haircol if s.haircol[0]<120 else tuple(int(v*.8) for v in s.haircol))
        if s.stubble:
            mo=joint(s.p,'oris05____head') if 'oris05____head' in B.joints else joint(s.p,'jaw____tail'); y=s.p[:,1]; x=np.abs(s.p[:,0]); jaw=s.headv&(y<mo[1]-.05+np.clip(x-.35,0,1)*1.1)&(s.p[:,2]>s.J[4][2]-.35)&(y>s.J[3][1]+.32); lip=s.headv&(np.abs(y-(mo[1]+.17))<.09)&(x<.32)&(s.p[:,2]>s.J[4][2]); m=np.maximum(region_uv(jaw),region_uv(lip,blur=7))[:,:,None]*s.stubble
            g=(cloth.noise(2048,2048,2,s.seed)[:,:,None]*.5+.6); S=S*(1-m*g)+np.array(s.haircol,np.float32)*1.15*m*g
        if s.hair:
            from scipy.spatial import cKDTree
            x=Proxy(f'proxies/hair_{s.hair}.pack'); hv=x.fit(s.p); hc=np.concatenate([hv,hv[x.F].mean(1)]); d=cKDTree(hc).query(s.p)[0]; top=s.p[s.headv][:,1].max(); face=(s.p[:,2]>s.J[4][2]+.55)&(s.p[:,1]<top-.62); ey=s.J[4][1]+.55; ez=s.J[4][2]-.10; wide=np.abs(s.p[(np.abs(s.p[:,1]-ey-.45)<.12)&s.headv][:,0]).max(); ear=(np.abs(s.p[:,0])>wide*.90)&(np.abs(s.p[:,1]-ey+.05)<.48)&(np.abs(s.p[:,2]-ez)<.52); burn=(s.p[:,2]>ez+.02)&(s.p[:,1]<ey-.05); m=np.where(s.headv&~face&~ear&~burn,np.clip((.20-d)/.07,0,1),0.); m=np.where(s.headv&~ear&(s.p[:,1]>ey+.30)&(s.p[:,2]<s.J[4][2]+.15),1.,m); f=BF[(s.region!=255)[BF].all(1)]; fu=BFU[(s.region!=255)[BF].all(1)]; hf=(m[f].max(1)>0); P=np.c_[BUVS[:,0]*2048,(1-BUVS[:,1])*2048]; M=cv2.GaussianBlur(rast.paint(2048,P[fu[hf]],f[hf],m),(0,0),5)[:,:,None]; col=np.array(HAIRC.get(s.id,(66,52,45)),np.float32)*(.75+.5*cloth.noise(2048,2048,3,3)[:,:,None]); S=S*(1-M)+col*M
            N=rast.normals(s.p,f); s.p=s.p-N*(.055*m)[:,None]
        S=cloth.rgba(np.clip(S,0,255).astype(np.uint8)); F,U=body_faces(s.kill); c=BUVS[U].mean(1); k=~(((c[:,0]>.735)&(c[:,1]<.145))|((c[:,0]<.165)&(c[:,1]>.52)&(c[:,1]<.66))); rim=np.intersect1d(F[k],F[~k]); rim=rim[(s.p[rim,2]>s.J[4][2]+.3)&(s.p[rim,1]<s.J[4][1]+.42)&(np.abs(s.p[rim,0])<.45)]; S=lip_line(S,F,U,k,rim,LIPLINE.get(s.id,(92,44,40))); s.lips=(s.p[rim].min(0)+s.p[rim].max(0))/2; F,U=F[k],U[k]; s.p,F,U=close_mouth(s.p,F,U,rim)      # inside of the mouth
        ev=Proxy('proxies/eyes_low-poly.pack').fit(s.p); gone=np.zeros(len(F),bool)
        for sg in(-1,1):       # faces inside the eyeballs
            b=ev[ev[:,0]*sg>0]; ce=(b.min(0)+b.max(0))/2; gone|=np.linalg.norm(s.p[F].mean(1)-ce,axis=1)<np.ptp(b[:,1])*.5*1.01
        F,U=F[~gone],U[~gone]
        G=lambda n:W23[:,[ID[q+t] for t in 'LR' for q in n]].sum(1)
        arm=(G(('UpperArm','ForeArm','Hand','Fingers'))>.5)[F].mean(1)>.5; leg=(G(('Thigh','Shin','Foot','Toes'))>.5)[F].mean(1)>.5; head=~arm&~leg
        for n,k,z in(('head',head,1.7),('arms',arm,.85),('skin',leg,.5)):
            if k.any(): s.parts.insert(0,part(n,s.p,F[k],BUVS,U[k],S,W23,size=z))
        e=Proxy('proxies/eyes_low-poly.pack'); V=e.fit(s.p); c=V[e.F].mean(1); k=np.zeros(len(e.F),bool)
        for sg in(-1,1): q=(V[:,0]*sg>0); zc=V[q,2]; k|=(c[:,0]*sg>0)&(c[:,2]>zc.min()+.45*(zc.max()-zc.min()))
        s.parts.append(part('eyes',V,e.F[k],e.uv,e.FU[k],tex('eyes_darkbrown.png',512),np.tile(cloth.one(1,'Head'),(len(V),1)),size=1.5))
        if s.hair:
            x=Proxy(f'proxies/hair_{s.hair}.pack'); t=tex(x.mat.get('dye') or x.mat['diffuse'],1024).copy(); l=t[:,:,:3].astype(np.float32).mean(2); a=t[:,:,3]>90; lo,hi=np.percentile(l[a],(4,97)); l=np.clip((l-lo)/(hi-lo+1e-6),0,1); t[:,:,:3]=np.clip(90+165*l[:,:,None],0,255)   # light grey strands, coloured by the hair tint
            V=hv if getattr(s,'over',None) is None else lay_on(hv,s.over*10,s.J); hk=np.ones(len(x.F),bool) if s.haircut is None else s.haircut(V,x.F,s.J); s.parts.append(part('hair',V,x.F[hk],x.uv,x.FU[hk],t,x.weights(W23) if s.male else hairweights(V,x.weights(W23),s.J),HAIR,.42,True,.8))
        low=min(q['V'][np.unique(q['F'])][:,1].min() for q in s.parts); at=lambda n:(joint(s.p,n)-[0,low,0])*.1; s.mouth=(s.lips-[0,low,0])*.1; s.eyes=[at('eye.L____tail'),at('eye.R____tail')]
        for q in s.parts: 
            if not q.get('done'): q['V']=(q['V']-[0,low,0])*.1; q['done']=1
        done=set(); s.J=(s.J-[0,low,0])*.1; s.height=max(q['V'][np.unique(q['F'])][:,1].max() for q in s.parts); return s
def hairweights(V,W,J):
    """Long hair hangs from the head but rests on the back."""
    w=np.zeros_like(W); y=V[:,1]; t=np.clip((J[3][1]+.35-y)/1.6,0,.75); w[:,ID['Head']]=1-t; w[:,ID['Chest']]=t; return w
def lay_on(V,O,J):
    """Moves the tail of long hair backwards until it lies on the clothes O (all in decimetres)."""
    V=V.copy(); y=V[:,1]; top=J[3][1]+.55; tail=(y<top)&(V[:,2]<J[3][2]+.3)
    if not tail.any(): return V
    ys=np.linspace(y[tail].min(),top,26); h=ys[1]-ys[0]; dz=np.zeros(len(ys)); cx=V[tail&(y<top-.8)][:,0] if (tail&(y<top-.8)).any() else V[tail][:,0]; w=max(.35,np.abs(cx-np.median(cx)).max()); mx=np.median(cx)
    for i,yy in enumerate(ys):
        t=tail&(np.abs(y-yy)<h); o=(np.abs(O[:,1]-yy)<h)&(np.abs(O[:,0]-mx)<w+.1)
        if t.any() and o.any(): dz[i]=min(0,O[o][:,2].min()-.05-np.percentile(V[t][:,2],88))
    k=np.array([1,2,3,2,1.])/9; dz=np.convolve(np.pad(np.minimum.reduce([dz,np.roll(dz,1),np.roll(dz,-1)]),2,'edge'),k,'valid'); V[tail,2]+=np.interp(y[tail],ys,dz)*np.clip((top-y[tail])/.5,0,1); return V
ST=lambda f,z=1536:tex(f,z)
def by_colour(t,rules):
    """zone per face from the original texture colour: rules = [(zone, test(r,g,b,u,v))], v counted from the top"""
    def z(V,F,UV,FU):
        c,u=sample(t,UV,FU); r=np.zeros(len(F),int)
        for n,f in rules: r[f(c[:,0],c[:,1],c[:,2],u[:,0]%1,1-u[:,1]%1)]=n
        return r
    return z
def by_island(groups):
    """zone per face from the number of its uv island: groups = {zone: [islands]}, everything else is zone 0"""
    import scipy.sparse as sp, scipy.sparse.csgraph as cg
    def z(V,F,UV,FU):
        e=np.r_[FU[:,[0,1]],FU[:,[1,2]]]; k,l=cg.connected_components(sp.coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(len(UV),len(UV)))); u=l[FU[:,0]]; order={v:i for i,v in enumerate(np.unique(u))}; r=np.zeros(len(FU),int); n=np.array([order[v] for v in u])
        for q,ids in groups.items(): r[np.isin(n,ids)]=q
        return r
    return z
def by_island_colour(t,test):
    """whole pattern pieces by their median colour: zone 1 where test(r,g,b)"""
    import scipy.sparse as sp, scipy.sparse.csgraph as cg
    def z(V,F,UV,FU):
        c,u=sample(t,UV,FU); e=np.r_[FU[:,[0,1]],FU[:,[1,2]]]; k,l=cg.connected_components(sp.coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(len(UV),len(UV)))); l=l[FU[:,0]]; r=np.zeros(len(F),int)
        for q in np.unique(l): m=l==q; a=np.median(c[m],0); r[m]=1 if test(*a[:3]) else 0
        return r
    return z
JACKET=by_island({1:[19,20],2:[15,16,17,18]})
def fill_black(t,limit=30):
    """Unused black areas of a texture take the colour of the cloth next to them."""
    m=(t[:,:,:3].astype(int).sum(2)>limit).astype(np.float32); m=cv2.erode(m,np.ones((3,3))); im=t[:,:,:3].astype(np.float32); out=im*m[:,:,None]; W=m.copy()
    for s in(3,9,27,81): b=cv2.GaussianBlur(im*m[:,:,None],(0,0),s); w=cv2.GaussianBlur(m,(0,0),s); f=(W<.5)&(w>.02); out[f]=b[f]/w[f][:,None]; W[f]=1
    return cloth.rgba(np.clip(out,0,255).astype(np.uint8))
def dye(t,col,k=1.): return cloth.rgba(np.clip(t[:,:,:3].astype(np.float32)/205*np.array(col,np.float32)*k,0,255).astype(np.uint8))
SHOE={'leather':'shoes01','sneaker':'shoes03','shoe4':'shoes04','shoe5':'shoes05','shoe6':'shoes06','sock':'shoes02'}
def shoes(s,id,col=None,keep=None):
    t=tex(f'outfit_{id}.jpg',512); 
    if col: g=cloth.grey_fabric(t,blur=40,level=190); t=dye(g,col,1.05)
    s.proxy(f'proxies/shoes_{id}.pack',t,name='shoes',size=.75)
# ------------------------------------------------------------------ building blocks
def plain_shoe(id,col,sock=(30,30,33),soft=.55):
    t=tex(f'outfit_{id}.jpg',512); g=cloth.grey_fabric(t,blur=30,level=195); g[:,:,:3]=(g[:,:,:3]*(1-soft)+cv2.GaussianBlur(g[:,:,:3],(0,0),9)*soft).astype(np.uint8); o=dye(g,col,1.05); h,w=o.shape[:2]; o[:int(h*.27),int(w*.82):,:3]=(g[:int(h*.27),int(w*.82):,:3]/205.*np.array(sock)).clip(0,255).astype(np.uint8); return o
def wear_shoes(s,id,col,sock=None,soft=.55):
    """sock = colour of the socks when they can be seen, None = hidden in the trousers"""
    def keep(V,F,UV,FU): return V[F].mean(1)[:,1]<s.J[ID['FootL']][1]+.12 if sock is None else np.ones(len(F),bool)
    s.proxy(f'proxies/shoes_{id}.pack',plain_shoe(id,col,sock or (30,30,33),soft),name='shoes',size=.75,keep=keep)
def tshirt(s,id,sleeves,top,bottom,topcol=None,botcol=None,trim=(240,240,238),jeans=.75):
    """T-shirt or long shirt with trousers; prints removed, trims in one colour. A colour bakes the part, None leaves it to the tint."""
    t=ST(f'outfit_{id}.jpg'); r,g,b=[t[:,:,k].astype(int) for k in range(3)]; orange=((r>170)&(g>70)&(b<110)&(r-b>80)); grey=((abs(r-g)<34)&(abs(g-b)<40)&(r>105)&(r<215)); H,W=t.shape[:2]
    ring=np.zeros((H,W),bool); 
    bx={'male_casualsuit04':(.17,.09,.33,.30),'male_casualsuit02':(.47,.09,.65,.27),'female_casualsuit01':(.17,.17,.43,.33),'female_sportsuit01':(0,0,0,0)}.get(id,(0,0,0,0)); 
    x0,y0,x1,y1=bx; 
    if id=='male_casualsuit04': x0,y0,x1,y1=.47,.08,.66,.29
    if id=='female_casualsuit01': x0,y0,x1,y1=.68,.17,.90,.42
    ring[int(y0*H):int(y1*H),int(x0*W):int(x1*W)]=True; m=((orange|grey)&ring).astype(np.uint8)*255
    m=cv2.morphologyEx(m,cv2.MORPH_CLOSE,np.ones((9,9),np.uint8)); c=t.copy(); c[orange&~ring]=np.median(t[(b>130)&(r<80)],0).astype(np.uint8) if ((b>130)&(r<80)).any() else (45,85,150,255)
    f=cloth.grey_fabric(c,m,1.25); tr=cv2.GaussianBlur((orange&~ring).astype(np.float32),(0,0),1.2)[:,:,None]
    up=(dye(f,topcol) if topcol else f)[:,:,:3].astype(np.float32); up=up*(1-tr)+np.array(trim,np.float32)*tr if trim else up
    dn=cloth.grey_fabric(t,None,jeans,195,70); dn=dye(dn,botcol) if botcol else dn
    z=by_colour(t,[(1,lambda r,g,b,u,v:v>.40)]) if 'female_casual' not in id else by_colour(t,[(1,lambda r,g,b,u,v:(v>.43)&(u<.76))])
    s.proxy(f'proxies/outfit_{id}.pack',[cloth.rgba(np.clip(up,0,255).astype(np.uint8)),dn],[NONE if topcol else TOP,NONE if botcol else BOTTOM],name='outfit',zones=z)
def tracksuit(s,col,stripe):
    """Long shirt and trousers as a track suit: stripes on sleeves and legs, zip, no brand."""
    t=ST('outfit_male_casualsuit02.jpg'); H,W=t.shape[:2]; r,g,b=[t[:,:,k].astype(int) for k in range(3)]; orange=((r>170)&(g>70)&(b<110)&(r-b>80)); sleeve=orange.copy(); sleeve[:,:int(.70*W)]=False
    m=np.zeros((H,W),np.uint8); m[int(.09*H):int(.27*H),int(.47*W):int(.65*W)]=255; c=t.copy(); c[orange]=np.median(t[(b>130)&(r<80)],0).astype(np.uint8); f=dye(cloth.grey_fabric(c,m,1.1,205,50),col)[:,:,:3].astype(np.float32); k=cv2.GaussianBlur(cv2.dilate(sleeve.astype(np.uint8),np.ones((5,9))).astype(np.float32),(0,0),1.)[:,:,None]; f=f*(1-k)+np.array(stripe,np.float32)*k
    x0=int(.562*W); f[int(.10*H):int(.385*H),x0-3:x0+3]=np.array(stripe,np.float32)*.8; d=dye(cloth.grey_fabric(t,None,.18,195,90),col)[:,:,:3].astype(np.float32)
    x=Proxy('proxies/outfit_male_casualsuit02.pack'); V=x.fit(s.p); lat=np.full(len(V),999.); y=V[:,1]
    for k,sg in(('L',1),('R',-1)):
        a,b=s.J[ID['Thigh'+k]],s.J[ID['Foot'+k]]; w=np.clip((a[1]-y)/(a[1]-b[1]),0,1)[:,None]; c=a+(b-a)*w; o=V-c; ang=np.degrees(np.arctan2(o[:,2]+.12,o[:,0]*sg)); lat=np.where((V[:,0]*sg>0)&(np.abs(ang)<100)&(y<a[1]+.6),ang,lat)
    band=np.zeros((H,W),np.float32); P=np.c_[x.uv[:,0]*W,(1-x.uv[:,1])*H]
    for f3,u3 in zip(x.F,x.FU):
        if np.abs(lat[f3]).max()<100 and np.abs(lat[f3]).min()<60 and (1-x.uv[u3,1]).mean()>.4:
            q=P[u3].astype(np.float32); lo=np.floor(q.min(0)).astype(int); hi=np.ceil(q.max(0)).astype(int)+1; X,Y=np.meshgrid(np.arange(lo[0],hi[0])+.5,np.arange(lo[1],hi[1])+.5); T=np.array([q[1]-q[0],q[2]-q[0]]).T; dt=np.linalg.det(T)
            if abs(dt)<1e-6: continue
            g=np.linalg.inv(T)@np.stack([X.ravel()-q[0,0],Y.ravel()-q[0,1]]); in_=(g[0]>=-.02)&(g[1]>=-.02)&(g[0]+g[1]<=1.02); val=lat[f3[0]]*(1-g[0]-g[1])+lat[f3[1]]*g[0]+lat[f3[2]]*g[1]; r=band[lo[1]:hi[1],lo[0]:hi[0]]
            if r.size!=X.size: continue
            r[...]=np.where(in_.reshape(X.shape),np.maximum(r,1-np.abs(val.reshape(X.shape))/20.),r)
    band=cv2.GaussianBlur(((band>.45)*1.).astype(np.float32),(0,0),1.)[:,:,None]; d=d*(1-band)+np.array(stripe,np.float32)*band
    s.proxy('proxies/outfit_male_casualsuit02.pack',[cloth.rgba(f.clip(0,255).astype(np.uint8)),cloth.rgba(d.clip(0,255).astype(np.uint8))],[TOP,TOP],name='outfit',zones=by_colour(t,[(1,lambda r,g,b,u,v:v>.40)]))
def shirt_trousers(s,topcol=None,botcol=None,belt=(26,24,23),two=False,keep=None):
    t=ST('outfit_male_casualsuit01.jpg'); f=cloth.grey_fabric(t,None,1.5,212,50); d=cloth.grey_fabric(t,None,.55,190,40)
    z=by_island({1:[2,3]}); s.proxy('proxies/outfit_male_casualsuit01.pack',[dye(f,topcol) if topcol else f,dye(d,botcol) if botcol else d,dye(d,belt)],[NONE if topcol else TOP,NONE if botcol else BOTTOM,NONE],name='outfit',zones=z,keep=keep)
def ears(s): return np.array([0,joint(s.p,'head____head')[1]+.62,s.J[ID['Head']][2]-.02])
def drape_uv(V,F,J,W,scale):
    """Own uvs for dresses: front and back like two pieces of cloth, sleeves along the arm. Units: metres / scale."""
    c=V[F].mean(1); n=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); arm=[W[:,ID['UpperArm'+k]]+W[:,ID['ForeArm'+k]] for k in 'LR']; U=[];FU=np.zeros_like(F); key={}
    for i,f in enumerate(F):
        a=0 if arm[0][f].mean()>.5 else 1 if arm[1][f].mean()>.5 else -1; back=n[i,2]<0
        for k in range(3):
            q=(int(f[k]),a,back); 
            if q not in key:
                v=V[f[k]]
                if a>=0:
                    s='LR'[a]; o=J[ID['UpperArm'+s]]; d=J[ID['ForeArm'+s]]-o; d/=np.linalg.norm(d); r=v-o; u=(r@np.array([0,0,1.]))*1.25; w=-(r@d); off=(.9 if a==0 else 1.5)+(.35 if back else 0)
                else: 
                    r=np.hypot(v[0],v[2]); ang=np.arctan2(v[0],v[2] if not back else -v[2]); u=ang*max(r,.10)*1.0; w=v[1]; off=0 if not back else 2.5
                key[q]=len(U); U.append((u/scale+off,w/scale))
            FU[i,k]=key[q]
    return np.array(U),FU
def loose_dress(s,fabric,scale=.55,hem=None,widen=1.0,size=1.1):
    """Knee to calf long straight dress with short sleeves."""
    x=Proxy('proxies/outfit_aethelraed_flapper_dress.pack'); V=x.fit(s.p)*.1; W=x.weights(W23); s.kill.append(x.kill); k=(x.uv[x.FU][:,:,0]>.245).all(1); F=x.F[k]
    # keep the big connected pieces, the bows at the hips go
    import scipy.sparse as sp, scipy.sparse.csgraph as cg
    e=np.r_[F[:,[0,1]],F[:,[1,2]]]; nc,l=cg.connected_components(sp.coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(len(V),len(V)))); cnt=np.bincount(l[F[:,0]],minlength=nc); F=F[cnt[l[F[:,0]]]>400]
    J=s.J*.1; 
    if hem is not None:
        top=J[ID['Hips'],1]; low=V[np.unique(F),1].min(); y=V[:,1]; t=np.clip((top-y)/(top-low),0,1); V=V.copy(); V[:,1]=np.where(y<top,top-(top-(J[ID['FootL'],1]-.08+hem))*t,y)
    if widen!=1: t=np.clip((J[ID['Chest'],1]-V[:,1])/.5,0,1); V[:,0]*=1+(widen-1)*t; V[:,2]*=1+(widen-1)*t
    U,FU=drape_uv(V,F,J,W,scale); W=skirt_weights(V,W,J); s.parts.append(part('dress',V*10,F,U,FU,fabric,W,NONE,0.,True,size)); return V
def skirt_weights(V,W,J):
    """Below the hips a skirt follows both legs softly instead of the nearest one."""
    W=W.copy(); y=V[:,1]; hip=J[ID['Hips'],1]; knee=J[ID['ShinL'],1]; t=np.clip((hip+.02-y)/(hip-knee),0,1.6)[:,None]; x=np.clip(V[:,0]/.11,-1,1); legs=W[:,[ID[b+k] for k in 'LR' for b in('Thigh','Shin','Foot')]].sum(1); m=(legs+W[:,ID['Hips']]>.5)&(y<hip+.02)
    w=np.zeros_like(W); th=np.clip(t[:,0]*1.1,0,.86); sh=np.clip((t[:,0]-1)*.9,0,.5); L=.5+.5*np.sign(x)*np.abs(x)**.8; w[:,ID['Hips']]=1-th; 
    for k,g in(('L',L),('R',1-L)): w[:,ID['Thigh'+k]]=th*(1-sh)*g; w[:,ID['Shin'+k]]=th*sh*g
    W[m]=w[m]; return W
def leggings(s,tex_,low=.0,grow=.012,mask=NONE,scale=.45,top=None,size=.6):
    if top is not None: top=s.J[ID['FootL']][1]*.1-.08+top      # metres above the ground
    """Thin trousers under a dress (lozim): the legs of the body, a little thicker."""
    V=s.p*.1; J=s.J*.1; legs=W23[:,[ID[b+k] for k in 'LR' for b in('Thigh','Shin')]].sum(1); y=V[:,1]; foot=J[ID['FootL'],1]; m=(legs>.4)&(s.region!=255)&(y>foot+.035+low)&(y<(top if top is not None else 1e9)); f=BF[m[BF].all(1)]; idx=np.unique(f); mp=-np.ones(len(V),int); mp[idx]=np.arange(len(idx)); f=mp[f]; N=rast.normals(V,BF[(s.region!=255)[BF].all(1)])[idx]; P=V[idx]+N*(grow+.01*np.clip((J[ID['ShinL'],1]-V[idx,1])/.35,0,1))[:,None]; P=cloth.smooth(P,f,3,.4)
    inner=np.ones(len(V),bool); ring=BF[~m[BF].all(1)]; inner[np.unique(ring)]=False; s.kill.append(np.where(m&inner)[0])        # the skin below can go
    U,FU=drape_uv(P,f,J,W23[idx],scale); s.parts.append(part('lozim',P*10,f,U,FU,tex_,W23[idx],mask,0.,True,size))
def chopon(s,fabric,belt,hem=.36,scale=.62):
    x=Proxy('proxies/outfit_mindfront_kimono.pack'); V=x.fit(s.p)*.1; W=x.weights(W23); s.kill.append(x.kill); J=s.J*.1; c=x.uv[x.FU].mean(1); isbelt=((1-c[:,1])<.052)|((c[:,0]>.57)&(c[:,0]<.625)&((1-c[:,1])<.99)); 
    import scipy.sparse as sp, scipy.sparse.csgraph as cg
    e=np.r_[x.F[:,[0,1]],x.F[:,[1,2]]]; nc,l=cg.connected_components(sp.coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(len(V),len(V))))
    top=J[ID['Hips'],1]; low=V[:,1].min(); y=V[:,1].copy(); t=np.clip((top-y)/(top-low),0,1); V=V.copy(); foot=J[ID['FootL'],1]-.08; V[:,1]=np.where(y<top,top-(top-(foot+hem))*t,y); flare=1-.16*t; V[:,0]*=flare; V[:,2]*=flare
    for k in 'LR':     # narrower sleeves
        o=J[ID['ForeArm'+k]]; d=J[ID['Hand'+k]]-J[ID['UpperArm'+k]]; d/=np.linalg.norm(d); w=np.clip(W[:,ID['ForeArm'+k]]+W[:,ID['Hand'+k]],0,1)[:,None]; r=V-o; ax=(r@d)[:,None]*d; V=V-(r-ax)*w*.34
    U,FU=drape_uv(V,x.F,J,W,scale); W=skirt_weights(V,W,J)
    s.parts.append(part('chopon',V*10,x.F[~isbelt],U,FU[~isbelt],fabric,W,NONE,0.,True,1.1)); s.parts.append(part('belt',V*10,x.F[isbelt],U*3,FU[isbelt],belt,W,NONE,0.,True,.6))
def backpack(s,w,h,d):
    from scipy.spatial import cKDTree
    V=s.p*.1; J=s.J*.1; ch=(V[:,1]<J[3][1]-.02)&(V[:,1]>J[2][1])&(np.abs(V[:,0])<.05)&(s.region!=255); back=V[ch][:,2].min(); y=J[2][1]+.09; fab=cloth.rgba(np.dstack([cloth.noise(128,128,2,5)*36+168]*3).astype(np.uint8)); s.add('bag',cloth.school_bag(V,back-.010,y,w,h,d),fab,TOP,size=.7)
    o=[q for q in s.parts if q['name'].startswith('outfit')]; O=np.concatenate([q['V'][np.unique(q['F'])] for q in o])*.1; OW=np.concatenate([q['W'][np.unique(q['F'])] for q in o]); C=np.array([0,J[2][1]+.06,(back+V[ch][:,2].max())/2+.03]); T=cKDTree(O)
    for sg in(-1,1):
        a=np.linspace(0,1,13); X=sg*(w*.30+.045*a**2); th=np.radians(200-250*a)     # from the top of the bag over the shoulder to the ribs
        P=[]
        for k in range(13):
            q=C+np.array([0,np.sin(np.radians(110-150*a[k]+0)),0])*0; ang=np.radians(128-168*a[k]); dirv=np.array([0,np.sin(ang),np.cos(ang)]); base=np.array([X[k],C[1]-.03,C[2]]); r=(O-base); al=r@dirv; off=np.linalg.norm(r-al[:,None]*dirv,axis=1); m=(off<.030)&(al>0); P.append(base+dirv*(al[m].max() if m.any() else .1))
        P=np.array(P); P=np.r_[P[:1],(P[:-2]+2*P[1:-1]+P[2:])/4,P[-1:]]; N=P-C; N[:,0]=0; N/=np.linalg.norm(N,axis=1,keepdims=True); W=OW[T.query(P)[1]]; s.add('strap',cloth.strap((P,N,W),None),fab,TOP,two=True,size=.4)
def braided(s,length,bows=False,front=False,n=1):
    """Hair combed back with two plaits (n = plaits per side)."""
    s.hair='ponytail01'; J=s.J; s.haircut=lambda V,F,J:~((V[F].mean(1)[:,2]<J[4][2]-1.02)|(V[F].mean(1)[:,1]<J[4][1]-.12)); T=cloth.braid_texture(); G=[]; V=s.p*.1; h=J[4]*.1
    for sg in(-1,1):
        for k in range(n):
            x0=.050+.020*k; a=np.array([sg*x0,h[1]+.028-.006*k,h[2]-.058+.022*k]); back=J[ID['Chest']][2]*.1-.115; y=h[1]
            path=[a,a+[sg*.012,-.045,-.016]]
            if front: path+=[np.array([sg*.092,y-.125,h[2]+.030]),np.array([sg*.088,y-.19,h[2]+.075]),np.array([sg*.080,y-.19-length,h[2]+.095])]
            else: path+=[np.array([sg*(.060+.03*k),y-.13,back+.002]),np.array([sg*(.052+.036*k),y-.20,back-.012]),np.array([sg*(.046+.040*k),y-.20-length,back-.006])]
            G.append(cloth.braid(path,.0165 if n==1 else .0125,.0095 if n==1 else .0075,None))
            if bows: s.add('bows',cloth.bow(a+[sg*.004,.012,-.012],.050,(sg*.35,.1,-1)),cloth.rgba(np.full((32,32,3),240,np.uint8)),two=True,size=.6)
    s.add('braids',cloth.join(G),T,HAIR,size=.8)
def tuck(s,upper='outfit_0',lower='outfit_1',margin=.30):
    """The skirt or trousers end a little above the hem of the blouse, so that nothing pokes through."""
    a=[q for q in s.parts if q['name']==upper][0]; b=[q for q in s.parts if q['name']==lower][0]; V=a['V'][np.unique(a['F'])]; hips=s.J[ID['Hips']]; ang=lambda P:np.arctan2(P[:,0],P[:,2]-hips[2]); av=ang(V); c=b['V'][b['F']].mean(1); ac=ang(c); hem=np.empty(24)
    for i in range(24): m=np.abs((av-(-np.pi+(i+.5)*np.pi/12)+np.pi)%(2*np.pi)-np.pi)<.22; hem[i]=V[m][:,1].min() if m.any() else V[:,1].min()
    k=c[:,1]<np.interp(ac,-np.pi+(np.arange(24)+.5)*np.pi/12,hem,period=2*np.pi)+margin; b['F'],b['FU']=b['F'][k],b['FU'][k]
def lie_over(s,names,below,gap=.007,new=None):
    """Lifts the neckline of a robe until it lies on top of the shirt below it. names share one list of points."""
    q=[x for x in s.parts if x['name']==below][0]; P=[x for x in s.parts if x['name'] in names]; T=(q['V']*.1)[q['F']]; V=P[0]['V']*.1; F=np.concatenate([x['F'] for x in P]); J=s.J*.1; n=J[ID['Neck']]; far=.12; up=np.zeros(len(V))
    D=np.c_[V[:,0]*.8,np.full(len(V),.012),V[:,2]-n[2]+.035]; D/=np.linalg.norm(D,axis=1)[:,None]; e1=T[:,1]-T[:,0]; e2=T[:,2]-T[:,0]; use=[i for i in np.unique(F) if n[1]-.38<V[i,1]<n[1]+.12 and abs(V[i,0])<.17 and V[i,2]>n[2]-.10]
    for i in use:
        d=D[i]; o=V[i]-d*far; h=np.cross(d,e2); a=(e1*h).sum(1); a=np.where(np.abs(a)<1e-12,1e-12,a); r=o-T[:,0]; u=(r*h).sum(1)/a; w=np.cross(r,e1); v=(w@d)/a; l=(e2*w).sum(1)/a; ok=(u>=-.02)&(v>=-.02)&(u+v<=1.02)&(l>far*.45)&(l<far+.04)
        if ok.any(): up[i]=max(0,l[ok].max()+gap-far)
    e=np.r_[F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]; e=np.r_[e,e[:,::-1]]; c=np.maximum(np.bincount(e[:,0],minlength=len(V)),1)
    # seams have double points: they move together
    _,same=np.unique(np.round(V*1e4).astype(int),axis=0,return_inverse=True); same=same.ravel()
    for _ in range(5): up=np.maximum(up,np.bincount(e[:,0],up[e[:,1]],len(V))/c*.92); m=np.zeros(same.max()+1); np.maximum.at(m,same,up); up=m[same]
    for x in P: x['V']=x['V']+D*up[:,None]*10
    # what the robe covers is taken away, two rows of points stay under its edge
    R=(P[0]['V']*.1)[F]; R=R[np.abs(R.mean(1)[:,1]-n[1]+.13)<.30]; e1=R[:,1]-R[:,0]; e2=R[:,2]-R[:,0]; Q=q['V']*.1; hid=np.zeros(len(Q),bool); D=np.c_[Q[:,0]*.8,np.full(len(Q),.012),Q[:,2]-n[2]+.035]; D/=np.linalg.norm(D,axis=1)[:,None]
    for i in np.unique(q['F']):
        d=D[i]; o=Q[i]; h=np.cross(d,e2); a=(e1*h).sum(1); a=np.where(np.abs(a)<1e-12,1e-12,a); r=o-R[:,0]; u=(r*h).sum(1)/a; w=np.cross(r,e1); v=(w@d)/a; l=(e2*w).sum(1)/a; hid[i]=((u>=0)&(v>=0)&(u+v<=1)&(l>0)&(l<.06)).any()
    open_=~hid
    for _ in range(2): k=open_[q['F']].any(1); open_[q['F'][k].ravel()]=True
    k=open_[q['F']].all(1); q['F'],q['FU']=q['F'][k],q['FU'][k]; q['name']=new or below; return up.max()
def scale_race(a): return (1-a,a,0)
LIPLINE={'aziza':(128,58,56)}
def nimcha(s,source,fabric,trim,ribbon=None,scale=.5,hem=.045,lift=.013,name='vest'):
    """Sleeveless open waistcoat cut out of the shirt below it: armholes, neckline, open front, ribbon along the edges."""
    q=[x for x in s.parts if x['name']==source][0]; V=q['V']*.1; W=q['W']; F=q['F']; u=np.unique(F); mp=-np.ones(len(V),int); mp[u]=np.arange(len(u)); V=V[u]; W=W[u]; F=mp[F]
    # one closed surface: the pattern pieces of the shirt share their seams
    k,first,inv=np.unique(np.round(V*2e3).astype(int),axis=0,return_index=True,return_inverse=True); inv=inv.ravel(); V=V[first]; W=W[first]; F=inv[F]; F=F[(F[:,0]!=F[:,1])&(F[:,1]!=F[:,2])&(F[:,0]!=F[:,2])]; _,i=np.unique(np.sort(F,1),axis=0,return_index=True); F=F[np.sort(i)]
    # the shoulder and side seams of the pattern pieces do not meet exactly: sew their edges together
    from scipy.spatial import cKDTree
    import scipy.sparse as sp, scipy.sparse.csgraph as cg
    e=np.sort(np.r_[F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]],1); ue,ce=np.unique(e,axis=0,return_counts=True); b=np.unique(ue[ce==1]); pr=np.array(sorted(cKDTree(V[b]).query_pairs(.009)))
    if len(pr): k,l=cg.connected_components(sp.coo_matrix((np.ones(len(pr)),(b[pr[:,0]],b[pr[:,1]])),(len(V),len(V)))); c=np.bincount(l); V=np.stack([np.bincount(l,V[:,i])/c for i in range(3)],1); W=np.stack([np.bincount(l,W[:,i])/c for i in range(W.shape[1])],1); F=l[F]; F=F[(F[:,0]!=F[:,1])&(F[:,1]!=F[:,2])&(F[:,0]!=F[:,2])]
    J=s.J*.1; arm=W[:,[ID[b+k] for k in 'LR' for b in('UpperArm','ForeArm','Hand','Fingers')]].sum(1); sh=J[ID['UpperArmL']]; top=np.clip((V[:,1]-sh[1]-.012)/.02,0,1); V,W,F=cloth.clip_mesh(V,W,F,(.40-arm)*(1-top)+(sh[0]+.004-np.abs(V[:,0]))*9*top); neck=J[ID['Neck']]; low=V[:,1].min()+hem; V,W,F=cloth.clip_mesh(V,W,F,V[:,1]-low)
    r=np.hypot(V[:,0]/1.05,V[:,2]-neck[2]+.005); bk=np.clip((neck[2]-.01-V[:,2])/.03,0,1); edge=.078+.30*np.clip(neck[1]-.01-V[:,1],0,.09)*(1-bk); V,W,F=cloth.clip_mesh(V,W,F,np.where(V[:,1]>neck[1]-.10+.055*bk,r-edge,.02))
    top=neck[1]; t=np.clip((V[:,1]-low)/(top-low),0,1); gap=.020+.036*t**2; front=V[:,2]>neck[2]-.01; V,W,F=cloth.clip_mesh(V,W,F,np.where(front,np.abs(V[:,0])-gap,.02))
    import scipy.sparse as sp, scipy.sparse.csgraph as cg
    e=np.r_[F[:,[0,1]],F[:,[1,2]]]; nc,l=cg.connected_components(sp.coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(len(V),len(V)))); cnt=np.bincount(l[F[:,0]],minlength=nc); F=F[cnt[l[F[:,0]]]>150]
    V=cloth.smooth(V,F,6,.45); N=rast.normals(V,F); V=V+N*(lift+.005*np.clip(1-(V[:,1]-low)/.25,0,1)+.007*np.clip(1-np.abs(V[:,1]-(neck[1]-.20))/.09,0,1)*(V[:,2]>neck[2])+.006*np.clip((V[:,1]-neck[1]+.09)/.06,0,1))[:,None]; V=cloth.smooth(V,F,2,.4)
    U,FU,T=cloth.two_piece(V,F,fabric,scale,trim,ribbon=ribbon); s.add(name,(V,F,U,FU,W),T,NONE,two=True,size=1.35)
    d,j=cKDTree(V).query(q['V']*.1); under=(d<.035)&(cloth.edge_distance(V,F)[j]>.016); q['F'],q['FU']=q['F'][~under[q['F']].all(1)],q['FU'][~under[q['F']].all(1)]      # nobody sees the shirt below it
    return V,F
def plait(s,length,r0=.021,r1=.012,over=None,tie=(150,24,60)):
    """Hair combed back into one thick plait that lies on the back. over = (V,F) of clothes it must not sink into."""
    s.hair='ponytail01'; s.haircut=lambda V,F,J:~((V[F].mean(1)[:,2]<J[4][2]-1.02)|(V[F].mean(1)[:,1]<J[4][1]-.12)); J=s.J*.1; h=J[4]; V=s.p*.1; pts=V[s.region!=255]; pts=np.concatenate([pts]+([over[0]] if over else []))
    def back(y,w=.045): m=(np.abs(pts[:,0])<w)&(np.abs(pts[:,1]-y)<.018); return pts[m][:,2].min()
    y0=h[1]+.045; path=[np.array([0,y0,back(y0,.03)+.010]),np.array([0,y0-.030,back(y0)-.020]),np.array([0,y0-.085,min(back(y0-.085)-.018,back(y0)-.022)])]; y=y0-.15
    while y>y0-length: path.append(np.array([0,y,min(back(y),back(y+.03))-r0*.92])); y-=.055
    P=np.array(path); P[2:-1]=(P[1:-2]+2*P[2:-1]+P[3:])/4; s.add('braids',cloth.braid(P,r0,r1,None,per=.062,sides=8),cloth.braid_texture(),HAIR,size=.9)
    k=P[0]+(P[1]-P[0])*.35; n=8; a=np.linspace(0,2*np.pi,n+1); d=P[1]-P[0]; d/=np.linalg.norm(d); x=np.array([1.,0,0]); z=np.cross(d,x); ring=[k+d*t+(x*np.cos(q)*1.18+z*np.sin(q))*(r0*1.12) for t in(-.007,.007) for q in a]; f=[]
    for i in range(n): f+=[(i,i+1,n+1+i),(i+1,n+2+i,n+1+i)]
    f=np.array(f); R=np.array(ring); s.add('tie',(R,f,np.c_[R[:,0]*9,R[:,1]*9],f,cloth.one(len(R),'Head')),cloth.rgba(np.full((16,16,3),tie,np.uint8)),two=True,size=.5)
# ------------------------------------------------------------------ the cast
def bolta():
    s=Person('bolta',True,.49,'young',.62,.44,.53,(.55,.45,0),.35,(1.,.965,.935),{'nose/nose-hump-incr':.25,'chin/chin-width-incr':.2} if 'nose/nose-hump-incr' in B.t else {},.30,'eyebrow006','culturalibre_hair_02')
    t=fill_black(ST('outfit_male_casualsuit05.jpg')); z=JACKET; j=cloth.grey_fabric(t,None,2.1,200,36); s.proxy('proxies/outfit_male_casualsuit05.pack',[dye(j,(78,84,92),1.12),dye(cloth.grey_fabric(t,None,.95,190,70),(58,74,104)),dye(cloth.grey_fabric(t,None,.25,215,14),(226,225,220))],NONE,name='outfit',zones=z); wear_shoes(s,'shoes05',(232,231,227)); return s.finish()
KHAN=[(238,234,226),(28,58,128),(196,30,84),(244,190,52),(20,132,140)]
def aziza():
    s=Person('aziza',False,.485,'young',.52,.40,.565,(.48,.52,0),.5,(1.,.965,.93),{},0,'eyebrow002','braid01',haircol=(30,22,19),seed=21)
    t=ST('outfit_male_casualsuit03.jpg'); j=ST('outfit_female_casualsuit01.jpg')
    s.proxy('proxies/outfit_male_casualsuit03.pack',[dye(cloth.grey_fabric(cloth.rgba(cv2.GaussianBlur(t[:,:,:3],(0,0),7)),None,.7,214,60),(243,241,235)),None],NONE,name='shirt',zones=by_island_colour(t,lambda r,g,b:b-r>8))
    s.proxy('proxies/outfit_female_casualsuit01.pack',[None,dye(cloth.grey_fabric(j,None,.8,190,70),(60,72,106))],NONE,name='jeans',zones=by_colour(j,[(1,lambda r,g,b,u,v:(v>.43)&(u<.76))]))
    v=nimcha(s,'shirt_0',cloth.atlas_fabric(1024,1024,KHAN,8,.8),(140,22,62),(222,180,84)); s.over=np.concatenate([v[0],[q for q in s.parts if q['name']=='shirt_0'][0]['V']*.1]); wear_shoes(s,'shoes05',(238,237,234)); return s.finish()
def m_office():
    s=Person('m_office',True,.60,'mid',.5,.62,.5,(.5,.5,0),.5,(.95,.91,.87),{},.45,'eyebrow009','short04'); shirt_trousers(s,None,None); wear_shoes(s,'shoes04',(30,28,28)); return s.finish()
def m_student():
    s=Person('m_student',True,.46,'young',.45,.4,.55,(.35,.65,0),.65,(.98,.95,.91),{},0,'eyebrow001','short01',seed=3); tshirt(s,'male_casualsuit04',0,TOP,BOTTOM,trim=None); wear_shoes(s,'shoes06',(214,214,212)); return s.finish()
def m_sport():
    s=Person('m_sport',True,.52,'young',.7,.5,.55,(.6,.4,0),.4,(.94,.90,.86),{},.7,'eyebrow006','short02',seed=4); tracksuit(s,(34,46,82),(238,238,236)); wear_shoes(s,'shoes05',(228,228,226)); return s.finish()
def m_worker():
    s=Person('m_worker',True,.58,'mid',.65,.5,.45,(.45,.55,0),.6,(.86,.80,.74),{},.6,'eyebrow009','short04',seed=5); t=fill_black(ST('outfit_male_worksuit01.jpg')); z=by_colour(t,[(1,lambda r,g,b,u,v:(v<.35)&(u>.3)&(u<.68))]); s.proxy('proxies/outfit_male_worksuit01.pack',[cloth.grey_fabric(t,None,1.2,200,50),cloth.grey_fabric(t,None,1.,214,40)],[BOTTOM,TOP],name='outfit',zones=z); wear_shoes(s,'shoes01',(74,58,44)); return s.finish()
def m_suit():
    s=Person('m_suit',True,.66,'mid',.5,.68,.55,(.6,.4,0),.45,(.95,.91,.88),{},.35,'eyebrow009','short04',haircol=(60,56,54),seed=6); t=ST('outfit_male_elegantsuit01.jpg'); g=cloth.grey_fabric(t,None,1.6,196,40); r=t[:,:,:3].astype(int).sum(2); keep=(r>240)|((t[:,:,2].astype(int)-t[:,:,0]>12)&(r>100)); keep=cv2.dilate(keep.astype(np.uint8),np.ones((3,3)))>0
    z=by_island({1:[3,6,17,18,19,20]}); s.proxy('proxies/outfit_male_elegantsuit01.pack',[g,t],[TOP,NONE],name='outfit',zones=z); wear_shoes(s,'shoes04',(28,26,26)); return s.finish()
def m_elder():
    s=Person('m_elder',True,.86,'old',.4,.45,.42,(.5,.5,0),.5,(.95,.90,.85),{},.3,'eyebrow009',None,haircol=(215,212,206),seed=7)
    far=lambda V,F,UV,FU:((np.abs(V[F].mean(1)[:,0])<1.0)&(V[F].mean(1)[:,2]>s.J[ID['Neck']][2]-.2)&(V[F].mean(1)[:,1]>s.J[ID['Neck']][1]-3.4))|(V[F].mean(1)[:,1]<s.J[ID['FootL']][1]+3.4)     # shirt in the neckline, trousers below the hem
    shirt_trousers(s,(222,218,206),(44,42,44),keep=far); chopon(s,cloth.chopon_fabric(1024,1024,(52,76,112),[(156,52,62),(196,172,112),(62,122,104)]),cloth.atlas_fabric(256,256,[(150,30,40),(228,216,190),(60,30,40),(210,150,60)],9,.5)); lie_over(s,('chopon','belt'),'outfit_0',new='shirt'); wear_shoes(s,'shoes04',(26,25,26))
    V=s.p*.1; s.add('doppi',cloth.doppi(V,s.headv&(V[:,1]>s.J[4][1]*.1)),cv2.resize(cloth.doppi_texture(),(512,512)),size=1.2); mo=joint(s.p,'oris05____head')*.1; ch=V[s.headv&(np.abs(V[:,0])<.012)&(V[:,1]<mo[1]-.03)&(V[:,2]>mo[2]-.035)]; c=ch[np.argmax(ch[:,2])]; s.add('beard',cloth.beard(V,BF[(s.region!=255)[BF].all(1)],W23,s.headv,c,mo),cloth.beard_texture((226,223,216)),size=.7); return s.finish()
def m_elder2():
    s=Person('m_elder2',True,.78,'old',.45,.66,.46,(.55,.45,0),.5,(.92,.87,.82),{},.5,'eyebrow009','short04',haircol=(150,147,142),seed=8); t=fill_black(ST('outfit_male_casualsuit05.jpg')); z=JACKET; j=cloth.grey_fabric(t,None,1.5,200,36)
    s.proxy('proxies/outfit_male_casualsuit05.pack',[j,cloth.grey_fabric(t,None,.3,190,70),dye(cloth.grey_fabric(t,None,.5,210,14),(196,206,216))],[TOP,BOTTOM,NONE],name='outfit',zones=z); wear_shoes(s,'shoes04',(30,28,28)); V=s.p*.1; s.add('doppi',cloth.doppi(V,s.headv&(V[:,1]>s.J[4][1]*.1),lift=.012),cloth.doppi_texture(),size=1.2); return s.finish()
def f_young():
    s=Person('f_young',False,.47,'young',.45,.42,.585,(.4,.6,0),.6,(1.,.97,.94),{},0,'eyebrow002','long01',seed=9); tshirt(s,'female_casualsuit01',0,TOP,BOTTOM,trim=None); wear_shoes(s,'shoes05',(236,235,232)); return s.finish()
def f_office():
    s=Person('f_office',False,.55,'mid',.45,.48,.545,(.6,.4,0),.4,(.99,.96,.93),{},0,'eyebrow004','rehmanpolanski_hair_bun_brown',seed=10); t=ST('outfit_female_elegantsuit01.jpg'); z=by_island({1:[0]}); s.proxy('proxies/outfit_female_elegantsuit01.pack',[cloth.grey_fabric(cloth.rgba(cv2.GaussianBlur(t[:,:,:3],(0,0),9)),None,.6,214,60),cloth.grey_fabric(t,None,1.,200,60)],[TOP,BOTTOM],name='outfit',zones=z); tuck(s); leggings(s,cloth.rgba(np.tile(np.array([[[74,56,52]]],np.uint8),(64,64,1))),grow=.004,size=.4); wear_shoes(s,'shoes04',(34,30,32),(74,56,52)); return s.finish()
ATLAS1=[(52,36,52),(192,22,42),(240,196,38),(22,118,82),(246,242,232)]; ATLAS2=[(238,234,228),(66,38,126),(26,134,168),(240,192,58),(168,28,88)]
def f_atlas():
    s=Person('f_atlas',False,.51,'young',.45,.5,.54,(.45,.55,0),.55,(.98,.95,.91),{},0,'eyebrow004','ponytail01',seed=11); braided(s,.27,n=2); f=cloth.atlas_fabric(1024,1024,ATLAS1,1); loose_dress(s,f,.62,hem=.40); leggings(s,f,scale=.62,top=.55); wear_shoes(s,'shoes04',(112,24,36),(200,170,150)); V=s.p*.1; s.add('doppi',cloth.doppi(V+[0,.012,0],s.headv&(V[:,1]>s.J[4][1]*.1),lift=.013,side=.046),cv2.resize(cloth.doppi_texture('iroqi'),(512,512)),size=1.); return s.finish()
def f_mother():
    s=Person('f_mother',False,.60,'mid',.45,.64,.52,(.5,.5,0),.5,(.97,.93,.89),{},0,'eyebrow004',None,seed=12); f=cloth.atlas_fabric(1024,1024,ATLAS2,5); loose_dress(s,f,.62,hem=.36,widen=1.03); leggings(s,dye(cloth.rgba(np.full((64,64,3),205,np.uint8)),(66,38,126)),scale=.6,top=.50); wear_shoes(s,'shoes04',(40,34,38),(70,52,60)); V=s.p*.1; F=BF[(s.region!=255)[BF].all(1)]; s.add('romol',cloth.romol(V,F,W23,s.headv,ears(s)*.1),cloth.flower_fabric(512,512,(232,226,214),[(196,60,90),(230,150,60),(120,70,150)],4,60),two=True,size=1.1); return s.finish()
def f_buvi():
    s=Person('f_buvi',False,.88,'old',.4,.66,.465,(.5,.5,0),.5,(.95,.90,.85),{},0,'eyebrow009',None,haircol=(150,146,140),seed=13); f=cloth.flower_fabric(1024,1024,(96,44,66),[(196,76,96),(206,128,138),(214,190,170)],2,230,(8,17)); loose_dress(s,f,.7,hem=.30,widen=1.08); leggings(s,dye(cloth.rgba(np.full((64,64,3),205,np.uint8)),(92,58,74)),scale=.6,top=.44); wear_shoes(s,'shoes04',(30,28,30),(52,46,48)); V=s.p*.1; F=BF[(s.region!=255)[BF].all(1)]
    s.add('romol',cloth.romol(V,F,W23,s.headv,ears(s)*.1),cloth.flower_fabric(512,512,(236,234,228),[(70,110,170),(150,170,205),(196,196,190)],6,46),two=True,size=1.1); return s.finish()
def k_boy():
    s=Person('k_boy',True,.235,'young',.45,.45,.5,(.4,.6,0),.6,(.99,.96,.92),{},0,'eyebrow001','short02',seed=14); shirt_trousers(s,(232,234,238),(58,62,80)); wear_shoes(s,'shoes04',(28,27,28)); backpack(s,.235,.30,.115); return s.finish()
def k_girl():
    s=Person('k_girl',False,.24,'young',.45,.45,.52,(.4,.6,0),.6,(1.,.97,.94),{},0,'eyebrow001','ponytail01',seed=15); braided(s,.06,True); t=ST('outfit_female_elegantsuit01.jpg'); z=by_island({1:[0]}); s.proxy('proxies/outfit_female_elegantsuit01.pack',[dye(cloth.grey_fabric(cloth.rgba(cv2.GaussianBlur(t[:,:,:3],(0,0),9)),None,.6,214,60),(236,237,240)),dye(cloth.grey_fabric(t,None,1.,200,60),(62,66,92))],NONE,name='outfit',zones=z); tuck(s); leggings(s,cloth.rgba(np.full((64,64,3),232,np.uint8)),grow=.004,size=.4); wear_shoes(s,'shoes04',(30,28,30),(232,232,232)); backpack(s,.225,.285,.11); return s.finish()
CAST=[bolta,aziza,m_office,m_student,m_sport,m_worker,m_suit,m_elder,m_elder2,f_young,f_office,f_atlas,f_mother,f_buvi,k_boy,k_girl]
TINT={'m_office':((236,238,240),(38,40,48)),'m_student':((150,42,44),(66,86,120)),'m_sport':((205,205,205),(205,205,205)),'m_worker':((122,126,130),(196,88,30)),'m_suit':((40,44,56),(0,0,0)),'m_elder2':((62,56,50),(46,46,52)),'f_young':((228,206,206),(50,62,90)),'f_office':((238,236,232),(40,40,52)),'k_boy':((44,74,130),(0,0,0)),'k_girl':((190,60,110),(0,0,0))}
HAIRC={'aziza':(78,56,45),'m_elder2':(168,165,160),'m_suit':(92,87,84),'f_office':(94,62,46),'f_young':(82,56,44)}
def draw(v,s,T=lambda q:q,pose=None):
    top,bot=TINT.get(s.id,((200,)*3,(200,)*3)); hc=HAIRC.get(s.id,(66,52,45)); ti={NONE:(1,1,1),TOP:np.array(top)/205.,BOTTOM:np.array(bot)/195.,HAIR:np.array(hc)/165.}
    for q in s.parts: v.draw(T(q['V'] if pose is None else pose(q)),q['F'],q['UV'],q['FU'],q['tex'],q['alpha'],q['two'],ti[q['mask']])
if __name__=='__main__':
    import time; names=sys.argv[1].split(',') if len(sys.argv)>1 and sys.argv[1]!='all' else None; A=[]; t0=time.time(); out=sys.argv[2] if len(sys.argv)>2 else '/tmp/cast.jpg'; zoom=len(sys.argv)>3
    for f in CAST:
        if names and f.__name__ not in names: continue
        s=f(); W,H=(300,560) if not zoom else (420,420); v=rast.View(W*2,H,(0,1.0,7.4) if not zoom else (0,s.J[4][1]+.12,2.1),(0,.88,0) if not zoom else (0,s.J[4][1]+.07,0),15.2 if not zoom else 14)
        for k,a in enumerate((.45,3.55)):
            ca,sa=np.cos(a),np.sin(a); R=np.array([[ca,0,sa],[0,1,0],[-sa,0,ca]]); X=np.array([(-1 if k==0 else 1)*(.5 if not zoom else .26),0,0]); draw(v,s,lambda q:q@R.T+X)
        im=v.out().copy(); cv2.putText(im,f"{s.id} {s.height:.2f} m, {sum(len(q['F']) for q in s.parts)} tris",(6,16),0,.45,(20,20,20),1,cv2.LINE_AA); A.append(im); print(s.id,round(time.time()-t0,1),flush=True)
    n=5 if not zoom else 3; n=min(n,len(A)); rows=[np.hstack((A[i:i+n]+[np.full_like(A[0],150)]*n)[:n]) for i in range(0,len(A),n)]; cv2.imwrite(out,np.vstack(rows)[:,:,::-1],[1,86])
