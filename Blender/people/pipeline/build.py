"""Turns a full-detail Person into game data: three LODs, one 1024 atlas, 2 bone weights, vertex colour = tint mask."""
import numpy as np, numba as nb, cv2, sys, struct, json, os, time
sys.path.insert(0,'/home/claude/work/life/src')
import bpy, rast
from rast import _fill
from people import *
from scipy.spatial import cKDTree
import scipy.sparse as sp, scipy.sparse.csgraph as cg
ATLAS=1024
@nb.njit(cache=True,fastmath=True)
def _ids(P,Z,F,S,fid,zb):
    for f in range(F.shape[0]):
        a,b,c=F[f]; x0,y0,x1,y1,x2,y2=P[a,0],P[a,1],P[b,0],P[b,1],P[c,0],P[c,1]; ar=(x1-x0)*(y2-y0)-(x2-x0)*(y1-y0)
        if abs(ar)<1e-9: continue
        ia=1/ar
        for y in range(max(0,int(min(y0,y1,y2)-.5)),min(S-1,int(max(y0,y1,y2)+.5))+1):
            for x in range(max(0,int(min(x0,x1,x2)-.5)),min(S-1,int(max(x0,x1,x2)+.5))+1):
                w1=((x-x0)*(y2-y0)-(x2-x0)*(y-y0))*ia; w2=((x1-x0)*(y-y0)-(x-x0)*(y1-y0))*ia
                if w1<-1e-6 or w2<-1e-6 or w1+w2>1.000001: continue
                z=Z[a]+(Z[b]-Z[a])*w1+(Z[c]-Z[a])*w2
                if z<zb[y,x]: zb[y,x]=z; fid[y,x]=f
def directions(n):
    i=np.arange(n)+.5; ph=np.arccos(1-2*i/n); th=np.pi*(1+5**.5)*i; return np.c_[np.cos(th)*np.sin(ph),np.cos(ph),np.sin(th)*np.sin(ph)]
def visibility(V,F,two,n=90,S=620):
    """which faces can be seen from outside, and how much open sky each face has"""
    N=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); ar=np.linalg.norm(N,axis=1)+1e-12; N/=ar[:,None]; seen=np.zeros(len(F),bool); got=np.zeros(len(F)); tot=np.zeros(len(F)); c=(V.min(0)+V.max(0))/2; R=np.linalg.norm(V-c,axis=1).max(); Fi=F.astype(np.int64)
    for d in directions(n):
        r=np.cross(d,[0,1,.01]); r/=np.linalg.norm(r); u=np.cross(r,d); q=V-c; P=np.c_[(q@r)/R*.5*S+S/2,(q@u)/R*.5*S+S/2]; Z=-(q@d); fid=np.full((S,S),-1,np.int64); zb=np.full((S,S),1e9); _ids(P,Z,Fi,S,fid,zb)
        cs=N@d; w=np.where(two,np.abs(cs),np.maximum(cs,0))*(1.35+.65*d[1]); cnt=np.bincount(fid[fid>=0],minlength=len(F)); area=ar*.5*np.abs(cs)*(S*.5/R)**2; ok=(cs>.02)|two; vis=np.clip(cnt/np.maximum(area,.6),0,1); seen|=ok&(cnt>0); got+=w*vis; tot+=w
    return seen,got/np.maximum(tot,1e-6)
def grow(F,seen,n):
    v=np.zeros(n,bool); v[F[seen].ravel()]=True; return v[F].any(1)
def islands(FU,n):
    e=np.r_[FU[:,[0,1]],FU[:,[1,2]]]; k,l=cg.connected_components(sp.coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(n,n))); l=l[FU[:,0]]; _,l=np.unique(l,return_inverse=True); return l
