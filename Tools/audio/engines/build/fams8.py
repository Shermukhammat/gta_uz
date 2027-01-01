# fams8.py <v8|i6> ...: the engine banks of the big cars. V8: a Jaguar XK at its exhaust and a Maserati GranTurismo S that pulls;
# straight six: an old race car (start, burnout, hill climb) and a Jaguar E-type at its exhaust, idling like a Triumph TR6
import sys; sys.path.insert(0,'/tmp/eng/t'); sys.path.insert(0,'/tmp/eng/v8')
import fams
from fams import *
CONT=dict(xk1='113204_0',xk2='113203_0',et1='614697_0',et2='614700_0')
def load8():
    D=load_all(); A=pickle.load(open('/tmp/eng/v8/recs8.pkl','rb'))
    for k,(d,t) in A.items(): D[k]=(np.asarray(d[0],float),d[1],d[2]); D['~'+k]=t
    return D
def span(D,k,kind,least=.14,lo=0,hi=1e9,t0=0,t1=1e9):
    """the seconds in which the engine is revved up (kind 1) or falls or idles (kind 0) and was followed for sure"""
    T,r=D['~'+k]; h=T[1]-T[0]; l=gaussian_filter1d(np.log(r),.05/h); d=np.gradient(l)/h; d=gaussian_filter1d(d,.03/h); m=(d>.22) if kind else (d<-.12)|(r<900)&(np.abs(d)<.12); m&=(r>lo)&(r<hi)&(T>=t0)&(T<=t1)
    if k in CONT:
        from scipy.ndimage import minimum_filter1d
        a,_,s=pickle.load(open('/tmp/eng/v8/'+CONT[k]+'.pkl','rb')); m&=np.interp(T,a,minimum_filter1d(gaussian_filter1d(s,2),7))>.33
    e=np.flatnonzero(np.diff(np.r_[0,m.astype(int),0])); return [(float(T[a]),float(T[b-1])) for a,b in zip(e[::2],e[1::2]) if T[b-1]-T[a]>=least]
def v8(D,lay,side,eq=((40,1),(90,2.5),(180,2),(350,1),(900,0),(2500,-1),(6000,-3),(12000,-5)),pipe=.62):
    f=lambda s,sp=None,**k:Rec4(*sh(s,CAB if lay else PH,eq),spans=sp,cyl=8,**k)
    if side:
        far=piece(D['fa_on_sweep'],1900,4200); J=[(k,span(D,k,1,hi=4150)) for k in('xk2','xk1')]; M3=[(47.35,50.6)]; M4=[(54.35,58.4)]; M2=[(39.75,42.2),(43.7,44.1)]; M1=[(29.8,32.4),(25.8,26.35),(27,27.65),(28.75,28.98)]
        j=[f(colour(D[k],far,1900,3800,.62,spans=sp),sp) for k,sp in J]; m3=f(colour(D['mas3'],far,3700,5200,.5,spans=M3),M3); m4=f(colour(D['mas4'],far,1900,3800,.5,spans=M4),M4); m2=f(colour(D['mas2'],far,2200,4600,.5,spans=M2),M2); m1=f(colour(D['mas1'],far,1600,2700,.5,spans=M1),M1)
        return [(pipe,Mic4([j[0],j[1],m3],[m2])),(1-pipe+.1,Mic4([m4,m3,j[0]],[m2,m1]))]
    far=piece(D['fa_off_sweep'],1600,4300); J=[(k,span(D,k,0,hi=4150)) for k in('xk2','xk1')]; j=[f(colour(D[k],far,1400,3800,.62,spans=sp),sp) for k,sp in J]; idle=piece(D['xk1'],580,700,J[1][1])
    m6=colour(D['m6a'],idle,700,900,.5); M3=[(50.72,51.45)]; M2=[(42.25,42.8),(43.25,43.6),(44.15,44.45)]; m3=f(colour(D['mas3'],far,2300,5600,.5,spans=M3),M3); m2=f(colour(D['mas2'],far,2300,5600,.5,spans=M2),M2)
    return [(pipe,Mic4([j[1],j[0],m3],[m2])),(1-pipe+.1,Mic4([j[0],f(m6),m2],[m3]))]
def i6(D,lay,side,eq=((40,0),(90,1.5),(180,1.5),(350,1),(900,1.5),(2500,1),(6000,-2),(12000,-5)),front=.3):
    f=lambda s,sp=None,**k:Rec4(*sh(s,CAB if lay else PH,eq),spans=sp,cyl=6,**k)
    if side:
        far=piece(D['fa_on_sweep'],1900,5000); R=span(D,'race1',1,.12,t1=50.9)+[(9.3,9.8),(9.95,10.3),(51.0,51.35),(51.8,53.4),(54.9,57.4)]; r=f(colour(D['race1'],far,1900,5600,.82,spans=R),R); pull=[(51.8,53.4),(54.9,57.4),(9.3,10.3)]; p=f(colour(D['race1'],far,3900,5600,.82,spans=pull),pull)
        R2=span(D,'race2',1,.12); r2=f(colour(D['race2'],far,1900,4400,.82,spans=R2),R2); E=span(D,'et1',1)+[(72.6,74.4),(97.0,99.9)]; e=f(colour(D['et1'],far,1400,2600,.82,spans=E),E); E2=[(15.6,18.0)]; e2=f(colour(D['et2'],far,1300,2100,.82,spans=E2),E2)
        return [(1-front,Mic4([p,r,e],[r2])),(front+.1,Mic4([e,r,p],[e2,r2]))]
    far=piece(D['fa_off_sweep'],1600,4300); R=span(D,'race1',0,.12,lo=1150); r=f(colour(D['race1'],far,1600,4300,.72,spans=R),R); R2=span(D,'race2',0,.12,lo=1150); r2=f(colour(D['race2'],far,1600,4000,.72,spans=R2),R2)
    E=[(65.5,70.5),(79,95.5),(101.8,111)]; eo=span(D,'et1',0,lo=800); ref=piece(D['fa_idle'],900,1300); t=colour(D['tr6'],ref,950,1060,.55); e=colour(D['et1'],ref,640,720,.55,spans=E)
    return [(1-front,Mic4([f(t),r,f(e,E)],[r2])),(front+.1,Mic4([f(e,E),f(t),r],[f(e,eo),r2]))]
F8=dict(v8=(8,v8,lon(-12.6,sl=4.6),loff(-27.6,sl=2.9)), i6=(6,i6,lon(-13.2,sl=5.2),loff(-28.6,sl=2.7)))
def job(j):
    k,lay,side=j; cyl,make,Lo,Lf=F8[k]; mics=make(load8(),lay,side); lev=(Lo if side else Lf) if not lay else ((lambda r:Lo(r)-3.5) if side else (lambda r:Lf(r)-1.5)); return j,bins3(mics,10,lev,seed=31+lay*2+side,few=few(side)),[[(int(np.exp(R.lr.min())),int(np.exp(R.lr.max())),len(R.lr),R.turn) for R in m.back+m.rest] for w,m in mics]
if __name__=='__main__':
    N=sys.argv[1:] or list(F8)
    with PP(4) as p:
        R={}
        for j,b,i in p.map(job,[(k,l,s) for k in N for l in(0,1) for s in(0,1)]): R[j]=b; print(*j,i,flush=True)
    for k in N: save2(k,{l:{s:R[k,l,s] for s in(0,1)} for l in(0,1)},F8[k][0])
