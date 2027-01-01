"""Repairs the outside mirrors of models that came with broken ones. Run after parts.py (it needs the part numbers), before levels.py.
   python3 mirrors.py <Assets> <id> [<id> ...]
copy: the left mirror becomes the mirror image of the right one; glass: an open rim gets a mirror; edge: paint and black plastic meet in a clean line;
plate: a dark plate between the glass and the housing, where one could look through."""
import bpy,sys,os,json,collections,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from parts import read,write,split,U,back,MIRL,MIRR
import fbx
WHAT=dict(tesla='copy',k5='glass',l9='copy edge',gklass='copy edge',f90='copy edge',spark='copy plate',cobalt='copy plate')                # own bodies: the door was cut with half of its mirror missing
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
def edge(X,part):
    """the housing is painted triangle by triangle, so paint and black meet in teeth: cut along a band round the glass and along a level line below"""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    cell=lambda X: (lambda t: np.where(t[:,1]<40/1024,(t[:,0]*1024).astype(int)//32,-1))(X[2].mean(1)); of=lambda X: (X[3][:,0,3]*255//16).astype(int); P=X[0]; c=cell(X); k=np.flatnonzero((of(X)==part)&np.isin(c,(0,1,2)))
    g=(of(X)==part)&(c==5); F=-np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); g&=F[:,2]<-.8*np.linalg.norm(F,axis=1); n=F[g].sum(0); n/=np.linalg.norm(n); a=np.linalg.norm(F[g],axis=1); o=(P[g].mean(1)*a[:,None]).sum(0)/a.sum()
    _,w=np.unique(np.round(P[k].reshape(-1,3)/4e-4).astype(np.int64),axis=0,return_inverse=True); w=w.reshape(-1,3); e=np.concatenate([w[:,[0,1]],w[:,[1,2]]]); b=connected_components(coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(w.max()+1,)*2),directed=False)[1][w[:,0]]
    k=k[np.isin(b,np.unique(b[c[k]==0]))]; w=np.round(P[k]/4e-4).astype(np.int64); paint=set(map(tuple,w[c[k]==0].reshape(-1,3))); dark=set(map(tuple,w[c[k]!=0].reshape(-1,3))); m=np.array(sorted(paint&dark))*4e-4; s=(o-m)@n; near=s<.045
    if near.sum()<4: return X,'no border'
    v=P[k].reshape(-1,3); h=P[g].reshape(-1,3); by=np.array([(np.linalg.norm(h-q,axis=1)<.007).any() for q in v]); s0=max(float(np.median(s[near])),float(np.percentile((o-v[by])@n,97))+.004 if by.any() else 0); y0=float(np.median(m[~near,1])) if (~near).sum()>5 else None; black=int(np.bincount(c[k][c[k]!=0]).argmax()); house=np.zeros(len(P),bool); house[k]=True
    X,house=split(X,house,o-n*s0,-n,(house,))
    if y0: X,house=split(X,house,np.array([0,y0,0]),np.array([0,1.,0]),(house,))
    q=X[0].mean(1); d=((o-q)@n<s0)|((q[:,1]<y0) if y0 else False); T=X[2].copy(); T[house]=np.stack([(np.where(d[house],black,0)*32+16)/1024,np.full(house.sum(),16/1024)],1)[:,None]
    return (X[0],X[1],T,X[3]),f'band {s0*1000:.0f} mm, level {y0}, {len(k)} -> {int(house.sum())} triangles'
