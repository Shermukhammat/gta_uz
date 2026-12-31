# find.py <regex title/desc/tags> [exclude regex] : search the list of recordings
import sys,re,pickle,os
P='/tmp/eng/meta/fs.pkl'
if not os.path.exists(P):
    import pyarrow.parquet as pq
    t=pq.read_table('/tmp/eng/meta/fs.parquet',columns=['id','title','tags:','description','username']).to_pylist()
    R=[(r['id'],r['title'] or '',r['tags:'] or '',re.sub(r'<[^>]+>|\s+',' ',r['description'] or ''),r['username'] or '') for r in t]
    pickle.dump(R,open(P,'wb'))
R=pickle.load(open(P,'rb')); a=re.compile(sys.argv[1],re.I); b=re.compile(sys.argv[2],re.I) if len(sys.argv)>2 and sys.argv[2] else None
n=0
for r in R:
    s=' | '.join(r[1:4])
    if a.search(s) and not(b and b.search(s)):
        n+=1; print(r[0],r[4],'|',r[1][:90],'|',r[3][:170])
print(n,'found')
