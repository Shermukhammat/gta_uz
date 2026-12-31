"""Makes the levels of a car that are seen from some distance: wheels with a picture instead of torn triangles, and a closed far body.
   python3 far.py <Assets> <id> [<id> ...]      changes Cars/Models/<id>.fbx (Wheel_*_LOD1, Body_LOD2, Body_LOD3), <id>_albedo.png, <id>_mask.png
   python3 far.py --wheels <Assets> <id>...     only gives the simple wheels an inner side
Run it last, after doors.py and strip.py. Level 1 is seen from 11 m, 2 from 34 m, 3 from 85 m."""
import bpy,bmesh,sys,os,json,math,numpy as np
from PIL import Image,ImageFilter
from mathutils import Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from doors import U,read,write,join
import fbx
BOX=(640,480,960,800)                                   # place of the wheel in the pictures, empty in all cars
def back(P): return np.stack([-P[...,0],-P[...,2],P[...,1]],-1)          # Unity axes to Blender axes (U is the other way)
def tree(P): return BVHTree.FromPolygons([tuple(p) for p in P.reshape(-1,3)],[(3*k,3*k+1,3*k+2) for k in range(len(P))])
def bary(p,t):
    a,b,c=t;v0,v1,v2=b-a,c-a,p-a;d00,d01,d11,d20,d21=v0@v0,v0@v1,v1@v1,v2@v0,v2@v1;q=d00*d11-d01*d01
    if abs(q)<1e-14: return np.array([1.,0,0])
    v,w=(d11*d20-d01*d21)/q,(d00*d21-d01*d20)/q;return np.clip([1-v-w,v,w],0,1)
def middle(P):
    q=P.reshape(-1,3);lo,hi=q.min(0),q.max(0);return (lo+hi)/2,max(hi[1]-lo[1],hi[2]-lo[2])/2
def picture(X,A,M):
    """the wheel as seen from outside, colour with the shade of its gaps, and how far each ring stands out"""
    P=U(X[0]);c,R=middle(P);s=1. if c[0]>0 else -1.;t=tree(P);n=BOX[2]-BOX[0];al=np.zeros((n,n,3));ma=np.zeros((n,n,4));dep=np.full((n,n),-9.);H,W=A.shape[:2]
    for j in range(n):
        for i in range(n):
            u,v=(i+.5)/n*2-1,1-(j+.5)/n*2;h=t.ray_cast(Vector((c[0]+s*.6,c[1]+v*R*1.01,c[2]+s*u*R*1.01)),Vector((-s,0,0)),1.2)
            if h[0] is None: al[j,i]=(9,9,10);continue
            k=h[2];b=bary(np.array(h[0]),P[k]);T=b@X[2][k];C=b@X[3][k];x,y=int(np.clip(T[0]*W,0,W-1)),int(np.clip((1-T[1])*H,0,H-1));ao=min(1,.16+C[0]*.95);al[j,i]=A[y,x,:3]*ao;ma[j,i]=M[y,x]*(1,ao,1,.35+.65*ao);dep[j,i]=s*(h[0][0]-c[0])
    g=np.arange(n);yy,xx=np.meshgrid(g,g,indexing='ij');rr=np.hypot((xx+.5)/n*2-1,(yy+.5)/n*2-1)*1.01
    out=rr>.985;ring=(rr>.93)&(rr<.98)&(dep>-1);al[out]=np.median(al[ring],0) if ring.any() else (22,22,23);ma[out]=np.median(ma[ring],0) if ring.any() else 0
    def far(r): q=dep[(abs(rr-r)<.03)&(dep>-1)];return float(np.percentile(q,72)) if len(q) else 0.
    return al,ma,far,R
