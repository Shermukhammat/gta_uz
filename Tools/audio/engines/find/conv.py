import soundfile as sf,glob,os,sys,numpy as np
from scipy.signal import resample_poly
from math import gcd
from concurrent.futures import ProcessPoolExecutor as P
L={l.split('|')[0]:l.strip().split('|') for l in open('/tmp/eng/big/list.txt')}
os.makedirs('/tmp/eng/w',exist_ok=True)
def one(f):
    i=os.path.basename(f).split('.')[0]
    x,r=sf.read(f,always_2d=True); 
    if r!=44100:
        g=gcd(r,44100); x=resample_poly(x,44100//g,r//g,axis=0)
    x=x.astype('f4'); sf.write(f'/tmp/eng/w/{i}.wav',x,44100,subtype='PCM_24')
    m=x.mean(1); pk=np.abs(x).max(); clip=(np.abs(x)>.985*max(pk,1e-6)).mean()*1e4 if pk>.9 else 0
    return i,f"{i:>7} {L[i][1]:4} {len(x)/44100:6.1f}s ch{x.shape[1]} {r:6} peak {pk:.2f} rms {20*np.log10(m.std()+1e-9):5.0f} dB clip {clip:4.0f} | {L[i][2]} | {L[i][3][:90]}"
if __name__=='__main__':
    fs=[f for f in glob.glob('/tmp/eng/big/*') if not f.endswith('.txt')]
    with P(4) as p:
        for i,s in sorted(p.map(one,fs)): print(s)
