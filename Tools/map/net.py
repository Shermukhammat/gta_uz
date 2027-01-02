"""Real main roads of Tashkent as a driving network: ways of OpenStreetMap -> streets, junctions, lanes.
x = metres east, y = metres north of Amir Temur square. Input: segment.parquet (Overture) and ways.json (tags of OpenStreetMap)."""
import json,math,sys,collections,numpy as np,shapely
LON,LAT=69.27945,41.31118
KX=111320*math.cos(math.radians(LAT)); KY=111050
BOX=(-5600,-5750,4300,4400)
CLASSES={'motorway':5,'trunk':5,'primary':4,'secondary':3,'tertiary':2}
D=sys.argv[1] if len(sys.argv)>1 and __name__=='__main__' else '/tmp/map'
def xy(g): a=np.array(shapely.from_wkb(g).coords)[:,:2]; return np.c_[(a[:,0]-LON)*KX,(a[:,1]-LAT)*KY]
def num(s,d=None):
    try: return int(float(str(s).split(';')[0]))
    except (ValueError,TypeError): return d
class Edge:
    __slots__='id a b p fwd back lw cls link name level bridge tunnel speed way ring q legs'.split()
    @property
    def L(s): return float(np.hypot(*np.diff(s.p,axis=0).T).sum())
    @property
    def lanes(s): return s.fwd+s.back
    @property
    def half(s): return s.lanes*s.lw/2+.5
def load(classes=('motorway','trunk','primary','secondary')):
    import pyarrow.parquet as pq
    T=json.load(open(D+'/ways.json')); E=[]
    for s in pq.read_table(D+'/segment.parquet',columns=['id','names','subtype','class','subclass','connectors','access_restrictions','speed_limits','level_rules','road_flags','sources','geometry','bbox']).to_pylist():
        if s['subtype']!='road' or s['class'] not in classes: continue
        p=xy(s['geometry'])
        if p[:,0].max()<BOX[0] or p[:,0].min()>BOX[2] or p[:,1].max()<BOX[1] or p[:,1].min()>BOX[3]: continue
        if any('is_abandoned' in f['values'] or 'is_under_construction' in f['values'] for f in s['road_flags'] or []): continue
        cum=np.r_[0,np.cumsum(np.hypot(*np.diff(p,axis=0).T))]; L=cum[-1]
        if L<.05: continue
        src=sorted([x for x in s['sources'] if (x['record_id'] or '').startswith('w')],key=lambda x:(x['between'] or [0])[0])
        cuts={0.0:None,1.0:None}
        for c in s['connectors']: cuts[round(c['at'],9)]=c['connector_id']
        for x in src:
            for q in x['between'] or []: cuts.setdefault(round(q,9),None)
        ks=sorted(cuts)
        # cuts that are (nearly) the same place
        kk=[ks[0]]
        for k in ks[1:]:
            if (k-kk[-1])*L<.3:
                if cuts[kk[-1]] is None: cuts[kk[-1]]=cuts[k]
                if k==1.0: kk[-1]=1.0; cuts[1.0]=cuts[1.0] or cuts.get(kk[-1])
            else: kk.append(k)
        for u,v in zip(kk,kk[1:]):
            m=(u+v)/2; rec=next((x for x in src if x['between'] and x['between'][0]<=m<=x['between'][1]),src[0] if src else None)
            t=(T.get(rec['record_id'][1:].split('@')[0]) or {}).get('tags',{}) if rec else {}
            e=Edge(); e.a=cuts[u] or f"{s['id']}:{u}"; e.b=cuts[v] or f"{s['id']}:{v}"
            su,sv=u*L,v*L; mid=(cum>su+1e-6)&(cum<sv-1e-6)
            at=lambda q:np.array([np.interp(q,cum,p[:,0]),np.interp(q,cum,p[:,1])])
            e.p=np.vstack([at(su),p[mid],at(sv)]); e.cls=CLASSES[s['class']]; e.link=s['subclass']=='link' or t.get('highway','').endswith('_link')
            hd={r['when'].get('heading') for r in s['access_restrictions'] or [] if r['access_type']=='denied' and r['when'] and r['when'].get('heading') and not r['when'].get('mode') and not r['when'].get('vehicle')}
            one='backward' in hd or t.get('oneway') in('yes','1','true') or t.get('junction') in('roundabout','circular'); rev='forward' in hd or t.get('oneway')=='-1'
            if rev: e.p=e.p[::-1].copy(); e.a,e.b=e.b,e.a; one=True
            n=num(t.get('lanes'))
            if one: n=n or (1 if e.link else 3 if e.cls>=4 else 2); e.fwd,e.back=max(1,min(n,6)),0
            else:
                f,b=num(t.get('lanes:forward')),num(t.get('lanes:backward')); n=n or (2 if e.link or e.cls<=2 else 4 if e.cls>=4 else 2)
                if f is None and b is None: f=(n+1)//2; b=max(1,n-f)
                elif f is None: f=max(1,n-b)
                elif b is None: b=max(1,n-f)
                e.fwd,e.back=max(1,min(f,5)),max(1,min(b,5))
            e.lw=3.5 if max(e.fwd,e.back)<=3 else 3.3
            e.name=t.get('name:uz') or t.get('name') or (s['names'] or {}).get('primary') or ''; e.level=num(t.get('layer'),0) if (t.get('bridge') or t.get('tunnel')) else 0
            e.bridge=t.get('bridge') not in(None,'no'); e.tunnel=t.get('tunnel') not in(None,'no')
            if e.bridge and e.level<=0: e.level=1
            if e.tunnel and e.level>=0: e.level=-1
            e.speed=num(t.get('maxspeed'),80 if e.cls==5 else 60); e.ring=t.get('junction') in('roundabout','circular'); e.way=rec['record_id'] if rec else s['id']
            E.append(e)
    return E
