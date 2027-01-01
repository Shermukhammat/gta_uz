# loops.py: for the cars of the traffic: a few seamless loops of every engine, played by the game's own voice (sim measure sound steady)
import sys,os,subprocess; sys.path.insert(0,'/tmp/eng/t')
import numpy as np, soundfile as sf
from concurrent.futures import ThreadPoolExecutor
from scipy.signal import resample_poly,fftconvolve
BIN='/tmp/uzsim/bin'; B='/tmp/eng/t/banks/'; W='/tmp/eng/loops/'; OUT=sys.argv[1]
CARS=dict(i4_new=0,i4_old=0,i4_16v=0,i3_small=0,i3_turbo=0,i4_big=0,v8=0,i6=0); PETROL=[(850,0.),(1350,.25),(2100,.4),(3200,.55)]; BUS=[(600,0.),(950,.3),(1400,.6),(1900,.7)]; EV=[(1000,.5),(2600,.4),(5200,.4)]
J=[(k,r,p) for k in CARS for r,p in PETROL]+[('bus',r,p) for r,p in BUS]+[('ev',r,p) for r,p in EV]
if len(sys.argv)>2: J=[j for j in J if j[0] in sys.argv[2:]]
def one(j):
    k,rpm,pull=j; f=f'{W}{k}_{rpm}'; subprocess.run(['dotnet','sim.dll','measure','sound','steady','ev' if k=='ev' else B+k,f,str(rpm),str(pull),'0','7'],cwd=BIN,check=True,stdout=subprocess.DEVNULL)
    x,r=sf.read(f+'.wav'); x=resample_poly(x,2,3); r=32000; cyc=int(round(120/rpm*r)) if k!='ev' else 2000; n=max(2,round(2.6*r/cyc)); L=n*cyc; m=max(cyc,1600)
    # the end that fits best to the beginning: the turns of an engine are never quite alike in length
    a=int(.4*r); head=x[a:a+m]; lo=a+L-cyc*2; hi=a+L+cyc*2+m; seg=x[lo:hi]; c=fftconvolve(seg,head[::-1],'valid'); e=np.sqrt(np.maximum(np.convolve(seg**2,np.ones(m),'valid'),1e-12)); q=c/e/np.sqrt((head**2).sum()); s=int(q.argmax()); L=lo+s-a
    y=x[a:a+L].copy(); t=np.arange(m)/m; w=t*t*(3-2*t); rho=float(np.clip(q[s],0,1)); g=1/np.sqrt(w*w+(1-w)**2+2*rho*w*(1-w)); y[:m]=(y[:m]*w+x[a+L:a+L+m]*(1-w))*g
    # a round number of samples
    N=int(round(L/64))*64; y=np.interp(np.arange(N)*L/N,np.arange(L+1),np.r_[y,y[0]]); sf.write(f'{OUT}/{k}_loop_{rpm:04d}.wav',np.clip(y,-1,1),r,subtype='PCM_16'); return k,rpm,round(N/r,2),round(rho,2),round(float(np.abs(y).max()),2),round(20*np.log10(y.std()+1e-9),1)
if __name__=='__main__':
    os.makedirs(OUT,exist_ok=True)
    with ThreadPoolExecutor(4) as p:
        for t in p.map(one,J): print(*t)
