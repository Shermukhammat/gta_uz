"""The inner side of the driver's door, for the moment when it stands open.
   python3 inside.py <Assets> <id> [<id> ...]      changes Cars/Models/<id>.fbx (Door_LOD0) and <id>_cabin.fbx (DoorCard, Interior)
1. Loose bits of the lining above the belt that hang in the air when the door opens (they belong to the pillar) go back to the car.
2. A window frame that is only a sheet seen from outside gets a dark back.
3. Panes with two sides lose the inner one: it made the view of the driver dark and cost twice the drawing.
Run it after parts.py, mirrors.py and levels.py; a second run changes nothing."""
import bpy,sys,os,json,numpy as np
from mathutils import Vector
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree
from PIL import Image
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import fbx,parts as K
def pieces(P,t=4e-4):
    """number of the connected piece of every triangle"""
    _,w=np.unique(np.round(P.reshape(-1,3)/t).astype(np.int64),axis=0,return_inverse=True); w=w.reshape(-1,3); n=w.max()+1; e=np.concatenate([w[:,[0,1]],w[:,[1,2]]])
    return connected_components(coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(n,n)),directed=False)[1][w[:,0]]
def normals(P): f=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); a=np.linalg.norm(f,axis=1); return -f/np.maximum(a[:,None],1e-12),a/2
def place(O,J):
    pv=J['doorPivot']
    for n in('Door_LOD0','DoorGlass','DoorCard'):
        if n in O and O[n].location.length<1e-4: O[n].location=(-pv['x'],-pv['z'],pv['y'])
    bpy.context.view_layer.update()
def load(f): bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); return bpy.data.objects
SPUR=dict(tesla=.055,l07=.055)                                               # a strip of the lining of the roof hangs on the frame of these doors: what is so far from the door goes back too
def loose(f,i,J,belt,door):
    """returns the lining of the driver's door that stays, and how many triangles went back"""
    if not os.path.exists(f): return None,0
    O=load(f); place(O,J)
    if 'DoorCard' not in O: return None,0
    X=K.read(O['DoorCard']); P=K.U(X[0]); k=pieces(P); a=normals(P)[1]; A=np.bincount(k,a); y=np.bincount(k,P.mean(1)[:,1])/np.maximum(np.bincount(k),1); big=A>.02; t=cKDTree(P[big[k]].reshape(-1,3)); go=np.zeros(len(P),bool)
    for q in np.unique(k):
        j=k==q
        if not big[q] and y[q]>belt+.02 and t.query(P[j].reshape(-1,3))[0].min()>.012: go|=j
    if i in SPUR:
        t=K.tree(door)
        for q in np.flatnonzero(P.mean(1)[:,1]>belt+.15): go[q]|=any((t.find_nearest(Vector(v),.3)[3] or 9)>SPUR[i] for v in P[q])
    if go.any():
        I=K.read(O['Interior']); C=X[3].copy(); C[...,3]=1.; s=np.array([-1.,1,1]); R=K.U(I[0]); r=(I[3][:,0,3]*255//16==K.DOORR); D=I[3].copy(); m=cKDTree(P[go].reshape(-1,3)*s)          # and their pictures in the mirror on the right side
        D[r&(m.query(R.reshape(-1,3))[0].reshape(-1,3).max(1)<.013),:,3]=1.
        K.write(O['Interior'],K.join((I[0],I[1],I[2],D),tuple(q[go] for q in (X[0],X[1],X[2],C)))); K.write(O['DoorCard'],tuple(q[~go] for q in X)); fbx.save(f)
    return P[~go],int(go.sum())
def panes(O,J):
    """leaves out the sides of the windows that look inwards, where the outer side is there too"""
    r=0
    for n in('Glass','DoorGlass'):
        X=K.read(O[n]); P=K.U(X[0]); F,a=normals(P); c=P.mean(1); s=(F*(c-np.stack([c[:,0]*0,c[:,1]*0+.75,c[:,2]*.55],1))).sum(1)<0
        if a[s].sum()<.2*a.sum(): continue
        t=K.tree(P[~s]); go=np.zeros(len(P),bool); go[[k for k in np.flatnonzero(s) if t.find_nearest(Vector(c[k]),.03)[0] is not None]]=True
        K.write(O[n],tuple(q[~go] for q in X)); J['tris'][n]=len(O[n].data.polygons); r+=int(go.sum())
    return r
def main(A,ids):
    for i in ids:
        f=A+'/Cars/Models/'+i+'.fbx'; J=json.load(open(f[:-3]+'json')); O=load(f); place(O,J); belt=K.U(K.read(O['DoorGlass'])[0])[...,1].min(); door=np.concatenate([K.U(K.read(O[n])[0]) for n in('Door_LOD0','DoorGlass')]); card,n=loose(f[:-4]+'_cabin.fbx',i,J,belt,door)
        O=load(f); place(O,J); g=panes(O,J); X=K.read(O['Door_LOD0']); P=K.U(X[0]); F,a=normals(P); c=P.mean(1); num=X[3][:,0,3]*255//16; m=0
        if not J.get('backs'):
            Q=P if card is None else np.concatenate([P,card]); G=normals(Q)[0]; t=K.tree(Q); need=[]
            for k in np.flatnonzero((c[:,1]>belt-.01)&(num==K.DOORL)&(a>1e-7)):
                closed=True
                for q in(c[k],*(c[k]*.3+P[k]*.7)):                                          # is there a sheet behind it that looks inwards?
                    o=q-F[k]*.002; hit=False
                    for _ in range(5):
                        h=t.ray_cast(Vector(o),Vector(-F[k]),.075)
                        if h[0] is None: break
                        if G[h[2]]@-F[k]>.1: hit=True; break
                        o=np.array(h[0])-F[k]*.002
                    if not hit: closed=False; break
                if not closed: need.append(k)
            if need:
                need=np.array(need); alb,msk=np.array(Image.open(f[:-4]+'_albedo.png').convert('RGB')).astype(float),np.array(Image.open(f[:-4]+'_mask.png').convert('RGBA')).astype(float); u=((K.cell(alb,msk,(.07,.07,.075),0,0,.35)*32+16)/1024,16/1024)
                p=(P[need]-F[need][:,None]*.0025)[:,::-1]; C=X[3][need][:,::-1].copy(); C[...,0]=.75; C[...,1]=.3; C[...,2]=8/255.; new=(K.back(p),-X[1][need][:,::-1],np.tile(u,(len(need),3,1)).astype(X[2].dtype),C); m=len(need); K.write(O['Door_LOD0'],K.join(X,new)); J['tris']['Door_LOD0']=len(O['Door_LOD0'].data.polygons)
            J['backs']=True
        if g or m: fbx.save(f)
        json.dump(J,open(f[:-3]+'json','w'))
        print('INSIDE',i,'lining given back',n,'backs',m,'of',len(P),'inner panes',g,flush=True)
if __name__=='__main__': main(sys.argv[1],sys.argv[2:])