def disc(c,s,R,w,far,seg,rings,G=.36):
    """a wheel of rings with the picture on it"""
    a=np.arange(seg)*2*np.pi/seg+np.pi/seg;P=[];T=[];x0,y0,x1,y1=BOX;m=lambda u,v:((x0+x1)/2/1024+u*(x1-x0)/2/1024/1.01,1-((y0+y1)/2/1024)+v*(y1-y0)/2/1024/1.01)
    prof=[(r,far(r),r) for r in rings]+[(1.,w*.36,.97),(1.,-w*.38,.955)]
    for r,x,q in prof: P.append(np.stack([np.full(seg,c[0]+s*x),c[1]+np.sin(a)*R*r,c[2]+s*np.cos(a)*R*r],1));T.append(np.array([m(np.cos(b)*q,np.sin(b)*q) for b in a]))
    N=[];n=len(prof)
    for k in range(n):
        if k>=n-2: nx,nr=(.45,.89) if k==n-2 else (-.2,.98)
        else: d=prof[k+1][0]-(prof[k-1][0] if k else 0);e=(prof[k+1][1]-prof[k-1][1])/R if k else 0;nr,nx=-e,d;q=math.hypot(nr,nx);nr,nx=nr/q,nx/q
        N.append(np.stack([np.full(seg,s*nx),np.sin(a)*nr,s*np.cos(a)*nr],1))
    pc=np.array([c[0]+s*far(.03),c[1],c[2]]);tc=np.array(m(0,0));nc=np.array([s,0,0.]);V=[];X=[];Y=[]
    def tri(p,n_,t):
        f=np.cross(p[1]-p[0],p[2]-p[0]);o=1 if f@(n_[0]+n_[1]+n_[2])>0 else -1;V.append(p[::o]);X.append(n_[::o]);Y.append(t[::o])
    for i in range(seg):
        j=(i+1)%seg;tri(np.array([pc,P[0][i],P[0][j]]),np.array([nc,N[0][i],N[0][j]]),np.array([tc,T[0][i],T[0][j]]))
        for k in range(n-1):
            for q in(((k,i),(k+1,i),(k+1,j)),((k,i),(k+1,j),(k,j))): tri(np.array([P[a_][b_] for a_,b_ in q]),np.array([N[a_][b_] for a_,b_ in q]),np.array([T[a_][b_] for a_,b_ in q]))
    V=np.array(V);return join((back(V)[:,::-1],back(np.array(X))[:,::-1],np.array(Y)[:,::-1],np.tile(np.array([1.,G,8/255,1.]),(len(V),3,1))),cap(c,s,R,w,seg,G))
def cap(c,s,R,w,seg,G=.36):
    """the inner side of such a wheel: a wall of rubber and a dark middle. Without it one looks through the wheel from behind."""
    a=np.arange(seg)*2*np.pi/seg+np.pi/seg;x0,y0,x1,y1=BOX;ring=lambda x,r: np.stack([np.full(seg,c[0]+s*x),c[1]+np.sin(a)*R*r,c[2]+s*np.cos(a)*R*r],1)
    t=np.stack([(x0+x1)/2/1024+np.cos(a)*.86*(x1-x0)/2048/1.01,1-(y0+y1)/2/1024+np.sin(a)*.86*(y1-y0)/2048/1.01],1);A,B,M=ring(-w*.38,1.),ring(-w*.41,.66),np.array([c[0]-s*w*.12,c[1],c[2]]);In=np.array([-s,0,0.]);V=[];Y=[];C=[]
    def tri(p,y,o):
        f=np.cross(p[1]-p[0],p[2]-p[0]);k=1 if f@In>0 else -1;V.append(np.array(p)[::k]);Y.append(np.array(y)[::k]);C.append(np.array([(q,G,8/255,1.) for q in o])[::k])
    for i in range(seg):
        j=(i+1)%seg
        if seg<16: tri([A[i],A[j],M],[t[i],t[j],t[i]],(.85,.85,.12));continue
        tri([A[i],A[j],B[j]],[t[i],t[j],t[j]],(.9,.9,.7));tri([A[i],B[j],B[i]],[t[i],t[j],t[i]],(.9,.7,.7));tri([B[i],B[j],M],[t[i],t[j],t[i]],(.30,.30,.10))
    V=np.array(V);return back(V)[:,::-1],np.tile(back(In),(len(V),3,1)),np.array(Y)[:,::-1],np.array(C)[:,::-1]
def open_behind(X,c,s,R):
    """no inner side yet?"""
    P=U(X[0]);g=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]);m=P.mean(1)-c;return np.abs(g[:,0]/2)[(U(X[1]).mean(1)[:,0]*s<-.5)&(np.hypot(m[:,1],m[:,2])<R*1.02)&(np.abs(m[:,0])<.2)].sum()<.5*math.pi*R*R
