"""Makes the levels of a car that are seen from some distance (1 from 11 m, 2 from 34 m, 3 from 85 m) anew from its near model.
   python3 levels.py [--far] <Assets> <id> [<id> ...]      changes Body_LOD1..3 and Door_LOD1 in Cars/Models/<id>.fbx and the pictures <id>_albedo.png / <id>_mask.png
                                                           --far: only levels 2 and 3
Run it after doors.py, strip.py, parts.py and mirrors.py, before far.py, which adds the wheels.
What nobody sees from outside goes, the windows become dark glossy paint.
Level 1: the simplifier of meshoptimizer takes the triangles away that change the picture least. Colours, lamps and breakable parts stay as they are: a triangle never mixes two of them.
Levels 2 and 3: a simple closed shape that wears pictures of the near model (views.py); only the mirrors are made simpler by themselves."""
import bpy,bmesh,sys,os,json,math,numpy as np
from PIL import Image,ImageDraw
from scipy import ndimage as nd
from mathutils import Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from doors import U,read,write,join
import fbx,views,meshopt as mo
from far import place,middle
BUDGET=dict(body1=5400,door1=700); FAR={2:(1500,.02),3:(560,.04)}; MIRRORS={2:(120,.014),3:(40,.03)}          # triangles, metres over which normals are smoothed; for the mirrors the grid
WINDOW=((20,24,27),(0,0,255,232))                       # colour and mask (paint, metal, shade, gloss) of windows seen from outside
def back(P): return np.stack([-P[...,0],-P[...,2],P[...,1]],-1)
def tree(P): return BVHTree.FromPolygons([tuple(p) for p in P.reshape(-1,3)],[(3*k,3*k+1,3*k+2) for k in range(len(P))])
def drawn(P):
    """which way each triangle is drawn (length = twice its size). The phone goes by the order of the corners, whatever the normals say; in Unity's axes that is the other way round"""
    return -np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0])
def visible(P,F,grid=(150,62)):
    """which triangles are seen from outside, F = direction each one looks. Backs are not drawn, so rays go through them."""
    t=tree(P); q=P.reshape(-1,3); lo,hi=q.min(0),q.max(0); mid=(lo+hi)/2; seen=np.zeros(len(P),bool); dirs=[(a,e) for e in(1,14,32,60) for a in range(0,360,20)]+[(0,89)]
    for a,e in dirs:
        a,e=math.radians(a),math.radians(e); d=np.array([math.cos(e)*math.sin(a),math.sin(e),math.cos(e)*math.cos(a)]); r=np.cross((0,1,0),d); r/=np.linalg.norm(r); u=np.cross(d,r); c=q-mid; w,h=abs(c@r).max()*1.01,abs(c@u).max()*1.01; D=Vector(-d)
        nx=max(8,int(grid[0]*w/2.4)); ny=max(8,int(grid[1]*h/.8))
        for x in np.linspace(-w,w,nx):
            for y in np.linspace(-h,h,ny):
                o=mid+d*6+r*x+u*y
                for _ in range(5):
                    b=t.ray_cast(Vector(o),D,14)
                    if b[0] is None: break
                    if F[b[2]]@d>0: seen[b[2]]=True; break
                    o=np.array(b[0])-d*8e-4
    # small ones between the rays: is there a way out from their middle?
    c=P.mean(1); L=np.linalg.norm(F,axis=1); 
    for k in np.flatnonzero(~seen&(L>1e-9)):
        n=F[k]/L[k]; s=np.cross(n,(0,1,0) if abs(n[1])<.9 else (1,0,0)); s/=np.linalg.norm(s); v=np.cross(n,s)
        for m in(n,n+s*.9,n-s*.9,n+v*.9,n-v*.9,n*.5+s,n*.5-s,n*.5+v,n*.5-v):
            m=m/np.linalg.norm(m)
            if m[1]<-.25: continue                                                       # nobody looks from below
            o=c[k]+n*8e-4; out=False
            for _ in range(5):
                b=t.ray_cast(Vector(o),Vector(m),14)
                if b[0] is None: out=True; break
                if F[b[2]]@m>0: break                                                     # somebody out there sees the front of this one instead
                o=np.array(b[0])+m*8e-4
            if out: seen[k]=True; break
    return seen
