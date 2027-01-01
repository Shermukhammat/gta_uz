# starts.py: recorded engine starts and stops, cut to the game's timing: the engine catches CATCH seconds after the start of the clip
import sys; sys.path.insert(0,'/tmp/eng/t')
from make import *
import fams, soundfile as sf
from scipy.signal import butter,sosfilt
CATCH=.62; W='/tmp/eng/w/'; C='/tmp/eng/clips/'
def load(p):
    x,r=sf.read(p); x=x if x.ndim==1 else x.mean(1)
    if r!=SR: x=np.interp(np.arange(int(len(x)*SR/r))*r/SR,np.arange(len(x)),x)
    return x
def splice(x,P,fade=.03):
    """pieces (t0,t1) one after the other, each blended into the next"""
    out=None; f=int(fade*SR); w=np.sin(np.linspace(0,np.pi/2,f))**2
    for a,b in P:
        y=x[int(a*SR):int(b*SR)].copy()
        if out is None: out=y
        else: out[-f:]=out[-f:]*(1-w)+y[:f]*w; out=np.r_[out,y[f:]]
    return out
def ends(x,a=.004,b=.12):
    x=x.copy(); n=int(a*SR); x[:n]*=np.linspace(0,1,n); n=int(b*SR); x[-n:]*=np.cos(np.linspace(0,np.pi/2,n))**2; return x
def limit(x,top):
    """loud moments come down smoothly, the waves keep their shape"""
    from scipy.ndimage import maximum_filter1d,uniform_filter1d
    e=maximum_filter1d(np.abs(x),int(.024*SR)); g=np.minimum(1,top/np.maximum(e,1e-9))**.85; return x*uniform_filter1d(g,int(.02*SR))
LOW=butter(2,55,'high',fs=SR,output='sos')
def la(x): return 20*np.log10(np.sqrt(np.mean(aweight(x)**2))+1e-9)
# file, clunk (from, to), cranking (from, to = the engine catches), end; the same for the switch-off: from, to
START=dict(
 i4_new =[((.8,C+'162527.wav'),(.45,C+'162528.wav')),(1.235,1.37),2.045,2.50],
 i4_16v =[((1,C+'162526.wav'),),(.19,.33),1.105,1.52],
 i4_old =[((1,W+'254221.wav'),),(.295,.42),1.215,1.65],
 i4_big =[((1,W+'555319.wav'),),(.59,.72),1.405,1.80],
 i3_small=[((1,W+'584878.wav'),),(43.61,43.735),44.25,44.52],
 i3_turbo=[((1,W+'584878.wav'),),(3.255,3.39),3.935,4.17],
 v8      =[((1,W+'478597.wav'),),(.225,.36),.93,1.50],
 i6      =[((1,W+'555319.wav'),),(.59,.72),1.405,1.80],
 bus     =[((1,W+'610771.wav'),),(3.205,3.33),3.86,4.45])
STOP=dict(i4_new=('555319',25.93,26.95),i4_16v=('555319',26.02,26.95),i4_old=('254221',67.22,67.95),i4_big=('555319',25.93,26.95),i3_small=('584878',70.02,70.95),i3_turbo=('584878',41.12,42.27),v8=('478597',38.58,39.42),i6=('555319',25.93,26.95),bus=('610771',62.74,63.45))
def start(k):
    src,(c0,c1),cat,end=START[k]; x=sum(w*load(p) for w,p in src); f=.03; crank=CATCH-(c1-c0)+f
    return ends(splice(x,[(c0,c1),(cat-crank,end)],f),b=max(.15,(end-cat)*.7))
TICK=[(1050,0),(1220,-13),(1560,-13),(1800,-3),(2300,-5),(2800,-7)]
def stop(k): p,a,b=STOP[k]; x=load(W+p+'.wav'); return ends((shape(x,[(30,0)]+TICK) if p=='555319' else x)[int(a*SR):int(b*SR)],a=.05,b=.2)

# loudness of the starter and of the first moment after the switch-off, dB(A), outside; the seat is quieter
LOUD=dict(i4_new=(-25,-31),i4_16v=(-24,-30),i4_old=(-23,-28),i4_big=(-25,-32),i3_small=(-24,-29),i3_turbo=(-26,-32),v8=(-24,-29),i6=(-25,-31.5),bus=(-21,-27))
def made(k):
    """[(kind, layer, samples at 44.1 kHz)]"""
    out=[]
    for kind,x in((0,start(k)),(1,stop(k))):
        for layer in(0,1):
            y=sosfilt(LOW,shape(x,fams.CAB if layer else fams.PH)); q=y[int(.16*SR):int(.58*SR)] if kind==0 else y[int(.05*SR):int(.2*SR)]
            want=LOUD[k][kind]-((3 if kind==0 else 1.5) if layer else 0); y=limit(y*10**((want-la(q))/20),.33 if layer==0 else .28); out.append((kind,layer,ends(y,.002,.03)))
    return out
if __name__=='__main__':
    import json
    from scipy.signal import resample_poly
    for k in(sys.argv[1:] or list(START)):
        p='/tmp/eng/t/banks/'+k; d=json.load(open(p+'.json')); w,_=sf.read(p+'.wav',dtype='int16')
        if 'clips' in d: w=w[:d['clips'][0]['start']]
        d['clips']=[]; add=[w]; at=len(w)
        for kind,layer,y in made(k):
            r=16000 if layer else 32000; z=resample_poly(y,320 if layer==0 else 160,441); g=max(abs(z).max(),1e-6); q=np.r_[np.round(z/g*32000),np.zeros(8)].astype(np.int16)
            d['clips'].append(dict(kind=kind,layer=layer,start=at,length=len(z),rate=r,gain=float(g*32768/32000))); add.append(q); at+=len(q)
            print(k,'start' if kind==0 else 'stop','inside' if layer else 'outside','%.2f s, peak %.2f, level %.0f dB(A)'%(len(z)/r,g,la(y)))
        sf.write(p+'.wav',np.concatenate(add),32000,subtype='PCM_16'); json.dump(d,open(p+'.json','w'))
