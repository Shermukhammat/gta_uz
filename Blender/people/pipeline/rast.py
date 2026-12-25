"""Small software renderer (numba) for previews, texture baking and checking poses. Y up, metres."""
import numpy as np, numba as nb, cv2
@nb.njit(cache=True,fastmath=True)
def _tri(img,zb,P,W,uv,nrm,F,FU,tex,ta,L,amb,sun,H,Wd,mode,tint):
    th,tw=tex.shape[0],tex.shape[1]
    for f in range(F.shape[0]):
        a,b,c=F[f,0],F[f,1],F[f,2]
        x0,y0,x1,y1,x2,y2=P[a,0],P[a,1],P[b,0],P[b,1],P[c,0],P[c,1]
        if W[a]<=0.02 or W[b]<=0.02 or W[c]<=0.02: continue
        ar=(x1-x0)*(y2-y0)-(x2-x0)*(y1-y0)
        if ar==0: continue
        back=ar>0
        if back and mode==0: continue
        mnx=max(0,int(np.floor(min(x0,x1,x2)))); mxx=min(Wd-1,int(np.ceil(max(x0,x1,x2))))
        mny=max(0,int(np.floor(min(y0,y1,y2)))); mxy=min(H-1,int(np.ceil(max(y0,y1,y2))))
        ia=1.0/ar; ua,ub,uc=FU[f,0],FU[f,1],FU[f,2]
        iw0,iw1,iw2=1/W[a],1/W[b],1/W[c]
        for y in range(mny,mxy+1):
            for x in range(mnx,mxx+1):
                px,py=x+.5,y+.5
                w1=((px-x0)*(y2-y0)-(x2-x0)*(py-y0))*ia; w2=((x1-x0)*(py-y0)-(px-x0)*(y1-y0))*ia; w0=1-w1-w2
                if w0<0 or w1<0 or w2<0: continue
                iw=w0*iw0+w1*iw1+w2*iw2; z=1/iw
                if z>=zb[y,x]: continue
                k0,k1,k2=w0*iw0*z,w1*iw1*z,w2*iw2*z
                u=(uv[ua,0]*k0+uv[ub,0]*k1+uv[uc,0]*k2); v=(uv[ua,1]*k0+uv[ub,1]*k1+uv[uc,1]*k2)
                fx=(u-np.floor(u))*tw-.5; fy=(1-(v-np.floor(v)))*th-.5
                ix=int(np.floor(fx)); iy=int(np.floor(fy)); tx=fx-ix; ty=fy-iy
                i0=ix%tw; i1=(ix+1)%tw; j0=min(max(iy,0),th-1); j1=min(max(iy+1,0),th-1)
                al=0.0
                r=np.zeros(4)
                for q in range(4):
                    r[q]=(tex[j0,i0,q]*(1-tx)+tex[j0,i1,q]*tx)*(1-ty)+(tex[j1,i0,q]*(1-tx)+tex[j1,i1,q]*tx)*ty
                if ta>0 and r[3]<ta*255: continue
                nx=nrm[a,0]*k0+nrm[b,0]*k1+nrm[c,0]*k2; ny=nrm[a,1]*k0+nrm[b,1]*k1+nrm[c,1]*k2; nz=nrm[a,2]*k0+nrm[b,2]*k1+nrm[c,2]*k2
                n=np.sqrt(nx*nx+ny*ny+nz*nz)+1e-9; s=-1.0 if back else 1.0
                d=s*(nx*L[0]+ny*L[1]+nz*L[2])/n
                li=max(0.0,(d+0.25)/1.25); up=0.5+0.5*s*ny/n
                zb[y,x]=z
                for q in range(3): img[y,x,q]=r[q]*tint[q]*(amb[q]*(0.55+0.45*up)+sun[q]*li)