def wheels(A,ids):
    """only closes the wheels of the simple levels on their inner side"""
    for i in ids:
        f=A+'/Cars/Models/'+i+'.fbx';bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=f);O=bpy.data.objects;J=json.load(open(f[:-3]+'json'));bpy.context.view_layer.update();w=J['tyreWidth'];n=0
        for level,seg in((2,14),(3,10)):
            o=O[f'Body_LOD{level}'];X=read(o)
            for k in('FL','FR','RL','RR'):
                L0=read(O[f'Wheel_{k}_LOD0']);c,r=middle(U(L0[0]));s=1. if c[0]>0 else -1.;g=float(np.median(L0[3][...,1]))
                if open_behind(X,c,s,r): X=join(X,cap(c,s,r,w,seg,g));n+=1
            write(o,X)
        for k in('FL','FR','RL','RR'):
            L0=read(O[f'Wheel_{k}_LOD0']);c,r=middle(U(L0[0]));s=1. if c[0]>0 else -1.;o=O[f'Wheel_{k}_LOD1'];X=read(o)
            if open_behind(X,c,s,r): write(o,join(X,cap(c,s,r,w,18,float(np.median(L0[3][...,1])))));n+=1
        fbx.save(f);J['tris'].update({q:len(O[q].data.polygons) for q in O.keys() if q in J['tris']});json.dump(J,open(f[:-3]+'json','w'));print('WHEELS',i,'closed',n,'of 12')
def pick(e,n):
    """rows of a table that show it best when the ones between are only drawn as straight lines"""
    s=[0,len(e)-1]
    while len(s)<n:
        best=(-1,None)
        for a,b in zip(s,s[1:]):
            if b-a<2: continue
            k=np.arange(a+1,b);f=((k-a)/(b-a))[:,None];d=np.abs(e[k]-(e[a]*(1-f)+e[b]*f));d=d.mean(1)+.6*d.max(1);m=d.argmax()
            if d[m]>best[0]: best=(d[m],int(k[m]))
        if best[1] is None: break
        s=sorted(s+[best[1]])
    return s
def core(X,nz=13,na=6):
    """a dark closed body just under the skin, so that no hole of the simple bodies lets the sky through"""
    P=U(X[0]);t=tree(P);q=P.reshape(-1,3);z0,z1=q[:,2].min(),q[:,2].max();yc=.60;Z=np.linspace(z0+.10,z1-.10,90);ang=np.radians(np.linspace(-26,90,40));r=np.full((90,40),np.nan)
    for i,z in enumerate(Z):
        for j,a in enumerate(ang):
            v=[2.5-h[3] for h in(t.ray_cast(Vector((s*math.cos(a)*2.5,yc+math.sin(a)*2.5,z)),Vector((-s*math.cos(a),-math.sin(a),0)),2.5) for s in(1.,-1.)) if h[0] is not None]
            if v: r[i,j]=min(v)
    r=np.where(np.isnan(r),np.nanmedian(r,0),r);p=np.pad(r,2,mode='edge');r=np.min(np.stack([p[2+a:92+a,2+b:42+b] for a in range(-2,3) for b in(-1,0,1)]),0);k=np.clip(np.minimum(np.arange(90),np.arange(89,-1,-1))/12,0,1)[:,None];r=r*(.80+.15*k)
    iz=pick(r,nz);ia=pick(r.T,na);R=r[np.ix_(iz,ia)];A2=np.r_[ang[ia],np.pi-ang[ia][-2::-1]];R2=np.c_[R,R[:,-2::-1]];L=np.stack([R2*np.cos(A2),yc+R2*np.sin(A2),np.repeat(Z[iz][:,None],len(A2),1)],2);ca=np.array([[0,yc,Z[iz[0]]],[0,yc,Z[iz[-1]]]]);T=[]
    for i in range(nz-1):
        for j in range(len(A2)-1): T+=[(L[i,j],L[i+1,j],L[i+1,j+1]),(L[i,j],L[i+1,j+1],L[i,j+1])]
    for e,c in((0,ca[0]),(-1,ca[1])): T+=[(c,L[e,j],L[e,j+1]) for j in range(len(A2)-1)]
    T=np.array(T);n=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]);c=T.mean(1);o=(n*np.stack([c[:,0],c[:,1]-yc,c[:,2]*.2],1)).sum(1)<0;T[o]=T[o][:,::-1];n[o]*=-1;n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)
    return back(T)[:,::-1],np.repeat(back(n)[:,None],3,1),np.tile(np.array([(2*32+16)/1024,16/1024]),(len(T),3,1)),np.tile(np.array([.12,.1,8/255,1.]),(len(T),3,1))
