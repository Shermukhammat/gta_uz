import pickle,sys
I=pickle.load(open('/tmp/eng/meta/index.pkl','rb'))
W=dict(l.strip().split(' ',1) for l in open('/tmp/eng/want_bus.txt') if l.strip())
L={0:'CC0',1:'BY4',2:'BY3',3:'NC3',4:'NC4',5:'S+'}
at={}
for f,g in I.items():
    for r,ids,lic in g:
        for k,(i,c) in enumerate(zip(ids,lic)):
            if str(i) in W: at[str(i)]=(f,r,k,L.get(c,c))
for i,n in W.items(): print(i,n[:60].ljust(60),at.get(i,'-- not there'))
pickle.dump({i:(a,W[i]) for i,a in at.items()},open('/tmp/eng/meta/at_bus.pkl','wb'))
