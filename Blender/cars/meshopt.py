"""The simplifier of meshoptimizer (Arseny Kapoulkine, MIT licence) for numpy. Fetched and compiled on first use:
MESHOPT=<libmeshopt.so> uses one that is there already."""
import ctypes,os,subprocess,sys,tarfile,tempfile,urllib.request,numpy as np
VERSION='v1.3'; LOCK,SPARSE,ABSOLUTE,PRUNE,REGULAR,PERMISSIVE,LIGHT,FOLDS,CLAMPED=(1<<k for k in range(9))
def library():
    so=os.environ.get('MESHOPT') or os.path.join(tempfile.gettempdir(),'mo','libmeshopt.so')
    if not os.path.exists(so):
        d=os.path.dirname(so); os.makedirs(d,exist_ok=True); t=os.path.join(d,'src.tgz'); urllib.request.urlretrieve(f'https://codeload.github.com/zeux/meshoptimizer/tar.gz/refs/tags/{VERSION}',t)
        with tarfile.open(t) as z: z.extractall(d,filter='data')
        s=os.path.join(d,'meshoptimizer-'+VERSION[1:],'src'); subprocess.check_call(['g++','-O3','-shared','-fPIC','-o',so]+[os.path.join(s,x) for x in sorted(os.listdir(s)) if x.endswith('.cpp')])
    return ctypes.CDLL(so)
_l=None
def simplify(P,I,want,A=None,w=None,lock=None,error=1.,options=PRUNE):
    """P (n,3) places, I (m,3) triangles, want = triangles, A (n,k) attributes with weights w, lock (n) 1 = stays, 2 = protected seam -> triangles, error in metres"""
    global _l
    if _l is None:
        _l=library(); _l.meshopt_simplifyWithAttributes.restype=ctypes.c_size_t; _l.meshopt_simplifyScale.restype=ctypes.c_float
    P=np.ascontiguousarray(P,np.float32); I=np.ascontiguousarray(I,np.uint32).reshape(-1); out=np.empty_like(I); k=0 if A is None else A.shape[1]; A=np.ascontiguousarray(A if k else np.zeros((len(P),1)),np.float32); w=np.ascontiguousarray(w if k else [0.],np.float32); e=ctypes.c_float(0)
    p=lambda a: a.ctypes.data_as(ctypes.c_void_p); L=None if lock is None else p(np.ascontiguousarray(lock,np.uint8)); z=ctypes.c_size_t; keep=None if lock is None else np.ascontiguousarray(lock,np.uint8)
    n=_l.meshopt_simplifyWithAttributes(p(out),p(I),z(len(I)),p(P),z(len(P)),z(12),p(A),z(A.shape[1]*4),p(w),z(k),None if keep is None else p(keep),z(int(want)*3),ctypes.c_float(error),ctypes.c_uint(options|ABSOLUTE),ctypes.byref(e))
    return out[:n].reshape(-1,3).astype(np.int64),e.value