def simple(X,n,weld=.02):
    """the same body with about n triangles: what nobody sees goes, gaps between the panels close, then the shape is made simpler as one piece"""
    P=U(X[0]);t=tree(P);c=P.mean(1);seen=np.zeros(len(P),bool);q=P.reshape(-1,3);mid=(q.min(0)+q.max(0))/2;g=np.linspace(-1,1,70)
    for a in range(0,360,30):
        for e in(2,18,40,70):
            d=np.array([math.cos(math.radians(e))*math.sin(math.radians(a)),math.sin(math.radians(e)),math.cos(math.radians(e))*math.cos(math.radians(a))]);r=np.cross((0,1,0),d);r/=np.linalg.norm(r);u=np.cross(d,r)
            for x in g:
                for y in g:
                    h=t.ray_cast(Vector(mid+d*6+r*x*2.5+u*y*1.3),Vector(-d),12)
                    if h[0] is not None: seen[h[2]]=True
    K=np.flatnonzero(seen);p,I=np.unique(np.round(P[K].reshape(-1,3),4),axis=0,return_inverse=True);me=bpy.data.meshes.new('s');I=I.reshape(-1,3);I=I[(I[:,0]!=I[:,1])&(I[:,1]!=I[:,2])&(I[:,0]!=I[:,2])];me.from_pydata(p.tolist(),[],I.tolist());me.validate()
    b=bmesh.new();b.from_mesh(me);bmesh.ops.remove_doubles(b,verts=b.verts,dist=weld);bmesh.ops.dissolve_degenerate(b,dist=.002,edges=b.edges);bmesh.ops.triangulate(b,faces=b.faces)
    for v in [v for v in b.verts if not v.link_faces]: b.verts.remove(v)
    b.to_mesh(me);b.free();o=bpy.data.objects.new('s',me);bpy.context.scene.collection.objects.link(o);m=o.modifiers.new('d','DECIMATE');m.ratio=min(1,n/max(1,len(me.polygons)));m.use_symmetry=False;e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh();e.calc_loop_triangles()
    V=np.array([v.co for v in e.vertices]);F=np.array([q.vertices for q in e.loop_triangles]);bpy.data.objects.remove(o);T=V[F];nn=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]);ar=np.linalg.norm(nn,axis=1);ok=ar>1e-7;F,T,nn,ar=F[ok],T[ok],nn[ok],ar[ok];cc=T.mean(1);turn=(nn*np.stack([cc[:,0],cc[:,1]-.62,cc[:,2]*.25],1)).sum(1)<0;F[turn]=F[turn][:,::-1];T[turn]=T[turn][:,::-1];nn[turn]*=-1;uv=[];co=[];W=np.array([(1/3,1/3,1/3),(.6,.2,.2),(.2,.6,.2),(.2,.2,.6),(.45,.45,.1),(.1,.45,.45),(.45,.1,.45)])
    f0=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]);f0/=np.maximum(np.linalg.norm(f0,axis=1,keepdims=True),1e-12)
    for k in range(len(T)):
        cnt={};v=[];n_=nn[k]/ar[k]
        for w in W:
            x=w@T[k];h=t.ray_cast(Vector(x+n_*.12),Vector(-n_),.24);a=h[2] if h[0] is not None else t.find_nearest(Vector(x))[2];key=(tuple((X[2][a].mean(0)*64).astype(int)),int(X[3][a][:,2].mean()*255)//16);cnt[key]=cnt.get(key,0)+(1.5 if key[1] else 1);v.append((key,a))
        best=max(cnt,key=cnt.get);a=[a for q_,a in v if q_==best][0];uv.append(X[2][a].mean(0));co.append((max(.25,np.mean([X[3][a_][:,0].mean() for _,a_ in v])),np.mean([X[3][a_][:,1].mean() for _,a_ in v]),X[3][a][:,2].mean(),1.))
    N=np.zeros((len(V),3));un=nn/ar[:,None]                                # smooth, but not over sharp edges
    corner=np.zeros((len(F),3,3));at=[[] for _ in V]
    for k,q_ in enumerate(F):
        for a in q_: at[a].append(k)
    for k,q_ in enumerate(F):
        for z,a in enumerate(q_): s_=[j for j in at[a] if un[j]@un[k]>.76];corner[k,z]=(nn[s_]).sum(0)
    corner/=np.maximum(np.linalg.norm(corner,axis=2,keepdims=True),1e-9);return back(T)[:,::-1],back(corner)[:,::-1],np.repeat(np.array(uv)[:,None],3,1),np.repeat(np.array(co)[:,None],3,1)
def main(A,ids):
    for i in ids:
        f=A+'/Cars/Models/'+i+'.fbx';bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=f);O=bpy.data.objects;J=json.load(open(f[:-3]+'json'));bpy.context.view_layer.update()
        pa,pm=f[:-4]+'_albedo.png',f[:-4]+'_mask.png';A_,M_=np.array(Image.open(pa).convert('RGB')).astype(float),np.array(Image.open(pm).convert('RGBA')).astype(float)
        X={n:read(O[n]) for n in O.keys() if n.startswith('Wheel_')};al,ma,far,R=picture(X['Wheel_FL_LOD0'],A_,M_);x0,y0,x1,y1=BOX;w=J['tyreWidth'];g=float(np.median(X['Wheel_FL_LOD0'][3][...,1]))
        for pic,arr,old in((pa,al,A_),(pm,ma,M_)): old=old.copy();old[y0-6:y1+6,x0-6:x1+6]=np.pad(arr,((6,6),(6,6),(0,0)),mode='edge');Image.fromarray(np.clip(old+.5,0,255).astype(np.uint8)).save(pic,optimize=True)
        b2=read(O['Body_LOD2']);o_=(b2[3][...,0].max(1)<.13)&(abs(b2[2]-np.array([(2*32+16)/1024,16/1024])).max((1,2))<2e-3);b2=tuple(q[~o_] for q in b2)      # without the core of an earlier run
        P2=U(b2[0]);gone=np.zeros(len(P2),bool);W2=[];W3=[]
        for k in('FL','FR','RL','RR'):
            c,r=middle(U(X[f'Wheel_{k}_LOD0'][0]));s=1. if c[0]>0 else -1.;write(O[f'Wheel_{k}_LOD1'],disc(c,s,r,w,far,18,(.17,.42,.64,.73,.90),g));W2.append(disc(c,s,r,w,far,14,(.40,.70,.92),g));W3.append(disc(c,s,r,w,far,10,(.72,),g))
            d=np.hypot(P2[...,1]-c[1],P2[...,2]-c[2]).max(1);gone|=(d<r*1.09)&(abs(P2[...,0]-c[0]).max(1)<w*.5+.075)
        full=np.concatenate([U(read(O[n])[0]) for n in('Body_LOD0','Door_LOD0','Glass','DoorGlass') if n in O]+[U(read(O['Door_LOD0'])[0])+np.array([J['doorPivot'][a] for a in 'xyz'])]);t=tree(full);C=(P2.mean(1),(P2[:,0]+P2[:,1])/2,(P2[:,1]+P2[:,2])/2,(P2[:,2]+P2[:,0])/2,P2[:,0],P2[:,1],P2[:,2]);d=np.array([[t.find_nearest(Vector(p))[3] for p in q] for q in C]).max(0);spike=(d>.07)&~gone
        keep=tuple(q[~(gone|spike)] for q in b2);b3=simple(keep,900);dark=core(keep);write(O['Body_LOD2'],join(keep,dark,*W2));write(O['Body_LOD3'],join(b3,dark,*W3))
        fbx.save(f)
        T={n:len(O[n].data.polygons) for n in('Body_LOD0','Body_LOD1','Wheel_FL_LOD1','Body_LOD2','Body_LOD3')};print('FAR',i,'wheels out of level 2:',int(gone.sum()),'spikes:',int(spike.sum()),T);J['tris'].update({n:len(O[n].data.polygons) for n in O.keys() if n in J['tris']});json.dump(J,open(f[:-3]+'json','w'))
if __name__=='__main__': wheels(*(lambda a:(a[0],a[1:]))([x for x in sys.argv[1:] if x!='--wheels'])) if '--wheels' in sys.argv else main(sys.argv[1],sys.argv[2:])
