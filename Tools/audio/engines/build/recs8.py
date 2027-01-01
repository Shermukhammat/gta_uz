# recs8.py: exact crank phase of the V8 and straight six recordings -> recs8.pkl {name: (x, n, ph)} + tracks {name: (T, r)}
import sys; sys.path.insert(0,'/tmp/eng/t'); sys.path.insert(0,'/tmp/eng/v8')
import pickle
from trk import get
from track import *
from concurrent.futures import ProcessPoolExecutor as P
from PIL import Image,ImageDraw
from matplotlib import cm
def H(s,k): return [(float(a),float(b)*k) for a,b in (q.split(':') for q in s.replace(' ','').split(','))]
MAS="24.8:130,25.0:155,25.45:115,25.7:120,26.06:180,26.4:195,26.9:100,27.3:130,27.7:165,28.1:120,28.35:150,28.7:120,29.0:170,29.4:105,29.7:105,30.3:130,30.9:150,31.6:165,32.2:172,32.5:180"
MAS2="39.7:150,40.1:155,40.6:180,41.0:200,41.4:208,41.7:215,41.9:250,42.2:345,42.5:300,42.8:262,43.2:290,43.5:235,43.7:240,44.1:345,44.5:270"
MAS3="47.3:250,47.6:245,48.0:255,48.4:270,48.9:275,49.3:282,49.8:310,50.05:350,50.3:400,50.6:400,50.8:350,51.1:250,51.5:150"
MAS4="54.3:95,54.8:105,55.3:115,55.75:120,56.2:128,56.7:130,57.5:133,57.8:170,58.1:220,58.45:275"
def ridge(x,lo,hi,t0,t1,hop=.01,win=.085,stiff=14.):
    """the brightest line between lo and hi Hz"""
    T=np.arange(t0,t1,hop); M=300; F=np.geomspace(lo,hi,M); nf=1<<15; S=np.zeros((len(T),M)); W=[int(SR*.17),int(SR*.1),int(SR*.065)]; pad=np.pad(x,(SR,SR)); cl=np.digitize(F,[110,190])
    for i,t in enumerate(T):
        for u,N in enumerate(W):
            a=int(t*SR)+SR-N//2; X=np.abs(np.fft.rfft(pad[a:a+N]*np.hanning(N),nf))/N; k=cl==u; b=F[k]/SR*nf; j=b.astype(int); S[i,k]=X[j]*(1-(b-j))+X[j+1]*(b-j)
    S=np.log(S+S.max(1,keepdims=True)*.01+1e-9); S=S-S.max(1,keepdims=True); K=22; C=S[0].copy(); B=np.zeros((len(T),M),int)
    for i in range(1,len(T)):
        best=np.full(M,-1e9); arg=np.zeros(M,int)
        for d in range(-K,K+1):
            c=np.full(M,-1e9); s0=max(0,-d); s1=min(M,M-d); c[s0:s1]=C[s0+d:s1+d]-.0009*stiff*d*d; m=c>best; best[m]=c[m]; arg[m]=(np.arange(M)+d)[m]
        C=best+S[i]; B[i]=arg
    p=np.zeros(len(T),int); p[-1]=C.argmax()
    for i in range(len(T)-1,0,-1): p[i-1]=B[i][p[i]]
    return T,gaussian_filter1d(F[p],1.5)
def pk(f,t0,t1,step=.06):
    T,r,s=pickle.load(open('/tmp/eng/v8/'+f+'.pkl','rb')); t=np.arange(t0,t1,step); return [(float(a),float(b)) for a,b in zip(t,np.interp(t,T,r))]
# name: (recording, cylinders, order that is made to stand still, hints or ridge, span, from, to)
S=dict(
 xk1=('113204',8,8,lambda:pk('113204_0',.1,77.9),.1), xk2=('113203',8,8,lambda:pk('113203_0',.1,146.6),.1),
 m6a=('478597',8,16,lambda:[(1.3,770),(5,775),(5.3,830),(6,775),(7.0,770),(8.4,804),(9.5,770),(10.4,820),(11.2,770),(14.2,770)],.12), m6b=('478597',8,16,lambda:[(28.6,620),(33,637),(36.5,640),(37.6,660),(38.3,690)],.12),
 mas0=('465453',8,16,lambda:[(3.0,849),(7.9,849)],.06), mas0b=('465453',8,16,lambda:[(12,849),(18.9,849)],.06), mas1=('465453',8,8,lambda:H(MAS,15),.12), mas2=('465453',8,8,lambda:H(MAS2,15),.12), mas3=('465453',8,8,lambda:H(MAS3,15),.12), mas4=('465453',8,8,lambda:H(MAS4,15),.12),
 et1=('614697',6,6,lambda:pk('614697_0',6.2,111.6),.08), et2=('614700',6,6,lambda:pk('614700_0',.1,29.9),.08), et3=('614698',6,12,lambda:[(38.2,705),(42.9,715)],.1), tr6=('435212',6,12,lambda:[(17,1020),(70,1020)],.06),
 race1=('185151',6,6,lambda:('ridge',55,345,.2,60.8),.09), race2=('185150',6,6,lambda:('ridge',55,290,1.9,24.3),.09))
def one(k):
    i,cyl,h,hint,sp=S[k]; x=get(i).astype('f8'); x=x-x.mean(); q=hint()
    if q[0]=='ridge':
        T,f=ridge(x,*q[1:]); q=[(float(a),float(b)*120/cyl) for a,b in zip(T[::4],f[::4])]
    q=[(min(t,len(x)/SR-.05),r) for t,r in q]; T,r,s=coarse(x,cyl,q,span=sp,smooth=10.); n,ph,g,_=fine(x,T,r,h); e=SR//2; return k,(x[:int(n[-1])+e].astype('f4'),n,ph),(T,r),round(float(s),2)
def orders(name,d,cyl,W=1800,Hh=230,maxo=None):
    """straight level lines at whole orders = the phase is right"""
    x,n,ph=d; maxo=maxo or cyl*3; O,cyc=order(x,n,ph,cyc=6); O=O[:maxo*cyc+1]; O=20*np.log10(O+1e-9); O=O-np.percentile(O,99.5); im=(cm.magma(np.clip((O+40)/40,0,1))[::-1,:,:3]*255).astype('u1'); im=Image.fromarray(im).resize((W,Hh)); g=ImageDraw.Draw(im); g.text((4,2),f'{name}: {O.shape[1]} steps, orders 0 to {maxo}; firing = {cyl}',fill=(255,255,255))
    for o in(cyl,2*cyl): y=Hh-o*Hh/maxo; g.line((0,y,8,y),fill=(80,255,80))
    return im
if __name__=='__main__':
    K=sys.argv[2:] or list(S); D={}
    with P(4) as p:
        for k,d,t,s in p.map(one,K):
            D[k]=(d,t); m,_=marks(d[1],d[2]); print(k,S[k][0],'rpm %.0f to %.0f'%(t[1].min(),t[1].max()),'score',s,len(m)-1,'turns')
    try: A=pickle.load(open('/tmp/eng/v8/recs8.pkl','rb'))
    except Exception: A={}
    A.update(D); pickle.dump(A,open('/tmp/eng/v8/recs8.pkl','wb')); im=[orders(k,D[k][0],S[k][1]) for k in K]; o=Image.new('RGB',(1800,234*len(im)))
    for j,a in enumerate(im): o.paste(a,(0,234*j))
    o.save(sys.argv[1],quality=86)
