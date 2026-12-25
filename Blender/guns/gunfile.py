"""Writes export/guns.bin, the file WeaponBuilder reads: places for the hands and the meshes of all guns.
Unity space: metres, x right, y up, barrel +z, grip at the origin, left handed (front faces turn clockwise)."""
import struct, numpy as np, os
HERE=os.path.dirname(os.path.abspath(__file__)); OUT=HERE+'/export/guns.bin'
KIND={'pistol':0,'smg':1,'shotgun':2,'rifle':3}
def text(f,t): b=t.encode(); f.write(bytes([len(b)])+b)
def fl(f,a): f.write(np.asarray(a,'<f4').tobytes())
def write(guns,file=OUT):
    """guns: [dict(id, muzzle, eject=(pos, right, up), left=(pos, to knuckles, out of palm), sight, butt, slideBack, magazineOut, magazineHold, chargeHold,
    parts=[dict(name='Body'|'Slide'|'Magazine'|'Far', pivot, V, N, T(x,y,z,w), UV, F)])]"""
    os.makedirs(os.path.dirname(file),exist_ok=True)
    with open(file,'wb') as f:
        f.write(b'UZG1'); f.write(struct.pack('<i',len(guns)))
        for g in guns:
            text(f,g['id']); f.write(struct.pack('<i',KIND[g['id']])); fl(f,g['muzzle'])
            for v in g['eject']: fl(f,v)
            for v in g['left']: fl(f,v)
            for k in('sight','butt','slideBack','magazineOut','magazineHold','chargeHold'): fl(f,g[k])
            f.write(struct.pack('<i',len(g['parts'])))
            for p in g['parts']:
                text(f,p['name']); fl(f,p.get('pivot',(0,0,0))); n=len(p['V']); f.write(struct.pack('<2i',n,len(p['F'])*3)); fl(f,p['V']); fl(f,p['N']); fl(f,p['T']); fl(f,p['UV']); f.write(np.asarray(p['F'],'<u2').tobytes())
    print('guns.bin',os.path.getsize(file)//1024,'KB',{g['id']:{p['name']:len(p['F']) for p in g['parts']} for g in guns})
