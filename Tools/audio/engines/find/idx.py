# makes an index: recording number -> file, row group, licence, from the small columns only
import sys,io,pickle,time,threading,urllib.request,concurrent.futures as cf
sys.path.insert(0,'/tmp/pa/site')
import pyarrow.parquet as pq, pyarrow as pa
UA={'User-Agent':'Mozilla/5.0 (compatible; sound-search)'}
class R(io.RawIOBase):
    """a file on the web, read in pieces"""
    def __init__(s,url,size=None):
        s.url=url; s.pos=0
        q=urllib.request.Request(url,headers={**UA,'Range':'bytes=-262144'}); r=urllib.request.urlopen(q,timeout=60)
        s.url=r.geturl(); s.size=int(r.headers['Content-Range'].split('/')[1]); s.tail=r.read(); s.t0=s.size-len(s.tail)
    def readable(s): return True
    def seekable(s): return True
    def seek(s,o,w=0): s.pos=o if w==0 else s.pos+o if w==1 else s.size+o; return s.pos
    def tell(s): return s.pos
    def read(s,n=-1):
        if n<0: n=s.size-s.pos
        a=s.pos; b=min(s.size,a+n); s.pos=b
        if b<=a: return b''
        if a>=s.t0: return s.tail[a-s.t0:b-s.t0]
        for k in range(4):
            try:
                q=urllib.request.Request(s.url,headers={**UA,'Range':f'bytes={a}-{b-1}'}); return urllib.request.urlopen(q,timeout=60).read()
            except Exception as e:
                if k==3: raise
                time.sleep(1+k)
    def readinto(s,b):
        d=s.read(len(b)); b[:len(d)]=d; return len(d)
B='https://huggingface.co/datasets/benjamin-paine/freesound-laion-640k/resolve/main/data/'
def one(name):
    f=R(B+name); p=pq.ParquetFile(pa.PythonFile(f,mode='r'),pre_buffer=True); out=[]
    for g in range(p.metadata.num_row_groups):
        t=p.read_row_group(g,columns=['freesound_id','license']); out.append((g,t['freesound_id'].to_pylist(),t['license'].to_pylist()))
    return name,out
if __name__=='__main__':
    names=[f'train-{i:05d}-of-01352.parquet' for i in range(1352)]+[f'test-{i:05d}-of-00123.parquet' for i in range(123)]
    P='/tmp/eng/meta/index.pkl'
    try: D=pickle.load(open(P,'rb'))
    except Exception: D={}
    todo=[n for n in names if n not in D]; t0=time.time(); bad=0
    with cf.ThreadPoolExecutor(24) as ex:
        fs={ex.submit(one,n):n for n in todo}
        for i,f in enumerate(cf.as_completed(fs)):
            try: n,o=f.result(); D[n]=o
            except Exception as e:
                bad+=1
                if bad<4: print(fs[f],repr(e)[:200],flush=True)
            if i%100==99: pickle.dump(D,open(P,'wb')); print(i+1,'of',len(todo),f'{time.time()-t0:.0f} s, bad {bad}',flush=True)
    pickle.dump(D,open(P,'wb')); print('done',len(D),'files, bad',bad,f'{time.time()-t0:.0f} s')