@nb.njit(cache=True)
def _fill(im,P,F,val):
    H,W=im.shape
    for f in range(F.shape[0]):
        x0,y0,x1,y1,x2,y2=P[f,0,0],P[f,0,1],P[f,1,0],P[f,1,1],P[f,2,0],P[f,2,1]; ar=(x1-x0)*(y2-y0)-(x2-x0)*(y1-y0)
        if abs(ar)<1e-9: continue
        for y in range(max(0,int(min(y0,y1,y2))-1),min(H-1,int(max(y0,y1,y2))+1)+1):
            for x in range(max(0,int(min(x0,x1,x2))-1),min(W-1,int(max(x0,x1,x2))+1)+1):
                px,py=x+.5,y+.5; w1=((px-x0)*(y2-y0)-(x2-x0)*(py-y0))/ar; w2=((x1-x0)*(py-y0)-(px-x0)*(y1-y0))/ar
                if w1<-.15 or w2<-.15 or w1+w2>1.15: continue
                w1=min(max(w1,0.),1.); w2=min(max(w2,0.),1.); im[y,x]=val[F[f,0]]*(1-w1-w2)+val[F[f,1]]*w1+val[F[f,2]]*w2
def paint(size,P,F,val):
    """per-vertex values -> picture in uv space. P: pixel positions per face corner"""
    im=np.zeros((size,size),np.float32); _fill(im,np.asarray(P,float),np.asarray(F,np.int64),np.asarray(val,float)); return im
def normals(V,F):
    n=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); o=np.zeros_like(V)
    for k in range(3): np.add.at(o,F[:,k],n)
    return o/(np.linalg.norm(o,axis=1,keepdims=True)+1e-12)
class View:
    def __init__(s,w,h,eye,look,fov=30,bg=(150,160,170)):
        s.w,s.h=w,h; s.eye=np.array(eye,float); f=np.array(look,float)-s.eye; f/=np.linalg.norm(f); r=np.cross(f,[0,1,0]); r/=np.linalg.norm(r); u=np.cross(r,f)
        s.R=np.stack([r,u,f]); s.f=h*.5/np.tan(np.radians(fov)*.5); s.img=np.zeros((h,w,3)); s.img[:]=bg; s.z=np.full((h,w),1e9)
    def draw(s,V,F,UV=None,FU=None,tex=None,alpha=0.,two=False,tint=(1,1,1),N=None,light=(-.45,.7,.55)):
        V=np.asarray(V,float); F=np.asarray(F,np.int64)
        if tex is None: tex=np.full((2,2,4),200.); 
        if UV is None: UV=np.zeros((len(V),2)); FU=F
        if tex.ndim==3 and tex.shape[2]==3: tex=np.dstack([tex,np.full(tex.shape[:2],255,tex.dtype)])
        c=(V-s.eye)@s.R.T; P=np.stack([s.w*.5+c[:,0]/np.maximum(c[:,2],1e-3)*s.f,s.h*.5-c[:,1]/np.maximum(c[:,2],1e-3)*s.f],1)
        if N is None: N=normals(V,F)
        L=np.array(light,float); L/=np.linalg.norm(L)
        _tri(s.img,s.z,P,c[:,2],np.asarray(UV,float),N,F,np.asarray(FU,np.int64),np.asarray(tex,np.float32),alpha,L,np.array([.55,.58,.64]),np.array([.75,.71,.64]),s.h,s.w,1 if two else 0,np.array(tint,float))
        return s
    def out(s): return np.clip(s.img,0,255).astype(np.uint8)
def tri(sizes,verts,uvs):
    """polygons -> triangles (fan). Returns F, FU"""
    F=[];U=[];o=0
    sizes=np.asarray(sizes).astype(np.int64); starts=np.concatenate([[0],np.cumsum(sizes)[:-1]])
    for n in np.unique(sizes):
        st=starts[sizes==n]
        for k in range(1,n-1): F.append(np.stack([verts[st],verts[st+k],verts[st+k+1]],1)); U.append(np.stack([uvs[st],uvs[st+k],uvs[st+k+1]],1))
    return np.concatenate(F).astype(np.int64),np.concatenate(U).astype(np.int64)
def load(path,size=None):
    im=cv2.imread(path,cv2.IMREAD_UNCHANGED)
    if im.ndim==2: im=cv2.cvtColor(im,cv2.COLOR_GRAY2BGR)
    if size and max(im.shape[:2])>size: im=cv2.resize(im,(size,size),interpolation=cv2.INTER_AREA)
    if im.shape[2]==3: im=np.dstack([im,np.full(im.shape[:2],255,np.uint8)])
    return im[:,:,[2,1,0,3]]
