"""What one sees when a front door stands open: the painted edge of the opening with its black seal, and the sill under the floor.
Run after mirrors.py (it needs the part numbers), before lamps.py.
   python3 jamb.py <Assets> <id> [<id> ...]      changes Body_LOD0 and Door_LOD0 of the car and the linings of the doors in its inside
strip: what lies inside of the door's outline on the skin goes with the door (a chrome strip under the window);
trim: the lining of a door is cut along the same outline, so no corner of a pillar swings out with it;
plate: a dark sheet behind the door's skin, so that no slit beside the lining lets the street through;
rim: the folded edge of the door's skin, so that nobody looks through the gap beside the door into a bright inside."""
import bpy,sys,os,json,numpy as np
from scipy import ndimage
from mathutils import Vector
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from parts import read,write,split,U,back,tree,cell,Kit,Flat,DOORL,DOORR,MIRL,ALWAYS
import fbx
from inside import pieces
DEEP,HIGH,SEAL=.075,.040,.016                                                     # how deep the edge goes below the window line and above it, how wide the seal is
FLIP=np.array([-1.,1,1])
of=lambda X: (X[3][:,0,3]*255//16).astype(int)
lamp=lambda X: (lambda q:(q>0)&(q!=10))((X[3][:,0,2]*255/16).astype(int))
def turn(X): return tuple(a[:,[0,2,1]] for a in X)
def give(X,k,part): C=X[3].copy(); C[k,:,3]=(part*16+8)/255.; return X[0],X[1],X[2],C
def soft(v,a=9,b=1.5): return ndimage.gaussian_filter1d(ndimage.median_filter(v,a,mode='wrap'),b,mode='wrap')
def floor(S,f,zs):
    """where the floor of the inside ends at the driver's side: how far out and how high, for every z"""
    out=[]
    for z in zs:
        t=S[(S[...,2].min(1)<z)&(S[...,2].max(1)>z)]; r=[]
        for a,b in((0,1),(1,2),(2,0)):
            p,q=t[:,a],t[:,b]; k=(p[:,2]-z)*(q[:,2]-z)<0; w=((z-p[k,2])/(q[k,2]-p[k,2]))[:,None]; r.append(p[k]+(q[k]-p[k])*w)
        r=np.concatenate(r) if r else np.zeros((0,3)); y=bottom(f,z); r=r[(r[:,0]<-.45)&(r[:,1]>y-.10)&(r[:,1]<y+.32)] if len(r) else r
        if not len(r): out.append((np.nan,np.nan)); continue
        x=-r[:,0].min(); out.append((x,r[-r[:,0]>x-.025][:,1].min()))
    v=np.array(out)
    for k in(0,1): ok=np.isfinite(v[:,k]); v[:,k]=np.interp(zs,zs[ok],v[ok,k]); v[:,k]=ndimage.median_filter(v[:,k],7,mode='nearest')
    return v
def bottom(f,z):
    """the lowest height of the door at this z"""
    q=np.stack([np.full(400,z),np.linspace(f.o[1],f.o[1]+1.2,400)],1); s=f.at(f.S,q); k=np.flatnonzero(s>0); return q[k[0],1] if len(k) else q[-1,1]
def strips(T,px=.002,k=4,long=.05,wide=.006):
    """narrow sheets beside the door's skin with a slit between them and it: the flange of the opening that was cut out with the door. They must not count for its outline, except where nothing of the skin stands behind them (the foot of a mirror)"""
    q=T[...,[2,1]]/px; o=np.floor(q.reshape(-1,2).min(0))-12; q=q-o; C=np.zeros(np.ceil(q.reshape(-1,2).max(0)).astype(int)+12,bool)
    for a,b,c in q:
        d=(b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1])
        if abs(d)<1e-6: continue
        lo=np.floor(np.minimum(np.minimum(a,b),c)).astype(int); hi=np.ceil(np.maximum(np.maximum(a,b),c)).astype(int)+1; x,y=np.mgrid[lo[0]:hi[0],lo[1]:hi[1]]
        v=((x-a[0])*(c[1]-a[1])-(c[0]-a[0])*(y-a[1]))/d; t=((b[0]-a[0])*(y-a[1])-(x-a[0])*(b[1]-a[1]))/d; C[lo[0]:hi[0],lo[1]:hi[1]]|=(v>=0)&(t>=0)&(v+t<=1)
    r=lambda k: np.hypot(*np.mgrid[-k:k+1,-k:k+1])<=k+.3; O=ndimage.binary_dilation(ndimage.binary_opening(C,r(k)),r(1)); l,m=ndimage.label(C&~O,np.ones((3,3))); out=np.zeros(m+1,bool)
    for j,s in enumerate(ndimage.find_objects(l),1):
        size=max(s[0].stop-s[0].start,s[1].stop-s[1].start)
        if size*px<long: continue
        a=tuple(slice(max(0,t.start-3),t.stop+3) for t in s); c=l[a]==j; out[j]=(ndimage.binary_dilation(c,r(1))&O[a]&C[a]).sum()<.35*size and c.sum()*px<wide*size
    i=np.round(q.mean(1)).astype(int); far=ndimage.distance_transform_edt(~O)*px; return out[l[i[:,0],i[:,1]]]&(far[i[:,0],i[:,1]]<.012)
