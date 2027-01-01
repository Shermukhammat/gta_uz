# trk.py <out.jpg> <id>:<cyl>[:lo:hi[:t0:t1]] ... : engine speed without hints, drawn over the spectrogram
import sys; sys.path.insert(0,'/tmp/eng/t')
import numpy as np, soundfile as sf, pickle, os
from scipy.signal import resample_poly
from track import *
from concurrent.futures import ProcessPoolExecutor as P
from PIL import Image,ImageDraw
import matplotlib; matplotlib.use('Agg'); from matplotlib import cm
def get(i):
    p=f'/tmp/eng/v8/{i}.npy'
    if not os.path.exists(p):
        x,r=sf.read(f'/tmp/eng/big/{i}.flac',always_2d=True); x=x.mean(1); x=resample_poly(x,147,160) if r==48000 else x; np.save(p,(x-x.mean()).astype('f4'))
    return np.load(p).astype('f8')
def one(a):
    i,c,lo,hi,t0,t1=a; x=get(i); T,R,S,E=wide(x,c,t0,t1,lo,hi,smooth=2.); return T,R,S,E
if __name__=='__main__':
    J=[]; K=[]
    for s in sys.argv[2:]:
        q=s.split(':'); i=q[0]; c=int(q[1]); lo=float(q[2]) if len(q)>2 else 550; hi=float(q[3]) if len(q)>3 else 7200; x=get(i); t0=float(q[4]) if len(q)>4 else 0; t1=float(q[5]) if len(q)>5 else len(x)/SR-.1
        n=max(1,int((t1-t0)/20)); E=np.linspace(t0,t1,n+1)
        for a,b in zip(E[:-1],E[1:]): J.append((i,c,lo,hi,a,min(b+.3,len(x)/SR-.1)))
        K.append((i,c,t0,t1,n))
    with P(4) as p: R=list(p.map(one,J))
    rows=[]; at=0
    for i,c,t0,t1,n in K:
        part=R[at:at+n]; at+=n; T=np.concatenate([p[0][:-15] if k<n-1 else p[0] for k,p in enumerate(part)]); r=np.concatenate([p[1][:-15] if k<n-1 else p[1] for k,p in enumerate(part)]); s=np.concatenate([p[2][:-15] if k<n-1 else p[2] for k,p in enumerate(part)])
        pickle.dump((T,r,s),open(f'/tmp/eng/v8/{i}_trk.pkl','wb')); x=get(i)[int(t0*SR):int(t1*SR)]; N=int(SR*.16); W=1800; hop=max(1,(len(x)-N)//W); w=np.hanning(N); S=np.array([np.abs(np.fft.rfft(x[k*hop:k*hop+N]*w,4*N)) for k in range(min(W,(len(x)-N)//hop))]).T
        f=np.fft.rfftfreq(4*N,1/SR); S=S[f<700]; S=20*np.log10(S+1e-6); S=S-np.percentile(S,99.7); im=(cm.magma(np.clip((S+50)/50,0,1))[::-1,:,:3]*255).astype('u1'); im=Image.fromarray(im).resize((1800,420)); d=ImageDraw.Draw(im); d.text((4,4),f'{i} {c} cyl {t0:.1f} to {t1:.1f} s, 0 to 700 Hz; green = firing',fill=(255,255,255))
        X=(T-t0)/(t1-t0)*1800; ok=s>np.percentile(s,10)
        for m,col in((1,(80,255,80)),):
            Y=420-r*c/120*m/700*420
            for a,b,y in zip(X,ok,Y): d.point((a,y),fill=col if b else (80,160,255)); d.point((a,y+1),fill=col if b else (80,160,255))
        for k in range(1,10): d.text((180*k,405),f'{t0+(t1-t0)*k/10:.1f}: {np.interp(t0+(t1-t0)*k/10,T,r):.0f}',fill=(120,255,120))
        rows.append(im); print(i,c,'rpm %.0f to %.0f, score %.2f'%(np.percentile(r,1),np.percentile(r,99),s.mean()))
    o=Image.new('RGB',(1800,424*len(rows)))
    for k,im in enumerate(rows): o.paste(im,(0,424*k))
    o.save(sys.argv[1],quality=85)
