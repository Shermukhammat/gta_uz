"""Repairs the outside mirrors of models that came with broken ones. Run after parts.py (it needs the part numbers), before levels.py.
   python3 mirrors.py <Assets> <id> [<id> ...]
copy: the left mirror becomes the mirror image of the right one; glass: an open rim gets a mirror."""
import bpy,sys,os,json,collections,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from parts import read,write,U,back,MIRL,MIRR
import fbx
WHAT=dict(tesla='copy',k5='glass')
GLASS=((5*32+16)/1024,16/1024)                                                    # the smoothest metal in the row of plain colours
def rim(Q,part):
    """the closed edge around the place of the mirror: the longest one that looks backwards"""
    _,w=np.unique(np.round(Q.reshape(-1,3)/4e-4).astype(np.int64),axis=0,return_inverse=True); w=w.reshape(-1,3); pos={w[k,u]:Q[k,u] for k in range(len(Q)) for u in range(3)}
    E=collections.Counter(tuple(sorted((w[k,u],w[k,(u+1)%3]))) for k in range(len(Q)) for u in range(3)); G=collections.defaultdict(list); best=(0,None)
    for (a,b),n in E.items():
        if n==1: G[a].append(b); G[b].append(a)
    seen=set()
    for s in G:
        if s in seen or len(G[s])!=2: continue
        r=[s]; seen.add(s); x=G[s][0]
        while x not in seen and len(G[x])==2: seen.add(x); r.append(x); x=next((y for y in G[x] if y not in seen),s)
        if x!=s or len(r)<6: continue
        p=np.array([pos[x] for x in r]); n=sum(np.cross(p[k]-p[0],p[(k+1)%len(p)]-p[0]) for k in range(1,len(p)))/2; area=np.linalg.norm(n)
        if abs(n[2])>.7*area and np.ptp(p[:,0])>.17 and area>best[0]: best=(area,p if n[2]<0 else p[::-1])
    return best[1]
def main(A,ids):
    for i in ids:
        if i not in WHAT: continue
        f=A+'/Cars/Models/'+i+'.fbx'; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); O=bpy.data.objects; J=json.load(open(f[:-3]+'json')); pv=J['doorPivot']
        for n in('Door_LOD0','Door_LOD1','DoorGlass'):
            if n in O and O[n].location.length<1e-4: O[n].location=(-pv['x'],-pv['z'],pv['y'])
        bpy.context.view_layer.update(); R=read(O['Body_LOD0']); L=read(O['Door_LOD0']); of=lambda X: (X[3][:,0,3]*255//16).astype(int)
        if WHAT[i]=='copy':
            m=of(R)==MIRR; P,N,T,C=(a[m].copy() for a in R); P[...,0]*=-1; N[...,0]*=-1; P,N,T,C=(a[:,[0,2,1]] for a in(P,N,T,C)); C[...,3]=(MIRL*16+8)/255.; z=C[...,2]*255//16; C[...,2]=np.where(z==8,(7*16+8)/255.,C[...,2])       # the right indicator becomes the left one
            keep=of(L)!=MIRL; print('MIRRORS',i,'left',int((~keep).sum()),'triangles, now',len(P)); write(O['Door_LOD0'],tuple(np.concatenate([a[keep],b]) for a,b in zip(L,(P,N,T,C))))
        else:
            for name,X,part in(('Body_LOD0',R,MIRR),('Door_LOD0',L,MIRL)):
                p=rim(U(X[0][of(X)==part]),part)
                if p is None: print('MIRRORS',i,name,'no rim'); continue
                n=sum(np.cross(p[k]-p[0],p[(k+1)%len(p)]-p[0]) for k in range(1,len(p))); n/=np.linalg.norm(n); m=p.mean(0); q=m+(p-m)*.985-n*.004; P=np.array([[m-n*.004,q[(k+1)%len(q)],q[k]] for k in range(len(q))])
                if (-np.cross(P[0,1]-P[0,0],P[0,2]-P[0,0]))@n<0: P=P[:,[0,2,1]]                   # drawn on the side that looks backwards
                N=np.broadcast_to(n,P.shape); T=np.broadcast_to(np.array(GLASS),P.shape[:2]+(2,)); C=np.broadcast_to(np.array([1,0,8/255.,(part*16+8)/255.]),P.shape[:2]+(4,))
                write(O[name],tuple(np.concatenate([a,b]) for a,b in zip(X,(back(P),back(N),T,C)))); print('MIRRORS',i,name,'glass of',len(p),'corners, from',p.min(0).round(3),'to',p.max(0).round(3))
        J['tris'].update({n:len(O[n].data.polygons) for n in O.keys() if n in J['tris']}); fbx.save(f); json.dump(J,open(f[:-3]+'json','w'))
if __name__=='__main__': main(sys.argv[1],sys.argv[2:])
