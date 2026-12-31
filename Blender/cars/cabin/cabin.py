"""The inside of a car, built from numbers so that it fits the body:   python3 cabin.py <Assets> <id> [<id> ...]
Reads Cars/Models/<id>.fbx and .json, writes Cars/Models/<id>_cabin.fbx (Interior, SteeringWheel, DoorCard, needles) and puts the
places of eye, steering wheel and needles into <id>.json. CarAssembler uses these parts instead of the ones in <id>.fbx.
Needs the bpy module (pip install bpy). Look at the result with look.py."""
import sys,os,json,math,re,hashlib
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
sys.path.append(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import bpy,fbx
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from shape import *
import cars,trim,card
LIFT=dict(s07=.115)      # this salon is built as that of a lower sister car and then lifted
# ------------------------------------------------------------------ the body of the car
class Shell:
    """triangles of the body in Unity axes, and how much room there is inside"""
    def __init__(s,A,id_):
        s.id=id_;s.dir=A+'/Cars/Models/';s.J=json.load(open(s.dir+id_+'.json'));bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=s.dir+id_+'.fbx');J=s.J
        for o in bpy.data.objects:
            if o.name in('Door_LOD0','DoorGlass') and o.location.length<1e-4 and J.get('hasDoor'): q=J['doorPivot'];o.location=(-q['x'],-q['z'],q['y'])
        bpy.context.view_layer.update();s.part={}
        for o in bpy.data.objects:
            if o.type!='MESH':continue
            o.data.calc_loop_triangles();m=np.array(o.matrix_world);P=np.empty(len(o.data.vertices)*3);o.data.vertices.foreach_get('co',P);P=P.reshape(-1,3)@m[:3,:3].T+m[:3,3];I=np.empty(len(o.data.loop_triangles)*3,int);o.data.loop_triangles.foreach_get('vertices',I);T=P[I].reshape(-1,3,3)
            if o.name=='Body_LOD0' and 'Col' in o.data.color_attributes:           # engine, radiator and boot floor of parts.py are not the body
                c=np.empty(len(o.data.loops)*4,'f');o.data.color_attributes['Col'].data.foreach_get('color',c);l=np.empty(len(o.data.loop_triangles)*3,int);o.data.loop_triangles.foreach_get('loops',l);k=np.round(c.reshape(-1,4)[l[::3],3]*255).astype(int)//16!=14;T=T[k]
                if (~k).any(): print('  left out',int((~k).sum()))
            s.part[o.name]=np.stack([-T[...,0],T[...,2],-T[...,1]],-1)[:,::-1]
        s.dy=LIFT.get(id_,0.)
        if s.dy: s.part={k:v-np.array([0,s.dy,0]) for k,v in s.part.items()}
        s.body=np.concatenate([s.part['Body_LOD0']]);s.door=s.part.get('Door_LOD0',np.zeros((0,3,3)));s.glass=np.concatenate([s.part[k] for k in('Glass','DoorGlass') if k in s.part]);s.all=np.concatenate([s.body,s.door])
        s.tb,s.tg=tree(s.all),tree(s.glass)
    def ray(s,o,d,far=5.):
        """(distance, is glass) of the first thing in this direction"""
        b=s.tb.ray_cast(Vector(o),Vector(d),far);g=s.tg.ray_cast(Vector(o),Vector(d),far);b=b[3] if b[0] is not None else 99;g=g[3] if g[0] is not None else 99
        return (g,True) if g<b+.004 else (b,False)
    def half(s,y,z,side=1):
        """half width of the car here, from the middle to the inside of its skin"""
        r=[s.ray((0,y+dy,z+dz),(side,0,0))[0] for dy in(-.012,0,.012) for dz in(-.02,0,.02)];r=[q for q in r if q<1.2];return float(np.median(r)) if r else .6
    def doorwidth(s,y0,belt,z0,z1,least=None):
        """f(y, z): half width for the card of a door. The bulge of the outer skin, smooth and the same on both sides, less the room that the inner sheet of the door needs."""
        A=lambda y,z:np.array([1,y,y*y,y**3,z,z*z,y*z]);ray=lambda y,z,sd,out:s.tb.ray_cast(Vector((sd*1.5*out,y,z)),Vector((-sd if out else sd,0,0)),1.5);S=[]
        for z in np.linspace(z0,z1,9):
            for y in np.linspace(y0+.02,belt(z)-.035,9):
                for sd in(-1,1):
                    o,i=ray(y,z,sd,1),ray(y,z,sd,0)
                    if o[0] is not None and .5<abs(o[0][0])<(.98 if s.id in('l07','s07') else .92): S.append((y,z,abs(o[0][0]),abs(i[0][0]) if i[0] is not None else 0))
        S=np.array(S);ok=np.ones(len(S),bool)
        for _ in range(4): k=np.linalg.lstsq(np.array([A(y,z) for y,z in S[ok,:2]]),S[ok,2],rcond=None)[0];e=np.abs(np.array([A(y,z) for y,z in S[:,:2]])@k-S[:,2]);ok=e<max(.008,2.2*np.median(e))
        w=lambda y,z:float(A(y,z)@k);d=np.array([w(y,z) for y,z in S[:,:2]])-S[:,3];ys=np.linspace(y0,belt((z0+z1)/2),8);D=[]
        for y in ys: q=d[(abs(S[:,0]-y)<.06)&(d<.17)];D.append(max(.010,np.percentile(q,92)) if len(q) else .02)
        D=np.array(D);D=np.maximum(D,np.maximum(np.r_[D[1:],0],np.r_[0,D[:-1]])-.012);D=np.convolve(np.r_[D[0],D,D[-1]],[.25,.5,.25],'valid');D=np.maximum(D,least(ys)) if least else D;s.sheet=(ys,D);print('  door',round(z0,2),round(z1,2),'width',round(w(y0+.2,(z0+z1)/2),3),'inner sheet',D.round(3));return lambda y,z:w(y,z)-float(np.interp(y,ys,D))
    def screen(s,x):
        """lowest place of the windscreen above x: (z, y)"""
        best=None
        for z in np.arange(.2,1.7,.01):
            g=s.tg.ray_cast(Vector((x,3,z)),Vector((0,-1,0)),4);b=s.tb.ray_cast(Vector((x,3,z)),Vector((0,-1,0)),4)
            if g[0] is not None and (b[0] is None or g[3]<b[3]+.004):best=(z,3-g[3])
        return best
    def glass_ahead(s,x,y,z=0.):
        h=s.tg.ray_cast(Vector((x,y,z)),Vector((0,0,1)),3);return z+h[3] if h[0] is not None else None
