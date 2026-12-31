# pack.py <bank without ending> <out.bytes>: one file for the game out of a bank (.wav + .json)
import sys,json,struct,base64,ctypes,numpy as np,soundfile as sf,os
L=ctypes.CDLL(os.path.join(os.path.dirname(os.path.abspath(__file__)),'uzpack.so')); ORDER=10
STEP=[7,8,9,10,11,12,13,14,16,17,19,21,23,25,28,31,34,37,41,45,50,55,60,66,73,80,88,97,107,118,130,143,157,173,190,209,230,253,279,307,337,371,408,449,494,544,598,658,724,796,876,963,1060,1166,1282,1411,1552,1707,1878,2066,2272,2499,2749,3024,3327,3660,4026,4428,4871,5358,5894,6484,7132,7845,8630,9493,10442,11487,12635,13899,15289,16818,18500,20350,22385,24623,27086,29794,32767]
def lpc(x,p):
    x=x.astype(float); n=len(x); F=np.fft.rfft(x*np.hanning(n),2*n); r=np.fft.irfft(np.abs(F)**2)[:p+1]; r=r*np.exp(-.5*(2*np.pi*40/32000*np.arange(p+1))**2); r[0]=r[0]*1.0001+1e-3
    from scipy.linalg import solve_toeplitz
    return solve_toeplitz(r[:p],r[1:p+1]).astype(np.float32)
def encode(x,shape=.72):
    a=lpc(x,ORDER) if len(x)>4*ORDER else np.zeros(ORDER,np.float32); res=x[ORDER:2000+ORDER].astype(float)-sum(a[k]*x[ORDER-1-k:2000+ORDER-1-k][:len(x[ORDER:2000+ORDER])] for k in range(ORDER)); idx=int(np.searchsorted(STEP,max(7,1.0*np.sqrt(np.mean(res**2))))); idx=min(idx,88)
    code=np.zeros(len(x),np.uint8); out=np.zeros(len(x),np.int16); L.encode(x.ctypes.data_as(ctypes.c_void_p),len(x),a.ctypes.data_as(ctypes.c_void_p),ORDER,ctypes.c_double(shape),idx,code.ctypes.data_as(ctypes.c_void_p),out.ctypes.data_as(ctypes.c_void_p)); return a,idx,code,out
def pack(bank,dst,shape=.72):
    d=json.load(open(bank+'.json')); x,_=sf.read(bank+'.wav',dtype='int16'); x=np.ascontiguousarray(x); links=base64.b64decode(d['links']); P=d['parts']; C=d.get('clips',[])
    cut=sorted({0}|{p['start'] for p in P}|{c['start'] for c in C}); seg=[(a,b-a) for a,b in zip(cut,cut[1:]+[len(x)]) if b>a]; dec=np.zeros_like(x)
    f=[b'UZE2',struct.pack('<if4i',len(x),d['margin'],len(P),len(C),len(links),len(seg))]
    for p in P: f.append(struct.pack('<BBHf3ifi',p['layer'],p['side'],p['count'],p['rpm'],p['length'],p['span'],p['start'],p['gain'],p['link']))
    for c in C: f.append(struct.pack('<BBH2i2f',c['kind'],c['layer'],0,c['start'],c['length'],c['rate'],c['gain']))
    f.append(links); data=[]
    for a,n in seg:
        k,i,code,out=encode(np.ascontiguousarray(x[a:a+n]),shape); dec[a:a+n]=out; f.append(struct.pack('<3i',a,n,i)+k.tobytes()); code=np.r_[code,np.zeros(n&1,np.uint8)]; data.append((code[0::2]|code[1::2]<<4).tobytes())
    b=b''.join(f+data); open(dst,'wb').write(b); return x,dec,d,len(b)
if __name__=='__main__': x,y,d,n=pack(sys.argv[1],sys.argv[2]); print(sys.argv[2],n,'bytes')
