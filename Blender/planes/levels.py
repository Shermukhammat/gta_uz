"""Lighter models of the planes for far away (and of the 767 for near by), after gear.py:  python3 Blender/planes/levels.py <Assets> [ids]
Works on the near level of <id>.kmesh and keeps the corners of its picture in place. Can be run again."""
import sys,os,numpy as np
sys.path[:0]=[os.path.dirname(os.path.abspath(__file__)),os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','cars')]
import gear,meshopt
# per level: triangles of (paint, glass), None = stays as it is
WANT=dict(uzairways=[None,(7200,0),(1700,0)],f35=[None,(5600,200),(1300,60)],su57=[None,('old',420),('old',110)])
PAINTED=dict(uzairways=.04)     # its letters and windows are corners of the body itself, so they may melt away with the distance
def thin(l,want,err,uv,free):
    """one level from a nearer one; want: {material: triangles}"""
    P=l['p']; A=np.concatenate([l['n'],l['u']],1); S=[]
    for m,t in l['s']:
        w=want.get('glass' if m=='glass' else 'body',len(t))
        if w=='old' or w>=len(t): S.append((m,t)); continue
        if w<=0: continue
        k,e=meshopt.simplify(P,t,w,A,[.05,.05,.05,uv,uv],None,err,meshopt.PRUNE|(meshopt.PERMISSIVE if free or m=='glass' else 0)); print(f"    {m}: {len(t)} -> {len(k)} (wanted {w}), off by {e*100:.1f} cm"); S.append((m,k))
    used=np.unique(np.concatenate([t for _,t in S])); new=np.full(len(P),-1); new[used]=np.arange(len(used)); return dict(p=P[used],n=l['n'][used],u=l['u'][used],c=l['c'][used],s=[(m,new[t]) for m,t in S])
def plain(l,near,seed=3):
    """A picture made of plain colours: a triangle whose corners ended up in different colours gets the one that the near model has there"""
    from scipy.spatial import cKDTree
    r=np.random.default_rng(seed); P,U=near['p'],near['u']; T=np.concatenate([t for _,t in near['s']]); a=np.linalg.norm(np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]]),axis=1); k=r.choice(len(T),150000,p=a/a.sum()); b=r.dirichlet((1,1,1),len(k))
    tree=cKDTree((P[T[k]]*b[...,None]).sum(1)); mark=U[T[k]].mean(1); out=dict(p=[l['p']],n=[l['n']],u=[l['u']],c=[l['c']]); n=len(l['p']); S=[]; q=np.array([[.34,.33,.33],[.6,.2,.2],[.2,.6,.2],[.2,.2,.6],[.45,.45,.1],[.45,.1,.45],[.1,.45,.45]]); c=0
    for m,t in l['s']:
        t=t.copy(); bad=np.nonzero(np.ptp(l['u'][t],axis=1).max(1)>.012)[0]; X=np.einsum('kb,tbd->tkd',q,l['p'][t[bad]]); near_=mark[tree.query(X)[1]]
        for i,z in zip(bad,near_): w,j,h=np.unique(np.round(z*48),axis=0,return_index=True,return_counts=True); out['u'].append(np.tile(z[j[h.argmax()]],(3,1)))
        v=t[bad].ravel(); [out[x].append(l[x][v]) for x in 'pnc']; t[bad]=n+np.arange(len(v)).reshape(-1,3); n+=len(v); c+=len(bad); S.append((m,t))
    print(f"    {c} triangles in one colour each"); return dict({x:np.concatenate(out[x]) for x in 'pnuc'},s=S)
if __name__=='__main__':
    D=sys.argv[1]+'/Planes/Models/'
    for i in sys.argv[2:] or list(WANT):
        L=gear.read(D+i+'.kmesh'); size=float(np.ptp(L[0]['p'][:,2])); out=[]; print(i,[sum(len(t) for _,t in l['s']) for l in L])
        for k,w in enumerate(WANT[i]):
            if w is None: out.append(L[k]); continue
            out.append(thin(L[k] if w[0]=='old' else L[0],dict(body=w[0],glass=w[1]),[.03,.12,.6][k]*max(1,size/30),size*PAINTED.get(i,.5),i in PAINTED or k==2))
            if i in PAINTED: out[-1]=plain(out[-1],L[0])
        gear.write(D+i+'.kmesh',out); print('   ',[sum(len(t) for _,t in l['s']) for l in out])
