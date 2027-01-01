"""Tells every triangle of a car which part it belongs to, so that bumpers, hood, boot, doors, mirrors and windows can come off in a crash,
and builds what is behind them (radiator, engine, boot floor).
   python3 parts.py <Assets> <id> [<id> ...]      changes Cars/Models/<id>.fbx, <id>_cabin.fbx (colour A = part) and <id>.json (parts)
Run it after doors.py, strip.py and detail.py, before far.py. The borders follow the gaps of the model (a flood from known places that hardly gets
over a gap); CUTS adds gaps where a model has none. Part numbers are those of CarPart in Scripts/Core/CarParts.cs."""
import bpy,sys,os,json,math,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra,connected_components
from scipy.spatial import cKDTree
from scipy import ndimage
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from doors import U,read,write,join
import fbx
from PIL import Image
REST,FRONT,BACK,HOOD,BOOT,DOORL,DOORR,MIRL,MIRR,WINF,WINB,WINL,WINR,WINDR,INNER,ALWAYS=range(16); COVER=16      # COVER: old sheets of the model behind the grille, only drawn while nothing is gone
NAMES=['rest','bumperF','bumperR','hood','boot','doorL','doorR','mirrorL','mirrorR','windF','windB','windL','windR','windDR','inner','always']
def back(P): return np.stack([-P[...,0],-P[...,2],P[...,1]],-1)
def tree(P): return BVHTree.FromPolygons([tuple(p) for p in P.reshape(-1,3)],[(3*k,3*k+1,3*k+2) for k in range(len(P))])
# heights on the rear face: in the boot lid, in the bumper; extra places: (part, 'side'|'rear'|'front'|'top', a, b): side y,z  rear/front x,y  top x,z (both sides of the car)
CAR=dict(
 nexia2=dict(boot=(.72,.85,.95),back=(.34,.45,.58)),
 nexia1=dict(boot=(.72,.85,.95),back=(.34,.45,.54),whole=[(REST,(-.80,.53,-2.29),(.80,1.05,-1.95)),(REST,(.77,.52,-1.99),(.82,.67,-1.70)),(REST,(-.82,.52,-1.99),(-.77,.67,-1.70)),(REST,(-.50,.25,-2.34),(-.40,.32,-2.0)),(BOOT,(-.66,.60,-2.32),(.66,1.065,-1.60))],fine=True),      # its new back is made of loose sheets: lid, grey panel, grip, badge and letters are the boot, the quarters and the band under the lamps stay
 gentra=dict(boot=(.66,.8,.95),back=(.36,.45,.52),more=[(BACK,'side',.45,-2.0),(BACK,'side',.55,-1.95),(REST,'side',.72,-1.75)]),
 lacetti=dict(boot=(.66,.8,.95),back=(.36,.45,.52),more=[(BACK,'side',.45,-2.0),(BACK,'side',.55,-1.95),(REST,'side',.72,-1.75)]),
 spark=dict(boot=(.74,.84,.95),back=(.3,.42,.58),more=[(REST,'side',.80,1.16),(REST,'side',.90,1.0),(FRONT,'side',.50,1.45),(FRONT,'side',.60,1.42),(FRONT,'side',.35,1.45),(BACK,'side',.60,-1.50),(BACK,'side',.68,-1.52),(BACK,'side',.45,-1.5),(FRONT,'front',.55,.55),(FRONT,'front',.62,.50),(FRONT,'front',.66,.58),(FRONT,'front',.60,.62)],zones=[(FRONT,(.30,.30,1.35),(1,.70,9),(HOOD,)),(BACK,(.45,.29,-9),(1,.60,-1.475),(REST,))]),
 tracker=dict(boot=(.80,.9,1.02),back=(.35,.5,.62),more=[(BACK,'side',.86,-1.86),(BACK,'side',.6,-1.85),(BACK,'side',.75,-1.75),(BACK,'rear',.73,.85),(BACK,'rear',.6,.6),(REST,'side',1.0,-1.55)]),
 equinox=dict(boot=(.72,.85,1.05),back=(.35,.5,.6),more=[(BACK,'side',.75,-1.85),(BACK,'side',.6,-1.9),(BACK,'side',.84,-1.98),(REST,'side',.95,-1.6)],zones=[(FRONT,(.6,.4,1.8),(1,.665,9),(REST,),True)]),
 nexia3=dict(boot=(.70,.8,.98),back=(.3,.42,.55),more=[(BACK,'side',.5,-1.95),(BACK,'side',.6,-1.95),(REST,'side',.85,-1.6)]),
 damas=dict(boot=(.62,.80,.95,1.08),back=(.40,.47),front=(.40,.47,.66),hood=False,zones=[(REST,(0,1.3,0),(.53,3,3),(DOORR,)),(REST,(0,0,-9),(9,9,9),(FRONT,BACK,BOOT)),(FRONT,(0,.30,1.495),(1,.715,9),(REST,)),(BACK,(0,.30,-9),(1,.527,-1.52),(REST,)),(BACK,(.56,.30,-9),(1,.668,-1.485),(REST,)),(BOOT,(0,.525,-9),(.552,1.80,-1.38),(REST,)),(BOOT,(0,1.03,-9),(.606,1.80,-1.38),(REST,)),(FRONT,(0,.38,1.495),(1,.70,9),(REST,),True),(BACK,(0,.38,-9),(1,.52,-1.5),(REST,),True)],more=[(FRONT,'side',.55,1.40),(FRONT,'side',.45,1.32),(FRONT,'side',.66,1.35),(REST,'front',.0,1.0),(REST,'front',.3,1.05),(REST,'front',.2,.8),(REST,'side',.6,-.9),(REST,'side',.64,1.15),(REST,'side',.9,1.45),(BACK,'rear',.62,.60),(BACK,'side',.60,-1.72),(BACK,'side',.45,-1.72),(BOOT,'rear',.45,1.12),(BOOT,'rear',.52,.68),(REST,'side',.9,-1.6),(REST,'side',1.3,-1.6)]),
 cobalt=dict(boot=(.68,.8,.95),back=(.3,.45,.56),zones=[(REST,(0,0,-1.65),(1,2,0),(BOOT,))]),                    # the frame of the rear window stays
 onix=dict(boot=(.74,.85,1.0),back=(.35,.5,.6)),
 tico=dict(lines=True,boot=(.60,.68,.80),back=(.27,.35,.44),front=(.27,.35,.43),more=[(BOOT,'rear',.522,1.069),(BOOT,'rear',.539,.99),(BOOT,'rear',.546,.95),(BOOT,'rear',.515,1.108),(BOOT,'rear',.555,.901),(REST,'rear',.569,1.051),(REST,'rear',.586,.973),(REST,'rear',.554,1.109),(REST,'rear',.601,.914),(REST,'rear',.59,.86)],zones=[(REST,(.44,.62,1.5),(.66,.80,1.95),(FRONT,),False,True)]),
 matiz=dict(lines=True,boot=(.62,.74,.88),back=(.28,.38,.50),front=(.28,.38,.52),more=[(REST,'side',.60,1.30),(REST,'side',.59,1.44),(FRONT,'side',.51,1.42),(FRONT,'side',.52,1.50),(FRONT,'side',.45,1.45)],whole=[(REST,(-.70,.58,1.10),(-.36,.92,1.64)),(REST,(.36,.58,1.10),(.70,.92,1.64))],zones=[(FRONT,(.36,.54,1.50),(.466,.646,9),(REST,),True),(BACK,(.60,0,-1.72),(.80,.50,-1.42),(REST,)),(BACK,(.38,0,-1.72),(.80,.40,-1.434),(REST,)),(REST,(.38,.60,1.10),(.70,.92,1.64),(COVER,FRONT,HOOD),False,True),(REST,(.60,.5405,1.33),(.80,.60,1.46),(FRONT,)),(REST,(.60,.5475,1.455),(.80,.60,1.545),(FRONT,)),(FRONT,(.60,.45,1.45),(.80,.5405,1.56),(REST,)),(REST,(0,.88,.55),(.66,1.08,.98),(HOOD,COVER),False,True)]),
 k5=dict(boot=(.74,.85,.97),back=(.3,.45,.56),arch=.07,whole=[(BOOT,(-.66,.60,-2.6),(.66,1.04,-2.33))],zones=[(COVER,(0,1.05,-2.26),(.70,1.079,-1.93),(REST,))]),      # chrome under the lid
 tesla=dict(electric=True,boot=(.72,.80,.95),back=(.3,.42,.55),hoodx=(0,.3,.38),roof=(.27,-.62),more=[(REST,'top',.57,-1.62),(REST,'top',.57,-1.2),(REST,'top',.66,-1.75),(REST,'top',.62,1.85),(REST,'top',.76,1.3)],whole=[(REST,(-.75,.88,-2.07),(.75,1.46,1.30))]),      # one glass from the hood to the boot: roof = where the windscreen ends and the rear window begins
 yuanup=dict(electric=True,twins=True,panel=.55,boot=(.78,.88,1.15),back=(.34,.42,.58),more=[(REST,'side',.86,-1.85),(REST,'side',1.12,-1.75),(REST,'side',.95,-1.6)],zones=[(REST,(.55,.36,-1.87),(1,1.0,-1.1),(BACK,BOOT))]),
 chazor=dict(twins=True,boot=(.76,.85,1.02),back=(.30,.42,.62)),
 han=dict(electric=True,twins=True,arch=.07,mirror=((.815,.985,.50),(1.1,1.2,.78)),boot=(.75,.86,1.03),back=(.28,.36,.55)),
 zeekr=dict(electric=True,twins=True,boot=(.76,.90,1.0),back=(.28,.42,.60),whole=[(REST,(-.88,.785,1.64),(-.57,.99,2.17)),(REST,(.57,.785,1.64),(.88,.99,2.17)),(HOOD,(-.06,.80,2.2),(.06,.87,2.31)),(BOOT,(-.672,.93,-2.55),(.672,1.16,-2.2))],zones=[(FRONT,(.35,.74,1.5),(1,1.0,2.4),(COVER,)),(BACK,(.5,.6,-2.45),(1,1.1,-1.8),(COVER,)),(REST,(.668,.962,-2.45),(1,1.15,-1.6),(BACK,),True)]),      # the main lamps sit in the bumper
 l07=dict(electric=True,seams=True,shelf=True,lines=True,panel=.999,wing=(.1,.35,.6),archz=(-.2,0),nose=.22,tail=.5,boot=(.68,.90,1.08),back=(.28,.42,.55),front=(.24,.36,.55,.65),more=[(REST,'side',.90,-1.70),(REST,'side',1.05,-1.90),(REST,'side',1.0,-1.86),(BACK,'side',.70,-2.0),(BACK,'side',.85,-2.1),(BACK,'side',.80,-1.85),(BACK,'side',.92,-2.2),(BACK,'rear',.75,.80),(BACK,'rear',.72,.92),(FRONT,'side',.77,1.65),(FRONT,'side',.70,1.80),(FRONT,'side',.80,1.75),(FRONT,'side',.60,1.95),(FRONT,'side',.55,2.1),(FRONT,'side',.68,2.2),(REST,'side',.87,1.60),(REST,'side',.90,1.50),(REST,'side',.86,1.45),(REST,'side',.80,1.53),(REST,'side',.836,1.586),(FRONT,'side',.785,1.575),(FRONT,'side',.79,1.60),(BACK,'side',.79,-1.72),(REST,'side',.80,-1.66),(REST,'side',.87,-1.74),(REST,'side',.93,-1.82),(HOOD,'top',.2,1.42),(HOOD,'top',.4,1.31),(HOOD,'top',.6,1.2),(HOOD,'top',.7,1.12),(HOOD,'top',.78,1.25),(HOOD,'top',.78,1.09),(REST,'top',.875,1.12),(REST,'top',.87,1.25),(REST,'top',.865,1.06),(REST,'side',.90,1.05),(REST,'side',.80,.96),(REST,'side',.94,.98),(REST,'side',.60,.95),(REST,'side',.40,.95)],whole=[(REST,(.46,.66,1.66),(.98,.90,2.28)),(REST,(-.98,.66,1.66),(-.46,.90,2.28)),(BOOT,(-.66,.985,-2.55),(.66,1.07,-2.2)),(REST,(.63,.935,-2.41),(.93,1.118,-1.88)),(REST,(-.93,.935,-2.41),(-.63,1.118,-1.88))],zones=[(REST,(.64,.948,-2.42),(.94,1.13,-1.88),(BACK,),True,True),(REST,(.40,.15,1.0),(.93,.78,1.79),(FRONT,),True,True)]),
 s07=dict(electric=True,seams=True,cowl=True,lines=True,panel=.999,wing=(.1,.35),nose=.35,boot=(.70,.85,.96),back=(.28,.36,.46),front=(.24,.36,.55,.70),hoodx=(0,.3,.55),more=[(REST,'side',.80,-2.0),(REST,'side',.65,-1.97),(REST,'side',.95,-1.95),(REST,'side',1.05,-2.0),(REST,'side',1.05,-1.8),(REST,'top',.86,1.45),(REST,'top',.86,1.2),(REST,'top',.87,1.6),(FRONT,'side',.70,2.0),(FRONT,'side',.85,1.90),(FRONT,'side',.50,2.0),(FRONT,'side',.40,2.02),(FRONT,'side',.90,1.77),(FRONT,'side',.93,1.70),(FRONT,'side',.60,1.95),(REST,'side',1.085,.85),(REST,'side',1.09,.89),(REST,'side',1.075,.84),(REST,'side',1.10,.87),(REST,'side',1.06,.86),(REST,'side',.345,.89),(REST,'side',.36,.88),(HOOD,'top',.765,.99),(HOOD,'top',.74,1.0),(HOOD,'top',.775,1.0),(REST,'top',.852,1.366),(REST,'top',.86,1.38)],whole=[(REST,(.40,.76,1.68),(.92,1.08,2.27)),(REST,(-.92,.76,1.68),(-.40,1.08,2.27)),(BOOT,(-.68,1.03,-2.4),(.68,1.11,-2.0))],zones=[(BACK,(.38,.49,-2.5),(.90,.62,-2.0),(BOOT,REST),True,True),(BACK,(.70,.20,-2.5),(1,.52,-1.92),(REST,),True,True),(FRONT,(0,.40,1.90),(.5,.55,2.4),(REST,)),(FRONT,(.5,.30,1.90),(1,.76,2.4),(REST,))]),
 malibu1=dict(lines=True,panel=.999,tail=.5,boot=(.78,.88,.98),back=(.3,.45,.56),sheets=[(BOOT,-.04,1.11,-2.285),(BOOT,-.051,1.042,-2.36),(REST,.84,.84,-1.90),(BACK,-.126,.619,-2.443),(FRONT,-.02,.86,2.13),(FRONT,-.01,.216,2.381),(DOORR,.904,.585,.246),(REST,.904,.585,-.261),((REST,HOOD,BACK),.1,1.44,-.3),(FRONT,.859,.525,1.769,1.62),(BACK,.86,.45,-1.765,1.62)],more=[(BACK,'side',.62,-1.745),(BACK,'side',.50,-1.765),(BACK,'side',.68,-1.75),(BACK,'side',.66,-1.67)]+[(REST,'side',y,z) for y,z in((.90,-1.75),(1.0,-1.7),(.95,-1.45),(.80,1.60),(.76,1.75),(.84,1.45),(.90,1.2),(.93,1.0),(.50,.99),(.35,.98))]+[(REST,'top',.78,1.0),(HOOD,'top',.70,1.06),(HOOD,'top',.70,1.25),(HOOD,'top',.60,1.15)],
  whole=[(REST,(.42,.55,1.40),(.93,.90,2.35)),(REST,(-.93,.55,1.40),(-.42,.90,2.35)),(REST,(.553,.66,-2.44),(.95,1.07,-1.75)),(REST,(-.95,.66,-2.44),(-.553,1.07,-1.75)),(BOOT,(.27,.72,-2.50),(.556,1.07,-2.16)),(BOOT,(-.556,.72,-2.50),(-.27,1.07,-2.16)),(BOOT,(-.18,1.05,-2.47),(.18,1.11,-2.20))]),
 malibu2=dict(boot=(.74,.85,1.0),back=(.3,.45,.56),more=[(HOOD,'top',.70,z) for z in(1.15,1.3,1.5,1.7,1.85)]))
