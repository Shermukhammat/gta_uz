# findfree.py <title regex> [<exclude>] : CC0/CC BY only, title or tags, short lines
import pickle,re,sys
M=pickle.load(open('/tmp/eng/meta/index.pkl','rb')); L=['CC0','BY4','BY3','NC3','NC4','S+']
lic={}
for f,g in M.items():
    for r,ids,l in g:
        for i,c in zip(ids,l): lic[i]=c
R=pickle.load(open('/tmp/eng/meta/fs.pkl','rb')); a=re.compile(sys.argv[1],re.I); b=re.compile(sys.argv[2],re.I) if len(sys.argv)>2 else None; n=0
for i,t,tag,d,u in R:
    c=lic.get(int(i),9)
    if c>2: continue
    if a.search(t+' | '+tag) and not(b and b.search(t+' | '+tag+' | '+u)):
        n+=1; print(i,L[c],u[:16],'|',t[:70],'|',d[:110])
print(n)