def share(P,F):
    """how much of each triangle can be seen from somewhere outside (0 to 1). The dark sheets behind doors and lids are only seen through the gaps: nearly 0"""
    t=tree(P); L=np.maximum(np.linalg.norm(F,axis=1),1e-12); r=np.ones(len(P)); rng=np.random.default_rng(3)
    for k in range(len(P)):
        n=F[k]/L[k]; s=np.cross(n,(0,1,0) if abs(n[1])<.9 else (1,0,0)); s/=np.linalg.norm(s); v=np.cross(n,s); m_=int(np.clip(L[k]/2/.0012,6,40)); q=rng.random((m_,2)); q[q.sum(1)>1]=1-q[q.sum(1)>1]; free=0
        for x in P[k][0]+q[:,:1]*(P[k][1]-P[k][0])+q[:,1:]*(P[k][2]-P[k][0]):
            for m in(n,n+s*.7,n-s*.7,n+v*.7,n-v*.7):
                m=m/np.linalg.norm(m); o=x+n*8e-4; out=False
                for _ in range(6):
                    b=t.ray_cast(Vector(o),Vector(m),14)
                    if b[0] is None: out=True; break
                    if F[b[2]]@m>0: break
                    o=np.array(b[0])+m*8e-4
                if out: free+=1; break
        r[k]=free/m_
    return r
def needles(X,least=1e-4):
    """without the triangles that are no more than a line: nobody sees them, and their normals break when the file is written"""
    P=X[0]; h=np.linalg.norm(np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]),axis=1)/np.maximum(np.linalg.norm(P-np.roll(P,1,1),axis=2).max(1),1e-12); return tuple(q[h>least] for q in X)
def weld(X,grain=2e-4):
    """soup (Unity axes) to vertices: one for each place, colour cell, lamp code and part, normals and shade averaged where they nearly agree"""
    P,N,T,C=X; n=len(P); p=np.round(P.reshape(-1,3)/grain).astype(np.int64); _,pos=np.unique(p,axis=0,return_inverse=True); code=np.floor(C[...,2:]*255/16+1e-3).astype(int).reshape(-1,2); t=np.round(T.reshape(-1,2)*1024/2).astype(int); nq=np.round(N.reshape(-1,3)*2.2).astype(int)
    key=np.concatenate([pos.reshape(-1,1),code,t,nq],1); _,first,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); inv=inv.reshape(-1)
    k=len(first); add=lambda a: np.stack([np.bincount(inv,a[:,j],k) for j in range(a.shape[1])],1)/np.bincount(inv,minlength=k)[:,None]
    V=P.reshape(-1,3)[np.unique(pos,return_index=True)[1]][pos[first]]; Q=add(N.reshape(-1,3)); Q/=np.maximum(np.linalg.norm(Q,axis=1,keepdims=True),1e-9); S=add(C.reshape(-1,4)[:,:2]); F=inv.reshape(-1,3); ok=(pos[first][F][:,[0,1,2]]!=pos[first][F][:,[1,2,0]]).all(1)
    looks_=np.unique(np.concatenate([pos.reshape(-1,1),code,t],1),axis=0)[:,0]; border=np.bincount(looks_,minlength=pos.max()+1)>1                 # places where two colours, lamps or parts meet: that line has to stay
    return dict(L=np.where(border[pos[first]],2,0).astype(np.uint8),P=V,N=Q,T=T.reshape(-1,2)[first],S=S,B=C.reshape(-1,4)[first][:,2:],F=F[ok])
