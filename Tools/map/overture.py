# Overture Maps: rows of one theme inside a box, read over the network in small pieces
import sys,re,io,json,requests,concurrent.futures as cf,pyarrow.parquet as pq,pyarrow as pa,pyarrow.compute as pc
B='https://overturemaps-us-west-2.s3.us-west-2.amazonaws.com/'; R='release/2026-12-16.0/'
S=requests.Session(); S.mount('https://',requests.adapters.HTTPAdapter(pool_maxsize=40,max_retries=4))
class F(io.RawIOBase):
    def __init__(s,k,n): s.k,s.n,s.p=k,n,0
    def readable(s): return True
    def seekable(s): return True
    def tell(s): return s.p
    def seek(s,o,w=0): s.p=o if w==0 else s.p+o if w==1 else s.n+o; return s.p
    def read(s,n=-1):
        n=s.n-s.p if n is None or n<0 else min(n,s.n-s.p)
        if n<=0: return b''
        r=S.get(B+s.k,headers={'Range':f'bytes={s.p}-{s.p+n-1}'},timeout=90); r.raise_for_status(); s.p+=n; return r.content
def keys(prefix):
    out=[];t=None
    while True:
        r=S.get(B,params={'list-type':'2','prefix':R+prefix,**({'continuation-token':t} if t else {})},timeout=60).text
        out+=[(a,int(b)) for a,b in re.findall(r'<Key>([^<]+)</Key>.*?<Size>(\d+)</Size>',r)]
        m=re.search(r'<NextContinuationToken>([^<]+)<',r)
        if not m: return out
        t=m[1]
def main(theme,typ,out,x0,y0,x1,y1):
    ks=keys(f'theme={theme}/type={typ}/'); print(len(ks),'files',flush=True)
    def foot(k):
        f=pq.ParquetFile(F(*k)); m=f.metadata; names=[m.schema.column(i).path for i in range(len(m.schema))]
        ix={n:names.index('bbox.'+n) for n in('xmin','xmax','ymin','ymax')}; hit=[]
        for g in range(m.num_row_groups):
            s={n:m.row_group(g).column(i).statistics for n,i in ix.items()}
            if s['xmin'].min<=x1 and s['xmax'].max>=x0 and s['ymin'].min<=y1 and s['ymax'].max>=y0: hit.append(g)
        return k,hit
    with cf.ThreadPoolExecutor(32) as ex: hits=[(k,g) for k,h in ex.map(foot,ks) for g in h]
    print(len(hits),'pieces',flush=True)
    def get(h):
        k,g=h; t=pq.ParquetFile(F(*k)).read_row_group(g); b=t['bbox']
        f=lambda n:pc.struct_field(b,n)
        return t.filter(pc.and_(pc.and_(pc.less_equal(f('xmin'),x1),pc.greater_equal(f('xmax'),x0)),pc.and_(pc.less_equal(f('ymin'),y1),pc.greater_equal(f('ymax'),y0))))
    with cf.ThreadPoolExecutor(8) as ex: t=pa.concat_tables(list(ex.map(get,hits)),promote_options='default')
    pq.write_table(t,out); print(out,t.num_rows,t.column_names)
a=sys.argv; main(a[1],a[2],a[3],*map(float,a[4:8]))