# gaps the model does not have: box (Unity metres, both sides), place and direction of the plane; the strip becomes a dark line
CUTS=dict(
 han=[((.70,.70,1.0),(.95,1.10,1.80),(.885,0,1.79),(.9938,0,-.111)),((.73,.90,.98),(.815,1.10,1.06),(0,0,1.02),(0,0,1)),((.55,.96,-2.50),(.68,1.20,-1.97),(.613,0,0),(1,0,0)),((.60,.55,-2.16),(.98,.93,-1.72),(0,.89,-2.10),(0,.769,.639)),((.70,.50,1.74),(1,.80,1.92),(0,.74,1.86),(0,.316,-.949))],
 tesla=[((.40,.93,-2.20),(.68,1.25,-1.70),(.55,1.0,-1.97),(.957,0,.29)),((.66,.56,-2.14),(1,.90,-1.66),(0,.73,-1.90),(0,.838,.545)),((.66,.56,1.77),(1,.72,1.95),(0,.635,1.865),(0,.707,-.707)),((.37,.64,2.04),(.50,.82,2.16),(.44,0,2.105),(.64,0,-.77))],
 l07=[((.60,.87,-1.925),(1,.985,-1.806),(0,.92,-1.857),(0,.807,.590)),((.74,.85,1.00),(.86,1.08,1.150),(.829,0,1.145),(.974,0,-.226)),((.85,.74,1.48),(1.02,.80,1.552),(0,.791,1.546),(0,.864,-.504))],      # the ends of the gaps that the model does not have: rear bumper up to the lamp, hood back to the windscreen, front bumper down to the wheel
 matiz=[((.60,.49,1.22),(.80,.60,1.62),(.74,.5235,1.346),(0,.991,-.132))],
 gentra=[((.40,.40,-2.42),(.95,.80,-1.50),(0,.58,-1.55),(0,.98,.196))],
 lacetti=[((.40,.40,-2.42),(.95,.80,-1.50),(0,.58,-1.55),(0,.98,.196))],
 damas=[((-.1,.30,-1.90),(.70,.60,-1.50),(0,.527,0),(0,1,0)),((.55,1.03,-1.80),(.66,1.80,-1.40),(.605,0,0),(1,0,0)),((.45,.53,-1.80),(.60,1.03,-1.50),(.55,0,0),(1,0,0)),((.54,.95,-1.80),(.61,1.10,-1.50),(0,1.03,0),(0,1,0))],
 nexia3=[((.40,.40,-2.42),(.95,.85,-1.45),(0,.62,-1.50),(0,.986,.166))])
DROP=dict()                         # loose bits of the body completely in this box are left out (teeth of the door's frame on the pillar)
DARK=((3*32+16)/1024,16/1024)
def split(X,sel,p,n):
    """cuts the chosen triangles along a plane"""
    P,N,T,C=X; d=(P-p)@n; d[abs(d)<2e-4]=0; go=np.flatnonzero(sel&(d.min(1)<0)&(d.max(1)>0)); keep=np.ones(len(P),bool); keep[go]=False; out=[[],[],[],[]]
    for k in go:
        V=[(d[k,j],P[k,j],N[k,j],T[k,j],C[k,j]) for j in range(3)]
        for s in(1,-1):
            q=[]
            for a,b in zip(V,V[1:]+V[:1]):
                if s*a[0]>=0: q.append(a)
                if a[0]*b[0]<0: t=a[0]/(a[0]-b[0]); q.append((0.,)+tuple(u+(v-u)*t for u,v in zip(a[1:],b[1:])))
            for j in range(1,len(q)-1):
                for z in range(4): out[z].append(np.stack([q[0][z+1],q[j][z+1],q[j+1][z+1]]))
    if not len(go): return X
    return tuple(np.concatenate([a[keep],np.array(b)]) for a,b in zip(X,out))
def gap(X,lo,hi,p,n,w=.0045):
    """a dark line along the plane, inside the box, on both sides of the car"""
    n=np.array(n,float); n/=np.linalg.norm(n); p=np.array(p,float); lo,hi=np.array(lo,float),np.array(hi,float); fences=[]
    for s in(1,-1):
        f=np.array([s,1,1.]); a,b=np.minimum(lo*f,hi*f),np.maximum(lo*f,hi*f); q,m=p*f,n*f
        if s<0 and abs(n[0])<1e-6 and lo[0]<0: break                                             # goes across the middle already
        def inside(X): c=X[0].mean(1); k=X[3][:,0,2]*255//16; return ((c>a)&(c<b)).all(1)&((k==0)|(k==10))                 # not through the lamps
        for e in(-w/2,w/2): X=split(X,inside(X),q+m*e,m)
        on=inside(X)&(abs((X[0]-q)@m).max(1)<w/2+3e-4); X[2][on]=DARK; X[3][on]=np.array([.10,X[3][on][...,1].mean() if on.any() else 0,8/255,1.]); fences.append((a,b,q,m))
    return X,fences
def fences(lo,hi,p,n,w=.0045):
    n=np.array(n,float); n/=np.linalg.norm(n); p=np.array(p,float); lo,hi=np.array(lo,float),np.array(hi,float); r=[]
    for s in(1,-1):
        f=np.array([s,1,1.])
        if s<0 and abs(n[0])<1e-6 and lo[0]<0: break
        r.append((np.minimum(lo*f,hi*f),np.maximum(lo*f,hi*f),p*f,n*f))
    return r