def tree(T): return BVHTree.FromPolygons([tuple(p) for p in np.asarray(T).reshape(-1,3)],[(3*i,3*i+1,3*i+2) for i in range(len(T))])
# ------------------------------------------------------------------ parts that all cars share
def liner(I,D,sh,C):
    """Roof lining, pillars and window frames: one smooth skin just inside the body, with holes that follow the edges of the glass.
    A box of directions around the middle of the cabin is shot at the body; between a node that meets glass and one that meets metal the edge is searched."""
    eye=C['eye'];zf,zr=C['doorz'][0]+.45,C.get('linerback',C['back']-.42);yb=C['belt'](0)-.05;yt=C['rooftop'];O=V3(0,lerp(yb,yt,.42),lerp(zr,zf,.52));X=.66;N=C.get('lgrid',(16,58,14));nb=len(sh.body)
    gx,gz,gy=np.linspace(-X,X,N[0]+1),np.linspace(zr,zf,N[1]+1),np.linspace(yb,yt,N[2]+1);node={};P=[]
    def nid(p):
        k=tuple(np.round(p,5))
        if k not in node: node[k]=len(P);P.append(p)
        return node[k]
    cells=[]
    face=lambda U,V,f:[cells.append([nid(f(U[a],V[b])),nid(f(U[a+1],V[b])),nid(f(U[a+1],V[b+1])),nid(f(U[a],V[b+1]))]) for a in range(len(U)-1) for b in range(len(V)-1)]
    face(gz,gy,lambda z,y:V3(-X,y,z));face(gz,gy,lambda z,y:V3(X,y,z));face(gx,gy,lambda x,y:V3(x,y,zf));face(gx,gy,lambda x,y:V3(x,y,zr));face(gx,gz,lambda x,z:V3(x,yt,z))
    def shoot(d):
        b=sh.tb.ray_cast(Vector(O),Vector(d),5);g=sh.tg.ray_cast(Vector(O),Vector(d),5);rb=b[3] if b[0] is not None else 99.;rg=g[3] if g[0] is not None else 99.;return min(rb,rg),rg,rg<rb-.035,b[0] is not None and b[2]>=nb      # metal right behind the glass (a black pillar) counts as metal
    d=[unit(p-O) for p in P];h=[shoot(q) for q in d];V=[(q,a[0],a[1],a[3]) for q,a in zip(d,h)];ok=[not a[2] for a in h];edge={}
    def cross(a,b):                                     # a: metal, b: glass
        k=(a,b)
        if k not in edge:
            lo,hi=d[a],d[b];rl=h[a]
            for _ in range(7):
                m=unit(lo+hi);q=shoot(m)
                if q[2]: hi=m;rg=q[1]
                else: lo=m;rl=q
            q=shoot(hi);edge[k]=len(V);V.append((lo,rl[0],q[1],rl[3]))
        return edge[k]
    F=[];rim=[]
    for c in cells:
        poly=[]
        for k in range(4):
            a,b=c[k],c[(k+1)%4]
            if ok[a]: poly.append(a)
            if ok[a]!=ok[b]: poly.append(cross(a,b) if ok[a] else cross(b,a))
        if len(poly)<3: continue
        e=[q for q in poly if q>=len(P)]
        if len(e)==2: F.append(poly);rim.append(e+[poly])
        elif len(e)==4:                                 # two opposite corners are metal: joined or apart, the middle tells
            m=shoot(unit(sum(d[a] for a in c)));p=[[e[0],e[1]],[e[2],e[3]]] if not ok[c[0]] else [[e[1],e[2]],[e[3],e[0]]]
            if not m[2]: V.append((unit(sum(d[a] for a in c)),m[0],m[1],m[3]));k=len(V)-1;F+=[[k,poly[a-1],poly[a]] for a in range(len(poly))]
            else: F+=[[poly[a-1],poly[a],poly[(a+1)%6]] for a in range(6) if poly[a]<len(P)];p=[[p_[1],q_[0]] for p_,q_ in zip(p,p[1:]+p[:1])]
            rim+=[a+[poly] for a in p]
        else: F.append(poly)
    R=np.array([v[1] for v in V]);Dn=np.array([v[0] for v in V]);nei=[set() for _ in V]
    for q in F:
        for a in range(len(q)): nei[q[a]].add(q[a-1]);nei[q[a-1]].add(q[a])
    R[R>9]=np.nan;S=R.copy()
    for a in range(len(V)):
        if nei[a]: S[a]=np.nanmedian([R[a]]+[R[b] for b in nei[a]]) if np.isfinite(R[[a]+list(nei[a])]).any() else 1
    R=np.where(np.isfinite(R),R,S);S=np.minimum(S,R)
    for _ in range(2): S=np.array([min([S[a]]+[S[b]+.004 for b in nei[a]]) for a in range(len(V))])
    for _ in range(7): S=np.minimum(R,np.array([.4*S[a]+.6*np.mean([S[b] for b in nei[a]]) if nei[a] else S[a] for a in range(len(V))]))
    S=np.maximum(S,R-.075)-.009;Q=O+Dn*S[:,None];G=O+Dn*np.array([min(v[2],s_+.09) if v[2]<9 else s_+.03 for v,s_ in zip(V,S)])[:,None];hit=O+Dn*R[:,None]
    dz=C['dash']['z'];gone=lambda q:all((hit[a][2]>dz-.05 and hit[a][1]<C['_dash'].gy[0]+.035) or (abs(hit[a][0])>.5 and hit[a][1]<C['belt'](hit[a][2])-.012) or abs(hit[a][0])>C.get('wmax',.80) for a in q);T=[[],[]];kc=[[],[]];rt=[[],[]]
    ring={}
    for a,b,_ in rim: ring.setdefault(a,set()).add(b);ring.setdefault(b,set()).add(a)
    for _ in range(4):                                  # calm window edges
        Z=Q.copy()
        for a,n_ in ring.items():
            if len(n_)==2: b,c=n_;Z[a]=.5*Q[a]+.25*(Q[b]+Q[c])
        Q=Z
    Q=cover(Q,[q for q in F if not gone(q)],sh,O,(zr,zf),C);r=np.linalg.norm(Q-O,axis=1);u_=(Q-O)/r[:,None]
    for _ in range(C.get('calm',8)): r=np.minimum(r,np.array([.35*r[a]+.65*np.mean([r[b] for b in nei[a]]) if nei[a] and a not in ring else r[a] for a in range(len(V))]))      # dents become soft waves
    Q=O+u_*r[:,None]
    for _ in range(10):
        Z=Q.copy()
        for a,n_ in ring.items():
            if len(n_)==2: b,c=n_;Z[a]=.4*Q[a]+.3*(Q[b]+Q[c])
        Q=Z
    for q in F:
        if gone(q): continue
        w=1 if len(sh.door) and sum(V[a][3] for a in q)*2>len(q) else 0
        for a in range(1,len(q)-1): t=Q[[q[0],q[a],q[a+1]]];T[w].append(t);kc[w].append(C['liner'](t.mean(0),None))
    for a,b,q in rim:                                   # faces the hole
        if gone([a,b]): continue
        w=1 if len(sh.door) and V[a][3] and V[b][3] else 0;t=np.array([[Q[a],Q[b],G[b]],[Q[a],G[b],G[a]]]);n=np.cross(t[0,1]-t[0,0],t[0,2]-t[0,0])+np.cross(t[1,1]-t[1,0],t[1,2]-t[1,0]);t=t if n@((Q[a]+Q[b])/2-Q[q].mean(0))>0 else t[:,::-1];rt[w]+=list(t)
    mid=hit.mean(0);dw=C['doorz'];edge_=lambda p:p[1]-C['belt'](p[2])-.003 if abs(p[0])>.5 and dw[2]<p[2]<C.get('cardfront',dw[0])-.01 else 1.   # ends in a straight line on the door
    for w in(0,1): T[w],rt[w]=[list(above(np.array(q),edge_)) if len(q) else [] for q in(T[w],rt[w])]
    for w,B in((0,I),(1,D)):
        if T[w]:
            t=np.array(T[w]);t=cut(t,C['linerline']) if 'linerline' in C else t;n=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0]);bad=(n*(O-t.mean(1))).sum(1)<0;t[bad]=t[bad][:,::-1];u=t.mean(1)[:,1]>C.get('linerline',9);t=np.concatenate([flat(q,C.get('lflat',5.5)) for q in(t[u],t[~u]) if len(q)]);B.add(t,[C['liner'](q,None) for q in t.mean(1)],crease=75);calmroof(B,C)
        if rt[w]: B.add(np.array(rt[w]),C.get('rimcell',41))
    print('  liner',I.tris(),D.tris(),len(T[0]),len(T[1]),'rims',len(rt[0]),len(rt[1]))
