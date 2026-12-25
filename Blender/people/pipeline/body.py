"""Assembles a MakeHuman character from the CC0 data: macro morphs, fitted clothes, skin weights."""
import numpy as np, functools, sys
sys.path.insert(0,'/home/claude/work/life/src')
import mh, rast
B=mh.Base()
def macro(gender,age,muscle=.5,weight=.5,height=.5,prop=.5,race=(.55,.45,0),cup=.5,firm=.5):
    """gender 1 = male; age 0..1 (0.1875 child ~11, 0.5 = 25 y, 1 = 90 y); race = caucasian, asian, african. Returns {target: weight}"""
    g={'male':gender,'female':1-gender}
    if age<.5:
        baby=max(0,1-age*5.333); young=max(0,(age-.1875)*3.2); child=max(0,min(1,5.333*age)-young); old=0
    else: baby=child=0; old=max(0,age*2-1); young=1-old
    a={'baby':baby,'child':child,'young':young,'old':old}
    def three(v,n): mx=max(0,v*2-1); mn=max(0,1-v*2); return {'min'+n:mn,'average'+n:1-mx-mn,'max'+n:mx}
    m=three(muscle,'muscle'); w=three(weight,'weight'); h={'minheight':max(0,1-height*2),'maxheight':max(0,height*2-1)}
    p={'uncommonproportions':max(0,1-prop*2),'idealproportions':max(0,prop*2-1)}
    r={'caucasian':race[0],'asian':race[1],'african':race[2]}
    out={}
    def add(n,v):
        if v>1e-4 and n in B.t: out[n]=out.get(n,0)+v
    c=three(cup,'cup'); fi=three(firm,'firmness')
    for gn,gv in g.items():
        for an,av in a.items():
            for rn,rv in r.items(): add(f'macrodetails/{rn}-{gn}-{an}',gv*av*rv)
            for mn,mv in m.items():
                for wn,wv in w.items():
                    k=gv*av*mv*wv
                    add(f'macrodetails/universal-{gn}-{an}-{mn}-{wn}',k)
                    for hn,hv in h.items(): add(f'macrodetails/height/{gn}-{an}-{mn}-{wn}-{hn}',k*hv)
                    for pn,pv in p.items(): add(f'macrodetails/proportions/{gn}-{an}-{mn}-{wn}-{pn}',k*pv)
                    if gn=='female':
                        for cn,cv in c.items():
                            for fn,fv in fi.items(): add(f'breast/{gn}-{an}-{mn}-{wn}-{cn}-{fn}',k*cv*fv)
    return out
def shape(targets):
    p=B.pos.copy()
    for n,w in targets.items():
        i,d=B.target(n); p[i]+=d*w
    return p
def joint(p,name): return p[B.joints[name]].mean(0)
class Proxy:
    def __init__(s,file):
        m,a=mh.pack(file); s.m=m; s.id=m['id']; s.refs=a['refs'].reshape(-1,3).astype(int); s.w=a['weights'].reshape(-1,3).astype(float); s.off=a['offsets'].reshape(-1,3).astype(float)
        s.uv=a['uvs'].reshape(-1,2).astype(float); s.F,s.FU=rast.tri(a['faceSizes'],a['faceVerts'],a['faceUVs']); s.kill=a['deleteVerts'].astype(int); s.mat=m.get('material')
        s.sizes=a['faceSizes']; s.fv=a['faceVerts']; s.fu=a['faceUVs']
    def fit(s,p):
        sc=np.ones(3)
        for k in range(3):
            if s.m['scale'][k]: a,b,d=s.m['scale'][k]; sc[k]=abs(p[int(a),k]-p[int(b),k])/d
        return (p[s.refs]*s.w[:,:,None]).sum(1)+s.off*sc
    def weights(s,W): return np.einsum('ij,ijk->ik',s.w,W[s.refs]) 
@functools.lru_cache(None)
def base_faces():
    a=B.a; return rast.tri(np.full(len(a['faceVerts'])//4,4),a['faceVerts'],a['faceUVs'])
def body_faces(skip=()):
    F,U=base_faces(); body=B.a['regions']!=255; dead=np.zeros(len(B.pos),bool); 
    for s in skip: dead[s]=True
    k=body[F].all(1)&~dead[F].any(1); return F[k],U[k]
def tex(name,size=1024): return rast.load(mh.D+'textures/'+name,size)