def tidy(P,N,T,C):
    """takes needles and doubled sheets away and mends corner normals that look away from their triangle (a normal of no length would be a white ball on the phone)"""
    f=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); a=np.linalg.norm(f,axis=1); h=a/np.maximum(np.linalg.norm(P-np.roll(P,1,1),axis=2).max(1),1e-9); ok=h>4e-4; P,N,T,C,f,a=(q[ok] for q in(P,N,T,C,f,a)); f/=a[:,None]
    f=-f                                                                                    # in Unity's axes the corners run the other way round
    k=np.sort(np.unique(np.round(P.reshape(-1,3)*1e4).astype(np.int64),axis=0,return_inverse=True)[1].reshape(-1,3),1); good=(f[:,None]*N).sum(2).mean(1); o=np.lexsort((-good,k[:,2],k[:,1],k[:,0])); same=np.r_[False,(k[o][1:]==k[o][:-1]).all(1)]; keep=np.ones(len(P),bool); keep[o[same]]=False; P,N,T,C,f=(q[keep] for q in(P,N,T,C,f))
    l=np.linalg.norm(N,axis=2,keepdims=True); N=np.where(l<.5,f[:,None],N/np.maximum(l,1e-9)); d=(N*f[:,None]).sum(2,keepdims=True); N=np.where(d<.25,N+f[:,None]*(.6-d),N); N/=np.linalg.norm(N,axis=2,keepdims=True); return P,N,T,C
def shades(X,V,I,S):
    """shade of every corner of the simpler shape: what the near model has around it in the triangles that meet there, the large ones count most. One dark point at a gap would darken half a door"""
    P,N,_,C=X; t=tree(P); F=drawn(P); F/=np.maximum(np.linalg.norm(F,axis=1,keepdims=True),1e-12); G=drawn(V[I]); a=np.linalg.norm(G,axis=1); G/=np.maximum(a[:,None],1e-12); sum_,w=np.zeros(len(V)),np.zeros(len(V))
    for u in((.80,.10,.10),(.62,.28,.10),(.62,.10,.28),(.44,.28,.28)):
        for j in range(3):
            x=u[0]*V[I[:,j]]+u[1]*V[I[:,(j+1)%3]]+u[2]*V[I[:,(j+2)%3]]
            for k in range(len(I)):
                h=t.find_nearest(Vector(x[k]),.05)
                if h[0] is None or F[h[2]]@G[k]<.5: continue
                q=P[h[2]]; e,f,g=q[1]-q[0],q[2]-q[0],np.array(h[0])-q[0]; d00,d01,d11,d20,d21=e@e,e@f,f@f,g@e,g@f; d=d00*d11-d01*d01
                if d<1e-16: continue
                b=(d11*d20-d01*d21)/d; c=(d00*d21-d01*d20)/d; v=C[h[2],0,0]*(1-b-c)+C[h[2],1,0]*b+C[h[2],2,0]*c; i=I[k,j]; sum_[i]+=a[k]*v; w[i]+=a[k]
    return np.where(w>0,sum_/np.maximum(w,1e-12),S)
def thin(X,want,normal=.10,shade=.02,glow=.05,error=.06,options=mo.PRUNE|mo.PERMISSIVE):
    """about want triangles that look like X, each with the colour it had"""
    if len(X[0])<=want: return X,0.
    M=weld(X); b=M['B'][:,:1]*255; A=np.concatenate([M['N'],M['S'][:,:1],M['T'],np.where(b>=16,b%16/15,0.)],1); I,e=mo.simplify(M['P'],M['F'],want,A,[normal]*3+[shade]+[.8,.8,glow],lock=M['L'],error=error,options=options); S=M['S'].copy(); S[:,0]=shades(X,M['P'],I,S[:,0]); C=np.concatenate([S,M['B']],1); return tidy(M['P'][I],M['N'][I],M['T'][I],C[I]),e