def calmroof(B,C):
    """the roof lining is shaded like one smooth curve, small dents of the skin do not show"""
    v,n=B.v[-1],B.n[-1];f=np.cross(v[:,1]-v[:,0],v[:,2]-v[:,0]);f/=np.maximum(np.linalg.norm(f,axis=1,keepdims=True),1e-12);p=v.reshape(-1,3);g=(np.repeat(f[:,1],3)<-.75)&(p[:,1]>C.get('linerline',1.2))
    if g.sum()<30: return
    x,y,z=p[g].T;A=lambda x,z:np.stack([np.ones_like(x),x*x,x**4,z,z*z,z**3,x*x*z],1);k=np.linalg.lstsq(A(x,z),y,rcond=None)[0];x,_,z=p.T;m=np.stack([2*k[1]*x+4*k[2]*x**3+2*k[6]*x*z,-np.ones_like(x),k[3]+2*k[4]*z+3*k[5]*z*z+k[6]*x*x],1);m/=np.linalg.norm(m,axis=1,keepdims=True)
    q=n.reshape(-1,3);w=np.clip((-q[:,1]-.45)/.3,0,1)[:,None]*np.clip((p[:,1:2]-C.get('linerline',1.2)+.02)/.03,0,1);q=q*(1-w)+m*w;B.n[-1]=(q/np.linalg.norm(q,axis=1,keepdims=True)).reshape(n.shape)
def cover(Q,F,sh,O,zz,C):
    """pulls the lining over everything of the body that would look through it"""
    Q0=Q.copy();T=sh.all;c=T.mean(1);T=T[(abs(c[:,0])<.84)&(c[:,2]>zz[0])&(c[:,2]<zz[1])&(c[:,1]>.72)&(c[:,1]<C['rooftop']+.12)];pts=[T.reshape(-1,3)]
    for _ in range(4):                                  # points on every triangle, 3 cm apart
        m=(T+np.roll(T,-1,1))/2;pts+=[m.reshape(-1,3),T.mean(1)];e=np.linalg.norm(T-np.roll(T,-1,1),axis=2).max(1);big=e>.03;T,m=T[big],m[big]
        if not len(T): break
        T=np.concatenate([np.stack([T[:,0],m[:,0],m[:,2]],1),np.stack([m[:,0],T[:,1],m[:,1]],1),np.stack([m[:,2],m[:,1],T[:,2]],1),m])
    pts=np.unique(np.round(np.concatenate(pts),3),axis=0);pts=pts[pts[:,1]>np.array([C['belt'](z) for z in pts[:,2]])-.01];d=pts-O;r=np.linalg.norm(d,axis=1);d/=r[:,None];tri=[(q[0],q[a],q[a+1]) for q in F for a in range(1,len(q)-1)];Q=Q.copy();o=Vector(O);D=[Vector(v) for v in d];act=np.arange(len(pts));n=0
    for turn in range(5):
        tree_=BVHTree.FromPolygons([tuple(v) for v in Q],tri);k=np.ones(len(Q));hitp=[]
        for i in act:
            h=tree_.ray_cast(o,D[i],r[i]+.10)
            if h[0] is None or h[3]<r[i]-.003: continue
            hitp.append(i);f=(r[i]-.007)/h[3]
            for v in tri[h[2]]: k[v]=min(k[v],f)
        n=max(n,len(hitp));Q=O+(Q-O)*k[:,None];act=np.array(hitp,int)
        if not len(act): break
    if C.get('covermax'): r0=np.linalg.norm(Q0-O,axis=1);r1=np.linalg.norm(Q-O,axis=1);Q=O+(Q0-O)*(np.maximum(r1,r0-C['covermax'])/r0)[:,None]
    print('  covered',n,'left',len(act));return Q
def above(T,f):
    """the part of the triangles where f(point) > 0"""
    R=[]
    for t in T:
        v=np.array([f(p) for p in t]);up=v>0
        if up.all(): R.append(t);continue
        if not up.any(): continue
        one=up.sum()==1;k=int(np.flatnonzero(up if one else ~up)[0]);i,j=(k+1)%3,(k+2)%3;a,b,c=t[k],t[i],t[j];p=a+(b-a)*v[k]/(v[k]-v[i]);q=a+(c-a)*v[k]/(v[k]-v[j]);R+=[np.array([a,p,q])] if one else [np.array([p,b,c]),np.array([p,c,q])]
    return np.array(R).reshape(-1,3,3)
def cut(T,h):
    """cuts the triangles along the height h"""
    R=[]
    for t in T:
        up=t[:,1]>h
        if up.all() or not up.any(): R.append(t);continue
        k=int(np.flatnonzero(up)[0]) if up.sum()==1 else int(np.flatnonzero(~up)[0]);a,b,c=t[k],t[(k+1)%3],t[(k+2)%3];p=a+(b-a)*(h-a[1])/(b[1]-a[1]);q=a+(c-a)*(h-a[1])/(c[1]-a[1]);R+=[np.array([a,p,q]),np.array([p,b,c]),np.array([p,c,q])]
    return np.array(R)
def flat(T,deg):
    """joins neighbours that lie in one plane, the free edges stay as they are"""
    P,I=np.unique(np.round(T.reshape(-1,3),4),axis=0,return_inverse=True);I=I.reshape(-1,3);I=I[(I[:,0]!=I[:,1])&(I[:,1]!=I[:,2])&(I[:,2]!=I[:,0])];I=I[np.sort(np.unique(np.sort(I,1),axis=0,return_index=True)[1])];I=I[np.linalg.norm(np.cross(P[I[:,1]]-P[I[:,0]],P[I[:,2]]-P[I[:,0]]),axis=1)>2e-8];me=bpy.data.meshes.new('f');me.from_pydata(P.tolist(),[],I.tolist());me.validate();me.update();o=bpy.data.objects.new('f',me);bpy.context.scene.collection.objects.link(o);m=o.modifiers.new('d','DECIMATE');m.decimate_type='DISSOLVE';m.angle_limit=math.radians(deg);m.use_dissolve_boundaries=False
    e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh();e.calc_loop_triangles();Q=np.array([v.co for v in e.vertices]);J=np.array([t.vertices for t in e.loop_triangles]);bpy.data.objects.remove(o);return Q[J]
def seat(B,x,hip,w=.50,lean=20,cloth='seat',plain=31,back=27,lap=.50,high=.56,head=True):
    """hip = (y,z) of the driver's hip point"""
    y0,z0=hip[0]-.095,hip[1];X=np.array([-1,-1.05,-1.0,-.88,-.74,-.60,-.3,0,.3,.60,.74,.88,1.0,1.05,1])*w/2;H=np.array([-.17,-.05,.015,.040,.030,.006,-.004,-.006,-.004,.006,.030,.040,.015,-.05,-.17])
    L=np.array([0,.02,.07,.16,.28,.40,lap]);D=np.array([-.075,-.030,-.004,.004,.004,-.006,-.012]);S=np.array([.90,.95,1,1,1,1,1.]);P=np.array([[(x+X[j]*s,y0+D[i]*(H[j]>-.1)+H[j]*(1 if H[j]>-.1 else 1),z0-.14+lap-l) for j in range(15)] for i,(l,s) in enumerate(zip(L,S))]).transpose(1,0,2)
    skin(B,P,X/w*2,L/lap,cloth,plain,(x,y0-.3,z0),(5,9))
    front=np.array([[P[j,0],(P[j,0][0],y0-.17,P[j,0][2])] for j in range(15)]);B.add(quads(front),plain,face=(x,y0-.05,z0+2))
    # back rest: sections from the hip upwards
    a=math.radians(lean);u=V3(0,math.cos(a),-math.sin(a));n=V3(0,math.sin(a),math.cos(a));o=V3(x,y0-.02,z0-.125);h=np.array([0,.06,.16,.28,.40,.48,high-.03,high])
    W=np.array([.94,1,1.02,1.0,.95,.88,.76,.55])*w/2;bol=np.array([.03,.045,.055,.050,.036,.022,.010,.0]);dep=np.array([.0,.0,.012,.008,.0,-.006,-.022,-.05]);tk=np.array([.10,.115,.115,.11,.10,.09,.075,.05]);U=np.array([-1,-1.04,-.97,-.86,-.72,-.58,-.3,0,.3,.58,.72,.86,.97,1.04,1]);f=np.array([-.6,-.2,.55,1,.75,.1,0,-.02,0,.1,.75,1,.55,-.2,-.6])
    P=np.array([[o+u*h[i]+V3(1,0,0)*U[j]*W[i]+n*(dep[i]+bol[i]*max(f[j],0)+min(f[j],0)*.045) for i in range(8)] for j in range(15)]);skin(B,P[:,::-1],U,1-h[::-1]/high,cloth,plain,o+u*.3-n*.4,(5,9))
    R=np.array([[P[0,i],o+u*h[i]+V3(-1,0,0)*W[i]*.86-n*tk[i],o+u*h[i]-n*tk[i]*1.06,o+u*h[i]+V3(1,0,0)*W[i]*.86-n*tk[i],P[14,i]] for i in range(8)]).transpose(1,0,2);B.add(quads(R),back,face=o+u*.3-n*3)
    top=np.array([P[:,7],[o+u*(high+.004)+V3(1,0,0)*U[j]*W[7]*.9-n*tk[7]*.95 for j in range(15)]]);B.add(quads(top),plain,face=o+u*3)
    if head:
        R=np.stack([V3(1,0,0),u,n],1);rbox(B,o+u*(high+.120)+n*(-.040),(.250,.160,.085),plain,.038,R,2)
        for sx in(-.055,.055): tube(B,[o+u*(high-.03)+n*(-.045)+V3(sx,0,0),o+u*(high+.06)+n*(-.04)+V3(sx,0,0)],.0055,40,6,caps=False)