def begins(t,q,g,h,steps):
    """where the skin begins beside the outline: for every point how far from the outline there is skin everywhere, and its x there (-h where none is found)"""
    n=len(q); w=np.arange(3*n)/3.; fine=lambda v: np.interp(w,np.arange(n),v,period=n); Q,G=(np.stack([fine(v[:,0]),fine(v[:,1])],1) for v in(q,g)); H=fine(h); X=np.full((3*n,len(steps)),np.nan)
    for a in range(3*n):
        for b,o in enumerate(steps):
            z,y=Q[a]+G[a]*o; c=t.ray_cast(Vector((-H[a]-.05,y,z)),Vector((1,0,0)),.075)[0]
            if c is not None and abs(c[0]+H[a])<.022: X[a,b]=c[0]
    here=np.isfinite(X); some=here.any(1); first=ndimage.maximum_filter1d(np.where(some,here.argmax(1),0),5,mode='wrap')[::3]; top=np.array([X[3*k,b] for k,b in enumerate(first)]); return np.asarray(steps)[first],np.where(np.isfinite(top),top,-h)+.0002,some[::3]
def outside(t,T,far=1.5,lean=.9):
    """triangles that see the street while the doors are shut: at least three of five rays from their middle leave the car"""
    n=np.cross(T[:,2]-T[:,0],T[:,1]-T[:,0]); n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-12; out=np.zeros(len(T),bool)      # the side one sees
    for k,(c,a) in enumerate(zip(T.mean(1),n)):
        b=np.cross(a,[0,0,1.] if abs(a[2])<.8 else [1.,0,0]); b/=np.linalg.norm(b); e=np.cross(a,b)
        out[k]=sum(t.ray_cast(Vector(c+a*.002),Vector(w/np.linalg.norm(w)),far)[0] is None for w in(a,a+b*lean,a-b*lean,a+e*lean,a-e*lean))>2
    return out
def rim(K,f,skin):
    """the folded edge of the door's skin: whoever looks at the gap from ahead must not see past it into the car. It starts at the skin itself (a slit of one
    millimetre is enough to see a white seat through it), and where the skin's own edge is ragged only so far inside that there is skin everywhere"""
    t=tree(skin)
    for q,g,h,_ in f.line(.015):
        o,top,_=begins(t,q,g,h,np.arange(.002,.0321,.002)); low=ndimage.median_filter(top,5,mode='wrap'); at=lambda o,x: np.stack([x,q[:,1]+g[:,1]*o,q[:,0]+g[:,0]*o],1); A,I,C=at(o,top),at(o+.0015,low+.013),at(o+.005,low+.030)
        for k in range(len(q)-1):
            away=(A[k]+C[k+1])/2-np.array([0,g[k,1],g[k,0]]); K.quad([A[k],A[k+1],I[k+1],I[k]],'rubber',.15,face=away); K.quad([I[k],I[k+1],C[k+1],C[k]],'paint',(.20,.20,.4,.4),face=away)
