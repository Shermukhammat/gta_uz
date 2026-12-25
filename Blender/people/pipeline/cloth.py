"""Local clothing and textures made by us: do'ppi, ro'mol, chopon, atlas (ikat) fabric, beard, school bag, fabric clean-up."""
import numpy as np, cv2, sys
sys.path.insert(0,'/home/claude/work/life/src')
from rig import ID, BONES
rng=np.random.default_rng(7)
def rgba(im): return im if im.shape[2]==4 else np.dstack([im,np.full(im.shape[:2],255,np.uint8)])
def noise(h,w,cell,seed=0):
    r=np.random.default_rng(seed); g=r.random((max(2,h//cell+2),max(2,w//cell+2))).astype(np.float32); return cv2.resize(g,(w,h),interpolation=cv2.INTER_CUBIC)
# ------------------------------------------------------------------ textures
def grey_fabric(im,mask=None,strength=1.,level=205,blur=61):
    """Photo of a coloured cloth -> light neutral cloth with the same folds and weave, ready to be tinted. mask = prints to remove."""
    rgb=im[:,:,:3].copy()
    if mask is not None: rgb=cv2.inpaint(rgb,cv2.dilate(mask,np.ones((7,7),np.uint8)),9,cv2.INPAINT_TELEA)
    l=cv2.cvtColor(rgb,cv2.COLOR_RGB2GRAY).astype(np.float32)+4; b=cv2.GaussianBlur(l,(0,0),blur); r=np.clip(l/b,.35,1.7); out=np.clip(level*(1+(r-1)*strength),0,255)
    return rgba(np.repeat(out[:,:,None],3,2).astype(np.uint8))
def colour_mask(im,rgb,tol): return ((np.abs(im[:,:,:3].astype(int)-np.array(rgb)).sum(2)<tol)*255).astype(np.uint8)
def atlas_fabric(w,h,colours,seed=1,scale=1.):
    """Atlas (ikat): tall mirrored shapes in vertical warps, edges blurred along the threads."""
    r=np.random.default_rng(seed); S=2; H,W=h*S,w*S; im=np.zeros((H,W,3),np.uint8); im[:]=colours[0]
    band=int(150*S*scale); per=int(300*S*scale)
    x=-band//2; k=0
    while x<W+band:
        cx=x+band//2; y0=-(k%2)*per//2
        for y in range(y0-per,H+per,per):
            cy=y+per//2
            def leaf(sy,sx,c,pw=1.6):
                t=np.linspace(-1,1,40); xs=(1-np.abs(t)**pw)*sx; pts=np.r_[np.c_[cx-xs,cy+t*sy],np.c_[cx+xs,cy+t*sy][::-1]].astype(np.int32); cv2.fillPoly(im,[pts],c)
            leaf(per*.56,band*.52,colours[1],1.15); leaf(per*.45,band*.40,colours[2],1.4); leaf(per*.33,band*.27,colours[3],1.5); leaf(per*.2,band*.15,colours[4%len(colours)],1.6); leaf(per*.09,band*.06,colours[0],2)
            for sg in(-1,1):   # comb teeth next to the medallion
                for q in range(5):
                    yy=cy+sg*int(per*(.30+.05*q)); xx=band*(.46-.05*q); cv2.line(im,(int(cx-xx),yy),(int(cx+xx),yy),colours[(q+2)%len(colours)],max(1,int(5*S*scale)))
        x+=band; k+=1
    # the famous blur: every warp thread is shifted a little up or down
    sh=(noise(1,W,int(3*S),seed)[0]-.5)*46*S*scale+(noise(1,W,int(24*S),seed+1)[0]-.5)*30*S*scale
    yy=(np.arange(H)[:,None]+sh[None,:]).astype(np.float32); xx=np.tile(np.arange(W,dtype=np.float32),(H,1)); im=cv2.remap(im,xx,yy,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT)
    im=cv2.resize(im,(w,h),interpolation=cv2.INTER_AREA).astype(np.float32); im*=(.93+.1*r.random((1,w,1))+.03*r.random((h,1,1))); sheen=1+.10*(noise(h,w,90,seed+3)[:,:,None]-.5)
    return rgba(np.clip(im*sheen,0,255).astype(np.uint8))
def flower_fabric(w,h,ground,petals,seed=2,n=170,size=(9,20)):
    r=np.random.default_rng(seed); im=np.zeros((h,w,3),np.uint8); im[:]=ground
    for i in range(n):
        x,y=r.integers(0,w),r.integers(0,h); s=r.uniform(*size); c=petals[r.integers(len(petals))]; a0=r.uniform(0,6.28)
        for dx in(-w,0,w):
            for dy in(-h,0,h):
                X,Y=x+dx,y+dy
                if X<-40 or Y<-40 or X>w+40 or Y>h+40: continue
                for q in range(5): a=a0+q*1.2566; cv2.circle(im,(int(X+np.cos(a)*s*.55),int(Y+np.sin(a)*s*.55)),int(max(1,s*.42)),tuple(int(v) for v in c),-1,cv2.LINE_AA)
                cv2.circle(im,(int(X),int(Y)),int(max(1,s*.25)),(235,200,90),-1,cv2.LINE_AA)
                for q in(0,1): a=a0+2.4+q*3; cv2.ellipse(im,(int(X+np.cos(a)*s*1.4),int(Y+np.sin(a)*s*1.4)),(int(s*.6),int(max(1,s*.22))),np.degrees(a),0,360,(70,105,60),-1,cv2.LINE_AA)
    return rgba(cv2.GaussianBlur(im,(0,0),.6))
def chopon_fabric(w,h,ground,stripes,seed=3):
    """Quilted striped robe cloth, stripes run up and down."""
    r=np.random.default_rng(seed); im=np.zeros((h,w,3),np.float32); im[:]=ground; x=0
    while x<w:
        a=int(r.integers(10,22)); c=stripes[r.integers(len(stripes))]; b=int(r.integers(2,6)); im[:,x+a:x+a+b]=c; x+=a+b
    quilt=np.abs(((np.arange(w)/11.)%1)-.5)*2; im*=(.80+.24*np.sqrt(1-(1-quilt)**2+1e-6))[None,:,None]; stitch=((np.arange(h)//5)%2)[:,None,None]*.05; im*=1-stitch*(quilt[None,:,None]<.15)
    im*=.93+.14*noise(h,w,40,seed)[:,:,None]; return rgba(np.clip(im,0,255).astype(np.uint8))
def qalampir(im,c,s,ang,col=(238,238,232)):
    """The pepper motif of a Chust do'ppi."""
    t=np.linspace(0,1,40); a=t*2*np.pi; x=np.cos(a)*(.34+.02*np.cos(a)); y=np.sin(a)*.55; bend=.32*np.clip(y+.1,0,1)**1.4*1.7; pts=np.c_[x*(1-.75*np.clip(y,0,1)**1.1)+bend,y*1.25]
    R=np.array([[np.cos(ang),-np.sin(ang)],[np.sin(ang),np.cos(ang)]]); q=(pts*s@R.T+c); cv2.fillPoly(im,[np.round(q*16).astype(np.int32)],(20,20,22),cv2.LINE_AA,4); cv2.polylines(im,[np.round(q*16).astype(np.int32)],True,col,max(2,int(s*.09)),cv2.LINE_AA,4)
    for k in range(9):
        u=pts[int(k*40/9)]*.62*s@R.T+c; cv2.circle(im,(int(u[0]),int(u[1])),max(1,int(s*.055)),col,-1,cv2.LINE_AA)
    cv2.circle(im,(int(c[0]),int(c[1])),max(2,int(s*.12)),col,-1,cv2.LINE_AA)
def doppi_texture(style='chust'):
    im=np.zeros((512,512,3),np.uint8); im[:]=(17,17,20)
    if style=='chust':
        for k in range(4):   # crown, quarters of the lower square
            c=np.array([256,384])+np.array([np.cos(np.pi/4+k*np.pi/2),np.sin(np.pi/4+k*np.pi/2)])*68; qalampir(im,c,44,np.pi/4+k*np.pi/2+np.pi/2)
        cv2.line(im,(256-118,384),(256+118,384),(200,200,196),2,cv2.LINE_AA); cv2.line(im,(256,384-118),(256,384+118),(200,200,196),2,cv2.LINE_AA)
        for x in range(0,512,32): cv2.ellipse(im,(x+16,232),(13,20),0,180,360,(238,238,232),3,cv2.LINE_AA); cv2.circle(im,(x+16,226),4,(238,238,232),-1,cv2.LINE_AA)
        cv2.rectangle(im,(0,234),(512,243),(238,238,232),-1)
        for k in range(4): qalampir(im,np.array([64+128*k,118]),46,.25)
    else:
        r=np.random.default_rng(5); cols=[(170,28,40),(24,110,70),(226,170,40),(230,226,214),(40,70,150),(200,80,130)]
        for y in range(0,512,16):
            for x in range(0,512,16): c=cols[(x//16*3+y//16*5+(x//64+y//48)%3)%6]; cv2.rectangle(im,(x+2,y+2),(x+13,y+13),c,-1); cv2.circle(im,(x+8,y+8),3,cols[(x//16+y//16*2)%6],-1)
    return rgba(np.clip(im*(.9+.2*rng.random((512,512,1))),0,255).astype(np.uint8))
# ------------------------------------------------------------------ geometry (metres, MakeHuman axes: +x = left of the person, +z front)
def one(n,b): W=np.zeros((n,len(BONES))); W[:,ID[b]]=1; return W
def head_frame(V,head):
    """centre between the ears, top of the skull, and the outline of the skull at a height"""
    H=V[head]; top=H[np.argmax(H[:,1])]; return top
def doppi(V,head,lift=.006,tilt=-7,side=.052):
    H=V[head]; top=H[:,1].max(); cut=top-.052; ring=H[(np.abs(H[:,1]-cut)<.012)]; cx=(ring[:,0].max()+ring[:,0].min())/2; cz=(ring[:,2].max()+ring[:,2].min())/2; rx=(ring[:,0].max()-ring[:,0].min())/2+lift; rz=(ring[:,2].max()-ring[:,2].min())/2+lift
    n=28; P=[];U=[]; levels=[(1.0,0,0.,2.2),(1.035,.004,.03,2.3),(1.0,side*.55,.27,2.7),(.955,side,.5,3.2),(.62,side+.0145,None,3.0),(.0,side+.021,None,2)]
    for r,y,v,e in levels:
        for i in range(n+1):
            a=2*np.pi*i/n; c,s=np.cos(a),np.sin(a); k=(abs(c)**e+abs(s)**e)**(-1/e); ridge=1-.10*(0 if v is not None else 1)
            x,z=r*k*c*rx,r*k*s*rz; yy=y-(0 if v is not None else .006*abs(np.sin(2*a))*(1 if r>0 else 0))
            P.append((cx+x,cut+yy,cz+z)); U.append((i/n,1-.5+.5*(v if v is not None else 0)) if v is not None else (.5+.24*r*k*c,.25+.24*r*k*s))
    P=np.array(P);U=np.array(U); t=np.radians(tilt); c0=np.array([cx,cut,cz]); d=P-c0; P=c0+np.c_[d[:,0],d[:,1]*np.cos(t)-d[:,2]*np.sin(t),d[:,1]*np.sin(t)+d[:,2]*np.cos(t)]
    # crown uv ring at the outer edge (separate uv for the last two rings and the edge)
    F=[];FU=[]; m=n+1; ue=len(U); Ue=[(.5+.24*.955*((abs(np.cos(2*np.pi*i/n))**3.2+abs(np.sin(2*np.pi*i/n))**3.2)**(-1/3.2))*np.cos(2*np.pi*i/n),.25+.24*.955*((abs(np.cos(2*np.pi*i/n))**3.2+abs(np.sin(2*np.pi*i/n))**3.2)**(-1/3.2))*np.sin(2*np.pi*i/n)) for i in range(m)]; U=np.r_[U,np.array(Ue)]
    for l in range(len(levels)-1):
        for i in range(n):
            a,b,c,d=l*m+i,l*m+i+1,(l+1)*m+i,(l+1)*m+i+1; ua,ub=(ue+i,ue+i+1) if l==3 else (a,b)
            F+=[(a,c,b)]; FU+=[(ua,c,ub)]
            if l<len(levels)-2: F+=[(b,c,d)]; FU+=[(ub,c,d)]
    return P,np.array(F),U,np.array(FU),one(len(P),'Head')
def smooth(V,F,it,lam=.5,fix=None):
    n=len(V); a=np.r_[F[:,0],F[:,1],F[:,2],F[:,1],F[:,2],F[:,0]]; b=np.r_[F[:,1],F[:,2],F[:,0],F[:,0],F[:,1],F[:,2]]; cnt=np.bincount(a,minlength=n).astype(float); V=V.copy()
    for _ in range(it):
        s=np.stack([np.bincount(a,V[b,k],n) for k in range(3)],1)/np.maximum(cnt,1)[:,None]; d=(s-V)*lam
        if fix is not None: d[fix]=0
        V+=d
    return V
def romol(V,F,W,head,ears,grow=.011,seed=0,bun=.020):
    """Head scarf tied at the nape: a grid wrapped around the measured outline of the head, with folds, a knot and two tails."""
    H=V[head|(W[:,ID['Neck']]>.4)]; top=V[head][:,1].max(); mid=V[head&(np.abs(V[:,1]-(top-.075))<.02)]; C=np.array([0,top-.10,(mid[:,2].min()+mid[:,2].max())/2]); D=H-C; r=np.linalg.norm(D,axis=1)+1e-9; Dn=D/r[:,None]
    nc,nr=40,12; az=np.linspace(-180,180,nc+1); lim=np.interp(np.abs(az),[0,25,45,62,75,88,110,150,180],[31,28,20,4,-18,-42,-52,-53,-53])
    el=np.array([[lim[i]+(89-lim[i])*(k/(nr-1))**.9 for i in range(nc+1)] for k in range(nr)]); a=np.radians(az)[None,:]; e=np.radians(el); d=np.stack([np.cos(e)*np.sin(a),np.sin(e),np.cos(e)*np.cos(a)],2)
    c=np.einsum('ijk,lk->ijl',d,Dn); R=np.where(c>np.cos(np.radians(13)),r*c,0).max(2); R=np.where(R<=0,np.median(R[R>0]),R)
    for _ in range(3): P2=np.pad(R[:,:-1],((1,1),(0,0)),'edge'); w=(np.roll(P2,1,1)+2*P2+np.roll(P2,-1,1))/4; w=(w[:-2]+2*w[1:-1]+w[2:])/4; R=np.c_[w,w[:,:1]]
    R=R+grow+bun*np.exp(-((180-np.abs(az))/42)**2)[None,:]*np.exp(-((el+4)/26)**2)+.0022*np.sin(a*11+e*7+seed)*np.clip(1.3-(el+50)/90,0,1)
    P=C+d*R[:,:,None]; lip=C+d[0]*(R[0]-.010)[:,None]-np.array([0,.002,0]); P=np.concatenate([lip[None],P]); m=nc+1; Q=P.reshape(-1,3); f=[]
    for k in range(nr):
        for q in range(nc): x,y,z,w=k*m+q,k*m+q+1,(k+1)*m+q,(k+1)*m+q+1; f+=[(x,y,z),(y,w,z)]
    f=np.array(f); U=np.stack([np.tile((az/360+.5)*1.7,(nr+1,1)),np.r_[[el[0]-6],el]/180+.5],2).reshape(-1,2); wt=one(len(Q),'Head'); low=np.clip((C[1]-.045-Q[:,1])/.05,0,.45); wt[:,ID['Head']]=1-low; wt[:,ID['Neck']]=low
    parts=[(Q,f,U,f.copy(),wt)]; back=P[1,0]; knot=back+np.array([0,.006,-.004]); n=8; Q=[];q=[]
    for i in range(5):
        t=i/4*np.pi
        for j in range(n): x=2*np.pi*j/n; Q.append(knot+np.array([-np.cos(t)*.026,np.sin(t)*np.sin(x)*.016,np.sin(t)*np.cos(x)*.015-.006]))
    for i in range(4):
        for j in range(n): x,y,z,w=i*n+j,i*n+(j+1)%n,(i+1)*n+j,(i+1)*n+(j+1)%n; q+=[(x,y,z),(y,w,z)]
    Q=np.array(Q); q=np.array(q); parts.append((Q,q,np.c_[Q[:,0]*6,Q[:,1]*6],q,one(len(Q),'Head')))
    for sx,ln in((-1,.15),(1,.12)):
        T=[];t=[]
        for i in range(6):
            h=i/5; wd=.012+.045*np.sin(np.pi*min(1,h*.62+.12)); zz=-.012-.020*h
            for j in range(3): T.append(knot+np.array([sx*(.010+.045*h)+(j-1)*wd*.7,-h*ln,zz-.006*(j==1)]))
        for i in range(5):
            for j in range(2): x,y,z,w=i*3+j,i*3+j+1,i*3+3+j,i*3+4+j; t+=[(x,z,y),(y,z,w)]
        T=np.array(T); t=np.array(t); w=one(len(T),'Head'); h=np.repeat(np.linspace(0,1,6),3); w[:,ID['Head']]=1-.8*h; w[:,ID['Chest']]=.8*h; parts.append((T,t,np.c_[T[:,0]*5,T[:,1]*5],t,w))
    return join(parts)
def join(parts):
    V=[];F=[];U=[];Q=[];W=[];o=k=0
    for v,f,u,q,w in parts: V.append(v);F.append(f+o);U.append(u);Q.append(q+k);W.append(w);o+=len(v);k+=len(u)
    return np.concatenate(V),np.concatenate(F),np.concatenate(U),np.concatenate(Q),np.concatenate(W)
def beard(V,F,W,head,chin,mouth,length=.05,thick=.013,jaw=.075):
    """Shell over the lower jaw, longer at the chin."""
    from rast import normals
    N=normals(V,F); y=V[:,1]; x=np.abs(V[:,0]); z=V[:,2]
    low=np.clip((mouth[1]-.006-y)/.02,0,1); front=np.clip((z-(chin[2]-jaw))/.03,0,1); under=np.clip((y-(chin[1]-.035))/.02,0,1); side=np.clip((mouth[1]+.012+ x*.55 -y)/.012,0,1)
    m=np.clip(np.maximum(low,side*(x>.028))*front*under,0,1); m[~head]=0; keep=m>.02; f=F[keep[F].all(1)]; idx=np.unique(f); mp=-np.ones(len(V),int); mp[idx]=np.arange(len(idx)); f=mp[f]; P=V[idx].copy(); mm=m[idx]; n=N[idx]
    P+=n*(thick*mm)[:,None]; c=np.clip(1-np.abs(P[:,0])/.05,0,1)*np.clip((mouth[1]-.012-P[:,1])/.03,0,1); P[:,1]-=length*c; P[:,2]+=.012*c; P=smooth(P,f,4,.4)
    U=np.c_[P[:,0]*7+.5,(P[:,1]-P[:,1].min())*7]; return P,f,U,f.copy(),W[idx]
def beard_texture(c,seed=4):
    h=w=256; n=(noise(h,w,3,seed)*.5+noise(h,w,10,seed+1)*.5); s=cv2.GaussianBlur(n,(1,31),0); s=(s-s.min())/(s.max()-s.min()+1e-6); return rgba(np.clip(np.array(c)[None,None]*(.62+.6*s[:,:,None]),0,255).astype(np.uint8))
def school_bag(V,backZ,y,w=.27,h=.34,d=.13):
    """Backpack: a rounded box with a front pocket."""
    pr=[]
    def pillow(c,size,n=7,bone='Chest'):
        g=np.linspace(-1,1,n); P=[];f=[]
        for ax in range(3):
            for sg in(-1,1):
                o=len(P)
                for i in range(n):
                    for j in range(n):
                        q=np.zeros(3); q[ax]=sg; q[(ax+1)%3]=g[i]; q[(ax+2)%3]=g[j]; q=q/(np.abs(q)**5).sum()**(1/5.); P.append(q)
                for i in range(n-1):
                    for j in range(n-1):
                        a,b,c2,e=o+i*n+j,o+i*n+j+1,o+(i+1)*n+j,o+(i+1)*n+j+1; f+=[(a,c2,b),(b,c2,e)] if sg>0 else [(a,b,c2),(b,e,c2)]
        P=np.array(P)*np.array(size)/2; P[:,0]*=1-.08*np.clip(P[:,1]/size[1]*2,0,1); P=P+np.array(c); f=np.array(f); pr.append((P,f,np.c_[P[:,0]*2.6+P[:,2]*1.7,P[:,1]*2.6],f,one(len(P),bone)))
    pillow((0,y,backZ-d*.5),(w,h,d)); pillow((0,y-h*.2,backZ-d*1.02),(w*.76,h*.42,d*.42),6); return join(pr)
def strap(points,W3,width=.028,lift=.004):
    """Flat band along points (n x 3) with outward normals W3 and weights."""
    P,N,W=points; T=np.gradient(P,axis=0); T/=np.linalg.norm(T,axis=1,keepdims=True); S=np.cross(N,T); S/=np.linalg.norm(S,axis=1,keepdims=True); n=len(P); V=np.concatenate([P+N*lift-S*width/2,P+N*(lift+.006),P+N*lift+S*width/2]); f=[]
    for i in range(n-1):
        for k in(0,1): a,b,c,d=k*n+i,k*n+i+1,(k+1)*n+i,(k+1)*n+i+1; f+=[(a,b,c),(b,d,c)]
    f=np.array(f); u=np.tile(np.linspace(0,1.6,n),3); v=np.repeat([.0,.05,.1],n); return V,f,np.c_[u,v],f,np.concatenate([W]*3)

# ------------------------------------------------------------------ braids
def braid_texture():
    """Plait pattern, light grey for the hair tint. One picture = two crossings."""
    h=w=256; im=np.zeros((h,w),np.float32)
    Y,X=np.mgrid[0:h,0:w].astype(np.float32); u=X/w*4; v=Y/h*2
    for k in range(2):          # the pattern repeats twice around the plait
        x=(u-2*k)%4-1; 
        for sg in(-1,1):
            s=np.where(sg>0,x,x); d=(v+ (0 if sg>0 else .5)+sg*.45*x)%1; lobe=np.clip(1-((d-.5)/.5)**2,0,1); m=(x*sg>-.08)&(np.abs(x)<1.05); strands=.86+.14*np.sin((d*9+x*2.5)*2*np.pi); im=np.where(m,np.maximum(im,(.30+.70*lobe**.7)*strands),im)
    im=np.clip(im,.22,1); return rgba(np.repeat((90+160*im)[:,:,None],3,2).astype(np.uint8))
def braid(path,r0,r1,W,per=.052,sides=7):
    """Plait along a path: a tube that gets thicker and thinner with every crossing."""
    path=np.asarray(path,float); seg=np.r_[0,np.cumsum(np.linalg.norm(np.diff(path,axis=0),axis=1))]; L=seg[-1]; n=max(5,int(L/(per/2))+1); s=np.linspace(0,L,n); C=np.stack([np.interp(s,seg,path[:,k]) for k in range(3)],1); T=np.gradient(C,axis=0); T/=np.linalg.norm(T,axis=1,keepdims=True); V=[];U=[]; r=np.interp(s,[0,L],[r0,r1])*(1+.20*np.where(np.arange(n)%2==0,1,-1)); r[-1]*=.35
    ref=np.array([0,0,1.])
    for i in range(n):
        a=np.cross(T[i],ref); a/=np.linalg.norm(a); b=np.cross(a,T[i])
        for j in range(sides+1): t=2*np.pi*j/sides; V.append(C[i]+(a*np.cos(t)*1.18+b*np.sin(t)*.82)*r[i]); U.append((j/sides,1-s[i]/per*.5))
    m=sides+1; F=[]
    for i in range(n-1):
        for j in range(sides): x,y,z,w=i*m+j,i*m+j+1,(i+1)*m+j,(i+1)*m+j+1; F+=[(x,y,z),(y,w,z)]
    F=np.array(F); V=np.array(V); wt=np.zeros((len(V),len(BONES))); t=np.repeat(np.linspace(0,1,n),m); wt[:,ID['Head']]=np.clip(1-t*1.5,0,1); wt[:,ID['Chest']]=1-wt[:,ID['Head']]
    if np.dot(np.cross(V[F[0,1]]-V[F[0,0]],V[F[0,2]]-V[F[0,0]]),V[F[0]].mean(0)-C[0])<0: F=F[:,[0,2,1]]
    return V,F,np.array(U),F.copy(),wt
def bow(c,size=.055,out=(0,0,-1),bone='Head'):
    """School bow: two loops and a knot."""
    c=np.asarray(c,float); o=np.asarray(out,float); o/=np.linalg.norm(o); up=np.array([0,1.,0]); r=np.cross(up,o); r/=np.linalg.norm(r); V=[];F=[]
    for sg in(-1,1):
        k=len(V); ring=[(0,0,.0),(.45,.42,.35),(1.0,.62,.15),(1.12,0,0),(1.0,-.62,.15),(.45,-.42,.35)]
        for x,y,z in ring: V.append(c+r*sg*x*size+up*y*size+o*(z*size+.004))
        V.append(c+r*sg*.62*size+o*(.55*size+.004)); V.append(c+r*sg*.62*size-o*.12*size)
        for i in range(6): a,b=k+i,k+(i+1)%6; F+=[(a,b,k+6),(b,a,k+7)] if sg<0 else [(b,a,k+6),(a,b,k+7)]
    k=len(V); q=size*.2
    for x,y,z in((-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1),(0,0,2.2)): V.append(c+r*x*q+up*y*q+o*z*q)
    F+=[(k,k+1,k+4),(k+1,k+2,k+4),(k+2,k+3,k+4),(k+3,k,k+4)]; V=np.array(V); F=np.array(F); return V,F,np.c_[V[:,0]*4,V[:,1]*4],F.copy(),one(len(V),bone)

# ------------------------------------------------------------------ cutting cloth
def clip_mesh(V,W,F,val):
    """Cuts a mesh along val = 0 and keeps the part where val > 0, with a clean edge."""
    V=list(map(np.asarray,V)); W=list(map(np.asarray,W)); val=list(val); out=[]; cut={}
    def mid(a,b):
        k=(min(a,b),max(a,b))
        if k not in cut:
            t=val[a]/(val[a]-val[b]); V.append(V[a]+(V[b]-V[a])*t); W.append(W[a]+(W[b]-W[a])*t); val.append(0.); cut[k]=len(V)-1
        return cut[k]
    for f in F:
        i=[q for q in range(3) if val[f[q]]>0]
        if len(i)==3: out.append(tuple(f)); continue
        if not i: continue
        if len(i)==1: a=f[i[0]]; b=f[(i[0]+1)%3]; c=f[(i[0]+2)%3]; out.append((a,mid(a,b),mid(a,c)))
        else:
            o=[q for q in range(3) if q not in i][0]; a=f[o]; b=f[(o+1)%3]; c=f[(o+2)%3]; x,y=mid(b,a),mid(c,a); out+=[(b,c,y),(b,y,x)]
    F=np.array(out); u=np.unique(F); m=-np.ones(len(V),int); m[u]=np.arange(len(u)); return np.array(V)[u],np.array(W)[u],m[F]
def edge_distance(V,F,limit=.05):
    """Distance of every vertex to the open edge of the mesh, metres."""
    from collections import Counter
    from scipy.spatial import cKDTree
    e=np.sort(np.r_[F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]],1); u,c=np.unique(e,axis=0,return_counts=True); b=u[c==1]; P=np.concatenate([V[b[:,0]]*(1-t)+V[b[:,1]]*t for t in np.linspace(0,1,6)]); return np.minimum(cKDTree(P).query(V)[0],limit)
def two_piece(V,F,fabric,scale,trim=None,trim_width=.014,size=1024,ribbon=None):
    """Front and back laid flat side by side in one picture of their own, filled with a repeating fabric (scale = metres per picture),
    with a ribbon along every open edge. Returns uv, uv faces, texture."""
    import rast
    N=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); back=N[:,2]<0; lo=V.min(0); hi=V.max(0); r=np.hypot(V[:,0],V[:,2]-(lo[2]+hi[2])/2)
    x=np.arctan2(V[:,0],np.abs(V[:,2]-(lo[2]+hi[2])/2)+.02)*np.maximum(r,.09); half=max(np.abs(x).max(),.01)*1.04; y0,y1=lo[1]-.01,hi[1]+.01; U=np.r_[np.c_[(x/half*.5+.5)*.5,(V[:,1]-y0)/(y1-y0)],np.c_[(-x/half*.5+.5)*.5+.5,(V[:,1]-y0)/(y1-y0)]]; FU=F+np.where(back,len(V),0)[:,None]
    H=W=size; X,Y=np.meshgrid((np.arange(W)+.5)/W,1-(np.arange(H)+.5)/H); mx=((X%.5)*2-.5)*2*half; my=y0+Y*(y1-y0); fh,fw=fabric.shape[:2]; im=cv2.remap(fabric[:,:,:3],(((mx/scale)%1)*(fw-1)).astype(np.float32),(((-my/scale)%1)*(fh-1)).astype(np.float32),cv2.INTER_LINEAR).astype(np.float32)
    if trim is not None:
        d=edge_distance(V,F); P=np.c_[U[:,0]*W,(1-U[:,1])*H]; k=(1-rast.paint(size,P[FU],F,np.clip(1-d/.05,1e-3,1)))*.05; w=trim_width
        def band(a,b): m=((k>=a)&(k<b)).astype(np.float32); return cv2.GaussianBlur(cv2.dilate(m,np.ones((3,3),np.uint8)),(0,0),.8)[:,:,None]
        m=band(-1,w); im=im*(1-m)+np.array(trim,np.float32)*m
        if ribbon is not None: m=band(w*.30,w*.52)*(.55+.45*(np.sin((X*W+Y*H)*.55)[:,:,None]>-.3)); im=im*(1-m)+np.array(ribbon,np.float32)*m
    return U,FU,rgba(np.clip(im,0,255).astype(np.uint8))