def skin(B,P,u,v,cloth,plain,inner,mid):
    """grid of a seat: the middle in patterned cloth, the bolsters plain, one smooth surface"""
    T=quads(P);nu,nv=P.shape[:2];box=BOX[cloth] if cloth else None;uv=np.repeat(np.array([cell(plain)])[None],len(T)*3,0).reshape(-1,3,2)
    if cloth:
        a,b=mid;fu=np.clip((np.asarray(u)-u[a])/(u[b]-u[a]),0,1);q=quv(P,box,fu,np.clip(v,0,1)).reshape(nu-1,nv-1,2,3,2);w=uv.reshape(nu-1,nv-1,2,3,2);w[a:b]=q[a:b];uv=w.reshape(-1,3,2)
    B.add(T,uv=uv,away=inner,crease=60)
def bench(B,y,z,w,lean=22,cloth='seat',plain=31,high=.56):
    a=math.radians(lean);u=V3(0,math.cos(a),-math.sin(a));n=V3(0,math.sin(a),math.cos(a));R=np.stack([V3(1,0,0),u,n],1);rbox(B,(0,y-.10,z+.10),(w,.17,.48),plain,.045);rbox(B,V3(0,y-.05,z-.15)+u*high/2,(w,high,.13),plain,.045,R)
    for sx in(-.27,.27): rbox(B,V3(sx*w/1.15,y-.05,z-.15)+u*(high+.06),(.24,.13,.09),plain,.035,R)
def wheel(C):
    """steering wheel in its own axes: x right, y up in the plane of the wheel, z along the column away from the driver"""
    B=Bag();r=C['rim'];n=40;a=np.linspace(0,2*np.pi,n,endpoint=False);grip=.0150*(1+.10*np.exp(-((np.cos(a*1)**2-.62)/.25)**2));tube(B,np.c_[r*np.sin(a),r*np.cos(a),np.zeros(n)],grip,C.get('rimcell',41),9,closed=True,flat=(1,1.12),up=(0,0,1))
    dz=.030                                   # the hub lies deeper than the rim
    for ang,w0,w1,inlay in C['spokes']:
        t=math.radians(ang);d=V3(math.sin(t),math.cos(t),0);s=V3(d[1],-d[0],0);R=np.linspace(.035,r-.004,6);P=[]
        for i,q in enumerate(R):
            k=i/5;w=lerp(w0,w1,ease(k))/2;z=dz*(1-ease(k))**1.1;P.append([d*q+s*w*c+V3(0,0,z+h) for c,h in((-1,.012),(-1,-.002),(-.75,-.008),(.75,-.008),(1,-.002),(1,.012))])
        P=np.array(P);T=quads(P);B.add(T,spread([41,41,inlay,41,41],6),face=d*r*.5+V3(0,0,-1),crease=50);B.add(quads(P[:,[0,5]]),41,face=V3(0,0,1))
    w,h=C['pad'];m=36;a=np.linspace(0,2*np.pi,m+1);e=2/C.get('square',3.2);shape=np.c_[w*np.sign(np.cos(a))*np.abs(np.cos(a))**e,h*np.sign(np.sin(a))*np.abs(np.sin(a))**e*np.where(np.sin(a)<0,1,1)];shape[:,0]*=1+C.get('wide',.0)*shape[:,1]/h
    rings=[(1.0,dz+.016),(1.03,dz-.006),(.97,dz-.020),(.80,dz-.028),(.45,dz-.032),(.02,dz-.033)];P=np.array([[(*(shape[i]*k),z) for k,z in rings] for i in range(m+1)]);B.add(quads(P),C.get('padcell',27),face=(0,0,-2),crease=50)
    round_pic(B,(0,C.get('mark',0),dz-.0342),(0,0,-1),.0235,'wheel_mark',(32,32),31.5,24);lathe(B,(0,C.get('mark',0),dz-.0335),(0,0,-1),[(.0262,-.001),(.0252,.0016),(.0233,.0008)],[40,40],24)
    for sx in((-1,1) if C.get('vee') else ()): # slanted lower spokes that meet at the bottom: wood in a silver edge
        a0,a1=V3(sx*(w*1.02),-.012,dz-.006),V3(sx*.040,-(r-.010),.002);t=np.linspace(0,1,9);A_=np.array([a0*(1-q)+a1*q+V3(sx*.012*np.sin(q*np.pi),0,-.004*np.sin(q*np.pi)) for q in t]);d=unit(a1-a0);o_=V3(-d[1],d[0],0)*sx;o_=o_*np.sign(o_[0]*sx or 1);W_=.034-.010*t
        P=np.array([[p-o_*k_+V3(0,0,.012),p-o_*k_+V3(0,0,-.003),p-o_*(k_-.006)+V3(0,0,-.006),p+o_*(k_-.006)+V3(0,0,-.006),p+o_*k_+V3(0,0,-.003),p+o_*k_+V3(0,0,.012)] for p,k_ in zip(A_,W_/2)]);T=quads(P);n_=len(T)//5
        B.add(T,spread([33,33,41,33,41],9),face=(0,-.09,-1),crease=50);x0,y0,x1,y1=BOX['wood'];K=P[:,2:4]+V3(0,0,-.0006);T=quads(K);u=np.clip((T[...,1]+.18)/.18,0,1);v=np.clip((T[...,0]*sx-.02)/.08,0,1);B.add(T,uv=np.stack([(x0+4+(x1-x0-8)*u)/1024,1-(y0+3+(y1-y0-6)*v)/1024],-1),face=(0,-.09,-1))
    for sx in(-1,1):                          # switches beside the pad
        if C.get('balls'): lathe(B,(sx*(w+.030),.002,dz*.62-.006),(0,0,-1),[(.0125,-.004),(.0120,.002),(.0095,.002),(.0085,.006),(.0055,.0095),(0,.0105)],[33,41,33,33,33],16)
        if C.get('switches',True):
            for j in range(3): rbox(B,(sx*(w+.020),.012-j*.017+C.get('swy',0),dz*.55-.008),(.020,.0125,.008),41 if j!=1 else 33,.003)
    return B
