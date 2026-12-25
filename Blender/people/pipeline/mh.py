"""Reads the CC0 MakeHuman character data (npm package ara3d-data 1.4.0) as plain data: base mesh, morph targets, clothes."""
import gzip, json, struct, functools
import numpy as np
D='/home/claude/work/life/dl/ara/x/package/assets/'
T={'Float32Array':'<f4','Uint32Array':'<u4','Uint16Array':'<u2','Int16Array':'<i2','Uint8Array':'u1'}

@functools.lru_cache(None)
def pack(name):
    b=gzip.decompress(open(D+name,'rb').read())
    assert b[:4]==b'MHP1'
    n=struct.unpack('<I',b[4:8])[0]; h=json.loads(b[8:8+n]); o=8+n
    return h['meta'],{a['name']:np.frombuffer(b,T[a['type']],a['length'],o+a['offset']) for a in h['arrays']}

@functools.lru_cache(None)
def catalog(): return json.load(open(D+'catalog.json'))

class Base:
    def __init__(s):
        m,a=pack('base.pack'); s.meta=m; s.a=a; s.pos=a['positions'].reshape(-1,3).astype(float); s.joints=m['joints']; s.bones=m['bones']
        tm,ta=pack('targets.pack'); s.t=tm['targets']; s.ta=ta
    def target(s,name):
        o,n,k=s.t[name]; r=slice(o,o+n)
        def dec(x,signed):
            v=(s.ta[x+'lo'][r].astype(np.uint16)|(s.ta[x+'hi'][r].astype(np.uint16)<<8))
            v=np.cumsum(v.astype(np.int64)) & 0xffff
            return np.where(v>32767,v-65536,v) if signed else v
        idx=np.cumsum(s.ta['idx'][r].astype(np.int64)) & 0xffff
        return idx,np.stack([dec('x',True),dec('y',True),dec('z',True)],1)*k
if __name__=='__main__':
    b=Base(); print({k:(v.dtype.str,len(v)) for k,v in b.a.items()}); print({k:(v.dtype.str,len(v)) for k,v in b.ta.items()})
    print(len(b.bones),'bones',[x['name'] for x in b.bones][:200]); print(b.pos.min(0),b.pos.max(0))
    import collections; c=collections.Counter(k.split('/')[0] for k in b.t); print(c)
    print([k for k in b.t if k.startswith('macro')][:60])
    i,d=b.target('armslegs/l-foot-scale-decr'); print(i[:5],d[:3],abs(d).max())