def decimate(V,F,UV,FU,mat,target,easy=None):
    """easy: per vertex, 1 = may go first, 0 = keep the detail here"""
    if len(F)<=target: return V,F,UV[FU],mat
    me=bpy.data.meshes.new('m'); me.vertices.add(len(V)); me.vertices.foreach_set('co',V.ravel()); me.loops.add(len(F)*3); me.loops.foreach_set('vertex_index',F.ravel()); me.polygons.add(len(F)); me.polygons.foreach_set('loop_start',np.arange(len(F))*3); me.polygons.foreach_set('material_index',mat)
    uv=me.uv_layers.new(name='u'); me.update(); uv.data.foreach_set('uv',UV[FU].reshape(-1)); me.validate(); ob=bpy.data.objects.new('o',me); bpy.context.collection.objects.link(ob)
    
    if easy is not None:
        g=ob.vertex_groups.new(name='e'); q=np.round(easy*10).astype(int)
        for k in np.unique(q):
            if k>0: g.add(np.where(q==k)[0].tolist(),float(k/10),'REPLACE')
    m=ob.modifiers.new('d','DECIMATE')
    if easy is not None: m.vertex_group='e'; m.vertex_group_factor=.012
    m.decimate_type='COLLAPSE'; m.ratio=target/len(F); m.use_collapse_triangulate=True; dg=bpy.context.evaluated_depsgraph_get(); e=ob.evaluated_get(dg).to_mesh(); e.calc_loop_triangles(); nt=len(e.loop_triangles)
    v=np.empty(len(e.vertices)*3); e.vertices.foreach_get('co',v); lt=np.empty(nt*3,int); e.loop_triangles.foreach_get('loops',lt); lv=np.empty(len(e.loops),int); e.loops.foreach_get('vertex_index',lv); u=np.empty(len(e.loops)*2); e.uv_layers[0].data.foreach_get('uv',u); tp=np.empty(nt,int); e.loop_triangles.foreach_get('polygon_index',tp); mi=np.empty(len(e.polygons),int); e.polygons.foreach_get('material_index',mi)
    ob.evaluated_get(dg).to_mesh_clear(); bpy.data.objects.remove(ob); bpy.data.meshes.remove(me); lt=lt.reshape(-1,3); return v.reshape(-1,3),lv[lt],u.reshape(-1,2)[lt],mi[tp]
class Sky:
    """skyline rectangle packer"""
    def __init__(s,w,h): s.w,s.h=w,h; s.n=[(0,0,w)]
    def add(s,w,h):
        best=None
        for i in range(len(s.n)):
            x=s.n[i][0]
            if x+w>s.w: continue
            y=0;j=i;rest=w
            while rest>0 and j<len(s.n): y=max(y,s.n[j][1]); rest-=s.n[j][2]; j+=1
            if y+h>s.h: continue
            if best is None or y+h<best[0] or (y+h==best[0] and x<best[1]): best=(y+h,x,y)
        if best is None: return None
        _,x,y=best; new=[]
        for a,b,c in s.n:
            if a+c<=x or a>=x+w: new.append((a,b,c)); continue
            if a<x: new.append((a,b,x-a))
            if a+c>x+w: new.append((x+w,b,a+c-x-w))
        new.append((x,y+h,w)); new.sort(); m=[]
        for q in new:
            if m and m[-1][1]==q[1] and m[-1][0]+m[-1][2]==q[0]: m[-1]=(m[-1][0],q[1],m[-1][2]+q[2])
            else: m.append(q)
        s.n=m; return x,y
def pack(items,pad=3):
    """items: [(w,h)] at density 1; finds the largest common scale that fits. returns scale, [(x,y,w,h)]"""
    order=sorted(range(len(items)),key=lambda i:-items[i][1]); lo,hi=5.,20000.; best=None
    for _ in range(30):
        k=(lo*hi)**.5; sk=Sky(ATLAS,ATLAS); out=[None]*len(items); ok=True
        for i in order:
            w,h=[max(3,int(np.ceil(v*k))) for v in items[i]]; p=sk.add(w+2*pad,h+2*pad)
            if p is None: ok=False; break
            out[i]=(p[0]+pad,p[1]+pad,w,h)
        if ok: lo=k; best=(k,out)
        else: hi=k
    return best