def seams(X,paint,only=None):
    """models whose gaps are thin dark strips lying on a skin that goes on below them: cuts the skin along the middle of every strip; the strips become borders for the flood
    returns the triangles and the borders: ('seam', start, direction, length, outwards, across). only: borders found before, the skin is cut already"""
    if only is not None: return X,[('seam',np.array(a),np.array(d),l,np.array(n),np.cross(d,n)) for a,d,l,n in only]
    P,N,T,C=X; L=np.linalg.norm(P-P[:,[1,2,0]],axis=2); f=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); ar=np.linalg.norm(f,axis=1); h=ar/np.maximum(L.max(1),1e-9); k=C[:,0,2]*255//16; thin=~paint&(h<.0105)&(L.max(1)>2*h)&((k==0)|(k==10))
    f=f/np.maximum(ar[:,None],1e-12); f*=np.where((f*N.mean(1)).sum(1)<0,-1,1)[:,None]; q=np.round(P/2e-4).astype(np.int64); edge={}; S=[]; skin=np.flatnonzero(~thin); t=tree(P[skin]); key=lambda z,j: tuple(sorted((tuple(q[z,j]),tuple(q[z,(j+1)%3])))); at={}; nxt={}; nor={}
    for z in np.flatnonzero(thin):
        for j in range(3): edge.setdefault(key(z,j),[]).append(z)
    for z in np.flatnonzero(thin):                                                                   # the middle of the strip runs from one edge shared with the next piece of it to the other
        x=[j for j in range(3) if len(edge[key(z,j)])>1]; y=sorted((j for j in range(3) if j not in x),key=lambda j: L[z,j])
        if len(x)==1: x.append(y[0])
        if len(x)!=2: continue
        a,b=[(P[z,j]+P[z,(j+1)%3])/2 for j in x]; u,v=key(z,x[0]),key(z,x[1])
        if u==v: continue
        at[u],at[v]=a,b; nxt.setdefault(u,set()).add(v); nxt.setdefault(v,set()).add(u); nor[(u,v)]=nor[(v,u)]=f[z]
    def simple(i,j,W):                                                                               # as few straight pieces as follow the line within a millimetre
        a,b=W[i],W[j]; d=b-a; l=np.linalg.norm(d); m=[np.linalg.norm(np.cross(W[k]-a,d))/max(l,1e-9) for k in range(i+1,j)]
        if not m or max(m)<.0011: return [(i,j)]
        k=i+1+int(np.argmax(m)); return simple(i,k,W)+simple(k,j,W)
    done=set()
    for s in sorted(nxt,key=lambda s: len(nxt[s])==2):                                               # the ends first, closed lines last
        for w in list(nxt[s]):
            if (s,w) in done: continue
            K_=[s,w]; done|={(s,w),(w,s)}
            while len(nxt[K_[-1]])==2:
                o=[v for v in nxt[K_[-1]] if v!=K_[-2]]
                if not o or (K_[-1],o[0]) in done: break
                done|={(K_[-1],o[0]),(o[0],K_[-1])}; K_.append(o[0])
            W=np.array([at[v] for v in K_])
            for a,b in simple(0,len(K_)-1,W):
                l=np.linalg.norm(W[b]-W[a]); n=np.sum([nor[(K_[g],K_[g+1])]*np.linalg.norm(W[g+1]-W[g]) for g in range(a,b)],0)
                if l<.004 or np.linalg.norm(n)<1e-6: continue
                d=(W[b]-W[a])/l; n-=d*(n@d); n/=max(np.linalg.norm(n),1e-9); hit=0
                for g in(.2,.5,.8): r=t.ray_cast(Vector(W[a]+(W[b]-W[a])*g+n*.006),Vector(-n),.024); hit+=r[0] is not None and bool(paint[skin[r[2]]])
                if hit>1: S.append((W[a],d,l,n,np.cross(d,n)))
    for o,d,l,n,m in S:                                                                              # only the skin that the strip really covers is cut
        P=X[0]; k=X[3][:,0,2]*255//16; c=P-o; u,v,w=c@d,c@m,c@n; L=np.linalg.norm(P-P[:,[1,2,0]],axis=2).max(1); go=np.flatnonzero((v.min(1)<-1.4e-3)&(v.max(1)>1.4e-3)&(u.min(1)<l)&(u.max(1)>0)&(abs(w).min(1)<.30)&((k==0)|(k==10))&(np.linalg.norm(np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]),axis=1)>L*.0105)); sel=np.zeros(len(P),bool)
        for z in go:
            x=[]
            for i in range(3):
                a_,b_=v[z,i],v[z,(i+1)%3]
                if a_*b_<0: x.append((u[z,i]+(u[z,(i+1)%3]-u[z,i])*a_/(a_-b_),w[z,i]+(w[z,(i+1)%3]-w[z,i])*a_/(a_-b_)))
            if len(x)<2: continue
            (u0,w0),(u1,w1)=sorted(x)[0],sorted(x)[-1]; g=np.linspace(max(u0,0),min(u1,l),4)
            if g[0]<g[-1]-1e-4 and u1-u0>1e-6 and (abs(w0+(w1-w0)*(g-u0)/(u1-u0))<.009).any(): sel[z]=True
        if sel.any(): X=split(X,sel,o,m)
    return X,[('seam',)+q_ for q_ in S]
def leaf(S,D,N,belt,side):
    """the outside of a front door between the gap before it and the gap behind it: function of places on that side of the car; D, N: triangles of the driver's door as it is"""
    S=[z for z in S if z[1][0]*side>.5]; E=np.array([[z[1],z[1]+z[2]*z[3]] for z in S]); g=np.arange(len(S))             # which strips hang together
    for i,j in cKDTree(E.reshape(-1,3)).query_pairs(.004): u,v=g[i//2],g[j//2]; g[g==u]=v
    small=[(lambda h: h[2]>.06 and h[1]<.09)(np.ptp(E[g==k].reshape(-1,3),axis=0)) for k in g]                       # the outline of a flasher or of a handle is not the edge of the door
    c=D.mean(1); s=(N.mean(1)[:,0]<-.2)&(c[:,1]<belt); mid=D[s&(c[:,1]>.5)&(c[:,1]<.85)].reshape(-1,3)[:,2]; low=np.percentile(D[s].reshape(-1,3)[:,1],1); high=[np.ptp(E[g==k][...,1])>.12 for k in g]; e,far=(np.concatenate([np.zeros((0,3))]+[z[1]+z[2]*np.linspace(0,z[3],12)[:,None] for z,o,h in zip(S,small,high) if not o and h==w and abs(z[2][1])>.55 and z[1][1]<belt+.03]) for w in(True,False)); top=[belt]
    def line(z):
        y=np.arange(low-.02,belt+.03,.01)
        def fit(q):
            k=np.round((q[:,1]-y[0])/.01).astype(int); ok=[v for v in range(len(y)) if (k==v).any()]; a=np.array([np.median(q[k==v][:,2]) for v in ok]); u=y[ok]; r=np.interp(y,u,a)
            for m,w in((y<u[0],slice(0,5)),(y>u[-1],slice(-5,None))): f=np.polyfit(u[w],a[w],1); r[m]=np.polyval(f,y[m])
            return r,u[-1]
        q=e[abs(e[:,2]-z)<.13]; r,_=fit(q); r,t=fit(np.concatenate([q,far[abs(far[:,2]-np.interp(far[:,1],y,r))<.02]])); top.append((t,float(np.interp(t,y,r)),float((r[-1]-np.interp(t,y,r))/max(y[-1]-t,.01)))); return lambda v: np.interp(v,y,r)      # short strips count only where they continue the long ones
    f,b=line(mid.max()),line(mid.min()); at_=lambda q: (q[:,2]<f(q[:,1]))&(q[:,2]>b(q[:,1]))&(q[:,1]>low); at_.top,z,m=top[1]; at_.tip=(np.array([0,at_.top,z]),np.array([0,-m,1.])/np.hypot(m,1)); return at_,low
def same(X,lab,S,D,N,belt,paint):
    """the right door reaches from gap to gap, as the driver's door does"""
    at,low=leaf(S,D,N,belt,1); P=X[0]; c=P.mean(1); n=X[1].mean(1)[:,0]; k=X[3][:,0,2]*255//16; s=(c[:,0]>.6)&(n>.2)&(c[:,1]<belt)&np.isin(lab,(REST,DOORR,FRONT,HOOD))&((k==0)|(k==10)); q=at(c); lab[s&q&(paint|(c[:,0]>.80))]=DOORR; up=c[:,1]>at.top-.01; lab[((s&(paint|~up))|((c[:,0]>.6)&paint&(c[:,1]>belt-.05)&(c[:,1]<belt+.035)&(c[:,2]>c[s&q][:,2].max()-.15)))&~q&(lab==DOORR)]=REST; return lab
def outline(D,step=.01):
    """what the driver's door covers, seen from the side: picture of z, y"""
    z0,y0=-2.6,-.1; im=np.zeros((230,520),bool)
    for t in D:
        a=(t[:,2]-z0)/step,(t[:,1]-y0)/step; x0,x1,v0,v1=int(a[0].min()),int(a[0].max())+1,int(a[1].min()),int(a[1].max())+1; gx,gy=np.meshgrid(np.arange(x0,x1+1),np.arange(v0,v1+1)); p=np.stack([a[0],a[1]],1); e=(p[1,0]-p[0,0])*(p[2,1]-p[0,1])-(p[2,0]-p[0,0])*(p[1,1]-p[0,1])
        if abs(e)<1e-9: continue
        u=((gx-p[0,0])*(p[2,1]-p[0,1])-(p[2,0]-p[0,0])*(gy-p[0,1]))/e; v=((p[1,0]-p[0,0])*(gy-p[0,1])-(gx-p[0,0])*(p[1,1]-p[0,1]))/e; q=(u>=-.02)&(v>=-.02)&(u+v<=1.02); im[gy[q].clip(0,229),gx[q].clip(0,519)]=True
    im=ndimage.binary_fill_holes(ndimage.binary_closing(im,iterations=2)); return lambda c,k: (ndimage.binary_dilation(im,iterations=k) if k>0 else ndimage.binary_erosion(im,iterations=-k) if k<0 else im)[((c[:,1]-y0)/step).astype(int).clip(0,229),((c[:,2]-z0)/step).astype(int).clip(0,519)]
def graph(X,fences=()):
    """neighbours of the triangles and how hard it is to get from one to the next: gaps are deep, dark and sharp"""
    P,N,T,C=X; n=len(P); c=P.mean(1); f=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); ar=np.linalg.norm(f,axis=1); f/=np.maximum(ar[:,None],1e-12); s=np.sign((f*N.mean(1)).sum(1)); s[s==0]=1; f*=s[:,None]
    _,w=np.unique(np.round(P.reshape(-1,3)/4e-4).astype(np.int64),axis=0,return_inverse=True); w=w.reshape(-1,3); e=np.concatenate([w[:,[0,1]],w[:,[1,2]],w[:,[2,0]]]); e.sort(1); key=e[:,0].astype(np.int64)*(w.max()+1)+e[:,1]; tri=np.tile(np.arange(n),3)
    ao=np.concatenate([C[:,[0,1],0].mean(1),C[:,[1,2],0].mean(1),C[:,[2,0],0].mean(1)]); o=np.argsort(key,kind='stable'); k=key[o]; same=np.flatnonzero(k[1:]==k[:-1]); a,b=tri[o][same],tri[o][same+1]; dark=np.minimum(ao[o][same],ao[o][same+1])
    ang=np.degrees(np.arccos(np.clip((f[a]*f[b]).sum(1),-1,1))); deep=((c[b]-c[a])*f[a]).sum(1)>1e-4; cost=np.linalg.norm(c[a]-c[b],axis=1)+.0005+np.where(ang>25,np.where(deep,.35,.10)*np.minimum(1,(ang-25)/40),0)+np.clip(.55-dark,0,1)*.8
    for lo,hi,q,m in [z for z in fences if len(z)==4]: i=((c>lo-.01)&(c<hi+.01)).all(1); g=(c-q)@m; cost+=np.where(i[a]&i[b]&(np.sign(g[a])!=np.sign(g[b])),4,0)
    S=[z[1:] for z in fences if len(z)!=4]
    if S:                                                                                           # an edge under a strip is a border
        v=P.reshape(-1,3); first=np.zeros(w.max()+1,int); first[w.ravel()]=np.arange(3*n); me=(v[first[e[o][same][:,0]]]+v[first[e[o][same][:,1]]])/2; dirs=v[first[e[o][same][:,1]]]-v[first[e[o][same][:,0]]]; dirs/=np.maximum(np.linalg.norm(dirs,axis=1),1e-9)[:,None]
        at=np.concatenate([z[0]+z[1]*np.arange(0,z[2]+.0029,.003)[:,None] for z in S]); of=np.concatenate([np.full(len(np.arange(0,z[2]+.0029,.003)),k) for k,z in enumerate(S)]); O_,D_,L_,N_,M_=[np.array(z) for z in zip(*S)]; r,j=cKDTree(at).query(me,k=6); hit=np.zeros(len(me),bool)
        for k in range(6): z=of[j[:,k]]; q=me-O_[z]; hit|=(r[:,k]<.012)&(abs((q*M_[z]).sum(1))<1.5e-3)&((q*D_[z]).sum(1)>-.0015)&((q*D_[z]).sum(1)<L_[z]+.0015)&(abs((dirs*D_[z]).sum(1))>.9)
        cost+=np.where(hit,4,0)
    comp=connected_components(coo_matrix((np.ones(len(a)),(a,b)),(n,n)),directed=False)[1]; return c,f,ar/2,a,b,cost,comp
