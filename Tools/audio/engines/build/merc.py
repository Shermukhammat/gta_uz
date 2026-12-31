import sys,os,pickle; sys.path.insert(0,'/tmp/eng/t')
from bank import *
from concurrent.futures import ProcessPoolExecutor as P
C='/tmp/eng/clips/'; W='/tmp/eng/w/'
def f(i): return W+i+'.wav' if os.path.exists(W+i+'.wav') else C+i+'.wav'
# name: (file, hint, span)
S=dict(
 ex_on_sweep=('162501',[(.05,1800),(2.35,7200)],.2), ex_on_13=('162506',[(.03,1295),(1.85,1295)],.08), ex_on_26=('162509',[(.03,2567),(4.75,2567)],.06), ex_on_62=('162512',[(.03,6200),(1.55,6200)],.06),
 ex_off_sweep=('162504',[(.9,6200),(7.6,1450)],.2), ex_idle=('162515',[(.03,1065),(8.1,1065)],.12), ex_free_24=('162518',[(.03,2430),(3.95,2430)],.06), ex_free_62=('162521',[(.03,6200),(1.85,6200)],.1),
 ba_on_sweep=('162499',[(1.0,1800),(4.15,7200)],.2), ba_on_13=('162507',[(.03,1295),(1.85,1295)],.08), ba_on_26=('162510',[(.03,2556),(4.75,2556)],.06), ba_on_62=('162513',[(.03,6200),(1.55,6200)],.06),
 ba_off_sweep=('162502',[(.1,7000),(4.,1500)],.2), ba_idle=('162516',[(.03,1065),(8.1,1065)],.12), ba_free_24=('162519',[(.03,2430),(3.95,2430)],.06), ba_free_62=('162522',[(.03,6200),(1.85,6200)],.1),
 fa_on_sweep=('162500',[(1.0,1800),(4.15,7200)],.3))
def one(k):
    i,h,sp=S[k]; x=load(f(i)); h=[(min(t,len(x)/SR-.03),r) for t,r in h]; x,n,ph,r,s=src(x,4,h,span=sp); m,_=marks(n,ph); e=[np.sqrt(np.mean(x[int(a):int(b)]**2)) for a,b in zip(m[:-1],m[1:])]
    return k,(x,n,ph),(i,int(r.min()),int(r.max()),round(s,2),len(m)-1,round(float(np.min(e)),4),round(float(np.max(e)),4))
if __name__=='__main__':
    D={}
    with P(4) as p:
        for k,d,t in p.map(one,S): D[k]=d; print(k,*t)
    pickle.dump(D,open('/tmp/eng/t/merc.pkl','wb'))