def column(B,C):
    hub,t=V3(*C['hub']),C['tilt'];R=tilt(t);p=lambda x,y,z:hub+R@V3(x,y,z);rbox(B,p(0,-.018,.135),(.105,.105,.17),27,.026,R,2);tube(B,[p(0,0,.02),p(0,0,.08)],.034,41,14)
    for sx,l in((-1,.150),(1,.145)): tube(B,[p(sx*.045,.006,.072),p(sx*.09,.010,.068),p(sx*(l-.02),.018,.060),p(sx*l,.021,.058)],[.0065,.0055,.0060,.0085],41,7);tube(B,[p(sx*(l-.014),.0195,.0595),p(sx*(l+.012),.0225,.0575)],.0092,27,8)
    q=p(.058,-.028,.13);lathe(B,q,V3(1,0,-.35),[(.014,-.004),(.014,.003),(.011,.004),(0,.004)],[33,33,41],14)       # ignition lock
def pedals(B,x,y,z):
    for px,w,h,dy in((x+.13,.050,.115,-.01),(x-.02,.095,.062,.035)):
        R=tilt(-32);rbox(B,(px,y+dy,z),(w,h,.012),6,.004,R);pic(B,V3(px,y+dy,z)+R@V3(0,0,-.0068),R@V3(0,0,-1),w*.9,h*.9,'pedal');tube(B,[V3(px,y+dy+.02,z+.01),V3(px,y+.25,z+.08)],.007,6,6,caps=False)
def mirror(B,sh,x,y,w=.215,h=.056,aim=(-.33,1.2,-.1)):
    zg=sh.glass_ahead(x,y+.045) or .5;c=V3(x,y,zg-.085);n=unit(unit(V3(*aim)-c)+V3(0,.03,-.55)*0+unit(V3(0,.02,-1))*.8);r,u,n=frame(n);R=np.stack([r,u,-n],1);rbox(B,c,(w,h,.026),41,.012,R,2);pic(B,c+n*.0135,n,w-.018,h-.014,'mirror');tube(B,[c-n*.012,V3(x,y+.045,zg-.012)],[.008,.011],41,8);rbox(B,(x,y+.05,zg-.012),(.045,.05,.012),41,.005)
def visors(B,sh,C):
    """sun visors folded up under the roof, right behind the windscreen"""
    for sx in(-1,1):
        x=sx*C.get('visx',.33);z=C['vis'][1];y=C['vis'][0];rbox(B,(x,y,z),(.36,.014,.15),30,.006,tilt(-C['vis'][2]))
def doorw(sh,C,z0,z1):
    """half width of the door from z0 to z1 (doorwidth, kept). The rear doors are as thick as the front ones, which are asked for first."""
    key=(round(z0,3),round(z1,3));W=C.setdefault('_dw',{});first=C.setdefault('_sheet',[])
    if key not in W: W[key]=sh.doorwidth(C['sill'],C['belt'],z0,z1,(lambda y:np.interp(y,*first[0])-.012) if first else None);first or first.append(sh.sheet)
    return W[key]
def doorcard(B,sh,C,side,z0,z1,arm=True,front=True):
    """inside of a door: follows the skin of the body. side -1 left, z0 rear edge, z1 front edge"""
    if C.get('card'): return card.doorcard(B,sh,C,side,z0,z1,front,doorw)
    ys=C['sill'];nz=9;Z=np.linspace(z1,z0,nz);belt=np.array([C['belt'](z) for z in Z]);K=[('lip',0,-.004),('b',-.004,.030),('b1',-.028,.044),('u',-.075,.050),('i0',-.105,.052),('i1',-.195,.054),('a',-.215,.060),('a1',-.27,.056),('l',-.36,.052),('l1',None,.058)]
    P=np.zeros((nz,len(K)+1,3))
    w=doorw(sh,C,z0,z1)
    gap=min(.022,max(0,float(np.median([w(b-.02,z)-sh.half(b-.02,z,side) for b,z in zip(belt,Z)]))));print('  lip',round(gap,3))
    for i,z in enumerate(Z):
        hb=w(belt[i]-.02,z)-gap
        for j,(nm,dy,t) in enumerate(K):
            y=belt[i]+dy if dy is not None else ys+.05
            y=max(y,ys+.05+.001*(len(K)-j));P[i,j]=(w(min(y,belt[i]-.02),z) if j>1 else hb)-(t-.018 if j else -.010),y,z
        P[i,-1]=(P[i,-2][0]+.02,ys,z)
    for j in range(P.shape[1]): x=P[:,j,0].copy();P[1:-1,j,0]=(x[:-2]+2*x[1:-1]+x[2:])/4
    P[...,0]*=side;cells=C['cardcells'];look=(0,.8,(z0+z1)/2);T=quads(P);B.add(T,spread(cells,nz),face=look,crease=35);ins=C.get('insert')
    if ins:
        i=4;Q=P[:,i:i+2]-V3(side*.004,0,0);B.add(quads(Q),uv=quv(Q,BOX[ins]),face=look) if isinstance(ins,str) else B.add(quads(Q),ins,face=look)
    f=lambda z,j:np.array([np.interp(z,Z[::-1],P[::-1,j,k]) for k in range(3)])
    if arm:
        za,zb=lerp(z1,z0,.36),lerp(z1,z0,.88);q=np.linspace(zb,za,7);S=[]
        for k,z in enumerate(q):
            b=f(z,6);e=math.sin(math.pi*min(1,max(0,k/6)))**.35;d=.062*e+.004;S.append([b+V3(0,.020,0),b+V3(-side*d*.75,.022,0),b+V3(-side*d,.010,0),b+V3(-side*d,-.018,0),b+V3(-side*d*.7,-.036,0),b+V3(0,-.05,0)])
        S=np.array(S);B.add(quads(S),C['armcell'],face=look+V3(-side*.3,.4,0),crease=48)
        if front: c=f(lerp(za,zb,.22),6);pic(B,c+V3(-side*.036,.0235,0),(0,1,0),.045,.10 if False else .055,'windows',up=(0,0,1))
        c=f(za+.05,6);tube(B,[c+V3(-side*.012,.0,-.02),c+V3(-side*.05,.014,.0),c+V3(-side*.052,.045,.045),c+V3(-side*.010,.075,.075)],.0105,C['armcell'],8)       # pull handle
    c=f(lerp(z1,z0,.30),3);rbox(B,c+V3(-side*.002,-.012,0),(.012,.040,.105),41,.006,None,0);rbox(B,c+V3(-side*.011,-.012,-.010),(.010,.018,.062),C.get('pull',40),.004,None,0)       # opener
    if front:
        c=f(lerp(z1,z0,.24),8);n=unit(V3(-side,.10,-.0));round_pic(B,c+n*.008,n,.072,'speaker',(42,42),40,26);lathe(B,c,n,[(.082,-.004),(.080,.008),(.072,.0085)],[27,27],26)
    c=f(lerp(z1,z0,.58),9);rbox(B,c+V3(-side*.018,.055,0),(.036,.10,abs(z1-z0)*.52),C['pocket'],.016);rbox(B,c+V3(-side*.018,.106,0),(.022,.004,abs(z1-z0)*.47),6,.001,None,0)