HERO={'bolta':(5800,1300,300),'aziza':(6400,1400,300)}
SMALL={'head':(1080,190,44),'arms':(400,64,16),'eyes':(36,8,4),'shoes':(250,56,16),'doppi':(150,48,14),'beard':(130,36,10),'bag':(150,44,12),'strap':(26,10,0),'romol':(420,120,30),'skin':(260,60,16),'belt':(130,30,6),'braids':(260,72,20),'bows':(72,24,8),'lozim':(260,70,20),'shirt':(150,34,8)}
HAIR_T={'short':(430,110,26),'long':(520,140,32),'plait':(900,230,40)}
def budgets(parts,total,lod,hero):
    n=len(parts); b=np.zeros(n,int); free=[]
    for i,q in enumerate(parts):
        nm=q['name']
        if nm in SMALL: b[i]=SMALL[nm][lod]*(1.55 if hero and nm in('head','arms') and lod==0 else 1)
        elif nm=='hair': b[i]=HAIR_T['plait' if len(q['F'])>5300 else 'short' if q['V'][:,1].min()>1.2*q['V'][:,1].max()/1.75 else 'long'][lod]*(1.6 if hero and lod==0 else 1)
        else: free.append(i)
    if free:
        a=np.array([np.linalg.norm(np.cross(parts[i]['V'][parts[i]['F'][:,1]]-parts[i]['V'][parts[i]['F'][:,0]],parts[i]['V'][parts[i]['F'][:,2]]-parts[i]['V'][parts[i]['F'][:,0]]),axis=1).sum() for i in free])**.8
        b[free]=np.maximum(8,(total-b.sum())*a/a.sum()).astype(int)
    return b
