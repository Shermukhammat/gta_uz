# how long the sound needs from the crank to the microphone: with the right delay the turns of a sweep look alike
import sys; sys.path.insert(0,'/tmp/eng/t')
from make import *
def turns_at(x,n,ph,tau,per=512):
    k=np.arange(np.ceil(ph[0]/(2*np.pi))+1,np.floor(ph[-1]/(2*np.pi))-1); q=(k[:,None]+np.arange(per)[None]/per)*2*np.pi
    t=np.interp(q,ph,n)+tau*SR; i=np.clip(t.astype(int),0,len(x)-2); w=t-i; ok=t[:,-1]<len(x)-2
    a,b=np.interp(k*2*np.pi,ph,n),np.interp((k+1)*2*np.pi,ph,n); return (x[i]*(1-w)+x[i+1]*w)[ok],(120*SR/(b-a))[ok]
def score(x,n,ph,tau,lo=5,hi=56,W=8,fmax=2500):
    Y,r=turns_at(x,n,ph,tau); Q=np.fft.rfft(Y,axis=1)[:,lo:hi]; fr=np.arange(lo,hi)[None]*r[:,None]/120; Q=Q/np.sqrt((np.abs(Q)**2).sum(1))[:,None]*(fr<fmax)
    s=[]
    for a in range(0,len(Q)-W,W//2): z=Q[a:a+W]; s.append((np.abs(z.mean(0))**2).sum()/(np.abs(z)**2).mean(0).sum())
    return np.mean(s)
if __name__=='__main__':
    D=pickle.load(open('/tmp/eng/t/merc.pkl','rb')); taus=np.arange(-6,60,.5)/1000
    import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
    fig,ax=plt.subplots(2,3,figsize=(24,10))
    for a,k in zip(ax.flat,('fa_on_sweep','ex_on_sweep','ba_on_sweep','fa_off_sweep','ex_off_sweep','ba_off_sweep')):
        x,n,ph=D[k]; x=sosfiltfilt(HP,x); s=[score(x,n,ph,t) for t in taus]; a.plot(taus*1000,s); s2=[score(x,n,ph,t,4,25) for t in taus]; a.plot(taus*1000,s2); a.set_title(f'{k} best {taus[int(np.argmax(s))]*1000:.1f} ms {max(s):.2f}, low orders {taus[int(np.argmax(s2))]*1000:.1f} ms {max(s2):.2f}; now {s[12]:.2f}'); a.grid()
    plt.tight_layout(); plt.savefig('/tmp/eng/r/delay.jpg',dpi=45)
