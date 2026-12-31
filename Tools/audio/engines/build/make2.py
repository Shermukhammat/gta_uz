# second version of the bank maker: turns stay in the order of the recording, and every turn knows which ones can follow it
import sys,base64; sys.path.insert(0,'/tmp/eng/t')
from make import *
RATES={0:OUT,1:16000}
def run_of(R,rb,N,rng,morph=1400.,keep=.7,spread=.2):
    """N turns in a row (or two rows) around the speed rb, brought to exactly this speed; second result: the number each has in the recording"""
    lb=np.log(rb); d=R.lr-lb; k=np.arange(len(d)); steady=np.ptp(R.lr)<.12
    if steady:
        if len(k)>=2*N: a=int(rng.integers(0,len(k)-N+1)); q=k[a:a+N]
        else: q=k[:N]
    else:
        # the row of turns whose middle is nearest to the speed
        n=min(N,len(k)); m=np.array([abs(d[a:a+n].mean())+.15*max(0,np.abs(d[a:a+n]).max()-spread) for a in range(len(k)-n+1)]); a=int(m.argmin()); q=k[a:a+n]
    lv=np.array([R.level(R.lr[i]) for i in q]); z=np.clip(np.log(R.e[q]/lv),-.5,.5); z=z-np.median(z)
    L=int(round(OUT*120/rb)); Y=np.array([R.grab(R.p[i],L) for i in q])/(lv*np.exp(z*(1-keep)))[:,None]; u=R.lr[q]-lb; u0=np.clip(0,u.min(),u.max()); W=np.exp(-.5*((u-u0)/.06)**2)
    if len(q)>=6 and morph and np.ptp(u)>.02:
        A=np.stack([np.ones(len(u)),u-u0],1); G=np.linalg.solve((A*W[:,None]).T@A+np.diag([1e-6,2e-3*W.sum()]),(A*W[:,None]).T); sl=(G@Y)[1]; f=np.fft.rfft(sl); fr=np.arange(len(f))*OUT/len(sl); f*=1/(1+(fr/morph)**6); Y=Y-np.clip(u-u0,-.2,.2)[:,None]*np.fft.irfft(f,len(sl))[None]
    return Y,q