def build(s,totals=(3500,1000,250),hero=False,log=True):
    t0=time.time(); parts=[dict(q) for q in s.parts]
    # ---- hidden faces go (seen from 90 directions, plus one ring of neighbours)
    solid=[i for i,q in enumerate(parts)]; V=np.concatenate([q['V'] for q in parts]); o=np.cumsum([0]+[len(q['V']) for q in parts]); F=np.concatenate([q['F']+o[i] for i,q in enumerate(parts)]); two=np.concatenate([np.full(len(q['F']),q['two']) for q in parts]); of=np.cumsum([0]+[len(q['F']) for q in parts])
    seen,sky=visibility(V,F,two); hairpart=[i for i,q in enumerate(parts) if q['alpha']>0]
    if hairpart:       # look again without hair, it has holes
        k=np.ones(len(F),bool); 
        for i in hairpart: k[of[i]:of[i+1]]=False
        s2,_=visibility(V,F[k],two[k],50); w=np.where(k)[0]; seen[w]|=s2
    for i,q in enumerate(parts):
        k=grow(q['F'],seen[of[i]:of[i+1]],len(q['V'])); k=grow(q['F'],k,len(q['V'])); a=np.zeros(len(q['V'])); c=np.zeros(len(q['V'])); sf=sky[of[i]:of[i+1]]
        for j in range(3): np.add.at(a,q['F'][:,j],sf); np.add.at(c,q['F'][:,j],1)
        q['ao']=np.clip(a/np.maximum(c,1),0,1); q['N']=rast.normals(q['V'],q['F']); q['F0'],q['FU0']=q['F'],q['FU']; q['F'],q['FU']=q['F'][k],q['FU'][k]
    parts=[q for q in parts if len(q['F'])>0]
    for q in parts:
        if q['name']=='head':
            near=lambda c,r,k=(1,1,1):np.clip(1.6-np.linalg.norm((q['V']-c)*k,axis=1)/r,0,1); q['easy']=1-np.clip(np.max([near(s.mouth,.0155,(.52,1,.6)),near(s.eyes[0],.017),near(s.eyes[1],.017)],0),0,1)
    # ---- atlas
    items=[];refs=[]
    for i,q in enumerate(parts):
        L=islands(q['FU'],len(q['UV'])); q['isl']=L; th,tw=q['tex'].shape[:2]; e=q['V'][q['F']]; A3=np.linalg.norm(np.cross(e[:,1]-e[:,0],e[:,2]-e[:,0]),axis=1)*.5; u=q['UV'][q['FU']]; Au=np.abs(np.cross(np.dstack([u[:,1]-u[:,0],np.zeros((len(u),1))])[0] if False else np.c_[u[:,1]-u[:,0],np.zeros(len(u))],np.c_[u[:,2]-u[:,0],np.zeros(len(u))])[:,2])*.5
        for l in range(L.max()+1):
            m=L==l; uu=u[m].reshape(-1,2); lo,hi=uu.min(0),uu.max(0); k=np.sqrt(max(A3[m].sum(),1e-8)/max(Au[m].sum(),1e-10))*q['size']; box=(lo[0],lo[1],hi[0],hi[1]); share=None
            for r in refs:
                if r['tex'] is q['tex'] and all(abs(a-b)<.012 for a,b in zip(r['box'],box)): share=r; break
            if share: share['use'].append((i,l)); continue
            refs.append(dict(tex=q['tex'],box=box,use=[(i,l)],alpha=q['alpha'])); items.append(((hi[0]-lo[0])*k,(hi[1]-lo[1])*k))
    k,rects=pack(items); atlas=np.zeros((ATLAS,ATLAS,4),np.float32); cover=np.zeros((ATLAS,ATLAS),np.uint8); xf={}
    for r,(x,y,w,h) in zip(refs,rects):
        u0,v0,u1,v1=r['box']; src=r['tex']; H,W=src.shape[:2]; pd=3; ratio=max(1.,min((u1-u0)*W/w,(v1-v0)*H/h)); im=src
        if ratio>1.3: im=cv2.resize(src,(max(4,int(W/ratio)),max(4,int(H/ratio))),interpolation=cv2.INTER_AREA)
        hh,ww=im.shape[:2]; X,Y=np.meshgrid(np.arange(-pd,w+pd),np.arange(-pd,h+pd)); U=u0+(X+.5)/w*(u1-u0); Vv=v1-(Y+.5)/h*(v1-v0); mx=((U%1)*ww-.5).astype(np.float32); my=(((1-Vv)%1)*hh-.5).astype(np.float32); big=cv2.copyMakeBorder(im,2,2,2,2,cv2.BORDER_WRAP); t=cv2.remap(big,mx+2,my+2,cv2.INTER_LINEAR).astype(np.float32); atlas[y-pd:y+h+pd,x-pd:x+w+pd]=t; cover[y-pd:y+h+pd,x-pd:x+w+pd]=1
        for i,l in r['use']: q=parts[i]; xf[(i,l)]=(w/(u1-u0)/ATLAS,-h/(v1-v0)/ATLAS,x/ATLAS-u0*w/(u1-u0)/ATLAS,(y+h)/ATLAS+v0*h/(v1-v0)/ATLAS)
    def to_atlas(i,l,uv):       # v counted from the top
        a=np.array([xf[(i,j)] for j in range(parts[i]['isl'].max()+1)])[l]; return np.stack([uv[...,0]*a[:,None,0]+a[:,None,2],uv[...,1]*a[:,None,1]+a[:,None,3]],-1)
    # ---- baked occlusion
    ao=np.ones((ATLAS,ATLAS),np.float32); 
    for i,q in enumerate(parts):
        P=to_atlas(i,q['isl'],q['UV'][q['FU']])*ATLAS; val=np.clip(q['ao']*1.25+.06,0,1).astype(np.float64); val=1-(1-val)*{'head':.30,'eyes':0.,'arms':.75}.get(q['name'],1.); _fill(ao,P.astype(np.float64),q['F'].astype(np.int64),val)
    ao=cv2.GaussianBlur(ao,(0,0),1.3); shade=1-(1-ao)*.72; atlas[:,:,:3]*=np.stack([shade,shade**1.04,shade**1.08],2); a8=np.clip(atlas,0,255).astype(np.uint8); a8[cover==0]=(110,100,95,255)
    for r in refs:
        pass
    # ---- LODs
    lods=[]; names={}
    for lod,total in enumerate(totals):
        vs=[];fs=[];us=[];ns=[];ws=[];cs=[];ps=[];n=0; B=budgets(parts,total,lod,hero)
        if lod==2:
            # everything as one mesh, starting from LOD1
            a=lods[1]; m1=a['part']; ok=~np.isin(m1,[i for i,q in enumerate(parts) if q['name'] in('eyes','strap','belt')]); pts,back=np.unique(np.round(a['V']*1e5).astype(np.int64),axis=0,return_inverse=True); back=back.ravel(); vv=np.zeros((len(pts),3)); vv[back]=a['V']; f1=back[a['F'][ok]]; good=(f1[:,0]!=f1[:,1])&(f1[:,1]!=f1[:,2])&(f1[:,0]!=f1[:,2]); f1=f1[good]; uv1=a['UV'][a['F'][ok]][good]; v,f,uv,mat=decimate(vv,f1,uv1.reshape(-1,2),np.arange(len(f1)*3).reshape(-1,3),m1[ok][good],total)
            d,j=cKDTree(a['V']).query(v,k=1); Wd=np.zeros((len(a['V']),len(BONES))); np.put_along_axis(Wd,a['B'],a['W'],1); W=Wd[j]; N=a['N'][j]
            for m in np.unique(mat):
                q=parts[m]; g=f[mat==m]; auv=uv[mat==m]; key=np.c_[g.ravel(),np.round(auv.reshape(-1,2)*8192).astype(int)]; _,ft,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); vi=g.ravel()[ft]; c=np.zeros((len(vi),4)); c[:,3]=1
                if q['mask']: c[:,q['mask']-1]=1
                vs.append(v[vi]);ns.append(N[vi]);us.append(auv.reshape(-1,2)[ft]);ws.append(W[vi]);cs.append(c);fs.append(inv.reshape(-1,3)+n);n+=len(vi); ps.append(np.full(len(g),m))
        for i,q in enumerate(parts):
            if B[i]<=0 or lod==2: continue
            used=np.unique(q['F']); mp=-np.ones(len(q['V']),int); mp[used]=np.arange(len(used)); v,f,uv,mat=decimate(q['V'][used],mp[q['F']],q['UV'],q['FU'],q['isl'],int(B[i]),q['easy'][used] if 'easy' in q else None)
            if len(f)==0: continue
            d,j=cKDTree(q['V'][used]).query(v,k=3); w=1/(d+1e-5); w/=w.sum(1,keepdims=True); W=(q['W'][used][j]*w[:,:,None]).sum(1); N=(q['N'][used][j]*w[:,:,None]).sum(1); N/=np.linalg.norm(N,axis=1,keepdims=True)+1e-9; auv=to_atlas(i,mat,uv)
            key=np.c_[f.ravel(),np.round(auv.reshape(-1,2)*8192).astype(int)]; _,first,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); vi=f.ravel()[first]; c=np.zeros((len(vi),4)); c[:,3]=1
            if q['mask']: c[:,q['mask']-1]=1
            vs.append(v[vi]);ns.append(N[vi]);us.append(auv.reshape(-1,2)[first]);ws.append(W[vi]);cs.append(c);fs.append(inv.reshape(-1,3)+n);n+=len(vi); ps.append(np.full(len(f),i)); names[i]=q['name']
        V,Nn,U,W,Cc,F=[np.concatenate(x) for x in(vs,ns,us,ws,cs,fs)]; o=np.argsort(-W,1)[:,:2]; w2=np.take_along_axis(W,o,1); w2/=w2.sum(1,keepdims=True); lods.append(dict(V=V,N=Nn,UV=U,C=Cc,B=o,W=w2,F=F,part=np.concatenate(ps),names=dict(names)))
    if log: print(s.id,'tris',[len(l['F']) for l in lods],'verts',[len(l['V']) for l in lods],'visible',sum(len(q['F']) for q in parts),'of',sum(len(q['F']) for q in s.parts),f'atlas scale {k:.2f}, {time.time()-t0:.1f}s',flush=True)
    return lods,a8,s.J