def pieces(P,on=None,step=5e-5):
    """which triangles hang together over their edges, welded finely; on: only these, each of the others is alone"""
    n=len(P); w=np.unique(np.round(P.reshape(-1,3)/step).astype(np.int64),axis=0,return_inverse=True)[1].reshape(-1,3); e=np.sort(np.concatenate([w[:,[0,1]],w[:,[1,2]],w[:,[2,0]]]),1); k=e[:,0]*(w.max()+1)+e[:,1]; o=np.argsort(k,kind='stable'); t=np.tile(np.arange(n),3)[o]; s=np.flatnonzero(np.diff(k[o])==0); a,b=t[s],t[s+1]
    if on is not None: g=on[a]&on[b]; a,b=a[g],b[g]
    return connected_components(coo_matrix((np.ones(len(a)),(a,b)),(n,n)),directed=False)[1]
def body(i,X,J,G,D,fences,paint):
    """part of every triangle of the near body (D = the driver's door in its place)"""
    P,N,T,C=X; c,f,ar,a,b,cost,comp=graph(X,fences); n=len(P); K=CAR[i]; t=tree(P); q=P.reshape(-1,3)
    if K.get('lines'): thin=~paint&(2*ar/np.linalg.norm(P-P[:,[1,2,0]],axis=2).max(1)<.009); cost=cost+2*(thin[a]!=thin[b])          # the model has its gaps as thin dark strips
    lo,hi=q.min(0),q.max(0); W=[np.array([v['x'],v['y'],v['z']]) for v in J['wheels']]; R=J['wheelRadius']; seed={}
    def ray(lab,p,d):
        h=t.ray_cast(Vector(p),Vector(d),6)
        if h[0] is not None: seed[h[2]]=lab
    def put(lab,how,u,v):
        for s in(1,-1):
            if how=='side': ray(lab,(s*2,u,v),(-s,0,0))
            else: ray(lab,(s*u,v,-4 if how=='rear' else 4) if how!='top' else (s*u,4,v),dict(rear=(0,0,1),front=(0,0,-1),top=(0,-1,0))[how])
    g=G.reshape(-1,3); w=g[(g[:,2]>0)&(abs(g[:,0])<.35)&(g[:,1]>.6)]; cowl=w[w[:,1].argmin(),2]; r=g[(g[:,2]<-.6)&(abs(g[:,0])<.3)]; rb=r[r[:,1].argmin()]; zf,zr=J['boundsMax']['z'],J['boundsMin']['z']
    if K.get('hood',True):
        for x in K.get('hoodx',(0,.3,.5)):
            for u in(.12,.35,.6,.8): put(HOOD,'top',x,cowl+(zf-cowl)*u*.88+.04)
    for x in(0,.3,.55):
        for y in K.get('front',(.26,.34,.42)): put(FRONT,'front',x,y)
        for y in K['back']: put(BACK,'rear',x,y)
    put(FRONT,'side',.40,(zf+W[0][2]+R)/2+.05); put(BACK,'side',.42,(zr+W[2][2]-R)/2-.05)
    for x in(0,.3):
        for y in K['boot']: put(BOOT,'rear',x,y)
        if rb[2]-zr>.3:
            for u in(.25,.6): put(BOOT,'top',x,zr+(rb[2]-zr)*u)
    for z in(-.8,-.4,0,.3): put(REST,'top',0,z); put(REST,'top',.4,z)
    for w in(W[0],W[2]):
        for dz in K.get('archz',(-.2,0,.2)) if w is W[0] else (-.2,0,.2): put(REST,'side',w[1]+R+(min(.13,K.get('arch',.13)) if w is W[0] else .13),w[2]+dz)
    for z in(-.6,-.2,.2,.6): put(REST,'side',.24,z)
    for u in K.get('wing',(.1,.35,.6,.85)): put(REST,'side',W[0][1]+R+K.get('arch',.16),W[0][2]-R+R*2.2*u)                 # the front wing, above the wheel
    for m in K.get('more',()): put(*m)
    # the right door is the driver's door in the mirror; only a band along its edge is left to the flood
    door=outline(D); side=(c[:,0]>.45)&(abs(f[:,0])>.35); skin=np.percentile(D[...,0][D[...,1]<.8],3); outer=side&(c[:,0]>abs(skin)-.12)
    dz=D[...,2].min(),D[...,2].max(); near=outer&(c[:,2]>dz[0]-.35)&(c[:,2]<dz[1]+.30)
    if K.get('twins'):                                                                                    # both sides of the model are the same mesh: the edge of the right door is exactly that of the left one
        m_=np.array([-1.,1,1]); tw=lambda Q: cKDTree(Q.mean(1)*m_).query(c)[0]<.003; mine=(c[:,0]>.3)&(c[:,2]>dz[0]-.35)&(c[:,2]<dz[1]+.30); isd,isb=tw(D),tw(P[c[:,0]<-.3])
        for k in np.flatnonzero(mine&side&isb&~isd&door(c,8)): seed.setdefault(k,REST)
        for k in np.flatnonzero(mine&isd): seed[k]=DOORR
        near&=~(isd|isb)
    for k in np.flatnonzero(near&door(c,-4)): seed[k]=DOORR
    for k in np.flatnonzero(near&~door(c,4)): seed.setdefault(k,REST)
    sd=np.array(list(seed)); m=np.zeros(n,int); m[sd]=[seed[k] for k in sd]; M=coo_matrix((np.r_[cost,cost],(np.r_[a,b],np.r_[b,a])),(n,n)).tocsr(); dist,_,src=dijkstra(M,indices=sd,min_only=True,return_predecessors=True); lab=np.where(np.isfinite(dist),m[np.maximum(src,0)],-1)
    # loose pieces: large ones that are nearly one part become it completely, small ones follow what they sit on, lamps stay on the car
    out=lab.copy(); u,ci,cn=np.unique(comp,return_inverse=True,return_counts=True); A=np.bincount(ci,ar); main=A.argmax(); big=(A[ci]>(.10 if 'panel' in K else .25))&(lab>=0); kd=cKDTree(c[big]); L=lab[big]; code=np.floor(C[:,0,2]*255/16).astype(int); lamp=(code>0)&(code!=10)
    for k in np.argsort(-A):
        if k==main: continue
        j=np.flatnonzero(ci==k); ok=lab[j]>=0
        if lamp[j].mean()>.05 and A[k]<.6:                                                       # fog lamps and reflectors go with the bumper they sit in, head and tail lamps stay
            _,z=kd.query(c[j],k=8); v=np.bincount(L[z].ravel(),minlength=16)/z.size; e=FRONT if P[j][...,2].mean()>0 else BACK; q=P[lab==e]
            out[j]=e if A[k]<.05 and v[e]>.72 and len(q) and P[j][...,1].max()<np.percentile(q[...,1],88)-.02 else REST; continue
        if A[k]>(.10 if 'panel' in K else .25) and ok.any():                                     # panel: the model is made of separate sheets
            v=np.bincount(lab[j][ok],ar[j][ok],minlength=16)
            if v.max()>K.get('panel',.9)*v.sum(): out[j]=v.argmax()
            else: out[j[~ok]]=v.argmax()
            continue
        _,z=kd.query(c[j],k=6); v=np.bincount(L[z].ravel(),minlength=16); lb=v.argmax()
        if lb==HOOD: lb=REST if P[j][...,2].min()<cowl+.12 else FRONT if P[j][...,2].max()>zf-.32 and P[j][...,1].mean()<P[lab==HOOD][...,1].max()-.10 else HOOD      # wipers stay, the grille goes with the bumper
        out[j]=lb
    # a skin that is cut through at its gaps: every painted sheet between them is one part, its lips at the wheel arches too. sheets: (part or parts that may be on it, a point on it, from which z on)
    own=np.zeros(n,bool)
    if K.get('sheets'):
        sh=pieces(P,paint); pk=np.flatnonzero(paint); ps=tree(P[pk])
        for l_,x_,y_,z_,*from_ in K['sheets']:
            for s in(1,-1):
                h=ps.find_nearest(Vector((x_*s,y_,z_)),.06)                                          # the driver's door is not in the body
                if h[0] is None: continue
                j=sh==sh[pk[h[2]]]; own|=j
                if type(l_) is tuple: out[j&~np.isin(out,l_)]=l_[0]
                else: out[j&(abs(c[:,2])>(from_[0] if from_ else 0))]=l_
    # the insides of the wheel arches stay, and so does the floor
    for w in W: rr=np.hypot(c[:,1]-w[1],c[:,2]-w[2]); out[~own&(rr<R*1.50)&(np.sign(c[:,0])==np.sign(w[0]))&(abs(c[:,0])<abs(w[0])+.06)&(abs(c[:,0])>.42)&(abs(f[:,0])<.8)&((rr<R*1.3)|(c[:,1]<w[1]+R*.6))&((out==FRONT)|(out==BACK))]=REST
    out[(abs(f[:,1])>.7)&(c[:,1]<.33)&(c[:,2]<zf-.32)&(c[:,2]>zr+.32)]=REST; out[(out==FRONT)&(c[:,2]<W[0][2]+R*K.get('nose',.75))]=REST; out[(out==DOORR)&(c[:,0]<.35)]=REST; out[(out==BACK)&(c[:,2]>W[2][2]-R*K.get('tail',.75))]=REST; out[out<0]=REST
    # sheets behind the bumpers are not part of them; the strip under the rear window belongs to the boot lid
    y1=np.percentile(P[out==FRONT][...,1],60) if (out==FRONT).any() else 0; out[(out==FRONT)&(abs(f[:,1])>.6)&(c[:,2]<zf-.27)&(abs(c[:,0])<abs(W[0][0])-.02)]=COVER; out[(out==BACK)&(abs(f[:,1])>.6)&(c[:,2]>zr+.27)&(abs(c[:,0])<abs(W[0][0])-.02)]=COVER
    deep=~paint&~lamp&(abs(c[:,0])<abs(W[0][0])-.06); out[(out==FRONT)&deep&(c[:,2]<zf-.36)]=COVER; out[(out==BACK)&deep&(c[:,2]>zr+.36)]=COVER          # and neither are the linings of the wheel arches
    if rb[2]-zr>.3: bt=P[out==BOOT].reshape(-1,3); xb=np.percentile(abs(bt[:,0]),90)-.04; out[(out==REST)&(c[:,2]<rb[2]+.05)&(c[:,2]>bt[:,2].max()-.14)&(abs(c[:,0])<xb)&(c[:,1]>bt[:,1].max()-.14)&(P[...,1].max(1)<rb[1]+.03)]=BOOT
    for k,w in K.get('wide',{}).items(): out[(out==k)&(abs(c[:,0])>w)]=REST
    if K.get('fine'): comp=pieces(P)
    for k,lo_,hi_ in K.get('whole',()):                                                                 # every loose piece that lies completely in this box, lamps too (a light band across the boot lid)
        for z in np.unique(comp[((c>lo_)&(c<hi_)).all(1)]): j=comp==z; out[j]=k if ((P[j]>np.array(lo_))&(P[j]<np.array(hi_))).all() else out[j]
    for k,lo_,hi_,only,*o in K.get('zones',()): q=np.abs(c*[1,0,0])+c*[0,1,1]; out[((q>=lo_)&(q<=hi_)).all(1)&np.isin(out,only)&~(lamp&(k!=REST)&(not(o and o[0])))&~(paint&(len(o)>1 and o[1]))]=k          # and: lamps too, only what is not painted (the bowls of the lamps)
    # a second painted sheet close under the hood would show as white teeth over the engine
    if (out==HOOD).any():
        h=P[out==HOOD]; th=tree(h); z0,z1=h[...,2].min(),h[...,2].max()
        for k in np.flatnonzero((out==REST)&paint&(c[:,2]>z0-.05)&(c[:,2]<z1)&(abs(c[:,0])<.8)):
            if th.ray_cast(Vector(c[k]+[0,.003,0]),Vector((0,1,0)),.03)[0] is not None: out[k]=COVER
    return out,comp,c,f,ar,cowl
