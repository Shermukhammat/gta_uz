# coh.py <bank>: how alike neighbouring turns are when the game plays the bank (compare with the recordings: same.py)
import sys,subprocess,os; sys.path.insert(0,'/tmp/eng/t')
from delay import *
from concurrent.futures import ThreadPoolExecutor as TP
def coh(Y,bands=((1,8),(9,16),(17,32),(33,64)),W=8):
    Q=np.fft.rfft(Y,axis=1); o=[]
    for lo,hi in bands:
        s=[(np.abs(Q[a:a+W,lo:hi+1].mean(0))**2).sum()/(np.abs(Q[a:a+W,lo:hi+1])**2).mean(0).sum() for a in range(0,len(Q)-W+1,W//2)]; o.append(round(float(np.mean(s)),2))
    return o
def one(j):
    b,rpm,pull,cab=j; o=f'/tmp/eng/r/st_{os.path.basename(b)}_{rpm}_{pull}_{cab}'; subprocess.run(['dotnet','/tmp/uzsim/bin/sim.dll','measure','sound','steady',b,o,str(rpm),str(pull),str(cab),'3'],check=True)
    x,r=sf.read(o+'.wav'); x=resample_poly(x,147,160); T,rr,s=coarse(x,4,[(.05,rpm),(2.9,rpm)],span=.03); n,ph,g,i=fine(x,T,rr,4); Y,q=turns_at(sosfiltfilt(HP,x),n,ph,0); return j,coh(Y)
if __name__=='__main__':
    J=[(b,r,p,c) for b in sys.argv[1:] for c in (0,1) for p,rs in ((1,(1300,2000,2560,3200,4000,5000,6200)),(0,(850,1500,3000))) for r in rs]
    with TP(4) as p:
        for j,c in p.map(one,J): print(os.path.basename(j[0]),*j[1:],c)