def lips(K,f,skin):
    """the same at the skin beside the door, in front of it and behind it: down to the seal, which has fewer points and cannot follow every fold of the skin"""
    t=tree(skin)
    for q,g,h,_ in f.line(.015):
        o,top,some=begins(t,q,g,h,-np.arange(.002,.0161,.002)); low=ndimage.median_filter(top,5,mode='wrap'); at=lambda o,x: np.stack([x,q[:,1]+g[:,1]*o,q[:,0]+g[:,0]*o],1); A,I=at(o,top),at(np.maximum(o+.002,-.004),low+.014)
        for k in range(len(q)-1):
            if min(abs(g[k,0]),abs(g[k+1,0]))>.55 and some[k] and some[k+1]: K.quad([A[k],A[k+1],I[k+1],I[k]],'rubber',.15,face=(A[k]+I[k+1])/2+np.array([0,g[k,1],g[k,0]]))
def jamb(K,f,S,belt,skin):
    t=tree(S); said=[]; near=tree(skin)
    for q,g,h,_ in f.line(.045):
        # the seal begins close under the skin beside the door (measured three times as densely as the edge has points), so that no flat look slips in between
        w=np.arange(3*len(q))/3.; o,v=q-g*.012,[]; fine=np.stack([np.interp(w,np.arange(len(q)),o[:,a],period=len(q)) for a in(0,1)],1)
        for z,y in fine: a=near.ray_cast(Vector((-np.interp(y,q[np.argsort(q[:,1]),1],h[np.argsort(q[:,1])])-.06,y,z)),Vector((1,0,0)),.12)[0]; v.append(a[0] if a is not None else np.nan)
        v=ndimage.maximum_filter1d(np.where(np.isfinite(v),v,-np.inf),3,mode='wrap')[::3]; lip=np.clip(np.where(np.isfinite(v),v+h+.002,.006),-.020,.014)
        deep=[]
        for (z,y),n,x in zip(q+g*.004,g,h):
            most=HIGH if y>belt else DEEP; a=t.ray_cast(Vector((-x+.012,y,z)),Vector((1,0,0)),most)[0]; deep.append(min(most,(a[0]+x-.004) if a is not None else most))
        d=np.maximum(soft(-ndimage.maximum_filter1d(-np.array(deep),3,mode='wrap')),.014); zs=np.arange(f.o[0]+.08,f.o[0]+.08+f.S.shape[0]*f.step-.16,.03); fl=floor(S,f,zs); far=fl[:,0].copy(); fl[:,0]=np.maximum(far,np.median(far)-.03); xf,yf=(np.interp(q[:,0],zs,fl[:,k]) for k in(0,1))
        low=(g[:,1]>.55)&(q[:,1]<belt-.3)&(q[:,1]<yf+.10); d=np.where(low,np.clip(h-xf+.004,.02,.22),d); at=lambda o,w: np.stack([-(h-w),q[:,1]+g[:,1]*o,q[:,0]+g[:,0]*o],1)
        A,I,B=at(-.012,lip),at(0,.016),at(.004,d); C=at(.004+SEAL,d-.002); m=len(q)-1
        for k in range(m):
            e=(A[k]+A[k+1]+B[k]+B[k+1])/4; inw=np.array([0,g[k,1],g[k,0]]); K.quad([A[k],A[k+1],I[k+1],I[k]],'rubber',.5,face=e+inw); K.quad([I[k],I[k+1],B[k+1],B[k]],'paint',(.60,.60,.42,.42),face=e+inw)
            if not(low[k] or low[k+1]):
                for s in(1,-1): K.quad([B[k],B[k+1],C[k+1],C[k]],'rubber',.5,face=(B[k]+C[k])/2-np.array([s,0,0]))
        # the sill: from the lower edge of the door up to the floor
        yb=np.array([bottom(f,z) for z in zs]); low_=yb<belt-.35; ok=low_&(yb<fl[:,1]-.004)&(f.at(f.S,np.stack([zs,yb+.02],1))>.004); said.append(f'{len(q)} points, sill {int(ok.sum())} of {len(zs)}, floor x {np.median(fl[:,0]):.2f} y {np.median(fl[:,1]):.2f}, door down to {yb.min():.2f}')
        under=lambda y: np.minimum(fl[:,0]+.003,f.at(f.D,np.stack([zs,y],1))-.016)                    # never further out than the skin of the door, which may draw in towards the road
        W=np.stack([-under(yb+.012),yb-.008,zs],1); T=np.stack([-under(fl[:,1]+.006),fl[:,1]+.006,zs],1)
        for k in range(len(zs)-1):
            if ok[k] and ok[k+1]: K.quad([W[k],W[k+1],T[k+1],T[k]],'paint',(.38,.38,.52,.52),face=(W[k]+T[k+1])/2-np.array([1,0,0]))
            if low_[k] and low_[k+1] and min(fl[k:k+2,0]-far[k:k+2])>.004: inner=[np.array([-far[j]+.02,T[j,1]-.004,zs[j]]) for j in(k,k+1)]; K.quad([T[k],T[k+1],inner[1],inner[0]],'rubber',.45,face=T[k]+np.array([0,1.,0]))      # where the floor draws back (beside the wheel house) a shelf reaches it
    return said