def coarse(X,want,look,grain=.014,normal=.05,colour=.10,error=.25,reach=.09):
    """much simpler: gaps between the panels close, the shape becomes one piece, then every triangle asks the near model for its colour. look = colour of each near triangle"""
    P,N,T,C=X; p=np.round(P.reshape(-1,3)/grain).astype(np.int64); _,g=np.unique(p,axis=0,return_inverse=True); g=g.reshape(-1); n=g.max()+1; cnt=np.bincount(g,minlength=n)[:,None]; mean=np.stack([np.bincount(g,P.reshape(-1,3)[:,j],n) for j in range(3)],1)/cnt; F=g.reshape(-1,3); ok=(F!=np.roll(F,1,1)).all(1); F,N1,look1=F[ok],N[ok],look[ok]
    # one point for each place, colour and direction
    key=np.concatenate([F.reshape(-1,1),np.repeat(np.round(look1*6),3,0),np.round(N1.reshape(-1,3)*1.4)],1); _,first,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); inv=inv.reshape(-1); m=len(first); Q=np.stack([np.bincount(inv,N1.reshape(-1,3)[:,j],m) for j in range(3)],1); Q/=np.maximum(np.linalg.norm(Q,axis=1,keepdims=True),1e-9); V=mean[F.reshape(-1)[first]]; L=np.repeat(look1,3,0)[first]
    I,e=mo.simplify(V,inv.reshape(-1,3),want,np.concatenate([Q,L],1),[normal]*3+[colour]*3,error=error,options=mo.PRUNE|mo.PERMISSIVE); R=V[I]; f=np.cross(R[:,1]-R[:,0],R[:,2]-R[:,0]); a=np.linalg.norm(f,axis=1); ok=a>1e-7; I,R,f=I[ok],R[ok],-f[ok]/a[ok][:,None]
    t=tree(P); W=np.array([(1/3,1/3,1/3),(.6,.2,.2),(.2,.6,.2),(.2,.2,.6),(.45,.45,.1),(.1,.45,.45),(.45,.1,.45)]); TT=np.zeros((len(R),3,2)); CC=np.zeros((len(R),3,4)); F0=drawn(P); F0/=np.maximum(np.linalg.norm(F0,axis=1,keepdims=True),1e-12); code=np.floor(C[:,0,2:]*255/16+1e-3).astype(int); cell=np.floor(T.mean(1)*1024/8).astype(int); NN=Q[I]
    for k in range(len(R)):
        vote={}; part={}; S=[]
        for x in W@R[k]:
            h=t.ray_cast(Vector(x+f[k]*reach),Vector(-f[k]),reach+.06); j=h[2] if h[0] is not None and F0[h[2]]@f[k]>0 else None          # what lies on top there
            if j is None:
                hit=None
                for h in t.find_nearest_range(Vector(x),.05):
                    d=h[3]+.03*(1-F0[h[2]]@f[k])
                    if hit is None or d<hit[0]: hit=(d,h[2])
                j=hit[1] if hit else t.find_nearest(Vector(x))[2]
            key=(cell[j][0],cell[j][1],code[j][0]); vote[key]=vote.get(key,0)+(1.3 if code[j][0] else 1.); p_=code[j][1] or 15; part[p_]=part.get(p_,0)+1; S.append((key,j))
        b=max(vote,key=vote.get); j=[j for key,j in S if key==b]; TT[k]=T[j[0]].mean(0); CC[k,:,0]=max(.3,np.mean([C[q][:,0].mean() for _,q in S])); CC[k,:,1]=np.mean([C[q][:,1].mean() for _,q in S]); CC[k,:,2]=C[j[0]][0,2]; CC[k,:,3]=(max(part,key=part.get)*16+8)/255
    return tidy(R,NN,TT,CC),e
def dark(pa,pm,used):
    """a colour cell for the windows: one that no triangle uses. Returns its place."""
    A,M=np.array(Image.open(pa).convert('RGB')),np.array(Image.open(pm).convert('RGBA'))
    same=[k for k in range(32) if (A[1008,k*32+16]==WINDOW[0]).all() and (M[1008,k*32+16]==WINDOW[1]).all()]; k=same[0] if same else [k for k in range(31,-1,-1) if k not in used][0]
    if not same: A[992:1024,k*32:k*32+32]=WINDOW[0]; M[992:1024,k*32:k*32+32]=WINDOW[1]; Image.fromarray(A).save(pa,optimize=True); Image.fromarray(M).save(pm,optimize=True)
    return np.array([(k*32+16)/1024,16/1024])
def car(f):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); O=bpy.data.objects; J=json.load(open(f[:-3]+'json')); pv=J['doorPivot']
    for n in('Door_LOD0','Door_LOD1','DoorGlass'):
        if n in O and O[n].location.length<1e-4: O[n].location=(-pv['x'],-pv['z'],pv['y'])
    bpy.context.view_layer.update(); return O,J
