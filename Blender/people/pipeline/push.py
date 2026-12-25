"""Packs files under the container mirror that changed since the last push into zips of at most 18 MB (container -> laptop)."""
import os,json,hashlib,sys,zipfile
def digest(p):
    """PNG files get a credentials block in the output folder: it does not count as a change"""
    d=open(p,'rb').read()
    if p.endswith('.png'):
        i=8; o=b''
        while i+8<=len(d): n=int.from_bytes(d[i:i+4],'big'); o+=b'' if d[i+4:i+8]==b'caBX' else d[i:i+12+n]; i+=12+n
        d=o
    return hashlib.md5(d).hexdigest()
R='/mnt/user-data/outputs/gta_uz/.work/life'; S='/home/claude/work/life/pushed.json'
old=json.load(open(S)) if os.path.exists(S) else {}
new={}; out=[]
for d,_,fs in os.walk(R):
    for f in fs:
        p=os.path.join(d,f)
        if f.startswith('push') and f.endswith('.zip'): continue
        h=digest(p); new[p]=h
        if old.get(p)!=h: out.append(p)
out.sort(); parts=[[]]; size=0
for p in out:
    n=os.path.getsize(p)
    if size+n>18e6 and parts[-1]: parts.append([]); size=0
    parts[-1].append(p); size+=n
for i,ps in enumerate(parts):
    z=f'{R}/tools/push{i if i else ""}.zip'
    with zipfile.ZipFile(z,'w',zipfile.ZIP_DEFLATED) as f:
        for p in ps: f.write(p,p[len(R)+1:])
    print(os.path.basename(z),len(ps),'files',os.path.getsize(z)//1024,'KB')
json.dump(new,open(S,'w')) if '-n' not in sys.argv else None; print(' '.join(os.path.basename(p) for p in out)[:1500])