def buried(P,ask,extra=()):
    """which of the asked triangles nobody can see from outside of the closed car (backs are not drawn, windows are looked through)"""
    Q=np.concatenate([P,*extra]); t=tree(Q); F=-np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0]); D=[(math.cos(e)*math.sin(a),math.sin(e),math.cos(e)*math.cos(a)) for e in(-.1,.15,.45,.8,1.2) for a in np.arange(0,6.28,.524)]+[(0,1,0)]; r=[]
    for k in ask:
        L=np.linalg.norm(F[k]); n=F[k]/max(L,1e-12); m=P[k].mean(0); free=False
        for q in(m,*(m*.25+P[k]*.75)):
            for d in D:
                if n@np.array(d)<.02 or d[2]*m[2]<-.3: continue                                  # not through the cabin: there the dashboard or the back seat is in the way
                o=q+n*8e-4
                for _ in range(6):
                    h=t.ray_cast(Vector(o),Vector(d),8)
                    if h[0] is None: free=True; break
                    if any(F[j[2]]@np.array(d)>0 for j in t.find_nearest_range(h[0],6e-4)): break                  # front and back of a sheet often lie in one place
                    o=np.array(h[0])+np.array(d)*8e-4
                if free: break
            if free: break
        if not free: r.append(k)
    return np.array(r,int)
def mirrors(P,lab,part,mir,ci,glass,box=None):
    """what stands out beside the front of the window is the mirror (glass = the window of this door)"""
    on=lab==part; c=P.mean(1); s=np.sign(np.median(c[on][:,0])); belt,front=glass[...,1].min(),glass[...,2].max(); a=np.linalg.norm(np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]),axis=1); low=on&(c[:,1]<belt-.13)&(c[:,1]>belt-.6)
    o=np.sort(s*P[low][...,0].ravel()); skin=o[int(len(o)*.97)] if len(o) else .7; near=on&(c[:,2]>front-.48)&(c[:,2]<front+.25)&(c[:,1]>belt-.16)&(c[:,1]<belt+.42); far=near&(s*c[:,0]>skin-.012*(c[:,1]>belt-.02))&(s*P[...,0].max(1) if s>0 else -P[...,0].min(1)).__gt__(skin)
    if box: q=c*[s,1,1]; far|=on&((q>box[0])&(q<box[1])).all(1)                             # a mirror that is one piece with the door
    if not far.any(): return lab
    for k in np.unique(ci[near]):
        j=on&(ci==k)
        if a[j].sum()>1e-6 and a[j&far].sum()>.45*a[j].sum() and a[j].sum()<.7: far|=j
    q=P[far].reshape(-1,3)
    if (s*q[:,0]).max()-skin<.06: return lab
    lab=lab.copy(); lab[far]=mir; lo,hi=q.min(0)-.012,q.max(0)+.012                       # and loose pieces that lie completely in its box
    for k in np.unique(ci[(lab==REST)&((c>lo)&(c<hi)).all(1)]):
        j=ci==k
        if ((P[j]>lo)&(P[j]<hi)).all() and s*P[j][...,0].max()>skin-.01 if s>0 else ((P[j]>lo)&(P[j]<hi)).all() and -P[j][...,0].min()>skin-.01: lab[j]=mir
    return lab
def frame(P,lab,door,glass):
    """the window frame of the right door: what lies where the driver's door has its frame, in the mirror"""
    m=np.array([-1.,1.,1.]); belt=glass[...,1].min(); t=tree(door[door.mean(1)[:,1]>belt-.05]*m); c=P.mean(1); p=np.concatenate([P,c[:,None]],1)
    for k in np.flatnonzero((lab==REST)&(c[:,0]>.4)&(c[:,1]>belt-.02)&(P[...,2].max(1)<glass[...,2].max()+.35)&(P[...,2].min(1)>glass[...,2].min()-.2)):
        if all(t.find_nearest(Vector(q),.022)[0] is not None for q in p[k]): lab[k]=DOORR
def windows(G,D,roof=None):
    """which window: every piece of glass by where it is and where it looks (D = window of the driver's door, the right one is its mirror picture)"""
    dz=D[...,2].min(),D[...,2].max()
    c,f,ar,a,b,cost,comp=graph((G,G*0+1,None,np.ones((len(G),3,4)))); f=np.cross(G[:,1]-G[:,0],G[:,2]-G[:,0]); lab=np.zeros(len(G),int)
    for k in np.unique(comp):
        j=np.flatnonzero(comp==k); q=G[j].reshape(-1,3); lo,hi=q.min(0),q.max(0); m=(lo+hi)/2; n=abs(f[j]).sum(0); n/=np.linalg.norm(n)+1e-12
        if abs(q[:,0]).min()<.12 and roof: lab[j]=np.where(c[j][:,2]>roof[0],WINF,np.where(c[j][:,2]<roof[1],WINB,REST))                          # a roof of glass stays
        elif abs(q[:,0]).min()<.12: lab[j]=REST if n[1]>.97 or (n[1]>.9 and lo[1]>G[...,1].max()-.12) else WINF if m[2]>0 else WINB       # over the middle of the car
        elif ar[j].sum()<.012 or hi[1]<G[...,1].max()-.5: lab[j]=REST                                                                          # glass of a lamp
        elif m[0]<0: lab[j]=WINL
        else: lab[j]=np.where(c[j][:,2]>dz[0]-.012,WINDR,WINR) if min(hi[2],dz[1])-max(lo[2],dz[0])>.3 else WINR
    return lab
def follow(P,ref,lab):
    """parts of a simpler body: what is nearest on the near one, most of three places in each triangle"""
    t=tree(ref); W=((1/3,1/3,1/3),(.7,.15,.15),(.15,.7,.15),(.15,.15,.7)); r=np.zeros((len(P),len(W)),int)
    for j,w in enumerate(W):
        for k,x in enumerate(np.tensordot(P,np.array(w),((1,),(0,)))): h=t.find_nearest(Vector(x),.25); r[k,j]=lab[h[2]] if h[0] is not None and lab[h[2]]!=COVER else REST
    return np.array([np.bincount(q,minlength=17).argmax() for q in r])
def give(X,lab): q=np.asarray(lab); q=np.where(q==REST,ALWAYS,np.where(q==COVER,0,q)); C=X[3].copy(); C[...,3]=((q*16+8)/255.)[:,None]; return X[0],X[1],X[2],C
# ------------------------------------------------------------------ what is behind the panels
def cell(A,M,rgb,paint=0,metal=0,smooth=.4):
    """the place in the row of plain colours that is most like this"""
    b=(9,None)
    for k in range(32):
        a,m=A[-16,k*32+16,:3]/255.,M[-16,k*32+16]/255.; d=np.abs(a-np.array(rgb)).sum()*(0 if paint and m[0]>.5 else 1)+2*abs(m[0]-paint)+.7*abs(m[1]-metal)+.25*abs(m[3]-smooth)+2*m[2]
        if d<b[0]: b=(d,k)
    return b[1]