def skinned(l,J,R=None,P=None):
    """R: bone rotations (23,3,3) in model space, P: bone heads after posing"""
    if R is None: return l['V']
    out=0
    for k in range(2): b=l['B'][:,k]; out=out+l['W'][:,k:k+1]*(np.einsum('nij,nj->ni',R[b],l['V']-J[b])+P[b])
    return out
def tinted(a8,l,id): return a8
def view_lod(v,l,a8,id,T,V=None,alpha=.42):
    top,bot=TINT.get(id,((205,)*3,(205,)*3)); hc=HAIRC.get(id,(66,52,45)); col=np.array([(1,1,1),np.array(top)/205.,np.array(bot)/195.,np.array(hc)/165.]); m=np.where(l['C'][:,:3].max(1)>.5,l['C'][:,:3].argmax(1)+1,0); fm=m[l['F'][:,0]]; X=l['V'] if V is None else V; N=l['N'] if V is None else rast.normals(X,l['F'])
    for k in range(4):
        f=l['F'][fm==k]
        if len(f): v.draw(T(X),f,np.c_[l['UV'][:,0],1-l['UV'][:,1]],f,a8,alpha if k==3 else 0,True,col[k],N=(T(N)-T(np.zeros(3))))
def cast_all(names=None,save='/home/claude/work/life/cast'):
    import people,pickle; os.makedirs(save,exist_ok=True); out={}
    for f in people.CAST:
        n=f.__name__
        if names and n not in names: continue
        s=f(); lods,a8,J=build(s,HERO.get(n,(3500,1000,250)),n in HERO); pickle.dump(dict(id=n,lods=lods,J=J,height=s.height,eye=np.mean(s.eyes,0),parts=[q['name'] for q in s.parts]),open(f'{save}/{n}.pkl','wb')); cv2.imwrite(f'{save}/{n}.png',a8[:,:,[2,1,0,3]]); out[n]=(lods,a8,J)
    return out