def floor(B,sh,C):
    """carpet with the tunnel, the sills under the doors, the wall in front of the feet and its sides"""
    q=[a[0][1] for x in(-.5,-.3,.3,.5) for z in(.5,.2,-.2) for a in[sh.tb.ray_cast(Vector((x,.45,z)),Vector((0,-1,0)),.4)] if a[0] is not None]      # the body has a belly of its own: the carpet lies on it
    if q: C['floor']=max(C['floor'],float(np.median(q))+.008)
    y=C['floor'];z1=C['wall'];z0=C['back'];t=C.get('tunnel',(.10,.10));w=min([q for q in(sh.half(C['sill'],z,s) for z in(.3,0,-.3) for s in(-1,1)) if q>.5] or [.70])-.035;h=max(.02,C['sill']+.03-y);X=[-w,-w+.012,-w+.05,-t[0]-.06,-t[0],0,t[0],t[0]+.06,w-.05,w-.012,w];Y=[h,h*.8,0,0,t[1],t[1]+.012,t[1],0,0,h*.8,h];Z=np.linspace(z0,z1-.10,6)
    P=np.array([[(x,y+a,z) for z in Z] for x,a in zip(X,Y)]);T=quads(P);k=np.repeat([27,27]+[C.get('carpet',34)]*6+[27,27],10);B.add(T,k,face=(0,3,0),crease=40)
    P=np.array([[(x,y+a,z1-.10),(x,y+max(a,.09),z1),(x,C['cowl'],z1+.02)] for x,a in zip(X,Y)]);B.add(quads(P),6,face=(0,.8,-2))
    ledge(B,sh,w,y+h,z0,z1,27);foot(B,sh,y,C['cowl']+.20,z1+.03)
    zd=C['doorz'][0]
    for s in(-1,1):
        P=np.array([[(s*(max(.3,sh.half(q,min(z,C.get('kickz',.80)),s)-.03)),q,z) for z in(zd-.02,(zd+z1)/2,z1+.02)] for q in np.linspace(C['sill'],C['cowl']+.16,4)]);B.add(quads(P),27,face=(0,.6,.6))
def ledge(B,sh,w,y,z0,z1,cell_):
    """top of the sills: from the carpet out to the skin of the body, so that nothing is open under the door cards"""
    Z=np.linspace(z0,z1+.03,12)
    for s in(-1,1):
        H=np.array([max(w+.02,min(sh.half(y,z,s),.95)) for z in Z]);H=np.maximum(H,np.median(H)-.03);G=[sh.tb.ray_cast(Vector((s*1.5,y-.004,z)),Vector((-s,0,0)),1.4)[0] for z in Z];H=np.array([max(h,abs(g[0])-.014) if g is not None and w<abs(g[0])<h+.09 else h for h,g in zip(H,G)]);P=np.array([[(s*w,y,z),(s*(h+.004),y+.001,z)] for z,h in zip(Z,H)]);B.add(quads(P),cell_,face=(0,3,0))
def foot(B,sh,y0,y1,z):
    """dark sheet behind the footwell and its sides"""
    X=np.linspace(-1,1,7);P=np.array([[(x*max(.45,min(sh.half(y,z-.06),.9)-.01),y,z) for y in np.linspace(y0-.02,y1,4)] for x in X]);B.add(quads(P),6,face=(0,.6,-3))
def console(B,C):
    """between the seats: tray, automatic lever with its gate, cup holders, handbrake"""
    if C.get('lever')=='floor': return floorlever(B,C)
    y0,z0=C['stackend'];yf=C['floor'];k=C['concell'];zg=C['gear'];top=C['contop'];w=C.get('conw',.17)/2;Z=[z0+.03,z0-.05,zg+.10,zg-.09,zg-.16,C['conback']];Y=[y0,y0-.01,top+.012,top,top-.035,top-.045];P=[]
    for z,y in zip(Z,Y):P.append([(-w,yf+.02,z),(-w,y-.022,z),(-w+.006,y-.006,z),(-w+.024,y,z),(w-.024,y,z),(w-.006,y-.006,z),(w,y-.022,z),(w,yf+.02,z)])
    P=np.array(P);B.add(quads(P),k,away=(0,yf,(z0+C['conback'])/2),crease=50);B.add([[P[-1,0],P[-1,i],P[-1,i+1]] for i in range(1,7)],k,face=(0,top,-3))
    if C.get('lever')=='manual': manual(B,C)
    if C.get('lever')=='none':
        for i in(-1,1): q=V3(i*.040,top+.002,-.055);lathe(B,q,(0,1,0),[(.037,.002),(.037,.005),(.033,.005),(.032,-.001)],[33,33,6],20);lathe(B,q+V3(0,.001,0),(0,1,0),[(.032,0),(0,0)],[6],18)
        rbox(B,(0,top+.012,C['conback']+.105),(.170,.045,.230),41,.014,None,2);return
    n=unit(V3(0,1,.10 if C['contop']<y0 else .02));c=V3(0,top+.0085,zg)
    if C.get('lever')=='manual': return hand(B,C)
    rbox(B,c-V3(0,.004,0),(.088,.012,.185),27,.005,tilt(4));pic(B,c+n*.0035,n,.074,.165,'gate',up=(0,0,1))
    b=c+V3(-.022,.002,-.018);t=b+V3(0,.105,-.022);tube(B,[b,t],[.0075,.0065],33,8);rbox(B,t+V3(0,.012,-.004),(.036,.052,.044),41,.015,tilt(8),3);rbox(B,t+V3(0,.020,-.004),(.0375,.016,.0455),33,.007,tilt(8))
    for i in(0,1):q=V3(-.0 ,top-.030,zg-.155-.082*i);lathe(B,q,(0,1,0),[(.036,.002),(.036,.006),(.032,.006),(.031,-.0)],[41,41,6],18);lathe(B,q+V3(0,.0022,0),(0,1,0),[(.031,0),(0,0)],[6],18)
    hand(B,C)
def floorlever(B,C):
    """no console: low tunnel, rubber boot, cranked lever with a black knob, handbrake between the seats"""
    yf=C['floor'];zg=C['gear'];th=C['tunnel'][1];Z=np.linspace(C['wall']-.02,C['conback']-.45,9);w=.085;P=np.array([[(x*w,yf+.004+th*h*(1 if z>zg-.35 else .92),z) for x,h in((-1.25,0),(-1.02,.62),(-.74,.95),(-.35,1.03),(0,1.04),(.35,1.03),(.74,.95),(1.02,.62),(1.25,0))] for z in Z]);B.add(quads(P),C['carpet'],away=(0,yf-.1,zg),crease=60)
    y=yf+.004+th*1.04;n=unit(V3(0,1,-.10));c=V3(0,y,zg);lathe(B,c,n,[(.072,-.012),(.070,.006),(.060,.010),(.058,.018),(.049,.022),(.047,.031),(.037,.036),(.035,.046),(.024,.052),(.016,.066),(.010,.070)],[41]*10,26);u=c+n*.066;k=C['levertop'];m=V3(0,(u[1]+k)/2,zg-.030);t=V3(0,k,zg-.055)
    tube(B,[u,m,t],[.0068,.0062,.0062],41,8);d=unit(t-m);lathe(B,t-d*.006,d,[(.0105,0),(.0165,.012),(.0215,.030),(.0230,.048),(.0215,.060),(.0150,.069),(0,.071)],[41]*6,22);pic_=t+d*.0655;lathe(B,pic_,d,[(.0125,.0),(.0110,.0016),(0,.0020)],[40,40],18)
    h=V3(0,y+.004,C['conback']+.02);rbox(B,h+V3(0,.010,-.02),(.060,.030,.130),41,.010,None,2);tube(B,[h+V3(0,.020,.0),h+V3(0,.050,.10),h+V3(0,.082,.215)],[.012,.0115,.0135],41,10);tube(B,[h+V3(0,.082,.215),h+V3(0,.087,.230)],.006,27,6)
def hand(B,C):
    """handbrake"""
    top=C['contop']
    h=V3(C.get('hbx',.045),top-.045,C['conback']+.10);tube(B,[h,h+V3(0,.022,.10),h+V3(0,.052,.21)],[.012,.0115,.013],41,8);tube(B,[h+V3(0,.052,.21),h+V3(0,.057,.226)],.006,33,6)
