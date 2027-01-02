# OpenStreetMap planet file: single ways by number, without loading the file (blobs are sorted by number)
import requests,struct,zlib,sys,json,concurrent.futures as cf,threading,bisect
S=requests.Session(); S.mount('https://',requests.adapters.HTTPAdapter(pool_maxsize=40,max_retries=4))
def rng(u,a,n): r=S.get(u,headers={'Range':f'bytes={a}-{a+n-1}'},timeout=90); r.raise_for_status(); return r.content
def vi(b,i):
    r=s=0
    while True:
        c=b[i]; i+=1; r|=(c&127)<<s; s+=7
        if c<128: return r,i
def fields(b):
    i=0;n=len(b)
    while i<n:
        k,i=vi(b,i); t=k&7
        if t==0: v,i=vi(b,i)
        elif t==2: l,i=vi(b,i); v=b[i:i+l]; i+=l
        elif t==5: v=b[i:i+4]; i+=4
        elif t==1: v=b[i:i+8]; i+=8
        yield k>>3,v
def packed(b):
    i=0;o=[]
    while i<len(b): v,i=vi(b,i); o.append(v)
    return o
zz=lambda v:(v>>1)^-(v&1)
class Planet:
    def __init__(s,u):
        s.u=u; s.n=int(S.head(u,timeout=60).headers['Content-Length']); s.seen={}; s.lock=threading.Lock(); s.want=None
    def blob(s,pos):
        """first OSMData blob at or after pos -> (start, end, kind, first id, last id, block)"""
        a=pos; buf=rng(s.u,a,min(200000,s.n-a))
        while True:
            j=buf.find(b'\x0a\x07OSMData')
            if j>=4: break
            a+=len(buf)-20; buf=rng(s.u,a,min(400000,s.n-a))
        hl=struct.unpack('>I',buf[j-4:j])[0]; h=dict(fields(buf[j:j+hl])); size=h[3]; st=a+j-4; d0=j+hl
        with s.lock:
            if st in s.seen: return s.seen[st]
        if len(buf)<d0+size: buf+=rng(s.u,a+len(buf),d0+size-len(buf))
        f=dict(fields(buf[d0:d0+size])); raw=zlib.decompress(f[3]) if 3 in f else f[1]
        kind=None;ids=[];groups=[]; strings=[]
        for k,v in fields(raw):
            if k==1: strings=[x for _,x in fields(v)]
            elif k==2: groups.append(v)
        items={}
        for g in groups:
            for k,v in fields(g):
                if k==2: kind='n'; dn=dict(fields(v)); ids+= [zz(packed(dn[1][:12])[0])] if True else []
                elif k==3:
                    kind='w'; i=vi(v,1)[0]; items[i]=v
                elif k==4: kind='r'; items[vi(v,1)[0]]=v
                elif k==1: kind='n'; ids.append(zz(vi(v,1)[0]))
        ids=ids or list(items) or [0]
        if s.want is not None: items={k:v for k,v in items.items() if k in s.want}; strings=strings if items else []
        r=(st,a+d0+size,kind,min(ids),max(ids),items,strings)
        with s.lock: s.seen[st]=r
        return r
    def find(s,kind,i):
        o='nwr'; key=(o.index(kind),i); lo,hi=0,s.n
        with s.lock:
            for b in s.seen.values():
                k=(o.index(b[2]),b[3])
                if k<=key: lo=max(lo,b[0])
                else: hi=min(hi,b[0])
        for _ in range(60):
            b=s.blob(lo) if lo else None
            if b and b[2]==kind and b[3]<=i<=b[4]: return b
            if b and (o.index(b[2]),b[3])<=key and hi-b[1]<300000:
                p=b[1]
                while p<hi:
                    b=s.blob(p)
                    if b[2]==kind and b[3]<=i<=b[4]: return b
                    if (o.index(b[2]),b[3])>key: return None
                    p=b[1]
                return None
            m=(lo+hi)//2; b=s.blob(m)
            if (o.index(b[2]),b[3])<=key: lo=b[0]
            else: hi=m
        return None
def way(b,i):
    v=b[5].get(i)
    if v is None: return None
    d=dict(fields(v)); st=b[6]; x=0; refs=[]
    for q in packed(d.get(8,b'')): x+=zz(q); refs.append(x)
    return dict(tags={st[k].decode():st[w].decode() for k,w in zip(packed(d.get(2,b'')),packed(d.get(3,b'')))},nodes=refs)
