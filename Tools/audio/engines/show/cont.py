# cont.py <out.jpg> <id>:<cyl>:<lo>:<hi>[:t0:t1] ... : engine speed from the SPACING of the lines (strong at k*c, weak between), c = rpm/120
import sys; sys.path.insert(0,'/tmp/eng/v8')
from trk import *
def contrast(a):
    i,cyl,lo,hi,t0,t1=a; x=get(i); hop=.02; M=420; T=np.arange(t0,t1,hop); R=np.geomspace(lo,hi,M); c=R/120; Wn=np.array([.09,.13,.19,.28,.41,.6]); cl=np.array([int(np.argmin(np.abs(np.log(Wn*q/3.6)))) for q in c]); nf=1<<16; S=np.zeros((len(T),M)); N0=int(.6*SR); pad=np.pad(x,(N0,N0))
    for n,t in enumerate(T):
        for u in np.unique(cl):
            N=int(Wn[u]*SR); m=int(t*SR)+N0-N//2; X=np.abs(np.fft.rfft(pad[m:m+N]*np.hanning(N),nf)); top=X[:int(900/SR*nf)].max(); X=np.log(X+3e-3*top+1e-12); k=np.where(cl==u)[0]; q=c[k]; s=0; w=0
            for h in range(1,31):
                f=q*h; ok=(f>28)&(f<700); g=(1.6 if h%cyl==0 else 1. if h%(cyl/2)==0 else .7)*ok
                def at(v): b=np.maximum(v,1)/SR*nf; j=b.astype(int); return X[j]*(1-(b-j))+X[j+1]*(b-j)
                s=s+g*(at(f)-.5*(at(f-q/2)+at(f+q/2))); w=w+g
            S[n,k]=s/np.maximum(w,1e-9)
    return T,R,S
def way(S,smooth=2.2,K=16):
    n,M=S.shape; C=S[0].copy(); B=np.zeros((n,M),int)
    for i in range(1,n):
        best=np.full(M,-1e9); arg=np.zeros(M,int)
        for d in range(-K,K+1):
            c=np.full(M,-1e9); s0=max(0,-d); s1=min(M,M-d); c[s0:s1]=C[s0+d:s1+d]-.003*smooth*d*d; m=c>best; best[m]=c[m]; arg[m]=(np.arange(M)+d)[m]
        C=best+S[i]; B[i]=arg
    p=np.zeros(n,int); p[-1]=C.argmax()
    for i in range(n-1,0,-1): p[i-1]=B[i][p[i]]
    return p
def picture(i,c,t0,t1,T,r,s,fm=700):
    x=get(i)[int(t0*SR):int(t1*SR)]; N=int(SR*.16); W=1800; hop=max(1,(len(x)-N)//W); w=np.hanning(N); S=np.array([np.abs(np.fft.rfft(x[k*hop:k*hop+N]*w,4*N)) for k in range(min(W,(len(x)-N)//hop))]).T
    f=np.fft.rfftfreq(4*N,1/SR); S=S[f<fm]; S=20*np.log10(S+1e-6); S=S-np.percentile(S,99.7); im=(cm.magma(np.clip((S+50)/50,0,1))[::-1,:,:3]*255).astype('u1'); im=Image.fromarray(im).resize((1800,420)); d=ImageDraw.Draw(im); d.text((4,4),f'{i} {c} cyl {t0:.1f} to {t1:.1f} s, 0 to {fm} Hz; green = firing',fill=(255,255,255))
    X=(T-t0)/(t1-t0)*1800; Y=420-r*c/120/fm*420
    for a,b,y in zip(X,s>.35,Y): d.point((a,y),fill=(80,255,80) if b else (80,160,255)); d.point((a,y+1),fill=(80,255,80) if b else (80,160,255))
    for k in range(1,15): d.text((120*k,405),f'{t0+(t1-t0)*k/15:.1f}:{np.interp(t0+(t1-t0)*k/15,T,r):.0f}',fill=(120,255,120))
    return im
if __name__=='__main__':
    J=[]; K=[]
    for s in sys.argv[2:]:
        q=s.split(':'); i=q[0]; c=int(q[1]); lo,hi=float(q[2]),float(q[3]); L=len(get(i))/SR-.05; t0=float(q[4]) if len(q)>4 else 0; t1=min(L,float(q[5])) if len(q)>5 else L; n=max(1,int((t1-t0)/6)); n1=int(round((t1-t0)/.02)); e=np.linspace(0,n1,n+1).astype(int); J+=[(i,c,lo,hi,t0+a*.02,t0+b*.02-1e-6) for a,b in zip(e[:-1],e[1:])]; K.append((i,c,t0,t1,n))
    with P(4) as p: Q=list(p.map(contrast,J))
    rows=[]; at=0
    for i,c,t0,t1,n in K:
        part=Q[at:at+n]; at+=n; T=np.concatenate([p[0] for p in part]); R=part[0][1]; S=np.concatenate([p[2] for p in part]); p=way(S); r=gaussian_filter1d(R[p],1.5); s=S[np.arange(len(T)),p]; pickle.dump((T,r,s),open(f'/tmp/eng/v8/{i}_{int(t0)}.pkl','wb')); rows.append(picture(i,c,t0,t1,T,r,s)); print(i,c,'rpm %.0f to %.0f, contrast %.2f'%(np.percentile(r,1),np.percentile(r,99),s.mean()))
    o=Image.new('RGB',(1800,424*len(rows)))
    for k,im in enumerate(rows): o.paste(im,(0,424*k))
    o.save(sys.argv[1],quality=85)
