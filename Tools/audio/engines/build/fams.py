# fams.py <name> ...: the engine banks of the game
import sys; sys.path.insert(0,'/tmp/eng/t')
from make4 import *
from concurrent.futures import ProcessPoolExecutor as PP
PH=[(25,-9),(60,-6),(120,-3),(250,0),(500,1.5),(1000,2),(2500,1),(5000,-1),(12000,-4)]           # outside: less rumble, more of what a phone can play
CAB=[(30,-1),(70,1.5),(140,2),(280,0),(500,-1.5),(1000,-6),(2000,-12),(4000,-20),(9000,-32)]          # from the seat
few=lambda side:(lambda r:6 if r<1150 else 7 if r<1500 else 10) if side else (lambda r:13 if r<1000 else 10 if r<1500 else 9)
MGB_ON=[(45.5,47.2),(49.7,52.3),(53.9,56.9),(61.6,66.5),(74.7,78.4),(104.1,107.6),(109.6,111),(123.1,126.6)]; MGB_OFF=[(52.6,53.4),(57.4,58.9),(59.9,61),(66.9,68),(78.7,80.1),(101.2,103),(107.9,108.8),(116,117.5),(121.8,122.7),(127.4,129.9)]
def pairs(t):
    q=[tuple(map(float,a.split(':'))) for a in t.replace(' ','').split(',')]; up=[]; dn=[]
    for (a,f),(b,g) in zip(q[:-1],q[1:]): (up if g>f*1.08 else dn if g<f*.93 else []).append((a+.06,b-.05))
    return up,dn
