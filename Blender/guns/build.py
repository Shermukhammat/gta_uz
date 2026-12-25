"""Makes everything Unity needs: export/guns.bin, guns_albedo.png, guns_shape.png, icon_*.png.   python3 build.py [quick]
quick = shapes and places only, keeps the textures. No Blender needed: numpy, scipy, numba, shapely, opencv."""
import sys, os, time, pickle; HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
import numpy as np, cv2, kit, paint, guns, gunfile
from scipy import ndimage
S=1024; SKIP=('Far','Shell')
def meshes(g,lod,part): 
    V,N,X,I,F=kit.gather(g,lod,part); UV=np.c_[X[:,0]/S,1-X[:,1]/S]; T=kit.tangents(V,N,UV,F); return dict(zip(('V','N','T','UV','F'),kit.weld(V,N,T,UV,F)))
def export(G):
    out=[]
    for g in G:
        parts=[]
        for n in('Body','Slide','Magazine','Shell'):
            if n in g.parts: m=meshes(g,0,n); m['V']=m['V']-g.pivot[n]; parts.append(dict(name=n,pivot=g.pivot[n],**m))
        parts.append(dict(name='Far',**meshes(g,1,None))); k=dict(g.places); out.append(dict(id=g.id,parts=parts,**k))
    gunfile.write(out); return out
def cached(name,f,*a):
    """the slow occlusion is only worked out again when the shape has changed"""
    import hashlib; h=hashlib.md5(b''.join(np.round(q,6).tobytes() for q in a)).hexdigest()[:12]; file=f'/tmp/guns_{name}_{h}.npy'
    if os.path.exists(file): return np.load(file)
    r=f(*a); np.save(file,r); return r
def textures(G,P):
    t0=time.time(); isl=[i for g in G for i in g.isles]; pos=np.zeros((S,S,6)); line=np.zeros((S,S),np.uint8); ids=np.full((S,S),-1,np.int64); own=np.full((S,S),-1); o=0; occ=np.ones((S,S))
    for q,g in enumerate(G):
        V,N,X,I,F=kit.gather(g,0); line=np.maximum(line,kit.edges(g,S)); A=np.c_[V,N]    # the left copy of mirrored parts and the unique ones
        left=np.zeros(len(F),bool); c=V[F].mean(1); uniq={k for k,i in enumerate(g.isles) if i.name.endswith(('_r','_r_rim')) or 'arm' in i.name}; left=(c[:,0]<=1e-6)|np.isin(I[F[:,0]],list(uniq)); im,idm=kit.uv_raster(X,A,F[left],I); hit=idm>=0; pos[hit]=im[hit]; ids[hit]=idm[hit]+o; own[hit]=q; o+=len(g.isles)
        # occlusion on every third texel, the rest is smooth in between
        Y,Xx=np.where(hit); k=((Y+Xx)%2==0)&(Y%2==0); a=cached(g.id,kit.ambient,im[Y[k],Xx[k],:3],kit.unit(im[Y[k],Xx[k],3:6]),V,F); val=np.zeros((S,S)); w=np.zeros((S,S)); val[Y[k],Xx[k]]=a; w[Y[k],Xx[k]]=1; b=cv2.GaussianBlur(val,(0,0),1.3)/np.maximum(cv2.GaussianBlur(w,(0,0),1.3),1e-4); occ[hit]=b[hit]; print(g.id,'occlusion %.1f s'%(time.time()-t0),flush=True)
    cov=own>=0; pad=ndimage.binary_dilation(cov,iterations=3); idx=ndimage.distance_transform_edt(~cov,return_distances=False,return_indices=True); m=pad; Y,X=np.where(m); sy,sx=idx[0][Y,X],idx[1][Y,X]; A=pos[sy,sx]; own2=own[sy,sx]; nm=np.array([isl[i].name for i in ids[sy,sx]]); ppm=np.array([isl[i].ppm for i in ids[sy,sx]]); ao=occ[sy,sx]
    sk=paint.Skin(A[:,:3],kit.unit(A[:,3:6]),line[Y,X]/255.,nm,ppm); full=dict(x=sk.x)
    for q,(g,p) in enumerate(zip(G,P)):
        k=own2==q; part=paint.Skin(sk.P[k],sk.N[k],sk.E[k],nm[k],ppm[k]); p(part); guns.paint_shells(part)
        for f in('c','s','m','h','dirt','edge','wood','keep'): getattr(sk,f)[k]=getattr(part,f)
    alb,shp=paint.finish(S,(Y,X),sk,ao,isl,ids); cv2.imwrite(HERE+'/export/guns_albedo.png',alb[:,:,[2,1,0,3]]); cv2.imwrite(HERE+'/export/guns_shape.png',shp[:,:,[2,1,0,3]]); print('textures %.1f s, %.0f %% of the atlas used'%(time.time()-t0,cov.mean()*100))
def icons(out):
    """white side views for the shop and the screen"""
    for g in out:
        h=max(np.ptp(np.concatenate([p['V'][:,2]+p.get('pivot',(0,0,0))[2] for p in g['parts'] if p['name']!='Far'])),.30); W,H=512,256; k=W*.92/h*4; tri=[]; shade=np.zeros((H*4,W*4),np.float32); zb=np.full((H*4,W*4),-1e9); allv=np.vstack([p['V']+p.get('pivot',(0,0,0)) for p in g['parts'] if p['name'] not in SKIP]); mid=(allv.max(0)+allv.min(0))/2
        for p in g['parts']:
            if p['name'] in SKIP or g['id']=='shotgun' and p['name']=='Magazine': continue
            V=p['V']+p.get('pivot',(0,0,0)); X=np.c_[W*2+(V[:,2]-mid[2])*k,H*2-(V[:,1]-mid[1])*k]
            for f in p['F']:
                if p['N'][f].mean(0)[0]<.02: continue
                d=V[f,0].mean(); lum=.62+.38*np.clip(p['N'][f].mean(0)@np.array([.62,.74,.25]),0,1); q=X[f]; m=np.zeros_like(shade,np.uint8); cv2.fillConvexPoly(m,np.round(q*16).astype(np.int32),1,lineType=8,shift=4); x0,y0=np.maximum(np.floor(q.min(0)).astype(int)-1,0); x1,y1=np.ceil(q.max(0)).astype(int)+2; s=(slice(y0,y1),slice(x0,x1)); b=(m[s]>0)&(d>zb[s]); zb[s][b]=d; shade[s][b]=lum
        a=(shade>0).astype(np.float32); sh=np.where(a>0,shade,0); al=cv2.resize(a,(W,H),interpolation=cv2.INTER_AREA); c=cv2.resize(sh,(W,H),interpolation=cv2.INTER_AREA)/np.maximum(al,1e-3); im=np.dstack([np.full((H,W),255.)]*3+[np.clip(al*c,0,1)*255]).astype(np.uint8); cv2.imwrite(HERE+f"/export/icon_{g['id']}.png",im)
def main(quick=False):
    os.makedirs(HERE+'/export',exist_ok=True); G=[f() for f,_ in guns.ALL]; k=kit.pack([i for g in G for i in g.isles],S); print('islands',sum(len(g.isles) for g in G),'pixels per metre',{g.id:int(k*g.scale) for g in G})
    out=export(G)
    if not quick: textures(G,[p for _,p in guns.ALL]); icons(out); effects()
def effects():
    import fx; fx.main(HERE+'/export/')
if __name__=='__main__': main('quick' in sys.argv)
