# fetch_any.py <id> ... : like fetch_door.py, finds the place of each recording in the index itself. Only CC0 and CC BY.
import sys,pickle,os,time
sys.path.insert(0,'/tmp/pa/site'); sys.path.insert(0,'/tmp/eng')
from idx import R,B
import pyarrow.parquet as pq, pyarrow as pa
M=pickle.load(open('/tmp/eng/meta/index.pkl','rb')); L=['CC0','BY4','BY3','NC3','NC4','S+']
want={int(x) for x in sys.argv[1:]}; A={}
for f,groups in M.items():
    for r,ids,lic in groups:
        for k,i in enumerate(ids):
            if i in want: A[i]=(f,r,k,L[lic[k]])
for i in sorted(want):
    if i not in A: print(i,'not there'); continue
    f,r,k,lic=A[i]
    if lic not in('CC0','BY3','BY4'): print(i,lic,'not allowed'); continue
    if any(x.startswith(f'{i}.') for x in os.listdir('/tmp/eng/big')): print(i,lic,'there already'); continue
    t=time.time()
    try:
        name=f if '/' in f else 'data/'+f
        for n in (f,name):
            try: p=pq.ParquetFile(pa.PythonFile(R(B+n),mode='r')); break
            except Exception as e: err=e
        else: raise err
        a=p.read_row_group(r,columns=['audio','title','username','freesound_id','license']).slice(k,1).to_pylist()[0]; assert str(a['freesound_id'])==str(i),(a['freesound_id'],i)
        b=a['audio']['bytes']; x='flac' if b[:4]==b'fLaC' else 'wav' if b[:4]==b'RIFF' else 'ogg' if b[:4]==b'OggS' else 'mp3'
        open(f'/tmp/eng/big/{i}.{x}','wb').write(b); open('/tmp/eng/big/list.txt','a').write(f"{i}|{lic}|{a['username']}|{a['title']}\n")
        print(i,lic,a['license'],a['username'],a['title'],len(b)//1000,'kB',x,round(time.time()-t,1),'s',flush=True)
    except Exception as e: print(i,'FAILED',repr(e)[:300],flush=True)