def manual(B,C):
    """silver surround from the middle of the dashboard down to the gear lever, leather boot, lever with a silver top"""
    from panel import panel,well,smooth_line,offset
    y0,z0=C['stackend'];zg=C['gear'];top=C['contop'];a=V3(0,y0+.018,z0-.012);b=V3(0,top+.020,zg-.105);L=np.linalg.norm(b-a);t=(b-a)/L;R=np.stack([V3(1,0,0),-t,np.cross(V3(1,0,0),-t)],1);P=Bag();o=smooth_line([(-.104,0,.004),(-.070,-L,.016),(.070,-L,.016),(.104,0,.004)],4);q=smooth_line([(-.062,-L*.40,.020),(-.053,-L*.945,.020),(.053,-L*.945,.020),(.062,-L*.40,.020)],4);f=lambda x,y:.010*np.sin(np.clip(-y/L,0,1)*np.pi)**1+0*x
    panel(P,o,[q],f,C.get('surround',33),back=.05,edge=.005,look=(0,-.1,-3));well(P,q,f,.016,41,C.get('surround',33),.004);P.add(np.array([[(*q[0],.016),(*q[i],.016),(*q[i+1],.016)] for i in range(1,len(q)-1)])+V3(0,0,.004),41,face=(0,-.1,-3));P.move(R,a);B.join(P)
    c=V3(0,top+.012,zg-.018);n=unit(V3(0,1,-.12));m=26;rows=[]                                  # boot: folds that run around it, more square below
    for i,(r,h) in enumerate([(.058,.0),(.055,.012),(.046,.024),(.047,.032),(.035,.044),(.037,.053),(.026,.066),(.028,.074),(.018,.088),(.0135,.100)]):
        th=np.linspace(0,2*np.pi,m+1);sq=2+2.2*(1-i/9);e=2/sq;x=np.sign(np.cos(th))*np.abs(np.cos(th))**e;y=np.sign(np.sin(th))*np.abs(np.sin(th))**e;w=1+.05*np.sin(th*7+i*2.1)*(.3 if i in(0,9) else 1);rows.append(np.c_[x*r*.88*w,np.full(m+1,h)+.004*np.sin(th*3+i),y*r*1.15*w])
    P=np.array(rows).transpose(1,0,2)@np.stack([V3(1,0,0),n,np.cross(V3(1,0,0),n)],1).T+c;B.add(quads(P),41,away=c+n*.03,crease=70)
    u=lambda h:c+n*h;lathe(B,u(.098),n,[(.0150,0),(.0155,.004),(.0135,.012),(.010,.014)],[40,40,40],16);tube(B,[u(.10),u(.150)],[.0075,.0065],40,10);lathe(B,u(.140),n,[(.010,0),(.0175,.010),(.0225,.024),(.0225,.034),(.0195,.044),(.0150,.049)],[41,41,41,41,41],22);lathe(B,u(.140),n,[(.0160,.0480),(.0150,.0505),(0,.0520)],[40,33],22)
# ------------------------------------------------------------------ light and file
def ao(v,n,T,rays=26,far=.55,low=.34):
    k=np.arange(rays)+.5;ph=np.arccos(np.sqrt(1-k/rays));th=np.pi*(1+5**.5)*k;h=np.c_[np.cos(th)*np.sin(ph),np.sin(th)*np.sin(ph),np.cos(ph)];memo={};r=np.empty(v.shape[:2])
    for a in range(len(v)):
        cen=v[a].mean(0)
        for b in range(3):
            key=(*np.round(v[a,b],3),*np.round(n[a,b],1))
            if key not in memo:
                z=n[a,b];x=np.cross(z,[0,1,0] if abs(z[1])<.9 else [1,0,0]);x/=np.linalg.norm(x);y=np.cross(z,x);o=Vector(v[a,b]*.96+cen*.04+z*.004);occ=0
                for q in h@np.array([x,y,z]):
                    g=T.ray_cast(o,Vector(q),far)
                    if g[0] is not None: occ+=1-g[3]/far*.75
                memo[key]=1-occ/rays
            r[a,b]=memo[key]
    return np.clip(low+(1.12-low)*r,.05,1)
def obj(name,B,T,at=(0,0,0),R=None,low=.34):
    """R: columns right, up, forward of the part's own axes when it was built in them (steering wheel, needles)"""
    v,n,uv=B.cat();at=np.asarray(at,float);w=v if R is None else v@R.T;wn=n if R is None else n@R.T;A=ao(w+(at if R is not None else 0),wn,T,low=low)
    v=v-(at if R is None else 0);b=lambda q:np.stack([-q[...,0],-q[...,2],q[...,1]],-1)[:,::-1];v,n,uv,A=b(v),b(n),uv[:,::-1],A[:,::-1]
    p,i=np.unique(np.round(v.reshape(-1,3),5),axis=0,return_inverse=True);i=i.reshape(-1,3);g=(i[:,0]!=i[:,1])&(i[:,1]!=i[:,2])&(i[:,0]!=i[:,2]);i,n,uv,A=i[g],n[g],uv[g],A[g];_,u=np.unique(np.sort(i,1),axis=0,return_index=True);u.sort();i,n,uv,A=i[u],n[u],uv[u],A[u]
    me=bpy.data.meshes.new(name);me.from_pydata(p.tolist(),[],i.tolist());me.update();assert len(me.polygons)==len(i);l=me.uv_layers.new(name='UV');l.data.foreach_set('uv',uv.reshape(-1));c=me.color_attributes.new('Col','BYTE_COLOR','CORNER');k=np.ones((len(i)*3,4));k[:,0]=A.ravel();k[:,1]=0;k[:,2]=8/255;c.data.foreach_set('color_srgb',k.ravel())
    me.polygons.foreach_set('use_smooth',np.ones(len(i),bool));me.normals_split_custom_set(n.reshape(-1,3).tolist());o=bpy.data.objects.new(name,me);o.location=(-at[0],-at[2],at[1]);return o
def needle(l=.05):
    """points to the top (y), turns around z"""
    B=Bag();B.add([[(-.0016,-.012,-.002),(-.0007,l,-.002),(.0007,l,-.002)],[(-.0016,-.012,-.002),(.0007,l,-.002),(.0016,-.012,-.002)]],37,face=(0,0,-1));lathe(B,(0,0,-.0015),(0,0,-1),[(.0062,0),(.0058,.0035),(0,.004)],[41,41],14);return B
def save(sh,id_):
    out=sh.dir+id_+'_cabin.fbx'
    fbx.save(out,list(bpy.context.selected_objects))
    if not os.path.exists(out+'.meta'):             # a fixed name for Unity, so that the prefabs keep their link to it
        s=open(sh.dir+id_+'.fbx.meta').read();open(out+'.meta','w',newline='\n').write(re.sub(r'^guid: \w+',"guid: "+hashlib.md5(('uzdrive cabin '+id_).encode()).hexdigest(),s,flags=re.M))