def plate(f,glass,belt,L=None,step=.06,deep=.010):
    """a dark sheet behind the skin of the door and of its window frame, seen from inside only; never in front of the lining (L)"""
    K=Kit(dict(rubber=3)); t_=tree(L) if L is not None else None
    def x(t,h):
        x=-(h-deep); a=t_.ray_cast(Vector((x+.20,t[1],t[0])),Vector((-1,0,0)),.215)[0] if t_ else None; return x if a is None else max(min(x,a[0]-.003),-(h-.002))
    def cell(z,y,w,more):
        q=np.array([[z,y],[z+w,y],[z+w,y+w],[z,y+w]]); m=np.r_[q,[[z+w/2,y+w/2]]]; d=f.at(f.S,m)-.001; g=-glass.at(glass.S,m)-.002
        if d.max()<-w*.7 or g.max()<-w*.7: return
        if more and min(abs(d).min(),abs(g).min())<w*.75:                 # along the outline and round the window in smaller steps
            for a in(0,1):
                for b in(0,1): cell(z+a*w/2,y+b*w/2,w/2,more-1)
            return
        c=[np.array([x(t,h),t[1],t[0]]) for t,h in zip(q,f.at(f.D,q))]; K.quad(c,'rubber',.45,face=sum(c)/4+np.array([1.,0,0]))
    for z in np.arange(f.o[0],f.o[0]+f.S.shape[0]*f.step,step):
        for y in np.arange(f.o[1],f.o[1]+f.S.shape[1]*f.step,step): cell(z,y,step,1)
    Y=K.out(); Y=(U(Y[0]),U(Y[1]),Y[2],Y[3]); k=np.ones(len(Y[0]),bool)
    for s in(lambda q: f.where(q)[0]-.001,lambda q: -glass.where(q)[0]-.002): Y,k=split(Y,k,s(Y[0].reshape(-1,3)).reshape(-1,3),None,(k,)); k&=s(Y[0].mean(1))>0
    return give(tuple(a[k] for a in Y),slice(None),DOORL)