class Kit:
    """flat pieces with their colour and shade; Unity axes"""
    def __init__(s,cells): s.P=[]; s.N=[]; s.T=[]; s.C=[]; s.cells=cells
    def quad(s,p,col,ao,face=None,n=None):
        """four corners (or a grid row), shade per corner; turned towards face"""
        p=np.array(p,float); ao=np.full(4,ao) if np.isscalar(ao) else np.array(ao,float); f=np.cross(p[1]-p[0],p[2]-p[0])+np.cross(p[2]-p[0],p[3]-p[0]); f/=max(1e-9,np.linalg.norm(f)); q=[(0,1,2),(0,2,3)]
        if face is not None and f@(np.array(face,float)-p.mean(0))<0: q=[(0,2,1),(0,3,2)]; f=-f
        u=((s.cells[col]*32+16)/1024,16/1024)
        for t in q:
            t=list(t); s.P.append(p[t]); s.N.append(np.tile(f,(3,1)) if n is None else np.array(n,float)[t]); s.T.append(np.tile(u,(3,1))); s.C.append(np.stack([ao[t],np.full(3,.30),np.full(3,8/255.),np.ones(3)],1))
    def box(s,lo,hi,col,ao=(.25,.8),top=None,skip=''):
        """ao: shade at the bottom and at the top"""
        x0,y0,z0=lo; x1,y1,z1=hi; m=(np.array(lo)+np.array(hi))/2; a,b=ao; o=lambda *q: 2*np.array(q)-m
        F=dict(t=((x0,y1,z0),(x1,y1,z0),(x1,y1,z1),(x0,y1,z1)),f=((x0,y0,z1),(x1,y0,z1),(x1,y1,z1),(x0,y1,z1)),b=((x0,y0,z0),(x1,y0,z0),(x1,y1,z0),(x0,y1,z0)),l=((x0,y0,z0),(x0,y0,z1),(x0,y1,z1),(x0,y1,z0)),r=((x1,y0,z0),(x1,y0,z1),(x1,y1,z1),(x1,y1,z0)))
        for k,q in F.items():
            if k in skip: continue
            c=np.mean(q,0); s.quad(q,(top or col) if k=='t' else col,b if k=='t' else (a,a,b,b),face=2*c-m)
    def tube(s,pts,r,col,n=6,ao=.6):
        pts=np.array(pts,float); a=np.arange(n)*2*math.pi/n; L=[]
        for i,p in enumerate(pts):
            d=pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]; d/=np.linalg.norm(d); u=np.cross(d,(0,1,0) if abs(d[1])<.9 else (1,0,0)); u/=np.linalg.norm(u); v=np.cross(d,u); L.append(p+r*(np.cos(a)[:,None]*u+np.sin(a)[:,None]*v))
        for i in range(len(pts)-1):
            for j in range(n):
                k=(j+1)%n; m=(pts[i]+pts[i+1])/2; q=(L[i][j],L[i][k],L[i+1][k],L[i+1][j]); nn=[(L[i][j]-pts[i])/r,(L[i][k]-pts[i])/r,(L[i+1][k]-pts[i+1])/r,(L[i+1][j]-pts[i+1])/r]; c=np.mean(q,0); s.quad(q,col,[ao*(.62+.38*x[1]) for x in nn],face=2*c-m,n=nn)
    def drum(s,c,r,h,col,cap=None,n=10,ao=.6):
        """standing cylinder"""
        a=np.arange(n)*2*math.pi/n; c=np.array(c,float); e=np.stack([np.cos(a),0*a,np.sin(a)],1)
        for j in range(n):
            k=(j+1)%n; q=(c+r*e[j],c+r*e[k],c+r*e[k]+(0,h,0),c+r*e[j]+(0,h,0)); s.quad(q,col,(ao*.5,ao*.5,ao,ao),face=c+e[j]*9,n=(e[j],e[k],e[k],e[j])); s.quad((c+(0,h,0),c+r*e[j]+(0,h,0),c+r*e[k]+(0,h,0),c+(0,h,0)),cap or col,ao,face=c+(0,9,0))
    def out(s):
        P=np.array(s.P); ok=np.linalg.norm(np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]),axis=1)>1e-7; return back(P[ok])[:,::-1],back(np.array(s.N)[ok])[:,::-1],np.array(s.T)[ok][:,::-1],np.array(s.C)[ok][:,::-1]
