# fetch.py <id> ... : one recording each out of the big library (only CC0 and CC BY), to /tmp/eng/big/<id>.<ext>
import sys,pickle,os,io,time
sys.path.insert(0,'/tmp/pa/site'); sys.path.insert(0,'/tmp/eng')
from idx import R,B
import pyarrow.parquet as pq, pyarrow as pa
A=pickle.load(open('/tmp/eng/meta/at_bus.pkl','rb'))
for i in sys.argv[1:]:
    if i not in A: print(i,'not there'); continue
    (f,r,k,lic),n=A[i]
    if lic not in('CC0','BY3','BY4'): print(i,lic,'not allowed'); continue
    if any(x.startswith(i+'.') for x in os.listdir('/tmp/eng/big')): continue
    t=time.time()
    try:
        p=pq.ParquetFile(pa.PythonFile(R(B+f),mode='r'))
        t2=p.read_row_group(r,columns=['audio','title','username','freesound_id','license'])
        a=t2.slice(k,1).to_pylist()[0]; assert str(a['freesound_id'])==i,(a['freesound_id'],i)
        b=a['audio']['bytes']; x='flac' if b[:4]==b'fLaC' else 'wav' if b[:4]==b'RIFF' else 'ogg' if b[:4]==b'OggS' else 'mp3'
        open(f'/tmp/eng/big/{i}.{x}','wb').write(b)
        open(f'/tmp/eng/big/list.txt','a').write(f"{i}|{lic}|{a['username']}|{a['title']}\n")
        print(i,lic,a['username'],a['title'],len(b)//1000,'kB',x,round(time.time()-t,1),'s',flush=True)
        del t2,a,b
    except Exception as e: print(i,'FAILED',repr(e)[:200],flush=True)