def main(A,ids):
    for i in ids:
        f_=A+'/Cars/Models/'+i+'.fbx'; cab=f_[:-4]+'_cabin.fbx'; J=json.load(open(f_[:-3]+'json')); pv=J['doorPivot']
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=cab); bpy.context.view_layer.update(); O=bpy.data.objects; X=read(O['Interior']); L=read(O['DoorCard']) if 'DoorCard' in O else None; X,L=((U(Y[0]),U(Y[1]),Y[2],Y[3]) if Y else None for Y in(X,L))
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f_); O=bpy.data.objects
        for n in('Door_LOD0','Door_LOD1','DoorGlass'):
            if n in O and O[n].location.length<1e-4: O[n].location=(-pv['x'],-pv['z'],pv['y'])
        bpy.context.view_layer.update(); un=lambda n: (lambda Y:(U(Y[0]),U(Y[1]),Y[2],Y[3]))(read(O[n])); B,D,G=un('Body_LOD0'),un('Door_LOD0'),un('DoorGlass'); belt=G[0][...,1].min(); skin=of(D)!=MIRL
        flat=lambda T: (lambda T: Flat(T,np.ones(len(T),bool),way=(-1.,0,0)))(T[~strips(T)]); 
        # a piece of the opening's own edge that was cut out with the door would stand out from the open door like a flap
        n=np.cross(D[0][:,1]-D[0][:,0],D[0][:,2]-D[0][:,0]); k=skin&(abs(n[:,1])>.75*np.linalg.norm(n,axis=1))&(np.ptp(D[0][...,0],axis=1)>.06)&(D[2].mean(1)<1/32).all(1); flap=int(k.sum()); D=tuple(a[~k] for a in D); skin=skin[~k]; f=flat(np.concatenate([D[0][skin],G[0]]))
        d,h=f.where(D[0].mean(1)); n=np.cross(D[0][:,1]-D[0][:,0],D[0][:,2]-D[0][:,0]); k=skin&(h<-.03)&(h>-.3)&((abs(d)<.06)&(abs(n[:,0])<.5*np.linalg.norm(n,axis=1))|(D[2].mean(1)<1/32).all(1)); flap+=int(k.sum()); D=tuple(a[~k] for a in D); skin=skin[~k]; f=flat(np.concatenate([D[0][skin],G[0]])); glass=flat(G[0])
        # crumbs of the dark gap strip that hang on the painted edge of the door
        d,h=(v.reshape(-1,3) for v in f.where(D[0].reshape(-1,3))); q=D[2].mean(1); dark=skin&(q[:,1]<1/32)&np.isin((q[:,0]*32).astype(int),(2,3))&(D[0][...,1].max(1)<belt-.01); k=np.zeros(len(dark),bool); c=np.full(len(dark),-1); c[dark]=pieces(D[0][dark]) if dark.any() else -1; wide=np.zeros(c.max()+2); np.maximum.at(wide,c,d.max(1)); k=dark&(wide[c]<.035)&(abs(h)<.02).all(1); crumbs=int(k.sum()); D=tuple(a[~k] for a in D); skin=skin[~k]; f=flat(np.concatenate([D[0][skin],G[0]]))
        # painted sheets far under the skin belong to the wing or to the pillar
        top=Flat(f_all:=np.concatenate([D[0][skin],G[0]]),np.zeros(len(f_all),bool),way=(-1.,0,0)); q=D[2].mean(1); k=skin&(q[:,1]<1/32)&(q[:,0]<2/32)&(top.where(D[0].mean(1))[1]<-.055); under=int(k.sum()); D=tuple(a[~k] for a in D); skin=skin[~k]; f=flat(np.concatenate([D[0][skin],G[0]]))
        # what of the body lies on the skin inside of the door
        d,h=(v.reshape(-1,3) for v in f.where(B[0].reshape(-1,3))); k=(of(B)==ALWAYS)&(d.max(1)>.06)&(abs(h)<.03).all(1)&(B[0][...,0].max(1)<-.4)&~lamp(B)
        if k.any(): B,k=split(B,k,d-.003,None,(k,)); k&=f.where(B[0].mean(1))[0]>.003
        moved=int(k.sum()); D=tuple(np.concatenate([a,b]) for a,b in zip(D,give(tuple(a[k] for a in B),slice(None),DOORL))); B=tuple(a[~k] for a in B)
        # the black strip around the opening ends in teeth where the door was cut out: it gets a clean edge, the new edge lies behind it
        teeth=0
        for m in(1,FLIP):
            d,h=(v.reshape(-1,3) for v in f.where((B[0]*m).reshape(-1,3))); k=(of(B)==ALWAYS)&(abs(h)<.035).all(1)&(d.max(1)>-.003)&(d.min(1)<.05)&((B[0]*m)[...,0].max(1)<-.4)&~lamp(B); B,k=split(B,k,d+.003,None,(k,)); d=f.where(B[0].mean(1)*m)[0]; k&=d>-.003; teeth+=int(k.sum()); B=tuple(a[~k] for a in B)
        # the same for the doors themselves: what stands out beyond the clean outline goes
        def even(Y,on,m):
            d,h=(v.reshape(-1,3) for v in f.where((Y[0]*m).reshape(-1,3))); k=on&(h<.035).all(1)&(h>-.30).all(1)&(d.min(1)<-.003)&~lamp(Y); Y,k=split(Y,k,d+.003,None,(k,)); k&=f.where(Y[0].mean(1)*m)[0]<-.003; return tuple(a[~k] for a in Y),int(k.sum())
        D,a=even(D,of(D)!=MIRL,1); B,b=even(B,of(B)==DOORR,FLIP); teeth=f'{teeth}+{a}+{b}'
        # edges that came with the body lie in the shade of the opening (not the skin of the pillar, which leans inwards as far as they do)
        shut=tree(np.concatenate([B[0],D[0],G[0],X[0]]))
        for m in(1,FLIP): d,h=f.where(B[0].mean(1)*m); k=(of(B)==ALWAYS)&(abs(d)<.07)&(h<-.03)&(h>-.26)&((B[0]*m)[...,0].max(1)<-.4)&~lamp(B); k[k]=~outside(shut,B[0][k]); C=B[3].copy(); C[k,:,0]=np.minimum(C[k,:,0],.42); B=(B[0],B[1],B[2],C)
        # the inside without what goes with the doors
        S=X[0][(of(X)!=DOORR)]; alb,msk=np.array(Image.open(f_[:-4]+'_albedo.png').convert('RGB')).astype(float),np.array(Image.open(f_[:-4]+'_mask.png').convert('RGBA')).astype(float)
        K=Kit(dict(paint=0,rubber=3)); beside=B[0][(of(B)!=DOORR)&(B[0][...,0].max(1)<-.4)]; said=jamb(K,f,S,belt,beside); lips(K,f,beside); Y=K.out(); Y=(U(Y[0]),U(Y[1]),Y[2],Y[3]); Z=turn((Y[0]*FLIP,Y[1]*FLIP,Y[2],Y[3])); new=tuple(np.concatenate([a,b]) for a,b in zip(Y,Z)); new=give(new,slice(None),ALWAYS)
        K=Kit(dict(paint=0,rubber=3)); rim(K,f,D[0][of(D)!=MIRL]); Y=K.out(); Y=(U(Y[0]),U(Y[1]),Y[2],Y[3]); Z=turn((Y[0]*FLIP,Y[1]*FLIP,Y[2],Y[3]))                 # the folded edges of both doors
        B=tuple(np.concatenate(t) for t in zip(B,new,give(Z,slice(None),DOORR))); put=lambda n,X: write(O[n],(back(X[0]),back(X[1]),X[2],X[3])); put('Body_LOD0',B)
        D=tuple(np.concatenate(t) for t in zip(D,plate(f,glass,belt,L[0] if L is not None else None),give(Y,slice(None),DOORL))); put('Door_LOD0',D); fbx.save(f_)
        # the linings
        r=of(X)==DOORR; cut=0
        def trim(Y,on,mirror):
            """cut along the outline and, above the window line, a hand's breadth under the skin: what is left belongs to the door"""
            m=FLIP if mirror else 1; n0=len(Y[0])
            rim=lambda y: np.interp(y,[belt-.06,belt],[-.003,.018]); deep=lambda d,y: (d<.09)&(y>belt+.045)
            s=f.where((Y[0]*m).reshape(-1,3))[0].reshape(-1,3)-rim(Y[0][...,1]); Y,on=split(Y,on,s,None,(on,))
            d,h=(v.reshape(-1,3) for v in f.where((Y[0]*m).reshape(-1,3))); k=on&deep(d.mean(1),Y[0][...,1].min(1)); Y,on=split(Y,k,h+.055,None,(on,)) if k.any() else (Y,on)
            c=Y[0].mean(1); d,h=f.where(c*m); return Y,on&(d>rim(c[:,1]))&~((h<-.055)&deep(d,c[:,1]))
        X,r=trim(X,r,True); X=give(X,slice(None),ALWAYS) if 0 else X; C=X[3].copy(); was=of(X)==DOORR; C[was&~r,:,3]=1.; X=(X[0],X[1],X[2],C); cut=int((was&~r).sum())
        if L is not None:
            L,l=trim(L,np.ones(len(L[0]),bool),False); X=tuple(np.concatenate([a,b[~l]]) for a,b in zip(X,L)); off=int((~l).sum()); L=tuple(a[l] for a in L)
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=cab); bpy.context.view_layer.update(); O=bpy.data.objects; put('Interior',X)
        if L is not None: put('DoorCard',L)
        fbx.save(cab); print('JAMB',i,'flap',flap,'crumbs',crumbs,'under',under,'strip',moved,'teeth',teeth,'edge',len(new[0]),*said,'trim',cut,off if L is not None else '-',flush=True)
from PIL import Image
if __name__=='__main__': main(sys.argv[1],sys.argv[2:])