u=lambda X:(U(X[0]),U(X[1]),X[2],X[3])
w=lambda X:(back(X[0]),back(X[1]),X[2],X[3])
def near(O,f):
    """everything that is seen from outside, windows dark: body, door (Unity axes)"""
    B,D,G,H=(u(read(O[n])) for n in('Body_LOD0','Door_LOD0','Glass','DoorGlass')); cells={int(a) for q in(B,D) for a in np.unique(np.floor(q[2][...,0][q[2][...,1]<1/32]*32))}; t=dark(f[:-4]+'_albedo.png',f[:-4]+'_mask.png',cells); r=[]
    q=G[0].reshape(-1,3); mid=(q.min(0)+q.max(0))/2; mid[1]=q[:,1].min()
    for a,g in((B,G),(D,H)):
        g=tuple(q.copy() for q in g); away=(drawn(g[0])*(g[0].mean(1)-mid)).sum(1)<0                    # panes that look inwards would be holes: only the glass of the near model shows both sides
        for q in g: q[away]=q[away][:,::-1]
        g[1][((g[1].mean(1)*drawn(g[0])).sum(1)<0)]*=-1
        part=np.floor(a[3][:,0,3]*255/16+1e-3).astype(int); a=tuple(q[part!=14] for q in a)        # not the engine bay
        C=g[3].copy(); C[...,0]=1.; C[...,1]=.2; C[...,2]=8/255; r.append(join(a,(g[0],g[1],np.tile(t,g[2].shape[:2]+(1,)),C)))
    A=join(*r); F=drawn(A[0]); seen=visible(A[0],F); n=len(r[0][0]); first=np.arange(len(seen))[seen]<n; A=tuple(q[seen] for q in A); F=F[seen]; open_=share(A[0],F)
    # sheets that only show through the gaps: a little deeper for level 1, not there at all for the coarse ones (or they come through the skin when it gets simpler)
    l=np.linalg.norm(F,axis=1); deep=(open_<.05)&(l/2>.004); t2=tree(A[0])
    for k in np.flatnonzero(deep):                                                               # only those that lie right behind a skin
        n_=F[k]/l[k]; close=0
        for x in np.array([(1/3,1/3,1/3),(.7,.15,.15),(.15,.7,.15),(.15,.15,.7),(.45,.45,.1),(.1,.45,.45),(.45,.1,.45)])@A[0][k]:
            o=x+n_*5e-4
            for _ in range(4):
                b=t2.ray_cast(Vector(o),Vector(n_),.03)
                if b[0] is None: break
                if F[b[2]]@n_>0: close+=1; break
                o=np.array(b[0])+n_*5e-4
        deep[k]=close>=2
    A[0][deep]-=(F[deep]/l[deep][:,None]*.03)[:,None]; keep=open_>=.35
    return tuple(q[first] for q in A),tuple(q[~first] for q in A),(len(seen),int(seen.sum()),int((~keep).sum()),int(deep.sum())),keep
def core(O,f,inside,want=70):
    """a dark simple body in the cabin, this far inside of the windows: what opens a little between the windows and the panels when the shape gets simpler looks like dark glass then, not like the sky"""
    q=np.concatenate([u(read(O[n]))[0].reshape(-1,3) for n in('Glass','DoorGlass')]); lo,hi=q.min(0),q.max(0); mid=(lo+hi)/2; b=bmesh.new(); [b.verts.new(p) for p in np.unique(np.round(q,3),axis=0)]; bmesh.ops.convex_hull(b,input=list(b.verts)); bmesh.ops.triangulate(b,faces=list(b.faces)); b.verts.index_update()
    V=np.array([v.co[:] for v in b.verts]); I=np.array([[v.index for v in t.verts] for t in b.faces]); b.free(); I,_=mo.simplify(V,I,want,error=.2); P=mid+(V[I]-mid)*np.maximum(.3,1-inside/((hi-lo)/2)); h=(V[I][...,1]-lo[1])/(hi[1]-lo[1]); P[...,1]=lo[1]-.05+h*(hi[1]-lo[1]+.05-inside); F=drawn(P);        # downwards and inwards: a slanting windscreen would let a corner through if it went up
    a=(F*(P.mean(1)-mid)).sum(1)<0; P[a]=P[a][:,::-1]; F=drawn(P); F/=np.maximum(np.linalg.norm(F,axis=1,keepdims=True),1e-9)
    t=dark(f[:-4]+'_albedo.png',f[:-4]+'_mask.png',()); n=len(P); C=np.tile(np.array([.4,.1,8/255,248/255]),(n,3,1)); return P,np.repeat(F[:,None],3,1),np.tile(t,(n,3,1)),C