def faces(out,file,w=300,h=300):
    A=[]
    for n,(lods,a8,J) in out.items():
        y=J[4][1]; row=[]
        for eye in((.55,y+.10,1.35),(-1.0,y+.12,-1.0)): v=rast.View(w,h,eye,(0,y+.06,.03),13.5); view_lod(v,lods[0],a8,n,lambda q:q); row.append(v.out())
        A.append(np.hstack(row))
    k=4; rows=[np.hstack((A[i:i+k]+[np.full_like(A[0],150)]*k)[:k]) for i in range(0,len(A),k)]; cv2.imwrite(file,np.vstack(rows)[:,:,::-1],[1,88])
def lineup(out,file,lod=0,w=250,h=520,yaw=(.45,3.55)):
    A=[]
    for n,(lods,a8,J) in out.items():
        row=[]
        for a in yaw: v=rast.View(w,h,(0,1.0,7.4),(0,.92,0),15.2); ca,sa=np.cos(a),np.sin(a); R=np.array([[ca,0,sa],[0,1,0],[-sa,0,ca]]); view_lod(v,lods[lod],a8,n,lambda q:q@R.T); row.append(v.out())
        A.append(np.hstack(row))
    k=5; rows=[np.hstack((A[i:i+k]+[np.full_like(A[0],150)]*k)[:k]) for i in range(0,len(A),k)]; cv2.imwrite(file,np.vstack(rows)[:,:,::-1],[1,88])
if __name__=='__main__':
    o=cast_all(sys.argv[1].split(',') if len(sys.argv)>1 and sys.argv[1]!='all' else None); lineup(o,'/tmp/lineup.jpg'); faces(o,'/tmp/faces0.jpg')