def inner(i,P,lab,J,A,M,cowl):
    """engine bay, radiator, beams behind the bumpers, floor of the boot: shown once something in front of it is gone"""
    c=lambda *a,**k: cell(A,M,*a,**k); K=Kit(dict(paint=c((1,1,1),paint=1,smooth=.8),dark=c((.06,.06,.06),smooth=.35),rubber=c((.03,.03,.03),smooth=.15),alu=c((.55,.55,.55),metal=1,smooth=.5),steel=c((.30,.30,.30),metal=.8,smooth=.45),grey=c((.35,.33,.30),smooth=.3),red=c((.45,.03,.03),smooth=.6)))
    W=[np.array([v['x'],v['y'],v['z']]) for v in J['wheels']]; R=J['wheelRadius']; zf,zr=J['boundsMax']['z'],J['boundsMin']['z']; t=tree(P)
    def down(x,z,y=2.2,d=(0,-1,0)): h=t.ray_cast(Vector((x,y,z)),Vector(d),3); return h[0][1] if h[0] is not None else None
    fr=P[lab==FRONT].reshape(-1,3); face=lambda x,y: (lambda h: h[0][2] if h[0] is not None else zf-.1)(t.ray_cast(Vector((x,y,zf+1)),Vector((0,0,-1)),2)); yb=.5*(np.percentile(fr[:,1],15)+np.percentile(fr[:,1],85)) if len(fr) else .5; yb=float(np.clip(yb,.42,.56)); nose=lambda x: min(face(x,yb+.03),face(x,yb-.05),face(x,yb+.10))
    hood=P[lab==HOOD]
    # beam in front
    X=np.linspace(-.56,.56,7); B=[np.array([x,yb,nose(x)-.085-.02*(abs(x)>.5)]) for x in X]
    for a,b in zip(B,B[1:]):
        for y0,y1,o in((-.055,.055,0),):
            q=lambda p,y,z: p+np.array([0,y,z]); s_=[(q(a,y0,0),q(b,y0,0),q(b,y1,0),q(a,y1,0)),(q(a,y1,0),q(b,y1,0),q(b,y1,-.05),q(a,y1,-.05)),(q(a,y0,0),q(b,y0,0),q(b,y0,-.05),q(a,y0,-.05)),(q(a,y0,-.05),q(b,y0,-.05),q(b,y1,-.05),q(a,y1,-.05))]; m=(a+b)/2+np.array([0,0,-.025])
            for w,ao in zip(s_,(.8,.7,.4,.35)): K.quad(w,'alu',ao,face=2*np.mean(w,0)-m)
    if len(hood):
        h=hood.reshape(-1,3); hz0,hz1=h[:,2].min(),h[:,2].max(); hw=lambda z: (lambda q: np.percentile(abs(q[:,0]),97) if len(q) else .6)(h[abs(h[:,2]-z)<.12]); top=lambda x,z: (lambda q: (q if q is not None else .8)-.045)(down(x,z))
        zs=min(nose(.0),nose(.35),nose(-.35))-.21; z0=max(cowl-.02,hz0-.02); Z=np.linspace(z0,zs,7); xw=[max(.45,min(hw(z)-.035,abs(W[0][0])-.02)) for z in Z]; y0=.27
        for s in(1,-1):
            for a in range(6):
                q=[(s*xw[a],y0,Z[a]),(s*xw[a+1],y0,Z[a+1]),(s*xw[a+1],top(s*(xw[a+1]-.02),Z[a+1]),Z[a+1]),(s*xw[a],top(s*(xw[a]-.02),Z[a]),Z[a])]; K.quad(q,'paint',(.12,.12,.55,.55),face=(0,.6,(Z[a]+Z[a+1])/2))
            if CAR[i].get('electric'): continue
            x=s*(xw[3]-.10); K.drum((x,.35,W[0][2]-.02),.105,top(x,W[0][2]-.02)-.37,'paint','rubber',ao=.6); K.drum((x,top(x,W[0][2]-.02)-.022,W[0][2]-.02),.035,.02,'steel',n=8,ao=.8)
        wall=lambda x: max(top(x*.97,z0+d) for d in(.03,.06,.10))       # not through the gap in front of the windscreen
        for a,b in zip(np.linspace(-xw[0],xw[0],5),np.linspace(-xw[0],xw[0],5)[1:]): K.quad([(a,y0,z0),(b,y0,z0),(b,wall(b),z0),(a,wall(a),z0)],'dark',(.15,.15,.6,.6),face=(0,.5,zf))
        K.quad([(-xw[3],y0,z0),(xw[3],y0,z0),(xw[3],y0,zs+.10),(-xw[3],y0,zs+.10)],'rubber',.10,face=(0,9,z0))
        # radiator in its frame
        rx=min(.42,xw[6]-.10); ty=min(top(0,zs),top(rx,zs)); K.box((-rx,.33,zs-.035),(rx,ty-.075,zs+.025),'dark',(.25,.5))
        for k in range(9): y=.36+(ty-.13-.36)*k/8; K.quad([(-rx+.02,y,zs+.028),(rx-.02,y,zs+.028),(rx-.02,y+.016,zs+.028),(-rx+.02,y+.016,zs+.028)],'steel',.55,face=(0,y,9)); 
        K.box((-xw[6]-.03,ty-.075,zs-.045),(xw[6]+.03,ty-.02,zs+.035),'paint',(.5,.75)); K.box((-xw[6],.25,zs-.03),(xw[6],.33,zs+.03),'paint',(.3,.5))
        for s in(1,-1): K.box((min(s*rx,s*(xw[6]+.02)),.33,zs-.03),(max(s*rx,s*(xw[6]+.02)),ty-.075,zs+.0),'paint',(.25,.6)); a=np.interp(.42,X[X>=0],[b[2] for b in B if b[0]>=-1e-6]); K.box((s*.42-.045,yb-.045,zs),(s*.42+.045,yb+.045,a-.04),'steel',(.35,.6))
        if CAR[i].get('electric'):                                      # no engine: a cover under the hood with a second boot in it
            L=zs-z0; row=[z0+.02,z0+.26*L,z0+.80*L,zs-.02]; tub=.36; col=lambda k: (-xw[min(6,int(round(6*(row[k]-z0)/L)))]+.02,-tub,0,tub,xw[min(6,int(round(6*(row[k]-z0)/L)))]-.02)
            for a in range(3):
                for b in range(4):
                    if a==1 and b in(1,2): continue
                    p=[(col(a)[b],row[a]),(col(a)[b+1],row[a]),(col(a+1)[b+1],row[a+1]),(col(a+1)[b],row[a+1])]; K.quad([(x,top(x,z),z) for x,z in p],'dark',(.55,.55,.7,.7),face=(0,9,row[a]))
            low=min(top(x,z) for x in(-tub,0,tub) for z in row[1:3])-.30; q=[(-tub,row[1]),(0,row[1]),(tub,row[1]),(tub,row[2]),(0,row[2]),(-tub,row[2])]; m=(0,low+.2,(row[1]+row[2])/2)
            for (x0,z_0),(x1,z_1) in zip(q,q[1:]+q[:1]): K.quad([(x0*.94,low,z_0),(x1*.94,low,z_1),(x1,top(x1,z_1),z_1),(x0,top(x0,z_0),z_0)],'dark',(.18,.18,.55,.55),face=m)
            K.quad([(-tub*.94,low,row[1]),(tub*.94,low,row[1]),(tub*.94,low,row[2]),(-tub*.94,low,row[2])],'rubber',(.2,.2,.32,.32),face=(0,9,m[2])); K.drum((xw[5]-.10,top(xw[5]-.10,row[2]+.04)+.002,row[2]+.04),.03,.02,'grey',n=8,ao=.9)
        else:                                                           # engine, gearbox, battery, filter, hoses
            L=zs-.06-z0; ez0,ez1=z0+.20*L,z0+.68*L; ey=min(top(x,z) for x in(-.25,0,.25) for z in(ez0,ez1))-.035; K.box((-.30,.34,ez0),(.20,ey-.10,ez1),'alu',(.15,.5)); K.box((-.27,ey-.10,ez0+.02),(.17,ey-.012,ez1-.03),'dark',(.4,.85)); K.box((-.20,ey-.012,(ez0+ez1)/2-.035),(.10,ey-.002,(ez0+ez1)/2+.035),'alu',(.8,.9)); K.drum((-.21,ey-.012,ez0+.06),.028,.02,'rubber',n=8,ao=.9)
            K.box((.20,.34,ez0+.05),(.40,ey-.22,ez1-.06),'steel',(.12,.4))
            for k in range(4): x=-.22+k*.105; K.tube([(x,ey-.13,ez1-.02),(x,ey-.10,ez1+.05),(x,ey-.20,ez1+.09)],.022,'dark',5,.6)
            bx=xw[4]-.27; by=min(top(bx,zs-.30),top(bx+.2,zs-.30),top(bx+.2,zs-.12))-.03; K.box((bx,by-.20,zs-.31),(bx+.21,by-.02,zs-.13),'dark',(.25,.7),'grey'); K.box((bx+.02,by-.02,zs-.29),(bx+.05,by-.004,zs-.26),'red',(.8,.9)); K.box((bx+.16,by-.02,zs-.29),(bx+.19,by-.004,zs-.26),'rubber',(.8,.9))
            fx=-xw[4]+.05; fy=min(top(fx,zs-.32),top(fx+.2,zs-.12),top(fx,zs-.12))-.03; K.box((fx,fy-.20,zs-.34),(fx+.23,fy,zs-.12),'dark',(.25,.75)); K.tube([(fx+.20,fy-.07,zs-.22),(fx+.29,fy-.05,zs-.20),(-.16,fy-.06,ez1+.02),(-.14,ey-.12,ez1-.06)],.034,'rubber',6,.6); K.tube([(rx-.08,ty-.10,zs-.04),(rx-.10,ty-.09,zs-.12),(.22,ey-.16,ez1-.02)],.022,'rubber',6,.6)
            wx=-xw[1]+.06; wy=min(top(wx,Z[1]),top(wx+.12,Z[1]+.1))-.03; K.box((wx,wy-.13,Z[1]-.03),(wx+.15,wy,Z[1]+.10),'grey',(.4,.8)); K.drum((wx+.07,wy,Z[1]+.03),.026,.018,'rubber',n=8,ao=.9)
    else: K.box((-.60,.32,B[3][2]-.16),(.60,.70,B[3][2]-.12),'paint',(.3,.6))
    # behind: beam, panel, floor of the boot
    br=P[lab==BACK].reshape(-1,3); tail=lambda x,y: (lambda h: h[0][2] if h[0] is not None else zr+.1)(t.ray_cast(Vector((x,y,zr-1)),Vector((0,0,1)),2)); yr=float(np.clip(.5*(np.percentile(br[:,1],15)+np.percentile(br[:,1],85)) if len(br) else .5,.42,.56)); zb=max(tail(x,yr+d) for x in(-.3,0,.3) for d in(-.05,.03))
    K.box((-.58,yr-.055,zb+.07),(.58,yr+.055,zb+.12),'steel',(.5,.75))
    for s in(1,-1): K.box((s*.42-.04,yr-.04,zb+.12),(s*.42+.04,yr+.04,zb+.21),'steel',(.35,.55))
    bt=P[lab==BOOT].reshape(-1,3)
    if len(bt):
        ys=max(yr+.08,bt[:,1].min()+.01); w=min(.60,np.percentile(abs(bt[:,0]),96)); zp=zb+.20; K.quad([(-w-.06,.28,zp),(w+.06,.28,zp),(w+.06,ys,zp),(-w-.06,ys,zp)],'paint',(.2,.2,.55,.55),face=(0,.5,-9)); K.box((-w,ys-.04,zp-.01),(w,ys,zp+.05),'dark',(.5,.75))
        z1=min(W[2][2]+.35,-.55); yf=ys-.16; sw=min(w,abs(W[2][0])-J['tyreWidth']*.5-.04)
        K.quad([(-sw,yf,zp),(sw,yf,zp),(sw,yf,z1),(-sw,yf,z1)],'rubber',(.45,.45,.25,.25),face=(0,9,zp)); K.quad([(-w,yf,zp+.04),(w,yf,zp+.04),(w,ys,zp+.04),(-w,ys,zp+.04)],'dark',(.3,.3,.6,.6),face=(0,yf,9))
        if bt[:,1].max()<J['boundsMax']['y']-.25:                       # a boot of its own: walls, and the back of the seats
            yt=bt[:,1].max()-.06
            for s in(1,-1): K.quad([(s*sw,yf,zp),(s*sw,yf,z1),(s*(sw+.04),yt,z1),(s*(sw+.04),yt-.05,zp)],'dark',(.25,.2,.45,.55),face=(0,yf,zp))
            K.quad([(-sw-.03,yf,z1),(sw+.03,yf,z1),(sw+.03,yt,z1),(-sw-.03,yt,z1)],'dark',(.2,.2,.35,.35),face=(0,yf,zp))
    return K.out()
def shelf(P,G,A,M,z0):
    """a strongly bent windscreen leaves its corners far behind the wall of the engine bay: a dark cover from its lower edge to that wall, seen once the hood is gone"""
    K=Kit(dict(dark=cell(A,M,(.06,.06,.06),smooth=.35))); g=G[(G[...,2].min(1)>0)&(G[...,1].min(1)>.6)]; _,w=np.unique(np.round(g.reshape(-1,3)/5e-4).astype(int),axis=0,return_inverse=True); w=w.reshape(-1,3); R=g.reshape(-1,3); I=np.arange(len(R)).reshape(-1,3)
    e=np.concatenate([w[:,[0,1]],w[:,[1,2]],w[:,[2,0]]]); o=np.concatenate([I[:,[0,1]],I[:,[1,2]],I[:,[2,0]]]); s=np.sort(e,1); _,k,n=np.unique(s[:,0].astype(np.int64)*(w.max()+1)+s[:,1],return_index=True,return_counts=True); o=o[k[n==1]]; b=np.concatenate([R[o[:,0]]*(1-v)+R[o[:,1]]*v for v in np.linspace(0,1,25)])      # its border
    t=tree(P); X=np.linspace(0,abs(b[:,0]).max()-.012,14)
    for s in(1,-1):
        e=[]; h=[]
        for x in X: q=b[abs(b[:,0]*s-x)<.012]; q=q[q[:,2].argmax()]; e.append(q[1:]); v=t.ray_cast(Vector((s*x*.97,2.2,z0+.03)),Vector((0,-1,0)),3); h.append((v[0][1] if v[0] is not None else .9)-.05)
        q=lambda k: [(s*X[k],e[k][0]-.002,e[k][1]+.002),(s*X[k],min(h[k],e[k][0]+.01),z0+.004)]
        for a in range(13):
            if min(e[a][1],e[a+1][1])>z0: continue
            (a0,a1),(b0,b1)=q(a),q(a+1); K.quad([a0,b0,b1,a1],'dark',(.35,.35,.6,.6),face=(s*X[a],9,z0))
    return K.out()
def cowlsheet(P,lab,A,M):
    """a dark sheet under the rear edge of the hood: without it the driver looks through the car between the wipers and the dashboard"""
    K=Kit(dict(dark=cell(A,M,(.05,.05,.05),smooth=.3))); h=P[lab==HOOD].reshape(-1,3); x=np.linspace(0,np.percentile(abs(h[:,0]),99.5),7); e=[]
    for a in x: q=h[abs(abs(h[:,0])-a)<.05]; e.append(q[q[:,2].argmin()][1:])
    e=np.array(e); e=np.stack([np.interp(x,x,e[:,0]),np.interp(x,x,e[:,1])],1); x=np.r_[x,x[-1]+.07]; e=np.concatenate([e,[2*e[-1]-e[-2]]]) if len(e)>1 else e
    for s in(1,-1):
        for a in range(len(x)-1): K.quad([(s*x[a],e[a,0]-.004,e[a,1]+.006),(s*x[a+1],e[a+1,0]-.004,e[a+1,1]+.006),(s*x[a+1],e[a+1,0]-.20,e[a+1,1]+.012),(s*x[a],e[a,0]-.20,e[a,1]+.012)],'dark',(.6,.6,.2,.2),face=(s*x[a],e[a,0]+.1,-9))
    return K.out()