def looks(X,f):
    """colour of every triangle as it is seen, paint = light grey"""
    A,M=np.array(Image.open(f[:-4]+'_albedo.png').convert('RGB'))/255.,np.array(Image.open(f[:-4]+'_mask.png').convert('RGBA'))/255.; H,W=A.shape[:2]; c=X[2].mean(1); x,y=np.clip((c[:,0]*W).astype(int),0,W-1),np.clip(((1-c[:,1])*H).astype(int),0,H-1); a,m=A[y,x],M[y,x]; return np.where(m[:,:1]>.5,.78,a)*np.maximum(.35,X[3][...,0].mean(1))[:,None]
def taken(O):
    """the pixels of the car's picture that something else uses: near model, level 1, wheels, number plates, plain colours"""
    m=Image.new('L',(1024,1024),0); d=ImageDraw.Draw(m)
    for o in O:
        if o.type!='MESH' or not o.data.uv_layers or o.name in('Body_LOD2','Body_LOD3'): continue
        T=read(o)[2]*1024; [d.polygon([tuple(v) for v in q],fill=1,outline=1) for q in np.stack([T[...,0],1024-T[...,1]],-1)]
    x0,y0,x1,y1=place(O); m=np.array(m)>0; m[:180]=True; m[984:]=True; m[y0-6:y1+6,x0-6:x1+6]=True; return nd.binary_dilation(m,iterations=2)
def main(A,ids,far=False):
    for i in ids:
        f=A+'/Cars/Models/'+i+'.fbx'; O,J=car(f)
        if not far:
            for n in('Body_LOD0','Door_LOD0'): write(O[n],w(needles(u(read(O[n])))),True)
        B,D,s,keep=near(O,f); say=['LEVELS',i,'seen',s[1],'of',s[0],'hardly',s[2],'sheets',s[3]]
        if not far:
            X=u(read(O['Body_LOD0'])); q_=np.floor(X[3][:,0,3]*255/16+1e-3).astype(int)==14; engine=tuple(q[q_] for q in X); b1,e1=thin(B,BUDGET['body1']); d1,_=thin(D,BUDGET['door1']); write(O['Body_LOD1'],w(join(b1,engine,core(O,f,.06))),True); write(O['Door_LOD1'],w(d1),True); say+=['level 1',len(b1[0]),'+',len(d1[0]),'off mm',round(e1*1000,1)]
        X=join(B,D); part=views.codes(X[3])[1]; m=(part==7)|(part==8); Y=tuple(q[m&keep] for q in X); look=looks(Y,f) if m.any() else None; pic=[f[:-4]+'_albedo.png',f[:-4]+'_mask.png']; r,al,ma,scale=views.make(tuple(q[~m] for q in X),taken(O),np.array(Image.open(pic[0]).convert('RGB')),np.array(Image.open(pic[1]).convert('RGBA')),FAR,[middle(U(read(O[f'Wheel_{k}_LOD0'])[0])) for k in('FL','FR','RL','RR')]); Image.fromarray(al).save(pic[0],optimize=True); Image.fromarray(ma).save(pic[1],optimize=True)
        for l,(skin,dark_,text) in r.items(): both=[tidy(*skin),dark_]+([coarse(Y,MIRRORS[l][0],look,grain=MIRRORS[l][1])[0]] if m.any() else []); write(O[f'Body_LOD{l}'],w(join(*both)),True); say+=[f'| level {l}:',text,'mirrors',len(both[2][0]) if m.any() else 0]
        fbx.save(f); J['levels']=2; J['tris'].update({n:len(O[n].data.polygons) for n in('Body_LOD1','Door_LOD1','Body_LOD2','Body_LOD3')}); json.dump(J,open(f[:-3]+'json','w')); print(*say,'| pictures',scale,'pixels a metre',flush=True)
if __name__=='__main__': a=[x for x in sys.argv[1:] if x!='--far']; main(a[0],a[1:],'--far' in sys.argv)