def build(A,id_):
    sh=Shell(A,id_);C=cars.CARS[id_](sh);J=sh.J;print('==',id_);I=Bag();D=Bag();C['make'](I,D,sh,C);W=wheel(C['wheel']);column(I,C)
    ey=V3(*C['eye']);(trim.liner(I,D,sh,C,above,flat,calmroof,cover),trim.visors(I,C)) if C.get('trim') else liner(I,D,sh,C)
    print('  parts: inside',I.tris(),'door',D.tris(),'wheel',W.tris())
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    for q in list(bpy.data.meshes): bpy.data.meshes.remove(q)
    hub=V3(*C['hub']);R=tilt(C['tilt']);w=W.cat()[0]@R.T+hub;solid=np.concatenate([sh.all,I.cat()[0]]+([D.cat()[0]] if D.v else [])+[w]);T=tree(solid);pv=J['doorPivot'];pv=(pv['x'],pv['y']-sh.dy,pv['z'])
    objs=[obj('Interior',I,T),obj('SteeringWheel',W,T,hub,R)]
    if D.v: objs.append(obj('DoorCard',D,T,pv))
    nd=[]
    for i,q in enumerate(C.get('needles',[])):
        if q['kind']=='digits':                         # CabinGauges puts the figures here, this is only their place
            b=Bag();b.add([[(-.001,-.001,0),(-.001,.001,0),(.001,.001,0)]],36,face=(0,0,-1));objs.append(obj(f'Needle{i}',b,T,q['at'],tilt(q['tilt'])));nd.append(dict(kind='digits',at=dict(zip('xyz',[round(float(x),4) for x in q['at']])),tilt=q['tilt'],size=round(q['size'],4)));continue
        objs.append(obj(f'Needle{i}',needle(q['len']),T,q['at'],tilt(q['tilt'])));nd.append(dict(kind=q['kind'],at=dict(zip('xyz',[round(float(x),4) for x in q['at']])),tilt=q['tilt'],zero=q['zero'],full=q['full'],top=q['top']))
    m=bpy.data.materials.new('Cabin')
    for o in objs:o.data.materials.append(m);bpy.context.scene.collection.objects.link(o);o.select_set(True)
    if sh.dy:
        from mathutils import Matrix
        for o in objs:
            if o.name=='Interior': o.data.transform(Matrix.Translation((0,0,sh.dy)))
            else: o.location.z+=sh.dy
        for q in nd: q['at']['y']=round(q['at']['y']+sh.dy,4)
    save(sh,id_)
    x=lambda p:dict(x=round(float(p[0]),4),y=round(float(p[1])+sh.dy,4),z=round(float(p[2]),4));J['driverEye']=x(ey);J['driverSeat']=x(C['seat']);J['driverDoor']['z']=round(C['seat'][2]+.29,4);J['wheelHub']=x(hub);J['wheelTilt']=C['tilt'];J['needles']=nd;json.dump(J,open(sh.dir+id_+'.json','w'))
    print('  triangles',{o.name:len(o.data.polygons) for o in objs},os.path.getsize(sh.dir+id_+'_cabin.fbx')//1024,'KB')
def build_keep(A,id_):
    """the inside that came with the model stays; it gets pictures on its empty screens, hands, and a steering wheel that is only the wheel and turns around its middle"""
    sys.path.insert(0,os.path.dirname(os.path.dirname(os.path.abspath(__file__))));from doors import read,write,join,parts,U
    sh=Shell(A,id_);J=sh.J;K_=cars.KEEP[id_];O=bpy.data.objects;I,W=O['Interior'],O['SteeringWheel'];print('== keeps',id_);first=J.setdefault('oldHub',dict(J['wheelHub']))
    # the wheel: a circle through its rim, everything outside of it (gear lever, switches) goes to the inside
    X=read(W);q=np.array(W.matrix_world)[:3,3];P=U(X[0]-q);k=parts(P);c=P.mean(1);best=None
    for a in np.unique(k):
        s=k==a;lo,hi=P[s].min((0,1)),P[s].max((0,1))
        if s.sum()>40 and max(hi[:2]-lo[:2])>.10: best=np.r_[best,np.flatnonzero(s)] if best is not None else np.flatnonzero(s)
    v=P[best].reshape(-1,3)[:,:2];m=(v.min(0)+v.max(0))/2
    for _ in range(12): r=np.hypot(*(v-m).T);s=v[r>np.percentile(r,55)];z=np.linalg.lstsq(np.c_[2*s,np.ones(len(s))],(s**2).sum(1),rcond=None)[0];m=z[:2]
    rad=math.sqrt(z[2]+m@m);out=np.zeros(len(P),bool)
    for a in np.unique(k):
        s=k==a;b=P[s].reshape(-1,3);r=np.hypot(*(b[:,:2]-m).T)
        if r.max()>rad+.045 or (r.max()<rad*.7 and b[:,2].max()-b[:,2].min()>.12): out|=s
    if 'mark' in K_:                                    # our own mark on the middle of the steering wheel
        mx,my,rm=K_['mark'];mx+=m[0];my+=m[1];q_=P[~out].reshape(-1,3);mz=q_[np.argsort(np.hypot(q_[:,0]-mx,q_[:,1]-my))[:12]][:,2].min();B=Bag();u0=U(q[None])[0];round_pic(B,(u0[0]+mx,u0[1]+my,u0[2]+mz-.0012),(0,0,-1),rm,'wheel_mark',(32,32),31.5,24);o=obj('mk',B,tree(np.array([[[9,9,9],[9,9.1,9],[9.1,9,9]]],float)));bpy.context.scene.collection.objects.link(o);bpy.context.view_layer.update();X=join(X,read(o));out=np.r_[out,np.zeros(len(X[0])-len(out),bool)];bpy.data.objects.remove(o)
    R=tilt(J['wheelTilt']);hub=V3(*[first[a] for a in 'xyz']);Rb=np.array([[1,0,0],[0,R[2,2],-R[2,1]],[0,-R[1,2],R[1,1]]]);print('  wheel middle',m.round(3),'radius',round(rad,3),'taken out',int(out.sum()),'triangles')
    away=((X[0][out]-q)@Rb.T+q,X[1][out]@Rb.T,X[2][out],X[3][out]);new=hub+R@V3(m[0],m[1],0);shift=np.array([-m[0],0,m[1]]);write(W,(X[0][~out]-shift,X[1][~out],X[2][~out],X[3][~out]));W.location=(-new[0],-new[2],new[1])
    B=Bag();nd=[];hands=[];on=K_.get('on')
    for nm,at,t,w,*nv in K_['pics']: x0,y0,x1,y1=BOX[nm];nv=unit(V3(*nv[0])) if nv else -tilt(t)[:,2];pic(B,V3(*at)+nv*.0016,nv,w,w*(y1-y0)/(x1-x0),nm)
    T=tree(np.concatenate([sh.all,U(read(I)[0])]));bpy.context.view_layer.update()
    for i,(kind,n,(px,py),top) in enumerate(K_['hands']):
        nm,at,t,w=(on if n<0 else K_['pics'][n])[:4];x0,y0,x1,y1=BOX[nm];e=w/(x1-x0);R_=tilt(t);p=V3(*at)+R_@V3((px-(x1-x0)/2)*e,((y1-y0)/2-py)*e,-.0050);hands.append(obj(f'Needle{i}',needle(62*e),T,p,R_));nd.append(dict(kind=kind,at=dict(zip('xyz',[round(float(a),4) for a in p])),tilt=t,zero=-128,full=128,top=top))
    if K_.get('digits'):                                # an electric car shows its speed in figures: CabinGauges puts them here
        nm,at,t,w=K_['pics'][K_['digits'][0]][:4];(px,py),h=K_['digits'][1:];x0,y0,x1,y1=BOX[nm];e=w/(x1-x0);R_=tilt(t);p=V3(*at)+R_@V3((px-(x1-x0)/2)*e,((y1-y0)/2-py)*e,-.0040);b=Bag();b.add([[(-.001,-.001,0),(-.001,.001,0),(.001,.001,0)]],36,face=(0,0,-1));hands.append(obj(f'Needle{len(hands)}',b,T,p,R_));nd.append(dict(kind='digits',at=dict(zip('xyz',[round(float(a),4) for a in p])),tilt=t,size=round(h*e,4)))
    X=read(I);X=join(X,away) if out.any() else X
    if B.v: o=obj('new',B,T);bpy.context.scene.collection.objects.link(o);bpy.context.view_layer.update();X=join(X,read(o));bpy.data.objects.remove(o)
    write(I,X);mt=bpy.data.materials.new('Cabin')
    for o in list(O):
        if o not in(I,W) and o not in hands: bpy.data.objects.remove(o)
    for o in hands: bpy.context.scene.collection.objects.link(o)
    for o in O: o.data.materials.clear();o.data.materials.append(mt);o.select_set(True)
    save(sh,id_)
    x=lambda p:dict(x=round(float(p[0]),4),y=round(float(p[1]),4),z=round(float(p[2]),4));J['wheelHub']=x(new);J['driverEye']=x(K_['eye']);J['needles']=nd;J['oldInside']=True;json.dump(J,open(sh.dir+id_+'.json','w'));print('  triangles',{o.name:len(o.data.polygons) for o in O})
if __name__=='__main__':
    import n1,co,ge,on,da,ti,te,ki,std,de,ma,mz,closed
    for i in sys.argv[2:]: (build_keep if i in cars.KEEP else build)(sys.argv[1],i)
