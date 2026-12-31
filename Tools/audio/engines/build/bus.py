# bus.py: the diesel of the bus. Six cylinders: a Cummins 5.9 (idle), a 2.0 HDI that is revved (six of its firings make one
# turn, so it runs 1.5 times slower) and a city bus pulling away
import sys; sys.path.insert(0,'/tmp/eng/t')
from make4 import *
import fams
from concurrent.futures import ProcessPoolExecutor as PP
B=520*STEP3**np.arange(28); setbins(B); globals()['BINS']=B                    # 520 .. 2640 rpm
PH=[(28,-8),(50,-3),(90,0),(180,1.5),(350,2),(700,1.5),(1500,1),(3000,-1),(6000,-4),(12000,-9)]
CAB=[(28,-2),(60,1.5),(120,2.5),(250,1),(500,-2),(1000,-6),(2000,-12),(4000,-20),(9000,-32)]
UP=[(10.7,11.04),(11.56,12.03),(12.42,12.8)]; DOWN=[(3.7,10.6),(11.08,11.48),(12.06,12.38),(12.85,13.15),(13.2,16.35)]; GO=[(8.6,13.3)]
def make(D,lay,side):
    f=lambda s,sp=None,cyl=6,**k:Rec4(*fams.sh(s,CAB if lay else PH),spans=sp,cyl=cyl,take=6,**k)
    ref=piece(D['cum'],700,800); hd=colour(D['hdi'],ref,850,960,.55)
    if side:
        go=colour(D['pull'],piece(hd,1400,2200,UP),1300,1600,.6); return [(.65,Mic4([f(hd,UP,4),f(D['cum'])],align=False)),(.5,Mic4([f(go,GO),f(hd,UP,4),f(D['cum'])],align=False))]
    return [(.6,Mic4([f(D['cum']),f(hd,DOWN,4)],align=False)),(.45,Mic4([f(hd,DOWN,4)],align=False))]
Lo=lambda r:-14.5+5*np.log2(r/2300); Lf=lambda r:-28+3.2*np.log2(max(r,520)/600)
few=lambda r:9 if r<800 else 8 if r<1200 else 9
def job(j):
    lay,side=j; D=pickle.load(open('/tmp/eng/t/busrec.pkl','rb')); mics=make(D,lay,side); lev=(Lo if side else Lf) if not lay else ((lambda r:Lo(r)-3) if side else (lambda r:Lf(r)-1))
    return j,bins3(mics,9,lev,seed=11+lay*2+side,few=few),[[(int(np.exp(R.lr.min())),int(np.exp(R.lr.max())),len(R.lr)) for R in m.back] for w,m in mics]
if __name__=='__main__':
    with PP(4) as p:
        R={}
        for j,b,i in p.map(job,[(l,s) for l in(0,1) for s in(0,1)]): R[j]=b; print(*j,i)
    save2('bus',{l:{s:R[l,s] for s in(0,1)} for l in(0,1)},6)