def plate(X,part):
    """a dark plate just in front of the glass, as large as the housing"""
    from scipy.spatial import ConvexHull
    c=(lambda t: np.where(t[:,1]<40/1024,(t[:,0]*1024).astype(int)//32,-1))(X[2].mean(1)); P=X[0]; me=(X[3][:,0,3]*255//16).astype(int)==part; F=-np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); g=me&(c==5)&(F[:,2]<-.8*np.linalg.norm(F,axis=1)); n=F[g].sum(0); n/=np.linalg.norm(n); a=np.linalg.norm(F[g],axis=1); o=(P[g].mean(1)*a[:,None]).sum(0)/a.sum()
    v=P[me&(c==0)].reshape(-1,3); s=(o-v)@n; v=v[(s>-.01)&(s<.05)]; u=np.cross((0,1,0),n); u/=np.linalg.norm(u); w=np.cross(n,u); q=np.stack([(np.concatenate([v,P[g].reshape(-1,3)])-o)@u,(np.concatenate([v,P[g].reshape(-1,3)])-o)@w],1); h=q[ConvexHull(q).vertices]; m=h.mean(0); h=m+(h-m)*.975; at=lambda p: o+u*p[0]+w*p[1]-n*.006
    Q=np.array([[at(m),at(h[(k+1)%len(h)]),at(h[k])] for k in range(len(h))]); Q=Q[:,[0,2,1]] if (-np.cross(Q[0,1]-Q[0,0],Q[0,2]-Q[0,0]))@n<0 else Q
    N=np.broadcast_to(n,Q.shape); T=np.broadcast_to(np.array(((1*32+16)/1024,16/1024)),Q.shape[:2]+(2,)); C=np.broadcast_to(np.array([.5,0,8/255.,(part*16+8)/255.]),Q.shape[:2]+(4,)); return tuple(np.concatenate([x,y]) for x,y in zip(X,(Q,N,T,C))),f'plate of {len(h)} corners'
def main(A,ids):
    for i in ids:
        if i not in WHAT: continue
        f=A+'/Cars/Models/'+i+'.fbx'; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); O=bpy.data.objects; J=json.load(open(f[:-3]+'json')); pv=J['doorPivot']
        for n in('Door_LOD0','Door_LOD1','DoorGlass'):
            if n in O and O[n].location.length<1e-4: O[n].location=(-pv['x'],-pv['z'],pv['y'])
        bpy.context.view_layer.update(); R=read(O['Body_LOD0']); L=read(O['Door_LOD0']); of=lambda X: (X[3][:,0,3]*255//16).astype(int)
        how=WHAT[i].split()
        if 'copy' in how:
            m=of(R)==MIRR; P,N,T,C=(a[m].copy() for a in R); P[...,0]*=-1; N[...,0]*=-1; P,N,T,C=(a[:,[0,2,1]] for a in(P,N,T,C)); C[...,3]=(MIRL*16+8)/255.; z=C[...,2]*255//16; C[...,2]=np.where(z==8,(7*16+8)/255.,C[...,2])       # the right indicator becomes the left one
            keep=of(L)!=MIRL; print('MIRRORS',i,'left',int((~keep).sum()),'triangles, now',len(P)); L=tuple(np.concatenate([a[keep],b]) for a,b in zip(L,(P,N,T,C))); write(O['Door_LOD0'],L)
        for do in(edge,plate):
            if do.__name__ not in how: continue
            for name,X,part in(('Body_LOD0',R,MIRR),('Door_LOD0',L,MIRL)): Y,said=do((U(X[0]),U(X[1]),X[2],X[3]),part); write(O[name],(back(Y[0]),back(Y[1]),Y[2],Y[3])); print('MIRRORS',i,name,said)
        if 'glass' in how:
            for name,X,part in(('Body_LOD0',R,MIRR),('Door_LOD0',L,MIRL)):
                p=rim(U(X[0][of(X)==part]),part)
                if p is None: print('MIRRORS',i,name,'no rim'); continue
                n=sum(np.cross(p[k]-p[0],p[(k+1)%len(p)]-p[0]) for k in range(1,len(p))); n/=np.linalg.norm(n); m=p.mean(0); q=m+(p-m)*.985-n*.004; P=np.array([[m-n*.004,q[(k+1)%len(q)],q[k]] for k in range(len(q))])
                if (-np.cross(P[0,1]-P[0,0],P[0,2]-P[0,0]))@n<0: P=P[:,[0,2,1]]                   # drawn on the side that looks backwards
                N=np.broadcast_to(n,P.shape); T=np.broadcast_to(np.array(GLASS),P.shape[:2]+(2,)); C=np.broadcast_to(np.array([1,0,8/255.,(part*16+8)/255.]),P.shape[:2]+(4,))
                write(O[name],tuple(np.concatenate([a,b]) for a,b in zip(X,(back(P),back(N),T,C)))); print('MIRRORS',i,name,'glass of',len(p),'corners, from',p.min(0).round(3),'to',p.max(0).round(3))
        J['tris'].update({n:len(O[n].data.polygons) for n in O.keys() if n in J['tris']}); fbx.save(f); json.dump(J,open(f[:-3]+'json','w'))
if __name__=='__main__': main(sys.argv[1],sys.argv[2:])