def same(a,b): return (a.fwd,a.back,a.link,a.level,a.bridge,a.tunnel,a.ring,a.cls)==(b.fwd,b.back,b.link,b.level,b.bridge,b.tunnel,b.ring,b.cls)
def rev(e): e.p=e.p[::-1].copy(); e.a,e.b=e.b,e.a; e.fwd,e.back=e.back,e.fwd
def at_node(E):
    N=collections.defaultdict(list)
    for e in E: N[e.a].append(e); N[e.b].append(e)
    return N
def strong(E):
    """only roads from which one comes back to where one was"""
    import scipy.sparse as sp; from scipy.sparse.csgraph import connected_components as cc
    ids={n:i for i,n in enumerate({x for e in E for x in(e.a,e.b)})}; r=[];c=[]
    for e in E:
        r.append(ids[e.a]); c.append(ids[e.b])
        if e.back: r.append(ids[e.b]); c.append(ids[e.a])
    _,l=cc(sp.coo_matrix((np.ones(len(r)),(r,c)),shape=(len(ids),)*2),directed=True,connection='strong')
    big=np.bincount(l).argmax(); return [e for e in E if l[ids[e.a]]==big and l[ids[e.b]]==big]
def join(E):
    """streets of one kind that only go on into each other become one"""
    while True:
        N=at_node(E); done=0; gone=set()
        for n,es in N.items():
            if len(es)!=2 or es[0] is es[1]: continue
            a,b=es
            if id(a) in gone or id(b) in gone: continue
            if a.b!=n:
                if a.back and a.a==n: rev(a)
                elif b.b==n: a,b=b,a
                elif b.back: rev(b); a,b=b,a
                else: continue
            if b.a!=n:
                if b.back: rev(b)
                else: continue
            if a.b!=n or b.a!=n or not same(a,b) or (a.name!=b.name and a.name and b.name) or a.a==b.b: continue
            a.p=np.vstack([a.p,b.p[1:]]); a.b=b.b; a.name=a.name or b.name; gone.add(id(b)); done+=1
            for q in N[a.b]: pass
            N[a.b]=[a if q is b else q for q in N[a.b]]
        E=[e for e in E if id(e) not in gone]
        if not done: return E
def smooth(E,T=15.):
    """bends instead of corners. The ends stay where they are"""
    for e in E:
        p=e.p
        if len(p)<3: continue
        d=np.diff(p,axis=0); L=np.hypot(*d.T); u=d/L[:,None]; o=[p[0]]
        for i in range(1,len(p)-1):
            a=math.degrees(math.acos(max(-1,min(1,float(u[i-1]@u[i])))))
            if a<4: o.append(p[i]); continue
            t=min(T,L[i-1]*(.48 if i>1 else .9),L[i]*(.48 if i<len(p)-2 else .9)); n=max(2,math.ceil(a/7)); s=np.linspace(0,1,n+1)[:,None]; A=p[i]-u[i-1]*t; B=p[i]+u[i]*t
            o+=list((1-s)**2*A+2*s*(1-s)*p[i]+s*s*B)
        o.append(p[-1]); o=np.array(o); k=np.r_[True,np.hypot(*np.diff(o,axis=0).T)>.25]; k[-1]=True
        if not k[:-1].all() and np.hypot(*(o[-1]-o[:-1][k[:-1]][-1]))<.25 and k[:-1].sum()>1: k[np.where(k[:-1])[0][-1]]=False
        e.p=o[k]
    return E
def streets(log=print):
    E=join(strong(load())); log(len(E),'streets',round(sum(e.L for e in E)/1000),'km of carriageway'); return smooth(E)
if __name__=='__main__':
    E=load(); print(len(E),'pieces'); E=strong(E); print(len(E),'strong'); E=join(E); N=at_node(E)
    print(len(E),'streets',len(N),'nodes',round(sum(e.L for e in E)/1000),'km'); print('degree',collections.Counter(len(v) for v in N.values()))
    print('lanes',collections.Counter((e.fwd,e.back) for e in E).most_common(12)); print('bridge',sum(e.bridge for e in E),round(sum(e.L for e in E if e.bridge)),'tunnel',[(e.name,round(e.L)) for e in E if e.tunnel])
    L=np.array([e.L for e in E]); print('length',np.percentile(L,[5,20,50,80,95]).round())