import recs
LADA_ON,LADA_OFF=pairs(recs.LADA); KAN_ON,KAN_OFF=pairs(recs.KANGOO); ALFA_ON=[(.35,1.4),(1.4,2.0),(2.65,3.93),(5.95,9.95)]; ALFA_OFF=[(2.05,2.6),(4.0,5.15),(10.05,11)]
def load_all():
    D=pickle.load(open('/tmp/eng/t/merc.pkl','rb')); E=pickle.load(open('/tmp/eng/t/recs.pkl','rb'))
    for k,(x,n,ph) in E.items(): D[k]=(np.asarray(x[:n[-1]+SR//2]),n,ph)
    return D
def lon(top=-14,ref=6500,sl=5.5): return lambda r:top+sl*np.log2(r/ref)
def loff(b=-29.5,ref=850,sl=2.6): return lambda r:b+sl*np.log2(max(r,700)/ref)
def sh(s,*g):
    x,n,ph=s
    for k in g: x=shape(x,k)
    return x,n,ph
# ---- the families: job(layer, side) -> [(weight, Mic)], loudness
def new(D,lay,side,take=4,eq=()):
    """newer four cylinder cars: Mercedes on the test bench, three microphones"""
    ref={0:piece(D['fa_off_sweep'],1600,5800),1:piece(D['fa_on_sweep'],2300,6800)}
    def q(k,lo,hi,r,st=.85): return colour(D[k],r,lo,hi,st)
    M={}
    for m in('fa','ex','ba'):
        if side:
            s=D[m+'_on_sweep'] if m=='fa' else q(m+'_on_sweep',2300,6800,ref[1]); M[m]=([s,D['fa_on_13'] if m=='fa' else q(m+'_on_13',1200,1400,piece(D['fa_on_13'],1200,1400))],[q(m+'_on_26',2300,2900,piece(s,2300,2900),.9),q(m+'_on_62',5700,6700,piece(s,5700,6700),.9)])
        else: M[m]=([D['fa_off_sweep'] if m=='fa' else q(m+'_off_sweep',1600,5800,ref[0]),D['fa_idle'] if m=='fa' else q(m+'_idle',900,1300,piece(D['fa_idle'],900,1300))],[])
    w=((.7,'ba'),(.5,'ex')) if lay else ((.6,'fa'),(.5,'ex'),(.3,'ba')); f=lambda s:Rec4(*sh(s,CAB if lay else PH,*eq),take=take)
    return [(a,Mic4([f(s) for s in M[m][0]],[f(s) for s in M[m][1]])) for a,m in w]
def old(D,lay,side,take=4,eq=(),front=.45):
    """old four cylinder cars: MGB at the rear bumper on the road, Lada 1500 from the front; above 3700 rpm an Alfa's pipe"""
    far=piece(D['fa_on_sweep'],2300,4300) if side else piece(D['fa_off_sweep'],1600,4300); on,off=(MGB_ON,LADA_ON) if side else (MGB_OFF,LADA_OFF)
    mg=colour(D['mgb'],far,1700,3700,.45,spans=on); la=colour(D['lada'],far,1700,4200,.45,spans=off); mref=piece(mg,2600,3700,on)
    al=colour(D['alfa'],mref,2600,3900,.95,spans=ALFA_ON if side else ALFA_OFF); f=lambda s,sp,**k:Rec4(*sh(s,CAB if lay else PH,*eq),spans=sp,take=take,**k)
    pipe=[f(mg,on),f(al,ALFA_ON if side else ALFA_OFF,lo=0)]; ideal=colour(D['mgb_idle'],piece(la,850,1000,[(47,49),(65,67)]) if not side else far,900,1200,.4)
    if not side: pipe.append(f(ideal,[(6,38)]))
    return [(1-front,Mic4(pipe)),(front,Mic4([f(la,off+([(47,49),(65,67)] if not side else []))]))]
def v16(D,lay,side,take=4,eq=()):
    """1.5 and 1.6 with sixteen valves: Mazda 323 under the hood, Kangoo 1.6 on board, Alfa's pipe on the road"""
    far=piece(D['fa_on_sweep'],1900,3400) if side else piece(D['fa_off_sweep'],1600,4300); f=lambda s,sp,**k:Rec4(*sh(s,CAB if lay else PH,*eq),spans=sp,take=take,**k)
    aon=ALFA_ON if side else ALFA_OFF; al=colour(D['alfa'],far,1900,3400 if side else 4300,.7,spans=aon); 
    if side:
        m1=colour(D['mazda1'],far,1900,3400,.6); ka=colour(D['kangoo'],piece(m1,2300,3300),2300,3300,.8,spans=KAN_ON); hood=Mic4([f(m1,None),f(ka,KAN_ON)],[f(colour(D['mazda2'],piece(m1,2200,2700),2200,2700,.9),None),f(colour(D['mazda3'],piece(m1,2800,3300),2800,3100,.9),None)])
        mg=colour(D['mgb'],piece(al,1900,3600,aon),1900,3600,.8,spans=MGB_ON); pipe=Mic4([f(al,aon),f(mg,MGB_ON)])
    else:
        ka=colour(D['kangoo'],far,1600,4300,.6,spans=KAN_OFF); idle=colour(D['ba_idle'],far,900,1200,.4); hood=Mic4([f(ka,KAN_OFF),f(idle,None)]); mg=colour(D['mgb'],far,1500,3600,.6,spans=MGB_OFF); pipe=Mic4([f(mg,MGB_OFF),f(al,aon),f(colour(D['mgb_idle'],far,900,1200,.4),[(6,38)])])
    return [(.65,hood),(.45,pipe)] if lay else [(.5,hood),(.6,pipe)]
def small(D,lay,side,take=3,eq=((60,-3),(150,-1),(400,0),(1200,2),(3000,3),(8000,1))):
    """0.8 with three cylinders (Tico, Matiz, Damas, Labo): three of the four firings of each turn, brighter"""
    f=lambda s,sp,**k:Rec4(*sh(s,CAB if lay else PH,eq),spans=sp,take=take,**k)
    if side:
        far=piece(D['fa_on_sweep'],1900,3400); mg=colour(D['mgb'],far,1700,3700,.55,spans=MGB_ON); al=colour(D['alfa'],piece(mg,2600,3700,MGB_ON),2600,3900,.95,spans=ALFA_ON); pipe=Mic4([f(mg,MGB_ON),f(al,ALFA_ON)])
        m1=colour(D['mazda1'],far,1900,3400,.6); ka=colour(D['kangoo'],piece(m1,2300,3300),2300,3300,.8,spans=KAN_ON); hood=Mic4([f(m1,None),f(ka,KAN_ON)],[f(colour(D['mazda2'],piece(m1,2200,2700),2200,2700,.9),None)])
    else:
        far=piece(D['fa_off_sweep'],1600,4300); mg=colour(D['mgb'],far,1500,3600,.6,spans=MGB_OFF); al=colour(D['alfa'],far,2600,4300,.8,spans=ALFA_OFF); pipe=Mic4([f(mg,MGB_OFF),f(al,ALFA_OFF),f(colour(D['mgb_idle'],far,900,1200,.4),[(6,38)])])
        ka=colour(D['kangoo'],far,1600,4300,.6,spans=KAN_OFF); la=colour(D['lada'],far,1700,4200,.5,spans=LADA_OFF); hood=Mic4([f(ka,KAN_OFF),f(la,[(47,49),(65,67)])],[f(la,LADA_OFF)])
    return [(.6,hood),(.5,pipe)] if lay else [(.5,hood),(.6,pipe)]
def turbo3(D,lay,side): return new(D,lay,side,take=3,eq=(((60,0),(150,1.5),(400,1),(1000,-1),(3000,-3),(8000,-5)),))
def big(D,lay,side):
    """2.0 to 2.4 and turbo cars: an Alfa's pipe on the road and the engine bay of the Mercedes, deeper"""
    eq=((50,2),(120,3),(300,1),(1000,-1),(3000,-3),(8000,-6)); f=lambda s,sp=None,**k:Rec4(*sh(s,CAB if lay else PH,eq),spans=sp,**k)
    if side:
        far=piece(D['fa_on_sweep'],1900,5000); al=colour(D['alfa'],far,1900,5000,.65,spans=ALFA_ON); ba=colour(D['ba_on_sweep'],far,1900,5000,.7); return [(.6 if lay else .45,Mic4([f(ba),f(colour(D['ba_on_13'],piece(D['fa_on_13'],1200,1400),1200,1400,.8))],[f(colour(D['ba_on_26'],piece(ba,2300,2900),2300,2900,.9))])),(.5 if lay else .65,Mic4([f(al,ALFA_ON),f(colour(D['ex_on_sweep'],piece(al,2000,5000,ALFA_ON),2000,5000,.8)),f(colour(D['ex_on_13'],piece(D['fa_on_13'],1200,1400),1200,1400,.8))]))]
    far=piece(D['fa_off_sweep'],1600,5000); al=colour(D['alfa'],far,2600,5000,.7,spans=ALFA_OFF); return [(.6 if lay else .45,Mic4([f(colour(D['ba_off_sweep'],far,1600,5000,.8)),f(colour(D['ba_idle'],piece(D['fa_idle'],900,1300),900,1300,.8))])),(.5 if lay else .65,Mic4([f(colour(D['ex_off_sweep'],far,1600,5000,.8)),f(colour(D['ex_idle'],piece(D['fa_idle'],900,1300),900,1300,.8))],[f(al,ALFA_OFF)]))]
F=dict(i4_new=(4,lambda D,l,s:new(D,l,s),lon(),loff()), i4_old=(4,lambda D,l,s:old(D,l,s),lon(-12.5),loff(-27)), i4_16v=(4,lambda D,l,s:v16(D,l,s),lon(-13.5),loff(-28.5)),
 i3_small=(3,small,lon(-13.5),loff(-28)), i3_turbo=(3,turbo3,lon(-14.5),loff(-30.5)), i4_big=(4,big,lon(-14),loff(-30.5)))
def job(j):
    k,lay,side=j; cyl,make,Lo,Lf=F[k]; mics=make(load_all(),lay,side); lev=(Lo if side else Lf) if not lay else ((lambda r:Lo(r)-3.5) if side else (lambda r:Lf(r)-1.5)); return j,bins3(mics,10,lev,seed=1+lay*2+side,few=few(side)),[[(int(np.exp(R.lr.min())),int(np.exp(R.lr.max())),len(R.lr),R.turn) for R in m.back+m.rest] for w,m in mics]
if __name__=='__main__':
    N=sys.argv[1:] or list(F)
    with PP(4) as p:
        R={}
        for j,b,i in p.map(job,[(k,l,s) for k in N for l in(0,1) for s in(0,1)]): R[j]=b; print(*j,i)
    for k in N: save2(k,{l:{s:R[k,l,s] for s in(0,1)} for l in(0,1)},F[k][0])