def rows(g,rb,N,rng):
    """from the recordings of one microphone: rows of turns, longest first. [(Y, recording, numbers)]"""
    D=np.array([np.abs(r.lr-np.log(rb)).min() for r in g]); C=np.array([(np.abs(r.lr-np.log(rb))<.08).sum() for r in g]); ok=[i for i in range(len(g)) if D[i]<.045 and C[i]>=4]
    if not ok: ok=[int(D.argmin())]
    ok=sorted(ok,key=lambda i:(-min(C[i],N),D[i]))[:2]
    parts=[N] if len(ok)==1 else [N-N*2//5,N*2//5]; out=[]
    for i,n in zip(ok,parts):
        Y,q=run_of(g[i],rb,n,rng); out.append((Y,i,q))
    return out
def bins2(recs,N,level,seed=1,few=None):
    rng=np.random.default_rng(seed); out=[]; rowsets=[]
    for b,rb in enumerate(BINS):
        n=N if few is None else few(rb); L=int(round(OUT*120/rb)); mix=None; chain=None
        for w,g in recs:
            R=rows(g,rb,n,rng); Y=np.concatenate([r[0] for r in R]); 
            if len(Y)<n: Y=Y[np.arange(n)%len(Y)]
            c=np.zeros(n,bool); at=0
            for r in R: c[at+1:min(at+len(r[0]),n)]=True; at+=len(r[0])
            mix=w*Y if mix is None else mix+w*Y; chain=c if chain is None else chain&c
        q=np.fft.rfft(mix[:,:L],axis=1); fr=np.fft.rfftfreq(L,1/OUT); e=np.sqrt((np.abs(q)**2*aw(fr)**2).sum(1).mean()*2)/L; out.append(mix/e*10**(level(rb)/20)); rowsets.append(chain)
    return out,rowsets
def weigh(Y,L):
    """what the ear hears of a turn (A-weighted), without its margin"""
    q=np.fft.rfft(Y[:,:L],axis=1); fr=np.fft.rfftfreq(L,1/OUT); return np.fft.irfft(q*(aw(fr)+.03),L)
def links(B,rowsets):
    """for every speed: (turns, 5): three that can follow, best partner above, best partner below"""
    E=[]
    for Y,rb,c in zip(B,BINS,rowsets):
        L=int(round(OUT*120/rb)); n=len(Y); m=int(L*M); h=np.r_[np.ones(1),np.zeros(0)]
        d=np.diff(Y,axis=1)*OUT/2000+Y[:,1:]*.35                    # differences count more in the high notes
        tail=d[:,L:L+m]; head=d[:,:m]; T=((tail[:,None]-head[None])**2).mean(2)/(np.sqrt((tail**2).mean(1)[:,None]*(head**2).mean(1)[None])+1e-12)
        V=weigh(Y,L); V=V/np.sqrt((V**2).sum(1))[:,None]; S=V@V.T
        # the turn that really came next (i+1) is what we would like; others should be like it
        want=np.zeros((n,n))
        for i in range(n):
            j=i+1 if i+1<n and c[i+1] else i; want[i]=1-S[j]
        cost=T+.6*want; cost[np.arange(n),np.arange(n)]=1e9
        for i in range(n):
            if i+1<n and c[i+1]: cost[i,i+1]=-1
        o=np.argsort(cost,axis=1)[:,:3]; 
        if n<4: o=np.array([[(i+1)%n,(i+2)%n,(i+1)%n] for i in range(n)])
        E.append(np.c_[o,np.zeros((n,2),int)])
    P=[]
    for Y,rb in zip(B,BINS):
        L=int(round(OUT*120/rb)); V=weigh(Y,L); t=np.arange(512)/512*L; i=t.astype(int); w=t-i; V=np.c_[V,V[:,:1]]; V=V[:,i]*(1-w)+V[:,i+1]*w; P.append(V/np.sqrt((V**2).sum(1))[:,None])
    for a in range(len(B)):
        if a+1<len(B): E[a][:,3]=(P[a]@P[a+1].T).argmax(1)
        if a: E[a][:,4]=(P[a]@P[a-1].T).argmax(1)
    return E
def save2(name,layers,cyl,out='/tmp/eng/t/banks/'):
    """layers: {layer: {side: (bins, rowsets)}}"""
    os.makedirs(out,exist_ok=True); G=48; pos=0; W=[]; T=[]; K=[]
    for ln,sides in layers.items():
        rate=RATES[ln]
        for sn,(B,c) in sides.items():
            for rb,Y,E in zip(BINS,B,links(B,c)):
                L=int(round(rate*120/rb)); S=int(np.ceil(L*(1+M)))+2
                if rate!=OUT:
                    L0=int(round(OUT*120/rb)); t=np.arange(S)*L0/L; h=firwin2(129,[0,.42*rate/OUT*2,.5*rate/OUT*2,1],[1,1,0,0]); Y=np.array([np.interp(t,np.arange(len(y)),fftconvolve(np.r_[y[:1]*np.ones(200),y,y[-1:]*np.ones(200)],h,'same')[200:-200]) for y in Y])
                p=np.abs(Y).max()/.89; q=Y/p; T.append(dict(layer=ln,side=sn,rpm=float(rb),length=L,span=S+2*G,count=len(Y),start=pos+G,gain=float(p),rate=rate,link=sum(map(len,K)))); K.append(E)
                for y in q: y=y[:S]; W.append(np.r_[y[0]*np.linspace(0,1,G)**2,y,y[-1]*np.linspace(1,0,G)**2]); pos+=S+2*G
    w=np.concatenate(W).astype('f4'); sf.write(out+name+'.wav',w,OUT,subtype='PCM_16'); json.dump(dict(name=name,cylinders=cyl,margin=M,guard=G,parts=T,links=base64.b64encode(np.concatenate(K).astype('u1').tobytes()).decode()),open(out+name+'.json','w')); print(name,round(len(w)/1e6,2),'M samples'); return w,T