def lining(A,i,J,D,belt):
    """the inner side of the front doors moves with them: the right one gets the number of its door, the left one is a thing of its own (DoorCard)"""
    f=A+'/Cars/Models/'+i+'_cabin.fbx'
    if not os.path.exists(f): return
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); O=bpy.data.objects; pv=J['doorPivot']; bpy.context.view_layer.update(); o=O['Interior']; X=read(o); P=U(X[0]); q=P.reshape(-1,3); made='DoorCard' in O
    if made: t=tree(U(read(O['DoorCard'])[0])*np.array([-1,1,1])); r=np.array([t.find_nearest(Vector(p),.013)[0] is not None for p in q]).reshape(-1,3).all(1); l=np.zeros(len(P),bool)
    else:
        e=D.reshape(-1,3); z0,z1=np.percentile(e[:,2],2),np.percentile(e[:,2],98); y0=np.percentile(e[:,1],2); t=tree(D); near=lambda s: np.array([s*p[0]>.45 and z0<p[2]<z1 and y0+.02<p[1]<belt+.03 and t.find_nearest(Vector((-s*p[0],p[1],p[2])),DEEP.get(i,.13))[0] is not None for p in q]).reshape(-1,3).all(1); r,l=near(1),near(-1)
    C=X[3].copy(); C[...,3]=np.where(r[:,None],(DOORR*16+8)/255.,1.); X=(X[0],X[1],X[2],C)
    if l.any():
        c=o.copy(); c.data=o.data.copy(); c.name='DoorCard'; bpy.context.scene.collection.objects.link(c); c.location=(-pv['x'],-pv['z'],pv['y']); bpy.context.view_layer.update(); write(c,tuple(a[l] for a in X))
    write(o,tuple(a[~l] for a in X)); fbx.save(f); print('LINING',i,'made' if made else 'cut out','left',int(l.sum()),'right',int(r.sum()),'of',len(P),flush=True)
DEEP=dict()                                                                       # how far the lining of a door is from the door itself
def table(X,G,DX,J):
    """for the game: where each part is, how large, and around what it turns"""
    r=[]; v=lambda q: dict(zip('xyz',[round(float(a),3) for a in q]))
    P,lab=X; g,gl=G; d,dl=DX
    for k in range(1,14):
        q=np.concatenate([a[b==k].reshape(-1,3) for a,b in((P,lab),(g,gl),(d,dl)) if (b==k).any()] or [np.zeros((0,3))])
        if len(q)<6: continue
        lo,hi=np.percentile(q,.5,axis=0),np.percentile(q,99.5,axis=0); m,z=(lo+hi)/2,hi-lo; hinge=m.copy(); axis=(1,0,0)
        if k==HOOD: e=q[q[:,2]<lo[2]+.12]; hinge=np.array([0,np.median(e[:,1]),lo[2]])
        elif k==BOOT: e=q[q[:,2]>hi[2]-.10] if hi[1]<J['boundsMax']['y']-.25 else q[q[:,1]>hi[1]-.08]; hinge=np.array([0,np.median(e[:,1]),np.median(e[:,2])+.02])
        elif k==DOORL: hinge=np.array([J['doorPivot'][a] for a in 'xyz']); axis=(0,1,0)
        elif k==DOORR: hinge=np.array([-J['doorPivot']['x'],J['doorPivot']['y'],J['doorPivot']['z']]); axis=(0,1,0)
        elif k in(FRONT,BACK): hinge=np.array([hi[0]-.04,m[1],m[2]]); axis=(0,0,1)
        r.append(dict(part=int(k),center=v(m),size=v(np.maximum(z,.02)),hinge=v(hinge),axis=v(axis)))
    return r
def main(A,ids):
    for i in ids:
        f=A+'/Cars/Models/'+i+'.fbx'; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); O=bpy.data.objects; J=json.load(open(f[:-3]+'json')); pv=J['doorPivot']
        for n in('Door_LOD0','Door_LOD1','DoorGlass'):
            if n in O and O[n].location.length<1e-4: O[n].location=(-pv['x'],-pv['z'],pv['y'])
        bpy.context.view_layer.update(); u=lambda n: (lambda X:(U(X[0]),U(X[1]),X[2],X[3]))(read(O[n])); w=lambda X:(back(X[0]),back(X[1]),X[2],X[3]); old=lambda X: tuple(q[X[3][:,0,3]*255//16!=INNER] for q in X)
        A_,M_=np.array(Image.open(f[:-4]+'_albedo.png').convert('RGB')).astype(float),np.array(Image.open(f[:-4]+'_mask.png').convert('RGBA')).astype(float)
        X=old(u('Body_LOD0')); D=u('Door_LOD0'); DG=u('DoorGlass'); G=u('Glass'); G=split(G,G[0].mean(1)[:,0]>.3,np.array([0,0,DG[0][...,2].min()-.012]),np.array([0,0,1.])); 
        for z in CAR[i].get('roof',()): G=split(G,abs(G[0].mean(1)[:,0])<9,np.array([0,0,z]),np.array([0,0,1.]))
        F=[]
        if not J.get('cut'):                                                      # the added gaps only once
            for g in CUTS.get(i,()): X,q=gap(X,*g); F+=q
        else: F=[z for g in CUTS.get(i,()) for z in fences(*g)]
        painted=lambda X: (lambda t_: M_[((1-t_[:,1])*1024).astype(int).clip(0,1023),(t_[:,0]*1024).astype(int).clip(0,1023),0]>128)(X[2].mean(1))
        if CAR[i].get('seams'): X,q=seams(X,painted(X),J.pop('gaps',None)); F+=q; low=leaf(q,D[0],D[1],DG[0][...,1].min(),1)[1]; z=X[0].mean(1); X=split(X,(z[:,0]>.6)&(X[1].mean(1)[:,0]>.2)&(z[:,2]>-.5)&(z[:,2]<1.1)&~painted(X),np.array([0,low,0]),np.array([0,1.,0]))
        paint=painted(X)
        for lo_,hi_ in DROP.get(i,()):
            k_=graph(X)[6]; stay=np.ones(len(X[0]),bool)
            for z in np.unique(k_[((X[0].mean(1)>lo_)&(X[0].mean(1)<hi_)).all(1)]): j=k_==z; q=X[0][j]; stay[j]=not(((q>np.array(lo_))&(q<np.array(hi_))).all() and np.linalg.norm(np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]),axis=1).sum()/2<.006)
            print('dropped',int((~stay).sum())); X=tuple(q[stay] for q in X); paint=paint[stay]
        lab,comp,c,n,ar,cowl=body(i,X,J,G[0],np.concatenate([D[0],DG[0]]),F,paint); right=DG[0]*np.array([-1,1,1]); e=np.concatenate([D[0],DG[0]]).reshape(-1,3); out=(X[0][...,2].min(1)<e[:,2].min()-.03)|(X[0][...,2].max(1)>e[:,2].max()+.05)|(X[0][...,1].min(1)<e[:,1].min()-.04); lab[(lab==DOORR)&out]=REST; lab=same(X,lab,[z for z in F if len(z)!=4],D[0],D[1],DG[0][...,1].min(),paint) if CAR[i].get('seams') else lab; frame(X[0],lab,D[0],DG[0]); lab=mirrors(X[0],lab,DOORR,MIRR,comp,right,CAR[i].get('mirror')); dl=mirrors(D[0],np.full(len(D[0]),DOORL),DOORL,MIRL,graph(D)[6],DG[0],CAR[i].get('mirror')); gl=windows(G[0],DG[0],CAR[i].get('roof'))
        new=inner(i,X[0],lab,J,A_,M_,cowl); m=X[0].mean(1); W=J['wheels']; g=G[0].reshape(-1,3); g=g[abs(g[:,0])<.35]; low=np.where(m[:,2]>0,g[(g[:,2]>0)&(g[:,1]>.6)][:,1].min(),g[g[:,2]<-.6][:,1].min()); bay=(abs(m[:,0])<.85)&(m[:,1]>.40)&((m[:,2]>cowl-.30)|(m[:,2]<W[2]['z']-.05)); code=np.floor(X[3][:,0,2]*255/16).astype(int); ask=(lab==REST)&bay&~((code>0)&(code!=10))
        roof=tree(np.concatenate([X[0],G[0][gl==WINF]]))
        for k in np.flatnonzero(ask&paint&(abs(m[:,0])<.68)&(m[:,2]>0)&(m[:,2]<J['boundsMax']['z']-.25)):          # painted sheets under the hood or the windscreen
            if roof.ray_cast(Vector(m[k]+[0,.02,0]),Vector((0,1,0)),.6)[0] is not None: lab[k]=COVER
        ask&=lab==REST
        for z,o in((m[:,1]<low,(G[0][np.isin(gl,(WINF,WINB))],)),(m[:,1]>=low,())): lab[buried(X[0],np.flatnonzero(ask&z),(D[0],new[0])+o)]=COVER          # below the windows the glass counts as closed (the dashboard is behind it): old sheets under the hood and in the boot
        new=join(new,shelf(X[0],G[0],A_,M_,max(cowl-.02,X[0][lab==HOOD][...,2].min()-.02))) if CAR[i].get('shelf') else new; new=give(new,np.full(len(new[0]),INNER)); near_=join(w(give(X,lab)),new)
        if CAR[i].get('cowl'): q=cowlsheet(X[0],lab,A_,M_); near_=join(near_,give(q,np.full(len(q[0]),REST)))
        write(O['Body_LOD0'],near_); write(O['Door_LOD0'],w(give(D,dl))); write(O['Glass'],w(give(G,gl))); write(O['DoorGlass'],w(give(DG,np.full(len(DG[0]),DOORL))))
        # the simpler bodies take the parts from the near one; their windows are painted on
        near=np.concatenate([X[0],G[0]]); nl=np.concatenate([lab,np.where(gl==REST,REST,gl)])
        for k in(1,2,3): Y=old(u(f'Body_LOD{k}')); y=follow(Y[0],near,nl); core_=(Y[3][...,0].max(1)<.13)&(Y[3][...,1].max(1)<.11); y[core_]=ALWAYS; Y=w(give(Y,y)); write(O[f'Body_LOD{k}'],join(Y,new) if k==1 else Y)
        if 'Door_LOD1' in O: Y=u('Door_LOD1'); write(O['Door_LOD1'],w(give(Y,follow(Y[0],np.concatenate([D[0],DG[0]]),np.concatenate([dl,np.full(len(DG[0]),DOORL)])))))
        J['parts']=table((X[0],lab),(G[0],gl),(np.concatenate([D[0],DG[0]]),np.concatenate([dl,np.full(len(DG[0]),DOORL)])),J); J['cut']=True; J['tris'].update({n:len(O[n].data.polygons) for n in O.keys() if n in J['tris']}); fbx.save(f); json.dump(J,open(f[:-3]+'json','w'))
        lining(A,i,J,np.concatenate([D[0],DG[0]]),DG[0][...,1].min())
        print('PARTS',i,'body',len(X[0]),'behind',len(new[0]),{NAMES[q['part']]:tuple(q['size'].values()) for q in J['parts']},flush=True)
def cabins(A,ids):
    """only the inside is new: gives the right door its lining again"""
    for i in ids:
        f=A+'/Cars/Models/'+i+'.fbx'; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); O=bpy.data.objects; J=json.load(open(f[:-3]+'json')); D,G=U(read(O['Door_LOD0'])[0]),U(read(O['DoorGlass'])[0]); lining(A,i,J,np.concatenate([D,G]),G[...,1].min())
if __name__=='__main__': cabins(sys.argv[2],sys.argv[3:]) if sys.argv[1]=='--lining' else main(sys.argv[1],sys.argv[2:])
